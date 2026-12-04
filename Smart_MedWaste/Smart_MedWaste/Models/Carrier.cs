using System.ComponentModel.DataAnnotations;

namespace Smart_MedWaste.Models
{
    public class Carrier
    {
        public int Id { get; set; }
        [Required(ErrorMessage = "Name is required.")]
        [RegularExpression(@"^[\s\S]{2,100}$", ErrorMessage = "Name must be between 2 and 100 characters.")]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "License plate is required.")]
        [RegularExpression(@"^[\s\S]{2,20}$", ErrorMessage = "License plate must be between 2 and 20 characters.")]
        public string LicensePlate { get; set; } = string.Empty;
        [Required(ErrorMessage = "Phone is required.")]
        [RegularExpression(@"^\+?[0-9\s\-]{7,15}$", ErrorMessage = "Phone must be 7 to 15 digits (spaces, - and a leading + are allowed).")]
        public string Phone { get; set; } = string.Empty;
        [Required(ErrorMessage = "Address is required.")]
        [RegularExpression(@"^[\s\S]{5,200}$", ErrorMessage = "Address must be between 5 and 200 characters.")]
        public string Address { get; set; } = string.Empty;
        public ICollection<ApplicationUser> Users { get; set; } = [];
        public ICollection<Shipment> Shipments { get; set; } = [];
    }
}
