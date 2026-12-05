using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;
using Smart_MedWaste.Services;
using Xunit;

namespace Smart_MedWaste.Tests;

// ShipmentService.Query is the part that keeps one organisation from seeing another's shipments.
// These tests run it against a real database (SQLite in memory) with two of everything.
public class ShipmentServiceQueryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _context;
    private readonly ShipmentService _service;

    private readonly Facility _facilityA = new() { Name = "Facility A", Address = "A street 1", LicenseNumber = "LIC-A" };
    private readonly Facility _facilityB = new() { Name = "Facility B", Address = "B street 2", LicenseNumber = "LIC-B" };
    private readonly Carrier _carrier1 = new() { Name = "Carrier 1", LicensePlate = "C1-123", Phone = "0100000001", Address = "C1 street" };
    private readonly Carrier _carrier2 = new() { Name = "Carrier 2", LicensePlate = "C2-456", Phone = "0100000002", Address = "C2 street" };
    private readonly Station _station1 = new() { Name = "Station 1", Address = "S1 street", Capacity = 100m };
    private readonly Station _station2 = new() { Name = "Station 2", Address = "S2 street", Capacity = 100m };

    public ShipmentServiceQueryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new ApplicationDbContext(options);
        _context.Database.EnsureCreated();
        _service = new ShipmentService(_context);

        Seed();
    }

    private void Seed()
    {
        _context.Facilities.AddRange(_facilityA, _facilityB);
        _context.Carrier.AddRange(_carrier1, _carrier2);
        _context.Stations.AddRange(_station1, _station2);
        _context.SaveChanges();

        _context.Shipments.AddRange(
            // 1: registered by A, nobody assigned yet.
            NewShipment(ShipmentStatus.Registered, _facilityA.Id, null, null),
            // 2: A's shipment, carried by carrier 1.
            NewShipment(ShipmentStatus.PickedUp, _facilityA.Id, _carrier1.Id, null),
            // 3: B's shipment, carried by carrier 2.
            NewShipment(ShipmentStatus.InTransit, _facilityB.Id, _carrier2.Id, null),
            // 4: B's shipment, arrived, no station assigned yet.
            NewShipment(ShipmentStatus.Arrived, _facilityB.Id, _carrier2.Id, null),
            // 5: A's shipment, finished at station 1.
            NewShipment(ShipmentStatus.Processed, _facilityA.Id, _carrier1.Id, _station1.Id),
            // 6: B's shipment, cancelled.
            NewShipment(ShipmentStatus.Cancelled, _facilityB.Id, null, null));

        _context.SaveChanges();
    }

    private static Shipment NewShipment(ShipmentStatus status, int? facilityId, int? carrierId, int? stationId) => new()
    {
        WasteType = "Sharps",
        Weight = 10m,
        Notes = "test",
        Status = status,
        CreateAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        FacilityId = facilityId,
        CarrierId = carrierId,
        StationId = stationId
    };

    private static ApplicationUser UserWith(string role, int? facilityId = null, int? carrierId = null, int? stationId = null) => new()
    {
        Id = $"user-{role}-{facilityId}-{carrierId}-{stationId}",
        UserName = $"user@test.local",
        Email = "user@test.local",
        FacilityId = facilityId,
        CarrierId = carrierId,
        StationId = stationId
    };

    private List<int> VisibleIds(ApplicationUser user, string role) =>
        _service.Query(user, role).OrderBy(s => s.Id).Select(s => s.Id).ToList();

    [Fact]
    public void Admin_sees_every_shipment()
    {
        var ids = VisibleIds(UserWith(AppRoles.Admin), AppRoles.Admin);

        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, ids);
    }

    [Fact]
    public void A_facility_sees_only_its_own_shipments()
    {
        Assert.Equal(new[] { 1, 2, 5 }, VisibleIds(UserWith(AppRoles.Facility, facilityId: _facilityA.Id), AppRoles.Facility));
        Assert.Equal(new[] { 3, 4, 6 }, VisibleIds(UserWith(AppRoles.Facility, facilityId: _facilityB.Id), AppRoles.Facility));
    }

    [Fact]
    public void A_facility_without_an_organisation_sees_nothing()
    {
        Assert.Empty(VisibleIds(UserWith(AppRoles.Facility), AppRoles.Facility));
    }

    [Fact]
    public void A_carrier_sees_its_own_shipments_plus_unassigned_registered_ones()
    {
        // Carrier 1: its own (2, 5) and the unassigned Registered one (1).
        Assert.Equal(new[] { 1, 2, 5 }, VisibleIds(UserWith(AppRoles.Carrier, carrierId: _carrier1.Id), AppRoles.Carrier));

        // Carrier 2: its own (3, 4) and the same unassigned Registered one (1).
        Assert.Equal(new[] { 1, 3, 4 }, VisibleIds(UserWith(AppRoles.Carrier, carrierId: _carrier2.Id), AppRoles.Carrier));
    }

    [Fact]
    public void A_carrier_without_an_organisation_sees_nothing()
    {
        Assert.Empty(VisibleIds(UserWith(AppRoles.Carrier), AppRoles.Carrier));
    }

    [Fact]
    public void A_station_sees_its_own_shipments_plus_unassigned_arrived_ones()
    {
        // Station 1: its own (5) and the unassigned Arrived one (4).
        Assert.Equal(new[] { 4, 5 }, VisibleIds(UserWith(AppRoles.Station, stationId: _station1.Id), AppRoles.Station));

        // Station 2: only the unassigned Arrived one (4).
        Assert.Equal(new[] { 4 }, VisibleIds(UserWith(AppRoles.Station, stationId: _station2.Id), AppRoles.Station));
    }

    [Fact]
    public void A_station_without_an_organisation_sees_nothing()
    {
        Assert.Empty(VisibleIds(UserWith(AppRoles.Station), AppRoles.Station));
    }

    [Fact]
    public void An_unknown_role_sees_nothing()
    {
        var user = UserWith(AppRoles.Admin, facilityId: _facilityA.Id, carrierId: _carrier1.Id, stationId: _station1.Id);

        Assert.Empty(VisibleIds(user, ""));
        Assert.Empty(VisibleIds(user, "carrier"));
        Assert.Empty(VisibleIds(user, "SuperAdmin"));
    }

    [Fact]
    public void A_facility_cannot_see_another_facility_shipment_even_when_it_holds_other_ids()
    {
        // Same user record, but the query is scoped by role: a Facility never falls back to Admin.
        var user = UserWith(AppRoles.Facility, facilityId: _facilityB.Id, carrierId: _carrier1.Id, stationId: _station1.Id);

        var ids = VisibleIds(user, AppRoles.Facility);

        Assert.DoesNotContain(1, ids);
        Assert.DoesNotContain(2, ids);
        Assert.DoesNotContain(5, ids);
        Assert.Equal(new[] { 3, 4, 6 }, ids);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
