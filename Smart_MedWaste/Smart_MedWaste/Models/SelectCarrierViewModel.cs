using Microsoft.AspNetCore.Mvc.Rendering;

namespace Smart_MedWaste.Models
{
    public class SelectCarrierViewModel
    {
        public int SelectedCarrierId { get; set; }
        public IEnumerable<SelectListItem> Carriers { get; set; } = [];
    }
}
