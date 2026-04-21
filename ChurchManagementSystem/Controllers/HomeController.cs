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

        // Constructor handles DB, Logging and SmsService
        public HomeController(ApplicationDbContext context, ILogger<HomeController> logger, ChurchManagementSystem.Services.SmsService smsService)
        {
            _context = context;
            _logger = logger;
            _smsService = smsService;
        }

        public async Task<IActionResult> Index()
        {
            // 1. Count every volunteer in the system
            ViewBag.ActiveVolunteers = await _context.Volunteer.CountAsync();

            // 2. Count events from "now" into the future
            ViewBag.UpcomingEvents = await _context.ChurchEvent
                .Where(e => e.EventDate >= DateTime.Now)
                .CountAsync();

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

            // Normalize phone number similar to registration
            var digitsOnly = new string(phone.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length == 10)
            {
                phone = "+1" + digitsOnly;
            }
            else if (digitsOnly.Length == 11 && digitsOnly.StartsWith("1"))
            {
                phone = "+" + digitsOnly;
            }

            var sent = await _smsService.SendSmsAsync(phone, string.IsNullOrEmpty(message) ? "Test message from ChurchManagementSystem" : message);
            if (sent) TempData["SmsSuccess"] = "Test SMS sent (check your phone).";
            else
            {
                var last = await _context.SmsLog.Where(s => s.PhoneNumber == phone).OrderByDescending(s => s.CreatedAt).FirstOrDefaultAsync();
                TempData["SmsError"] = last?.Message ?? "Test SMS failed; check logs.";
            }

            return RedirectToAction(nameof(Index));
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}