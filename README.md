# Vairas Gateway

Single public entry point (ASP.NET Core 10 + YARP reverse proxy). It forwards only an explicit allowlist of public
routes (`routes.json`) to the nine owner services, authenticates the caller with the exact user audience of the
target service, applies per-IP and per-user rate limits, route timeouts and body limits, and exposes one CORS policy
for the configured browser origins. It owns no data, issues no tokens and never exposes internal or MCP routes.

## Projects

| Project | Responsibility |
|---|---|
| `Vairas.Gateway` | The host. It has no business, domain or data layer: the Gateway owns no data |
| `Vairas.Gateway.Tests` | NUnit tests of the host: `Api/` (a running Gateway over HTTP in front of listening doubles of the owners), `Configuration/`, `Middleware/`, `Security/` (unit tests), `Infrastructure/` (the test world) |
| `Vairas.Gateway.ServiceTests` | One HTTP scenario through the Gateway against the real owner applications and PostgreSQL (needs Docker) |

Layout of `Vairas.Gateway`, by concern (the conventions are in `../../Documentation/Backend/CONVENTIONS.md`):

| Folder | Content |
|---|---|
| root | `Program.cs`, `GatewayApplication.cs` (composition root and the order of the pipeline; tests build the same host through it), `DependencyInjection.cs` (`AddApi`), `Usings.cs`, `routes.json` |
| `Configuration/` | one `<Subject>Configuration` class per concern; `Options/` holds the settings and `GatewayOptionsValidator` |
| `Middleware/` | the steps of the pipeline in the order `GatewayApplication` lists them: request boundary, limit per address, authentication of the route, delegation policy, body size and deadline |
| `Mappings/` | a public route to a proxy route with its policies, a service to a proxy cluster |
| `Constants/` | problem codes, headers and titles, policy names, service names, configuration keys |
| `Health/` | the health response and the mark of a health endpoint |
| `Security/Delegation`, `Security/ConfirmedActions` | copies of the shared policies; written only by `Vairas.McpServer/scripts/sync-policy.py` |
| `Utils/` | the problem response writer and the classification of a proxy failure |

The Gateway answers with a problem response only when it refuses or fails itself (`Constants/ApiErrorCodes`); an
answer of an owner service passes through unchanged. A failure inside the Gateway is logged by the type of the
exception only, because its message can repeat a credential or a part of the relayed request.

## Dependencies

Authentication (issuer metadata and JWKS) and the nine owner services behind `Gateway:Services`. Local origin
`https://localhost:7000`.

## Essential configuration

Settings and routes are bound and validated before any service is registered (`Configuration/OptionsConfiguration.cs`),
because proxy routes, clusters and one authentication scheme per service are created from them. Use `__` in
environment variables.

| Section | Notes |
|---|---|
| `Gateway:Issuer`, `Gateway:MetadataAddress` | HTTPS; issuer without trailing slash |
| `Gateway:Services` | exactly the nine services; each `Address` (HTTPS, loopback HTTP only in Development/Testing) and `Audience` `vairas-<service>` |
| `Gateway:BrowserOrigins` | exact HTTPS origins (loopback HTTP only in Development) |
| `Gateway:TrustedProxies`, `ForwardedHosts` | explicit IPs/hosts; empty proxy list trusts no forwarded headers |
| `Gateway` limits | request-per-minute and timeout bounds |
| `Gateway:WorkloadAddresses` | addresses of Chat Backend and MCP Server; their requests skip the per-address limit (they relay many users) and stay limited per user |
| `PublicRoutes` (`routes.json`) | the public route allowlist; validated for ambiguity, anonymous and file-transfer rules |

## Run locally

```powershell
dotnet run --project Vairas.Gateway --launch-profile https
```

The complete local stack is started from `../local/Start.ps1`; the Gateway is `https://localhost:7000`.

## Tests

```powershell
dotnet test Vairas.Gateway.Tests                 # 137 cases, no Docker
./scripts/verify.ps1                             # contract drift, build, tests, coverage gate of 70 %, service smoke test, audit
./scripts/verify.ps1 -SkipIntegration            # the same without the service smoke test, which needs Docker
dotnet csharpier check .                         # formatting
```

API exports: `api/`. Extended notes, validation reports and evidence: `../../Documentation/Microservices architecture/IMPLEMENTED-ARCHITECTURE.md`.

## Tests and coverage

Requirements: .NET SDK 10; Docker only for `Vairas.Gateway.ServiceTests` (it starts a throw-away PostgreSQL container via Testcontainers).

```powershell
dotnet test Vairas.Gateway.slnx                  # unit + integration tests
dotnet test Vairas.Gateway.ServiceTests/Vairas.Gateway.ServiceTests.csproj   # the service smoke test alone
dotnet test Vairas.Gateway.slnx --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults   # measure coverage
```

**Coverage report:** [docs/coverage/README.md](docs/coverage/README.md) (summary, per-assembly table, least covered files); machine-readable `docs/coverage/coverage-summary.json` and `docs/coverage/index.html` (per-file table). The raw cobertura XML of a local run is written to `TestResults/`.