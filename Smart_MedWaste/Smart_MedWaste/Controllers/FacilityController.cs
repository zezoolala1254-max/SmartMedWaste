using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Controllers
{
    [Authorize(Roles = AppRoles.AdminOrFacility)]
    public class FacilityController(ApplicationDbContext context) : Controller
    {
        private readonly ApplicationDbContext _context = context;

        private async Task<int?> GetMyOrganizationIdAsync()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => u.FacilityId)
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
            var query = _context.Facilities.AsQueryable();
            if(!User.IsInRole(AppRoles.Admin))
            {
                var myId = await GetMyOrganizationIdAsync();
                query = query.Where(x => x.Id == myId);
            }

            var facilities = await query
                .OrderBy(c => c.Name)
                .ToListAsync();
            return View(facilities);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Address,LicenseNumber")] Facility facility)
        {
            if(!ModelState.IsValid)
            {
                return View(facility);
            }

            _context.Facilities.Add(facility);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var facility = await _context.Facilities.FindAsync(id);
            if(facility == null)
                return NotFound();

            if(!await CanAccessAsync(id))
                return NotFound();

            return View(facility);
        }

        [HttpPost, ActionName("Edit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([Bind("Id,Name,Address,LicenseNumber")] Facility facility)
        {
            if(!ModelState.IsValid)
                return View(facility);

            var existingFacility = await _context.Facilities.FindAsync(facility.Id);
            if(existingFacility == null)
                return NotFound();

            if(!await CanAccessAsync(facility.Id))
                return NotFound();

            existingFacility.Name = facility.Name;
            existingFacility.Address = facility.Address;
            existingFacility.LicenseNumber = facility.LicenseNumber;

            _context.Facilities.Update(existingFacility);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var facility = await _context.Facilities.FindAsync(id);
            if(facility == null)
                return NotFound();

            if(!await CanAccessAsync(id))
                return NotFound();

            var linkedUsersCount = await _context.Users.CountAsync(u => u.FacilityId == id);
            var linkedShipmentsCount = await _context.Shipments.CountAsync(s => s.FacilityId == id);

            if(linkedUsersCount > 0 || linkedShipmentsCount > 0)
            {
                var reasons = new List<string>();
                if(linkedUsersCount > 0)
                    reasons.Add($"{linkedUsersCount} user account(s)");
                if(linkedShipmentsCount > 0)
                    reasons.Add($"{linkedShipmentsCount} shipment(s)");

                ViewBag.CannotDelete = true;
                ViewBag.DeleteBlockMessage =
                    $"Cannot delete this facility because it is linked to {string.Join(" and ", reasons)}. Unlink or remove them first.";
            }
            else
            {
                ViewBag.CannotDelete = false;
            }

            return View(facility);
        }
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var facility = await _context.Facilities.FindAsync(id);
            if(facility == null)
                return NotFound();

            if(!await CanAccessAsync(id))
                return NotFound();

            var linkedUsersCount = await _context.Users.CountAsync(u => u.FacilityId == id);
            var linkedShipmentsCount = await _context.Shipments.CountAsync(s => s.FacilityId == id);

            if(linkedUsersCount > 0 || linkedShipmentsCount > 0)
            {
                var reasons = new List<string>();
                if(linkedUsersCount > 0)
                    reasons.Add($"{linkedUsersCount} user account(s)");
                if(linkedShipmentsCount > 0)
                    reasons.Add($"{linkedShipmentsCount} shipment(s)");

                ViewBag.CannotDelete = true;
                ViewBag.DeleteBlockMessage =
                    $"This facility cannot be deleted because it is linked to {string.Join(" and ", reasons)}. Please unlink or remove linked records first.";
                return View(facility);
            }

            try
            {
                _context.Facilities.Remove(facility);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch(DbUpdateException)
            {
                ViewBag.CannotDelete = true;
                ViewBag.DeleteBlockMessage =
                    "This facility cannot be deleted because it is referenced by other records in the database.";
                return View(facility);
            }
        }
    }
}

