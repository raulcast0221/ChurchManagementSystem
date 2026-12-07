using ChurchManagementSystem.Data;
using ChurchManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChurchManagementSystem.Controllers
{
    public class ChurchEventsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public ChurchEventsController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private string GetDepartmentFromEmail(string email)
        {
            return email?.Split('@')[0] switch
            {
                "ujieres" => "Ujieres",
                "cocina" => "Cocina",
                "maestras" => "Maestras",
                "multimedia" => "Multimedia",
                "misiones" => "Misiones",
                _ => ""
            };
        }

        public async Task<IActionResult> AvailableShifts()
        {
            var shifts = await _context.ChurchEvent
                .Include(e => e.Assignments)
                .Where(e => e.EventDate >= DateTime.Now)
                .OrderBy(e => e.EventDate)
                .ToListAsync();

            return View(shifts);
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Index()
        {
            if (User.IsInRole("Admin"))
                return View(await _context.ChurchEvent.Include(e => e.Assignments).ToListAsync());

            // Department Head only sees their own department's events
            var email = User.Identity?.Name;
            var department = GetDepartmentFromEmail(email);

            return View(await _context.ChurchEvent
                .Include(e => e.Assignments)
                .Where(e => e.Department == department)
                .ToListAsync());
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var churchEvent = await _context.ChurchEvent
                .Include(e => e.Assignments)
                    .ThenInclude(a => a.Volunteer)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (churchEvent == null) return NotFound();

            return View(churchEvent);
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public IActionResult Create()
        {
            if (User.IsInRole("DepartmentHead"))
            {
                var email = User.Identity?.Name;
                var department = GetDepartmentFromEmail(email);
                ViewBag.LockedMinistry = department;
            }
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Create([Bind("Id,MinistryName,EventDate,Location,MaxVolunteers,Notes")] ChurchEvent churchEvent)
        {
            if (ModelState.IsValid)
            {
                var currentUser = await _userManager.GetUserAsync(User);
                churchEvent.CreatedByUserId = currentUser?.Id;

                // Tag the event with the department
                if (User.IsInRole("DepartmentHead"))
                {
                    churchEvent.Department = GetDepartmentFromEmail(User.Identity?.Name);
                    // Also set MinistryName to department if somehow empty
                    if (string.IsNullOrEmpty(churchEvent.MinistryName))
                        churchEvent.MinistryName = churchEvent.Department;
                }

                _context.Add(churchEvent);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(churchEvent);
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var churchEvent = await _context.ChurchEvent.FindAsync(id);
            if (churchEvent == null) return NotFound();

            // Department Head can only edit their own department's events
            if (User.IsInRole("DepartmentHead"))
            {
                var department = GetDepartmentFromEmail(User.Identity?.Name);
                if (churchEvent.Department != department) return Forbid();
                ViewBag.LockedMinistry = department;
            }

            return View(churchEvent);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Edit(int id, [Bind("Id,MinistryName,EventDate,Location,MaxVolunteers,Notes,Department")] ChurchEvent churchEvent)
        {
            if (id != churchEvent.Id) return NotFound();

            // Department Head can only edit their own department's events
            if (User.IsInRole("DepartmentHead"))
            {
                var department = GetDepartmentFromEmail(User.Identity?.Name);
                if (churchEvent.Department != department) return Forbid();
            }

            if (ModelState.IsValid)
            {
                _context.Update(churchEvent);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(churchEvent);
        }

        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var churchEvent = await _context.ChurchEvent.FirstOrDefaultAsync(m => m.Id == id);

            // Department Head can only delete their own department's events
            if (User.IsInRole("DepartmentHead"))
            {
                var department = GetDepartmentFromEmail(User.Identity?.Name);
                if (churchEvent?.Department != department) return Forbid();
            }

            return churchEvent == null ? NotFound() : View(churchEvent);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,DepartmentHead")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var churchEvent = await _context.ChurchEvent
                .Include(e => e.Assignments)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (churchEvent != null)
            {
                _context.Assignment.RemoveRange(churchEvent.Assignments);
                _context.ChurchEvent.Remove(churchEvent);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
    }
}