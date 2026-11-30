
using System.Net;

namespace Pupocalypse.Api.Http;

/// <summary>
/// Retries on HTTP 429, honoring Retry-After when present, otherwise exponential backoff.
/// </summary>
public sealed class RetryAfterHandler : DelegatingHandler
{
    public const int DefaultMaxRetries = 3;

    private readonly ILogger<RetryAfterHandler> _logger;
    private readonly int _maxRetries;
    private readonly TimeSpan _baseDelay;
    private readonly Func<int, TimeSpan, CancellationToken, Task>? _delayOverride;

    public RetryAfterHandler(
        ILogger<RetryAfterHandler> logger,
        int maxRetries = DefaultMaxRetries,
        TimeSpan? baseDelay = null,
        Func<int, TimeSpan, CancellationToken, Task>? delayOverride = null)
    {
        _logger = logger;
        _maxRetries = maxRetries;
        _baseDelay = baseDelay ?? TimeSpan.FromSeconds(1);
        _delayOverride = delayOverride;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Content is not null)
        {
            await request.Content.LoadIntoBufferAsync(cancellationToken);
        }

        HttpResponseMessage? response = null;
        for (var attempt = 0; ; attempt++)
        {
            response?.Dispose();
            response = await base.SendAsync(request, cancellationToken);

            if (response.StatusCode != HttpStatusCode.TooManyRequests || attempt >= _maxRetries)
            {
                return response;
            }

            var delay = ParseRetryAfter(response) ?? TimeSpan.FromMilliseconds(_baseDelay.TotalMilliseconds * Math.Pow(2, attempt));
            _logger.LogWarning(
                "RescueGroups returned 429 Too Many Requests (attempt {Attempt}/{Max}). Waiting {Delay} before retry.",
                attempt + 1,
                _maxRetries,
                delay);

            response.Dispose();
            response = null;

            if (_delayOverride is not null)
            {
                await _delayOverride(attempt, delay, cancellationToken);
            }
            else
            {
                await Task.Delay(delay, cancellationToken);
            }
        }
    }

    internal static TimeSpan? ParseRetryAfter(HttpResponseMessage response)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter is null)
        {
            return null;
        }

        if (retryAfter.Delta is { } delta && delta > TimeSpan.Zero)
        {
            return delta;
        }

        if (retryAfter.Date is { } date)
        {
            var wait = date - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
            {
                return wait;
            }
        }

        return null;
    }
}
