namespace CarrierQuoteBridge;

public sealed record Quote(string Currency, long PriceCents, int BusinessDays);
