using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Tests;

// These tests go through the real HTTP endpoints, so they cover what unit tests on the policy
// cannot: model binding, validation, the controller action, the service and the database together.
public class ShipmentEndpointsTests(TestWebAppFactory factory) : IClassFixture<TestWebAppFactory>
{
    private HttpClient ClientFor(string email)
    {
        // Redirects stay visible: the tests assert the redirect itself, not the page after it.
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, email);
        return client;
    }

    private static async Task<string> AntiforgeryTokenAsync(HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, $"No antiforgery token was rendered on {url}.");
        return match.Groups[1].Value;
    }

    private static FormUrlEncodedContent Form(params (string Key, string Value)[] fields) =>
        new(fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)));

    private async Task<(int ShipmentId, string Email)> SeedFacilityShipmentAsync(ShipmentStatus status = ShipmentStatus.Registered)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var facility = new Facility { Name = "Test Facility", Address = "Test street 1", LicenseNumber = "TEST-1" };
        db.Facilities.Add(facility);
        await db.SaveChangesAsync();

        var shipment = new Shipment
        {
            WasteType = "Sharps",
            Weight = 10m,
            Notes = "seeded",
            Status = status,
            CreateAt = DateTime.UtcNow,
            FacilityId = facility.Id
        };
        db.Shipments.Add(shipment);
        await db.SaveChangesAsync();

        var email = $"facility-{Guid.NewGuid():N}@test.local";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            IsApproved = true,
            FacilityId = facility.Id
        };
        var created = await userManager.CreateAsync(user, "Test12345!");
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(error => error.Description)));
        await userManager.AddToRoleAsync(user, AppRoles.Facility);

        return (shipment.Id, email);
    }

    private async Task<Shipment> ReloadShipmentAsync(int shipmentId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Shipments.AsNoTracking().FirstAsync(shipment => shipment.Id == shipmentId);
    }

    [Fact]
    public async Task Cancelling_without_a_reason_is_rejected_and_changes_nothing()
    {
        var (shipmentId, email) = await SeedFacilityShipmentAsync();
        var client = ClientFor(email);
        var token = await AntiforgeryTokenAsync(client, $"/Shipment/Details/{shipmentId}");

        var response = await client.PostAsync("/Shipment/CancelShipment", Form(
            ("id", shipmentId.ToString()),
            ("cancellationReason", ""),
            ("__RequestVerificationToken", token)));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var afterRejection = await ReloadShipmentAsync(shipmentId);
        Assert.Equal(ShipmentStatus.Registered, afterRejection.Status);

        // The same request with a reason does cancel, so the rejection above is about the reason.
        var tokenAgain = await AntiforgeryTokenAsync(client, $"/Shipment/Details/{shipmentId}");
        var accepted = await client.PostAsync("/Shipment/CancelShipment", Form(
            ("id", shipmentId.ToString()),
            ("cancellationReason", "Wrong bag delivered"),
            ("__RequestVerificationToken", tokenAgain)));

        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);

        var afterCancel = await ReloadShipmentAsync(shipmentId);
        Assert.Equal(ShipmentStatus.Cancelled, afterCancel.Status);
    }

    [Fact]
    public async Task Saving_a_shipment_with_empty_notes_succeeds()
    {
        using(var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var facility = new Facility { Name = "Create Facility", Address = "Create street 1", LicenseNumber = "CREATE-1" };
            db.Facilities.Add(facility);
            await db.SaveChangesAsync();

            var email = $"create-{Guid.NewGuid():N}@test.local";
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                IsApproved = true,
                FacilityId = facility.Id
            };
            var created = await userManager.CreateAsync(user, "Test12345!");
            Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(error => error.Description)));
            await userManager.AddToRoleAsync(user, AppRoles.Facility);

            var client = ClientFor(email);
            var token = await AntiforgeryTokenAsync(client, "/Shipment/Create");

            var response = await client.PostAsync("/Shipment/Create", Form(
                ("WasteType", "Sharps"),
                ("Weight", "12.5"),
                ("Notes", ""),
                ("__RequestVerificationToken", token)));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

            var saved = await db.Shipments.AsNoTracking()
                .FirstOrDefaultAsync(shipment => shipment.FacilityId == facility.Id);

            Assert.NotNull(saved);
            Assert.Equal("Sharps", saved!.WasteType);
            Assert.Equal(12.5m, saved.Weight);
            Assert.Equal(string.Empty, saved.Notes);
            Assert.Equal(ShipmentStatus.Registered, saved.Status);
        }
    }

    [Fact]
    public async Task An_admin_override_is_written_into_the_tracking_history()
    {
        var (shipmentId, _) = await SeedFacilityShipmentAsync();
        var client = ClientFor(TestWebAppFactory.AdminEmail);
        var token = await AntiforgeryTokenAsync(client, $"/Shipment/Details/{shipmentId}");

        var response = await client.PostAsync("/Shipment/UpdateStatus", Form(
            ("id", shipmentId.ToString()),
            ("newStatus", nameof(ShipmentStatus.Processed)),
            ("notes", "Forced by the administrator"),
            ("treatmentMethod", "Autoclave"),
            ("temperature", "134"),
            ("isEmergencyOverride", "true"),
            ("__RequestVerificationToken", token)));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var afterOverride = await ReloadShipmentAsync(shipmentId);
        Assert.Equal(ShipmentStatus.Processed, afterOverride.Status);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var lastLog = await db.TrackingLogs.AsNoTracking()
            .Where(log => log.ShipmentId == shipmentId)
            .OrderByDescending(log => log.Id)
            .FirstAsync();

        Assert.Contains("[EMERGENCY OVERRIDE]", lastLog.Notes);
        Assert.Contains("Registered -> Processed", lastLog.Notes);
    }
}
