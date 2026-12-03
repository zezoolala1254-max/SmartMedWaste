using System.ComponentModel.DataAnnotations;

namespace Smart_MedWaste.Models
{
    public class Facility
    {
        public int Id { get; set; }
        [Required]
        public string Name { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string? LicenseNumber { get; set; }
        public ICollection<ApplicationUser> Users { get; set; } = [];
        public ICollection<Shipment> Shipments { get; set; } = [];
    }
}
