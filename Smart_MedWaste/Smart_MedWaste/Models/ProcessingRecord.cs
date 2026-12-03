using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Smart_MedWaste.Models
{
    public class ProcessingRecord
    {
        public int Id { get; set; }

        public int? ShipmentId { get; set; }
        public Shipment? Shipment { get; set; }

        public string TreatmentMethod { get; set; } = string.Empty;
        [Column(TypeName = "decimal(18,2)")]
        public decimal Temperature { get; set; }
        public string? Notes { get; set; }
        public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
    }
}