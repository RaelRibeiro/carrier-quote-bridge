using System.Text.RegularExpressions;
using CarrierQuoteBridge;

var builder = WebApplication.CreateBuilder(args);
var demo = builder.Configuration.GetValue<bool>("demo");
var carrierUrl = builder.Configuration["Carrier:Url"];
var client = builder.Services.AddHttpClient<CarrierClient>(http =>
{
    http.BaseAddress = demo ? new Uri("http://carrier.demo/quote") : new Uri(carrierUrl ?? throw new InvalidOperationException("Set Carrier__Url or pass --demo true."));
    http.Timeout = TimeSpan.FromSeconds(5);
    http.MaxResponseContentBufferSize = 131072;
});
if (demo)
    client.ConfigurePrimaryHttpMessageHandler(() => new DemoCarrier());
var app = builder.Build();
app.MapGet("/health", () => Results.Ok(new { status = "ready" }));
app.MapPost("/quotes", async (QuoteRequest request, CarrierClient carrier, CancellationToken cancellation) =>
{
    if (!Regex.IsMatch(request.PostalCode ?? "", "^[0-9]{8}$") || request.WeightGrams is < 1 or > 30000)
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["shipment"] = ["Supply an eight-digit postal code and a weight between 1 and 30000 grams."],
        });
    try
    {
        return Results.Ok(await carrier.GetQuoteAsync(request, cancellation));
    }
    catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
    {
        return Results.Problem(statusCode: 504, title: "The carrier timed out");
    }
    catch (Exception error) when (error is HttpRequestException or CarrierProtocolException or System.Xml.XmlException)
    {
        return Results.Problem(statusCode: 502, title: "The carrier could not provide a valid quote");
    }
});
app.Run();
