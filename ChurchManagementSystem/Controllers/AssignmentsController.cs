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

namespace ChurchManagementSystem.Controllers
{
    public class AssignmentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly SmsService _smsService;

        public AssignmentsController(ApplicationDbContext context, SmsService smsService)
        {
            _context = context;
            _smsService = smsService;
        }

        // --- STEP 2: PHONE-BASED SIGN UP (SET TO PENDING) ---
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public async Task<IActionResult> ClaimShift(int eventId, string phoneNumber)
        {
            if (string.IsNullOrEmpty(phoneNumber))
            {
                return RedirectToAction("Details", "ChurchEvents", new { id = eventId, error = "PhoneRequired" });
            }

            // Clean input to match DB format
            string cleanPhone = new string(phoneNumber.Where(char.IsDigit).ToArray());
            if (cleanPhone.Length == 10) cleanPhone = "+1" + cleanPhone;

            var volunteer = await _context.Volunteer
                .FirstOrDefaultAsync(v => v.PhoneNumber.Contains(cleanPhone) || cleanPhone.Contains(v.PhoneNumber));

            if (volunteer == null)
            {
                return RedirectToAction("Details", "ChurchEvents", new { id = eventId, error = "NotFound" });
            }

            var assignment = new Assignment
            {
                ChurchEventId = eventId,
                VolunteerId = volunteer.Id,
                RoleDescription = "Self-Assigned (Phone)",
                Status = "Pending"
            };

            _context.Add(assignment);
            await _context.SaveChangesAsync();

            var churchEvent = await _context.ChurchEvent.FindAsync(eventId);
            if (churchEvent != null)
            {
                string timeStr = churchEvent.EventDate.ToString("h:mm tt");
                string dateStr = churchEvent.EventDate.ToString("MMM dd");
                string message = $"Aliento de Vida: Gracias {volunteer.FirstName}, tu solicitud para {churchEvent.MinistryName} el {dateStr} a las {timeStr} está PENDIENTE. Recibirás un texto en cuanto el líder confirme.";

                await _smsService.SendSmsAsync(volunteer.PhoneNumber, message);
            }

            return RedirectToAction("Index", "Home", new { signupSuccess = true });
        }

        // --- DEPARTMENT HEAD CONFIRMATION ---
        [HttpPost]
        [Authorize(Roles = "Admin,DepartmentHead")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmAssignment(int id)
        {
            var assignment = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (assignment == null) return NotFound();

            assignment.Status = "Confirmed";
            _context.Update(assignment);
            await _context.SaveChangesAsync();

            if (assignment.Volunteer != null && !string.IsNullOrEmpty(assignment.Volunteer.PhoneNumber))
            {
                string timeStr = assignment.ChurchEvent.EventDate.ToString("h:mm tt");
                string message = $"Confirmado: {assignment.Volunteer.FirstName}, tu turno para {assignment.ChurchEvent.MinistryName} a las {timeStr} ha sido aprobado.";

                await _smsService.SendSmsAsync(assignment.Volunteer.PhoneNumber, message);
            }

            return RedirectToAction(nameof(Index));
        }

        // --- STANDARD METHODS ---

        public async Task<IActionResult> Index()
        {
            var applicationDbContext = _context.Assignment.Include(a => a.ChurchEvent).Include(a => a.Volunteer);
            return View(await applicationDbContext.ToListAsync());
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var assignment = await _context.Assignment
                .Include(a => a.ChurchEvent)
                .Include(a => a.Volunteer)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (assignment == null) return NotFound();

            return View(assignment);
        }

        public IActionResult Create()
        {
            // Provide richer display text for selects (full name + phone for volunteers, ministry + date for events)
            ViewData["ChurchEventId"] = _context.ChurchEvent
                .Select(e => new SelectListItem
                {
                    Value = e.Id.ToString(),
                    Text = e.MinistryName + " - " + e.EventDate.ToString("MMM dd h:mm tt")
                }).ToList();

            ViewData["VolunteerId"] = _context.Volunteer
                .Select(v => new SelectListItem
                {
                    Value = v.Id.ToString(),
                    Text = (v.FirstName + " " + (v.LastName ?? "")).Trim() + (string.IsNullOrEmpty(v.PhoneNumber) ? "" : " (" + v.PhoneNumber + ")")
                }).ToList();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,ChurchEventId,VolunteerId,RoleDescription, Status")] Assignment assignment)
        {
            if (ModelState.IsValid)
            {
                // When an admin assigns a shift, set the assignment to Pending and ask the volunteer to confirm via SMS.
                assignment.Status = "Pending";
                _context.Add(assignment);
                await _context.SaveChangesAsync();

                var volunteer = await _context.Volunteer.FindAsync(assignment.VolunteerId);
                var churchEvent = await _context.ChurchEvent.FindAsync(assignment.ChurchEventId);

                if (volunteer != null && !string.IsNullOrEmpty(volunteer.PhoneNumber) && churchEvent != null)
                {
                    string timeStr = churchEvent.EventDate.ToString("h:mm tt");
                    string dateStr = churchEvent.EventDate.ToString("MMM dd");
                    // Generate a short 4-digit code for this assignment and save it
                    // Generate a collision-resistant shortcode. Try up to 5 times if collision occurs.
                    var rnd = new Random();
                    string code = null;
                    for (int attempt = 0; attempt < 5; attempt++)
                    {
                        code = rnd.Next(1000, 9999).ToString();
                        var exists = await _context.Assignment.AnyAsync(a => a.ShortCode == code && a.Status == "Pending");
                        if (!exists) break;
                        code = null;
                    }
                    assignment.ShortCode = code ?? Guid.NewGuid().ToString().Substring(0, 6).ToUpper();
                    _context.Update(assignment);
                    await _context.SaveChangesAsync();

                    // Ask volunteer to confirm or deny. They will reply WITH code: e.g. YES 1234 or NO 1234
                    string message = $"Aliento de Vida: Hola {volunteer.FirstName}, te han propuesto para {churchEvent.MinistryName} el {dateStr} a las {timeStr}. Responde YES {assignment.ShortCode} para confirmar o NO {assignment.ShortCode} para rechazar.";
                    await _smsService.SendSmsAsync(volunteer.PhoneNumber, message);
                }

                return RedirectToAction(nameof(Index));
            }
            ViewData["ChurchEventId"] = new SelectList(_context.ChurchEvent, "Id", "MinistryName", assignment.ChurchEventId);
            ViewData["ChurchEventId"] = _context.ChurchEvent
                .Select(e => new SelectListItem { Value = e.Id.ToString(), Text = e.MinistryName + " - " + e.EventDate.ToString("MMM dd h:mm tt") }).ToList();
            ViewData["VolunteerId"] = _context.Volunteer
                .Select(v => new SelectListItem
                {
                    Value = v.Id.ToString(),
                    Text = (v.FirstName + " " + (v.LastName ?? "")).Trim() + (string.IsNullOrEmpty(v.PhoneNumber) ? "" : " (" + v.PhoneNumber + ")")
                }).ToList();
            return View(assignment);
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var assignment = await _context.Assignment.FindAsync(id);
            if (assignment == null) return NotFound();

            ViewData["ChurchEventId"] = _context.ChurchEvent
                .Select(e => new SelectListItem { Value = e.Id.ToString(), Text = e.MinistryName + " - " + e.EventDate.ToString("MMM dd h:mm tt") }).ToList();
            ViewData["VolunteerId"] = _context.Volunteer
                .Select(v => new SelectListItem
                {
                    Value = v.Id.ToString(),
                    Text = (v.FirstName + " " + (v.LastName ?? "")).Trim() + (string.IsNullOrEmpty(v.PhoneNumber) ? "" : " (" + v.PhoneNumber + ")")
                }).ToList();
            return View(assignment);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,ChurchEventId,VolunteerId,RoleDescription,Status")] Assignment assignment)
        {
            if (id != assignment.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(assignment);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!AssignmentExists(assignment.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            ViewData["ChurchEventId"] = _context.ChurchEvent
                .Select(e => new SelectListItem { Value = e.Id.ToString(), Text = e.MinistryName + " - " + e.EventDate.ToString("MMM dd h:mm tt") }).ToList();
            ViewData["VolunteerId"] = _context.Volunteer
                .Select(v => new SelectListItem
                {
                    Value = v.Id.ToString(),
                    Text = (v.FirstName + " " + (v.LastName ?? "")).Trim() + (string.IsNullOrEmpty(v.PhoneNumber) ? "" : " (" + v.PhoneNumber + ")")
                }).ToList();
            return View(assignment);
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var assignment = await _context.Assignment
                .Include(a => a.ChurchEvent)
                .Include(a => a.Volunteer)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (assignment == null) return NotFound();

            return View(assignment);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var assignment = await _context.Assignment.FindAsync(id);
            if (assignment != null)
            {
                _context.Assignment.Remove(assignment);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool AssignmentExists(int id)
        {
            return _context.Assignment.Any(e => e.Id == id);
        }
    } // This closes the Class
} // This closes the Namespace