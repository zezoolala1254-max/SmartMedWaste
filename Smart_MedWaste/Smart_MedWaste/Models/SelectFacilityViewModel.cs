using Microsoft.AspNetCore.Mvc.Rendering;

namespace Smart_MedWaste.Models
{
    public class SelectFacilityViewModel
    {
        public int SelectedFacilityId { get; set; }
        public IEnumerable<SelectListItem> Facilities { get; set; } = [];   
    }
}
