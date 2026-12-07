using Microsoft.AspNetCore.Authentication;
using ChurchManagementSystem.Data;
using ChurchManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Security.Claims; // Added for Claims support
using System.Threading.Tasks;

namespace ChurchManagementSystem.Controllers
{
    public class AuthController : Controller
    {
        private readonly SmsService _smsService;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ApplicationDbContext _context;

        public AuthController(SmsService smsService, UserManager<IdentityUser> userManager, SignInManager<IdentityUser> signInManager, ApplicationDbContext context)
        {
            _smsService = smsService;
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult PhoneLogin() => View();

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendCode(string phoneNumber)
        {
            if (string.IsNullOrEmpty(phoneNumber))
                return Json(new { success = false, error = "Phone number required." });

            var digitsOnly = new string(phoneNumber.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length == 10) digitsOnly = "+1" + digitsOnly;
            else if (digitsOnly.Length == 11 && digitsOnly.StartsWith("1")) digitsOnly = "+" + digitsOnly;

            try
            {
                await _smsService.StartVerificationAsync(digitsOnly);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SMS Error: {ex.Message}");
            }

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { success = true, phone = digitsOnly });

            ViewData["PhoneNumber"] = digitsOnly;
            return View("Verify");
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Verify(string phoneNumber, string code)
        {
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            try
            {
                if (string.IsNullOrEmpty(phoneNumber) || string.IsNullOrEmpty(code))
                    return Json(new { success = false, error = "Missing data." });

                var ok = await _smsService.CheckVerificationAsync(phoneNumber, code);
                if (!ok)
                    return Json(new { success = false, error = "Invalid code." });

                var user = await _userManager.FindByNameAsync(phoneNumber);
                if (user == null)
                {
                    user = new IdentityUser { UserName = phoneNumber, PhoneNumber = phoneNumber };
                    var createResult = await _userManager.CreateAsync(user);
                    if (!createResult.Succeeded)
                        return Json(new { success = false, error = "Database: Could not create user." });

                    await _userManager.AddToRoleAsync(user, "Volunteer");
                }

                // --- NEW LOGIC: PINNING THE NAME TO THE SESSION ---
                // 1. Fetch the volunteer details from your specific table
                var volunteer = await _context.Volunteer.FirstOrDefaultAsync(v => v.PhoneNumber == phoneNumber);

                // 2. Create the claims principal
                var principal = await _signInManager.CreateUserPrincipalAsync(user);
                var identity = (ClaimsIdentity)principal.Identity;

                // 3. If we found a volunteer name, add it as a "FirstName" claim
                if (volunteer != null && !string.IsNullOrEmpty(volunteer.FirstName))
                {
                    identity.AddClaim(new Claim("FirstName", volunteer.FirstName));
                }
                // 3b. If we found a volunteer record, add VolunteerId claim so views/controllers can use it
                if (volunteer != null)
                {
                    identity.AddClaim(new Claim("VolunteerId", volunteer.Id.ToString()));
                }

                // 4. Sign in with the customized identity
                await _signInManager.Context.SignInAsync(IdentityConstants.ApplicationScheme, principal);
                // -------------------------------------------------

                if (isAjax)
                {
                    return Json(new { success = true, redirect = Url.Action("Index", "Home") });
                }

                return RedirectToAction("Index", "Home");
            }
            catch (Exception ex)
            {
                if (isAjax) return Json(new { success = false, error = "Server Error: " + ex.Message });
                ViewData["Error"] = "Server Error: " + ex.Message;
                return View("Verify");
            }
        }
    }
}