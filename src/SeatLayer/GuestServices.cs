namespace SeatLayer;

/// <summary>Guests to add or update.</summary>
public sealed class EventGuestsAddRequest
{
    /// <summary>The guests: 1 to 1,000.</summary>
    public required IEnumerable<EventGuestInput> Guests { get; set; }

    /// <summary>
    /// <c>email</c> or <c>none</c>: whether SeatLayer emails the guests this call adds their link.
    /// Left out, the event's own setting decides.
    /// </summary>
    public string? Send { get; set; }

    /// <summary>Optional key for exact server response replay.</summary>
    public string? IdempotencyKey { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("guests", Guests.Select(item => item.ToBody()).ToList()), ("send", Send));
}

/// <summary>Filters and cursor paging for an event's guests.</summary>
public sealed class EventGuestListRequest
{
    /// <summary>
    /// <c>invited</c>, <c>opened</c>, <c>chosen</c>, <c>cancelled</c>, or <c>not_chosen</c> for
    /// invited or opened.
    /// </summary>
    public string? Status { get; set; }

    /// <summary>Only guests of this group, any case.</summary>
    public string? Group { get; set; }

    /// <summary>
    /// Only guests from this source: an id, or a kind such as <c>api</c> or <c>file</c>.
    /// </summary>
    public string? Source { get; set; }

    /// <summary>Only the members of this party.</summary>
    public string? Party { get; set; }

    /// <summary>Part of a name, an email or a reference, or a whole seat.</summary>
    public string? Q { get; set; }

    /// <summary>Only guests whose seat changed at least once.</summary>
    public bool Changed { get; set; }

    /// <summary>Only guests whose seat your team gave.</summary>
    public bool GivenByTeam { get; set; }

    /// <summary>Only guests in a party of two or more.</summary>
    public bool InParty { get; set; }

    /// <summary><c>pending</c>: only guests whose seat has not reached their source yet.</summary>
    public string? BackInSource { get; set; }

    /// <summary>
    /// Only the guests of this partner; <c>any</c> for guests of any partner, <c>none</c> for your
    /// own.
    /// </summary>
    public string? Partner { get; set; }

    /// <summary>
    /// On a date of an event series: <c>all</c>, <c>some</c> or <c>none</c> of the dates the guest
    /// comes are chosen.
    /// </summary>
    public string? DatesChosen { get; set; }

    /// <summary>
    /// On a date of an event series: only guests who come this date, an event key or a
    /// <c>YYYY-MM-DD</c> day.
    /// </summary>
    public string? Date { get; set; }

    /// <summary>Page size. Defaults to 50 and is capped at 200.</summary>
    public int? Limit { get; set; }

    /// <summary>The <c>nextCursor</c> of the page before.</summary>
    public string? Cursor { get; set; }

    internal Dictionary<string, string?> ToQuery() => new()
    {
        ["status"] = Status,
        ["group"] = Group,
        ["source"] = Source,
        ["party"] = Party,
        ["q"] = Q,
        ["changed"] = Changed ? "1" : null,
        ["givenByTeam"] = GivenByTeam ? "1" : null,
        ["inParty"] = InParty ? "1" : null,
        ["backInSource"] = BackInSource,
        ["partner"] = Partner,
        ["datesChosen"] = DatesChosen,
        ["date"] = Date,
        ["limit"] = Limit?.ToString(),
        ["cursor"] = Cursor,
    };
}

/// <summary>
/// New details for a guest. A field left out stays as it is; an assigned null clears it.
/// </summary>
public sealed class EventGuestUpdateRequest
{
    private Assigned<string?> _phone;
    private Assigned<string?> _group;
    private Assigned<int?> _seatsAllowed;
    private Assigned<string?> _language;
    private Assigned<string?> _partner;
    private Assigned<IEnumerable<string>?> _dates;

    /// <summary>New name.</summary>
    public string? Name { get; set; }

    /// <summary>New email address.</summary>
    public string? Email { get; set; }

    /// <summary>New phone number, or null to clear it.</summary>
    public string? Phone
    {
        get => _phone.Value;
        set => _phone = new(value);
    }

    /// <summary>New group, or null for none.</summary>
    public string? Group
    {
        get => _group.Value;
        set => _group = new(value);
    }

    /// <summary>Seats the guest may choose, or null for the group's number.</summary>
    public int? SeatsAllowed
    {
        get => _seatsAllowed.Value;
        set => _seatsAllowed = new(value);
    }

    /// <summary>New language, or null for the event's.</summary>
    public string? Language
    {
        get => _language.Value;
        set => _language = new(value);
    }

    /// <summary>Your own text values. Only the ones sent change; null removes one.</summary>
    public IDictionary<string, string?>? Extra { get; set; }

    /// <summary>Partner id or name, or null to take the guest back.</summary>
    public string? Partner
    {
        get => _partner.Value;
        set => _partner = new(value);
    }

    /// <summary>On an event series, the dates the guest comes; null for every date.</summary>
    public IEnumerable<string>? Dates
    {
        get => _dates.Value;
        set => _dates = new(value);
    }

    internal Dictionary<string, object?> ToBody()
    {
        // Body.Of drops nulls, but null has a meaning here.
        var body = Body.Of(("name", Name), ("email", Email), ("extra", Extra));
        _phone.AddTo(body, "phone");
        _group.AddTo(body, "group");
        _seatsAllowed.AddTo(body, "seatsAllowed");
        _language.AddTo(body, "language");
        _partner.AddTo(body, "partner");
        _dates.AddTo(body, "dates");
        return body;
    }
}

/// <summary>The rows of a guest file.</summary>
public sealed class EventGuestsImportRequest
{
    /// <summary>
    /// Rows read from the file, with its columns matched to guest fields: up to 20,000.
    /// </summary>
    public required IEnumerable<EventGuestInput> Rows { get; set; }

    /// <summary>Whether to remove guests an earlier file added that these rows leave out.</summary>
    public bool? RemoveMissing { get; set; }

    /// <summary>
    /// <c>email</c> or <c>none</c>: whether SeatLayer emails the guests this call adds their link.
    /// Left out, the event's own setting decides.
    /// </summary>
    public string? Send { get; set; }

    /// <summary>Whether to only answer what the rows would do.</summary>
    public bool? DryRun { get; set; }

    /// <summary>The file's name, without a path.</summary>
    public string? FileName { get; set; }

    /// <summary>Optional key for exact server response replay.</summary>
    public string? IdempotencyKey { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(
            ("rows", Rows.Select(item => item.ToBody()).ToList()), ("removeMissing", RemoveMissing),
            ("send", Send), ("dryRun", DryRun), ("fileName", FileName));
}

/// <summary>A party of guests who choose together.</summary>
public sealed class EventGuestPartyCreateRequest
{
    /// <summary>The guests, 2 to 20, who have not chosen yet.</summary>
    public required IEnumerable<string> GuestIds { get; set; }

    /// <summary>The guest who chooses for everyone.</summary>
    public required string ChooserId { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("guestIds", GuestIds.ToList()), ("chooserId", ChooserId));
}

/// <summary>Names guests by id or by filter: one of the two.</summary>
public sealed class EventGuestTargetRequest
{
    /// <summary>These guests: 1 to 1,000.</summary>
    public IEnumerable<string>? GuestIds { get; set; }

    /// <summary>Every guest these filters find.</summary>
    public EventGuestFilter? Filter { get; set; }

    /// <summary>Optional key for exact server response replay.</summary>
    public string? IdempotencyKey { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("guestIds", GuestIds?.ToList()), ("filter", Filter?.ToBody()));
}

/// <summary>Names the guests who get seats, by id or by filter: one of the two.</summary>
public sealed class EventGuestsBestSeatsRequest
{
    /// <summary>These guests: 1 to 1,000.</summary>
    public IEnumerable<string>? GuestIds { get; set; }

    /// <summary>Every guest these filters find.</summary>
    public EventGuestFilter? Filter { get; set; }

    /// <summary>The <c>next</c> of the call before.</summary>
    public string? Cursor { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(
            ("guestIds", GuestIds?.ToList()), ("filter", Filter?.ToBody()), ("cursor", Cursor));
}

/// <summary>Gives guests to a partner, or takes them back.</summary>
public sealed class EventGuestsPartnerRequest
{
    /// <summary>The guests to give: 1 to 1,000.</summary>
    public required IEnumerable<string> GuestIds { get; set; }

    /// <summary>Partner id or name, or null to take the guests back.</summary>
    public required string? Partner { get; set; }

    /// <summary>Whether to only answer what would happen.</summary>
    public bool? DryRun { get; set; }

    /// <summary>Optional key for exact server response replay.</summary>
    public string? IdempotencyKey { get; set; }

    internal Dictionary<string, object?> ToBody()
    {
        // Body.Of drops nulls, but null has a meaning here.
        var body = Body.Of(("guestIds", GuestIds.ToList()), ("dryRun", DryRun));
        body["partner"] = Partner;
        return body;
    }
}

/// <summary>A hook address another tool sends guests to.</summary>
public sealed class EventGuestSourceCreateRequest
{
    /// <summary><c>hook</c>.</summary>
    public required string Kind { get; set; }

    /// <summary>
    /// How the tool proves a call is its own: <c>signature</c> (the default), <c>token</c> or
    /// <c>secret</c>.
    /// </summary>
    public string? Check { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("kind", Kind), ("check", Check));
}

/// <summary>Changes a guest source. A field left out stays as it is.</summary>
public sealed class EventGuestSourceUpdateRequest
{
    /// <summary><c>active</c> or <c>paused</c>.</summary>
    public string? State { get; set; }

    /// <summary><c>signature</c>, <c>token</c> or <c>secret</c>.</summary>
    public string? Check { get; set; }

    /// <summary>Where each guest field is in the tool's message.</summary>
    public EventGuestSourceMapping? Mapping { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("state", State), ("check", Check), ("mapping", Mapping?.ToBody()));
}

/// <summary>Filters for recent guest changes.</summary>
public sealed class GuestEventListRequest
{
    /// <summary>Only changes of this kind, such as <c>guest.seat_chosen</c>.</summary>
    public string? Event { get; set; }

    /// <summary>Only changes on this event.</summary>
    public string? EventKey { get; set; }

    /// <summary>How many. Defaults to 25 and is capped at 100.</summary>
    public int? Limit { get; set; }

    internal Dictionary<string, string?> ToQuery() => new()
    {
        ["event"] = Event,
        ["eventKey"] = EventKey,
        ["limit"] = Limit?.ToString(),
    };
}

/// <summary>A guest to add or update. A field left out keeps what the guest has.</summary>
public sealed class EventGuestInput
{
    private Assigned<string?> _phone;
    private Assigned<string?> _group;
    private Assigned<int?> _seatsAllowed;
    private Assigned<string?> _language;
    private Assigned<string?> _reference;
    private Assigned<string?> _party;
    private Assigned<string?> _partner;
    private Assigned<IEnumerable<string>?> _dates;

    /// <summary>The guest's name.</summary>
    public required string Name { get; set; }

    /// <summary>The guest's email address. The same email is the same guest.</summary>
    public required string Email { get; set; }

    /// <summary>Phone number, or null.</summary>
    public string? Phone
    {
        get => _phone.Value;
        set => _phone = new(value);
    }

    /// <summary>The group the guest belongs to, or null.</summary>
    public string? Group
    {
        get => _group.Value;
        set => _group = new(value);
    }

    /// <summary>Seats the guest may choose, 1 to 20; null for the group's number.</summary>
    public int? SeatsAllowed
    {
        get => _seatsAllowed.Value;
        set => _seatsAllowed = new(value);
    }

    /// <summary>Locale tag such as <c>ko</c> or <c>pt-BR</c>, or null.</summary>
    public string? Language
    {
        get => _language.Value;
        set => _language = new(value);
    }

    /// <summary>Your own id for the person. The same reference is the same guest.</summary>
    public string? Reference
    {
        get => _reference.Value;
        set => _reference = new(value);
    }

    /// <summary>Any text. Guests with the same text choose together, 2 to 20 people.</summary>
    public string? Party
    {
        get => _party.Value;
        set => _party = new(value);
    }

    /// <summary>Whether this guest chooses for the party.</summary>
    public bool? PartyChooser { get; set; }

    /// <summary>Seat labels your team chose for the guest.</summary>
    public IEnumerable<string>? Seats { get; set; }

    /// <summary>Up to 10 text values of your own.</summary>
    public IDictionary<string, string>? Extra { get; set; }

    /// <summary>Partner id or name to give the guest to.</summary>
    public string? Partner
    {
        get => _partner.Value;
        set => _partner = new(value);
    }

    /// <summary>
    /// On an event series, the dates the guest comes: event keys or <c>YYYY-MM-DD</c> days. Null
    /// for every date.
    /// </summary>
    public IEnumerable<string>? Dates
    {
        get => _dates.Value;
        set => _dates = new(value);
    }

    internal Dictionary<string, object?> ToBody()
    {
        // Body.Of drops nulls, but null has a meaning here.
        var body = Body.Of(
            ("name", Name), ("email", Email), ("partyChooser", PartyChooser),
            ("seats", Seats?.ToList()), ("extra", Extra));
        _phone.AddTo(body, "phone");
        _group.AddTo(body, "group");
        _seatsAllowed.AddTo(body, "seatsAllowed");
        _language.AddTo(body, "language");
        _reference.AddTo(body, "reference");
        _party.AddTo(body, "party");
        _partner.AddTo(body, "partner");
        _dates.AddTo(body, "dates");
        return body;
    }
}

/// <summary>Where one guest group may sit, and how many seats each guest chooses.</summary>
public sealed class EventGuestGroupRule
{
    private Assigned<long?> _opensAt;

    /// <summary>The group's name, or null for guests with no group.</summary>
    public required string? Group { get; set; }

    /// <summary>
    /// Category keys the group may sit in; empty for any open seat, null for not decided yet.
    /// </summary>
    public required IEnumerable<string>? SeatTypes { get; set; }

    /// <summary>Seats each guest of the group chooses, 1 to 20.</summary>
    public required int SeatsEach { get; set; }

    /// <summary>
    /// When the group's seat choice opens, in epoch milliseconds; null for the list's own time.
    /// </summary>
    public long? OpensAt
    {
        get => _opensAt.Value;
        set => _opensAt = new(value);
    }

    internal Dictionary<string, object?> ToBody()
    {
        // Body.Of drops nulls, but null has a meaning here.
        var body = Body.Of(("seatsEach", SeatsEach));
        body["group"] = Group;
        body["seatTypes"] = SeatTypes?.ToList();
        _opensAt.AddTo(body, "opensAt");
        return body;
    }
}

/// <summary>
/// Finds guests by the same filters as the guest list. Filters left out match everyone.
/// </summary>
public sealed class EventGuestFilter
{
    /// <summary>
    /// <c>invited</c>, <c>opened</c>, <c>chosen</c>, <c>cancelled</c>, or <c>not_chosen</c> for
    /// invited or opened.
    /// </summary>
    public string? Status { get; set; }

    /// <summary>Only guests of this group, any case.</summary>
    public string? Group { get; set; }

    /// <summary>
    /// Only guests from this source: an id, or a kind such as <c>api</c> or <c>file</c>.
    /// </summary>
    public string? Source { get; set; }

    /// <summary>Only the members of this party.</summary>
    public string? Party { get; set; }

    /// <summary>Part of a name, an email or a reference, or a whole seat.</summary>
    public string? Q { get; set; }

    /// <summary>Only guests whose seat changed at least once.</summary>
    public bool Changed { get; set; }

    /// <summary>Only guests whose seat your team gave.</summary>
    public bool GivenByTeam { get; set; }

    /// <summary>Only guests in a party of two or more.</summary>
    public bool InParty { get; set; }

    /// <summary><c>pending</c>: only guests whose seat has not reached their source yet.</summary>
    public string? BackInSource { get; set; }

    /// <summary>
    /// Only the guests of this partner; <c>any</c> for guests of any partner, <c>none</c> for your
    /// own.
    /// </summary>
    public string? Partner { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(
            ("status", Status), ("group", Group), ("source", Source), ("party", Party), ("q", Q),
            ("changed", Changed ? 1 : null), ("givenByTeam", GivenByTeam ? 1 : null),
            ("inParty", InParty ? 1 : null), ("backInSource", BackInSource), ("partner", Partner));
}

/// <summary>The field and value that mean a person cancelled in the tool.</summary>
public sealed class EventGuestSourceCancel
{
    /// <summary>Dot path of the field.</summary>
    public required string Path { get; set; }

    /// <summary>Value that means cancelled, any case.</summary>
    public required string Value { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("path", Path), ("value", Value));
}

/// <summary>
/// Where each guest field is in the tool's message, as dot paths such as <c>answers.email</c>. It
/// needs <c>Email</c>, and <c>Name</c> or both <c>FirstName</c> and <c>LastName</c>.
/// </summary>
public sealed class EventGuestSourceMapping
{
    /// <summary>Path of the email address.</summary>
    public required string Email { get; set; }

    /// <summary>Path of the tool's own id for the person.</summary>
    public string? Reference { get; set; }

    /// <summary>Path of the full name.</summary>
    public string? Name { get; set; }

    /// <summary>Path of the first name.</summary>
    public string? FirstName { get; set; }

    /// <summary>Path of the last name.</summary>
    public string? LastName { get; set; }

    /// <summary>Path of the group.</summary>
    public string? Group { get; set; }

    /// <summary>Path of the language.</summary>
    public string? Language { get; set; }

    /// <summary>Path of the number of seats.</summary>
    public string? SeatsAllowed { get; set; }

    /// <summary>Up to 10 extra fields: the name on the list, and the path.</summary>
    public IDictionary<string, string>? Extra { get; set; }

    /// <summary>How the tool says a person cancelled.</summary>
    public EventGuestSourceCancel? Cancel { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(
            ("email", Email), ("reference", Reference), ("name", Name), ("firstName", FirstName),
            ("lastName", LastName), ("group", Group), ("language", Language),
            ("seatsAllowed", SeatsAllowed), ("extra", Extra), ("cancel", Cancel?.ToBody()));
}

/// <summary>
/// Guest lists: the people invited to an event, their links, parties, groups and seats, and the
/// tools they come from. Turn an event into a guest-list event with <c>WhoCanBook</c> when you
/// create it. Guest lists need an event on SeatLayer checkout or a free one.
/// </summary>
public sealed class GuestsService
{
    private readonly SeatLayerClient _client;

    internal GuestsService(SeatLayerClient client) => _client = client;

    private static string Path(string eventKey, string suffix)
        => $"/v1/events/{SeatLayerClient.Escape(eventKey)}{suffix}";

    /// <summary>
    /// Adds up to 1,000 guests to an event's guest list, or updates them. The same email or the
    /// same reference is the same guest, never a second one. Rows that changed nothing come back in
    /// <c>problems</c>. Retried safely with one Idempotency-Key.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> AddEventGuestsAsync(
        string eventKey, EventGuestsAddRequest request,
        CancellationToken cancellationToken = default)
        => _client.PostHeaderReplayAsync(
            Path(eventKey, "/guests"), request.ToBody(), request.IdempotencyKey, cancellationToken);

    /// <summary>Lists an event's guests, one page at a time.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListEventGuestsAsync(
        string eventKey, EventGuestListRequest? request = null,
        CancellationToken cancellationToken = default)
        => _client.GetAsync(
            Path(eventKey, "/guests"), (request ?? new()).ToQuery(), cancellationToken);

    /// <summary>Reads one guest.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveEventGuestAsync(
        string eventKey, string guestId, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            Path(eventKey, $"/guests/{SeatLayerClient.Escape(guestId)}"), null, cancellationToken);

    /// <summary>
    /// Changes a guest's details. A new email address gives the guest a new link, and the old one
    /// stops. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> UpdateEventGuestAsync(
        string eventKey, string guestId, EventGuestUpdateRequest request,
        CancellationToken cancellationToken = default)
        => _client.PatchAsync(
            Path(eventKey, $"/guests/{SeatLayerClient.Escape(guestId)}"),
            request.ToBody(),
            cancellationToken);

    /// <summary>
    /// Removes a guest: their seats are freed and their link stops. Single-attempt.
    /// </summary>
    public async Task DeleteEventGuestAsync(
        string eventKey, string guestId, CancellationToken cancellationToken = default)
        => await _client.DeleteAsync(
            Path(eventKey, $"/guests/{SeatLayerClient.Escape(guestId)}"),
            cancellationToken).ConfigureAwait(false);

    /// <summary>Gives a guest a new link; the old one stops working. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RotateEventGuestLinkAsync(
        string eventKey, string guestId, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, $"/guests/{SeatLayerClient.Escape(guestId)}/link"),
            null,
            null,
            cancellationToken);

    /// <summary>
    /// Imports a guest file's rows, or checks them first. With <c>DryRun</c> the answer says what
    /// the rows would do, and nothing changes. When the answer has <c>pending</c>, send the same
    /// rows again with a new key. Retried safely with one Idempotency-Key.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> ImportEventGuestsAsync(
        string eventKey, EventGuestsImportRequest request,
        CancellationToken cancellationToken = default)
        => _client.PostHeaderReplayAsync(
            Path(eventKey, "/guests/import"),
            request.ToBody(),
            request.IdempotencyKey,
            cancellationToken);

    /// <summary>Counts an event's guests by state, source and group.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveEventGuestSummaryAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(Path(eventKey, "/guests/summary"), null, cancellationToken);

    /// <summary>Downloads an event's guest list as CSV.</summary>
    public Task<string> ExportEventGuestsCsvAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetCsvAsync(Path(eventKey, "/guests.csv"), null, cancellationToken);

    /// <summary>Reads where each guest group may sit.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveEventGuestGroupsAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(Path(eventKey, "/guest-groups"), null, cancellationToken);

    /// <summary>
    /// Replaces where each guest group may sit. A group left out has no rule afterwards.
    /// Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> ReplaceEventGuestGroupsAsync(
        string eventKey, IEnumerable<EventGuestGroupRule> groups,
        CancellationToken cancellationToken = default)
        => _client.PutAsync(
            Path(eventKey, "/guest-groups"),
            Body.Of(("groups", groups.Select(item => item.ToBody()).ToList())),
            cancellationToken);

    /// <summary>Makes a party of guests who choose together. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> CreateEventGuestPartyAsync(
        string eventKey, EventGuestPartyCreateRequest request,
        CancellationToken cancellationToken = default)
        => _client.PostAsync(Path(eventKey, "/parties"), request.ToBody(), null, cancellationToken);

    /// <summary>Lets another person in a party choose. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> UpdateEventGuestPartyAsync(
        string eventKey, string partyId, string chooserId,
        CancellationToken cancellationToken = default)
        => _client.PatchAsync(
            Path(eventKey, $"/parties/{SeatLayerClient.Escape(partyId)}"),
            Body.Of(("chooserId", chooserId)),
            cancellationToken);

    /// <summary>Ends a party; each person then chooses alone. Single-attempt.</summary>
    public async Task DeleteEventGuestPartyAsync(
        string eventKey, string partyId, CancellationToken cancellationToken = default)
        => await _client.DeleteAsync(
            Path(eventKey, $"/parties/{SeatLayerClient.Escape(partyId)}"),
            cancellationToken).ConfigureAwait(false);

    /// <summary>Takes a guest out of a party. Single-attempt.</summary>
    public async Task DeleteEventGuestPartyMemberAsync(
        string eventKey, string partyId, string guestId,
        CancellationToken cancellationToken = default)
        => await _client.DeleteAsync(
            Path(eventKey, $"/parties/{SeatLayerClient.Escape(partyId)}/members/{SeatLayerClient.Escape(guestId)}"),
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Emails guests their links now. Name the guests by id or by filter. A send bigger than the
    /// daily email allowance goes out over the next days. Retried safely with one Idempotency-Key.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> SendEventGuestLinksAsync(
        string eventKey, EventGuestTargetRequest request,
        CancellationToken cancellationToken = default)
        => _client.PostHeaderReplayAsync(
            Path(eventKey, "/guests/send"),
            request.ToBody(),
            request.IdempotencyKey,
            cancellationToken);

    /// <summary>
    /// Reminds guests who have not chosen. A guest gets at most one reminder a week. Retried safely
    /// with one Idempotency-Key.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> RemindEventGuestsAsync(
        string eventKey, EventGuestTargetRequest request,
        CancellationToken cancellationToken = default)
        => _client.PostHeaderReplayAsync(
            Path(eventKey, "/guests/reminders"),
            request.ToBody(),
            request.IdempotencyKey,
            cancellationToken);

    /// <summary>Frees a guest's seats, so they choose again. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ReleaseEventGuestSeatsAsync(
        string eventKey, string guestId, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, $"/guests/{SeatLayerClient.Escape(guestId)}/release"),
            null,
            null,
            cancellationToken);

    /// <summary>Moves a guest to other seats in one step. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ReplaceEventGuestSeatsAsync(
        string eventKey, string guestId, IEnumerable<string> seats,
        CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, $"/guests/{SeatLayerClient.Escape(guestId)}/move"),
            Body.Of(("seats", seats.ToList())),
            null,
            cancellationToken);

    /// <summary>
    /// Gives one guest these seats. Seats the guest already has are kept. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> GiveEventGuestSeatsAsync(
        string eventKey, string guestId, IEnumerable<string> seats,
        CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, $"/guests/{SeatLayerClient.Escape(guestId)}/seats"),
            Body.Of(("seats", seats.ToList())),
            null,
            cancellationToken);

    /// <summary>
    /// Gives the best free seats to guests who have none. One call works through 50 guests at most.
    /// While <c>next</c> is not null, call again with it as <c>Cursor</c>. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> GiveEventGuestsBestSeatsAsync(
        string eventKey, EventGuestsBestSeatsRequest request,
        CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, "/guests/seat"), request.ToBody(), null, cancellationToken);

    /// <summary>
    /// Gives guests to a partner, or takes them back. A guest in a party brings the whole party.
    /// With <c>DryRun</c> nothing changes. Retried safely with one Idempotency-Key.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> GiveEventGuestsToPartnerAsync(
        string eventKey, EventGuestsPartnerRequest request,
        CancellationToken cancellationToken = default)
        => _client.PostHeaderReplayAsync(
            Path(eventKey, "/guests/partner"),
            request.ToBody(),
            request.IdempotencyKey,
            cancellationToken);

    /// <summary>Lists what happened to a guest, and who did it.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListEventGuestHistoryAsync(
        string eventKey, string guestId, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            Path(eventKey, $"/guests/{SeatLayerClient.Escape(guestId)}/history"),
            null,
            cancellationToken);

    /// <summary>Lists where an event's guests come from.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListEventGuestSourcesAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(Path(eventKey, "/guest-sources"), null, cancellationToken);

    /// <summary>
    /// Makes a hook address another tool sends guests to. The secret is returned once.
    /// Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> CreateEventGuestSourceAsync(
        string eventKey, EventGuestSourceCreateRequest request,
        CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, "/guest-sources"), request.ToBody(), null, cancellationToken);

    /// <summary>
    /// Pauses or resumes a source, changes how its calls are checked, or matches its fields.
    /// Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> UpdateEventGuestSourceAsync(
        string eventKey, string sourceId, EventGuestSourceUpdateRequest request,
        CancellationToken cancellationToken = default)
        => _client.PatchAsync(
            Path(eventKey, $"/guest-sources/{SeatLayerClient.Escape(sourceId)}"),
            request.ToBody(),
            cancellationToken);

    /// <summary>Stops a source for good; its guests stay on the list. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> DeleteEventGuestSourceAsync(
        string eventKey, string sourceId, CancellationToken cancellationToken = default)
        => _client.DeleteAsync(
            Path(eventKey, $"/guest-sources/{SeatLayerClient.Escape(sourceId)}"),
            cancellationToken);

    /// <summary>Reads the first message a tool sent, to match its fields.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveEventGuestSourceSampleAsync(
        string eventKey, string sourceId, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            Path(eventKey, $"/guest-sources/{SeatLayerClient.Escape(sourceId)}/sample"),
            null,
            cancellationToken);

    /// <summary>
    /// Gives a hook address a new address and secret. The secret is returned once. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> RotateEventGuestSourceHookAsync(
        string eventKey, string sourceId, CancellationToken cancellationToken = default)
        => _client.PostAsync(
            Path(eventKey, $"/guest-sources/{SeatLayerClient.Escape(sourceId)}/rotate-hook"),
            null,
            null,
            cancellationToken);

    /// <summary>Lists recent guest changes, as webhooks send them.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListGuestEventsAsync(
        GuestEventListRequest? request = null, CancellationToken cancellationToken = default)
        => _client.GetAsync("/v1/guest-events", (request ?? new()).ToQuery(), cancellationToken);
}
