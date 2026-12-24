using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace SeatLayer.Tests;

/// <summary>
/// Answers request n with <c>answer(n)</c>. An empty answer drops the connection, and so does
/// one that promises more than it sends.
/// </summary>
internal sealed class SocketServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Func<int, string> _answer;
    private readonly ConcurrentQueue<string> _arrived = new();

    internal SocketServer(Func<int, string> answer)
    {
        _answer = answer;
        _listener.Start();
        _ = AcceptAsync();
    }

    internal string Url => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";

    /// <summary><c>"&lt;connection number&gt; &lt;METHOD&gt; &lt;path&gt;"</c> for every request that arrived.</summary>
    internal string[] Arrived => _arrived.ToArray();

    public void Dispose() => _listener.Stop();

    private async Task AcceptAsync()
    {
        try
        {
            for (var number = 1; ; number++)
            {
                _ = ServeAsync(await _listener.AcceptTcpClientAsync(), number);
            }
        }
        catch (Exception error) when (error is SocketException or ObjectDisposedException)
        {
            // Stopped: the test is over.
        }
    }

    private async Task ServeAsync(TcpClient connection, int number)
    {
        using var client = connection;
        using var reader = new StreamReader(client.GetStream(), Encoding.ASCII);
        while (await reader.ReadLineAsync() is { } line)
        {
            var length = 0;
            while (await reader.ReadLineAsync() is { Length: > 0 } header)
            {
                if (header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                {
                    length = int.Parse(header.AsSpan(15));
                }
            }

            if (length > 0)
            {
                await reader.ReadBlockAsync(new char[length]);
            }

            _arrived.Enqueue($"{number} {line[..line.LastIndexOf(' ')]}");
            var answer = _answer(_arrived.Count);
            await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes(answer));
            if (answer.Length == 0 || answer.Contains("Content-Length: 100"))
            {
                return;
            }
        }
    }
}

public class TransportTests
{
    private const string Whole = "HTTP/1.1 200 OK\r\nContent-Length: 13\r\n\r\n{\"events\":[]}";
    private const string Cut = "HTTP/1.1 200 OK\r\nContent-Length: 100\r\n\r\n{\"events\":";

    private static string Refusal(int status, int retryAfter)
        => $"HTTP/1.1 {status} Refused\r\nRetry-After: {retryAfter}\r\nContent-Length: 0\r\n\r\n";

    private static SeatLayerClient Client(SocketServer server)
        => new("sk_test_abc", new SeatLayerClientOptions { BaseUrl = server.Url });

    [Fact]
    public async Task ASingleAttemptMutationIsNotResentOnAClosedConnection()
    {
        // The first request on a connection is answered, the next one is dropped: what a
        // mutation meets when the server closes an idle connection.
        using var server = new SocketServer(n => n % 2 == 1 ? Whole : "");
        using var client = Client(server);

        await client.ReadyAsync();
        await Assert.ThrowsAsync<SeatLayerConnectionException>(() => client.Events.DeleteAsync("gala"));
        await client.ReadyAsync();
        await Assert.ThrowsAsync<SeatLayerConnectionException>(() => client.Events.CloseAsync("gala"));

        Assert.Equal(
            new[]
            {
                "1 GET /health/ready", "1 DELETE /v1/events/gala",
                "2 GET /health/ready", "2 POST /v1/events/gala/close",
            },
            server.Arrived);
    }

    [Fact]
    public async Task AReadWhoseAnswerWasCutIsRetried()
    {
        using var server = new SocketServer(n => n == 1 ? Cut : Whole);
        using var client = Client(server);

        await client.ReadyAsync();

        Assert.Equal(2, server.Arrived.Length);
    }

    [Fact]
    public async Task WaitsWhatA503AsksFor()
    {
        using var server = new SocketServer(n => n == 1 ? Refusal(503, 1) : Whole);
        using var client = Client(server);

        var started = Stopwatch.StartNew();
        await client.ReadyAsync();

        Assert.True(started.Elapsed >= TimeSpan.FromSeconds(1), $"waited only {started.Elapsed}");
        Assert.Equal(2, server.Arrived.Length);
    }

    [Theory]
    [InlineData(503, 11)]
    [InlineData(429, 61)]
    public async Task ALongWaitComesBackAtOnce(int status, int retryAfter)
    {
        using var server = new SocketServer(_ => Refusal(status, retryAfter));
        using var client = Client(server);

        var error = await Assert.ThrowsAnyAsync<SeatLayerException>(() => client.ReadyAsync());

        Assert.Equal(status, error.Status);
        Assert.Single(server.Arrived);
        if (error is SeatLayerRateLimitException limited)
        {
            Assert.Equal(retryAfter, limited.RetryAfterSeconds);
        }
    }

    [Fact]
    public async Task RefusesAnIdempotencyKeyEndingInALineBreak()
    {
        using var client = new SeatLayerClient("sk_test_abc");
        await Assert.ThrowsAsync<ArgumentException>(
            () => client.SendAsync(HttpMethod.Post, "/v1/x", idempotencyKey: "order-1\n"));
    }
}
