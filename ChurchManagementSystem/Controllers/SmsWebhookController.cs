using ChurchManagementSystem.Data;
using ChurchManagementSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChurchManagementSystem.Controllers
{
    [ApiController]
    [Route("sms")]
    public class SmsWebhookController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly SmsService _smsService;
        private readonly IConfiguration _config;

        public SmsWebhookController(ApplicationDbContext context, SmsService smsService, IConfiguration config)
        {
            _context = context;
            _smsService = smsService;
            _config = config;
        }

        [HttpPost("reply")]
        public async Task<IActionResult> Reply([FromForm] string From, [FromForm] string Body)
        {
            var response = Body?.Trim();
            var phoneNumber = From?.Trim();

            // Normalize phone number
            var digitsOnly = new string(phoneNumber.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length == 10) phoneNumber = "+1" + digitsOnly;
            else if (digitsOnly.Length == 11 && digitsOnly.StartsWith("1")) phoneNumber = "+" + digitsOnly;

            // Find most recent pending assignment for this phone number
            var assignment = await _context.Assignment
                .Include(a => a.Volunteer)
                .Include(a => a.ChurchEvent)
                .Where(a => a.Status == "Pending" && a.Volunteer.PhoneNumber == phoneNumber)
                .OrderByDescending(a => a.Id)
                .FirstOrDefaultAsync();

            if (assignment == null)
                return Content("<Response><Message>We couldn't find a pending shift for your number.</Message></Response>", "text/xml");

            if (response == "1")
            {
                assignment.Status = "Confirmed";
                _context.Update(assignment);
                await _context.SaveChangesAsync();

                try
                {
                    var adminPhones = _config["Twilio:AdminPhoneNumbers"];
                    if (!string.IsNullOrEmpty(adminPhones))
                        foreach (var phone in adminPhones.Split(',', StringSplitOptions.RemoveEmptyEntries))
                            await _smsService.SendSmsAsync(phone.Trim(), $"Aliento de Vida: {assignment.Volunteer.FirstName} ha CONFIRMADO su turno para {assignment.ChurchEvent.MinistryName}.");
                }
                catch { }

                return Content($"<Response><Message>✅ Thank you {assignment.Volunteer.FirstName}! Your shift for {assignment.ChurchEvent.MinistryName} on {assignment.ChurchEvent.EventDate.ToString("MMM dd")} is CONFIRMED. God bless!</Message></Response>", "text/xml");
            }
            else if (response == "2")
            {
                assignment.Status = "Declined";
                _context.Update(assignment);
                await _context.SaveChangesAsync();

                try
                {
                    var adminPhones = _config["Twilio:AdminPhoneNumbers"];
                    if (!string.IsNullOrEmpty(adminPhones))
                        foreach (var phone in adminPhones.Split(',', StringSplitOptions.RemoveEmptyEntries))
                            await _smsService.SendSmsAsync(phone.Trim(), $"Aliento de Vida: {assignment.Volunteer.FirstName} ha RECHAZADO su turno para {assignment.ChurchEvent.MinistryName}.");
                }
                catch { }

                return Content($"<Response><Message>We understand {assignment.Volunteer.FirstName}. Your shift for {assignment.ChurchEvent.MinistryName} has been declined. Thank you!</Message></Response>", "text/xml");
            }
            else
            {
                return Content("<Response><Message>Reply 1 to CONFIRM or 2 to DECLINE your shift.</Message></Response>", "text/xml");
            }
        }
    }
}
