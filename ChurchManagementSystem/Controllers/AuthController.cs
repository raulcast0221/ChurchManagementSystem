using System.Threading.Tasks;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using ChurchManagementSystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using ChurchManagementSystem.Data;
using Microsoft.EntityFrameworkCore;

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
        public IActionResult PhoneLogin()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendCode(string phoneNumber)
        {
            if (string.IsNullOrEmpty(phoneNumber)) return View("PhoneLogin");

            // normalize
            var digitsOnly = new string(phoneNumber.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length == 10) digitsOnly = "+1" + digitsOnly;
            else if (digitsOnly.Length == 11 && digitsOnly.StartsWith("1")) digitsOnly = "+" + digitsOnly;

            await _smsService.StartVerificationAsync(digitsOnly);

            ViewData["PhoneNumber"] = digitsOnly;
            return View("Verify");
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Verify(string phoneNumber, string code)
        {
            if (string.IsNullOrEmpty(phoneNumber) || string.IsNullOrEmpty(code))
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    return Json(new { success = false, error = "Please provide the code." });
                }
                ViewData["Error"] = "Please provide the code.";
                ViewData["PhoneNumber"] = phoneNumber;
                return View("Verify");
            }

            var ok = await _smsService.CheckVerificationAsync(phoneNumber, code);
            if (!ok)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                {
                    Response.StatusCode = 400;
                    return Json(new { success = false, error = "Invalid code." });
                }
                ViewData["Error"] = "Invalid code.";
                ViewData["PhoneNumber"] = phoneNumber;
                return View("Verify");
            }

            // find or create Identity user
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.UserName == phoneNumber || u.PhoneNumber == phoneNumber);
            if (user == null)
            {
                user = new IdentityUser { UserName = phoneNumber, PhoneNumber = phoneNumber, PhoneNumberConfirmed = true };
                await _userManager.CreateAsync(user);
                await _userManager.AddToRoleAsync(user, "Volunteer");
            }

            await _signInManager.SignInAsync(user, isPersistent: true);

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success = true, redirect = Url.Action("Index", "Home") });
            }

            return RedirectToAction("Index", "Home");
        }
    }
}
