using System.Diagnostics;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ChurchManagementSystem.Data;
using ChurchManagementSystem.Models;

namespace ChurchManagementSystem.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<HomeController> _logger;
        private readonly ChurchManagementSystem.Services.SmsService _smsService;

        public HomeController(ApplicationDbContext context, ILogger<HomeController> logger, ChurchManagementSystem.Services.SmsService smsService)
        {
            _context = context;
            _logger = logger;
            _smsService = smsService;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.ActiveVolunteers = await _context.Volunteer.CountAsync();
            if (User.IsInRole("DepartmentHead"))
            {
                var email = User.Identity?.Name;
                var department = email?.Split('@')[0] switch
                {
                    "ujieres" => "Ujieres",
                    "cocina" => "Cocina",
                    "maestras" => "Maestras",
                    "multimedia" => "Multimedia",
                    "misiones" => "Misiones",
                    _ => ""
                };
                ViewBag.UpcomingEvents = await _context.ChurchEvent
                    .Where(e => e.EventDate >= DateTime.Now && e.Department == department)
                    .CountAsync();
            }
            else
            {
                ViewBag.UpcomingEvents = await _context.ChurchEvent
                    .Where(e => e.EventDate >= DateTime.Now)
                    .CountAsync();
            }

            ViewBag.PendingApprovals = await _context.Assignment
                .Where(a => a.Status == "Pending")
                .CountAsync();

            ViewBag.ConfirmedShifts = await _context.Assignment
                .Where(a => a.Status == "Confirmed")
                .CountAsync();

            // Volunteer of the Month
            var firstOfMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            var votm = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .Where(a => a.Status == "Confirmed" && a.ChurchEvent.EventDate >= firstOfMonth)
                .GroupBy(a => new { a.VolunteerId, a.Volunteer.FirstName, a.Volunteer.LastName })
                .Select(g => new { g.Key.VolunteerId, g.Key.FirstName, g.Key.LastName, Count = g.Count() })
                .OrderByDescending(g => g.Count)
                .FirstOrDefaultAsync();

            ViewBag.VotmName = votm != null ? $"{votm.FirstName} {votm.LastName}" : null;
            ViewBag.VotmShifts = votm?.Count ?? 0;
            ViewBag.VotmId = votm?.VolunteerId;

            // Volunteer Portal
            if (User.Identity.IsAuthenticated && !User.IsInRole("Admin") && !User.IsInRole("DepartmentHead"))
            {
                var phone = User.Identity.Name;
                var volunteer = await _context.Volunteer.FirstOrDefaultAsync(v => v.PhoneNumber == phone);
                if (volunteer != null)
                {
                    ViewBag.PortalVolunteerId = volunteer.Id;
                    ViewBag.PortalVolunteerName = volunteer.FirstName;
                }
            }

            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TestSms(string phone, string message)
        {
            if (string.IsNullOrEmpty(phone))
            {
                TempData["SmsError"] = "Provide a phone number to test SMS.";
                return RedirectToAction(nameof(Index));
            }

            var digitsOnly = new string(phone.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length == 10) phone = "+1" + digitsOnly;
            else if (digitsOnly.Length == 11 && digitsOnly.StartsWith("1")) phone = "+" + digitsOnly;

            try
            {
                await _smsService.SendSmsAsync(phone, string.IsNullOrEmpty(message) ? "Test message from ChurchManagementSystem" : message);
                TempData["SmsSuccess"] = "Test SMS attempt completed. Check your phone or the Debug Output window.";
            }
            catch (Exception ex)
            {
                _logger.LogError("SMS Test Failed: " + ex.Message);
                TempData["SmsError"] = "Error: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult NotFound()
        {
            Response.StatusCode = 404;
            return View("~/Views/Shared/NotFound.cshtml");
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}