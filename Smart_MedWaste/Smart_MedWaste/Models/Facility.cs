using System.ComponentModel.DataAnnotations;

namespace Smart_MedWaste.Models
{
    // Not [Required]: EF Core would map [Required] to a NOT NULL column and fail on old rows with NULL.
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class RequiredTextAttribute : ValidationAttribute
    {
        public override bool IsValid(object? value) => !string.IsNullOrWhiteSpace(value as string);
    }

    public class Facility
    {
        public int Id { get; set; }
        [Required(ErrorMessage = "Name is required.")]
        [RegularExpression(@"^[\s\S]{2,100}$", ErrorMessage = "Name must be between 2 and 100 characters.")]
        public string Name { get; set; } = string.Empty;
        [Required(ErrorMessage = "Address is required.")]
        [RegularExpression(@"^[\s\S]{5,200}$", ErrorMessage = "Address must be between 5 and 200 characters.")]
        public string Address { get; set; } = string.Empty;
        [RequiredText(ErrorMessage = "License number is required.")]
        [RegularExpression(@"^[A-Za-z0-9\-/]{3,30}$", ErrorMessage = "License number must be 3 to 30 characters: letters, digits, - or /.")]
        public string? LicenseNumber { get; set; }
        public ICollection<ApplicationUser> Users { get; set; } = [];
        public ICollection<Shipment> Shipments { get; set; } = [];
    }
}
