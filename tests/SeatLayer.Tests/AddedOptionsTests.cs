using System.Net;
using System.Text.Json.Nodes;
using SeatLayer;
using Xunit;

namespace SeatLayer.Tests;

/// <summary>
/// The options added to existing calls in 0.11.0: each is sent as its contract describes, and left
/// out when it is not given.
/// </summary>
public class AddedOptionsTests
{
    private static (SeatLayerClient Client, StubHandler Handler) Build(int answers)
    {
        var handler = new StubHandler(Enumerable.Repeat(
            (HttpStatusCode.OK, "{}", (IDictionary<string, string>)new Dictionary<string, string>()), answers));
        return (new SeatLayerClient("sk_test_abc", new SeatLayerClientOptions
        {
            HttpClient = new HttpClient(handler),
        }), handler);
    }

    private static void AssertBody(string? expected, string? sent)
    {
        if (expected is null)
        {
            Assert.Null(sent);
            return;
        }

        // The order of an object's fields does not matter; everything else does.
        Assert.NotNull(sent);
        var body = JsonNode.Parse(sent)!.AsObject();
        // A hold's own key is another one in every call.
        body.Remove("idempotencyKey");
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), body), sent);
    }

    /// <summary>
    /// The operation, its call, the request it must send, its JSON body or null, and its
    /// Idempotency-Key or null.
    /// </summary>
    public static TheoryData<string, Func<SeatLayerClient, Task>, string, string?, string?> Options => new()
    {
        {
            "createEvent",
            client => client.Events.CreateAsync(new EventCreateRequest
            {
                ChartId = "c_1",
                SalesCloseAt = 1_798_848_000_000,
                AutoEndAt = 1_798_848_000_000,
                WhoCanBook = "guests",
                BookingMode = "free",
                BuyerCheckout = "seatlayer",
                IdempotencyKey = "event-1",
            }),
            "POST /v1/events",
            "{\"chartId\":\"c_1\",\"salesCloseAt\":1798848000000,\"autoEndAt\":1798848000000,"
            + "\"whoCanBook\":\"guests\",\"bookingMode\":\"free\",\"buyerCheckout\":\"seatlayer\"}",
            "event-1"
        },
        {
            "replaceEventBookingFee",
            client => client.Events.ReplaceEventBookingFeeAsync("ev_1", 100, new EventBookingFeeRule
            {
                PercentBp = 500,
                LowestMinor = 150,
                Types =
                [
                    new EventBookingFeeType { CategoryKey = "stalls", TierId = "child", FixedMinor = 0, PercentBp = 0 },
                ],
            }),
            "PUT /v1/events/ev_1/booking-fee",
            "{\"bookingFeeMinor\":100,\"bookingFeeRule\":{\"percentBp\":500,\"lowestMinor\":150,"
            + "\"types\":[{\"categoryKey\":\"stalls\",\"tierId\":\"child\",\"fixedMinor\":0,\"percentBp\":0}]}}",
            null
        },
        {
            "createEventDiscountCode",
            client => client.Events.CreateEventDiscountCodeAsync("ev_1", new EventDiscountCodeCreateRequest
            {
                Code = "EARLY",
                Kind = "percent",
                Percent = 10,
                TicketTypes = [new EventDiscountCodeTicketType { CategoryKey = "stalls", TierId = "adult" }],
                MinTickets = 4,
                OncePerCustomer = true,
            }),
            "POST /v1/events/ev_1/discount-codes",
            "{\"code\":\"EARLY\",\"kind\":\"percent\",\"percent\":10,\"ticketTypes\":[{\"categoryKey\":\"stalls\","
            + "\"tierId\":\"adult\"}],\"minTickets\":4,\"oncePerCustomer\":true}",
            null
        },
        {
            "updateEventDiscountCode",
            client => client.Events.UpdateEventDiscountCodeAsync("ev_1", "code_1", new EventDiscountCodeUpdateRequest
            {
                TicketTypes = null,
                MinTickets = null,
                OncePerCustomer = false,
            }),
            "PATCH /v1/events/ev_1/discount-codes/code_1",
            "{\"ticketTypes\":null,\"minTickets\":null,\"oncePerCustomer\":false}",
            null
        },
        {
            "holdBestAvailable",
            client => client.Inventory.HoldBestAvailableAsync("ev_1", new BestAvailableRequest
            {
                Qty = 2,
                NearLabels = ["A-1"],
                PreferAisle = true,
                Accessibility = ["wheelchair"],
            }),
            "POST /v1/events/ev_1/best-available",
            "{\"qty\":2,\"nearLabels\":[\"A-1\"],\"preferAisle\":true,\"accessibility\":[\"wheelchair\"]}",
            null
        },
        {
            "bookBestAvailable",
            client => client.Inventory.BookBestAvailableAsync("ev_1", new BestAvailableRequest
            {
                Qty = 2,
                BookingRef = "order-1",
                NearLabels = ["A-1"],
                PreferAisle = true,
                Accessibility = ["wheelchair"],
            }),
            "POST /v1/events/ev_1/best-available-book",
            "{\"qty\":2,\"bookingRef\":\"order-1\",\"nearLabels\":[\"A-1\"],\"preferAisle\":true,\"accessibility\":[\"wheelchair\"]}",
            null
        },
        {
            "bookObjects",
            client => client.Inventory.BookAsync("ev_1", new BookRequest
            {
                Labels = ["A-1", "A-2"],
                BookingRef = "order-1",
                BlockRef = "offer-1",
            }),
            "POST /v1/events/ev_1/book",
            "{\"labels\":[\"A-1\",\"A-2\"],\"bookingRef\":\"order-1\",\"blockRef\":\"offer-1\"}",
            null
        },
        {
            "blockObjects",
            client => client.Inventory.BlockAsync("ev_1", ["A-1"], reason: "House seats"),
            "POST /v1/events/ev_1/block",
            "{\"labels\":[\"A-1\"],\"reason\":\"House seats\"}",
            null
        },
        {
            "listInventoryBookings",
            client => client.Inventory.ListBookingsAsync("ev_1", new BookingListRequest
            {
                Channel = "public",
                From = 1_798_848_000_000,
                To = 1_798_848_000_001,
            }),
            "GET /v1/events/ev_1/bookings?channel=public&from=1798848000000&to=1798848000001",
            null,
            null
        },
        {
            "updateChannel",
            client => client.Channels.UpdateAsync("ev_1", "ch_1", new UpdateChannelRequest
            {
                PriceOverrides = [new ChannelPriceOverride { CategoryKey = "stalls", Price = 25 }],
                ExpectedPricingVersion = 3,
                SalesEndAt = null,
            }),
            "PATCH /v1/events/ev_1/channels/ch_1",
            "{\"priceOverrides\":[{\"categoryKey\":\"stalls\",\"tierId\":null,\"price\":25}],"
            + "\"expectedPricingVersion\":3,\"salesEndAt\":null}",
            null
        },
        {
            "createDesignerSession",
            client => client.Sessions.CreateDesignerSessionAsync(new DesignerSessionRequest
            {
                WorkspaceId = "ws_1",
                ChartId = "c_1",
                AllowedOrigin = "https://app.example",
                Locale = "de",
            }),
            "POST /v1/designer/sessions",
            "{\"workspaceId\":\"ws_1\",\"chartId\":\"c_1\",\"allowedOrigin\":\"https://app.example\",\"locale\":\"de\"}",
            null
        },
        {
            "verifyWebhook",
            client => client.Webhooks.SendTestAsync("wh/1"),
            "POST /v1/webhooks/wh%2F1/verify",
            null,
            null
        },
        {
            "createPerformanceGroup",
            client => client.PerformanceGroups.CreateAsync(new PerformanceGroupCreateRequest
            {
                Name = "Run",
                EventKeys = ["ev_1", "ev_2"],
                InclusionMode = "flexible_dates",
                SelectionMode = "per_performance",
                Audience = "public",
                CheckoutMode = "seatlayer",
                IdempotencyKey = "run-1",
            }),
            "POST /v1/performance-groups",
            "{\"name\":\"Run\",\"eventKeys\":[\"ev_1\",\"ev_2\"],\"inclusionMode\":\"flexible_dates\","
            + "\"selectionMode\":\"per_performance\",\"audience\":\"public\",\"checkoutMode\":\"seatlayer\"}",
            "run-1"
        },
        {
            "validateSeason",
            client => client.Seasons.ValidateSeasonAsync(new SeasonSelectionRequest
            {
                EventKeys = ["ev_1", "ev_2"],
                WorkspaceId = "ws_1",
            }),
            "POST /v1/seasons/validate",
            "{\"eventKeys\":[\"ev_1\",\"ev_2\"],\"workspaceId\":\"ws_1\"}",
            null
        },
        {
            "createSeason",
            client => client.Seasons.CreateSeasonAsync(new SeasonCreateRequest
            {
                Name = "2027",
                EventKeys = ["ev_1", "ev_2"],
                WorkspaceId = "ws_1",
                IdempotencyKey = "season-1",
            }),
            "POST /v1/seasons",
            "{\"name\":\"2027\",\"eventKeys\":[\"ev_1\",\"ev_2\"],\"workspaceId\":\"ws_1\"}",
            "season-1"
        },
        {
            "updateSeason",
            client => client.Seasons.UpdateSeasonAsync("se_1", new SeasonUpdateRequest
            {
                ExpectedRevision = 2,
                SingleTicketsAt = "2027-03-01T18:00:00+01:00",
                IdempotencyKey = "season-2",
            }),
            "PATCH /v1/seasons/se_1",
            "{\"expectedRevision\":2,\"singleTicketsAt\":\"2027-03-01T18:00:00+01:00\"}",
            "season-2"
        },
        {
            "createSeasonBuyerAccessSession",
            client => client.Seasons.CreateSeasonBuyerAccessSessionAsync("se_1", new SeasonBuyerAccessSessionRequest
            {
                AllowedOrigin = "https://app.example",
                IncludePublic = true,
                PlanActivationId = "pa_1",
                Purpose = "rehearsal",
                BuyerEmail = "sarah@example.com",
                BuyerName = "Sarah",
                ChannelIds = new[] { "chn_1" },
            }),
            "POST /v1/seasons/se_1/buyer-access-sessions",
            "{\"allowedOrigin\":\"https://app.example\",\"includePublic\":true,\"planActivationId\":\"pa_1\","
            + "\"purpose\":\"rehearsal\",\"buyerEmail\":\"sarah@example.com\",\"buyerName\":\"Sarah\",\"channelIds\":[\"chn_1\"]}",
            null
        },
        {
            "createSeasonAmendment",
            client => client.Seasons.CreateSeasonAmendmentAsync("se_1", new SeasonAmendmentCreateRequest
            {
                EventKey = "ev_1",
                Kind = "reschedule",
                StartsAt = 1_798_848_000_000,
                PlanActivationId = "pa_1",
                NotifyCustomers = true,
                IdempotencyKey = "amend-1",
            }),
            "POST /v1/seasons/se_1/amendments",
            "{\"eventKey\":\"ev_1\",\"kind\":\"reschedule\",\"startsAt\":1798848000000,\"planActivationId\":\"pa_1\","
            + "\"notifyCustomers\":true}",
            "amend-1"
        },
        {
            "createSeasonHolderImportFromSeason",
            client => client.Seasons.CreateSeasonHolderImportFromSeasonAsync("se_1", new SeasonHolderImportFromSeasonRequest
            {
                SourceSeasonId = "se_0",
                SuccessorPlanActivationId = "pa_1",
                PackageMap = new Dictionary<string, string> { ["pa_0"] = "pa_1" },
                IdempotencyKey = "import-1",
            }),
            "POST /v1/seasons/se_1/imports/from-season",
            "{\"sourceSeasonId\":\"se_0\",\"successorPlanActivationId\":\"pa_1\",\"packageMap\":{\"pa_0\":\"pa_1\"}}",
            "import-1"
        },
        {
            "createSeasonPerformances",
            client => client.Seasons.CreateSeasonPerformancesAsync("se_1", new SeasonPerformanceCreateRequest
            {
                TitlePattern = "Match {n}",
                Timezone = "Europe/London",
                Repeat = "dates",
                Dates = [1_798_848_000_000],
                AttachToPlanKeys = ["plan_1"],
                NotifyCustomers = true,
                IdempotencyKey = "dates-1",
            }),
            "POST /v1/seasons/se_1/performances",
            "{\"titlePattern\":\"Match {n}\",\"timezone\":\"Europe/London\",\"repeat\":\"dates\","
            + "\"dates\":[1798848000000],\"attachToPlanKeys\":[\"plan_1\"],\"notifyCustomers\":true}",
            "dates-1"
        },
        {
            "attachSeasonPlanPerformance",
            client => client.Seasons.AttachSeasonPlanPerformanceAsync(
                "se_1", "plan_1", "ev_1", "attach-1", notifyCustomers: true),
            "POST /v1/seasons/se_1/plans/plan_1/performances",
            "{\"eventKey\":\"ev_1\",\"notifyCustomers\":true}",
            "attach-1"
        },
        {
            "deleteSeasonPlanPerformance",
            client => client.Seasons.DeleteSeasonPlanPerformanceAsync(
                "se_1", "plan_1", "ev_1", "detach-1", notifyCustomers: true),
            "DELETE /v1/seasons/se_1/plans/plan_1/performances/ev_1?notifyCustomers=true",
            null,
            "detach-1"
        },
        {
            "listSeasonOccurrences",
            client => client.Seasons.ListSeasonOccurrencesAsync("se_1", planActivationId: "pa_1"),
            "GET /v1/seasons/se_1/occurrences?planActivationId=pa_1",
            null,
            null
        },
        {
            "listSeasonOutbox",
            client => client.Seasons.ListSeasonOutboxAsync("se_1", state: "undelivered", cursor: "c1"),
            "GET /v1/seasons/se_1/outbox?state=undelivered&cursor=c1",
            null,
            null
        },
        {
            "listOrders",
            client => client.Orders.ListOrdersAsync(new OrderListRequest
            {
                Email = "sarah@example.com",
                Number = "78541876",
            }),
            "GET /v1/orders?email=sarah%40example.com&number=78541876",
            null,
            null
        },
        {
            "updateEventSeries",
            client => client.EventSeries.UpdateEventSeriesAsync("ev_1", new EventSeriesUpdateRequest
            {
                SalesOpenAt = 1_798_848_000_000,
                Website = "on",
                IdempotencyKey = "series-1",
            }),
            "PATCH /v1/event-series/ev_1",
            "{\"salesOpenAt\":1798848000000,\"website\":\"on\"}",
            "series-1"
        },
        {
            "getReadiness",
            client => client.ReadyAsync(deep: true),
            "GET /health/ready?deep=1",
            null,
            null
        },
    };

    [Theory]
    [MemberData(nameof(Options), DisableDiscoveryEnumeration = true)]
    public async Task SendsTheOption(
        string operation, Func<SeatLayerClient, Task> call, string request, string? body, string? key)
    {
        Assert.NotEmpty(operation);
        var (client, handler) = Build(1);

        await call(client);

        var sent = Assert.Single(handler.Calls);
        Assert.Equal(request, $"{sent.Method} {sent.Url.AbsoluteUri["https://api.seatlayer.io".Length..]}");
        AssertBody(body, sent.Body);
        Assert.Equal(
            key, sent.Headers.TryGetValues("Idempotency-Key", out var values) ? values.Single() : null);
    }

    [Fact]
    public async Task LeavesOutWhatIsNotGiven()
    {
        var (client, handler) = Build(6);

        await client.Events.CreateAsync(new EventCreateRequest { ChartId = "c_1" });
        await client.Events.ReplaceEventBookingFeeAsync("ev_1", 150);
        await client.Events.ReplaceEventBookingFeeAsync("ev_1", 150, rule: null);
        await client.Channels.UpdateAsync("ev_1", "ch_1", new UpdateChannelRequest { Name = "Members" });
        await client.Channels.UpdateAsync("ev_1", "ch_1", new UpdateChannelRequest
        {
            PriceOverrides = [],
            ExpectedPricingVersion = 0,
        });
        await client.Seasons.DeleteSeasonPlanPerformanceAsync("se_1", "plan_1", "ev_1");

        AssertBody("{\"chartId\":\"c_1\"}", handler.Calls[0].Body);
        AssertBody("{\"bookingFeeMinor\":150}", handler.Calls[1].Body);
        AssertBody("{\"bookingFeeMinor\":150,\"bookingFeeRule\":null}", handler.Calls[2].Body);
        AssertBody("{\"name\":\"Members\"}", handler.Calls[3].Body);
        AssertBody("{\"priceOverrides\":[],\"expectedPricingVersion\":0}", handler.Calls[4].Body);
        Assert.Empty(handler.Calls[5].Url.Query);
    }
}
