using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ChurchManagementSystem.Data;
using ChurchManagementSystem.Models;
using ChurchManagementSystem.Services; // Needed for SmsService
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace ChurchManagementSystem.Controllers
{
    [Authorize] 
    public class VolunteersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly SmsService _smsService; // Added service
        private readonly UserManager<Microsoft.AspNetCore.Identity.IdentityUser> _userManager;
        private readonly RoleManager<Microsoft.AspNetCore.Identity.IdentityRole> _roleManager;

        // Updated Constructor to include SmsService
        public VolunteersController(ApplicationDbContext context, SmsService smsService,
            UserManager<Microsoft.AspNetCore.Identity.IdentityUser> userManager,
            RoleManager<Microsoft.AspNetCore.Identity.IdentityRole> roleManager)
        {
            _context = context;
            _smsService = smsService;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        // --- NEW PUBLIC REGISTRATION METHODS ---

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
            // 1. Validation check
            if (string.IsNullOrEmpty(volunteer.FirstName) || string.IsNullOrEmpty(volunteer.PhoneNumber))
            {
                ModelState.AddModelError("", "Please fill out all fields.");
                return View(volunteer);
            }

            // 2. CLEAN THE PHONE NUMBER BEFORE SAVING
            // This ensures "(785) 555-1234" becomes "+17855551234"
            var digitsOnly = new string(volunteer.PhoneNumber.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length == 10)
            {
                volunteer.PhoneNumber = "+1" + digitsOnly;
            }
            else if (digitsOnly.Length == 11 && digitsOnly.StartsWith("1"))
            {
                volunteer.PhoneNumber = "+" + digitsOnly;
            }

            // 3. Save to Database (with normalized phone)
            _context.Add(volunteer);
            await _context.SaveChangesAsync();

            // Create an Identity user for this volunteer (username = phone) so they can sign in via OTP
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
                        // Ensure Volunteer role exists and assign
                        if (!await _roleManager.RoleExistsAsync("Volunteer"))
                        {
                            await _roleManager.CreateAsync(new Microsoft.AspNetCore.Identity.IdentityRole("Volunteer"));
                        }
                        await _userManager.AddToRoleAsync(newUser, "Volunteer");
                    }
                }

                // Send welcome SMS
                string welcomeMessage = $"Aliento de Vida: ¡Felicidades {volunteer.FirstName}! Te has registrado con éxito.";
                var smsSent = await _smsService.SendSmsAsync(volunteer.PhoneNumber, welcomeMessage);
                if (!smsSent)
                {
                    // Try to grab the last SmsLog entry for this phone to show the error
                    var last = await _context.SmsLog
                        .Where(s => s.PhoneNumber == volunteer.PhoneNumber)
                        .OrderByDescending(s => s.CreatedAt)
                        .FirstOrDefaultAsync();

                    var errMsg = last?.Message ?? "No se pudo enviar el SMS de bienvenida. Revise la configuración de Twilio y los registros.";
                    TempData["SmsError"] = errMsg;
                }
                else
                {
                    TempData["SmsSuccess"] = "SMS de bienvenida enviado correctamente.";
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("TWILIO/IDENTITY ERROR: " + ex.Message);
            }

            return RedirectToAction("Index", "Home");
        }

        // --- EXISTING ADMIN METHODS ---

        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            return View(await _context.Volunteer.ToListAsync());
        }

        [Authorize(Roles = "Admin,DepartmentHead,Volunteer")]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var volunteer = await _context.Volunteer
                .FirstOrDefaultAsync(m => m.Id == id);

            if (volunteer == null) return NotFound();

            return View(volunteer);
        }

        public IActionResult Create()
        {
            return View();
        }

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

            var volunteer = await _context.Volunteer
                .FirstOrDefaultAsync(m => m.Id == id);

            if (volunteer == null) return NotFound();

            return View(volunteer);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var volunteer = await _context.Volunteer.FindAsync(id);
            if (volunteer != null)
            {
                _context.Volunteer.Remove(volunteer);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool VolunteerExists(int id)
        {
            return _context.Volunteer.Any(e => e.Id == id);
        }
    }
}
