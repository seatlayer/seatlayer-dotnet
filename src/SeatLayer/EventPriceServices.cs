namespace SeatLayer;

/// <summary>Replaces an event's ticket-type prices.</summary>
public sealed class EventPricingUpdateRequest
{
    /// <summary>Revision from the latest pricing read.</summary>
    public required int ExpectedRevision { get; set; }

    /// <summary>Every category of the event, with its price or its ticket types' prices.</summary>
    public required IEnumerable<EventCategoryPrice> Categories { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(
            ("expectedRevision", ExpectedRevision),
            ("categories", Categories.Select(item => item.ToBody()).ToList()));
}

/// <summary>Sets and clears the prices of single seats.</summary>
public sealed class SeatPricesUpdateRequest
{
    /// <summary>Revision from the latest price read.</summary>
    public required int ExpectedRevision { get; set; }

    /// <summary>Seats that get a price of their own.</summary>
    public IEnumerable<SeatPriceSet>? Set { get; set; }

    /// <summary>Seat labels that go back to their ticket type's price.</summary>
    public IEnumerable<string>? Clear { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(
            ("expectedRevision", ExpectedRevision),
            ("set", Set?.Select(item => item.ToBody()).ToList()), ("clear", Clear?.ToList()));
}

/// <summary>One ticket type's price in a category.</summary>
public sealed class EventTierPrice
{
    /// <summary>Ticket type id.</summary>
    public required string Id { get; set; }

    /// <summary>Price in major currency units.</summary>
    public required decimal Price { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("id", Id), ("price", Price));
}

/// <summary>One category's price, or its ticket types' prices.</summary>
public sealed class EventCategoryPrice
{
    private Assigned<decimal?> _price;

    /// <summary>Category key.</summary>
    public required string Key { get; set; }

    /// <summary>Price in major currency units, for a category without ticket types.</summary>
    public decimal? Price
    {
        get => _price.Value;
        set => _price = new(value);
    }

    /// <summary>Prices of the category's ticket types.</summary>
    public IEnumerable<EventTierPrice>? Tiers { get; set; }

    internal Dictionary<string, object?> ToBody()
    {
        // Body.Of drops nulls, but null has a meaning here.
        var body = Body.Of(("key", Key), ("tiers", Tiers?.Select(item => item.ToBody()).ToList()));
        _price.AddTo(body, "price");
        return body;
    }
}

/// <summary>Seats that get the same price.</summary>
public sealed class SeatPriceSet
{
    /// <summary>Seat labels: 1 to 10,000.</summary>
    public required IEnumerable<string> Labels { get; set; }

    /// <summary>Price in major currency units.</summary>
    public decimal? Price { get; set; }

    /// <summary>One price for each ticket type id, for a category with ticket types.</summary>
    public IDictionary<string, decimal>? Tiers { get; set; }

    internal Dictionary<string, object?> ToBody()
        => Body.Of(("labels", Labels.ToList()), ("price", Price), ("tiers", Tiers));
}

/// <summary>A ticket type a group discount applies to.</summary>
public sealed class EventGroupDiscountTicketType
{
    private Assigned<string?> _tierId;

    /// <summary>Category key.</summary>
    public required string CategoryKey { get; set; }

    /// <summary>Ticket type id; left out or null, the whole category.</summary>
    public string? TierId
    {
        get => _tierId.Value;
        set => _tierId = new(value);
    }

    internal Dictionary<string, object?> ToBody()
    {
        // Body.Of drops nulls, but null has a meaning here.
        var body = Body.Of(("categoryKey", CategoryKey));
        _tierId.AddTo(body, "tierId");
        return body;
    }
}

/// <summary>One group discount in a replacement list.</summary>
public sealed class EventGroupDiscountInput
{
    private Assigned<int?> _percent;
    private Assigned<long?> _amountMinor;
    private Assigned<long?> _startsAt;
    private Assigned<long?> _endsAt;

    /// <summary>Id of a discount to keep; leave it out for a new one.</summary>
    public string? Id { get; set; }

    /// <summary>Tickets an order needs: 2 to 100.</summary>
    public required int MinTickets { get; set; }

    /// <summary><c>Percent</c> or <c>amount</c>.</summary>
    public required string Kind { get; set; }

    /// <summary>Percent off, from 1 to 99, for a <c>Percent</c> discount.</summary>
    public int? Percent
    {
        get => _percent.Value;
        set => _percent = new(value);
    }

    /// <summary>Amount off in minor currency units, for an <c>amount</c> discount.</summary>
    public long? AmountMinor
    {
        get => _amountMinor.Value;
        set => _amountMinor = new(value);
    }

    /// <summary>Ticket types it applies to; null, all of them.</summary>
    public IEnumerable<EventGroupDiscountTicketType>? TicketTypes { get; set; }

    /// <summary>Start in epoch milliseconds.</summary>
    public long? StartsAt
    {
        get => _startsAt.Value;
        set => _startsAt = new(value);
    }

    /// <summary>End in epoch milliseconds.</summary>
    public long? EndsAt
    {
        get => _endsAt.Value;
        set => _endsAt = new(value);
    }

    internal Dictionary<string, object?> ToBody()
    {
        // Body.Of drops nulls, but null has a meaning here.
        var body = Body.Of(
            ("id", Id), ("minTickets", MinTickets), ("kind", Kind),
            ("ticketTypes", TicketTypes?.Select(item => item.ToBody()).ToList()));
        _percent.AddTo(body, "percent");
        _amountMinor.AddTo(body, "amountMinor");
        _startsAt.AddTo(body, "startsAt");
        _endsAt.AddTo(body, "endsAt");
        return body;
    }
}

// Event prices: ticket types, single seats, and group discounts.
// The rest of EventsService is in Services.cs.
public sealed partial class EventsService
{
    /// <summary>Reads the event's ticket-type prices and their revision.</summary>
    public Task<IReadOnlyDictionary<string, object?>> RetrieveEventPricingAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/pricing", null, cancellationToken);

    /// <summary>
    /// Replaces the event's ticket-type prices. Send every category once. The expected revision
    /// stops two writers overwriting each other. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> UpdateEventPricingAsync(
        string eventKey, EventPricingUpdateRequest request,
        CancellationToken cancellationToken = default)
        => _client.PutAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/pricing",
            request.ToBody(),
            cancellationToken);

    /// <summary>Lists the seats that have their own price.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListSeatPricesAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/seat-prices", null, cancellationToken);

    /// <summary>
    /// Sets or clears the price of single seats. Send only the seats that change. Clears apply
    /// before sets. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> UpdateSeatPricesAsync(
        string eventKey, SeatPricesUpdateRequest request,
        CancellationToken cancellationToken = default)
        => _client.PatchAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/seat-prices",
            request.ToBody(),
            cancellationToken);

    /// <summary>Clears every seat's own price. Single-attempt.</summary>
    public Task<IReadOnlyDictionary<string, object?>> DeleteSeatPricesAsync(
        string eventKey, int expectedRevision, CancellationToken cancellationToken = default)
        => _client.SendAsync(
            HttpMethod.Delete,
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/seat-prices",
            null,
            Body.Of(("expectedRevision", expectedRevision)),
            cancellationToken: cancellationToken);

    /// <summary>Lists the event's group discounts.</summary>
    public Task<IReadOnlyDictionary<string, object?>> ListEventGroupDiscountsAsync(
        string eventKey, CancellationToken cancellationToken = default)
        => _client.GetAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/group-discounts",
            null,
            cancellationToken);

    /// <summary>
    /// Replaces the event's group discounts. A discount left out is gone; orders that used it stay
    /// as they are. Single-attempt.
    /// </summary>
    public Task<IReadOnlyDictionary<string, object?>> ReplaceEventGroupDiscountsAsync(
        string eventKey, IEnumerable<EventGroupDiscountInput> groupDiscounts,
        CancellationToken cancellationToken = default)
        => _client.PutAsync(
            $"/v1/events/{SeatLayerClient.Escape(eventKey)}/group-discounts",
            Body.Of(("groupDiscounts", groupDiscounts.Select(item => item.ToBody()).ToList())),
            cancellationToken);
}
