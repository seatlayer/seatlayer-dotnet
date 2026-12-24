namespace SeatLayer;

/// <summary>Changes an event's group booking settings. A setting left out stays as it is.</summary>
public sealed class EventGroupBookingsUpdateRequest
{
    private Assigned<int?> _firstPaymentPercent;

    /// <summary>Whether groups can book.</summary>
    public bool? Enabled { get; set; }

    /// <summary>Smallest group: 2 to 100.</summary>
    public int? MinSeats { get; set; }

    /// <summary>Largest group: 2 to 100.</summary>
    public int? MaxSeats { get; set; }

    /// <summary>
    /// Percent to pay when booking, 1 to 99, or null when a group pays for every seat at once.
    /// </summary>
    public int? FirstPaymentPercent
    {
        get => _firstPaymentPercent.Value;
        set => _firstPaymentPercent = new(value);
    }

    /// <summary>How many days before the event the last day to pay is: 1 to 365.</summary>
    public int? PayByDays { get; set; }

    /// <summary>Most seats all groups together keep unpaid: 0 to 5,000.</summary>
    public int? MaxUnpaidSeats { get; set; }

    internal Dictionary<string, object?> ToBody()
    {
        // Body.Of drops nulls, but null has a meaning here.
        var body = Body.Of(
            ("enabled", Enabled), ("minSeats", MinSeats), ("maxSeats", MaxSeats),
            ("payByDays", PayByDays), ("maxUnpaidSeats", MaxUnpaidSeats));
        _firstPaymentPercent.AddTo(body, "firstPaymentPercent");
        return body;
    }
}

/// <summary>Cursor paging for the tickets let in at the door.</summary>
public sealed class EventCheckInListRequest
{
    /// <summary>The <c>nextCursor</c> of the page before.</summary>
    public string? Cursor { get; set; }

    /// <summary>Page size. Defaults to 25 and is capped at 100.</summary>
    public int? Limit { get; set; }

    internal Dictionary<string, string?> ToQuery() => new()
    {
        ["cursor"] = Cursor,
        ["limit"] = Limit?.ToString(),
    };
}

// Group bookings, where one leader's group pays for its seats, and check-ins at the door.
// The rest of EventsService is in Services.cs.
public sealed partial class EventsService
{
    /// <summary>Reads the event's group booking settings.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveEventGroupBookingsAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/group-bookings",
            null,
            cancellationToken);

    /// <summary>
    /// Changes the event's group booking settings. A setting left out stays as it is.
    /// Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> UpdateEventGroupBookingsAsync(
        string eventKey, EventGroupBookingsUpdateRequest request,
        CancellationToken cancellationToken = default)
        => _client.PutAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/group-bookings",
            request.ToBody(),
            cancellationToken);

    /// <summary>Lists the event's groups with what is paid and still to pay.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListEventGroupsAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/group-bookings/groups",
            null,
            cancellationToken);

    /// <summary>Emails a group's leader a new link and ends the old one. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> SendGroupLeaderLinkAsync(
        string eventKey, string groupId, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/group-bookings/groups/{SeatLayerClient.Escape(groupId)}/new-link",
            null,
            null,
            cancellationToken);

    /// <summary>Lists the tickets let in at the door, newest first.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListEventCheckInsAsync(
        string eventKey, EventCheckInListRequest? request = null,
        CancellationToken cancellationToken = default)
        => _client.GetAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/check-ins",
            (request ?? new()).ToQuery(),
            cancellationToken);
}
