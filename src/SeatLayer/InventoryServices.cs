using System.Text.Json.Serialization;

namespace SeatLayer;

/// <summary>Asks SeatLayer to choose the objects.</summary>
public sealed class BestAvailableRequest
{
    /// <summary>How many to pick. Clamped to the server maximum rather than rejected.</summary>
    public int Qty { get; set; }

    /// <summary>Restrict to one price category.</summary>
    public string? CategoryKey { get; set; }

    /// <summary>Restrict to one zone. An unknown zone answers 422, never silently ignored.</summary>
    public string? ZoneId { get; set; }

    /// <summary>Overrides the event's checkout window. Ignored when booking outright.</summary>
    public long? TtlMs { get; set; }

    /// <summary>Required when booking outright, so the sale can be reconciled.</summary>
    public string? BookingRef { get; set; }

    /// <summary>Optional caller key forwarded to the API; it does not enable automatic retries.</summary>
    public string? IdempotencyKey { get; set; }

    /// <summary>Private allocation channels whose inventory this sale may use.</summary>
    public IEnumerable<string>? ChannelIds { get; set; }

    /// <summary>Explicit privileged override for allocation restrictions.</summary>
    public bool? IgnoreChannelRestrictions { get; set; }

    /// <summary>Audit reason for channel use or a privileged override.</summary>
    public string? Reason { get; set; }

    /// <summary>Picks objects close to these ones: 1 to 10 labels.</summary>
    public IEnumerable<string>? NearLabels { get; set; }

    /// <summary>Starts from the aisle.</summary>
    public bool? PreferAisle { get; set; }

    /// <summary>Only objects with at least one of these accessibility needs, such as <c>wheelchair</c>.</summary>
    public IEnumerable<string>? Accessibility { get; set; }
}

/// <summary>Full public hold request, including variable-capacity selections.</summary>
public sealed class HoldRequest
{
    /// <summary>Simple object labels to hold.</summary>
    public IEnumerable<string>? Labels { get; set; }

    /// <summary>Tier and quantity-aware selections.</summary>
    public IEnumerable<IDictionary<string, object?>>? Selections { get; set; }

    /// <summary>Checkout lifetime override.</summary>
    public long? TtlMs { get; set; }

    /// <summary>Active hold to atomically replace.</summary>
    public string? ReplaceHoldId { get; set; }

    /// <summary>Private channels whose inventory may be used.</summary>
    public IEnumerable<string>? ChannelIds { get; set; }

    /// <summary>Explicit privileged allocation override.</summary>
    public bool? IgnoreChannelRestrictions { get; set; }

    /// <summary>Audit reason.</summary>
    public string? Reason { get; set; }

    /// <summary>Optional caller key; it does not enable automatic retries.</summary>
    public string? IdempotencyKey { get; set; }
}

/// <summary>Full booking request for a hold, labels, or both.</summary>
public sealed class BookRequest
{
    /// <summary>Active hold to convert into a booking.</summary>
    public string? HoldId { get; set; }

    /// <summary>Labels to book directly or alongside the hold.</summary>
    public IEnumerable<string>? Labels { get; set; }

    /// <summary>Required stable sale reference.</summary>
    public required string BookingRef { get; set; }

    /// <summary>Private channels whose inventory may be used.</summary>
    public IEnumerable<string>? ChannelIds { get; set; }

    /// <summary>Explicit privileged allocation override.</summary>
    public bool? IgnoreChannelRestrictions { get; set; }

    /// <summary>Audit reason.</summary>
    public string? Reason { get; set; }

    /// <summary>
    /// Books seats set aside with <see cref="InventoryService.BlockBestAvailableAsync"/>. Send it with
    /// <see cref="Labels"/> and without <see cref="HoldId"/>.
    /// </summary>
    public string? BlockRef { get; set; }

    /// <summary>Optional caller key; it does not enable automatic retries.</summary>
    public string? IdempotencyKey { get; set; }
}

/// <summary>Filters and paging for booking lifecycle records.</summary>
public sealed class BookingListRequest
{
    /// <summary>Searches stable booking references.</summary>
    public string? Query { get; set; }

    /// <summary>Restricts results to one lifecycle state.</summary>
    public string? State { get; set; }

    /// <summary>Page size.</summary>
    public int? Limit { get; set; }

    /// <summary>Continues a previous page.</summary>
    public string? Cursor { get; set; }

    /// <summary>A sales channel's id, or <c>public</c> for seats sold with no channel.</summary>
    public string? Channel { get; set; }

    /// <summary>Booked at or after this time, in epoch milliseconds.</summary>
    public long? From { get; set; }

    /// <summary>Booked before this time, in epoch milliseconds.</summary>
    public long? To { get; set; }

    internal Dictionary<string, string?> ToQuery() => new()
    {
        ["q"] = Query,
        ["state"] = State,
        ["limit"] = Limit?.ToString(),
        ["cursor"] = Cursor,
        ["channel"] = Channel,
        ["from"] = From?.ToString(),
        ["to"] = To?.ToString(),
    };
}

/// <summary>Picks the best free objects to block.</summary>
public sealed class BlockBestAvailableRequest
{
    /// <summary>How many objects to block.</summary>
    public required int Qty { get; set; }

    /// <summary>When the block ends, in epoch milliseconds.</summary>
    public required long ReleaseAt { get; set; }

    /// <summary>
    /// Your own reference, up to 160 characters. Send it with the labels to book these seats later.
    /// </summary>
    public required string BlockRef { get; set; }

    /// <summary>Only this category.</summary>
    public string? CategoryKey { get; set; }

    /// <summary>Only this zone.</summary>
    public string? ZoneId { get; set; }

    /// <summary>Objects to sit near: 1 to 10 labels.</summary>
    public IEnumerable<string>? NearLabels { get; set; }

    /// <summary>Whether to prefer seats on an aisle.</summary>
    public bool? PreferAisle { get; set; }

    /// <summary>Only objects with at least one of these accessibility needs, such as <c>wheelchair</c>.</summary>
    public IEnumerable<string>? Accessibility { get; set; }

    /// <summary>Sales channels to pick from.</summary>
    public IEnumerable<string>? ChannelIds { get; set; }

    /// <summary>Whether to pick from every channel.</summary>
    public bool? IgnoreChannelRestrictions { get; set; }

    /// <summary>Reason kept in the event log.</summary>
    public string? Reason { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(
            ("qty", Qty), ("releaseAt", ReleaseAt), ("blockRef", BlockRef),
            ("categoryKey", CategoryKey), ("zoneId", ZoneId), ("nearLabels", NearLabels?.ToList()),
            ("preferAisle", PreferAisle), ("accessibility", Accessibility?.ToList()),
            ("channelIds", ChannelIds?.ToList()),
            ("ignoreChannelRestrictions", IgnoreChannelRestrictions), ("reason", Reason));
}

/// <summary>Puts booked objects up for resale.</summary>
public sealed class PutUpForResaleRequest
{
    /// <summary>Object labels: 1 to 500.</summary>
    public required IEnumerable<string> Objects { get; set; }

    /// <summary>Your own listing id; the API makes one when it is left out.</summary>
    public string? ListingId { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("objects", Objects.ToList()), ("listingId", ListingId));
}

/// <summary>Checkpoint and page size for booking and cancellation activity.</summary>
public sealed class BookingChangeListRequest
{
    /// <summary>The <c>checkpoint</c> or <c>nextAfter</c> of an earlier answer.</summary>
    public long? After { get; set; }

    /// <summary>Page size, capped at 200.</summary>
    public int? Limit { get; set; }

    internal Dictionary<string, string?> ToQuery() => new()
    {
        ["after"] = After?.ToString(),
        ["limit"] = Limit?.ToString(),
    };
}

/// <summary>
/// Holds, booking, blocking and availability.
/// </summary>
/// <remarks>
/// <para>Two complete flows, both first-class:</para>
/// <code>
/// browser holds → RetrieveHoldAsync for authoritative pricing → charge → BookAsync(holdId)
/// backend books labels directly — box office, phone sales, comps
/// </code>
/// <para>
/// Never price from what the browser tells you. <see cref="RetrieveHoldAsync"/> is the
/// authoritative answer, which is why it is a separate call.
/// </para>
/// </remarks>
public sealed class InventoryService
{
    private readonly SeatLayerClient _client;

    internal InventoryService(SeatLayerClient client) => _client = client;

    private static string Path(string eventKey, string suffix)
        => $"/v1/events/{SeatLayerClient.Escape(eventKey)}{suffix}";

    /// <summary>
    /// Every hold carries a key of its own in the body, so a repeat of a try that already held
    /// the objects answers with that hold.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, object?>> SendHoldAsync(
        string path, Dictionary<string, object?> body, string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        body["idempotencyKey"] = Guid.NewGuid().ToString();
        var (result, _) = await _client.PostSafeToRepeatAsync(path, body, idempotencyKey, cancellationToken)
            .ConfigureAwait(false);
        return result;
    }

    /// <summary>
    /// A booking is made once per booking reference, however often it arrives. When a try
    /// before this answer already made it, <c>booked</c> still names its objects.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, object?>> SendBookingAsync(
        string path, Dictionary<string, object?> body, string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var (result, isRepeated) = await _client.PostSafeToRepeatAsync(
            path, body, idempotencyKey, cancellationToken).ConfigureAwait(false);
        if (!isRepeated || !result.TryGetValue("alreadyBooked", out var value)
            || value is not IEnumerable<object?> alreadyBooked)
        {
            return result;
        }

        var booked = result.TryGetValue("booked", out var list) ? list as IEnumerable<object?> : null;
        return new Dictionary<string, object?>(result)
        {
            ["booked"] = (booked ?? Array.Empty<object?>()).Concat(alreadyBooked).ToList(),
        };
    }

    /// <summary>Reserves the named objects.</summary>
    public Task<IReadOnlyDictionary<string, object?>> HoldAsync(
        string eventKey,
        IEnumerable<string> labels,
        long? ttlMs = null,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default,
        IEnumerable<string>? channelIds = null,
        bool? ignoreChannelRestrictions = null,
        string? reason = null)
        => SendHoldAsync(
            Path(eventKey, "/hold"),
            Body.Of(
                ("labels", labels.ToList()), ("ttlMs", ttlMs),
                ("channelIds", channelIds?.ToList()),
                ("ignoreChannelRestrictions", ignoreChannelRestrictions), ("reason", reason)),
            idempotencyKey,
            cancellationToken);

    /// <summary>Reserves labels or tier/quantity-aware selections.</summary>
    public Task<IReadOnlyDictionary<string, object?>> HoldAsync(
        string eventKey, HoldRequest request, CancellationToken cancellationToken = default)
    {
        var path = Path(eventKey, "/hold");
        var body = Body.Of(
            ("labels", request.Labels?.ToList()),
            ("selections", request.Selections?.ToList()),
            ("ttlMs", request.TtlMs),
            ("replaceHoldId", request.ReplaceHoldId),
            ("channelIds", request.ChannelIds?.ToList()),
            ("ignoreChannelRestrictions", request.IgnoreChannelRestrictions),
            ("reason", request.Reason));
        // The API cannot recognise a repeated replacement: the first one ended the old hold.
        return request.ReplaceHoldId is null
            ? SendHoldAsync(path, body, request.IdempotencyKey, cancellationToken)
            : _client.PostAsync(path, body, request.IdempotencyKey, cancellationToken);
    }

    /// <summary>
    /// Picks the best free objects and holds them.
    /// </summary>
    /// <remarks>
    /// The picker is the one the buyer widget uses, so a phone order and a web order get
    /// the same answer for the same inventory.
    /// </remarks>
    public Task<IReadOnlyDictionary<string, object?>> HoldBestAvailableAsync(
        string eventKey, BestAvailableRequest request, CancellationToken cancellationToken = default)
        => SendHoldAsync(
            Path(eventKey, "/best-available"),
            Body.Of(
                ("qty", request.Qty), ("categoryKey", request.CategoryKey),
                ("zoneId", request.ZoneId), ("ttlMs", request.TtlMs),
                ("channelIds", request.ChannelIds?.ToList()),
                ("ignoreChannelRestrictions", request.IgnoreChannelRestrictions),
                ("reason", request.Reason),
                ("nearLabels", request.NearLabels?.ToList()), ("preferAisle", request.PreferAisle),
                ("accessibility", request.Accessibility?.ToList())),
            request.IdempotencyKey,
            cancellationToken);

    /// <summary>
    /// Picks and books in one call — the box-office shape.
    /// </summary>
    /// <remarks>
    /// Prefer this over hold-then-book when payment is already taken: a failure between
    /// two calls would strand inventory until the TTL expired.
    /// </remarks>
    /// <exception cref="ArgumentException"><c>BookingRef</c> was not supplied.</exception>
    public Task<IReadOnlyDictionary<string, object?>> BookBestAvailableAsync(
        string eventKey, BestAvailableRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.BookingRef))
        {
            // Caught here rather than as a 400 after a round-trip.
            throw new ArgumentException(
                "BookingRef is required when booking best available, so the sale can be reconciled.",
                nameof(request));
        }

        return _client.PostAsync(
            Path(eventKey, "/best-available-book"),
            Body.Of(
                ("qty", request.Qty), ("bookingRef", NormalizeBookingRef(request.BookingRef)),
                ("categoryKey", request.CategoryKey), ("zoneId", request.ZoneId),
                ("channelIds", request.ChannelIds?.ToList()),
                ("ignoreChannelRestrictions", request.IgnoreChannelRestrictions),
                ("reason", request.Reason),
                ("nearLabels", request.NearLabels?.ToList()), ("preferAisle", request.PreferAisle),
                ("accessibility", request.Accessibility?.ToList())),
            request.IdempotencyKey,
            cancellationToken);
    }

    /// <summary>
    /// Pushes an active hold's expiry out by a fresh window before it lapses.
    /// </summary>
    /// <remarks>
    /// Use this rather than release-and-re-hold when an order takes longer than the
    /// checkout window — invoiced sales, a phone order on hold. Releasing first hands the
    /// seats to whoever is racing for them in between. A hold that is gone, expired, or at
    /// its renewal cap answers 409 <c>cannot_extend</c>.
    /// </remarks>
    public Task<IReadOnlyDictionary<string, object?>> ExtendHoldAsync(
        string eventKey, string holdId, long? ttlMs = null, CancellationToken cancellationToken = default,
        IEnumerable<string>? channelIds = null,
        bool? ignoreChannelRestrictions = null,
        string? reason = null)
        => _client.PostAsync(
            Path(eventKey, "/extend"),
            Body.Of(
                ("holdId", holdId), ("ttlMs", ttlMs), ("channelIds", channelIds?.ToList()),
                ("ignoreChannelRestrictions", ignoreChannelRestrictions), ("reason", reason)),
            null,
            cancellationToken);

    /// <summary>Authoritative items and prices. Charge from this, not the browser.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveHoldAsync(
        string eventKey, string holdId, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            Path(eventKey, $"/holds/{SeatLayerClient.Escape(holdId)}"), null, cancellationToken);

    /// <summary>Frees held objects before the TTL expires.</summary>
    /// <remarks>
    /// Releasing the same hold again changes nothing. After a try whose answer got lost,
    /// <c>released</c> can be empty.
    /// </remarks>
    public async Task<IReadOnlyDictionary<string, object?>> ReleaseAsync(
        string eventKey, IEnumerable<string> labels, string holdId,
        CancellationToken cancellationToken = default)
    {
        var (result, _) = await _client.PostSafeToRepeatAsync(
            Path(eventKey, "/release"),
            Body.Of(("labels", labels.ToList()), ("holdId", holdId)),
            null,
            cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <summary>Books a previously held selection.</summary>
    public Task<IReadOnlyDictionary<string, object?>> BookAsync(
        string eventKey, string holdId, string bookingRef,
        string? idempotencyKey = null, CancellationToken cancellationToken = default,
        IEnumerable<string>? channelIds = null,
        bool? ignoreChannelRestrictions = null,
        string? reason = null)
        => SendBookingAsync(
            Path(eventKey, "/book"),
            Body.Of(
                ("holdId", holdId), ("bookingRef", NormalizeBookingRef(bookingRef)),
                ("channelIds", channelIds?.ToList()),
                ("ignoreChannelRestrictions", ignoreChannelRestrictions), ("reason", reason)),
            idempotencyKey,
            cancellationToken);

    /// <summary>Books a hold, labels, or both using the complete public request.</summary>
    public Task<IReadOnlyDictionary<string, object?>> BookAsync(
        string eventKey, BookRequest request, CancellationToken cancellationToken = default)
        => SendBookingAsync(
            Path(eventKey, "/book"),
            Body.Of(
                ("holdId", request.HoldId), ("labels", request.Labels?.ToList()),
                ("bookingRef", NormalizeBookingRef(request.BookingRef)),
                ("channelIds", request.ChannelIds?.ToList()),
                ("ignoreChannelRestrictions", request.IgnoreChannelRestrictions),
                ("reason", request.Reason), ("blockRef", request.BlockRef)),
            request.IdempotencyKey,
            cancellationToken);

    /// <summary>Books labels outright, with no prior hold.</summary>
    public Task<IReadOnlyDictionary<string, object?>> BookLabelsAsync(
        string eventKey, IEnumerable<string> labels, string bookingRef,
        string? idempotencyKey = null, CancellationToken cancellationToken = default,
        IEnumerable<string>? channelIds = null,
        bool? ignoreChannelRestrictions = null,
        string? reason = null)
        => SendBookingAsync(
            Path(eventKey, "/book"),
            Body.Of(
                ("labels", labels.ToList()), ("bookingRef", NormalizeBookingRef(bookingRef)),
                ("channelIds", channelIds?.ToList()),
                ("ignoreChannelRestrictions", ignoreChannelRestrictions), ("reason", reason)),
            idempotencyKey,
            cancellationToken);

    /// <summary>Books named objects as a box-office sale.</summary>
    public Task<IReadOnlyDictionary<string, object?>> BoxOfficeBookAsync(
        string eventKey, IEnumerable<string> labels, string bookingRef,
        string? idempotencyKey = null, CancellationToken cancellationToken = default)
        => SendBookingAsync(
            Path(eventKey, "/box-book"),
            Body.Of(("labels", labels.ToList()), ("bookingRef", NormalizeBookingRef(bookingRef))),
            idempotencyKey,
            cancellationToken);

    /// <summary>Reverses a booking. Requires a key with cancel authority.</summary>
    public Task<IReadOnlyDictionary<string, object?>> UnbookAsync(
        string eventKey, IEnumerable<string> labels, string bookingRef,
        CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, "/unbook"),
            Body.Of(("labels", labels.ToList()), ("bookingRef", NormalizeBookingRef(bookingRef))),
            null,
            cancellationToken);

    /// <summary>
    /// Holds inventory back from sale (house seats, production holds). The reason is kept in the
    /// event's log, up to 280 characters.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> BlockAsync(
        string eventKey, IEnumerable<string> labels, CancellationToken cancellationToken = default,
        long? releaseAt = null, string? reason = null)
        => _client.PostAsync(
            Path(eventKey, "/block"),
            Body.Of(("labels", labels.ToList()), ("releaseAt", releaseAt), ("reason", reason)),
            null,
            cancellationToken);

    /// <summary>Returns blocked objects to sale.</summary>
    public Task<IReadOnlyDictionary<string, object?>> UnblockAsync(
        string eventKey, IEnumerable<string> labels, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, "/unblock"), Body.Of(("labels", labels.ToList())), null, cancellationToken);

    /// <summary>Returns every blocked object in an event to sale.</summary>
    public Task<IReadOnlyDictionary<string, object?>> UnblockAllAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.PostAsync(Path(eventKey, "/unblock-all"), null, null, cancellationToken);

    /// <summary>
    /// Picks the best free objects and blocks them until a set time. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> BlockBestAvailableAsync(
        string eventKey, BlockBestAvailableRequest request,
        CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, "/best-available-block"), request.ToBody(), null, cancellationToken);

    /// <summary>Reads per-object availability rules.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveAvailabilityAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(Path(eventKey, "/availability"), null, cancellationToken);

    /// <summary>Replaces per-object availability rules.</summary>
    public Task<IReadOnlyDictionary<string, object?>> UpdateAvailabilityAsync(
        string eventKey, IDictionary<string, object?> rules, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, "/availability"), Body.Of(("rules", rules)), null, cancellationToken);

    /// <summary>Lists one page of booking lifecycle records, newest first.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListBookingsAsync(
        string eventKey,
        BookingListRequest? request = null,
        CancellationToken cancellationToken = default)
        => _client.GetAsync(
            Path(eventKey, "/bookings"),
            (request ?? new BookingListRequest()).ToQuery(),
            cancellationToken);

    /// <summary>Retrieves a booking lifecycle by its stable reference.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveBookingAsync(
        string eventKey, string bookingRef, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            Path(eventKey, $"/bookings/{SeatLayerClient.Escape(NormalizeBookingRef(bookingRef))}"),
            null,
            cancellationToken);

    /// <summary>Puts booked objects up for resale. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> PutUpForResaleAsync(
        string eventKey, PutUpForResaleRequest request,
        CancellationToken cancellationToken = default)
        => _client.PutAsync(
            Path(eventKey, "/actions/put-up-for-resale"), request.ToBody(), cancellationToken);

    /// <summary>Takes objects off the resale market. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RemoveFromResaleAsync(
        string eventKey, IEnumerable<string> objects, CancellationToken cancellationToken = default)
        => _client.PutAsync(
            Path(eventKey, "/actions/remove-from-resale"),
            Body.Of(("objects", objects.ToList())),
            cancellationToken);

    /// <summary>Lists the objects on the resale market now.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListResaleListingsAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(Path(eventKey, "/resale-listings"), null, cancellationToken);

    /// <summary>Counts the resale market, and the seats resold since a time.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveResaleSummaryAsync(
        string eventKey, long? since = null, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            Path(eventKey, "/resale-summary"),
            new Dictionary<string, string?> { ["since"] = since?.ToString() },
            cancellationToken);

    /// <summary>
    /// Lists booking and cancellation activity after a checkpoint, oldest first. Keep the
    /// <c>checkpoint</c> of one answer and send it as <c>After</c> the next time to read only what
    /// is new.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> ListBookingChangesAsync(
        string eventKey, BookingChangeListRequest? request = null,
        CancellationToken cancellationToken = default)
        => _client.GetAsync(
            Path(eventKey, "/booking-changes"), (request ?? new()).ToQuery(), cancellationToken);

    private static string NormalizeBookingRef(string? bookingRef)
    {
        var value = bookingRef?.Trim();
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentException(
                "bookingRef is required and must be a non-empty stable reference.",
                nameof(bookingRef));
        }

        return value;
    }
}

/// <summary>
/// A workspace or a chart named by your own id. It is made when there is none yet.
/// </summary>
public sealed class DesignerOwnId
{
    /// <summary>Your own id for it.</summary>
    public required string ExternalRef { get; set; }

    /// <summary>Its name when it is made. Left out: <c>ExternalRef</c>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }
}

/// <summary>Who a designer session is for, by your own id.</summary>
public sealed class DesignerPerson
{
    /// <summary>Your own id for the person, never a name or an email address.</summary>
    public required string ExternalRef { get; set; }
}

/// <summary>Full authority and feature request for a designer session.</summary>
public sealed class DesignerSessionRequest
{
    /// <summary>Workspace containing the chart, by SeatLayer's id. Set this or <see cref="Workspace"/>.</summary>
    public string? WorkspaceId { get; set; }

    /// <summary>Workspace containing the chart, by your own id.</summary>
    public DesignerOwnId? Workspace { get; set; }

    /// <summary>Chart to open, by SeatLayer's id. Set this or <see cref="Chart"/>.</summary>
    public string? ChartId { get; set; }

    /// <summary>Chart to open, by your own id in the workspace.</summary>
    public DesignerOwnId? Chart { get; set; }

    /// <summary>Who the session is for. Copilot shows only with it.</summary>
    public DesignerPerson? Person { get; set; }

    /// <summary>Exact browser origin allowed to consume the token.</summary>
    public required string AllowedOrigin { get; set; }

    /// <summary>read-only, edit, or publish.</summary>
    public string? Authority { get; set; }

    /// <summary>Legacy publication flag, reconciled by the server with Authority.</summary>
    public bool? CanPublish { get; set; }

    /// <summary>normal or safe.</summary>
    public string? Mode { get; set; }

    /// <summary>Safe-mode editing restrictions.</summary>
    public IDictionary<string, bool>? SafeModeOptions { get; set; }

    /// <summary>Requested feature policy inputs.</summary>
    public IDictionary<string, object?>? Features { get; set; }

    /// <summary>Requested lifetime from 300 to 14,400 seconds.</summary>
    public int? ExpiresInSeconds { get; set; }

    /// <summary>The Designer's language, for example <c>de</c>.</summary>
    public string? Locale { get; set; }
}

/// <summary>
/// Short-lived, origin-bound browser tokens.
/// </summary>
/// <remarks>
/// The governing rule: the SDK mints tokens, widgets consume them. Your secret key never
/// reaches a browser.
/// </remarks>
public sealed class SessionsService
{
    /// <summary>Capability granting read access to the control room.</summary>
    public const string CapabilityView = "event:view";

    /// <summary>Capability granting the ability to block and unblock inventory.</summary>
    public const string CapabilityBlock = "event:block";

    /// <summary>Capability granting changes to the event's categories.</summary>
    public const string CapabilityCategoriesManage = "event:categories:manage";

    /// <summary>Capability granting changes to how the event's tables are sold.</summary>
    public const string CapabilityTablesManage = "event:tables:manage";

    /// <summary>Capability granting the ability to reverse paid bookings.</summary>
    public const string CapabilityCancel = "event:cancel";

    /// <summary>Capability granting access to reports and the audit log.</summary>
    public const string CapabilityReports = "event:reports";

    /// <summary>Capability granting read-only channel visibility.</summary>
    public const string CapabilityChannelsView = "event:channels:view";
    /// <summary>Capability granting channel administration.</summary>
    public const string CapabilityChannelsManage = "event:channels:manage";
    /// <summary>Capability granting order reads.</summary>
    public const string CapabilityOrdersRead = "event:orders:read";
    /// <summary>Capability granting refunds.</summary>
    public const string CapabilityRefund = "event:refund";
    /// <summary>Capability granting ticket delivery.</summary>
    public const string CapabilityTicketsSend = "event:tickets:send";
    /// <summary>Capability granting door reads.</summary>
    public const string CapabilityDoorView = "event:door:view";
    /// <summary>Capability granting check-in writes.</summary>
    public const string CapabilityDoorCheckin = "event:door:checkin";
    /// <summary>Capability granting box-office actions.</summary>
    public const string CapabilityBoxOffice = "event:boxoffice";

    private readonly SeatLayerClient _client;

    internal SessionsService(SeatLayerClient client) => _client = client;

    /// <summary>
    /// Mints a manage-session token for the control room.
    /// </summary>
    /// <remarks>
    /// <paramref name="capabilities"/> is required here even though the API defaults
    /// omission to <c>event:view</c>. Making the grant explicit keeps browser authority
    /// reviewable and prevents future server defaults from changing client intent.
    /// </remarks>
    /// <exception cref="ArgumentException">No capabilities were supplied.</exception>
    public Task<IReadOnlyDictionary<string, object?>> CreateManageSessionAsync(
        string eventKey,
        string allowedOrigin,
        IEnumerable<string> capabilities,
        int? expiresInSeconds = null,
        CancellationToken cancellationToken = default,
        string? workspaceId = null)
    {
        var granted = capabilities?.ToList() ?? new List<string>();
        if (granted.Count == 0)
        {
            throw new ArgumentException(
                "capabilities is required: pass the smallest explicit set the page needs, e.g. "
                + "[SessionsService.CapabilityView].",
                nameof(capabilities));
        }

        return _client.PostAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/manage-sessions",
            Body.Of(
                ("allowedOrigin", allowedOrigin), ("capabilities", granted),
                ("expiresInSeconds", expiresInSeconds), ("workspaceId", workspaceId)),
            null,
            cancellationToken);
    }

    /// <summary>Revokes a manage token before it expires.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RevokeManageSessionAsync(
        string eventKey, string sessionId, CancellationToken cancellationToken = default)
        => _client.DeleteAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/manage-sessions/{SeatLayerClient.Escape(sessionId)}",
            cancellationToken);

    /// <summary>
    /// Mints a designer token so an organiser can edit a chart inside your own UI.
    /// Requires a chart id that already exists — create or copy one first.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> CreateDesignerSessionAsync(
        string workspaceId,
        string chartId,
        string allowedOrigin,
        string? authority = null,
        string? mode = null,
        int? expiresInSeconds = null,
        CancellationToken cancellationToken = default)
        => _client.PostAsync(
            "/v1/designer/sessions",
            Body.Of(
                ("workspaceId", workspaceId), ("chartId", chartId), ("allowedOrigin", allowedOrigin),
                ("authority", authority), ("mode", mode), ("expiresInSeconds", expiresInSeconds)),
            null,
            cancellationToken);

    /// <summary>Mints a designer token with the complete safe-mode and feature request.</summary>
    public Task<IReadOnlyDictionary<string, object?>> CreateDesignerSessionAsync(
        DesignerSessionRequest request, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            "/v1/designer/sessions",
            Body.Of(
                ("workspaceId", request.WorkspaceId), ("workspace", request.Workspace),
                ("chartId", request.ChartId), ("chart", request.Chart),
                ("person", request.Person),
                ("allowedOrigin", request.AllowedOrigin), ("authority", request.Authority),
                ("canPublish", request.CanPublish), ("mode", request.Mode),
                ("safeModeOptions", request.SafeModeOptions), ("features", request.Features),
                ("expiresInSeconds", request.ExpiresInSeconds), ("locale", request.Locale)),
            null,
            cancellationToken);

    /// <summary>Revokes a designer token before it expires.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RevokeDesignerSessionAsync(
        string sessionId, CancellationToken cancellationToken = default)
        => _client.DeleteAsync(
            $"/v1/designer/sessions/{SeatLayerClient.Escape(sessionId)}", cancellationToken);
}

/// <summary>Webhook subscription management. To VERIFY a delivery, see <see cref="Webhook"/>.</summary>
public sealed class WebhooksService
{
    private readonly SeatLayerClient _client;

    internal WebhooksService(SeatLayerClient client) => _client = client;

    /// <summary>Lists webhook subscriptions.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListAsync(CancellationToken cancellationToken = default)
        => _client.GetAsync("/v1/webhooks", null, cancellationToken);

    /// <summary>Registers a subscription. The response carries the signing secret once.</summary>
    public Task<IReadOnlyDictionary<string, object?>> CreateAsync(
        string url, IEnumerable<string> events, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            "/v1/webhooks", Body.Of(("url", url), ("events", events.ToList())), null, cancellationToken);

    /// <summary>Updates a subscription.</summary>
    public Task<IReadOnlyDictionary<string, object?>> UpdateAsync(
        string webhookId, IDictionary<string, object?> fields, CancellationToken cancellationToken = default)
        => _client.PatchAsync($"/v1/webhooks/{SeatLayerClient.Escape(webhookId)}", fields, cancellationToken);

    /// <summary>Removes a subscription.</summary>
    public Task<IReadOnlyDictionary<string, object?>> DeleteAsync(
        string webhookId, CancellationToken cancellationToken = default)
        => _client.DeleteAsync($"/v1/webhooks/{SeatLayerClient.Escape(webhookId)}", cancellationToken);

    /// <summary>
    /// Sends a test delivery and reads what your address answered. A webhook that waits for its first
    /// test, or that SeatLayer paused after too many failures, turns on when the test works.
    /// Single-attempt.
    /// </summary>
    /// <remarks>
    /// This is <c>verifyWebhook</c> in the API reference. <see cref="Webhook"/> has the methods that
    /// check a delivery's signature.
    /// </remarks>
    public Task<IReadOnlyDictionary<string, object?>> SendTestAsync(
        string webhookId, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            $"/v1/webhooks/{SeatLayerClient.Escape(webhookId)}/verify", null, null, cancellationToken);

    /// <summary>
    /// Replaces a webhook's signing secret. The new secret is returned once; the webhook and its
    /// history stay as they are. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> RotateSecretAsync(
        string webhookId, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            $"/v1/webhooks/{SeatLayerClient.Escape(webhookId)}/rotate-secret",
            null,
            null,
            cancellationToken);

    /// <summary>Lists recent delivery attempts for a subscription.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListDeliveriesAsync(
        string webhookId, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            $"/v1/webhooks/{SeatLayerClient.Escape(webhookId)}/deliveries", null, cancellationToken);

    /// <summary>Lists recent delivery attempts with public status and time filters.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListDeliveriesAsync(
        string webhookId,
        int? limit,
        string? status,
        long? before,
        CancellationToken cancellationToken = default)
        => _client.GetAsync(
            $"/v1/webhooks/{SeatLayerClient.Escape(webhookId)}/deliveries",
            new Dictionary<string, string?>
            {
                ["limit"] = limit?.ToString(),
                ["status"] = status,
                ["before"] = before?.ToString(),
            },
            cancellationToken);

    /// <summary>Sends one stored delivery again, to its own webhook only. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ReplayDeliveryAsync(
        string webhookId, string deliveryId, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            $"/v1/webhooks/{SeatLayerClient.Escape(webhookId)}/deliveries/{SeatLayerClient.Escape(deliveryId)}/retry",
            null,
            null,
            cancellationToken);
}

/// <summary>Workspaces isolate one tenant's charts and events from another's.</summary>
public sealed class WorkspacesService
{
    private readonly SeatLayerClient _client;

    internal WorkspacesService(SeatLayerClient client) => _client = client;

    /// <summary>Lists the organisation's workspaces.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListAsync(CancellationToken cancellationToken = default)
        => _client.GetAsync("/v1/workspaces", null, cancellationToken);

    /// <summary>Provisions a workspace, typically one per tenant.</summary>
    public Task<IReadOnlyDictionary<string, object?>> CreateAsync(
        string name, string? externalRef = null, string? idempotencyKey = null,
        CancellationToken cancellationToken = default, string? defaultRegion = null)
        => _client.PostHeaderReplayAsync(
            "/v1/workspaces", Body.Of(("name", name), ("externalRef", externalRef), ("defaultRegion", defaultRegion)),
            idempotencyKey, cancellationToken);

    /// <summary>Retrieves one workspace.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveAsync(
        string workspaceId, CancellationToken cancellationToken = default)
        => _client.GetAsync($"/v1/workspaces/{SeatLayerClient.Escape(workspaceId)}", null, cancellationToken);

    /// <summary>
    /// Renames, re-references, or disables a workspace.
    /// </summary>
    /// <remarks>
    /// The organisation's default workspace cannot be disabled — the API answers 409
    /// <c>default_workspace_required</c>. Promote another one first.
    /// </remarks>
    public Task<IReadOnlyDictionary<string, object?>> UpdateAsync(
        string workspaceId, IDictionary<string, object?> fields, CancellationToken cancellationToken = default)
        => _client.PatchAsync(
            $"/v1/workspaces/{SeatLayerClient.Escape(workspaceId)}", fields, cancellationToken);

    /// <summary>Changes the default used only by Events created after this update.</summary>
    public Task<IReadOnlyDictionary<string, object?>> UpdateDefaultRegionAsync(
        string workspaceId, string defaultRegion, CancellationToken cancellationToken = default)
        => UpdateAsync(
            workspaceId,
            new Dictionary<string, object?> { ["defaultRegion"] = defaultRegion },
            cancellationToken);
}
