using System.Security.Cryptography;
using System.Text;
using SeatLayer;
using Xunit;

namespace SeatLayer.Tests;

public class WebhookTests
{
    private const string Secret = "whsec_test";
    private const string Payload = "{\"occurrenceId\":\"occ_1\",\"name\":\"Zoë\"}";

    private static string Hex(string signed, string secret) => Convert.ToHexString(
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(signed))).ToLowerInvariant();

    private static string Sign(string payload) => $"sha256={Hex(payload, Secret)}";

    private static long SecondsAgo(int seconds) => DateTimeOffset.UtcNow.ToUnixTimeSeconds() - seconds;

    private static string SignTimed(string payload, long sentAt, string secret = Secret)
        => $"t={sentAt},v1={Hex($"{sentAt}.{payload}", secret)}";

    private static void AssertRefused(string message, Action verify)
        => Assert.Contains(message, Assert.Throws<SeatLayerWebhookVerificationException>(verify).Message);

    [Fact]
    public void VerifyAcceptsASignedDelivery()
    {
        Assert.Equal("Zoë", Webhook.Verify(Payload, Sign(Payload), Secret)["name"]);
        Assert.Equal("Zoë", Webhook.Verify(Encoding.UTF8.GetBytes(Payload), Sign(Payload), Secret)["name"]);
    }

    [Fact]
    public void VerifyRefusesWhatIsNotOurs()
    {
        AssertRefused("did not match", () => Webhook.Verify(Payload + " ", Sign(Payload), Secret));
        AssertRefused("did not match", () => Webhook.Verify(Payload, Sign(Payload), "whsec_other"));
        AssertRefused("did not match", () => Webhook.Verify(Payload, Sign(Payload)[..^1], Secret));
        AssertRefused("Missing X-SeatLayer-Signature", () => Webhook.Verify(Payload, null, Secret));
        AssertRefused("Unsupported signature format", () => Webhook.Verify(Payload, "md5=abc", Secret));
        AssertRefused("secret is required", () => Webhook.Verify(Payload, Sign(Payload), ""));
        AssertRefused("not valid JSON", () => Webhook.Verify("not json", Sign("not json"), Secret));
    }

    [Fact]
    public void VerifyTimedAcceptsADeliverySentNow()
    {
        var header = SignTimed(Payload, SecondsAgo(240));

        Assert.Equal("Zoë", Webhook.VerifyTimed(Payload, header, Secret)["name"]);
        Assert.Equal("Zoë", Webhook.VerifyTimed(Encoding.UTF8.GetBytes(Payload), header, Secret)["name"]);
        // A signature version added to the header later must not stop today's check.
        Assert.Equal("Zoë", Webhook.VerifyTimed(Payload, header + ",v2=abc", Secret)["name"]);
        Assert.Equal("Zoë", Webhook.VerifyTimed(
            Payload, SignTimed(Payload, SecondsAgo(420)), Secret, TimeSpan.FromMinutes(10))["name"]);
    }

    [Fact]
    public void VerifyTimedRefusesAnOldDeliverySentAgain()
    {
        var old = SignTimed(Payload, SecondsAgo(3600));

        AssertRefused("more than 300 seconds", () => Webhook.VerifyTimed(Payload, old, Secret));
        AssertRefused("more than 300 seconds", () => Webhook.VerifyTimed(
            Payload, SignTimed(Payload, SecondsAgo(-3600)), Secret));
        AssertRefused("did not match", () => Webhook.VerifyTimed(
            Payload, $"t={SecondsAgo(0)},{old[(old.IndexOf(',') + 1)..]}", Secret));
    }

    [Fact]
    public void VerifyTimedRefusesWhatIsNotOurs()
    {
        var header = SignTimed(Payload, SecondsAgo(0));

        AssertRefused("did not match", () => Webhook.VerifyTimed(Payload + " ", header, Secret));
        AssertRefused("did not match", () => Webhook.VerifyTimed(Payload, header, "whsec_other"));
        AssertRefused("Missing X-SeatLayer-Timed-Signature", () => Webhook.VerifyTimed(Payload, null, Secret));
        AssertRefused("Unsupported signature format", () => Webhook.VerifyTimed(Payload, Sign(Payload), Secret));
        AssertRefused("Unsupported signature format", () => Webhook.VerifyTimed(Payload, header + "\n", Secret));
        AssertRefused("secret is required", () => Webhook.VerifyTimed(Payload, header, ""));
    }
}
