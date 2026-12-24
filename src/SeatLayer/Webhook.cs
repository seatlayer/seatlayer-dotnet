using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SeatLayer;

/// <summary>
/// Webhook signature verification.
/// </summary>
/// <remarks>
/// <para>
/// The most security-sensitive thing an integrator writes by hand, and the two classic
/// mistakes are both easy to make and silent:
/// </para>
/// <list type="number">
///   <item>verifying against a re-serialised body, which changes bytes and fails — or
///   worse, gets "fixed" by skipping verification entirely;</item>
///   <item>comparing signatures with <c>==</c>, which leaks the expected value through
///   timing.</item>
/// </list>
/// <para>So the SDK does it, takes the RAW body, and compares in constant time.</para>
/// </remarks>
public static partial class Webhook
{
    private static readonly TimeSpan DefaultTolerance = TimeSpan.FromMinutes(5);

    // Anything after v1 is ignored, so a later signature version can be added to the header.
    [GeneratedRegex(@"\At=([0-9]{1,12}),v1=([0-9a-f]{64})(?:,|\z)")]
    private static partial Regex TimedSignature();

    /// <summary>
    /// Verifies a delivery and returns its decoded payload.
    /// </summary>
    /// <param name="payload">
    /// The RAW request body. In ASP.NET Core, enable buffering and read
    /// <c>Request.Body</c> directly — never a model-bound object re-serialised.
    /// </param>
    /// <param name="signature">The <c>X-SeatLayer-Signature</c> header value.</param>
    /// <param name="secret">The signing secret from webhook creation.</param>
    /// <remarks>
    /// NOTE ON REPLAY: this signature covers the body only, so a captured delivery stays valid.
    /// <see cref="VerifyTimed(ReadOnlySpan{byte}, string, string, TimeSpan?)"/> refuses an old one.
    /// With either, record each event's <c>occurrenceId</c> and ignore repeats: SeatLayer sends an
    /// event again when your endpoint did not answer.
    /// </remarks>
    /// <exception cref="SeatLayerWebhookVerificationException">The delivery is not ours.</exception>
    public static IReadOnlyDictionary<string, object?> Verify(
        ReadOnlySpan<byte> payload, string? signature, string secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            throw new SeatLayerWebhookVerificationException("A webhook signing secret is required.");
        }

        if (string.IsNullOrEmpty(signature))
        {
            throw new SeatLayerWebhookVerificationException("Missing X-SeatLayer-Signature header.");
        }

        var separator = signature.IndexOf('=');
        if (separator < 0
            || !signature.AsSpan(0, separator).SequenceEqual("sha256")
            || separator == signature.Length - 1)
        {
            throw new SeatLayerWebhookVerificationException(
                $"Unsupported signature format \"{signature}\"; expected \"sha256=<hex>\".");
        }

        return VerifiedPayload(payload, "", signature[(separator + 1)..], secret);
    }

    /// <summary>Convenience overload for callers holding the body as a string.</summary>
    public static IReadOnlyDictionary<string, object?> Verify(
        string payload, string? signature, string secret)
        => Verify(Encoding.UTF8.GetBytes(payload), signature, secret);

    /// <summary>
    /// Verifies a delivery's timed signature, refuses one sent too long ago, and returns its decoded
    /// payload. Call it instead of <see cref="Verify(ReadOnlySpan{byte}, string, string)"/>.
    /// </summary>
    /// <param name="payload">The RAW request body, as for <c>Verify</c>.</param>
    /// <param name="timedSignature">
    /// The <c>X-SeatLayer-Timed-Signature</c> header value, which every delivery carries.
    /// </param>
    /// <param name="secret">The signing secret from webhook creation.</param>
    /// <param name="tolerance">
    /// How far the delivery's time may be from your server's clock. Null is five minutes.
    /// </param>
    /// <remarks>
    /// Someone who captured a delivery cannot send it again later. A retry by SeatLayer is signed
    /// anew, so it passes; still record each event's <c>occurrenceId</c> and ignore repeats.
    /// </remarks>
    /// <exception cref="SeatLayerWebhookVerificationException">
    /// The delivery is not ours, or is too old.
    /// </exception>
    public static IReadOnlyDictionary<string, object?> VerifyTimed(
        ReadOnlySpan<byte> payload, string? timedSignature, string secret, TimeSpan? tolerance = null)
    {
        if (string.IsNullOrEmpty(secret))
        {
            throw new SeatLayerWebhookVerificationException("A webhook signing secret is required.");
        }

        if (string.IsNullOrEmpty(timedSignature))
        {
            throw new SeatLayerWebhookVerificationException("Missing X-SeatLayer-Timed-Signature header.");
        }

        var match = TimedSignature().Match(timedSignature);
        if (!match.Success)
        {
            throw new SeatLayerWebhookVerificationException(
                $"Unsupported signature format \"{timedSignature}\"; expected \"t=<unix seconds>,v1=<hex>\".");
        }

        var sentAt = match.Groups[1].Value;
        var verified = VerifiedPayload(payload, sentAt + ".", match.Groups[2].Value, secret);

        var allowed = (tolerance ?? DefaultTolerance).TotalSeconds;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        if (Math.Abs(now - long.Parse(sentAt, CultureInfo.InvariantCulture)) > allowed)
        {
            throw new SeatLayerWebhookVerificationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The delivery was sent more than {allowed} seconds from this server's clock."));
        }

        return verified;
    }

    /// <summary>Convenience overload for callers holding the body as a string.</summary>
    public static IReadOnlyDictionary<string, object?> VerifyTimed(
        string payload, string? timedSignature, string secret, TimeSpan? tolerance = null)
        => VerifyTimed(Encoding.UTF8.GetBytes(payload), timedSignature, secret, tolerance);

    private static IReadOnlyDictionary<string, object?> VerifiedPayload(
        ReadOnlySpan<byte> payload, string prefix, string provided, string secret)
    {
        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret));
        hmac.AppendData(Encoding.UTF8.GetBytes(prefix));
        hmac.AppendData(payload);
        var expected = Convert.ToHexString(hmac.GetHashAndReset()).ToLowerInvariant();

        // FixedTimeEquals is constant time and handles a length mismatch without leaking
        // which of the two failures occurred.
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(provided)))
        {
            throw new SeatLayerWebhookVerificationException("Webhook signature did not match.");
        }

        try
        {
            return Json.ToDictionary(Encoding.UTF8.GetString(payload));
        }
        catch (Exception error)
        {
            throw new SeatLayerWebhookVerificationException(
                $"Signature verified but the body is not valid JSON: {error.Message}");
        }
    }
}
