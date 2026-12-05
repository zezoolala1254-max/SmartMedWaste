namespace Smart_MedWaste.Models
{
    // The one place that decides whether a role may move a shipment from one status to another.
    //
    // Rules, in the order they are applied:
    //  1. The target must differ from the current status. Nothing moves to the status it is in,
    //     not even with the Admin emergency override.
    //  2. The role must be one this system knows (AppRoles). An unknown role, an empty string,
    //     a wrong case such as "carrier", or null is rejected. It never throws.
    //  3. Cancelled is not a normal step: it follows CanCancel, because it needs a reason and
    //     cannot happen once the shipment is Processed or already Cancelled.
    //  4. The Admin emergency override allows any other transition. It does not allow cancelling
    //     without a reason, and it is ignored for every other role.
    public static class ShipmentStatusPolicy
    {
        public static bool CanTransition(
            ShipmentStatus currentStatus,
            ShipmentStatus targetStatus,
            string role,
            bool isEmergencyOverride = false)
        {
            if(currentStatus == targetStatus)
                return false;

            if(!AppRoles.IsKnown(role))
                return false;

            if(targetStatus == ShipmentStatus.Cancelled)
                return CanCancel(currentStatus, role);

            if(role == AppRoles.Admin && isEmergencyOverride)
                return true;

            return (currentStatus, targetStatus, role) switch
            {
                (ShipmentStatus.Registered, ShipmentStatus.PickedUp, AppRoles.Carrier) => true,
                (ShipmentStatus.PickedUp, ShipmentStatus.InTransit, AppRoles.Carrier) => true,
                (ShipmentStatus.InTransit, ShipmentStatus.Arrived, AppRoles.Carrier) => true,
                (ShipmentStatus.Arrived, ShipmentStatus.Processed, AppRoles.Station) => true,
                _ => false
            };
        }

        public static bool CanCancel(ShipmentStatus currentStatus, string role)
        {
            if(!AppRoles.IsKnown(role))
                return false;

            if(currentStatus == ShipmentStatus.Processed || currentStatus == ShipmentStatus.Cancelled)
                return false;

            return (currentStatus, role) switch
            {
                (ShipmentStatus.Registered, AppRoles.Facility) => true,
                (ShipmentStatus.PickedUp, AppRoles.Facility) => true,
                (ShipmentStatus.InTransit, AppRoles.Facility) => true,
                (ShipmentStatus.PickedUp, AppRoles.Carrier) => true,
                (ShipmentStatus.InTransit, AppRoles.Carrier) => true,
                (_, AppRoles.Admin) => true,
                _ => false
            };
        }
    }
}
