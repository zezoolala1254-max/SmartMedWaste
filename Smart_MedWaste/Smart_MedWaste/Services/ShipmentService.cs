using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Services
{
    public enum ShipmentOutcome
    {
        Success,
        NotFound,
        Invalid,
        Conflict
    }

    // Message: text for TempData (success or error). AdminAlert: only set when a cancel succeeds.
    public record ShipmentResult(ShipmentOutcome Outcome, string? Message = null, string? AdminAlert = null)
    {
        public bool Succeeded => Outcome == ShipmentOutcome.Success;
    }

    public interface IShipmentService
    {
        IQueryable<Shipment> Query(ApplicationUser user, string role);
        Task<PagedResult<Shipment>> GetPageAsync(IQueryable<Shipment> query, int page);
        bool CanUserCancel(Shipment shipment, ApplicationUser user, string role);
        Task<Shipment> CreateAsync(ApplicationUser user, CreateShipmentViewModel model);
        Task<ShipmentResult> UpdateStatusAsync(
            ApplicationUser user, string role, int id, ShipmentStatus newStatus, string? notes,
            string? treatmentMethod, decimal? temperature, bool isEmergencyOverride, string? rowVersion);
        Task<ShipmentResult> CancelAsync(
            ApplicationUser user, string role, int id, string? cancellationReason, string? rowVersion);
    }

    public class ShipmentService(ApplicationDbContext context) : IShipmentService
    {
        private readonly ApplicationDbContext _context = context;

        private const int PageSize = 10;

        // Limits which shipments a user may see or change.
        // Admin: all. Facility: its own. Carrier: its own plus unassigned Registered ones (available for pickup).
        // Station: its own plus unassigned Arrived ones (waiting for processing).
        public IQueryable<Shipment> Query(ApplicationUser user, string role)
        {
            var query = _context.Shipments.AsQueryable();
            switch(role)
            {
                case AppRoles.Admin:
                    return query;

                case AppRoles.Facility:
                    {
                        if(!user.FacilityId.HasValue)
                            return query.Where(s => false);
                        var facilityId = user.FacilityId.Value;
                        return query.Where(s => s.FacilityId == facilityId);
                    }

                case AppRoles.Carrier:
                    {
                        if(!user.CarrierId.HasValue)
                            return query.Where(s => false);
                        var carrierId = user.CarrierId.Value;
                        return query.Where(s => s.CarrierId == carrierId
                            || (s.CarrierId == null && s.Status == ShipmentStatus.Registered));
                    }

                case AppRoles.Station:
                    {
                        if(!user.StationId.HasValue)
                            return query.Where(s => false);
                        var stationId = user.StationId.Value;
                        return query.Where(s => s.StationId == stationId
                            || (s.StationId == null && s.Status == ShipmentStatus.Arrived));
                    }

                default:
                    return query.Where(s => false);
            }
        }

        public async Task<PagedResult<Shipment>> GetPageAsync(IQueryable<Shipment> query, int page)
        {
            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int) Math.Ceiling(total / (double) PageSize));
            page = Math.Min(Math.Max(page, 1), totalPages);

            var items = await query
                .Include(s => s.TrackingLogs)
                .Include(s => s.Facility)
                .Include(s => s.Carrier)
                .Include(s => s.Station)
                .OrderByDescending(s => s.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            return new PagedResult<Shipment>
            {
                Items = items,
                Page = page,
                PageSize = PageSize,
                TotalCount = total
            };
        }

        // Same rules as ShipmentStatusPolicy.CanCancel, plus: a Carrier can only cancel
        // a shipment that is assigned to their own carrier.
        public bool CanUserCancel(Shipment shipment, ApplicationUser user, string role)
        {
            if(!ShipmentStatusPolicy.CanCancel(shipment.Status, role))
                return false;

            if(role == AppRoles.Carrier)
                return shipment.CarrierId.HasValue && shipment.CarrierId == user.CarrierId;

            return true;
        }

        public async Task<Shipment> CreateAsync(ApplicationUser user, CreateShipmentViewModel model)
        {
            // Only these fields come from the user. The rest is set by the server.
            var shipment = new Shipment
            {
                WasteType = model.WasteType,
                Weight = model.Weight!.Value,
                Notes = model.Notes ?? string.Empty,
                FacilityId = user.FacilityId,
                Status = ShipmentStatus.Registered,
                CreateAt = DateTime.UtcNow
            };

            _context.Shipments.Add(shipment);
            await _context.SaveChangesAsync();

            var initialLog = new TrackingLog
            {
                ShipmentId = shipment.Id,
                Status = shipment.Status,
                ChangedAt = DateTime.UtcNow,
                ChangedBy = user.UserName ?? user.Email ?? user.Id,
                Notes = "Shipment created successfully!"
            };
            _context.TrackingLogs.Add(initialLog);
            await _context.SaveChangesAsync();

            return shipment;
        }

        public async Task<ShipmentResult> UpdateStatusAsync(
            ApplicationUser user, string role, int id, ShipmentStatus newStatus, string? notes,
            string? treatmentMethod, decimal? temperature, bool isEmergencyOverride, string? rowVersion)
        {
            var shipment = await Query(user, role)
                .Include(s => s.ProcessingRecord)
                .FirstOrDefaultAsync(s => s.Id == id);
            if(shipment == null)
                return new ShipmentResult(ShipmentOutcome.NotFound);

            if(!TrySetOriginalRowVersion(shipment, rowVersion))
                return new ShipmentResult(ShipmentOutcome.Invalid, "The page data is invalid. Please reload and try again.");

            bool effectiveOverride = role == AppRoles.Admin && isEmergencyOverride;

            if(!ShipmentStatusPolicy.CanTransition(shipment.Status, newStatus, role, effectiveOverride))
                return new ShipmentResult(ShipmentOutcome.Invalid,
                    $"Cannot transition shipment from {shipment.Status} to {newStatus} with role {role}.");

            string? cleanTreatment = treatmentMethod?.Trim();
            if(newStatus == ShipmentStatus.Processed)
            {
                if(string.IsNullOrWhiteSpace(cleanTreatment) || cleanTreatment.Length > 100)
                    return new ShipmentResult(ShipmentOutcome.Invalid,
                        "Please enter the treatment method (up to 100 characters) to mark the shipment as Processed.");

                if(temperature is null || temperature < 0 || temperature > 2000)
                    return new ShipmentResult(ShipmentOutcome.Invalid,
                        "Please enter a temperature between 0 and 2000 \u00B0C to mark the shipment as Processed.");
            }

            var previousStatus = shipment.Status;
            shipment.Status = newStatus;

            if(user.CarrierId.HasValue && (!shipment.CarrierId.HasValue || role == AppRoles.Carrier))
            {
                shipment.CarrierId = user.CarrierId.Value;
            }

            string logNotes = string.IsNullOrWhiteSpace(notes)
                ? $"Status updated to {newStatus}."
                : notes.Trim();

            // The override is an audited action: the history says who forced which change and from where.
            if(effectiveOverride)
            {
                logNotes = $"[EMERGENCY OVERRIDE] {user.Email ?? user.UserName ?? user.Id} forced {previousStatus} -> {newStatus}. {logNotes}";
            }

            if(newStatus == ShipmentStatus.Processed)
            {
                if(user.StationId.HasValue)
                {
                    shipment.StationId = user.StationId.Value;
                }

                if(shipment.ProcessingRecord == null)
                {
                    var processingRecord = new ProcessingRecord
                    {
                        ShipmentId = shipment.Id,
                        TreatmentMethod = cleanTreatment!,
                        Temperature = temperature!.Value,
                        Notes = logNotes,
                        ProcessedAt = DateTime.UtcNow
                    };
                    _context.ProcessingRecords.Add(processingRecord);
                }
                else
                {
                    shipment.ProcessingRecord.TreatmentMethod = cleanTreatment!;
                    shipment.ProcessingRecord.Temperature = temperature!.Value;
                    shipment.ProcessingRecord.Notes = logNotes;
                    shipment.ProcessingRecord.ProcessedAt = DateTime.UtcNow;
                }
            }

            var trackingLog = new TrackingLog
            {
                ShipmentId = shipment.Id,
                Status = newStatus,
                ChangedBy = user.UserName ?? user.Email ?? user.Id,
                Notes = logNotes,
                ChangedAt = DateTime.UtcNow
            };

            _context.TrackingLogs.Add(trackingLog);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch(DbUpdateConcurrencyException)
            {
                return new ShipmentResult(ShipmentOutcome.Conflict,
                    "This shipment was changed by someone else. Please review the latest status and try again.");
            }

            return new ShipmentResult(ShipmentOutcome.Success, $"Shipment status updated to {newStatus}.");
        }

        public async Task<ShipmentResult> CancelAsync(
            ApplicationUser user, string role, int id, string? cancellationReason, string? rowVersion)
        {
            var shipment = await Query(user, role)
                .FirstOrDefaultAsync(s => s.Id == id);
            if(shipment == null)
                return new ShipmentResult(ShipmentOutcome.NotFound);

            if(!TrySetOriginalRowVersion(shipment, rowVersion))
                return new ShipmentResult(ShipmentOutcome.Invalid, "The page data is invalid. Please reload and try again.");

            if(!CanUserCancel(shipment, user, role))
                return new ShipmentResult(ShipmentOutcome.Invalid,
                    $"Cannot cancel shipment when status is {shipment.Status} for role {role}.");

            if(string.IsNullOrWhiteSpace(cancellationReason))
                return new ShipmentResult(ShipmentOutcome.Invalid, "Please provide a cancellation reason.");

            if(cancellationReason.Trim().Length > 500)
                return new ShipmentResult(ShipmentOutcome.Invalid, "The cancellation reason must be 500 characters or fewer.");

            var previousStatus = shipment.Status;
            var cancelledAt = DateTime.UtcNow;
            string actorInfo = $"{user.Email ?? user.UserName ?? "Unknown"} (ID: {user.Id}, Role: {role})";
            string cleanReason = cancellationReason.Trim();

            shipment.Status = ShipmentStatus.Cancelled;

            string logNotes = $"Cancelled from {previousStatus} by {actorInfo} at {cancelledAt:yyyy-MM-dd HH:mm} UTC. Reason/Notes: {cleanReason}";

            var trackingLog = new TrackingLog
            {
                ShipmentId = shipment.Id,
                Status = ShipmentStatus.Cancelled,
                ChangedBy = actorInfo,
                Notes = logNotes,
                ChangedAt = cancelledAt
            };

            _context.TrackingLogs.Add(trackingLog);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch(DbUpdateConcurrencyException)
            {
                return new ShipmentResult(ShipmentOutcome.Conflict,
                    "This shipment was changed by someone else. Please review the latest status and try again.");
            }

            string alert =
                $"Shipment #{shipment.Id} status changed to Cancelled | Changed By: {actorInfo} | At: {cancelledAt:yyyy-MM-dd HH:mm} UTC | Reason/Notes: {cleanReason}";

            return new ShipmentResult(ShipmentOutcome.Success, $"Shipment #{shipment.Id} has been cancelled.", alert);
        }

        // Uses the RowVersion the user saw on the page, so a stale page is rejected on save.
        // If the page sent none (empty), the current database value is used as before.
        private bool TrySetOriginalRowVersion(Shipment shipment, string? rowVersion)
        {
            if(string.IsNullOrWhiteSpace(rowVersion))
                return true;

            try
            {
                _context.Entry(shipment).Property(s => s.RowVersion).OriginalValue = Convert.FromBase64String(rowVersion);
                return true;
            }
            catch(FormatException)
            {
                return false;
            }
        }
    }
}

