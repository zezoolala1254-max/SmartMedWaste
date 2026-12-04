using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Smart_MedWaste.Models
{
    public class Station
    {
        public int Id { get; set; }
        [Required(ErrorMessage = "Name is required.")]
        [RegularExpression(@"^[\s\S]{2,100}$", ErrorMessage = "Name must be between 2 and 100 characters.")]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Address is required.")]
        [RegularExpression(@"^[\s\S]{5,200}$", ErrorMessage = "Address must be between 5 and 200 characters.")]
        public string Address { get; set; } = string.Empty;
        [Range(typeof(decimal), "0.01", "1000000", ErrorMessage = "Capacity must be greater than 0 and at most 1,000,000.")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Capacity { get; set; }
        public ICollection<Shipment> Shipments { get; set; } = [];
    }
}


