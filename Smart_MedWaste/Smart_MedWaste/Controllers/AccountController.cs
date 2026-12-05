using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;
using Smart_MedWaste.Services;

namespace Smart_MedWaste.Controllers;

public class AccountController(SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext context,
    IQrLoginService qrLogin) : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly ApplicationDbContext _context = context;
    private readonly IQrLoginService _qrLogin = qrLogin;
    // The roles a visitor may ask for at registration. Admin is never self-assigned.
    private static readonly List<string> AllowedRegistrationRoles =
    [
        AppRoles.Facility,
        AppRoles.Carrier,
        AppRoles.Station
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
    #region QR Login

    // Called by the login page (PC browser). Creates a one-time code and returns the QR image.
    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public IActionResult QrStart()
    {
        var session = _qrLogin.Create();
        var approveUrl = Url.Action("QrApprove", "Account", new { id = session.Id }, Request.Scheme)!;

        using var qrGenerator = new QRCoder.QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(approveUrl, QRCoder.QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new QRCoder.PngByteQRCode(qrCodeData);
        var png = Convert.ToBase64String(qrCode.GetGraphic(pixelsPerModule: 6));

        return Json(new { id = session.Id, secret = session.Secret, qr = png });
    }

    // The login page asks every few seconds: pending, approved or expired.
    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public IActionResult QrStatus(string id, string secret)
    {
        var status = _qrLogin.GetStatus(id, secret);
        return Json(new { status = status.ToString().ToLowerInvariant() });
    }

    // Phone: shows the confirm page. A user who is not signed in is sent to Login first.
    [HttpGet]
    [Authorize]
    public IActionResult QrApprove(string id)
    {
        ViewBag.QrId = id;
        return View();
    }

    // Phone: the signed-in user confirms that the PC may sign in as them.
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QrApprove(string id, bool confirm = true)
    {
        ViewBag.QrId = id;
        var user = await _signInManager.UserManager.GetUserAsync(User);
        if(user == null || !user.IsApproved)
            return Challenge();

        ViewBag.Done = true;
        ViewBag.Success = _qrLogin.Approve(id, user.Id);
        return View();
    }

    // PC: once approved, the login page posts here to finish signing in.
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QrComplete(string id, string secret)
    {
        var userId = _qrLogin.Consume(id, secret);
        var user = userId == null ? null : await _signInManager.UserManager.FindByIdAsync(userId);
        if(user == null || !user.IsApproved)
        {
            return RedirectToAction("Login", "Account");
        }

        await _signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToAction("Index", "Home");
    }

    #endregion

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

