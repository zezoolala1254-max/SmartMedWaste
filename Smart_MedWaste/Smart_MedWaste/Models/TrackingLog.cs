namespace Smart_MedWaste.Models
{
    public class TrackingLog
    {
        public int Id { get; set; }
        public int? ShipmentId { get; set; }
        public Shipment? Shipment { get; set; }
        public ShipmentStatus Status { get; set; }
        public string? ChangedBy { get; set; }
        public string? Notes { get; set; }
        public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
    }
}
