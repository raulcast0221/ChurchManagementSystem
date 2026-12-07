using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ChurchManagementSystem.Data;
using ChurchManagementSystem.Models;
using ChurchManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace ChurchManagementSystem.Controllers
{
    [Authorize]
    public class VolunteersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly SmsService _smsService;
        private readonly UserManager<Microsoft.AspNetCore.Identity.IdentityUser> _userManager;
        private readonly RoleManager<Microsoft.AspNetCore.Identity.IdentityRole> _roleManager;
        private readonly IConfiguration _configuration;

        public VolunteersController(ApplicationDbContext context, SmsService smsService,
            UserManager<Microsoft.AspNetCore.Identity.IdentityUser> userManager,
            RoleManager<Microsoft.AspNetCore.Identity.IdentityRole> roleManager,
            IConfiguration configuration)
        {
            _context = context;
            _smsService = smsService;
            _userManager = userManager;
            _roleManager = roleManager;
            _configuration = configuration;
        }

        [AllowAnonymous]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(Volunteer volunteer)
        {
            if (string.IsNullOrEmpty(volunteer.FirstName) || string.IsNullOrEmpty(volunteer.PhoneNumber))
            {
                ModelState.AddModelError("", "Please fill out all fields.");
                return View(volunteer);
            }

            var digitsOnly = new string(volunteer.PhoneNumber.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length == 10) volunteer.PhoneNumber = "+1" + digitsOnly;
            else if (digitsOnly.Length == 11 && digitsOnly.StartsWith("1")) volunteer.PhoneNumber = "+" + digitsOnly;

            _context.Add(volunteer);
            await _context.SaveChangesAsync();

            try
            {
                var existing = await _userManager.FindByNameAsync(volunteer.PhoneNumber);
                if (existing == null)
                {
                    var newUser = new Microsoft.AspNetCore.Identity.IdentityUser
                    {
                        UserName = volunteer.PhoneNumber,
                        PhoneNumber = volunteer.PhoneNumber,
                        PhoneNumberConfirmed = true
                    };

                    var createResult = await _userManager.CreateAsync(newUser);
                    if (createResult.Succeeded)
                    {
                        if (!await _roleManager.RoleExistsAsync("Volunteer"))
                            await _roleManager.CreateAsync(new Microsoft.AspNetCore.Identity.IdentityRole("Volunteer"));
                        await _userManager.AddToRoleAsync(newUser, "Volunteer");
                    }
                }

                string welcomeMessage = $"Aliento de Vida: ¡Felicidades {volunteer.FirstName}! Te has registrado con éxito.";
                await _smsService.SendSmsAsync(volunteer.PhoneNumber, welcomeMessage);
                TempData["SmsSuccess"] = "SMS de bienvenida enviado correctamente.";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("TWILIO/IDENTITY ERROR: " + ex.Message);
            }

            return RedirectToAction("Index", "Home");
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Analytics()
        {
            var volunteers = await _context.Volunteer
                .Include(v => v.Assignments)
                .ThenInclude(a => a.ChurchEvent)
                .ToListAsync();

            var dashboardData = volunteers.Select(v => new VolunteerEngagementViewModel
            {
                VolunteerId = v.Id,
                FullName = v.FirstName + " " + v.LastName,
                TotalShifts = v.Assignments.Count(),
                ConfirmedShifts = v.Assignments.Count(a => a.Status == "Confirmed"),
                ReliabilityRate = v.Assignments.Any()
                    ? (double)v.Assignments.Count(a => a.Status == "Confirmed") / v.Assignments.Count() * 100
                    : 0,
                LastServed = v.Assignments
                    .Where(a => a.Status == "Confirmed")
                    .OrderByDescending(a => a.ChurchEvent.EventDate)
                    .Select(a => (DateTime?)a.ChurchEvent.EventDate)
                    .FirstOrDefault(),
                HealthStatus = DetermineHealthStatus(v)
            }).ToList();

            return View(dashboardData);
        }

        private string DetermineHealthStatus(Volunteer v)
        {
            var confirmedAssignments = v.Assignments.Where(a => a.Status == "Confirmed").ToList();
            if (!confirmedAssignments.Any()) return "New/Inactive";
            var lastDate = confirmedAssignments.Max(a => a.ChurchEvent.EventDate);
            if (lastDate < DateTime.Now.AddDays(-30)) return "At Risk";
            if (lastDate < DateTime.Now.AddDays(-60)) return "Stale";
            return "Healthy";
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Index()
        {
            return View(await _context.Volunteer.ToListAsync());
        }

        [Authorize(Roles = "Admin,DepartmentHead,Volunteer")]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();
            var volunteer = await _context.Volunteer
                .Include(v => v.Assignments)
                .ThenInclude(a => a.ChurchEvent)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (volunteer == null) return NotFound();
            return View(volunteer);
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,FirstName,LastName,PhoneNumber,SmsOptIn")] Volunteer volunteer)
        {
            if (ModelState.IsValid)
            {
                _context.Add(volunteer);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(volunteer);
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var volunteer = await _context.Volunteer.FindAsync(id);
            if (volunteer == null) return NotFound();
            return View(volunteer);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,FirstName,LastName,PhoneNumber,SmsOptIn")] Volunteer volunteer)
        {
            if (id != volunteer.Id) return NotFound();
            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(volunteer);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!VolunteerExists(volunteer.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(volunteer);
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var volunteer = await _context.Volunteer.FirstOrDefaultAsync(m => m.Id == id);
            if (volunteer == null) return NotFound();
            return View(volunteer);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var volunteer = await _context.Volunteer.FindAsync(id);
            if (volunteer != null) _context.Volunteer.Remove(volunteer);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool VolunteerExists(int id)
        {
            return _context.Volunteer.Any(e => e.Id == id);
        }

        // --- ASSIGN SHIFT FEATURE ---

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> AssignShift(int id)
        {
            var volunteer = await _context.Volunteer.FindAsync(id);
            if (volunteer == null) return NotFound();

            ViewBag.Events = await _context.ChurchEvent
                .Where(e => e.EventDate >= DateTime.Now)
                .OrderBy(e => e.EventDate)
                .ToListAsync();

            return View(volunteer);
        }

        [HttpPost]
        [Authorize(Roles = "Admin,DepartmentHead")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignShift(int VolunteerId, int ChurchEventId, string RoleDescription)
        {
            var volunteer = await _context.Volunteer.FindAsync(VolunteerId);
            var churchEvent = await _context.ChurchEvent.FindAsync(ChurchEventId);

            if (volunteer == null || churchEvent == null) return NotFound();

            var shortCode = Guid.NewGuid().ToString().Substring(0, 8).ToUpper();
            var assignment = new Assignment
            {
                ChurchEventId = ChurchEventId,
                VolunteerId = VolunteerId,
                Status = "Pending",
                RoleDescription = string.IsNullOrEmpty(RoleDescription) ? "General Volunteer" : RoleDescription,
                ShortCode = shortCode
            };

            _context.Assignment.Add(assignment);
            await _context.SaveChangesAsync();

            try
            {
                string message = $"Aliento de Vida: Hola {volunteer.FirstName}! Has sido asignado a {churchEvent.MinistryName} el {churchEvent.EventDate.ToString("MMM dd, h:mm tt")}.\n\nReply 1 to CONFIRM or 2 to DECLINE.";
                await _smsService.SendSmsAsync(volunteer.PhoneNumber, message);
            }
            catch { }

            TempData["SmsSuccess"] = $"✅ {volunteer.FirstName} has been assigned and notified via SMS!";
            return RedirectToAction(nameof(Index));
        }

        // --- BROADCAST SMS FEATURE ---

        [Authorize(Roles = "Admin,DepartmentHead")]
        public IActionResult Broadcast()
        {
            return View();
        }

        [HttpPost]
        [Authorize(Roles = "Admin,DepartmentHead")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Broadcast(string Message, string Group)
        {
            if (string.IsNullOrEmpty(Message))
            {
                TempData["BroadcastError"] = "Please type a message before sending.";
                return View();
            }

            var volunteers = await _context.Volunteer.ToListAsync();

            if (Group == "Confirmed")
            {
                var thisMonth = DateTime.Now.AddDays(-30);
                var confirmedIds = await _context.Assignment
                    .Where(a => a.Status == "Confirmed" && a.ChurchEvent.EventDate >= thisMonth)
                    .Select(a => a.VolunteerId)
                    .Distinct()
                    .ToListAsync();
                volunteers = volunteers.Where(v => confirmedIds.Contains(v.Id)).ToList();
            }
            else if (Group == "Pending")
            {
                var pendingIds = await _context.Assignment
                    .Where(a => a.Status == "Pending")
                    .Select(a => a.VolunteerId)
                    .Distinct()
                    .ToListAsync();
                volunteers = volunteers.Where(v => pendingIds.Contains(v.Id)).ToList();
            }

            int sent = 0;
            int failed = 0;

            foreach (var volunteer in volunteers)
            {
                if (string.IsNullOrEmpty(volunteer.PhoneNumber)) continue;
                try
                {
                    string fullMessage = $"Aliento de Vida: {Message}";
                    await _smsService.SendSmsAsync(volunteer.PhoneNumber, fullMessage);
                    sent++;
                }
                catch
                {
                    failed++;
                }
            }

            TempData["BroadcastSuccess"] = $"✅ Broadcast sent to {sent} volunteer{(sent != 1 ? "s" : "")}!{(failed > 0 ? $" {failed} failed." : "")}";
            return RedirectToAction(nameof(Broadcast));
        }
    }
}