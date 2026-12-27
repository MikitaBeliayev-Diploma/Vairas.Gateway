# Vairas.Gateway — code coverage

**Line coverage 97.72 %** (899/920 executable lines), branch coverage 94.44 % — threshold 70 % **met**. Generated 2026-12-27.

| Assembly | Line % | Lines | Branch % |
|---|---:|---:|---:|
| Vairas.Gateway | 97.72 | 899/920 | 94.44 |

## How it was measured

- Tool: coverlet (`XPlat Code Coverage`) driven by `Backend/local/coverage.py`; settings `Vairas.Gateway/coverage.runsettings` (migrations and test assemblies excluded).
- Test projects: `Vairas.Gateway.ServiceTests`, `Vairas.Gateway.Tests`; line hits of all test projects of the service are merged (maximum per line), so shared code is never counted twice.
- Filter: `TestCategory!=Broker`. Broker tests need the Service Bus emulator and are executed (and passed) separately by `local/test_all.py`.
- The numbers are measured line coverage, not a statement about functional completeness; acceptance status is tracked in `Verification/ba-traceability.md` of the project workspace.

## Reproduce

```powershell
cd Backend
py -3 local/coverage.py --services Vairas.Gateway --filter "TestCategory!=Broker" --threshold 70
```

## Files

`coverage-summary.json` (machine-readable, per file) and `index.html` (per-file table, lowest coverage first) are in this folder.

## Least covered files

| File | Line % | Lines |
|---|---:|---:|
| `Program.cs` | 0.0 | 0/1 |
| `Configuration/TelemetryConfiguration.cs` | 73.91 | 17/23 |
| `Configuration/RequestTimeoutsConfiguration.cs` | 83.33 | 25/30 |
| `Utils/HttpContextExtensions.cs` | 90.62 | 29/32 |
| `Configuration/AuthenticationConfiguration.cs` | 92.75 | 64/69 |
| `Security/ConfirmedActions/LessonActions.cs` | 98.36 | 60/61 |
| `Configuration/CorsConfiguration.cs` | 100.0 | 26/26 |
| `Configuration/ForwardedHeadersConfiguration.cs` | 100.0 | 30/30 |
