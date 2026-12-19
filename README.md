# Carrier Quote Bridge

An ASP.NET Core service that maps a JSON shipping quote request to a SOAP carrier call and normalizes the response to BRL cents and business days.

![Carrier Quote Bridge quote request and JSON response from the demo carrier](docs/preview.webp)

## Resilience under repeated quotes

```mermaid
flowchart LR
 A[Validated shipment] --> B{30 second cache}
 B -->|miss| C[Circuit breaker] --> D[SOAP client]
 D --> E[Validated response] --> B
 B -->|hit| F[Quote]
```

Three consecutive upstream failures open the circuit for 15 seconds. A single probe checks recovery. The cache holds at most 1,024 validated quotes and uses both postal code and weight. The [baseline](benchmarks/before.json) and [cached run](benchmarks/after.json) sent 240 identical demo quotes each after warm-up, with eight clients. Median response time changed from 1.97 to 1.51 ms. Tail latency varied substantially on the shared development machine. The carrier is an in-memory SOAP double. Real network latency and cache hit rates must be measured separately.

Start the demo and run `python benchmarks/http_load.py --port 5099` with the port configured for your instance.

## Run locally

With the .NET 10 SDK:

```text
dotnet run --project src/CarrierQuoteBridge.csproj --no-launch-profile -- --demo true --urls http://127.0.0.1:8092
```

Submit `{"postalCode":"01001000","weightGrams":1500}` as JSON to `POST /quotes`. The deterministic demo carrier returns BRL 22.50 and three business days. The demo performs no external requests.

Configure `Carrier__Url` for a SOAP endpoint compatible with the sample contract, and omit `--demo true`. The adapter validates the carrier response, sets a five-second timeout, rejects DTDs, caps parsed XML and maps upstream errors to 502 or 504.

```text
dotnet run --project tests/CarrierQuoteBridge.Checks.csproj
```

The checks exercise SOAPAction, outbound namespaces and parameters, response mapping and malformed or unsupported responses. GitHub Actions and Azure Pipelines definitions run the same checks.
