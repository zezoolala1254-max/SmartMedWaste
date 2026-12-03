using Microsoft.AspNetCore.Identity;

namespace Smart_MedWaste.Models
{
    public class ApplicationUser : IdentityUser
    {
        public bool IsApproved { get; set; }
        public int? FacilityId { get; set; }
        public Facility? Facility { get; set; }
        public int? CarrierId { get; set; }
        public Carrier? Carrier { get; set; }
        public int? StationId { get; set; }
        public Station? Station { get; set; }
    }
}
