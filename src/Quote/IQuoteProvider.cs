namespace CarrierQuoteBridge;

public interface IQuoteProvider
{
    Task<Quote> GetQuoteAsync(QuoteRequest request, CancellationToken cancellation);
}
