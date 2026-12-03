namespace Smart_MedWaste.Models
{
    public class Carrier
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string LicensePlate { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public ICollection<ApplicationUser> Users { get; set; } = [];
        public ICollection<Shipment> Shipments { get; set; } = [];
    }
}
