using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Http;
using ChurchManagementSystem.Data;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using ChurchManagementSystem.Models;
using System.Linq;

namespace ChurchManagementSystem.Controllers
{
    [Route("api/sms")]
    [ApiController]
    public class SmsWebhookController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _config;
        private readonly ChurchManagementSystem.Services.SmsService _smsService;

        public SmsWebhookController(ApplicationDbContext context, IConfiguration config, ChurchManagementSystem.Services.SmsService smsService)
        {
            _context = context;
            _config = config;
            _smsService = smsService;
        }

        // Twilio will POST incoming message body and From number here
        [HttpPost("incoming")]
        public async Task<IActionResult> Incoming()
        {
            var form = await Request.ReadFormAsync();
            var From = form["From"].ToString();
            var Body = form["Body"].ToString();

            if (string.IsNullOrEmpty(From) || string.IsNullOrEmpty(Body)) return BadRequest();

            // Validate Twilio signature
            try
            {
                var dict = form.Keys.ToDictionary(k => k, k => form[k].ToString());
                if (!_smsService.ValidateRequest(Request.Scheme + "://" + Request.Host + Request.Path, dict, Request.Headers))
                {
                    return Forbid();
                }
            }
            catch { /* if validation fails, continue to process but in prod you should handle */ }

            var fromDigits = new string(From.Where(char.IsDigit).ToArray());
            if (fromDigits.Length == 10) fromDigits = "+1" + fromDigits;
            else if (fromDigits.Length == 11 && fromDigits.StartsWith("1")) fromDigits = "+" + fromDigits;

            var normalized = fromDigits;
            // look up volunteer by phone
            var volunteer = await _context.Volunteer.FirstOrDefaultAsync(v => v.PhoneNumber.Contains(normalized) || normalized.Contains(v.PhoneNumber));
            if (volunteer == null) return Ok();

            var text = Body?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(text)) return Ok();

            // Expect replies like: "yes 1234" or "no 1234" (code optional fallback)
            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string cmd = parts.Length > 0 ? parts[0] : string.Empty;
            string code = parts.Length > 1 ? parts[1] : null;

            bool? confirmed = null;
            if (cmd == "yes" || cmd == "y" || cmd == "si" || cmd == "s") confirmed = true;
            if (cmd == "no" || cmd == "n") confirmed = false;

            if (confirmed == null) return Ok();

            Assignment assignment = null;

            // If a code is provided try to match by shortcode first
            if (!string.IsNullOrEmpty(code))
            {
                assignment = await _context.Assignment
                    .Where(a => a.VolunteerId == volunteer.Id && a.Status == "Pending" && a.ShortCode == code)
                    .Include(a => a.ChurchEvent)
                    .FirstOrDefaultAsync();
            }

            // Fallback: most recent pending assignment
            if (assignment == null)
            {
                assignment = await _context.Assignment
                    .Where(a => a.VolunteerId == volunteer.Id && a.Status == "Pending")
                    .OrderByDescending(a => a.Id)
                    .Include(a => a.ChurchEvent)
                    .FirstOrDefaultAsync();
            }


            if (assignment == null) return Ok();

            if (confirmed == true)
            {
                assignment.Status = "Confirmed";
                _context.Update(assignment);
                await _context.SaveChangesAsync();

                // Log inbound confirmation
                try { _context.SmsLog.Add(new Models.SmsLog { AssignmentId = assignment.Id, VolunteerId = volunteer.Id, PhoneNumber = From, Message = Body, Direction = "Inbound", CreatedAt = DateTime.UtcNow }); await _context.SaveChangesAsync(); } catch { }

                // Send acknowledgement to volunteer
                try
                {
                    var timeStr = assignment.ChurchEvent.EventDate.ToString("h:mm tt");
                    var dateStr = assignment.ChurchEvent.EventDate.ToString("MMM dd");
                    await _smsService.SendSmsAsync(volunteer.PhoneNumber, $"Gracias {volunteer.FirstName}, tu turno para {assignment.ChurchEvent.MinistryName} el {dateStr} a las {timeStr} ha sido CONFIRMADO.");
                }
                catch { /* swallow send errors */ }
            }
            else
            {
                // Volunteer rejected; mark assignment as Rejected
                assignment.Status = "Rejected";
                _context.Update(assignment);
                await _context.SaveChangesAsync();

                // Log inbound rejection
                try { _context.SmsLog.Add(new Models.SmsLog { AssignmentId = assignment.Id, VolunteerId = volunteer.Id, PhoneNumber = From, Message = Body, Direction = "Inbound", CreatedAt = DateTime.UtcNow }); await _context.SaveChangesAsync(); } catch { }

                // Notify volunteer and optionally admins
                try
                {
                    await _smsService.SendSmsAsync(volunteer.PhoneNumber, $"Gracias {volunteer.FirstName}, hemos recibido tu respuesta. Has rechazado el turno para {assignment.ChurchEvent.MinistryName}.");

                    var adminPhone = _config["Twilio:AdminPhoneNumber"];
                    if (!string.IsNullOrEmpty(adminPhone))
                    {
                        await _smsService.SendSmsAsync(adminPhone, $"Volunteer {volunteer.FirstName} {volunteer.LastName} rejected assignment for {assignment.ChurchEvent.MinistryName} on {assignment.ChurchEvent.EventDate:MMM dd h:mm tt}.");
                    }
                }
                catch { }
            }

            return Ok();
        }
    }
}
