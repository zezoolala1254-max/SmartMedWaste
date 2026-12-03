using System.ComponentModel.DataAnnotations.Schema;

namespace Smart_MedWaste.Models
{
    public class Station
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        [Column(TypeName = "decimal(18,2)")]
        public decimal Capacity { get; set; }
        public ICollection<Shipment> Shipments { get; set; } = [];
    }
}
