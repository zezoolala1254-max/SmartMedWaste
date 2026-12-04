using Smart_MedWaste.Models;
using Xunit;

namespace Smart_MedWaste.Tests;

public class ShipmentStatusPolicyTests
{
    // ---- CanCancel ----

    [Theory]
    [InlineData(ShipmentStatus.Registered, "Facility", true)]
    [InlineData(ShipmentStatus.PickedUp, "Facility", true)]
    [InlineData(ShipmentStatus.InTransit, "Facility", true)]
    [InlineData(ShipmentStatus.Arrived, "Facility", false)]
    [InlineData(ShipmentStatus.Processed, "Facility", false)]
    [InlineData(ShipmentStatus.Cancelled, "Facility", false)]
    [InlineData(ShipmentStatus.Registered, "Carrier", false)]
    [InlineData(ShipmentStatus.PickedUp, "Carrier", true)]
    [InlineData(ShipmentStatus.InTransit, "Carrier", true)]
    [InlineData(ShipmentStatus.Arrived, "Carrier", false)]
    [InlineData(ShipmentStatus.Registered, "Station", false)]
    [InlineData(ShipmentStatus.InTransit, "Station", false)]
    [InlineData(ShipmentStatus.Arrived, "Station", false)]
    [InlineData(ShipmentStatus.Registered, "Admin", true)]
    [InlineData(ShipmentStatus.Arrived, "Admin", true)]
    [InlineData(ShipmentStatus.Processed, "Admin", false)]
    [InlineData(ShipmentStatus.Cancelled, "Admin", false)]
    public void CanCancel_follows_the_role_and_status_rules(ShipmentStatus status, string role, bool expected)
    {
        Assert.Equal(expected, ShipmentStatusPolicy.CanCancel(status, role));
    }

    // ---- CanTransition: normal flow ----

    [Theory]
    [InlineData(ShipmentStatus.Registered, ShipmentStatus.PickedUp, "Carrier")]
    [InlineData(ShipmentStatus.PickedUp, ShipmentStatus.InTransit, "Carrier")]
    [InlineData(ShipmentStatus.InTransit, ShipmentStatus.Arrived, "Carrier")]
    [InlineData(ShipmentStatus.Arrived, ShipmentStatus.Processed, "Station")]
    public void CanTransition_allows_each_normal_step_for_its_role(ShipmentStatus from, ShipmentStatus to, string role)
    {
        Assert.True(ShipmentStatusPolicy.CanTransition(from, to, role));
    }

    [Theory]
    [InlineData(ShipmentStatus.Registered, ShipmentStatus.PickedUp, "Station")]
    [InlineData(ShipmentStatus.Registered, ShipmentStatus.PickedUp, "Facility")]
    [InlineData(ShipmentStatus.Arrived, ShipmentStatus.Processed, "Carrier")]
    [InlineData(ShipmentStatus.Registered, ShipmentStatus.Arrived, "Carrier")]
    [InlineData(ShipmentStatus.Registered, ShipmentStatus.Processed, "Station")]
    [InlineData(ShipmentStatus.InTransit, ShipmentStatus.PickedUp, "Carrier")]
    public void CanTransition_rejects_wrong_role_or_skipped_steps(ShipmentStatus from, ShipmentStatus to, string role)
    {
        Assert.False(ShipmentStatusPolicy.CanTransition(from, to, role));
    }

    [Theory]
    [InlineData(ShipmentStatus.Registered, "Carrier")]
    [InlineData(ShipmentStatus.Arrived, "Station")]
    [InlineData(ShipmentStatus.Cancelled, "Admin")]
    public void CanTransition_rejects_the_same_status(ShipmentStatus status, string role)
    {
        Assert.False(ShipmentStatusPolicy.CanTransition(status, status, role));
    }

    // ---- CanTransition: cancel uses CanCancel ----

    [Theory]
    [InlineData(ShipmentStatus.Registered, "Facility", true)]
    [InlineData(ShipmentStatus.InTransit, "Carrier", true)]
    [InlineData(ShipmentStatus.Registered, "Carrier", false)]
    [InlineData(ShipmentStatus.Arrived, "Station", false)]
    [InlineData(ShipmentStatus.Arrived, "Facility", false)]
    public void CanTransition_to_Cancelled_uses_the_cancel_rules(ShipmentStatus from, string role, bool expected)
    {
        Assert.Equal(expected, ShipmentStatusPolicy.CanTransition(from, ShipmentStatus.Cancelled, role));
    }

    // ---- CanTransition: emergency override ----

    [Fact]
    public void Admin_emergency_override_allows_any_change_to_a_different_status()
    {
        Assert.True(ShipmentStatusPolicy.CanTransition(ShipmentStatus.Processed, ShipmentStatus.Registered, "Admin", true));
        Assert.True(ShipmentStatusPolicy.CanTransition(ShipmentStatus.Cancelled, ShipmentStatus.Registered, "Admin", true));
    }

    [Fact]
    public void Admin_without_override_cannot_skip_steps()
    {
        Assert.False(ShipmentStatusPolicy.CanTransition(ShipmentStatus.Registered, ShipmentStatus.Arrived, "Admin"));
    }

    [Theory]
    [InlineData("Carrier")]
    [InlineData("Station")]
    [InlineData("Facility")]
    public void Override_flag_is_ignored_for_non_admin_roles(string role)
    {
        Assert.False(ShipmentStatusPolicy.CanTransition(ShipmentStatus.Registered, ShipmentStatus.Processed, role, true));
    }
}
