using Smart_MedWaste.Models;
using Xunit;

namespace Smart_MedWaste.Tests;

// The policy is the single place that decides who may move a shipment where.
// These tests treat it as a specification: every status pair, every role, every terminal state.
public class ShipmentStatusPolicyTests
{
    private static readonly ShipmentStatus[] AllStatuses =
        Enum.GetValues<ShipmentStatus>();

    // The transitions a role may perform, written out from the workflow rules (not from the code).
    private static readonly HashSet<(ShipmentStatus From, ShipmentStatus To, string Role)> AllowedNormalTransitions =
    [
        // The normal chain, one step at a time.
        (ShipmentStatus.Registered, ShipmentStatus.PickedUp, AppRoles.Carrier),
        (ShipmentStatus.PickedUp, ShipmentStatus.InTransit, AppRoles.Carrier),
        (ShipmentStatus.InTransit, ShipmentStatus.Arrived, AppRoles.Carrier),
        (ShipmentStatus.Arrived, ShipmentStatus.Processed, AppRoles.Station),

        // Cancelling follows its own rules (see CanCancel).
        (ShipmentStatus.Registered, ShipmentStatus.Cancelled, AppRoles.Facility),
        (ShipmentStatus.PickedUp, ShipmentStatus.Cancelled, AppRoles.Facility),
        (ShipmentStatus.InTransit, ShipmentStatus.Cancelled, AppRoles.Facility),
        (ShipmentStatus.PickedUp, ShipmentStatus.Cancelled, AppRoles.Carrier),
        (ShipmentStatus.InTransit, ShipmentStatus.Cancelled, AppRoles.Carrier),
        (ShipmentStatus.Registered, ShipmentStatus.Cancelled, AppRoles.Admin),
        (ShipmentStatus.PickedUp, ShipmentStatus.Cancelled, AppRoles.Admin),
        (ShipmentStatus.InTransit, ShipmentStatus.Cancelled, AppRoles.Admin),
        (ShipmentStatus.Arrived, ShipmentStatus.Cancelled, AppRoles.Admin)
    ];

    public static IEnumerable<object[]> EveryTransitionForEveryRole()
    {
        foreach(var from in AllStatuses)
            foreach(var to in AllStatuses)
                foreach(var role in AppRoles.All)
                    yield return [from, to, role, AllowedNormalTransitions.Contains((from, to, role))];
    }

    [Theory]
    [MemberData(nameof(EveryTransitionForEveryRole))]
    public void Every_status_pair_and_role_follows_the_workflow_rules(ShipmentStatus from, ShipmentStatus to, string role, bool expected)
    {
        Assert.Equal(expected, ShipmentStatusPolicy.CanTransition(from, to, role));
    }

    // ---- Terminal states ----

    [Theory]
    [InlineData(ShipmentStatus.Processed)]
    [InlineData(ShipmentStatus.Cancelled)]
    public void A_terminal_shipment_cannot_move_to_any_normal_status(ShipmentStatus terminal)
    {
        foreach(var to in AllStatuses)
        {
            if(to == terminal)
                continue;

            foreach(var role in AppRoles.All)
            {
                Assert.False(
                    ShipmentStatusPolicy.CanTransition(terminal, to, role),
                    $"{terminal} -> {to} must be rejected for {role}");
            }
        }
    }

    [Theory]
    [InlineData(ShipmentStatus.Processed)]
    [InlineData(ShipmentStatus.Cancelled)]
    public void A_terminal_shipment_cannot_move_even_with_the_override_for_a_non_admin(ShipmentStatus terminal)
    {
        foreach(var to in AllStatuses)
        {
            if(to == terminal)
                continue;

            Assert.False(ShipmentStatusPolicy.CanTransition(terminal, to, AppRoles.Carrier, true));
            Assert.False(ShipmentStatusPolicy.CanTransition(terminal, to, AppRoles.Station, true));
            Assert.False(ShipmentStatusPolicy.CanTransition(terminal, to, AppRoles.Facility, true));
        }
    }

    [Theory]
    [InlineData(ShipmentStatus.Processed)]
    [InlineData(ShipmentStatus.Cancelled)]
    public void A_terminal_shipment_can_only_be_reopened_by_an_admin_override(ShipmentStatus terminal)
    {
        foreach(var to in AllStatuses)
        {
            if(to == terminal || to == ShipmentStatus.Cancelled)
                continue;

            Assert.True(ShipmentStatusPolicy.CanTransition(terminal, to, AppRoles.Admin, true));
        }
    }

    [Fact]
    public void A_cancelled_shipment_cannot_be_cancelled_again_even_with_the_override()
    {
        Assert.False(ShipmentStatusPolicy.CanTransition(
            ShipmentStatus.Cancelled, ShipmentStatus.Cancelled, AppRoles.Admin, true));
    }

    // ---- Same status ----

    [Theory]
    [InlineData(ShipmentStatus.Registered)]
    [InlineData(ShipmentStatus.PickedUp)]
    [InlineData(ShipmentStatus.InTransit)]
    [InlineData(ShipmentStatus.Arrived)]
    [InlineData(ShipmentStatus.Processed)]
    [InlineData(ShipmentStatus.Cancelled)]
    public void Moving_to_the_status_it_already_has_is_always_rejected(ShipmentStatus status)
    {
        foreach(var role in AppRoles.All)
        {
            Assert.False(ShipmentStatusPolicy.CanTransition(status, status, role));
            Assert.False(ShipmentStatusPolicy.CanTransition(status, status, role, true));
        }

        // The Admin override does not change that rule either.
        Assert.False(ShipmentStatusPolicy.CanTransition(status, status, AppRoles.Admin, true));
    }

    // ---- Unknown role input ----

    public static IEnumerable<object[]> UnknownRoles()
    {
        yield return [""];
        yield return [" "];
        yield return ["carrier"];
        yield return ["Carrier "];
        yield return ["CARRIER"];
        yield return ["Admin "];
        yield return ["SuperAdmin"];
        yield return ["FacilityAdmin"];
        yield return [null!];
    }

    [Theory]
    [MemberData(nameof(UnknownRoles))]
    public void An_unknown_role_is_rejected_and_never_throws(string? role)
    {
        foreach(var from in AllStatuses)
            foreach(var to in AllStatuses)
            {
                Assert.False(ShipmentStatusPolicy.CanTransition(from, to, role!));
                Assert.False(ShipmentStatusPolicy.CanTransition(from, to, role!, true));
            }

        foreach(var status in AllStatuses)
        {
            Assert.False(ShipmentStatusPolicy.CanCancel(status, role!));
        }
    }

    // ---- CanCancel ----

    [Theory]
    [InlineData(ShipmentStatus.Registered, AppRoles.Facility, true)]
    [InlineData(ShipmentStatus.PickedUp, AppRoles.Facility, true)]
    [InlineData(ShipmentStatus.InTransit, AppRoles.Facility, true)]
    [InlineData(ShipmentStatus.Arrived, AppRoles.Facility, false)]
    [InlineData(ShipmentStatus.Processed, AppRoles.Facility, false)]
    [InlineData(ShipmentStatus.Cancelled, AppRoles.Facility, false)]
    [InlineData(ShipmentStatus.Registered, AppRoles.Carrier, false)]
    [InlineData(ShipmentStatus.PickedUp, AppRoles.Carrier, true)]
    [InlineData(ShipmentStatus.InTransit, AppRoles.Carrier, true)]
    [InlineData(ShipmentStatus.Arrived, AppRoles.Carrier, false)]
    [InlineData(ShipmentStatus.Processed, AppRoles.Carrier, false)]
    [InlineData(ShipmentStatus.Registered, AppRoles.Station, false)]
    [InlineData(ShipmentStatus.Arrived, AppRoles.Station, false)]
    [InlineData(ShipmentStatus.Processed, AppRoles.Station, false)]
    [InlineData(ShipmentStatus.Registered, AppRoles.Admin, true)]
    [InlineData(ShipmentStatus.PickedUp, AppRoles.Admin, true)]
    [InlineData(ShipmentStatus.InTransit, AppRoles.Admin, true)]
    [InlineData(ShipmentStatus.Arrived, AppRoles.Admin, true)]
    [InlineData(ShipmentStatus.Processed, AppRoles.Admin, false)]
    [InlineData(ShipmentStatus.Cancelled, AppRoles.Admin, false)]
    public void CanCancel_follows_the_role_and_status_rules(ShipmentStatus status, string role, bool expected)
    {
        Assert.Equal(expected, ShipmentStatusPolicy.CanCancel(status, role));
    }

    // ---- Emergency override ----

    [Fact]
    public void Admin_override_allows_any_change_to_a_different_status()
    {
        foreach(var from in AllStatuses)
            foreach(var to in AllStatuses)
            {
                if(from == to || to == ShipmentStatus.Cancelled)
                    continue;

                Assert.True(ShipmentStatusPolicy.CanTransition(from, to, AppRoles.Admin, true));
            }
    }

    [Fact]
    public void Admin_override_does_not_replace_the_cancel_rules()
    {
        // Cancelling needs a reason and its own endpoint, so the override cannot bypass it.
        Assert.False(ShipmentStatusPolicy.CanTransition(
            ShipmentStatus.Processed, ShipmentStatus.Cancelled, AppRoles.Admin, true));
        Assert.False(ShipmentStatusPolicy.CanTransition(
            ShipmentStatus.Cancelled, ShipmentStatus.Cancelled, AppRoles.Admin, true));
        Assert.True(ShipmentStatusPolicy.CanTransition(
            ShipmentStatus.Registered, ShipmentStatus.Cancelled, AppRoles.Admin, true));
    }

    [Fact]
    public void Admin_without_override_cannot_skip_steps()
    {
        Assert.False(ShipmentStatusPolicy.CanTransition(ShipmentStatus.Registered, ShipmentStatus.Arrived, AppRoles.Admin));
        Assert.False(ShipmentStatusPolicy.CanTransition(ShipmentStatus.Processed, ShipmentStatus.Registered, AppRoles.Admin));
    }

    [Theory]
    [InlineData(AppRoles.Carrier)]
    [InlineData(AppRoles.Station)]
    [InlineData(AppRoles.Facility)]
    public void Override_flag_is_ignored_for_non_admin_roles(string role)
    {
        Assert.False(ShipmentStatusPolicy.CanTransition(ShipmentStatus.Registered, ShipmentStatus.Processed, role, true));
        Assert.False(ShipmentStatusPolicy.CanTransition(ShipmentStatus.Processed, ShipmentStatus.Registered, role, true));
    }
}
