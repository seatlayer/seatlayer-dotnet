# Changelog

## 1.0.0 (2026-12-27)

- The first stable version. From here on, a 1.x update can add calls, options and answer fields,
  but it never removes or renames one.
- Coming from 0.13.0, your code needs no change. From an older version, read the notes of the
  versions in between.
- New: ten calls for the sales channels of a season, which keep the same seats on every date for
  members, a sponsor or your own shop. `Seasons.CreateSeasonChannelAsync` makes one,
  `Seasons.UpdateSeasonChannelAssignmentsAsync` gives it seats, and
  `Seasons.CreateSeasonAccessLinkAsync` makes a private link that sells them. Others list, change,
  give seats back, and end a channel or a link.
- New: `Seasons.CreateSeasonBuyerAccessSessionAsync` takes `ChannelIds`, the season channels a buyer
  may take seats from.

## 0.13.0 (2026-12-26)

- Stronger when the API is slow or away for a moment. A call is sent up to five times (was three),
  about 0.5, 1, 2 and 4 seconds apart (was much closer), so an outage of a few seconds no longer
  reaches your code.
- The first try of a read gets 5 seconds, then a second one goes out.
- `Inventory.HoldAsync`, `Inventory.HoldBestAvailableAsync`, `Inventory.BookAsync`,
  `Inventory.BookLabelsAsync`, `Inventory.BoxOfficeBookAsync` and `Inventory.ReleaseAsync` are sent
  again after a lost answer or a 5xx. A hold carries a key of its own and a booking its booking
  reference, so nothing is held or booked twice.
- So are `Seasons.BookSeasonHoldAsync`, `PerformanceGroups.BookHoldAsync`,
  `Seasons.CommitSeasonRenewalOfferAsync` and `Seasons.CancelSeasonBookingAsync`: your action id
  names each of them, so it is made once.
- Every other change is sent again when it never reached the API, and after a 429.
- A refund, or another change with an `Idempotency-Key`, whose first try is still running now waits
  for that answer instead of failing with `idempotency_in_progress`. An answer that says
  `retryable: false` is no longer sent again.
- New: `TotalTimeout`, the time limit of the whole call. Default 60 seconds.
- New: `IdempotencyKey` on `SeatLayerException` and `SeatLayerConnectionException`, to finish a
  failed change later with the same key.
- New: `alreadyBooked` on a booking's answer names the seats an earlier call with the same booking
  reference had booked.
- New: `Seasons.ListSeasonStandingAreasAsync` and `Seasons.ReplaceSeasonStandingAreasAsync` choose
  the standing areas a season sells, and how many places in each.
- New: `Seasons.ListSeasonTablesAsync` and `Seasons.ReplaceSeasonTablesAsync` choose the categories
  whose whole tables a season sells. A holder import row takes the guests of each table.
- New: `Sessions.CreateDesignerSessionAsync` takes `Workspace` and `Chart`: your own ids for the
  workspace and the chart. The first call with a new id makes them. `Person` says who the session is
  for, by your own id.

## 0.12.0 (2026-12-25)

- New: `Inventory.HoldBestAvailableAsync`, `Inventory.BookBestAvailableAsync` and
  `Inventory.BlockBestAvailableAsync` take `Accessibility`: only seats with at least one of these
  accessibility needs. With `wheelchair`, the companion seat beside the space may be picked too.
- New: when too few other seats were free and the pick holds a wheelchair space or a companion seat
  nobody asked for, the answer has `onlyWheelchairPlacesLeft`.

## 0.11.0 (2026-12-24)

- New: guest lists. `Guests` has 30 calls that put named guests on an event
  (`Guests.AddEventGuestsAsync`), send each one a personal link (`Guests.SendEventGuestLinksAsync`),
  give them seats (`Guests.GiveEventGuestsBestSeatsAsync`), take guests from another tool
  (`Guests.CreateEventGuestSourceAsync`) and list what changed (`Guests.ListGuestEventsAsync`).
- New: event prices (`Events.UpdateEventPricingAsync`), a price for single seats
  (`Events.UpdateSeatPricesAsync`), group discounts (`Events.ReplaceEventGroupDiscountsAsync`),
  group bookings (`Events.UpdateEventGroupBookingsAsync`) and the tickets scanned at the door
  (`Events.ListEventCheckInsAsync`).
- New: `Events.CopyAsync`, `Events.EndAsync` and `Events.UnarchiveAsync`;
  `PerformanceGroups.UpdateAsync`; `Inventory.BlockBestAvailableAsync`;
  `Inventory.ListBookingChangesAsync`, which lists each new booking and cancellation once; and
  resale (`Inventory.PutUpForResaleAsync`).
- New: `Customers.CreateCustomerHandoffAsync` signs your own member in to their SeatLayer pages,
  `RetrieveMeAsync` reads what your key belongs to, and `Charts.CreatePanoramaManifestJobAsync`
  prepares 360° photos.
- New: `Webhooks.SendTestAsync`, `Webhooks.RotateSecretAsync` and `Webhooks.ReplayDeliveryAsync`.
- New: `Webhook.VerifyTimed` checks the `X-SeatLayer-Timed-Signature` header and refuses a delivery
  sent more than five minutes ago. `Webhook.Verify` works as before.
- New options: `Events.CreateAsync` takes `SalesCloseAt`, `AutoEndAt`, `WhoCanBook`, `BookingMode`
  and `BuyerCheckout`; best available takes `NearLabels` and `PreferAisle`; `Inventory.BookAsync`
  takes `BlockRef`; `Inventory.BlockAsync` takes `Reason`; `Inventory.ListBookingsAsync` takes
  `Channel`, `From` and `To`; `Channels.UpdateAsync` takes `PriceOverrides` and `SalesEndAt`;
  `PerformanceGroups.CreateAsync` takes `InclusionMode`, `SelectionMode`, `Audience` and
  `CheckoutMode`; `Orders.ListOrdersAsync` takes `Email` and `Number`;
  `Sessions.CreateDesignerSessionAsync` takes `Locale`. A booking fee can depend on the price or the
  ticket type (`Events.ReplaceEventBookingFeeAsync`), and a discount code can be limited to ticket
  types, a number of tickets, or one use per buyer.
- New options on `Seasons`, among them `WorkspaceId` and `SingleTicketsAt`.
- Fixed: a mutation without a body, such as `Events.DeleteAsync`, could go out twice. `HttpClient`
  repeats a request without content on its own when a kept connection turns out to be closed. It is
  now sent once.
- Faster: the client asks for compressed answers. It also opens a new connection every 5 minutes, so
  a long-lived client notices a DNS change. Your own `HttpClient` keeps its own settings.
- `Retry-After` is honoured on a `503` as well as a `429`: up to 10 and 60 seconds. When the API
  asks for longer, the exception comes back at once instead of blocking your request for that long.
  The header is read the same way in every culture.
- An idempotency key that ends in a line break is refused.
- Docs: answer `401` (not `400`) to a webhook delivery that fails verification.

## 0.10.0 (2026-12-14)

- Offer prices can have cents: `TicketReleaseInput.Price` is now `decimal` (was `int`) and
  `PreviousPrice` is `decimal?` (was `int?`), so `UpdateTicketReleasesAsync` can send 12.50. Whole
  prices send exactly as before. **Breaking at compile time** for code that reads these properties
  into an `int`. Reading offers was already untyped, so 0.9.0 reads prices with cents.
- The `User-Agent` header now carries the version (`seatlayer-dotnet/0.10.0`).

## 0.9.0 (2026-11-11)

- Season seats: `SeasonsService.SetAsideSeasonBlockAsync` (`POST /v1/seasons/:key/block`),
  `RetrieveSeasonBlockAsync` and `ReleaseSeasonBlockAsync` (`POST /v1/seasons/:key/block/release`),
  with `SeasonBlockSetAsideRequest`, `SeasonBlockReleaseRequest`, `SeasonBlockReleaseScope` and
  `SeasonSeatSelection`. Each write answers `{job, block}`; follow the job with
  `RetrieveSeasonBulkJobAsync` (kinds `season_block_set_aside` and `season_block_release`, read by
  id, not listed). Both writes are retried safely with one Idempotency-Key, generated when none is
  given.
- `InventoryMode` on season create and update (`SeasonCreateRequest`, `SeasonUpdateRequest`; opt a
  season into season seats), read back on every season (`inventoryMode`).
- Webhook names `season.block.ready` and `season.block.released` (the webhooks service sends any
  name the API accepts).
- A season-seats season's date cancel (`CreateSeasonAmendmentAsync`) or past date
  (`MarkSeasonPerformancePastAsync`) can answer `202` while the date leaves every season seat:
  `SeasonsService.IsDateLeavePending` recognises it.
- New refusals come through `SeatLayerException` and its subclasses with `Code`:
  `season_block_not_enabled`, `block_exists`, `block_not_ready`, `season_not_draft_or_active`,
  `block_selection_empty`, `seat_not_in_block`, `season_block_set_aside`, `season_inventory_locked`,
  `date_leave_in_progress`.
  `InventoryMode` can also answer `season_block_packages` (more than one package),
  `season_block_on_sale`, `season_block_exists` and `invalid_inventory_mode`. The set-aside can
  also answer `season_block_packages`, `season_block_one_package`, `plan_not_published`,
  `season_block_undoing`, `chart_unavailable` and `dates_missing`, and the release
  `release_mismatch`. On `503 season_busy` or `season_not_configured`, send the same request again.

- A date its season cancelled never opens again: `TransitionEventSalesAsync` to `testable` or
  `live` and `ReopenAsync` answer `409 season_date_cancelled`, and `UpdateEventSeriesAsync` with
  `Sales = "on"` leaves it closed as a failed item of the job (`season_date_cancelled`; not in
  `failedDates`).
- `CreateSeasonAmendmentAsync` refuses to move (`reschedule`), postpone or replace a cancelled
  date, and `MarkSeasonPerformancePastAsync` refuses to mark one as taken place:
  `409 performance_cancelled`.
- `UpdateEventSeriesAsync` sends only the prices that change: each date keeps its own price for
  every category (or tier) left out, so weekend and weekday prices keep their difference.
- A season's `TransferCutoffHours` / `ReturnCutoffHours` of null means the club default
  (Settings › Ticket site), or until the date starts when the club has none.
- `CreateHolderTransferAsync` and `CreateHolderReturnAsync` are not stopped by the club's
  customer switches in Settings › Ticket site; cut-offs still apply.
- Cancelling a date with `CreateSeasonAmendmentAsync` voids its tickets as a `date_cancel_void`
  job, named by `SeasonsService.DateCancelVoidJobId(amendmentId)` (`sbj_void_…`); follow it with
  `RetrieveSeasonBulkJobAsync`. `season.ticket.voided` says `date_cancelled` for each Season
  ticket it voids.
- A Season package holds 2 to 50 dates. `SeasonsService.HolderImportRowsPerCall(dates)` gives the
  most rows one `CreateSeasonHolderImportAsync` call takes (100 up to 20 dates, 43 at 50); a call
  with more answers `422 invalid_rows` with `maxRows` in the exception's `Body`.
- `UpdateSeasonAsync` answers `singleTicketDates.jobRefused` when the `season_singles` job could
  not start; the change stands, and sending `SingleTickets = true` again opens any date still not
  open. An `UpdateSeasonAsync` retried with its first key and `ExpectedRevision` is not applied
  twice.
- A `CreateEventSeriesAsync` given up for its key answers `409 create_abandoned` with a message to
  send it again with a new idempotency key.
- `Seasons` grows from 48 to 87 operations: performances, package updates and prices, one-call
  publishing, checkout tests, occurrence returns and reclaims, holders, Season order refunds and
  cancellations, hosted renewal links, contacts and notices, renewal quotes, intents and
  checkouts, sales and seat reports, holder and
  order CSV exports, bulk refunds and the release of lapsed renewal offers, with their jobs.
- Added `Holders` (14 operations: customers, holder details and sessions, tickets, ticket
  transfers, returns, and renewals), `Orders` (9 operations: orders across events and Seasons, and an
  event's orders with refunds, cancellations, ticket emails, and CSV export), and `EventSeries`
  (5 operations).
- Added `Holders.CreateHolderReturnAsync`: give back a holder's seat on one date, one per ticket.
- `Events` gains 14 sales setup methods: buyer checkout choice, payment gateway, sales readiness,
  preflight and transitions, booking fee, and discount codes.
- 27 of the new mutations use exact header replay, so 41 client mutations now retry with one
  stable `Idempotency-Key`. Unsupported operations, including the show-once renewal link rotation,
  stay single-attempt.
- CSV exports return the raw text. `DeleteSeasonPlanAsync` and `DeleteEventDiscountCodeAsync`
  return a plain `Task` for the API's 204.
- Added `Seasons.RefundSeasonPerformanceAsync` (refund every order of a cancelled date as a job,
  with header replay; `SeasonPerformanceRefundRequest`), `Seasons.ListSeasonBulkJobsAsync`, and
  `Seasons.RetrieveSeasonBulkJobAsync`.
- `SeasonPackagePrice` takes `PriceTypeKey` (`adult`, `child`, `concession`, `senior`,
  `student`), left out when null.
- `SeasonAmendmentCreateRequest` takes `Refund` and `Reason`, for the new `postpone` and `cancel`
  kinds.
- `SeasonUpdateRequest` takes `CheckoutMode`, `TransferCutoffHours`, and `ReturnCutoffHours`; an
  assigned null cutoff is sent as null.
- `SeasonHolderImportRow` takes `HolderEmail` and `HolderName`, left out when null.
- `EventListRequest` takes `SeriesKey` to list one event series' dates.
- Added `Seasons.RetrieveSeasonRenewalQuoteAsync`: what renewing an offer costs, and whether SeatLayer checkout can take it now.
- Added `Seasons.CreateSeasonRenewalIntentAsync`: record a holder's intent for a renewal taken by phone or at the box office, so your own checkout can commit.
- Added `Seasons.CreateSeasonRenewalCheckoutAsync`: a SeatLayer checkout that renews an offer with no hosted page, with header replay (`SeasonRenewalCheckoutRequest`).
- Added `Holders.CreateHolderRenewalCheckoutAsync`: the same checkout for one of a holder's offers, with header replay.
- Added `Holders.DeclineHolderRenewalOfferAsync`: decline one of a holder's offers, with an optional reason.
- Added a `Seasons.DeclineSeasonRenewalOfferAsync` overload that takes a `reason`, kept on the offer as `declineReason`.
- `SeasonUpdateRequest.Audience` takes `embed_only` or `public`.
- `OpenSeasonSalesAsync` answers `warnings` (`checkout_test_missing` until a checkout test or rehearsal has passed) and can refuse with `409 plan_not_published` or `409 checkout_mode_not_chosen`.
- A cancelled date refunds per date only: an amendment's `Refund` is `none` or `per_date`, and `SeasonPerformanceRefundRequest.Amount` is `per_date` (`full` answers `422 date_refund_per_date_only`; refund a whole order with the order refund).
- `EventSeriesDatesRequest.RetryFailed` makes the failed dates again (`409 series_busy`, `422 nothing_to_retry`).
- `OrderListRequest.HolderRef` lists one holder's orders; orders carry `holderRef` and `customerId`, and `buyer.email` can be null (a box office sale with no email).
- Season holds, give-backs and date cancels can refuse with `performance_cancelled`, `refund_not_started` (503), `missing_manage_capability` (403) or `invalid_refund`; a holder's status can be `reserved`; hosted renewal readiness carries `missingPrices`.
- `EventSeriesCreateRequest` takes `FromEventKey`: an event you already set up becomes the first date under its own key, and every other date is a copy of it. `Name` and `ChartKey` are no longer required; give them, or `FromEventKey` (an `ArgumentException` otherwise). It refuses with `404 event_not_found`, or `422 event_has_no_date`, `event_in_season`, `event_in_performance_group`, `event_in_series` or `invalid_request`.
- Every date of an event series carries the series' plain name (`Hamlet`, not `Hamlet · 3 Nov`); tell dates apart by `startsAt`. `UpdateEventSeriesAsync` renames each date that carries the series name, and a series name cannot hold `{n}`, `{date}` or `{time}`.
- Added `Seasons.ReleaseSeasonLapsedOffersAsync`: release the seats of every lapsed renewal offer as a job (`202 {job}`), with header replay. An offer extended before its turn is skipped and keeps its seat.
- `Seasons.RetrieveSeasonHostedRenewalsAsync` and `Seasons.ListSeasonRenewalOffersAsync` page: new overloads take a `SeasonRenewalOfferPageRequest` (`Cursor` from the page's `nextCursor`, and `Limit`, 1-500 and 1-100). Both answers carry `nextCursor`, null on the last page, and a bad cursor or limit answers `400 invalid_cursor` or `invalid_limit`.
- `CreateSeasonRenewalOffersAsync` answers `201 {offers}` for 100 contracts or fewer, and `202 {job, batchId}` above that: a `renewal_run` job makes the offers. Follow it with `RetrieveSeasonBulkJobAsync`, then page the offers with `ListSeasonRenewalOffersAsync`. It can refuse with `409 job_mismatch` or `503 season_not_configured`.
- `CreateSeasonHolderImportFromSeasonAsync` answers `202 {job}` when a commit brings across more than 100 holders: a `holder_import` job, whose `summary` has the same counts when it completes. It can refuse with `409 job_mismatch`, `503 job_busy` or `503 season_not_configured`. A retrieved bulk job carries `summary`, empty until it completes.
- `CreateSeasonRenewalNoticesAsync` takes up to 20,000 offer ids; more answers `422 too_many_offer_ids`.
- A new `CreateSeasonRenewalNoticesAsync(seasonKey, offerIds, batchId)` overload takes `batchId` instead of offer ids: email every open offer one `CreateSeasonRenewalOffersAsync` batch made, such as the batch a `renewal_run` job made.
- Single tickets on a season: `SeasonCreateRequest` and `SeasonUpdateRequest` take `SingleTickets` (left out when null; the default is Season only; anything else answers `422 invalid_single_tickets`). Every season read carries `singleTickets`, and a season on sale may carry `singleTicketsNotOpen`. `UpdateSeasonAsync`, `OpenSeasonSalesAsync` and `ResumeSeasonSalesAsync` answer `singleTicketDates` (`direction`, `opened`, `closed`, `notOpened`, `jobId`) when they open or stop the dates' own sales; a `season_singles` job does it for more than 12 upcoming dates.

## 0.8.0 (2026-09-10)

- Added Event hosting regions: `Region` on the event create request, `defaultRegion` on workspace create, `UpdateDefaultRegionAsync`, and the `EventHostingRegions` constants. Events created without a region run in Western Europe.

## 0.7.0 — 2026-08-30

- Added `Seasons`, covering all 48 frozen secret-key Season operations: compatibility and
  catalogue, lifecycle and sales, trusted buyer handoff, incumbent imports and renewals,
  amendments, operations, outbox recovery, audit, and support export.
- Header-replay retries are limited to the eight Season operations whose API contract guarantees
  exact response replay. Show-once credentials and domain-exact lifecycle, booking, cancellation,
  and renewal commits remain single-attempt.
- Season allocations are identity-only and the API response declares host pricing authority.
  Buyer rehearsal validation sends no evidence body because SeatLayer discovers the retained
  hold, booking, cancellation, and delivered webhook chain automatically.

## 0.6.1

- Documentation only. Refreshes the README, adds frequently asked
  questions, and aligns package metadata. No API or behaviour changes.

## 0.6.0 — 2026-08-23

- Added exact immutable Event configuration binding reads and compare-and-set
  attach/detach through `Events.RetrieveConfigurationBindingAsync` and
  `Events.UpdateConfigurationBindingAsync`. Updates remain deliberately single-attempt.

## 0.5.0 — 2026-08-21

- Added `PerformanceGroups`, the trusted server resource for fixed two-to-eight
  performance runs. It creates and activates groups, mints one-time browser
  access, retrieves authoritative group holds, and confirms bookings with
  stable action and order references. Browser-only group routes remain outside
  this secret-key SDK.

- **Security/reliability:** Mutations now default to a single attempt. Automatic header-replay
  retries are limited to chart create/copy, template instantiation, event create, and workspace
  create, preventing transient failures from duplicating holds or best-available results and from
  issuing extra show-once credentials.

- Added `Templates.InstantiateTemplateAsync` for materializing published catalog templates as drafts,
  with header-replay idempotency.
- Added typed ticket-release list, full-list replacement, and close methods to `Events`.

## 0.2.0 — 2026-08-12

- Added typed channel allocation management and origin-bound buyer access sessions.
- Added channel-aware hold and booking controls, including explicit privileged override reasons.
- Added paginated booking lifecycle reads and encoded booking retrieval.
- Booking and cancellation calls now reject missing or blank stable booking references.
- Expanded the README with private-sale guidance and direct links across the SeatLayer SDK family.

## 0.1.0 — unreleased

First release of the SeatLayer .NET server SDK.

- `SeatLayerClient` with secret-key auth, per-attempt timeouts, and a `SendAsync` escape hatch.
- Services: `Charts`, `Events`, `Inventory`, `Sessions`, `Webhooks`, `Workspaces`.
- Every call is async and takes a `CancellationToken`; cancelling stops retries immediately
  rather than being treated as a transient fault.
- Automatic `Idempotency-Key` on every mutation, reused across retries so a retried booking
  cannot become two bookings.
- Retries on 429/408/5xx with exponential backoff and full jitter; honours `Retry-After`.
  4xx is never retried.
- Typed exceptions: `SeatLayerAuthException` (with `IsModeMismatch`),
  `SeatLayerConflictException` (with `Conflicts` and `IsSoldOut`), `SeatLayerRateLimitException`,
  `SeatLayerValidationException`, `SeatLayerNotFoundException`, `SeatLayerConnectionException`.
- `Webhook.Verify` — raw-body HMAC-SHA256 via `CryptographicOperations.FixedTimeEquals`.
- `CreateManageSessionAsync` requires explicit capabilities; the API's default grants
  `event:cancel`, which reverses paid bookings.
- `ListAllAsync` returns an `IAsyncEnumerable`, paging as you consume it.
- **No package dependencies** — `HttpClient`, `System.Text.Json` and `HMACSHA256` ship with
  the framework, so the SDK forces no version on your application.
- Supply your own `HttpClient` (from `IHttpClientFactory`) and the SDK will not dispose it,
  because it does not own its lifetime.

Requires .NET 8.
