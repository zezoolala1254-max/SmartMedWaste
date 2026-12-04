using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Controllers;

public class AccountController(SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext context) : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly ApplicationDbContext _context = context;
    private static readonly List<string> AllowedRegistrationRoles =
    [
        "Facility",
        "Carrier",
        "Station"
    ];
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string email, string password, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if(string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ModelState.AddModelError(string.Empty, "Please enter a valid email & password!");
            return View();
        }

        var user = await _signInManager.UserManager.FindByEmailAsync(email);
        if(user is null)
        {
            ModelState.AddModelError(string.Empty, "Invalid login attempt.");
            return View();
        }

        if(!user.IsApproved)
        {
            ModelState.AddModelError(string.Empty, "Your account is pending Admin approval.");
            return View();
        }

        var result = await _signInManager.PasswordSignInAsync(user, password, isPersistent: false, lockoutOnFailure: false);

        if(result.Succeeded)
        {
            if(!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);

            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(string.Empty, "Invalid login attempt.");
        return View();
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Login", "Account");
    }
    [HttpGet]
    public IActionResult Register()
    {
        ViewBag.Roles = AllowedRegistrationRoles;
        return View();
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(string email, string password, string confirmPassword, string role)
    {
        ViewBag.Roles = AllowedRegistrationRoles;

        if(string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(confirmPassword))
        {
            ModelState.AddModelError(string.Empty, "Please enter a valid email & password!");
            return View();
        }

        if(password != confirmPassword)
        {
            ModelState.AddModelError(string.Empty, "Passwords do not match.");
            return View();
        }

        if(string.IsNullOrWhiteSpace(role) || !AllowedRegistrationRoles.Contains(role))
        {
            ModelState.AddModelError(string.Empty, "Please select a valid role.");
            return View();
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            IsApproved = false
        };

        var result = await _signInManager.UserManager.CreateAsync(user, password);
        if(result.Succeeded)
        {
            await _signInManager.UserManager.AddToRoleAsync(user, role);
            TempData["SuccessMessage"] = "Account created successfully. Please wait for Admin approval before logging in.";
            return RedirectToAction("Login", "Account");
        }

        foreach(var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View();
    }
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> SelectFacility()
    {
        var user = await _signInManager.UserManager.GetUserAsync(User);
        if(user is null)
            return Challenge();

        // The Admin assigns the organization when approving the user.
        if(user.FacilityId is not null)
            return RedirectToAction("Index", "Home");

        var facilities = await _context.Facilities
            .Select(f => new SelectListItem
            {
                Value = f.Id.ToString(),
                Text = f.Name
            })
            .ToListAsync();

        var vm = new SelectFacilityViewModel
        {
            SelectedFacilityId = user.FacilityId ?? 0,
            Facilities = facilities
        };

        return View(vm);
    }
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SelectFacility(SelectFacilityViewModel model)
    {
        var user = await _signInManager.UserManager.GetUserAsync(User);
        if(user is null)
            return Challenge();

        // The Admin assigns the organization when approving the user.
        if(user.FacilityId is not null)
            return RedirectToAction("Index", "Home");

        if(model.SelectedFacilityId == 0)
        {
            ModelState.AddModelError(nameof(model.SelectedFacilityId), "Please select a facility.");
        }

        if(!ModelState.IsValid)
        {
            model.Facilities = await _context.Facilities
                .Select(f => new SelectListItem
                {
                    Value = f.Id.ToString(),
                    Text = f.Name
                })
                .ToListAsync();

            return View(model);
        }

        user.FacilityId = model.SelectedFacilityId;
        var result = await _signInManager.UserManager.UpdateAsync(user);

        if(!result.Succeeded)
        {
            foreach(var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);

            model.Facilities = await _context.Facilities
                .Select(f => new SelectListItem
                {
                    Value = f.Id.ToString(),
                    Text = f.Name
                })
                .ToListAsync();

            return View(model);
        }

        return RedirectToAction("Index", "Home");
    }
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> SelectCarrier()
    {
        var user = await _signInManager.UserManager.GetUserAsync(User);
        if(user is null)
            return Challenge();

        // The Admin assigns the organization when approving the user.
        if(user.CarrierId is not null)
            return RedirectToAction("Index", "Home");

        var carriers = await _context.Carrier
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.Name
            })
            .ToListAsync();

        var vm = new SelectCarrierViewModel
        {
            SelectedCarrierId = (int) (user.CarrierId ?? 0),
            Carriers = carriers
        };

        return View(vm);
    }
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SelectCarrier(SelectCarrierViewModel model)
    {
        var user = await _signInManager.UserManager.GetUserAsync(User);
        if(user is null)
            return Challenge();

        // The Admin assigns the organization when approving the user.
        if(user.CarrierId is not null)
            return RedirectToAction("Index", "Home");

        if(model.SelectedCarrierId == 0)
        {
            ModelState.AddModelError(nameof(model.SelectedCarrierId), "Please select a carrier.");
        }

        if(!ModelState.IsValid)
        {
            model.Carriers = await _context.Carrier
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToListAsync();

            return View(model);
        }

        user.CarrierId = model.SelectedCarrierId;
        var result = await _signInManager.UserManager.UpdateAsync(user);

        if(!result.Succeeded)
        {
            foreach(var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);

            model.Carriers = await _context.Carrier
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToListAsync();

            return View(model);
        }

        return RedirectToAction("Index", "Home");
    }
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> SelectStation()
    {
        var user = await _signInManager.UserManager.GetUserAsync(User);
        if(user is null)
            return Challenge();

        // The Admin assigns the organization when approving the user.
        if(user.StationId is not null)
            return RedirectToAction("Index", "Home");
        var stations = await _context.Stations
            .Select(s => new SelectListItem
            {
                Value = s.Id.ToString(),
                Text = s.Name
            })
            .ToListAsync();
        var vm = new SelectStationViewModel
        {
            SelectedStationId = (int) (user.StationId ?? 0),
            Stations = stations
        };
        return View(vm);
    }
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SelectStation(SelectStationViewModel model)
    {
        var user = await _signInManager.UserManager.GetUserAsync(User);
        if(user is null)
            return Challenge();

        // The Admin assigns the organization when approving the user.
        if(user.StationId is not null)
            return RedirectToAction("Index", "Home");
        if(model.SelectedStationId == 0)
        {
            ModelState.AddModelError(nameof(model.SelectedStationId), "Please select a station.");
        }
        if(!ModelState.IsValid)
        {
            model.Stations = await _context.Stations
                .Select(s => new SelectListItem
                {
                    Value = s.Id.ToString(),
                    Text = s.Name
                })
                .ToListAsync();
            return View(model);
        }
        user.StationId = model.SelectedStationId;
        var result = await _signInManager.UserManager.UpdateAsync(user);
        if(!result.Succeeded)
        {
            foreach(var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            model.Stations = await _context.Stations
                .Select(s => new SelectListItem
                {
                    Value = s.Id.ToString(),
                    Text = s.Name
                })
                .ToListAsync();
            return View(model);
        }
        return RedirectToAction("Index", "Home");
    }
}
