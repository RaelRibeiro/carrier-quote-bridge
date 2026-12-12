using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CarrierQuoteBridge;

public sealed record QuoteRequest(string PostalCode, int WeightGrams);
public sealed record Quote(string Currency, long PriceCents, int BusinessDays);
public sealed class CarrierProtocolException : Exception { }

public sealed class CarrierClient(HttpClient client)
{
    private static readonly XNamespace Soap = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace Carrier = "urn:carrier-quote:v1";

    public async Task<Quote> GetQuoteAsync(QuoteRequest request, CancellationToken cancellation)
    {
        var envelope = new XElement(Soap + "Envelope",
            new XElement(Soap + "Body",
                new XElement(Carrier + "GetQuote",
                    new XElement(Carrier + "PostalCode", request.PostalCode),
                    new XElement(Carrier + "WeightGrams", request.WeightGrams))));
        using var message = new HttpRequestMessage(HttpMethod.Post, client.BaseAddress);
        message.Headers.Add("SOAPAction", "\"urn:carrier-quote:v1/GetQuote\"");
        message.Content = new StringContent(envelope.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "text/xml");
        using var response = await client.SendAsync(message, cancellation);
        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(cancellation);
        using var reader = XmlReader.Create(body, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 65536,
            Async = true,
        });
        var xml = await XDocument.LoadAsync(reader, LoadOptions.None, cancellation);
        var result = xml.Root?.Name == Soap + "Envelope"
            ? xml.Root.Element(Soap + "Body")?.Element(Carrier + "GetQuoteResponse") : null;
        if (result is null || result.Element(Carrier + "Currency")?.Value != "BRL" ||
            !long.TryParse(result.Element(Carrier + "PriceCents")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var price) ||
            !int.TryParse(result.Element(Carrier + "BusinessDays")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var days) ||
            price is < 1 or > 10000000 || days is < 1 or > 90)
            throw new CarrierProtocolException();
        return new Quote("BRL", price, days);
    }
}
