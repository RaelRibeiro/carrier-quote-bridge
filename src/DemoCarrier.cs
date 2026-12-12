using System.Net;
using System.Xml.Linq;

namespace CarrierQuoteBridge;

public sealed class DemoCarrier : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var xml = XDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
        XNamespace carrier = "urn:carrier-quote:v1";
        var grams = (int)xml.Descendants(carrier + "WeightGrams").Single();
        XNamespace soap = "http://schemas.xmlsoap.org/soap/envelope/";
        var reply = new XElement(soap + "Envelope", new XElement(soap + "Body",
            new XElement(carrier + "GetQuoteResponse",
                new XElement(carrier + "Currency", "BRL"),
                new XElement(carrier + "PriceCents", 1500 + ((grams + 499) / 500) * 250),
                new XElement(carrier + "BusinessDays", grams > 5000 ? 5 : 3))));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply.ToString()) };
    }
}
