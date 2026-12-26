using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Web;

namespace SeatLayer;

/// <summary>
/// The SeatLayer server API client.
/// </summary>
/// <remarks>
/// <para>
/// Server-side only: this class authenticates with your secret key. Never ship it in a
/// client application — browser surfaces get short-lived, origin-bound tokens that you
/// mint with <see cref="Sessions"/>.
/// </para>
/// <para>
/// Register it as a singleton. It is thread-safe, and the underlying
/// <see cref="System.Net.Http.HttpClient"/> is meant to be long-lived — constructing one
/// per request exhausts sockets.
/// </para>
/// <example>
/// <code>
/// var client = new SeatLayerClient(Environment.GetEnvironmentVariable("SEATLAYER_SECRET_KEY")!);
/// var held = await client.Inventory.HoldBestAvailableAsync("summer-gala", new BestAvailableRequest { Qty = 4 });
/// </code>
/// </example>
/// </remarks>
public sealed class SeatLayerClient : IDisposable
{
    /// <summary>The User-Agent sent on every request; it carries the package version so the API can tell SDK versions apart.</summary>
    internal static readonly string UserAgent =
        "seatlayer-dotnet/" + (typeof(SeatLayerClient).Assembly.GetName().Version?.ToString(3) ?? "0.0.0");

    private sealed record BinaryPayload(byte[] Bytes, string ContentType);

    /// <summary>The public API.</summary>
    public const string DefaultBaseUrl = "https://api.seatlayer.io";

    /// <summary>How long the whole call may take when neither limit was chosen.</summary>
    private static readonly TimeSpan DefaultTotalTimeout = TimeSpan.FromSeconds(60);

    /// <summary>No limit: about the longest time a timer can hold.</summary>
    private static readonly TimeSpan Endless = TimeSpan.FromDays(24);

    /// <summary>
    /// Reaching the API takes a moment or does not work. Given up early, a try leaves time for
    /// the next one, which is safe for every call: nothing was sent.
    /// </summary>
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly string _secretKey;
    private readonly string _baseUrl;
    private readonly Retry.Limits _limits;
    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;

    /// <summary>Creates a client.</summary>
    /// <param name="secretKey">An <c>sk_live_…</c> or <c>sk_test_…</c> key.</param>
    /// <param name="options">Base URL, retry count, timeout, or your own HttpClient.</param>
    /// <exception cref="ArgumentException">The key is missing or is not a secret key.</exception>
    public SeatLayerClient(string secretKey, SeatLayerClientOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
        {
            throw new ArgumentException("A SeatLayer secret key is required.", nameof(secretKey));
        }

        // Caught here rather than as a 401 three round-trips later. The pk_ case gets its
        // own message: it is the one people paste by mistake.
        if (secretKey.StartsWith("pk_", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "That is a publishable key. The server SDK needs a secret key (sk_live_… or sk_test_…).",
                nameof(secretKey));
        }

        if (!secretKey.StartsWith("sk_", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "A SeatLayer secret key starts with sk_live_ or sk_test_.", nameof(secretKey));
        }

        options ??= new SeatLayerClientOptions();

        _secretKey = secretKey;
        _baseUrl = options.BaseUrl.TrimEnd('/');
        _limits = LimitsFrom(options);
        _ownsHttpClient = options.HttpClient is null;
        _http = options.HttpClient ?? new HttpClient(new SocketsHttpHandler
        {
            // Long lists travel compressed.
            AutomaticDecompression = DecompressionMethods.All,
            // A client that lives as long as the process must still notice a DNS change.
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = ConnectTimeout,
        })
        {
            // Every try carries its own limit.
            Timeout = Timeout.InfiniteTimeSpan,
        };

        Mode = secretKey.StartsWith("sk_test_", StringComparison.Ordinal) ? "test"
            : secretKey.StartsWith("sk_live_", StringComparison.Ordinal) ? "live"
            : "unknown";

        Charts = new ChartsService(this);
        Channels = new ChannelsService(this);
        Customers = new CustomersService(this);
        Events = new EventsService(this);
        EventSeries = new EventSeriesService(this);
        Guests = new GuestsService(this);
        Holders = new HoldersService(this);
        Inventory = new InventoryService(this);
        Orders = new OrdersService(this);
        PerformanceGroups = new PerformanceGroupsService(this);
        Seasons = new SeasonsService(this);
        Sessions = new SessionsService(this);
        Templates = new TemplatesService(this);
        Webhooks = new WebhooksService(this);
        Workspaces = new WorkspacesService(this);
    }

    /// <summary><c>"live"</c> or <c>"test"</c>, derived from the key prefix.</summary>
    public string Mode { get; }

    /// <summary>Seat-map definitions that events are created from.</summary>
    public ChartsService Charts { get; }

    /// <summary>Private allocations, reporting, and origin-bound buyer access.</summary>
    public ChannelsService Channels { get; }

    /// <summary>Sign-in links that take your own members to your ticket site.</summary>
    public CustomersService Customers { get; }

    /// <summary>Event lifecycle, metadata, reports, checkout choice, sales state, booking fee and discount codes.</summary>
    public EventsService Events { get; }

    /// <summary>Event series: many dated events made from one floor plan and a schedule.</summary>
    public EventSeriesService EventSeries { get; }

    /// <summary>Guest lists: the people invited to an event and how they choose their seats.</summary>
    public GuestsService Guests { get; }

    /// <summary>Season holders, their tickets and ticket transfers, and the customer list.</summary>
    public HoldersService Holders { get; }

    /// <summary>Holds, booking, blocking and availability.</summary>
    public InventoryService Inventory { get; }

    /// <summary>Orders across events and Seasons, and an event's orders with refunds and cancellations.</summary>
    public OrdersService Orders { get; }

    /// <summary>Fixed multi-performance runs, buyer access, and group booking lifecycle.</summary>
    public PerformanceGroupsService PerformanceGroups { get; }

    /// <summary>Fixed renewable Season catalogue, sales, renewal, and support operations.</summary>
    public SeasonsService Seasons { get; }

    /// <summary>Short-lived, origin-bound browser tokens.</summary>
    public SessionsService Sessions { get; }

    /// <summary>Published catalog templates that can be materialized as chart drafts.</summary>
    public TemplatesService Templates { get; }

    /// <summary>Webhook subscription management.</summary>
    public WebhooksService Webhooks { get; }

    /// <summary>Workspaces, which isolate one tenant from another.</summary>
    public WorkspacesService Workspaces { get; }

    /// <summary>Dependency-aware readiness probe.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ReadyAsync(CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Get, "/health/ready", cancellationToken: cancellationToken);

    /// <summary>Dependency-aware readiness probe with the Durable Object check enabled on demand.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ReadyAsync(
        bool deep, CancellationToken cancellationToken = default)
        => SendAsync(
            HttpMethod.Get,
            "/health/ready",
            deep ? new Dictionary<string, string?> { ["deep"] = "1" } : null,
            cancellationToken: cancellationToken);

    /// <summary>
    /// Checks the secret key and reads the organization, mode and scopes it belongs to.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveMeAsync(
        CancellationToken cancellationToken = default)
        => GetAsync("/v1/me", null, cancellationToken);

    /// <summary>
    /// Escape hatch for surface this SDK does not wrap yet. Reads are sent again like any
    /// read; raw mutations are sent once, because their replay contract is unknown.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> SendAsync(
        HttpMethod method,
        string path,
        IDictionary<string, string?>? query = null,
        object? body = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => SendCoreAsync(method, path, query, body, idempotencyKey, Repeat.Once, cancellationToken);

    private async Task<IReadOnlyDictionary<string, object?>> SendCoreAsync(
        HttpMethod method,
        string path,
        IDictionary<string, string?>? query,
        object? body,
        string? idempotencyKey,
        Repeat repeat,
        CancellationToken cancellationToken)
    {
        var (result, _) = await SendJsonAsync(
            method, path, query, body, idempotencyKey, repeat, cancellationToken).ConfigureAwait(false);
        return result;
    }

    private async Task<(IReadOnlyDictionary<string, object?> Result, bool IsRepeated)> SendJsonAsync(
        HttpMethod method,
        string path,
        IDictionary<string, string?>? query,
        object? body,
        string? idempotencyKey,
        Repeat repeat,
        CancellationToken cancellationToken)
    {
        var (content, isRepeated) = await SendRawAsync(
            method, path, query, body, idempotencyKey, repeat, "application/json", cancellationToken)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(content))
        {
            return (new Dictionary<string, object?>(), isRepeated);
        }

        try
        {
            return (Json.ToDictionary(content), isRepeated);
        }
        catch (JsonException error)
        {
            throw new SeatLayerConnectionException($"The answer to {method} {path} is not JSON.", error);
        }
    }

    /// <summary>
    /// The retry loop shared by JSON and text responses. Returns the raw success body, and
    /// whether the call was sent more than once; error statuses become exceptions here, so
    /// both callers map errors the same way.
    /// </summary>
    private async Task<(string Content, bool IsRepeated)> SendRawAsync(
        HttpMethod method,
        string path,
        IDictionary<string, string?>? query,
        object? body,
        string? idempotencyKey,
        Repeat repeat,
        string accept,
        CancellationToken cancellationToken)
    {
        var url = _baseUrl + path + QueryString(query);
        var binaryPayload = body as BinaryPayload;
        var payload = body is null || binaryPayload is not null
            ? null
            : JsonSerializer.Serialize(body, JsonOptions);

        if (method == HttpMethod.Get || method == HttpMethod.Head)
        {
            repeat = Repeat.Read;
        }

        // Only operations with exact server-side response replay get an automatic key. A
        // caller key on any other mutation is forwarded, but does not make it safe to repeat.
        // Resolved before the loop, so every try carries one key.
        string? resolvedKey = null;
        if (repeat != Repeat.Read)
        {
            resolvedKey = idempotencyKey
                ?? (repeat == Repeat.HeaderReplay ? Guid.NewGuid().ToString() : null);
            if (resolvedKey is not null)
            {
                IdempotencyKey.Validate(resolvedKey);
            }
        }

        var replayKey = repeat == Repeat.HeaderReplay ? resolvedKey : null;
        // A long download is not cut short: it is being answered.
        var retry = new Retry(repeat, _limits, cutFirstRead: accept == "application/json");

        while (true)
        {
            // A cancelled token stops the call here, before anything is sent. HttpClient
            // checks it too, but not every runtime does so before the handler runs.
            cancellationToken.ThrowIfCancellationRequested();
            using var request = new HttpRequestMessage(method, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _secretKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
            request.Headers.UserAgent.ParseAdd(UserAgent);
            if (resolvedKey is not null)
            {
                request.Headers.Add("Idempotency-Key", resolvedKey);
            }

            if (binaryPayload is not null)
            {
                request.Content = new ByteArrayContent(binaryPayload.Bytes);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue(binaryPayload.ContentType);
            }
            else if (payload is not null)
            {
                request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
            }
            else if (repeat == Repeat.Once)
            {
                // HttpClient sends a request without content again on its own when a kept
                // connection turns out to be closed. One with content goes out once.
                request.Content = new ByteArrayContent(Array.Empty<byte>());
            }

            Exception failure;
            TimeSpan? wait;
            var limit = retry.Start();
            using var tryLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            tryLimit.CancelAfter(limit);
            try
            {
                using var response = await _http.SendAsync(request, tryLimit.Token).ConfigureAwait(false);
                var content = await response.Content.ReadAsStringAsync(tryLimit.Token).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return (content, retry.IsRepeated);
                }

                // A proxy or WAF can answer with HTML; that must not become a parse crash
                // that hides the real status from the caller.
                var errorBody = Json.TryToDictionary(content);
                var requestId = response.Headers.TryGetValues("X-Request-ID", out var ids)
                    ? ids.FirstOrDefault()
                    : null;
                var retryAfter = ParseRetryAfter(response, errorBody);
                var error = SeatLayerException.FromResponse(
                    (int)response.StatusCode, errorBody, requestId, retryAfter ?? 1.0);
                error.IdempotencyKey = replayKey;
                failure = error;
                wait = retry.AfterApiError(error, retryAfter);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // A cancelled token is the caller's decision, not a transient fault.
                throw;
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
            {
                var timedOut = tryLimit.IsCancellationRequested;
                failure = new SeatLayerConnectionException(
                    $"Request to {method} {path} failed: "
                    + (timedOut ? $"no answer within {limit.TotalSeconds:0.#} seconds." : error.Message),
                    error)
                {
                    IdempotencyKey = replayKey,
                };
                wait = retry.AfterConnectionError(neverSent: !timedOut && NeverSent(error));
            }

            if (wait is null)
            {
                throw failure;
            }

            await Sleep(wait.Value, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Waits between two tries. A test replaces it to record the waits.</summary>
    internal Func<TimeSpan, CancellationToken, Task> Sleep { get; set; } = Task.Delay;

    /// <summary>
    /// True only when the request certainly never went out: no connection was made, so no byte
    /// of it can have reached the API.
    /// </summary>
    private bool NeverSent(Exception error) => error switch
    {
        HttpRequestException failed => failed.HttpRequestError
            is HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError
            or HttpRequestError.SecureConnectionError or HttpRequestError.ProxyTunnelError,
        // The client's own HttpClient has one more limit, the one on connecting. A supplied
        // one may have been waiting for the answer.
        OperationCanceledException => _ownsHttpClient,
        _ => false,
    };

    private static Retry.Limits LimitsFrom(SeatLayerClientOptions options)
    {
        var ofOneTry = Checked(options.HttpClient?.Timeout ?? options.Timeout, nameof(options.Timeout));
        // An HttpClient whose limit nobody chose has 100 seconds, or none at all.
        var isChosen = options.HttpClient is null
            || (ofOneTry != TimeSpan.FromSeconds(100) && ofOneTry != Endless);
        var total = options.TotalTimeout is { } chosen
            ? Checked(chosen, nameof(options.TotalTimeout))
            : isChosen && ofOneTry > DefaultTotalTimeout ? ofOneTry : DefaultTotalTimeout;
        return new Retry.Limits(options.MaxRetries, ofOneTry, total, options.TotalTimeout is not null);
    }

    private static TimeSpan Checked(TimeSpan limit, string name)
    {
        if (limit == Timeout.InfiniteTimeSpan)
        {
            return Endless;
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(limit, TimeSpan.Zero, name);
        return limit < Endless ? limit : Endless;
    }

    private static string QueryString(IDictionary<string, string?>? query)
    {
        var builder = new StringBuilder();
        foreach (var pair in query ?? new Dictionary<string, string?>())
        {
            if (pair.Value is null)
            {
                continue;
            }

            builder.Append(builder.Length == 0 ? '?' : '&')
                .Append(HttpUtility.UrlEncode(pair.Key))
                .Append('=')
                .Append(HttpUtility.UrlEncode(pair.Value));
        }

        return builder.ToString();
    }

    internal Task<IReadOnlyDictionary<string, object?>> GetAsync(
        string path, IDictionary<string, string?>? query = null, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Get, path, query, cancellationToken: cancellationToken);

    /// <summary>
    /// A read whose success body is CSV, returned as raw text instead of decoded JSON.
    /// Errors still arrive as JSON and map to the usual exceptions, and it is sent again like
    /// any read.
    /// </summary>
    internal async Task<string> GetCsvAsync(
        string path, IDictionary<string, string?>? query = null, CancellationToken cancellationToken = default)
    {
        var (content, _) = await SendRawAsync(
            HttpMethod.Get, path, query, null, null, Repeat.Read, "text/csv", cancellationToken)
            .ConfigureAwait(false);
        return content;
    }

    internal Task<IReadOnlyDictionary<string, object?>> PostAsync(
        string path, object? body = null, string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Post, path, null, body, idempotencyKey, cancellationToken);

    internal Task<IReadOnlyDictionary<string, object?>> PostHeaderReplayAsync(
        string path, object? body = null, string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => SendCoreAsync(
            HttpMethod.Post, path, null, body, idempotencyKey,
            Repeat.HeaderReplay, cancellationToken);

    /// <summary>
    /// For a change whose body names what it did, so sending it again changes nothing. A
    /// repeated call's answer may be about an earlier try.
    /// </summary>
    internal Task<(IReadOnlyDictionary<string, object?> Result, bool IsRepeated)> PostSafeToRepeatAsync(
        string path, object body, string? idempotencyKey, CancellationToken cancellationToken)
        => SendJsonAsync(
            HttpMethod.Post, path, null, body, idempotencyKey, Repeat.Safe, cancellationToken);

    internal Task<IReadOnlyDictionary<string, object?>> MutationWithHeaderReplayAsync(
        HttpMethod method, string path, object? body = null, string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => MutationWithHeaderReplayAsync(method, path, body, idempotencyKey, null, cancellationToken);

    internal Task<IReadOnlyDictionary<string, object?>> MutationWithHeaderReplayAsync(
        HttpMethod method, string path, object? body, string? idempotencyKey,
        IDictionary<string, string?>? query, CancellationToken cancellationToken)
        => SendCoreAsync(
            method, path, query, body, idempotencyKey,
            Repeat.HeaderReplay, cancellationToken);

    internal Task<IReadOnlyDictionary<string, object?>> PutAsync(
        string path, object body, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Put, path, null, body, cancellationToken: cancellationToken);

    internal Task<IReadOnlyDictionary<string, object?>> PutBinaryAsync(
        string path, byte[] bytes, string contentType, CancellationToken cancellationToken = default)
    {
        var allowed = new[] { "image/png", "image/jpeg", "image/webp", "application/octet-stream" };
        if (!allowed.Contains(contentType, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Unsupported poster content type: {contentType}", nameof(contentType));
        }

        return SendAsync(
            HttpMethod.Put, path, body: new BinaryPayload(bytes.ToArray(), contentType),
            cancellationToken: cancellationToken);
    }

    internal Task<IReadOnlyDictionary<string, object?>> PatchAsync(
        string path, object body, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Patch, path, null, body, cancellationToken: cancellationToken);

    internal Task<IReadOnlyDictionary<string, object?>> DeleteAsync(
        string path, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Delete, path, cancellationToken: cancellationToken);

    internal Task<IReadOnlyDictionary<string, object?>> DeleteAsync(
        string path, IDictionary<string, string?> query, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Delete, path, query, cancellationToken: cancellationToken);

    /// <summary>Percent-encodes a path segment, including slashes.</summary>
    internal static string Escape(string segment) => Uri.EscapeDataString(segment);

    /// <summary>Seconds the server asked for, or null when it did not say.</summary>
    private static double? ParseRetryAfter(
        HttpResponseMessage response, IReadOnlyDictionary<string, object?> body)
    {
        if (response.Headers.TryGetValues("Retry-After", out var values)
            && double.TryParse(
                values.FirstOrDefault(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            && seconds >= 0)
        {
            return seconds;
        }

        // Fall back to the JSON field for routes that predate the headers. Match both
        // long and double: an integral value decodes as long, so testing only for double
        // would silently miss it.
        if (body.TryGetValue("retryAfterSeconds", out var value))
        {
            return value switch
            {
                long whole when whole >= 0 => whole,
                double fraction when fraction >= 0 => fraction,
                _ => null,
            };
        }

        return null;
    }

    /// <summary>Disposes the internally created HttpClient, if this client owns one.</summary>
    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }
}
