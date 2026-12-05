using System.ComponentModel.DataAnnotations;

namespace Smart_MedWaste.Models
{
    // Only the fields a user is allowed to send when registering a shipment.
    // Status, FacilityId, CarrierId, StationId and CreateAt are set by the server.
    public class CreateShipmentViewModel
    {
        [Required(ErrorMessage = "Waste type is required.")]
        public string WasteType { get; set; } = string.Empty;

        // Nullable so an empty box gives "Weight is required." instead of a raw conversion error.
        [Required(ErrorMessage = "Weight is required.")]
        [Range(typeof(decimal), "0.01", "100000", ErrorMessage = "Weight must be a number greater than 0.")]
        public decimal? Weight { get; set; }

        // Notes are optional. The '?' matters: a non-nullable string gets an implicit
        // [Required] from ASP.NET Core, which blocks saving when the box is empty.
        public string? Notes { get; set; }
    }
}
