using System.Collections.Generic;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Controllers
{
    [Authorize(Roles = AppRoles.AdminOrStation)]
    public class StationController(ApplicationDbContext context) : Controller
    {
        private readonly ApplicationDbContext _context = context;

        private async Task<int?> GetMyOrganizationIdAsync()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => u.StationId)
                .FirstOrDefaultAsync();
        }

        private async Task<bool> CanAccessAsync(int id)
        {
            if(User.IsInRole(AppRoles.Admin))
                return true;

            var myId = await GetMyOrganizationIdAsync();
            return myId.HasValue && myId.Value == id;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var query = _context.Stations.AsQueryable();
            if(!User.IsInRole(AppRoles.Admin))
            {
                var myId = await GetMyOrganizationIdAsync();
                query = query.Where(x => x.Id == myId);
            }

            var result = await query.OrderBy(c => c.Name).ToListAsync();
            return View(result);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Address,Capacity")] Station station)
        {
            if(ModelState.IsValid)
            {
                _context.Stations.Add(station);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(station);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var result = await _context.Stations.FindAsync(id);
            if(result == null)
                return NotFound();

            if(!await CanAccessAsync(id))
                return NotFound();
            return View(result);
        }

        [HttpPost, ActionName("Edit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit([Bind("Id,Name,Address,Capacity")] Station station)
        {
            if(!ModelState.IsValid)
                return View(station);

            var result = await _context.Stations.FindAsync(station.Id);
            if(result is null)
                return NotFound();

            if(!await CanAccessAsync(station.Id))
                return NotFound();

            result.Name = station.Name;
            result.Address = station.Address;
            result.Capacity = station.Capacity;

            _context.Stations.Update(result);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _context.Stations.FindAsync(id);
            if(result == null)
                return NotFound();

            if(!await CanAccessAsync(id))
                return NotFound();

            var linkedUsersCount = await _context.Users.CountAsync(u => u.StationId == id);
            var linkedShipmentsCount = await _context.Shipments.CountAsync(s => s.StationId == id);

            if(linkedUsersCount > 0 || linkedShipmentsCount > 0)
            {
                var reasons = new List<string>();
                if(linkedUsersCount > 0)
                    reasons.Add($"{linkedUsersCount} user account(s)");
                if(linkedShipmentsCount > 0)
                    reasons.Add($"{linkedShipmentsCount} shipment(s)");

                ViewBag.CannotDelete = true;
                ViewBag.DeleteBlockMessage =
                    $"Cannot delete this station because it is linked to {string.Join(" and ", reasons)}. Unlink or remove them first.";
            }
            else
            {
                ViewBag.CannotDelete = false;
            }

            return View(result);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var result = await _context.Stations.FindAsync(id);
            if(result == null)
                return NotFound();

            if(!await CanAccessAsync(id))
                return NotFound();

            var linkedUsersCount = await _context.Users.CountAsync(u => u.StationId == id);
            var linkedShipmentsCount = await _context.Shipments.CountAsync(s => s.StationId == id);

            if(linkedUsersCount > 0 || linkedShipmentsCount > 0)
            {
                var reasons = new List<string>();
                if(linkedUsersCount > 0)
                    reasons.Add($"{linkedUsersCount} user account(s)");
                if(linkedShipmentsCount > 0)
                    reasons.Add($"{linkedShipmentsCount} shipment(s)");

                ViewBag.CannotDelete = true;
                ViewBag.DeleteBlockMessage =
                    $"Cannot delete this station because it is linked to {string.Join(" and ", reasons)}. Unlink or remove them first.";
                return View(result);
            }

            try
            {
                _context.Stations.Remove(result);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            catch(DbUpdateException)
            {
                ViewBag.CannotDelete = true;
                ViewBag.DeleteBlockMessage =
                    "Cannot delete this station because it is referenced by other records in the database.";
                return View(result);
            }
        }
    }
}

