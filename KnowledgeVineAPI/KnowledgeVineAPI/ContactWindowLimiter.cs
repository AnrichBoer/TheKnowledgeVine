using System.Threading.RateLimiting;

namespace KnowledgeVineAPI;

internal sealed class ContactWindowLimiter : RateLimiter
{
    private readonly RateLimiter burst;
    private readonly RateLimiter hourly;
    private int disposed;

    public ContactWindowLimiter(int burstLimit, TimeSpan burstWindow, int hourlyLimit, TimeSpan hourlyWindow)
    {
        burst = Window(burstLimit, burstWindow);
        hourly = Window(hourlyLimit, hourlyWindow);
    }

    private static FixedWindowRateLimiter Window(int permits, TimeSpan window) => new(new FixedWindowRateLimiterOptions
    {
        PermitLimit = permits, Window = window, QueueLimit = 0, AutoReplenishment = true
    });

    public override TimeSpan? IdleDuration => burst.IdleDuration < hourly.IdleDuration ? burst.IdleDuration : hourly.IdleDuration;

    public override RateLimiterStatistics? GetStatistics() => burst.GetStatistics();

    protected override RateLimitLease AttemptAcquireCore(int permitCount)
    {
        var first = burst.AttemptAcquire(permitCount);
        if (!first.IsAcquired) return first;
        var second = hourly.AttemptAcquire(permitCount);
        if (second.IsAcquired) return new CombinedLease(first, second);
        first.Dispose();
        return second;
    }

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken)
    {
        var first = await burst.AcquireAsync(permitCount, cancellationToken).ConfigureAwait(false);
        if (!first.IsAcquired) return first;
        var second = await hourly.AcquireAsync(permitCount, cancellationToken).ConfigureAwait(false);
        if (second.IsAcquired) return new CombinedLease(first, second);
        first.Dispose();
        return second;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && Interlocked.Exchange(ref disposed, 1) == 0)
        {
            burst.Dispose();
            hourly.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override async ValueTask DisposeAsyncCore()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0)
        {
            await burst.DisposeAsync().ConfigureAwait(false);
            await hourly.DisposeAsync().ConfigureAwait(false);
        }
    }

    private sealed class CombinedLease(RateLimitLease first, RateLimitLease second) : RateLimitLease
    {
        public override bool IsAcquired => true;
        public override IEnumerable<string> MetadataNames => first.MetadataNames.Concat(second.MetadataNames);

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            if (first.TryGetMetadata(metadataName, out metadata)) return true;
            return second.TryGetMetadata(metadataName, out metadata);
        }

        protected override void Dispose(bool disposing)
        {
            if (!disposing) return;
            first.Dispose();
            second.Dispose();
        }
    }
}
