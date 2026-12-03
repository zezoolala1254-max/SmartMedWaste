using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Client;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
    {
        public DbSet<Facility> Facilities => Set<Facility>();
        public DbSet<Carrier> Carrier => Set<Carrier>();
        public DbSet<ProcessingRecord> ProcessingRecords => Set<ProcessingRecord>();
        public DbSet<TrackingLog> TrackingLogs => Set<TrackingLog>();
        public DbSet<Shipment> Shipments => Set<Shipment>();
        public DbSet<Station> Stations => Set<Station>();
    }
}
