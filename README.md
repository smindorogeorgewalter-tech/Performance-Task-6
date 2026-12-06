# RouteWatch PT6

RouteWatch is the supplied Avalonia desktop application, repaired for PT6 with automated xUnit coverage for TC-01 through TC-08. The solution uses .NET 10, MVVM, EF Core, and SQLite.

## Build and run

From this folder, with the .NET 10 SDK and NuGet access:

```powershell
dotnet restore .\RouteWatch.sln
dotnet build .\RouteWatch.sln
dotnet run --project .\RouteWatch.Desktop
```

The app reads `RouteWatch.Desktop/appsettings.json` beside its executable. The default local service is `http://127.0.0.1:5080`, and the default branch is `BR-001`. Use **Load saved** for local records and **Refresh from service** to synchronize. Local records are stored in `%LOCALAPPDATA%\RouteWatch-Student\shipments.db`.

## Tests

```powershell
dotnet test .\RouteWatch.sln
```

The tests use fake HTTP replies, deterministic fixtures, and separate temporary SQLite files; they do not require a running service. See `VERIFICATION-RECORD.md` for the current execution status.

## Manual checks and publishing

The instructor package's `Student-Setup-and-Verification.md` explains how to start the included HubLink test service and perform MA-01. Publish a self-contained Windows x64 build with:

```powershell
dotnet publish .\RouteWatch.Desktop\RouteWatch.Desktop.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64
```

Run the published `RouteWatch.Desktop.exe` outside Visual Studio and verify MA-02. Keep the complete publish directory together, including `appsettings.json`, native dependencies, and runtime files.

## PT6 repairs

- Restrict saved shipment queries to the selected branch.
- Reject unsuccessful HTTP responses and invalid JSON before touching local records.
- Upsert by branch and tracking number, while preserving records omitted from later responses.
- Enforce unique branch/tracking identities in SQLite.
- Correct InTransit summary counts.
- Quote commas, quotes, and newlines in CSV fields.

AI assistance was used to help implement the test suite, diagnose the supplied defects, and prepare the repairs and documentation. The pair should review the implementation and be prepared to explain and verify it.
