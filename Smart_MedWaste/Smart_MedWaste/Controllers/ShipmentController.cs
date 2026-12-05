using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Models;
using Smart_MedWaste.Services;

namespace Smart_MedWaste.Controllers
{
    [Authorize]
    public class ShipmentController(UserManager<ApplicationUser> userManager,
        IShipmentService shipmentService) : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager = userManager;
        private readonly IShipmentService _shipments = shipmentService;

        #region Queries & Views

        [Authorize(Roles = AppRoles.AnyRole)]
        public async Task<IActionResult> Index(int activePage = 1, int processedPage = 1, int cancelledPage = 1)
        {
            var user = await _userManager.GetUserAsync(User);
            if(user == null)
                return Challenge();

            var scoped = _shipments.Query(user, GetPrimaryRole());

            var active = await _shipments.GetPageAsync(
                scoped.Where(s => s.Status != ShipmentStatus.Processed && s.Status != ShipmentStatus.Cancelled),
                activePage);
            ViewBag.Processed = await _shipments.GetPageAsync(scoped.Where(s => s.Status == ShipmentStatus.Processed), processedPage);
            ViewBag.Cancelled = await _shipments.GetPageAsync(scoped.Where(s => s.Status == ShipmentStatus.Cancelled), cancelledPage);

            return View(active);
        }

        [Authorize(Roles = AppRoles.AnyRole)]
        public async Task<IActionResult> Details(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if(user == null)
                return Challenge();

            var shipment = await _shipments.Query(user, GetPrimaryRole())
                .Include(s => s.Facility)
                .Include(s => s.Carrier)
                .Include(s => s.Station)
                .Include(s => s.ProcessingRecord)
                .Include(s => s.TrackingLogs)
                .FirstOrDefaultAsync(s => s.Id == id);
            if(shipment == null)
                return NotFound();

            ViewBag.QrCodeBase64 = GenerateShipmentQrBase64(shipment);
            ViewBag.CanCancel = _shipments.CanUserCancel(shipment, user, GetPrimaryRole());
            return View(shipment);
        }

        #endregion

        #region Create Shipment

        [HttpGet]
        [Authorize(Roles = AppRoles.AdminOrFacility)]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [Authorize(Roles = AppRoles.AdminOrFacility)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateShipmentViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if(user == null)
                return Challenge();

            string role = GetPrimaryRole();
            if(!user.FacilityId.HasValue && role == AppRoles.Facility)
            {
                ModelState.AddModelError(string.Empty, "Your account is not linked to a Facility.");
            }

            if(!ModelState.IsValid)
                return View(model);

            await _shipments.CreateAsync(user, model);

            return RedirectToAction(nameof(Index));
        }

        #endregion

        #region Status Transitions

        [HttpPost]
        [Authorize(Roles = AppRoles.StatusChangers)]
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

            var result = await _shipments.UpdateStatusAsync(
                user, GetPrimaryRole(), id, newStatus, notes, treatmentMethod, temperature, isEmergencyOverride, rowVersion);

            if(result.Outcome == ShipmentOutcome.NotFound)
                return NotFound();

            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Details), new { id });
        }

        private string GetPrimaryRole()
        {
            if(User.IsInRole(AppRoles.Admin))
                return AppRoles.Admin;
            if(User.IsInRole(AppRoles.Station))
                return AppRoles.Station;
            if(User.IsInRole(AppRoles.Carrier))
                return AppRoles.Carrier;
            if(User.IsInRole(AppRoles.Facility))
                return AppRoles.Facility;
            return string.Empty;
        }

        #endregion

        #region Helpers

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
        [Authorize(Roles = AppRoles.Cancellers)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelShipment(int id, string? cancellationReason, string? rowVersion = null)
        {
            var user = await _userManager.GetUserAsync(User);
            if(user == null)
                return Challenge();

            var result = await _shipments.CancelAsync(user, GetPrimaryRole(), id, cancellationReason, rowVersion);

            if(result.Outcome == ShipmentOutcome.NotFound)
                return NotFound();

            if(result.Succeeded)
            {
                TempData["AdminCancellationAlert"] = result.AdminAlert;
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        #endregion
    }
}
