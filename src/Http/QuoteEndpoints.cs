namespace CarrierQuoteBridge;

internal static class QuoteEndpoints
{
    public static void MapQuotes(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "ready" }));
        app.MapPost("/quotes", async (QuoteRequest request, IQuoteProvider carrier, CancellationToken cancellation) =>
        {
            if (!request.IsValid())
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["shipment"] = ["Supply an eight-digit postal code and a weight between 1 and 30000 grams."],
                });
            try
            {
                return Results.Ok(await carrier.GetQuoteAsync(request, cancellation));
            }
            catch (CarrierUnavailable)
            {
                return Results.Problem(statusCode: 503, title: "Carrier temporarily unavailable");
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
    }
}
