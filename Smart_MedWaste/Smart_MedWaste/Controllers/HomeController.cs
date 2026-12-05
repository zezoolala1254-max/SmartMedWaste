using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Smart_MedWaste.Models;
using System.Diagnostics;

namespace Smart_MedWaste.Controllers
{
    public class HomeController(UserManager<ApplicationUser> userManager) : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager = userManager;

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if(user is null)
                return Challenge();

            if(await _userManager.IsInRoleAsync(user, AppRoles.Facility) && user.FacilityId is null)
                return RedirectToAction("SelectFacility", "Account");

            if(await _userManager.IsInRoleAsync(user, AppRoles.Carrier) && user.CarrierId is null)
                return RedirectToAction("SelectCarrier", "Account");
            if(await _userManager.IsInRoleAsync(user, AppRoles.Station) && user.StationId is null)
                return RedirectToAction("SelectStation", "Account");
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
