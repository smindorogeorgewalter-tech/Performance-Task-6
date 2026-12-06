using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;
using RouteWatch.Core;
using RouteWatch.Desktop;
using Xunit;

namespace RouteWatch.Tests;

public sealed class ShipmentTests
{
    private static async Task<List<Shipment>> Read(TestEnvironment env, string branch)
    {
        await using var db = new ShipmentDb(env.Options);
        return await db.Shipments.AsNoTracking().Where(s => s.BranchCode == branch)
            .OrderBy(s => s.TrackingNumber).ToListAsync();
    }

    [Fact]
    public async Task TC01_ValidResponseIsStoredAndWrongBranchIsRejected()
    {
        await using var env = new TestEnvironment();
        await env.Service.InitializeAsync();
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        Assert.Equal(2, await env.Service.RefreshAsync("http://routewatch.test", "BR-001"));
        Assert.Equal("BR-001", env.Handler.LastRequest!.Query.TrimStart('?').Split('&').Single(x => x.StartsWith("branchCode=")).Split('=')[1]);
        var rows = await Read(env, "BR-001");
        Assert.Equal(new[] { "TRACK-01", "TRACK-02" }, rows.Select(x => x.TrackingNumber));
        var first = rows[0];
        Assert.Equal("Cagayan de Oro", first.Origin);
        Assert.Equal("Valencia", first.Destination);
        Assert.Equal("Pending", first.Status);
        Assert.Equal(DateTimeOffset.Parse("2026-11-10T08:30:00Z", CultureInfo.InvariantCulture), first.LastUpdatedUtc);
        Assert.All(rows, x => Assert.Equal("BR-001", x.BranchCode));

        env.Handler.Body = TestEnvironment.Fixture("branch-002.json");
        await Assert.ThrowsAsync<InvalidDataException>(() => env.Service.RefreshAsync("http://routewatch.test", "BR-001"));
        Assert.Equal(rows.Select(x => (x.TrackingNumber, x.Status)), (await Read(env, "BR-001")).Select(x => (x.TrackingNumber, x.Status)));
    }

    [Fact]
    public async Task TC02_HttpFailurePreservesSavedRows()
    {
        await using var env = new TestEnvironment(); await env.Service.InitializeAsync();
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        await env.Service.RefreshAsync("http://routewatch.test", "BR-001");
        var before = await Read(env, "BR-001");
        env.Handler.Status = System.Net.HttpStatusCode.ServiceUnavailable;
        env.Handler.Body = "{\"branchCode\":\"BR-001\",\"shipments\":[]}";
        await Assert.ThrowsAsync<HttpRequestException>(() => env.Service.RefreshAsync("http://routewatch.test", "BR-001"));
        Assert.Equal(before.Select(x => (x.TrackingNumber, x.Origin, x.Status, x.LastUpdatedUtc)),
            (await Read(env, "BR-001")).Select(x => (x.TrackingNumber, x.Origin, x.Status, x.LastUpdatedUtc)));
    }

    [Fact]
    public async Task TC03_InvalidJsonPreservesSavedRowsAndAllowsRecovery()
    {
        await using var env = new TestEnvironment(); await env.Service.InitializeAsync();
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        await env.Service.RefreshAsync("http://routewatch.test", "BR-001");
        var before = await Read(env, "BR-001");
        env.Handler.Body = TestEnvironment.Fixture("invalid.json");
        await Assert.ThrowsAsync<InvalidDataException>(() => env.Service.RefreshAsync("http://routewatch.test", "BR-001"));
        Assert.Equal(before.Select(x => (x.TrackingNumber, x.Status)), (await Read(env, "BR-001")).Select(x => (x.TrackingNumber, x.Status)));
        env.Handler.Body = TestEnvironment.Fixture("branch-002.json");
        Assert.Equal(1, await env.Service.RefreshAsync("http://routewatch.test", "BR-002"));
        Assert.Single(await Read(env, "BR-002"));
    }

    [Fact]
    public async Task TC04_SynchronizationIsIdempotentAndPreservesOmittedRows()
    {
        await using var env = new TestEnvironment(); await env.Service.InitializeAsync();
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        await env.Service.RefreshAsync("http://routewatch.test", "BR-001");
        await env.Service.RefreshAsync("http://routewatch.test", "BR-001");
        Assert.Equal(2, (await Read(env, "BR-001")).Count);
        env.Handler.Body = TestEnvironment.Fixture("branch-001-update.json");
        await env.Service.RefreshAsync("http://routewatch.test", "BR-001");
        var updated = await Read(env, "BR-001");
        Assert.Equal(3, updated.Count);
        Assert.Equal(3, updated.Select(x => (x.BranchCode, x.TrackingNumber)).Distinct().Count());
        Assert.Equal("Delivered", updated.Single(x => x.TrackingNumber == "TRACK-01").Status);
        Assert.Equal(DateTimeOffset.Parse("2026-11-12T10:00:00Z", CultureInfo.InvariantCulture), updated.Single(x => x.TrackingNumber == "TRACK-01").LastUpdatedUtc);
        Assert.Contains(updated, x => x.TrackingNumber == "TRACK-02");
        env.Handler.Body = TestEnvironment.Fixture("empty-001.json");
        Assert.Equal(0, await env.Service.RefreshAsync("http://routewatch.test", "BR-001"));
        Assert.Equal(3, (await Read(env, "BR-001")).Count);
    }

    [Fact]
    public async Task TC05_BranchQueriesAndSummariesAreIsolated()
    {
        await using var env = new TestEnvironment(); await env.Service.InitializeAsync();
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json"); await env.Service.RefreshAsync("http://routewatch.test", "BR-001");
        env.Handler.Body = TestEnvironment.Fixture("branch-002.json"); await env.Service.RefreshAsync("http://routewatch.test", "BR-002");
        var one = await env.Service.GetBranchAsync("BR-001"); var two = await env.Service.GetBranchAsync("BR-002");
        Assert.Equal(new[] { "TRACK-01", "TRACK-02" }, one.Select(x => x.TrackingNumber));
        Assert.Equal(new[] { "TRACK-01" }, two.Select(x => x.TrackingNumber));
        Assert.Equal("Cagayan de Oro", one[0].Origin); Assert.Equal("Davao", two[0].Origin);
        Assert.All(one, x => Assert.Equal("BR-001", x.BranchCode)); Assert.All(two, x => Assert.Equal("BR-002", x.BranchCode));
        Assert.Equal(2, ShipmentReports.Summarize(one).Total); Assert.Equal(1, ShipmentReports.Summarize(two).Total);
    }

    [Fact]
    public async Task TC06_FilterChangesDisplayedRowsButNotBranchSummary()
    {
        await using var env = new TestEnvironment(); await env.Service.InitializeAsync();
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json"); await env.Service.RefreshAsync("http://routewatch.test", "BR-001");
        var vm = new MainViewModel(env.Service) { BranchCode = "BR-001" };
        await vm.LoadCommand.ExecuteAsync(null);
        Assert.Equal(new[] { "TRACK-01", "TRACK-02" }, vm.VisibleShipments.Select(x => x.TrackingNumber));
        Assert.Equal(2, vm.TotalCount); Assert.Equal(1, vm.PendingCount); Assert.Equal(1, vm.InTransitCount);
        vm.SelectedStatus = "InTransit";
        Assert.Equal(new[] { "TRACK-02" }, vm.VisibleShipments.Select(x => x.TrackingNumber));
        Assert.Equal(2, vm.TotalCount); Assert.Equal(1, vm.PendingCount); Assert.Equal(1, vm.InTransitCount);
        vm.SelectedStatus = "All";
        Assert.Equal(2, vm.VisibleShipments.Count);
    }

    [Fact]
    public void TC07_CsvEscapesSpecialFieldsAndPreservesColumns()
    {
        var item = new Shipment { TrackingNumber = "TRACK,\"7\"", Origin = "North,\"Dock\"\nGate", Destination = "Depot, West",
            Status = "InTransit", LastUpdatedUtc = DateTimeOffset.Parse("2026-11-10T09:15:00Z", CultureInfo.InvariantCulture) };
        using var reader = new StringReader(ShipmentReports.Csv([item]));
        using var parser = new TextFieldParser(reader) { TextFieldType = FieldType.Delimited, HasFieldsEnclosedInQuotes = true };
        parser.SetDelimiters(",");
        Assert.Equal(new[] { "TrackingNumber", "Origin", "Destination", "Status", "LastUpdatedUtc" }, parser.ReadFields());
        var row = parser.ReadFields()!;
        Assert.Equal(new[] { item.TrackingNumber, item.Origin, item.Destination, item.Status, "2026-11-10T09:15:00Z" }, row);
        Assert.Null(parser.ReadFields());
    }

    [Fact]
    public async Task TC08_FileBackedDatabasePersistsAcrossContexts()
    {
        await using var env = new TestEnvironment(); await env.Service.InitializeAsync();
        env.Handler.Body = TestEnvironment.Fixture("branch-001.json");
        await env.Service.RefreshAsync("http://routewatch.test", "BR-001");
        using var reopenedClient = new HttpClient(new FakeHttpHandler());
        var reopenedService = new ShipmentService(reopenedClient, env.Options);
        var rows = await reopenedService.GetBranchAsync("BR-001");
        Assert.Equal(2, rows.Count);
        Assert.Equal("Dock \"A\"", rows.Single(x => x.TrackingNumber == "TRACK-02").Destination);
        Assert.Equal(DateTimeOffset.Parse("2026-11-10T09:15:00Z", CultureInfo.InvariantCulture), rows.Single(x => x.TrackingNumber == "TRACK-02").LastUpdatedUtc);
    }
}
