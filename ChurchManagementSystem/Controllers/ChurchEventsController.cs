using ChurchManagementSystem.Data;
using ChurchManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ChurchManagementSystem.Controllers
{
    // Restricts the whole controller to logged-in Admins and Dept Heads by default
    [Authorize(Roles = "Admin,DepartmentHead")]
    public class ChurchEventsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager; // Add this

        public ChurchEventsController(ApplicationDbContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager; // Initialize it
        }

        // --- PUBLIC VIEW FOR VOLUNTEERS ---
        [AllowAnonymous] // Allows volunteers to see the schedule without an admin account
        public async Task<IActionResult> AvailableShifts()
        {
            // Pulls only upcoming shifts ordered by date
            var shifts = await _context.ChurchEvent
                .Where(e => e.EventDate >= DateTime.Now)
                .OrderBy(e => e.EventDate)
                .ToListAsync();

            return View(shifts);
        }

        // GET: ChurchEvents (Admin View)
        public async Task<IActionResult> Index()
        {
            var currentUser = await _userManager.GetUserAsync(User);

            // If Admin, show everything
            if (User.IsInRole("Admin"))
            {
                return View(await _context.ChurchEvent.ToListAsync());
            }

            // If Dept Lead, show only their events
            return View(await _context.ChurchEvent
                .Where(e => e.CreatedByUserId == currentUser.Id)
                .ToListAsync());
        }

        // GET: ChurchEvents/Details/5
        [AllowAnonymous] // Allows volunteers to view specific event info before signing up
        public async Task<IActionResult> Details(int? id)
        {
            var churchEvent = await _context.ChurchEvent
                .Include(e => e.Assignments)           // Get all assignments for this event
                    .ThenInclude(a => a.Volunteer)    // For each assignment, get the person's name/phone
                .FirstOrDefaultAsync(m => m.Id == id);

            return View(churchEvent);
        }

        // GET: ChurchEvents/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: ChurchEvents/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,MinistryName,EventDate,Location")] ChurchEvent churchEvent)
        {
            if (ModelState.IsValid)
            {
                // Get the ID of the person currently logged in
                var currentUser = await _userManager.GetUserAsync(User);
                churchEvent.CreatedByUserId = currentUser?.Id;

                _context.Add(churchEvent);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(churchEvent);
        }

        // GET: ChurchEvents/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var churchEvent = await _context.ChurchEvent.FindAsync(id);
            if (churchEvent == null) return NotFound();

            return View(churchEvent);
        }

        // POST: ChurchEvents/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,MinistryName,EventDate,Location")] ChurchEvent churchEvent)
        {
            if (id != churchEvent.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(churchEvent);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ChurchEventExists(churchEvent.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(churchEvent);
        }

        // GET: ChurchEvents/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var churchEvent = await _context.ChurchEvent
                .FirstOrDefaultAsync(m => m.Id == id);

            if (churchEvent == null) return NotFound();

            return View(churchEvent);
        }

        // POST: ChurchEvents/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var churchEvent = await _context.ChurchEvent.FindAsync(id);
            if (churchEvent != null)
            {
                _context.ChurchEvent.Remove(churchEvent);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool ChurchEventExists(int id)
        {
            return _context.ChurchEvent.Any(e => e.Id == id);
        }
    }
}
