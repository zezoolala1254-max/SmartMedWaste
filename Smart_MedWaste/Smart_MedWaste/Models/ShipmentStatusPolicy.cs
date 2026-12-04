namespace Smart_MedWaste.Models
{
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

            if(role == "Admin" && isEmergencyOverride)
                return true;

            if(targetStatus == ShipmentStatus.Cancelled)
            {
                return CanCancel(currentStatus, role);
            }

            return (currentStatus, targetStatus, role) switch
            {
                (ShipmentStatus.Registered, ShipmentStatus.PickedUp, "Carrier") => true,
                (ShipmentStatus.PickedUp, ShipmentStatus.InTransit, "Carrier") => true,
                (ShipmentStatus.InTransit, ShipmentStatus.Arrived, "Carrier") => true,
                (ShipmentStatus.Arrived, ShipmentStatus.Processed, "Station") => true,
                _ => false
            };
        }

        public static bool CanCancel(ShipmentStatus currentStatus, string role)
        {
            if(currentStatus == ShipmentStatus.Processed || currentStatus == ShipmentStatus.Cancelled)
                return false;

            return (currentStatus, role) switch
            {
                (ShipmentStatus.Registered, "Facility") => true,
                (ShipmentStatus.PickedUp, "Facility") => true,
                (ShipmentStatus.InTransit, "Facility") => true,
                (ShipmentStatus.PickedUp, "Carrier") => true,
                (ShipmentStatus.InTransit, "Carrier") => true,
                (_, "Admin") => true,
                _ => false
            };
        }
    }
}
