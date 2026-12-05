using System.Collections.Generic;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Controllers
{
    [Authorize(Roles = AppRoles.AdminOrCarrier)]
    public class CarrierController(ApplicationDbContext context) : Controller
    {
        private readonly ApplicationDbContext _context = context;

        private async Task<int?> GetMyOrganizationIdAsync()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => u.CarrierId)
                .FirstOrDefaultAsync();
        }

        private async Task<bool> CanAccessAsync(int id)
        {
            if(User.IsInRole(AppRoles.Admin))
                return true;

            var myId = await GetMyOrganizationIdAsync();
            return myId.HasValue && myId.Value == id;
        }

        public async Task<IActionResult> Index()
        {
            var query = _context.Carrier.AsQueryable();
            if(!User.IsInRole(AppRoles.Admin))
            {
                var myId = await GetMyOrganizationIdAsync();
                query = query.Where(x => x.Id == myId);
            }

            var carrier = await query
                .OrderBy(c => c.Name)
                .ToListAsync();
            return View(carrier);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,LicensePlate,Phone,Address")] Carrier carrier)
        {
            if(!ModelState.IsValid)
                return View(carrier);

            _context.Carrier.Add(carrier);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var carrier = await _context.Carrier.FindAsync(id);
            if(carrier == null)
                return NotFound();

            if(!await CanAccessAsync(id))
                return NotFound();

            return View(carrier);
        }

        [HttpPost, ActionName("Edit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([Bind("Id,Name,LicensePlate,Phone,Address")] Carrier carrier)
        {
            if(!ModelState.IsValid)
                return View(carrier);

            var existingCarrier = await _context.Carrier.FindAsync(carrier.Id);
            if(existingCarrier == null)
                return NotFound();

            if(!await CanAccessAsync(carrier.Id))
                return NotFound();

            existingCarrier.Name = carrier.Name;
            existingCarrier.Address = carrier.Address;
            existingCarrier.LicensePlate = carrier.LicensePlate;
            existingCarrier.Phone = carrier.Phone;

            _context.Carrier.Update(existingCarrier);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var carrier = await _context.Carrier.FindAsync(id);
            if(carrier == null)
                return NotFound();

            if(!await CanAccessAsync(id))
                return NotFound();

            var linkedUsersCount = await _context.Users.CountAsync(u => u.CarrierId == id);
            var linkedShipmentsCount = await _context.Shipments.CountAsync(s => s.CarrierId == id);

            if(linkedUsersCount > 0 || linkedShipmentsCount > 0)
            {
                var reasons = new List<string>();
                if(linkedUsersCount > 0)
                    reasons.Add($"{linkedUsersCount} user account(s)");
                if(linkedShipmentsCount > 0)
                    reasons.Add($"{linkedShipmentsCount} shipment(s)");

                ViewBag.CannotDelete = true;
                ViewBag.DeleteBlockMessage =
                    $"Cannot delete this carrier because it is linked to {string.Join(" and ", reasons)}. Unlink or remove them first.";
            }
            else
            {
                ViewBag.CannotDelete = false;
            }

            return View(carrier);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var carrier = await _context.Carrier.FindAsync(id);
            if(carrier == null)
                return NotFound();

            if(!await CanAccessAsync(id))
                return NotFound();

            var linkedUsersCount = await _context.Users.CountAsync(u => u.CarrierId == id);
            var linkedShipmentsCount = await _context.Shipments.CountAsync(s => s.CarrierId == id);

            if(linkedUsersCount > 0 || linkedShipmentsCount > 0)
            {
                var reasons = new List<string>();
                if(linkedUsersCount > 0)
                    reasons.Add($"{linkedUsersCount} user account(s)");
                if(linkedShipmentsCount > 0)
                    reasons.Add($"{linkedShipmentsCount} shipment(s)");

                ViewBag.CannotDelete = true;
                ViewBag.DeleteBlockMessage =
                    $"Cannot delete this carrier because it is linked to {string.Join(" and ", reasons)}. Unlink or remove them first.";
                return View(carrier);
            }

            try
            {
                _context.Carrier.Remove(carrier);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch(DbUpdateException)
            {
                ViewBag.CannotDelete = true;
                ViewBag.DeleteBlockMessage =
                    "Cannot delete this carrier because it is referenced by other records in the database.";
                return View(carrier);
            }
        }
    }
}


