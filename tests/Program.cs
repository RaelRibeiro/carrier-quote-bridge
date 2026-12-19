using System.Net;
using System.Xml;
using System.Xml.Linq;
using CarrierQuoteBridge;

const string response = """
<s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/" xmlns:c="urn:carrier-quote:v1">
  <s:Body><c:GetQuoteResponse><c:Currency>BRL</c:Currency><c:PriceCents>2250</c:PriceCents><c:BusinessDays>3</c:BusinessDays></c:GetQuoteResponse></s:Body>
</s:Envelope>
""";

var shipment = new QuoteRequest("01001000", 1500);
using var http = CreateHttp(response);
using var cache = new Microsoft.Extensions.Caching.Memory.MemoryCache(
    new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions { SizeLimit = 20 });
using var broken = CreateHttp("<Fault />");
var circuit = new ResilientQuotes(new CarrierClient(broken), cache, TimeProvider.System);
for (var attempt = 0; attempt < 3; attempt++)
{
    try { await circuit.GetQuoteAsync(shipment, default); throw new Exception("Invalid reply"); }
    catch (CarrierProtocolException) { }
}
try { await circuit.GetQuoteAsync(shipment, default); throw new Exception("Circuit stayed closed"); }
catch (CarrierUnavailable) { }
var cached = new ResilientQuotes(new CarrierClient(http), cache, TimeProvider.System);
var first = await cached.GetQuoteAsync(shipment, default);
if (!ReferenceEquals(first, await cached.GetQuoteAsync(shipment, default))) throw new Exception("Cache miss");
var quote = await new CarrierClient(http).GetQuoteAsync(shipment, CancellationToken.None);
if (quote != new Quote("BRL", 2250, 3))
    throw new Exception("Incorrect quote mapping");

await Reject<CarrierProtocolException>(response.Replace(">3<", ">0<"));
await Reject<CarrierProtocolException>(response.Replace("BRL", "USD"));
await Reject<CarrierProtocolException>("<Fault />");
await Reject<XmlException>("<!DOCTYPE root><root />");
Console.WriteLine("Verified SOAP request, REST response mapping, invalid carrier replies and DTD rejection.");

static HttpClient CreateHttp(string reply) =>
    new(new StubCarrier(reply)) { BaseAddress = new Uri("http://carrier.example/quote") };

async Task Reject<T>(string reply) where T : Exception
{
    using var upstream = CreateHttp(reply);
    try
    {
        await new CarrierClient(upstream).GetQuoteAsync(shipment, CancellationToken.None);
        throw new Exception("An invalid carrier response was accepted");
    }
    catch (T)
    {
    }
}

sealed class StubCarrier(string reply) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var document = XDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
        XNamespace carrier = "urn:carrier-quote:v1";
        if (request.Method != HttpMethod.Post || request.Content.Headers.ContentType?.MediaType != "text/xml"
            || request.Headers.GetValues("SOAPAction").Single() != "\"urn:carrier-quote:v1/GetQuote\""
            || (string?)document.Descendants(carrier + "PostalCode").Single() != "01001000"
            || (int?)document.Descendants(carrier + "WeightGrams").Single() != 1500)
            throw new Exception("Incorrect outbound SOAP message");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply) };
    }
}
