namespace Smart_MedWaste.Models
{
    public enum ShipmentStatus
    {
        Registered = 1,
        PickedUp = 2,
        InTransit = 3,
        Arrived = 4,
        Processed = 5,
        Cancelled = 6
    }

    public static class ShipmentStatusExtensions
    {
        public static string ToDisplayName(this ShipmentStatus status) => status switch
        {
            ShipmentStatus.Registered => "Registered",
            ShipmentStatus.PickedUp => "Picked Up",
            ShipmentStatus.InTransit => "In Transit",
            ShipmentStatus.Arrived => "Arrived",
            ShipmentStatus.Processed => "Processed",
            ShipmentStatus.Cancelled => "Cancelled",
            _ => status.ToString()
        };
    }
}