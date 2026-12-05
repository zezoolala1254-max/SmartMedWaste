using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class AdminController(UserManager<ApplicationUser> userManager,
    ApplicationDbContext context) : Controller
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly ApplicationDbContext _context = context;

    [HttpGet]
    public async Task<IActionResult> PendingUsers()
    {
        var pendingUsers = await _userManager.Users
            .Where(u => !u.IsApproved)
            .OrderBy(u => u.Email)
            .ToListAsync();

        var rolesByUserId = new Dictionary<string, string>();
        foreach(var user in pendingUsers)
        {
            var roles = await _userManager.GetRolesAsync(user);
            rolesByUserId[user.Id] = roles.FirstOrDefault() ?? "No Role";
        }

        ViewBag.UserRoles = rolesByUserId;
        ViewBag.Facilities = await _context.Facilities
            .OrderBy(f => f.Name)
            .Select(f => new SelectListItem { Value = f.Id.ToString(), Text = f.Name })
            .ToListAsync();
        ViewBag.Carriers = await _context.Carrier
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Name })
            .ToListAsync();
        ViewBag.Stations = await _context.Stations
            .OrderBy(s => s.Name)
            .Select(s => new SelectListItem { Value = s.Id.ToString(), Text = s.Name })
            .ToListAsync();
        return View(pendingUsers);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveUser(string id, int? organizationId)
    {
        if(string.IsNullOrWhiteSpace(id))
            return RedirectToAction(nameof(PendingUsers));

        var user = await _userManager.FindByIdAsync(id);
        if(user is null)
            return RedirectToAction(nameof(PendingUsers));

        var roles = await _userManager.GetRolesAsync(user);

        if(organizationId is null)
        {
            TempData["ErrorMessage"] = $"Please choose an organization for {user.Email} before approving.";
            return RedirectToAction(nameof(PendingUsers));
        }

        if(roles.Contains(AppRoles.Facility))
        {
            if(!await _context.Facilities.AnyAsync(f => f.Id == organizationId))
            {
                TempData["ErrorMessage"] = "The selected facility does not exist.";
                return RedirectToAction(nameof(PendingUsers));
            }
            user.FacilityId = organizationId;
        }
        else if(roles.Contains(AppRoles.Carrier))
        {
            if(!await _context.Carrier.AnyAsync(c => c.Id == organizationId))
            {
                TempData["ErrorMessage"] = "The selected carrier does not exist.";
                return RedirectToAction(nameof(PendingUsers));
            }
            user.CarrierId = organizationId;
        }
        else if(roles.Contains(AppRoles.Station))
        {
            if(!await _context.Stations.AnyAsync(s => s.Id == organizationId))
            {
                TempData["ErrorMessage"] = "The selected station does not exist.";
                return RedirectToAction(nameof(PendingUsers));
            }
            user.StationId = organizationId;
        }
        else
        {
            TempData["ErrorMessage"] = $"{user.Email} has no Facility, Carrier or Station role.";
            return RedirectToAction(nameof(PendingUsers));
        }

        user.IsApproved = true;
        await _userManager.UpdateAsync(user);
        TempData["SuccessMessage"] = $"Approved {user.Email}.";

        return RedirectToAction(nameof(PendingUsers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectUser(string id)
    {
        if(string.IsNullOrWhiteSpace(id))
            return RedirectToAction(nameof(PendingUsers));

        var user = await _userManager.FindByIdAsync(id);
        if(user is not null)
        {
            await _userManager.DeleteAsync(user);
            TempData["SuccessMessage"] = $"Rejected and removed {user.Email}.";
        }

        return RedirectToAction(nameof(PendingUsers));
    }
}
