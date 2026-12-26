using System.Diagnostics;

namespace SeatLayer;

/// <summary>What sending a call again can do.</summary>
internal enum Repeat
{
    /// <summary>It could happen twice, so it is sent again only when the API certainly did not act on it.</summary>
    Once,

    /// <summary>Nothing. A read changes nothing.</summary>
    Read,

    /// <summary>Nothing. The API answers a known <c>Idempotency-Key</c> with the first answer.</summary>
    HeaderReplay,

    /// <summary>
    /// Nothing. The request itself names what it did: a booking reference, a hold's own key,
    /// the hold to release.
    /// </summary>
    Safe,
}

/// <summary>When one call goes out again, and how long it waits first.</summary>
/// <remarks>
/// Kept apart from the transport so the rules can be read in one place. Every SeatLayer
/// server SDK follows the same ones.
/// </remarks>
internal sealed class Retry
{
    /// <summary>The wait before the second try. It doubles with every further try.</summary>
    private static readonly TimeSpan FirstWait = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan LongestBackoff = TimeSpan.FromSeconds(8);

    /// <summary>A rate limit that names no wait.</summary>
    private static readonly TimeSpan RateLimitWait = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The longest Retry-After the client waits through on its own. A rate-limit window rolls
    /// over within a minute. A longer wait goes back to the caller as the exception, which
    /// carries the number, instead of blocking a request handler for it.
    /// </summary>
    private static readonly TimeSpan MaxRateLimitWait = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan MaxUnavailableWait = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The first try of a read gets this long, then a second one goes out with the full time
    /// limit. A server that is just starting can keep one request waiting for many seconds
    /// while it answers the next one at once.
    /// </summary>
    private static readonly TimeSpan FirstReadTimeout = TimeSpan.FromSeconds(5);

    /// <summary>A try with less time than this left is not worth starting.</summary>
    private static readonly TimeSpan ShortestTry = TimeSpan.FromSeconds(1);

    private readonly Repeat _repeat;
    private readonly Limits _limits;
    private readonly bool _cutFirstRead;
    private readonly long _started = Stopwatch.GetTimestamp();
    private TimeSpan _total;
    private int _sent;

    /// <summary>
    /// Tries that got no usable answer. An answer that the first try is still running is not one.
    /// </summary>
    private int _failures;
    private int _stillRunning;
    private SeatLayerException? _crashed;

    /// <param name="Tries">The most times one call is sent.</param>
    /// <param name="Timeout">The time limit of one try.</param>
    /// <param name="Total">The time limit of the whole call.</param>
    /// <param name="TotalIsChosen">
    /// Only the wait a 429 asks for may go past the default total, and nothing goes past a
    /// chosen one.
    /// </param>
    internal sealed record Limits(int Tries, TimeSpan Timeout, TimeSpan Total, bool TotalIsChosen);

    internal Retry(Repeat repeat, Limits limits, bool cutFirstRead)
    {
        _repeat = repeat;
        _limits = limits;
        _total = limits.Total;
        _cutFirstRead = cutFirstRead && repeat == Repeat.Read;
    }

    private TimeSpan Left => _total - Stopwatch.GetElapsedTime(_started);

    private bool IsLastTry => _failures >= _limits.Tries - 1;

    /// <summary>The answer to a call that was sent more than once may be about an earlier try.</summary>
    internal bool IsRepeated => _sent > 1;

    /// <summary>Counts one more try and returns its time limit.</summary>
    internal TimeSpan Start()
    {
        _sent++;
        var limit = Shorter(_limits.Timeout, Left);
        if (_cutFirstRead && _sent == 1 && !IsLastTry)
        {
            limit = Shorter(limit, FirstReadTimeout);
        }

        // More than nothing even when the time is up: the first try always goes out.
        return Longer(limit, TimeSpan.FromMilliseconds(1));
    }

    /// <summary>The wait before the next try after a failed connection, or null to give up.</summary>
    internal TimeSpan? AfterConnectionError(bool neverSent)
    {
        var again = !IsLastTry && (_repeat != Repeat.Once || neverSent);
        _failures++;
        return again ? Affordable(WithJitter(Backoff(_failures))) : null;
    }

    /// <summary>The wait before the next try after an error answer, or null to give up.</summary>
    /// <exception cref="SeatLayerException">An earlier error that says more than this one.</exception>
    internal TimeSpan? AfterApiError(SeatLayerException error, double? retryAfter)
    {
        if (_repeat == Repeat.HeaderReplay && error.Code == "idempotency_in_progress")
        {
            // An earlier try is still running, and its answer will be this call's answer.
            // After a 500 nothing is running any more: the 500 is the news.
            if (_crashed is not null)
            {
                throw _crashed;
            }

            _stillRunning++;
            return Affordable(AnswerWait(error.Status, Math.Min(_stillRunning, 4), retryAfter));
        }

        var again = !IsLastTry && IsWorthwhile(error);
        _failures++;
        if (error.Status == 500)
        {
            _crashed = error;
        }

        var wait = again ? AnswerWait(error.Status, _failures, retryAfter) : null;
        if (wait is { } rateLimited && error.Status == 429 && !_limits.TotalIsChosen)
        {
            _total += rateLimited;
        }

        return Affordable(wait);
    }

    /// <summary>
    /// 429 and 5xx are transient by definition. A 4xx is the API saying the request itself is
    /// wrong, and sending it again only delays the error the caller needs to see.
    /// </summary>
    private bool IsWorthwhile(SeatLayerException error)
    {
        // A refused call did nothing, whatever it was.
        if (error.Status == 429)
        {
            return true;
        }

        // After any other failure a call that could happen twice is not repeated.
        if (_repeat == Repeat.Once)
        {
            return false;
        }

        // The API knows when even the same key must not be sent again.
        if (_repeat == Repeat.HeaderReplay && error.Body.TryGetValue("retryable", out var value) && value is false)
        {
            return false;
        }

        return error.Status is 408 or (>= 500 and < 600);
    }

    /// <summary>Null when the API asked for more than the client waits.</summary>
    private static TimeSpan? AnswerWait(int status, int failures, double? retryAfter)
    {
        var own = Backoff(failures);
        if (retryAfter is not { } seconds)
        {
            return WithJitter(status == 429 ? Longer(own, RateLimitWait) : own);
        }

        var longest = status == 429 ? MaxRateLimitWait : MaxUnavailableWait;
        return seconds <= longest.TotalSeconds
            ? WithJitter(Longer(own, TimeSpan.FromSeconds(seconds)))
            : null;
    }

    private TimeSpan? Affordable(TimeSpan? wait) => Left - wait >= ShortestTry ? wait : null;

    private static TimeSpan Backoff(int failures)
        => Shorter(LongestBackoff, FirstWait * Math.Pow(2, failures - 1));

    /// <summary>
    /// Up to a quarter longer, at most a second, so clients that failed at the same moment do
    /// not come back at the same moment.
    /// </summary>
    private static TimeSpan WithJitter(TimeSpan wait)
        => wait + (Random.Shared.NextDouble() * Shorter(wait / 4, TimeSpan.FromSeconds(1)));

    private static TimeSpan Shorter(TimeSpan one, TimeSpan other) => one < other ? one : other;

    private static TimeSpan Longer(TimeSpan one, TimeSpan other) => one > other ? one : other;
}
