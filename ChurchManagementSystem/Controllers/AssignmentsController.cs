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
using System.Security.Claims;
using Microsoft.Extensions.Configuration;

namespace ChurchManagementSystem.Controllers
{
    public class AssignmentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly SmsService _smsService;
        private readonly IConfiguration _config;

        public AssignmentsController(ApplicationDbContext context, SmsService smsService, IConfiguration config)
        {
            _context = context;
            _smsService = smsService;
            _config = config;
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int ChurchEventId, int? VolunteerId)
        {
            int vId = 0;

            if (VolunteerId.HasValue && VolunteerId.Value != 0)
            {
                vId = VolunteerId.Value;
            }
            else
            {
                var claimVal = User.FindFirst("VolunteerId")?.Value;
                if (!string.IsNullOrEmpty(claimVal) && int.TryParse(claimVal, out var parsed)) vId = parsed;

                if (vId == 0)
                {
                    var phone = User.Identity?.Name;
                    if (!string.IsNullOrEmpty(phone))
                    {
                        var volunteerByPhone = await _context.Volunteer.FirstOrDefaultAsync(v => v.PhoneNumber == phone);
                        if (volunteerByPhone != null) vId = volunteerByPhone.Id;
                    }
                }
            }

            if (vId == 0)
                return RedirectToAction("AvailableShifts", "ChurchEvents");

            // ✅ DUPLICATE CHECK
            var alreadySignedUp = await _context.Assignment
                .AnyAsync(a => a.VolunteerId == vId && a.ChurchEventId == ChurchEventId
                            && a.Status != "Declined");

            if (alreadySignedUp)
            {
                TempData["ShiftError"] = "⚠️ You have already signed up for this shift!";
                return RedirectToAction("AvailableShifts", "ChurchEvents");
            }

            // ✅ CAPACITY CHECK
            var churchEventForCheck = await _context.ChurchEvent
                .Include(e => e.Assignments)
                .FirstOrDefaultAsync(e => e.Id == ChurchEventId);

            if (churchEventForCheck?.MaxVolunteers.HasValue == true)
            {
                var confirmedCount = churchEventForCheck.Assignments
                    .Count(a => a.Status != "Declined");

                if (confirmedCount >= churchEventForCheck.MaxVolunteers.Value)
                {
                    TempData["ShiftError"] = "⚠️ Sorry, this shift is already full!";
                    return RedirectToAction("AvailableShifts", "ChurchEvents");
                }
            }

            var volunteerNote = Request.Form["VolunteerNote"].ToString();

            var assignment = new Assignment
            {
                ChurchEventId = ChurchEventId,
                VolunteerId = vId,
                Status = "Pending",
                RoleDescription = "General Volunteer",
                ShortCode = Guid.NewGuid().ToString().Substring(0, 8).ToUpper(),
                VolunteerNote = string.IsNullOrWhiteSpace(volunteerNote) ? null : volunteerNote
            };

            _context.Assignment.Add(assignment);
            await _context.SaveChangesAsync();

            try
            {
                var volunteer = await _context.Volunteer.FindAsync(vId);
                var churchEvent = await _context.ChurchEvent.FindAsync(ChurchEventId);

                if (volunteer != null && !string.IsNullOrEmpty(volunteer.PhoneNumber) && churchEvent != null)
                {
                    // Admin creating assignment gets confirm/deny SMS
                    // Volunteer signing up themselves gets pending notification
                    if (User.IsInRole("Admin") || User.IsInRole("DepartmentHead"))
                    {
                        string message = $"Aliento de Vida: Hola {volunteer.FirstName}! Has sido asignado a {churchEvent.MinistryName} el {churchEvent.EventDate.ToString("MMM dd, h:mm tt")}.\n\nReply 1 to CONFIRM or 2 to DECLINE.";
                        await _smsService.SendSmsAsync(volunteer.PhoneNumber, message);
                    }
                    else
                    {
                        string message = $"Aliento de Vida: {volunteer.FirstName}, tu solicitud para {churchEvent.MinistryName} está PENDIENTE. Te avisaremos cuando sea aprobada.";
                        await _smsService.SendSmsAsync(volunteer.PhoneNumber, message);
                    }
                }

                var adminPhones = _config["Twilio:AdminPhoneNumbers"];
                if (!string.IsNullOrEmpty(adminPhones) && churchEvent != null && volunteer != null)
                {
                    var phones = adminPhones.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    var adminMsg = $"Nueva solicitud: {volunteer.FirstName} para {churchEvent.MinistryName}.";
                    foreach (var phone in phones)
                        await _smsService.SendSmsAsync(phone.Trim(), adminMsg);
                }
            }
            catch { }

            TempData["ShiftSuccess"] = "✅ Assignment created successfully!";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Index()
        {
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
                return View(await _context.Assignment
                    .Include(a => a.ChurchEvent)
                    .Include(a => a.Volunteer)
                    .Where(a => a.ChurchEvent.Department == department)
                    .ToListAsync());
            }
            return View(await _context.Assignment.Include(a => a.ChurchEvent).Include(a => a.Volunteer).ToListAsync());
        }

        [HttpPost]
        [Authorize(Roles = "Admin,DepartmentHead")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmAssignment(int id)
        {
            var assignment = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (assignment != null)
            {
                assignment.Status = "Confirmed";
                _context.Assignment.Update(assignment);
                await _context.SaveChangesAsync();
                string timeStr = assignment.ChurchEvent.EventDate.ToString("h:mm tt");
                try
                {
                    await _smsService.SendSmsAsync(assignment.Volunteer.PhoneNumber, $"Confirmado: Turno aprobado para {assignment.ChurchEvent.MinistryName} a las {timeStr}.");
                }
                catch { }
            }
            return RedirectToAction(nameof(Index));
        }

        // ✅ DENY ASSIGNMENT — was missing!
        [HttpPost]
        [Authorize(Roles = "Admin,DepartmentHead")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DenyAssignment(int id)
        {
            var assignment = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (assignment != null)
            {
                assignment.Status = "Declined";
                _context.Assignment.Update(assignment);
                await _context.SaveChangesAsync();
                try
                {
                    await _smsService.SendSmsAsync(assignment.Volunteer.PhoneNumber, $"Aliento de Vida: {assignment.Volunteer.FirstName}, lamentablemente tu turno para {assignment.ChurchEvent.MinistryName} ha sido RECHAZADO.");
                }
                catch { }
            }
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var assignment = await _context.Assignment.FindAsync(id);
            if (assignment == null) return NotFound();

            ViewBag.ChurchEventId = new SelectList(_context.ChurchEvent, "Id", "MinistryName", assignment.ChurchEventId);
            ViewBag.VolunteerId = new SelectList(_context.Volunteer, "Id", "FirstName", assignment.VolunteerId);
            return View(assignment);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Edit(int id, IFormCollection form)
        {
            var existing = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (existing == null) return NotFound();

            var previousStatus = existing.Status;

            existing.ChurchEventId = int.Parse(form["ChurchEventId"]);
            existing.VolunteerId = int.Parse(form["VolunteerId"]);
            existing.RoleDescription = form["RoleDescription"];
            existing.Status = form["Status"];

            _context.Update(existing);
            await _context.SaveChangesAsync();

            try
            {
                if (existing.Volunteer != null && !string.IsNullOrEmpty(existing.Volunteer.PhoneNumber) && previousStatus != existing.Status)
                {
                    string message = existing.Status switch
                    {
                        "Confirmed" => $"Aliento de Vida: {existing.Volunteer.FirstName}, tu turno para {existing.ChurchEvent.MinistryName} ha sido CONFIRMADO. ¡Gracias!",
                        "Declined" => $"Aliento de Vida: {existing.Volunteer.FirstName}, lamentablemente tu turno para {existing.ChurchEvent.MinistryName} ha sido RECHAZADO.",
                        _ => $"Aliento de Vida: {existing.Volunteer.FirstName}, tu turno para {existing.ChurchEvent.MinistryName} ha sido actualizado a {existing.Status}."
                    };
                    await _smsService.SendSmsAsync(existing.Volunteer.PhoneNumber, message);
                }
            }
            catch { }

            TempData["ShiftSuccess"] = "✅ Assignment updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var assignment = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (assignment == null) return NotFound();

            return View(assignment);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var assignment = await _context.Assignment.FindAsync(id);
            if (assignment != null)
            {
                _context.Assignment.Remove(assignment);
                await _context.SaveChangesAsync();
            }

            TempData["ShiftSuccess"] = "✅ Assignment successfully removed.";
            return RedirectToAction(nameof(Index));
        }

        // --- QR CODE CHECK-IN ---

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> QrCode(int id)
        {
            var assignment = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (assignment == null) return NotFound();

            var checkInUrl = Url.Action("CheckIn", "Assignments", new { code = assignment.ShortCode }, Request.Scheme);

            using var qrGenerator = new QRCoder.QRCodeGenerator();
            using var qrData = qrGenerator.CreateQrCode(checkInUrl, QRCoder.QRCodeGenerator.ECCLevel.Q);
            using var qrCode = new QRCoder.PngByteQRCode(qrData);
            var qrBytes = qrCode.GetGraphic(10);

            ViewBag.QrImageBase64 = Convert.ToBase64String(qrBytes);
            ViewBag.CheckInUrl = checkInUrl;

            return View(assignment);
        }

        [AllowAnonymous]
        public async Task<IActionResult> CheckIn(string code)
        {
            var assignment = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .FirstOrDefaultAsync(a => a.ShortCode == code);

            if (assignment == null) return NotFound();

            if (assignment.CheckedIn)
            {
                ViewBag.AlreadyCheckedIn = true;
                return View(assignment);
            }

            assignment.CheckedIn = true;
            assignment.CheckedInAt = DateTime.Now;
            _context.Update(assignment);
            await _context.SaveChangesAsync();

            try
            {
                var adminPhones = _config["Twilio:AdminPhoneNumbers"];
                if (!string.IsNullOrEmpty(adminPhones))
                {
                    foreach (var phone in adminPhones.Split(',', StringSplitOptions.RemoveEmptyEntries))
                        await _smsService.SendSmsAsync(phone.Trim(), $"✅ {assignment.Volunteer.FirstName} has checked in for {assignment.ChurchEvent.MinistryName}!");
                }
            }
            catch { }

            return View(assignment);
        }

        // --- CHECK-IN DASHBOARD ---

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> CheckInDashboard()
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);

            var todayAssignments = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .Where(a => a.ChurchEvent.EventDate >= today && a.ChurchEvent.EventDate < tomorrow
                         && a.Status == "Confirmed")
                .OrderBy(a => a.ChurchEvent.EventDate)
                .ToListAsync();

            return View(todayAssignments);
        }
    }
}