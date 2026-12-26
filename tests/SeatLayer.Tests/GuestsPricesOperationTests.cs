using System.Net;
using System.Text.Json.Nodes;
using SeatLayer;
using Xunit;

namespace SeatLayer.Tests;

/// <summary>The calls added in 0.11.0: each sends exactly the request its contract describes.</summary>
public class GuestsPricesOperationTests
{
    private static (SeatLayerClient Client, StubHandler Handler) Build(params (int Status, string Body)[] answers)
    {
        var handler = new StubHandler(answers.Select(answer => (
            (HttpStatusCode)answer.Status, answer.Body,
            (IDictionary<string, string>)new Dictionary<string, string> { ["Retry-After"] = "0" })));
        return (new SeatLayerClient("sk_test_abc", new SeatLayerClientOptions
        {
            HttpClient = new HttpClient(handler),
        })
        {
            Sleep = (_, _) => Task.CompletedTask,
        }, handler);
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
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(sent)), sent);
    }

    private static string? Key(StubHandler handler, int index)
        => handler.Calls[index].Headers.TryGetValues("Idempotency-Key", out var values) ? values.Single() : null;

    /// <summary>
    /// The operation, its call, the request it must send, its JSON body or null, and its
    /// Idempotency-Key or null.
    /// </summary>
    public static TheoryData<string, Func<SeatLayerClient, Task>, string, string?, string?> Operations => new()
    {
        {
            "retrieveMe",
            client => client.RetrieveMeAsync(),
            "GET /v1/me",
            null,
            null
        },
        {
            "createPanoramaManifestJob",
            client => client.Charts.CreatePanoramaManifestJobAsync("c/1", new PanoramaManifestJobCreateRequest
            {
                Text = "scope,key\n",
                Format = "csv",
                ExpectedUpdatedAt = 1_798_848_000_000,
            }),
            "POST /v1/charts/c%2F1/panorama-manifests",
            "{\"text\":\"scope,key\\n\",\"format\":\"csv\",\"expectedUpdatedAt\":1798848000000}",
            null
        },
        {
            "retrievePanoramaManifestJob",
            client => client.Charts.RetrievePanoramaManifestJobAsync("c/1", "job/1"),
            "GET /v1/charts/c%2F1/panorama-manifests/job%2F1",
            null,
            null
        },
        {
            "copyEvent",
            client => client.Events.CopyAsync("ev a/1", new EventCopyRequest
            {
                Name = "New name",
                Slug = "gala-2",
                StartsAt = null,
                CopyBlocks = false,
                CopyChannels = true,
                IdempotencyKey = "copy-event-1",
            }),
            "POST /v1/events/ev%20a%2F1/duplicate",
            "{\"name\":\"New name\",\"slug\":\"gala-2\",\"startsAt\":null,"
            + "\"copyBlocks\":false,\"copyChannels\":true}",
            "copy-event-1"
        },
        {
            "endEvent",
            client => client.Events.EndAsync("ev a/1"),
            "POST /v1/events/ev%20a%2F1/end",
            null,
            null
        },
        {
            "unarchiveEvent",
            client => client.Events.UnarchiveAsync("ev a/1"),
            "POST /v1/events/ev%20a%2F1/unarchive",
            null,
            null
        },
        {
            "retrieveEventPricing",
            client => client.Events.RetrieveEventPricingAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/pricing",
            null,
            null
        },
        {
            "updateEventPricing",
            client => client.Events.UpdateEventPricingAsync("ev a/1", new EventPricingUpdateRequest
            {
                ExpectedRevision = 7,
                Categories = new[]
                {
                    new EventCategoryPrice { Key = "std", Price = 30 },
                    new EventCategoryPrice { Key = "vip", Price = null },
                    new EventCategoryPrice
                    {
                        Key = "circle",
                        Tiers = new[]
                        {
                            new EventTierPrice { Id = "adult", Price = 40 },
                            new EventTierPrice { Id = "child", Price = 20.5m },
                        },
                    },
                },
            }),
            "PUT /v1/events/ev%20a%2F1/pricing",
            "{\"expectedRevision\":7,\"categories\":[{\"key\":\"std\",\"price\":30},"
            + "{\"key\":\"vip\",\"price\":null},{\"key\":\"circle\","
            + "\"tiers\":[{\"id\":\"adult\",\"price\":40},{\"id\":\"child\","
            + "\"price\":20.5}]}]}",
            null
        },
        {
            "listSeatPrices",
            client => client.Events.ListSeatPricesAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/seat-prices",
            null,
            null
        },
        {
            "updateSeatPrices",
            client => client.Events.UpdateSeatPricesAsync("ev a/1", new SeatPricesUpdateRequest
            {
                ExpectedRevision = 7,
                Set = new[]
                {
                    new SeatPriceSet { Labels = new[] { "A-1", "A-2" }, Price = 0 },
                    new SeatPriceSet
                    {
                        Labels = new[] { "B-1" },
                        Tiers = new Dictionary<string,
                        decimal> { ["adult"] = 150 },
                    },
                },
                Clear = new[] { "C-1" },
            }),
            "PATCH /v1/events/ev%20a%2F1/seat-prices",
            "{\"expectedRevision\":7,\"set\":[{\"labels\":[\"A-1\",\"A-2\"],\"price\":0},"
            + "{\"labels\":[\"B-1\"],\"tiers\":{\"adult\":150}}],\"clear\":[\"C-1\"]}",
            null
        },
        {
            "deleteSeatPrices",
            client => client.Events.DeleteSeatPricesAsync("ev a/1", 7),
            "DELETE /v1/events/ev%20a%2F1/seat-prices",
            "{\"expectedRevision\":7}",
            null
        },
        {
            "listEventGroupDiscounts",
            client => client.Events.ListEventGroupDiscountsAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/group-discounts",
            null,
            null
        },
        {
            "replaceEventGroupDiscounts",
            client => client.Events.ReplaceEventGroupDiscountsAsync(
                "ev a/1",
                new[]
                {
                    new EventGroupDiscountInput { MinTickets = 4, Kind = "percent", Percent = 10 },
                    new EventGroupDiscountInput
                    {
                        Id = "gd_1",
                        MinTickets = 10,
                        Kind = "amount",
                        AmountMinor = 1000,
                        TicketTypes = new[]
                        {
                            new EventGroupDiscountTicketType
                            {
                                CategoryKey = "stalls",
                                TierId = null,
                            },
                            new EventGroupDiscountTicketType
                            {
                                CategoryKey = "circle",
                                TierId = "adult",
                            },
                        },
                        StartsAt = 1_798_848_000_000,
                        EndsAt = null,
                    },
                }),
            "PUT /v1/events/ev%20a%2F1/group-discounts",
            "{\"groupDiscounts\":[{\"minTickets\":4,\"kind\":\"percent\",\"percent\":10},"
            + "{\"id\":\"gd_1\",\"minTickets\":10,\"kind\":\"amount\",\"amountMinor\":1000,"
            + "\"ticketTypes\":[{\"categoryKey\":\"stalls\",\"tierId\":null},"
            + "{\"categoryKey\":\"circle\",\"tierId\":\"adult\"}],\"startsAt\":1798848000000,"
            + "\"endsAt\":null}]}",
            null
        },
        {
            "retrieveEventGroupBookings",
            client => client.Events.RetrieveEventGroupBookingsAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/group-bookings",
            null,
            null
        },
        {
            "updateEventGroupBookings",
            client => client.Events.UpdateEventGroupBookingsAsync("ev a/1", new EventGroupBookingsUpdateRequest
            {
                Enabled = true,
                MinSeats = 10,
                MaxSeats = 30,
                FirstPaymentPercent = null,
                PayByDays = 14,
                MaxUnpaidSeats = 0,
            }),
            "PUT /v1/events/ev%20a%2F1/group-bookings",
            "{\"enabled\":true,\"minSeats\":10,\"maxSeats\":30,"
            + "\"firstPaymentPercent\":null,\"payByDays\":14,\"maxUnpaidSeats\":0}",
            null
        },
        {
            "listEventGroups",
            client => client.Events.ListEventGroupsAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/group-bookings/groups",
            null,
            null
        },
        {
            "sendGroupLeaderLink",
            client => client.Events.SendGroupLeaderLinkAsync("ev a/1", "grp/1"),
            "POST /v1/events/ev%20a%2F1/group-bookings/groups/grp%2F1/new-link",
            null,
            null
        },
        {
            "listEventCheckIns",
            client => client.Events.ListEventCheckInsAsync("ev a/1", new EventCheckInListRequest
            {
                Cursor = "c/1",
                Limit = 10,
            }),
            "GET /v1/events/ev%20a%2F1/check-ins?cursor=c%2f1&limit=10",
            null,
            null
        },
        {
            "blockBestAvailable",
            client => client.Inventory.BlockBestAvailableAsync("ev a/1", new BlockBestAvailableRequest
            {
                Qty = 3,
                ReleaseAt = 1_798_848_000_000,
                BlockRef = "offer-1",
                CategoryKey = "stalls",
                ZoneId = "zone-1",
                NearLabels = new[] { "A-1" },
                PreferAisle = true,
                Accessibility = new[] { "step-free" },
                ChannelIds = new[] { "ch_1" },
                IgnoreChannelRestrictions = true,
                Reason = "Reseat",
            }),
            "POST /v1/events/ev%20a%2F1/best-available-block",
            "{\"qty\":3,\"releaseAt\":1798848000000,\"blockRef\":\"offer-1\","
            + "\"categoryKey\":\"stalls\",\"zoneId\":\"zone-1\",\"nearLabels\":[\"A-1\"],"
            + "\"preferAisle\":true,\"accessibility\":[\"step-free\"],\"channelIds\":[\"ch_1\"],"
            + "\"ignoreChannelRestrictions\":true,\"reason\":\"Reseat\"}",
            null
        },
        {
            "putUpForResale",
            client => client.Inventory.PutUpForResaleAsync("ev a/1", new PutUpForResaleRequest
            {
                Objects = new[] { "A-1", "A-2" },
                ListingId = "listing-1",
            }),
            "PUT /v1/events/ev%20a%2F1/actions/put-up-for-resale",
            "{\"objects\":[\"A-1\",\"A-2\"],\"listingId\":\"listing-1\"}",
            null
        },
        {
            "removeFromResale",
            client => client.Inventory.RemoveFromResaleAsync("ev a/1", new[] { "A-1", "A-2" }),
            "PUT /v1/events/ev%20a%2F1/actions/remove-from-resale",
            "{\"objects\":[\"A-1\",\"A-2\"]}",
            null
        },
        {
            "listResaleListings",
            client => client.Inventory.ListResaleListingsAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/resale-listings",
            null,
            null
        },
        {
            "retrieveResaleSummary",
            client => client.Inventory.RetrieveResaleSummaryAsync("ev a/1", 1_798_848_000_000),
            "GET /v1/events/ev%20a%2F1/resale-summary?since=1798848000000",
            null,
            null
        },
        {
            "listInventoryBookingChanges",
            client => client.Inventory.ListBookingChangesAsync("ev a/1", new BookingChangeListRequest
            {
                After = 41,
                Limit = 10,
            }),
            "GET /v1/events/ev%20a%2F1/booking-changes?after=41&limit=10",
            null,
            null
        },
        {
            "rotateWebhookSecret",
            client => client.Webhooks.RotateSecretAsync("wh/1"),
            "POST /v1/webhooks/wh%2F1/rotate-secret",
            null,
            null
        },
        {
            "replayWebhookDelivery",
            client => client.Webhooks.ReplayDeliveryAsync("wh/1", "del/1"),
            "POST /v1/webhooks/wh%2F1/deliveries/del%2F1/retry",
            null,
            null
        },
        {
            "updatePerformanceGroup",
            client => client.PerformanceGroups.UpdateAsync("pg/1", new PerformanceGroupUpdateRequest
            {
                ExpectedRevision = 7,
                Name = "New name",
                ExternalRef = null,
                SelectionMode = "same_seat",
                Audience = "public",
                SalesState = "open",
                CheckoutMode = "integrator",
            }),
            "PATCH /v1/performance-groups/pg%2F1",
            "{\"expectedRevision\":7,\"name\":\"New name\",\"externalRef\":null,"
            + "\"selectionMode\":\"same_seat\",\"audience\":\"public\","
            + "\"salesState\":\"open\",\"checkoutMode\":\"integrator\"}",
            null
        },
        {
            "createCustomerHandoff",
            client => client.Customers.CreateCustomerHandoffAsync(new CustomerHandoffCreateRequest
            {
                Email = "priya@example.com",
                Name = "New name",
                MemberId = "8821",
                ReturnPath = "/spring-gala",
                Host = "tickets.example.com",
            }),
            "POST /v1/customer-handoffs",
            "{\"email\":\"priya@example.com\",\"name\":\"New name\",\"memberId\":\"8821\","
            + "\"returnPath\":\"/spring-gala\",\"host\":\"tickets.example.com\"}",
            null
        },
        {
            "revokeCustomerHandoffs",
            client => client.Customers.RevokeCustomerHandoffsAsync(new CustomerHandoffRevokeRequest
            {
                MemberId = "8821",
                Email = "priya@example.com",
            }),
            "POST /v1/customer-handoffs/revoke",
            "{\"memberId\":\"8821\",\"email\":\"priya@example.com\"}",
            null
        },
        {
            "addEventGuests",
            client => client.Guests.AddEventGuestsAsync("ev a/1", new EventGuestsAddRequest
            {
                Guests = new[]
                {
                    new EventGuestInput
                    {
                        Name = "Sarah Mitchell",
                        Email = "sarah@example.com",
                        Phone = "+44 20 7946 0000",
                        Group = "Diamond",
                        SeatsAllowed = 2,
                        Language = "ko",
                        Reference = "CRM-1",
                        Party = "table 4",
                        PartyChooser = true,
                        Seats = new[] { "H-14-25" },
                        Extra = new Dictionary<string,
                        string> { ["Country"] = "Korea" },
                        Partner = "porg_1",
                        Dates = new[] { "2027-02-01" },
                    },
                    new EventGuestInput
                    {
                        Name = "Alex Kim",
                        Email = "alex@example.com",
                        Phone = null,
                        Dates = null,
                    },
                },
                Send = "none",
                IdempotencyKey = "add-event-guests-1",
            }),
            "POST /v1/events/ev%20a%2F1/guests",
            "{\"guests\":[{\"name\":\"Sarah Mitchell\",\"email\":\"sarah@example.com\","
            + "\"phone\":\"+44 20 7946 0000\",\"group\":\"Diamond\",\"seatsAllowed\":2,"
            + "\"language\":\"ko\",\"reference\":\"CRM-1\",\"party\":\"table 4\","
            + "\"partyChooser\":true,\"seats\":[\"H-14-25\"],"
            + "\"extra\":{\"Country\":\"Korea\"},\"partner\":\"porg_1\","
            + "\"dates\":[\"2027-02-01\"]},{\"name\":\"Alex Kim\","
            + "\"email\":\"alex@example.com\",\"phone\":null,\"dates\":null}],"
            + "\"send\":\"none\"}",
            "add-event-guests-1"
        },
        {
            "listEventGuests",
            client => client.Guests.ListEventGuestsAsync("ev a/1", new EventGuestListRequest
            {
                Status = "not_chosen",
                Group = "Diamond",
                Source = "api",
                Party = "pty_1",
                Q = "sar ah",
                Changed = true,
                GivenByTeam = true,
                InParty = true,
                BackInSource = "pending",
                Partner = "none",
                DatesChosen = "some",
                Date = "2027-02-01",
                Limit = 10,
                Cursor = "c/1",
            }),
            "GET /v1/events/ev%20a%2F1/guests?status=not_chosen&group=Diamond&source=api&"
            + "party=pty_1&q=sar+ah&changed=1&givenByTeam=1&inParty=1&backInSource=pending&"
            + "partner=none&datesChosen=some&date=2027-02-01&limit=10&cursor=c%2f1",
            null,
            null
        },
        {
            "retrieveEventGuest",
            client => client.Guests.RetrieveEventGuestAsync("ev a/1", "gst/1"),
            "GET /v1/events/ev%20a%2F1/guests/gst%2F1",
            null,
            null
        },
        {
            "updateEventGuest",
            client => client.Guests.UpdateEventGuestAsync("ev a/1", "gst/1", new EventGuestUpdateRequest
            {
                Name = "New name",
                Email = "priya@example.com",
                Phone = null,
                Group = "Diamond",
                SeatsAllowed = 2,
                Language = null,
                Extra = new Dictionary<string,
                string?> { ["Country"] = null, ["Diet"] = "vegan" },
                Partner = null,
                Dates = new[] { "ev_1" },
            }),
            "PATCH /v1/events/ev%20a%2F1/guests/gst%2F1",
            "{\"name\":\"New name\",\"email\":\"priya@example.com\",\"phone\":null,"
            + "\"group\":\"Diamond\",\"seatsAllowed\":2,\"language\":null,"
            + "\"extra\":{\"Country\":null,\"Diet\":\"vegan\"},\"partner\":null,"
            + "\"dates\":[\"ev_1\"]}",
            null
        },
        {
            "deleteEventGuest",
            client => client.Guests.DeleteEventGuestAsync("ev a/1", "gst/1"),
            "DELETE /v1/events/ev%20a%2F1/guests/gst%2F1",
            null,
            null
        },
        {
            "rotateEventGuestLink",
            client => client.Guests.RotateEventGuestLinkAsync("ev a/1", "gst/1"),
            "POST /v1/events/ev%20a%2F1/guests/gst%2F1/link",
            null,
            null
        },
        {
            "importEventGuests",
            client => client.Guests.ImportEventGuestsAsync("ev a/1", new EventGuestsImportRequest
            {
                Rows = new[]
                {
                    new EventGuestInput
                    {
                        Name = "Sarah Mitchell",
                        Email = "sarah@example.com",
                        Phone = "+44 20 7946 0000",
                        Group = "Diamond",
                        SeatsAllowed = 2,
                        Language = "ko",
                        Reference = "CRM-1",
                        Party = "table 4",
                        PartyChooser = true,
                        Seats = new[] { "H-14-25" },
                        Extra = new Dictionary<string,
                        string> { ["Country"] = "Korea" },
                        Partner = "porg_1",
                        Dates = new[] { "2027-02-01" },
                    },
                    new EventGuestInput
                    {
                        Name = "Alex Kim",
                        Email = "alex@example.com",
                        Phone = null,
                        Dates = null,
                    },
                },
                RemoveMissing = true,
                Send = "none",
                DryRun = true,
                FileName = "guests.xlsx",
                IdempotencyKey = "import-event-guests-1",
            }),
            "POST /v1/events/ev%20a%2F1/guests/import",
            "{\"rows\":[{\"name\":\"Sarah Mitchell\",\"email\":\"sarah@example.com\","
            + "\"phone\":\"+44 20 7946 0000\",\"group\":\"Diamond\",\"seatsAllowed\":2,"
            + "\"language\":\"ko\",\"reference\":\"CRM-1\",\"party\":\"table 4\","
            + "\"partyChooser\":true,\"seats\":[\"H-14-25\"],"
            + "\"extra\":{\"Country\":\"Korea\"},\"partner\":\"porg_1\","
            + "\"dates\":[\"2027-02-01\"]},{\"name\":\"Alex Kim\","
            + "\"email\":\"alex@example.com\",\"phone\":null,\"dates\":null}],"
            + "\"removeMissing\":true,\"send\":\"none\",\"dryRun\":true,"
            + "\"fileName\":\"guests.xlsx\"}",
            "import-event-guests-1"
        },
        {
            "retrieveEventGuestSummary",
            client => client.Guests.RetrieveEventGuestSummaryAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/guests/summary",
            null,
            null
        },
        {
            "exportEventGuestsCsv",
            client => client.Guests.ExportEventGuestsCsvAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/guests.csv",
            null,
            null
        },
        {
            "retrieveEventGuestGroups",
            client => client.Guests.RetrieveEventGuestGroupsAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/guest-groups",
            null,
            null
        },
        {
            "replaceEventGuestGroups",
            client => client.Guests.ReplaceEventGuestGroupsAsync(
                "ev a/1",
                new[]
                {
                    new EventGuestGroupRule
                    {
                        Group = "Diamond",
                        SeatTypes = new[] { "vip" },
                        SeatsEach = 2,
                        OpensAt = 1_798_848_000_000,
                    },
                    new EventGuestGroupRule { Group = null, SeatTypes = null, SeatsEach = 1 },
                }),
            "PUT /v1/events/ev%20a%2F1/guest-groups",
            "{\"groups\":[{\"group\":\"Diamond\",\"seatTypes\":[\"vip\"],\"seatsEach\":2,"
            + "\"opensAt\":1798848000000},{\"group\":null,\"seatTypes\":null,"
            + "\"seatsEach\":1}]}",
            null
        },
        {
            "createEventGuestParty",
            client => client.Guests.CreateEventGuestPartyAsync("ev a/1", new EventGuestPartyCreateRequest
            {
                GuestIds = new[] { "gst_1", "gst_2" },
                ChooserId = "gst_1",
            }),
            "POST /v1/events/ev%20a%2F1/parties",
            "{\"guestIds\":[\"gst_1\",\"gst_2\"],\"chooserId\":\"gst_1\"}",
            null
        },
        {
            "updateEventGuestParty",
            client => client.Guests.UpdateEventGuestPartyAsync("ev a/1", "pty/1", "gst_1"),
            "PATCH /v1/events/ev%20a%2F1/parties/pty%2F1",
            "{\"chooserId\":\"gst_1\"}",
            null
        },
        {
            "deleteEventGuestParty",
            client => client.Guests.DeleteEventGuestPartyAsync("ev a/1", "pty/1"),
            "DELETE /v1/events/ev%20a%2F1/parties/pty%2F1",
            null,
            null
        },
        {
            "deleteEventGuestPartyMember",
            client => client.Guests.DeleteEventGuestPartyMemberAsync("ev a/1", "pty/1", "gst/1"),
            "DELETE /v1/events/ev%20a%2F1/parties/pty%2F1/members/gst%2F1",
            null,
            null
        },
        {
            "sendEventGuestLinks",
            client => client.Guests.SendEventGuestLinksAsync("ev a/1", new EventGuestTargetRequest
            {
                Filter = new EventGuestFilter
                {
                    Status = "not_chosen",
                    Group = "Diamond",
                    Changed = true,
                },
                IdempotencyKey = "send-event-guest-links-1",
            }),
            "POST /v1/events/ev%20a%2F1/guests/send",
            "{\"filter\":{\"status\":\"not_chosen\",\"group\":\"Diamond\",\"changed\":1}}",
            "send-event-guest-links-1"
        },
        {
            "remindEventGuests",
            client => client.Guests.RemindEventGuestsAsync("ev a/1", new EventGuestTargetRequest
            {
                Filter = new EventGuestFilter
                {
                    Status = "not_chosen",
                    Group = "Diamond",
                    Changed = true,
                },
                IdempotencyKey = "remind-event-guests-1",
            }),
            "POST /v1/events/ev%20a%2F1/guests/reminders",
            "{\"filter\":{\"status\":\"not_chosen\",\"group\":\"Diamond\",\"changed\":1}}",
            "remind-event-guests-1"
        },
        {
            "releaseEventGuestSeats",
            client => client.Guests.ReleaseEventGuestSeatsAsync("ev a/1", "gst/1"),
            "POST /v1/events/ev%20a%2F1/guests/gst%2F1/release",
            null,
            null
        },
        {
            "replaceEventGuestSeats",
            client => client.Guests.ReplaceEventGuestSeatsAsync(
                "ev a/1",
                "gst/1",
                new[] { "H-14-25", "H-14-26" }),
            "POST /v1/events/ev%20a%2F1/guests/gst%2F1/move",
            "{\"seats\":[\"H-14-25\",\"H-14-26\"]}",
            null
        },
        {
            "giveEventGuestSeats",
            client => client.Guests.GiveEventGuestSeatsAsync(
                "ev a/1",
                "gst/1",
                new[] { "H-14-25", "H-14-26" }),
            "POST /v1/events/ev%20a%2F1/guests/gst%2F1/seats",
            "{\"seats\":[\"H-14-25\",\"H-14-26\"]}",
            null
        },
        {
            "giveEventGuestsBestSeats",
            client => client.Guests.GiveEventGuestsBestSeatsAsync("ev a/1", new EventGuestsBestSeatsRequest
            {
                Filter = new EventGuestFilter
                {
                    Status = "not_chosen",
                    Group = "Diamond",
                    Changed = true,
                },
                Cursor = "c/1",
            }),
            "POST /v1/events/ev%20a%2F1/guests/seat",
            "{\"filter\":{\"status\":\"not_chosen\",\"group\":\"Diamond\",\"changed\":1},"
            + "\"cursor\":\"c/1\"}",
            null
        },
        {
            "giveEventGuestsToPartner",
            client => client.Guests.GiveEventGuestsToPartnerAsync("ev a/1", new EventGuestsPartnerRequest
            {
                GuestIds = new[] { "gst_1", "gst_2" },
                Partner = null,
                DryRun = true,
                IdempotencyKey = "give-event-guests-to-partner-1",
            }),
            "POST /v1/events/ev%20a%2F1/guests/partner",
            "{\"guestIds\":[\"gst_1\",\"gst_2\"],\"partner\":null,\"dryRun\":true}",
            "give-event-guests-to-partner-1"
        },
        {
            "listEventGuestHistory",
            client => client.Guests.ListEventGuestHistoryAsync("ev a/1", "gst/1"),
            "GET /v1/events/ev%20a%2F1/guests/gst%2F1/history",
            null,
            null
        },
        {
            "listEventGuestSources",
            client => client.Guests.ListEventGuestSourcesAsync("ev a/1"),
            "GET /v1/events/ev%20a%2F1/guest-sources",
            null,
            null
        },
        {
            "createEventGuestSource",
            client => client.Guests.CreateEventGuestSourceAsync("ev a/1", new EventGuestSourceCreateRequest
            {
                Kind = "hook",
                Check = "signature",
            }),
            "POST /v1/events/ev%20a%2F1/guest-sources",
            "{\"kind\":\"hook\",\"check\":\"signature\"}",
            null
        },
        {
            "updateEventGuestSource",
            client => client.Guests.UpdateEventGuestSourceAsync("ev a/1", "src/1", new EventGuestSourceUpdateRequest
            {
                State = "paused",
                Check = "signature",
                Mapping = new EventGuestSourceMapping
                {
                    Email = "answers.email",
                    FirstName = "answers.first",
                    LastName = "answers.last",
                    Extra = new Dictionary<string,
                    string> { ["Country"] = "answers.country" },
                    Cancel = new EventGuestSourceCancel { Path = "status", Value = "cancelled" },
                },
            }),
            "PATCH /v1/events/ev%20a%2F1/guest-sources/src%2F1",
            "{\"state\":\"paused\",\"check\":\"signature\","
            + "\"mapping\":{\"email\":\"answers.email\",\"firstName\":\"answers.first\","
            + "\"lastName\":\"answers.last\",\"extra\":{\"Country\":\"answers.country\"},"
            + "\"cancel\":{\"path\":\"status\",\"value\":\"cancelled\"}}}",
            null
        },
        {
            "deleteEventGuestSource",
            client => client.Guests.DeleteEventGuestSourceAsync("ev a/1", "src/1"),
            "DELETE /v1/events/ev%20a%2F1/guest-sources/src%2F1",
            null,
            null
        },
        {
            "retrieveEventGuestSourceSample",
            client => client.Guests.RetrieveEventGuestSourceSampleAsync("ev a/1", "src/1"),
            "GET /v1/events/ev%20a%2F1/guest-sources/src%2F1/sample",
            null,
            null
        },
        {
            "rotateEventGuestSourceHook",
            client => client.Guests.RotateEventGuestSourceHookAsync("ev a/1", "src/1"),
            "POST /v1/events/ev%20a%2F1/guest-sources/src%2F1/rotate-hook",
            null,
            null
        },
        {
            "listGuestEvents",
            client => client.Guests.ListGuestEventsAsync(new GuestEventListRequest
            {
                Event = "guest.added",
                EventKey = "ev_1",
                Limit = 10,
            }),
            "GET /v1/guest-events?event=guest.added&eventKey=ev_1&limit=10",
            null,
            null
        },
    };

    [Theory]
    [MemberData(nameof(Operations), DisableDiscoveryEnumeration = true)]
    public async Task SendsTheRequestItsContractDescribes(
        string operation, Func<SeatLayerClient, Task> call, string request, string? body, string? key)
    {
        var (client, handler) = Build((200, "{}"));
        await call(client);

        var sent = Assert.Single(handler.Calls);
        Assert.Equal(
            (operation, request),
            (operation, $"{sent.Method} {sent.Url.AbsoluteUri["https://api.seatlayer.io".Length..]}"));
        AssertBody(body, sent.Body);
        Assert.Equal(key, Key(handler, 0));
    }

    [Fact]
    public async Task AnAssignedNullIsSentAndAFieldLeftAloneIsNot()
    {
        var (client, handler) = Build((200, "{}"), (200, "{}"), (200, "{}"));
        await client.Guests.UpdateEventGuestAsync("ev_1", "gst_1", new EventGuestUpdateRequest { Name = "Sarah" });
        await client.Guests.UpdateEventGuestAsync(
            "ev_1", "gst_1", new EventGuestUpdateRequest { Group = null, SeatsAllowed = null, Dates = null });
        await client.Events.CopyAsync("ev_1");

        AssertBody("{\"name\":\"Sarah\"}", handler.Calls[0].Body);
        AssertBody("{\"group\":null,\"seatsAllowed\":null,\"dates\":null}", handler.Calls[1].Body);
        Assert.Null(handler.Calls[2].Body);
        Assert.NotNull(Key(handler, 2));
    }

    [Fact]
    public async Task ReadsWithoutARequestAskForTheFirstPage()
    {
        var (client, handler) = Build((200, "{}"), (200, "{}"), (200, "{}"));
        await client.Guests.ListEventGuestsAsync("ev_1");
        await client.Guests.ListGuestEventsAsync();
        await client.Inventory.RetrieveResaleSummaryAsync("ev_1");

        Assert.Equal(
            new[] { "/v1/events/ev_1/guests", "/v1/guest-events", "/v1/events/ev_1/resale-summary" },
            handler.Calls.Select(call => call.Url.PathAndQuery));
    }

    [Fact]
    public async Task ReturnsTheCsvAsText()
    {
        const string csv = "name,email\nSarah,sarah@example.com\n";
        var (client, _) = Build((200, csv));
        Assert.Equal(csv, await client.Guests.ExportEventGuestsCsvAsync("ev_1"));
    }

    [Fact]
    public async Task RetriesAGuestBatchWithOneKey()
    {
        var (client, handler) = Build((503, "{}"), (201, "{}"));
        await client.Guests.AddEventGuestsAsync("ev_1", new EventGuestsAddRequest
        {
            Guests = new[] { new EventGuestInput { Name = "Sarah", Email = "sarah@example.com" } },
        });

        Assert.Equal(2, handler.Calls.Count);
        Assert.NotNull(Key(handler, 0));
        Assert.Equal(Key(handler, 0), Key(handler, 1));
    }

    [Fact]
    public async Task NeverSendsASecretOrAPriceChangeTwice()
    {
        Func<SeatLayerClient, Task>[] calls =
        {
            client => client.Guests.CreateEventGuestSourceAsync("ev_1", new EventGuestSourceCreateRequest { Kind = "hook" }),
            client => client.Webhooks.RotateSecretAsync("wh_1"),
            client => client.Customers.CreateCustomerHandoffAsync(
                new CustomerHandoffCreateRequest { Email = "priya@example.com" }),
            client => client.Events.UpdateSeatPricesAsync(
                "ev_1", new SeatPricesUpdateRequest { ExpectedRevision = 1, Clear = new[] { "A-1" } }),
        };
        foreach (var call in calls)
        {
            var (client, handler) = Build((503, "{}"), (200, "{}"));
            await Assert.ThrowsAnyAsync<SeatLayerException>(() => call(client));
            Assert.Single(handler.Calls);
        }
    }
}
