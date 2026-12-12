using System.Text.RegularExpressions;

namespace CarrierQuoteBridge;

public sealed record QuoteRequest(string PostalCode, int WeightGrams)
{
    public bool IsValid() =>
        Regex.IsMatch(PostalCode ?? "", "^[0-9]{8}$") && WeightGrams is >= 1 and <= 30000;
}
