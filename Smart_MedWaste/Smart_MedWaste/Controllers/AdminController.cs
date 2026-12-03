using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController(UserManager<ApplicationUser> userManager) : Controller
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;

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
        return View(pendingUsers);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveUser(string id)
    {
        if(string.IsNullOrWhiteSpace(id))
            return RedirectToAction(nameof(PendingUsers));

        var user = await _userManager.FindByIdAsync(id);
        if(user is not null)
        {
            user.IsApproved = true;
            await _userManager.UpdateAsync(user);
            TempData["SuccessMessage"] = $"Approved {user.Email}.";
        }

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