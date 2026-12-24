using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Web;

namespace SeatLayer;

internal enum MutationRetryPolicy
{
    None,
    HeaderReplay,
}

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

    /// <summary>
    /// The longest Retry-After the client waits through on its own, in seconds. A rate-limit
    /// window rolls over within a minute. A longer wait goes back to the caller as the
    /// exception, which carries the number, instead of blocking a request handler for it.
    /// </summary>
    private const double MaxRateLimitWait = 60;
    private const double MaxUnavailableWait = 10;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly string _secretKey;
    private readonly string _baseUrl;
    private readonly int _maxRetries;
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
        _maxRetries = options.MaxRetries;
        _ownsHttpClient = options.HttpClient is null;
        _http = options.HttpClient ?? new HttpClient(new SocketsHttpHandler
        {
            // Long lists travel compressed.
            AutomaticDecompression = DecompressionMethods.All,
            // A client that lives as long as the process must still notice a DNS change.
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        })
        {
            Timeout = options.Timeout,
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
    /// Escape hatch for surface this SDK does not wrap yet. Reads retain retries;
    /// raw mutations are single-attempt because their replay contract is unknown.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> SendAsync(
        HttpMethod method,
        string path,
        IDictionary<string, string?>? query = null,
        object? body = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => SendCoreAsync(
            method, path, query, body, idempotencyKey, MutationRetryPolicy.None, cancellationToken);

    private async Task<IReadOnlyDictionary<string, object?>> SendCoreAsync(
        HttpMethod method,
        string path,
        IDictionary<string, string?>? query,
        object? body,
        string? idempotencyKey,
        MutationRetryPolicy retryPolicy,
        CancellationToken cancellationToken)
    {
        var (status, content) = await SendRawAsync(
            method, path, query, body, idempotencyKey, retryPolicy, "application/json", cancellationToken)
            .ConfigureAwait(false);

        return status == HttpStatusCode.NoContent || string.IsNullOrWhiteSpace(content)
            ? new Dictionary<string, object?>()
            : Json.ToDictionary(content);
    }

    /// <summary>
    /// The retry loop shared by JSON and text responses. Returns the success status and the
    /// raw body; error statuses become exceptions here, so both callers map errors the same way.
    /// </summary>
    private async Task<(HttpStatusCode Status, string Content)> SendRawAsync(
        HttpMethod method,
        string path,
        IDictionary<string, string?>? query,
        object? body,
        string? idempotencyKey,
        MutationRetryPolicy retryPolicy,
        string accept,
        CancellationToken cancellationToken)
    {
        var url = _baseUrl + path;
        if (query is not null)
        {
            var builder = new StringBuilder();
            foreach (var pair in query)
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

            url += builder.ToString();
        }

        var binaryPayload = body as BinaryPayload;
        var payload = body is null || binaryPayload is not null
            ? null
            : JsonSerializer.Serialize(body, JsonOptions);

        // Only operations with exact server-side response replay get an automatic key.
        // A caller key on any other mutation is forwarded, but cannot opt that operation
        // into automatic retries.
        string? resolvedKey = null;
        if (method != HttpMethod.Get && method != HttpMethod.Head)
        {
            resolvedKey = idempotencyKey;
            if (resolvedKey is null && retryPolicy == MutationRetryPolicy.HeaderReplay)
            {
                resolvedKey = Guid.NewGuid().ToString();
            }

            if (resolvedKey is not null)
            {
                IdempotencyKey.Validate(resolvedKey);
            }
        }
        var retryAllowed = method == HttpMethod.Get || method == HttpMethod.Head
            || retryPolicy == MutationRetryPolicy.HeaderReplay;

        Exception? lastError = null;

        for (var attempt = 0; attempt < _maxRetries; attempt++)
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
            else if (!retryAllowed)
            {
                // HttpClient sends a request without content again on its own when a kept
                // connection turns out to be closed. One with content goes out once.
                request.Content = new ByteArrayContent(Array.Empty<byte>());
            }

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // A cancelled token is the caller's decision, not a transient fault.
                throw;
            }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
            {
                lastError = new SeatLayerConnectionException(
                    $"Request to {method} {path} failed: {error.Message}", error);

                if (retryAllowed && attempt < _maxRetries - 1)
                {
                    await DelayAsync(Jitter(attempt), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                throw lastError;
            }

            using (response)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    return (response.StatusCode, content);
                }

                // A proxy or WAF can answer with HTML; that must not become a parse crash
                // that hides the real status from the caller.
                var errorBody = Json.TryToDictionary(content);
                var requestId = response.Headers.TryGetValues("X-Request-ID", out var ids)
                    ? ids.FirstOrDefault()
                    : null;
                var retryAfter = ParseRetryAfter(response, errorBody);
                var status = (int)response.StatusCode;

                if (retryAllowed && IsRetryable(status) && attempt < _maxRetries - 1
                    && RetryDelay(status, attempt, retryAfter) is { } wait)
                {
                    await DelayAsync(wait, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                throw SeatLayerException.FromResponse(status, errorBody, requestId, retryAfter ?? 1.0);
            }
        }

        throw lastError ?? new SeatLayerConnectionException("Request failed with no attempts made.", null);
    }

    internal Task<IReadOnlyDictionary<string, object?>> GetAsync(
        string path, IDictionary<string, string?>? query = null, CancellationToken cancellationToken = default)
        => SendAsync(HttpMethod.Get, path, query, cancellationToken: cancellationToken);

    /// <summary>
    /// A read whose success body is CSV, returned as raw text instead of decoded JSON.
    /// Errors still arrive as JSON and map to the usual exceptions; reads keep their retries.
    /// </summary>
    internal async Task<string> GetCsvAsync(
        string path, IDictionary<string, string?>? query = null, CancellationToken cancellationToken = default)
    {
        var (_, content) = await SendRawAsync(
            HttpMethod.Get, path, query, null, null, MutationRetryPolicy.None, "text/csv", cancellationToken)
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
            MutationRetryPolicy.HeaderReplay, cancellationToken);

    internal Task<IReadOnlyDictionary<string, object?>> MutationWithHeaderReplayAsync(
        HttpMethod method, string path, object? body = null, string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
        => MutationWithHeaderReplayAsync(method, path, body, idempotencyKey, null, cancellationToken);

    internal Task<IReadOnlyDictionary<string, object?>> MutationWithHeaderReplayAsync(
        HttpMethod method, string path, object? body, string? idempotencyKey,
        IDictionary<string, string?>? query, CancellationToken cancellationToken)
        => SendCoreAsync(
            method, path, query, body, idempotencyKey,
            MutationRetryPolicy.HeaderReplay, cancellationToken);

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

    /// <summary>
    /// Retry only what is safe to retry. 429 and 5xx are transient by definition; a 4xx
    /// is the API saying the request itself is wrong, and retrying only burns rate-limit
    /// budget and delays the error the caller needs to see.
    /// </summary>
    private static bool IsRetryable(int status)
        => status is 429 or 408 || (status >= 500 && status < 600);

    /// <summary>
    /// Exponential with full jitter, so a fleet of workers limited at the same moment does
    /// not retry in lockstep and re-limit itself.
    /// </summary>
    private static TimeSpan Jitter(int attempt)
        => TimeSpan.FromSeconds(Random.Shared.NextDouble() * Math.Min(8.0, 0.25 * Math.Pow(2, attempt)));

    /// <summary>
    /// How long to wait before the next attempt, or null when the server asked for more than
    /// the client waits: an earlier attempt could not succeed.
    /// </summary>
    private static TimeSpan? RetryDelay(int status, int attempt, double? retryAfter)
    {
        if (retryAfter is not { } seconds)
        {
            return status == 429 ? TimeSpan.FromSeconds(1) : Jitter(attempt);
        }

        var longest = status == 429 ? MaxRateLimitWait : MaxUnavailableWait;
        return seconds <= longest ? TimeSpan.FromSeconds(seconds) : null;
    }

    private static Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        => delay <= TimeSpan.Zero ? Task.CompletedTask : Task.Delay(delay, cancellationToken);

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
