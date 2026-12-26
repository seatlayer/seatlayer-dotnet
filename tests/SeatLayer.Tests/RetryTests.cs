using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace SeatLayer.Tests;

/// <summary>When a call goes out again while the API is slow or away, and when it must not.</summary>
public class RetryTests
{
    /// <summary>One scripted answer: a status with a body, or an error.</summary>
    private sealed record Answer(int Status, string Body = "{}", string? RetryAfter = null, Exception? Error = null);

    private static readonly Answer Done = new(200, "{\"ok\":true}");
    private static readonly Answer Held = new(201, "{\"holdId\":\"h_1\"}");
    private static readonly Answer Away = new(503, "{\"error\":\"unavailable\"}");
    private static readonly Answer Running = new(409, "{\"error\":\"idempotency_in_progress\"}", "1");
    private static readonly Answer Limited = new(429, "{\"error\":\"rate_limited\"}", "60");
    private static readonly Answer Lost = new(0, Error: new HttpRequestException("the connection was dropped"));
    private static readonly Answer Refused = new(
        0, Error: new HttpRequestException(HttpRequestError.ConnectionError, "connection refused"));

    /// <summary>A client whose tries get these answers, and what it sent and waited.</summary>
    private sealed class Script : HttpMessageHandler
    {
        private readonly Queue<Answer> _answers;

        internal Script(IEnumerable<Answer> answers, SeatLayerClientOptions? options = null)
        {
            _answers = new Queue<Answer>(answers);
            options ??= new SeatLayerClientOptions();
            options.HttpClient = new HttpClient(this);
            Client = new SeatLayerClient("sk_test_abc", options)
            {
                Sleep = (wait, _) =>
                {
                    Waits.Add(wait.TotalSeconds);
                    return Task.CompletedTask;
                },
            };
        }

        internal SeatLayerClient Client { get; }

        internal List<(string? Key, string? Body)> Sent { get; } = new();

        internal List<double> Waits { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var key = request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null;
            Sent.Add((key, request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
            var answer = _answers.Dequeue();
            if (answer.Error is not null)
            {
                throw answer.Error;
            }

            var response = new HttpResponseMessage((HttpStatusCode)answer.Status)
            {
                Content = new StringContent(answer.Body, Encoding.UTF8, "application/json"),
            };
            if (answer.RetryAfter is not null)
            {
                response.Headers.Add("Retry-After", answer.RetryAfter);
            }

            return response;
        }
    }

    private static Script Play(params Answer[] answers) => new(answers);

    private static string? BodyKey((string? Key, string? Body) sent)
        => (string?)JsonNode.Parse(sent.Body!)!["idempotencyKey"];

    // ---------- an API that is away for a moment ----------

    [Fact]
    public async Task ACallIsSentFiveTimesOverSevenSeconds()
    {
        var script = Play(Away, Refused, Lost, Away, Done);
        await script.Client.Events.ListAsync();

        Assert.Equal(5, script.Sent.Count);
        Assert.Collection(
            script.Waits,
            wait => Assert.InRange(wait, 0.5, 0.625),
            wait => Assert.InRange(wait, 1, 1.25),
            wait => Assert.InRange(wait, 2, 2.5),
            wait => Assert.InRange(wait, 4, 5));
    }

    [Fact]
    public async Task TheLastFailureComesBack()
    {
        var script = Play(Away, Away, Away, Away, new Answer(502));

        var error = await Assert.ThrowsAsync<SeatLayerException>(() => script.Client.Events.ListAsync());

        Assert.Equal(502, error.Status);
        Assert.Equal(5, script.Sent.Count);
    }

    [Fact]
    public async Task NothingIsSentWithoutTimeForAnotherTry()
    {
        var script = new Script(
            new[] { Away }, new SeatLayerClientOptions { TotalTimeout = TimeSpan.FromSeconds(1.2) });

        await Assert.ThrowsAsync<SeatLayerException>(() => script.Client.Events.ListAsync());

        Assert.Single(script.Sent);
    }

    [Fact]
    public async Task ARateLimitMayPassTheDefaultTotalNeverAChosenOne()
    {
        var script = Play(Limited, Done);
        await script.Client.Events.ListAsync();
        Assert.InRange(Assert.Single(script.Waits), 60, 61);

        script = new Script(
            new[] { Limited }, new SeatLayerClientOptions { TotalTimeout = TimeSpan.FromSeconds(60) });
        await Assert.ThrowsAsync<SeatLayerRateLimitException>(() => script.Client.Events.ListAsync());
        Assert.Single(script.Sent);
    }

    [Fact]
    public async Task AnAnswerThatIsNotJsonIsAConnectionError()
    {
        var script = Play(new Answer(200, "<html>"));

        await Assert.ThrowsAsync<SeatLayerConnectionException>(() => script.Client.Events.ListAsync());

        Assert.Single(script.Sent);
    }

    // ---------- time limits ----------

    [Theory]
    [InlineData(Repeat.Read, true, 5, 5)]
    [InlineData(Repeat.Read, true, 1, 30)]
    [InlineData(Repeat.Read, false, 5, 30)]
    [InlineData(Repeat.Safe, true, 5, 30)]
    internal void OnlyTheFirstTryOfAReadIsShort(Repeat repeat, bool cutFirstRead, int tries, int seconds)
    {
        var limits = new Retry.Limits(tries, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(60), false);
        var retry = new Retry(repeat, limits, cutFirstRead);

        Assert.Equal(seconds, retry.Start().TotalSeconds);
        retry.AfterConnectionError(neverSent: false);
        Assert.Equal(30, retry.Start().TotalSeconds);
    }

    [Fact]
    public async Task AnAnswerThatNeverComesEnds()
    {
        using var server = new SocketServer(_ =>
        {
            Thread.Sleep(3000);
            return "";
        });
        using var client = new SeatLayerClient("sk_test_abc", new SeatLayerClientOptions
        {
            BaseUrl = server.Url, Timeout = TimeSpan.FromSeconds(0.3), MaxRetries = 1,
        });

        var started = Stopwatch.StartNew();
        var error = await Assert.ThrowsAsync<SeatLayerConnectionException>(() => client.Events.ListAsync());

        Assert.Contains("no answer within 0.3 seconds", error.Message);
        Assert.True(started.Elapsed < TimeSpan.FromSeconds(2.5), $"took {started.Elapsed}");
    }

    [Fact]
    public async Task ACancelledTokenEndsTheWait()
    {
        using var server = new SocketServer(_ => "HTTP/1.1 503 Away\r\nContent-Length: 0\r\n\r\n");
        using var client = new SeatLayerClient("sk_test_abc", new SeatLayerClientOptions { BaseUrl = server.Url });
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(0.25));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.Events.ListAsync(cancellationToken: cancel.Token));

        Assert.Single(server.Arrived);
    }

    [Fact]
    public void ALimitMustBeMoreThanNothing()
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => new SeatLayerClient("sk_test_abc", new SeatLayerClientOptions { TotalTimeout = TimeSpan.Zero }));

    // ---------- a change that could happen twice ----------

    [Theory]
    [InlineData(0)]
    [InlineData(408)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task AChangeThatMayHaveHappenedIsSentOnce(int status)
    {
        var script = Play(status == 0 ? Lost : new Answer(status));

        await Assert.ThrowsAnyAsync<Exception>(() => script.Client.Inventory.BlockAsync("ev_1", new[] { "A-1" }));

        Assert.Single(script.Sent);
    }

    [Fact]
    public async Task AChangeTheApiDidNotSeeOrRefusedIsSentAgain()
    {
        var script = Play(Refused, Limited, Done);

        await script.Client.Inventory.BlockAsync("ev_1", new[] { "A-1" });

        Assert.Equal(3, script.Sent.Count);
    }

    [Fact]
    public async Task ARefusedConnectionIsToldFromADroppedOne()
    {
        var waits = 0;
        using var server = new SocketServer(_ => "");
        using var client = new SeatLayerClient(
            "sk_test_abc", new SeatLayerClientOptions { BaseUrl = server.Url, MaxRetries = 2 })
        {
            Sleep = (_, _) =>
            {
                waits++;
                return Task.CompletedTask;
            },
        };
        Task Block() => client.Inventory.BlockAsync("ev_1", new[] { "A-1" });

        await Assert.ThrowsAsync<SeatLayerConnectionException>(Block);
        Assert.Equal(0, waits);

        server.Dispose();
        await Assert.ThrowsAsync<SeatLayerConnectionException>(Block);
        Assert.Equal(1, waits);
    }

    // ---------- a refund ----------

    [Fact]
    public async Task ARefundWaitsForTheTryThatIsStillRunning()
    {
        var script = Play(Lost, Running, Running, Running, Running, Running, Running, Done);

        var result = await script.Client.Orders.RefundEventOrderAsync("ev_1", "ord_1");

        Assert.Equal(true, result["ok"]);
        Assert.Equal(8, script.Sent.Count);
        Assert.NotNull(Assert.Single(script.Sent.Select(sent => sent.Key).Distinct()));
        Assert.All(script.Waits.Skip(1), wait => Assert.True(wait >= 1));
    }

    [Fact]
    public async Task ARefundGivesTheServerErrorBackNotTheKeyItLeftOpen()
    {
        var script = Play(new Answer(500, "{\"error\":\"internal\"}"), Running);

        var error = await Assert.ThrowsAsync<SeatLayerException>(
            () => script.Client.Orders.RefundEventOrderAsync("ev_1", "ord_1"));

        Assert.Equal("internal", error.Code);
        Assert.Equal(2, script.Sent.Count);
    }

    [Fact]
    public async Task ARefundIsNotSentAgainWhenTheApiSaysSo()
    {
        var script = Play(new Answer(502, "{\"error\":\"refund_unknown\",\"retryable\":false}"));

        await Assert.ThrowsAsync<SeatLayerException>(
            () => script.Client.Orders.RefundEventOrderAsync("ev_1", "ord_1"));

        Assert.Single(script.Sent);
    }

    [Fact]
    public async Task AFailedRefundNamesItsKey()
    {
        var script = new Script(new[] { Away, Lost }, new SeatLayerClientOptions { MaxRetries = 1 });
        Task Refund() => script.Client.Orders.RefundEventOrderAsync("ev_1", "ord_1");

        var answered = await Assert.ThrowsAsync<SeatLayerException>(Refund);
        var lost = await Assert.ThrowsAsync<SeatLayerConnectionException>(Refund);

        Assert.NotNull(answered.IdempotencyKey);
        Assert.Equal(script.Sent[0].Key, answered.IdempotencyKey);
        Assert.NotNull(lost.IdempotencyKey);
        Assert.Equal(script.Sent[1].Key, lost.IdempotencyKey);
    }

    // ---------- holds and bookings ----------

    [Fact]
    public async Task AHoldIsSentAgainWithAKeyOfItsOwn()
    {
        var script = Play(Lost, Held, Held, Away, Held);
        var inventory = script.Client.Inventory;

        Assert.Equal("h_1", (await inventory.HoldAsync("ev_1", new[] { "A-1" }))["holdId"]);
        await inventory.HoldAsync(
            "ev_1", new HoldRequest { Labels = new[] { "A-1" }, IdempotencyKey = "order-1" });
        await inventory.HoldBestAvailableAsync("ev_1", new BestAvailableRequest { Qty = 2 });

        var keys = script.Sent.Select(BodyKey).ToList();
        Assert.All(keys, Assert.NotNull);
        Assert.Equal(new[] { keys[0], keys[0], keys[2], keys[3], keys[3] }, keys);
        Assert.Equal(3, keys.Distinct().Count());
        Assert.Equal(new[] { null, null, "order-1", null, null }, script.Sent.Select(sent => sent.Key));
    }

    [Fact]
    public async Task AHoldThatReplacesAnotherOneIsSentOnce()
    {
        var script = Play(Lost);

        await Assert.ThrowsAsync<SeatLayerConnectionException>(() => script.Client.Inventory.HoldAsync(
            "ev_1", new HoldRequest { Labels = new[] { "A-1" }, ReplaceHoldId = "h_0" }));

        Assert.Null(BodyKey(Assert.Single(script.Sent)));
    }

    [Fact]
    public async Task AHoldIsReleasedAgainWhenTheAnswerGotLost()
    {
        var script = Play(Lost, Done);

        await script.Client.Inventory.ReleaseAsync("ev_1", new[] { "A-1" }, "h_1");

        Assert.Equal(2, script.Sent.Count);
        Assert.Equal(script.Sent[0], script.Sent[1]);
    }

    [Fact]
    public async Task ABookingNamesTheObjectsThatALostTryBooked()
    {
        var repeated = new Answer(200, "{\"booked\":[],\"alreadyBooked\":[\"A-1\"]}");
        var script = Play(Lost, repeated, repeated);
        var inventory = script.Client.Inventory;

        var afterLostTry = await inventory.BoxOfficeBookAsync("ev_1", new[] { "A-1" }, "order-1");
        // Without a lost try the answer is passed on as it is.
        var asked = await inventory.BookLabelsAsync("ev_1", new[] { "A-1" }, "order-1");

        Assert.Equal("[\"A-1\"]", JsonSerializer.Serialize(afterLostTry["booked"]));
        Assert.Equal("[]", JsonSerializer.Serialize(asked["booked"]));
    }

    [Fact]
    public async Task ASeasonOrRunBookingGoesOutAgainUnderItsActionId()
    {
        var calls = new Func<SeatLayerClient, Task>[]
        {
            client => client.Seasons.BookSeasonHoldAsync("sea_1", "sop_1",
                new SeasonBookHoldRequest { BookActionId = "book-1", BookingRef = "order-1" }),
            client => client.Seasons.CancelSeasonBookingAsync("sea_1", "book-1", new SeasonCancelBookingRequest
            {
                CancelActionId = "cancel-1", BookingRef = "order-1", PlanActivationId = "pa_1", RightDisposition = "release",
            }),
            client => client.Seasons.CommitSeasonRenewalOfferAsync("sea_1", "sro_1", new SeasonRenewalCommitRequest
            {
                CommitActionId = "commit-1", OrderRef = "order-1", BookingRef = "order-1", PlanActivationId = "pa_1",
            }),
            client => client.PerformanceGroups.BookHoldAsync("pg_1", "pgh_1",
                new PerformanceGroupBookRequest { BookActionId = "book-1", BookingRef = "order-1" }),
        };
        foreach (var call in calls)
        {
            var script = Play(Lost, new Answer(503, "{\"error\":\"temporarily_unavailable\"}"), new Answer(200, "{}"));

            await call(script.Client);

            Assert.Equal(3, script.Sent.Count);
            Assert.Single(script.Sent.Distinct());
        }
    }
}
