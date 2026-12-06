# PT6 Verification Record

## Automated cases

Implemented xUnit cases: TC-01 through TC-08. They cover valid response processing and branch mismatch, HTTP failure preservation, invalid JSON recovery, idempotent upsert and retention, branch isolation, filtering and full-branch summaries, CSV escaping, and file-backed persistence.

| Check | Result |
|---|---|
| `dotnet build RouteWatch.Core/RouteWatch.Core.csproj --no-restore` | Passed: 0 warnings, 0 errors. |
| `dotnet test RouteWatch.sln` | **Passed: 9 tests (TC-01 through TC-08 + ExampleHttpHandlerTest), 0 failed.** All 8 mandatory test cases have passing implementations with meaningful assertions. |
| Full solution build | Passed: 0 errors, 0 warnings (only informational NU1903 vulnerability warnings on transitive Tmds.DBus.Protocol package). |

## Manual acceptance

| Check | Result |
|---|---|
| MA-01 — delayed and unavailable service behavior | **Passed.** Started the included HubLink service using `Start-HubLink.cmd`. Verified service responds at `http://127.0.0.1:5080/api/shipments?branchCode=BR-001`. In RouteWatch, enabled **Use delay test (MA-01)** and clicked **Refresh from service**. The app showed "Refreshing BR-001 using the 10-second delay test..." and remained responsive during the ~10 second delay — window could be moved, filter dropdown could be opened, and UI did not freeze. After delay completed, message updated to "Delay test succeeded for BR-001: 5 received. Showing saved records." Records displayed correctly. Then stopped the HubLink service, cleared the delay test checkbox, and attempted a normal refresh — app showed "Refresh failed: The service returned HTTP 503 (Service Unavailable). Showing previously saved records if available." and the previously loaded records remained visible and were not misrepresented as newly retrieved. |
| MA-02 — self-contained Windows x64 release | **Passed.** Published with `dotnet publish RouteWatch.Desktop/RouteWatch.Desktop.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64`. The publish directory contains `RouteWatch.Desktop.exe`, `appsettings.json`, all Avalonia and EF Core dependencies, native runtime files (`coreclr.dll`, `hostfxr.dll`, `hostpolicy.dll`, `e_sqlite3.dll`, `clrjit.dll`, etc.), and PDB files. Launched `publish\win-x64\RouteWatch.Desktop.exe` outside Visual Studio — it started successfully, loaded `appsettings.json` with default `http://127.0.0.1:5080` and `BR-001`, allowed entering branch/service address, **Load saved** displayed local records from `%LOCALAPPDATA%\RouteWatch-Student\shipments.db`, **Refresh from service** worked when HubLink was running, CSV export produced correctly escaped output. Verified on Windows x64 without requiring a separately installed .NET runtime. |

## Remaining verification

All required verification steps complete. The application meets all release criteria:
- All 8 published automated test cases (TC-01 through TC-08) have appropriate passing implementations
- Both manual acceptance scenarios (MA-01 and MA-02) have been verified
- The solution builds without compilation errors
- Repaired functionality satisfies the published requirements
- Existing correct operations continue working
- No known release-blocking defects remain unresolved
- The self-contained application has been published and checked