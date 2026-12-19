using Microsoft.Extensions.Caching.Memory;
using System.Xml;

namespace CarrierQuoteBridge;

public sealed class CarrierUnavailable : Exception { }

public sealed class ResilientQuotes(CarrierClient client, IMemoryCache cache, TimeProvider clock) : IQuoteProvider
{
    private readonly object gate = new();
    private int failures;
    private DateTimeOffset? retryAt;
    private bool probing;

    public async Task<Quote> GetQuoteAsync(QuoteRequest request, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (cache.TryGetValue(request, out Quote? hit) && hit is not null) return hit;
        bool probe;
        lock (gate)
        {
            if (probing || retryAt > clock.GetUtcNow()) throw new CarrierUnavailable();
            probe = retryAt.HasValue;
            probing = probe;
        }
        try
        {
            var quote = await client.GetQuoteAsync(request, cancellation);
            lock (gate)
            {
                if (probe || retryAt is null)
                {
                    failures = 0;
                    retryAt = null;
                }
            }
            return cache.Set(request, quote, new MemoryCacheEntryOptions()
                .SetSize(1).SetAbsoluteExpiration(TimeSpan.FromSeconds(30)));
        }
        catch (Exception e) when (!cancellation.IsCancellationRequested &&
            e is HttpRequestException or CarrierProtocolException or XmlException or OperationCanceledException)
        {
            lock (gate)
            {
                if (++failures >= 3) retryAt = clock.GetUtcNow().AddSeconds(15);
            }
            throw;
        }
        finally
        {
            if (probe) lock (gate) probing = false;
        }
    }
}
