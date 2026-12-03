using Microsoft.AspNetCore.Mvc.Rendering;

namespace Smart_MedWaste.Models
{
    public class SelectStationViewModel
    {
        public int SelectedStationId { get; set; }
        public List<SelectListItem>? Stations { get; set; }
    }
}