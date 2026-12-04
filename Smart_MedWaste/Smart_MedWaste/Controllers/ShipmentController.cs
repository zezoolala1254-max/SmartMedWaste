using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Controllers
{
    [Authorize]
    public class ShipmentController(ApplicationDbContext context,
        UserManager<ApplicationUser> userManager) : Controller
    {
        private readonly ApplicationDbContext _context = context;
        private readonly UserManager<ApplicationUser> _userManager = userManager;

        #region Queries & Views

        [Authorize(Roles = "Admin,Facility,Station,Carrier")]
        public async Task<IActionResult> Index(int activePage = 1, int processedPage = 1, int cancelledPage = 1)
        {
            var user = await _userManager.GetUserAsync(User);
            if(user == null)
                return Challenge();

            var scoped = ScopeShipments(_context.Shipments, user, GetPrimaryRole());

            var active = await GetPageAsync(
                scoped.Where(s => s.Status != ShipmentStatus.Processed && s.Status != ShipmentStatus.Cancelled),
                activePage);
            ViewBag.Processed = await GetPageAsync(scoped.Where(s => s.Status == ShipmentStatus.Processed), processedPage);
            ViewBag.Cancelled = await GetPageAsync(scoped.Where(s => s.Status == ShipmentStatus.Cancelled), cancelledPage);

            return View(active);
        }

        private const int PageSize = 10;

        private static async Task<PagedResult<Shipment>> GetPageAsync(IQueryable<Shipment> query, int page)
        {
            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int) Math.Ceiling(total / (double) PageSize));
            page = Math.Min(Math.Max(page, 1), totalPages);

            var items = await query
                .Include(s => s.TrackingLogs)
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

        [Authorize(Roles = "Admin,Facility,Station,Carrier")]
        public async Task<IActionResult> Details(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if(user == null)
                return Challenge();

            var shipment = await ScopeShipments(_context.Shipments, user, GetPrimaryRole())
                .Include(s => s.Facility)
                .Include(s => s.Carrier)
                .Include(s => s.Station)
                .Include(s => s.ProcessingRecord)
                .Include(s => s.TrackingLogs)
                .FirstOrDefaultAsync(s => s.Id == id);
            if(shipment == null)
                return NotFound();

            ViewBag.QrCodeBase64 = GenerateShipmentQrBase64(shipment);
            ViewBag.CanCancel = CanUserCancel(shipment, user, GetPrimaryRole());
            return View(shipment);
        }

        #endregion

        #region Create Shipment

        [HttpGet]
        [Authorize(Roles = "Facility,Admin")]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [Authorize(Roles = "Facility,Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateShipmentViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if(user == null)
                return Challenge();

            string role = GetPrimaryRole();
            if(!user.FacilityId.HasValue && role == "Facility")
            {
                ModelState.AddModelError(string.Empty, "Your account is not linked to a Facility.");
            }

            if(!ModelState.IsValid)
                return View(model);

            // Only these fields come from the user. The rest is set by the server.
            var shipment = new Shipment
            {
                WasteType = model.WasteType,
                Weight = model.Weight,
                Notes = model.Notes,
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

            return RedirectToAction(nameof(Index));
        }

        #endregion

        #region Status Transitions

        [HttpPost]
        [Authorize(Roles = "Admin,Carrier,Station")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(
            int id,
            ShipmentStatus newStatus,
            string? notes,
            string? treatmentMethod = null,
            decimal? temperature = null,
            bool isEmergencyOverride = false,
            string? rowVersion = null)
        {
            var user = await _userManager.GetUserAsync(User);
            if(user == null)
            {
                return Challenge();
            }

            var shipment = await ScopeShipments(_context.Shipments, user, GetPrimaryRole())
                .Include(s => s.ProcessingRecord)
                .FirstOrDefaultAsync(s => s.Id == id);
            if(shipment == null)
            {
                return NotFound();
            }

            if(!TrySetOriginalRowVersion(shipment, rowVersion))
            {
                TempData["ErrorMessage"] = "The page data is invalid. Please reload and try again.";
                return RedirectToAction(nameof(Details), new { id });
            }

            string role = GetPrimaryRole();
            bool effectiveOverride = role == "Admin" && isEmergencyOverride;

            if(!ShipmentStatusPolicy.CanTransition(shipment.Status, newStatus, role, effectiveOverride))
            {
                TempData["ErrorMessage"] = $"Cannot transition shipment from {shipment.Status} to {newStatus} with role {role}.";
                return RedirectToAction(nameof(Details), new { id });
            }

            string? cleanTreatment = treatmentMethod?.Trim();
            if(newStatus == ShipmentStatus.Processed)
            {
                if(string.IsNullOrWhiteSpace(cleanTreatment) || cleanTreatment.Length > 100)
                {
                    TempData["ErrorMessage"] = "Please enter the treatment method (up to 100 characters) to mark the shipment as Processed.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if(temperature is null || temperature < 0 || temperature > 2000)
                {
                    TempData["ErrorMessage"] = "Please enter a temperature between 0 and 2000 \u00B0C to mark the shipment as Processed.";
                    return RedirectToAction(nameof(Details), new { id });
                }
            }

            shipment.Status = newStatus;

            if(user.CarrierId.HasValue && (!shipment.CarrierId.HasValue || role == "Carrier"))
            {
                shipment.CarrierId = user.CarrierId.Value;
            }

            string logNotes = string.IsNullOrWhiteSpace(notes)
                ? $"Status updated to {newStatus}."
                : notes.Trim();

            if(effectiveOverride)
            {
                logNotes = $"[EMERGENCY OVERRIDE] {logNotes}";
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
                TempData["ErrorMessage"] = "This shipment was changed by someone else. Please review the latest status and try again.";
                return RedirectToAction(nameof(Details), new { id });
            }

            TempData["SuccessMessage"] = $"Shipment status updated to {newStatus}.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Same rules as ShipmentStatusPolicy.CanCancel, plus: a Carrier can only cancel
        // a shipment that is assigned to their own carrier.
        private static bool CanUserCancel(Shipment shipment, ApplicationUser user, string role)
        {
            if(!ShipmentStatusPolicy.CanCancel(shipment.Status, role))
                return false;

            if(role == "Carrier")
                return shipment.CarrierId.HasValue && shipment.CarrierId == user.CarrierId;

            return true;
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

        private string GetPrimaryRole()
        {
            if(User.IsInRole("Admin"))
                return "Admin";
            if(User.IsInRole("Station"))
                return "Station";
            if(User.IsInRole("Carrier"))
                return "Carrier";
            if(User.IsInRole("Facility"))
                return "Facility";
            return string.Empty;
        }

        #endregion

        #region Helpers

        // Limits which shipments a user may see or change.
        // Admin: all. Facility: its own. Carrier: its own plus unassigned Registered ones (available for pickup).
        // Station: its own plus unassigned Arrived ones (waiting for processing).
        private static IQueryable<Shipment> ScopeShipments(
            IQueryable<Shipment> query,
            ApplicationUser user,
            string role)
        {
            switch(role)
            {
                case "Admin":
                    return query;

                case "Facility":
                    {
                        if(!user.FacilityId.HasValue)
                            return query.Where(s => false);
                        var facilityId = user.FacilityId.Value;
                        return query.Where(s => s.FacilityId == facilityId);
                    }

                case "Carrier":
                    {
                        if(!user.CarrierId.HasValue)
                            return query.Where(s => false);
                        var carrierId = user.CarrierId.Value;
                        return query.Where(s => s.CarrierId == carrierId
                            || (s.CarrierId == null && s.Status == ShipmentStatus.Registered));
                    }

                case "Station":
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

        private string GenerateShipmentQrBase64(Shipment shipment)
        {
            var detailsUrl = Url.Action(
                nameof(Details),
                "Shipment",
                new { id = shipment.Id },
                Request.Scheme) ?? $"ShipmentId:{shipment.Id}";

            using var qrGenerator = new QRCoder.QRCodeGenerator();
            using var qrCodeData = qrGenerator.CreateQrCode(detailsUrl, QRCoder.QRCodeGenerator.ECCLevel.Q);
            using var qrCode = new QRCoder.PngByteQRCode(qrCodeData);

            byte[] qrCodeBytes = qrCode.GetGraphic(pixelsPerModule: 8);
            return Convert.ToBase64String(qrCodeBytes);
        }

        #endregion

        #region Cancel Shipment

        [HttpPost]
        [Authorize(Roles = "Admin,Facility,Carrier")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelShipment(int id, string? cancellationReason, string? rowVersion = null)
        {
            var user = await _userManager.GetUserAsync(User);
            if(user == null)
                return Challenge();

            var shipment = await ScopeShipments(_context.Shipments, user, GetPrimaryRole())
                .FirstOrDefaultAsync(s => s.Id == id);
            if(shipment == null)
                return NotFound();

            if(!TrySetOriginalRowVersion(shipment, rowVersion))
            {
                TempData["ErrorMessage"] = "The page data is invalid. Please reload and try again.";
                return RedirectToAction(nameof(Details), new { id });
            }

            string role = GetPrimaryRole();
            if(!CanUserCancel(shipment, user, role))
            {
                TempData["ErrorMessage"] = $"Cannot cancel shipment when status is {shipment.Status} for role {role}.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if(string.IsNullOrWhiteSpace(cancellationReason))
            {
                TempData["ErrorMessage"] = "Please provide a cancellation reason.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if(cancellationReason.Trim().Length > 500)
            {
                TempData["ErrorMessage"] = "The cancellation reason must be 500 characters or fewer.";
                return RedirectToAction(nameof(Details), new { id });
            }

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
                TempData["ErrorMessage"] = "This shipment was changed by someone else. Please review the latest status and try again.";
                return RedirectToAction(nameof(Details), new { id });
            }

            TempData["AdminCancellationAlert"] =
                $"Shipment #{shipment.Id} status changed to Cancelled | Changed By: {actorInfo} | At: {cancelledAt:yyyy-MM-dd HH:mm} UTC | Reason/Notes: {cleanReason}";

            TempData["SuccessMessage"] = $"Shipment #{shipment.Id} has been cancelled.";
            return RedirectToAction(nameof(Details), new { id });
        }

        #endregion
    }
}


