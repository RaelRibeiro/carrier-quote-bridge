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
builder.Services.AddMemoryCache(options => options.SizeLimit = 1024);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IQuoteProvider, ResilientQuotes>();
var app = builder.Build();
app.MapQuotes();
app.Run();
