using Microsoft.AspNetCore.Mvc;
using ChurchManagementSystem.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using System.Threading.Tasks;
using System.Linq;

namespace ChurchManagementSystem.Controllers.Admin
{
    [Authorize(Roles = "Admin,DepartmentHead")]
    public class SmsAdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ChurchManagementSystem.Services.SmsService _smsService;

        public SmsAdminController(ApplicationDbContext context, ChurchManagementSystem.Services.SmsService smsService)
        {
            _context = context;
            _smsService = smsService;
        }

        public async Task<IActionResult> Index()
        {
            // show logs if table exists; if not, pass empty list
            List<ChurchManagementSystem.Models.SmsLog> logs = new();
            try { logs = await _context.SmsLog.OrderByDescending(s => s.CreatedAt).Take(200).ToListAsync(); } catch { }
            return View(logs);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendTest(string phoneNumber, string message)
        {
            if (string.IsNullOrEmpty(phoneNumber) || string.IsNullOrEmpty(message))
            {
                TempData["SmsResult"] = "Phone and message required.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                await _smsService.SendSmsAsync(phoneNumber, message);
                TempData["SmsResult"] = $"Sent SMS to {phoneNumber}.";
            }
            catch (Exception ex)
            {
                TempData["SmsResult"] = "Send failed: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
