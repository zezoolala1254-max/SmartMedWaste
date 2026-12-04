using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using static System.Collections.Specialized.BitVector32;

namespace Smart_MedWaste.Models
{
    public class Shipment
    {
        public int Id { get; set; }
        public string WasteType { get; set; } = string.Empty;
        [Column(TypeName = "decimal(18,2)")]
        public decimal Weight { get; set; }
        public string Notes { get; set; } = string.Empty;
        public ShipmentStatus Status { get; set; }
        public DateTime CreateAt { get; set; }

        // Concurrency token: SQL Server changes it on every update, so a stale save is detected.
        [Timestamp]
        public byte[]? RowVersion { get; set; }

        public int? FacilityId { get; set; }
        public Facility? Facility { get; set; }

        public int? CarrierId { get; set; }
        public Carrier? Carrier { get; set; }

        public int? StationId { get; set; }
        public Station? Station { get; set; }

        public ICollection<TrackingLog> TrackingLogs { get; set; } = [];
        public ProcessingRecord? ProcessingRecord { get; set; }
    }
}

