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

        // Notes are optional: the tracking log already records who changed what and when.
        public string Notes { get; set; } = string.Empty;
    }
}
