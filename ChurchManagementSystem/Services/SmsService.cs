using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Twilio.Rest.Verify.V2.Service;
using Twilio.Rest.Verify.V2.Service.Entity;
using Twilio.Security;
using ChurchManagementSystem.Data; // Ensure this is here

namespace ChurchManagementSystem.Services
{
    public class SmsService
    {
        private readonly IConfiguration _config;
        private readonly IMemoryCache _cache;
        private readonly IServiceScopeFactory _scopeFactory; // Swapped DB for ScopeFactory

        public SmsService(IConfiguration config, IMemoryCache cache, IServiceScopeFactory scopeFactory)
        {
            _config = config;
            _cache = cache;
            _scopeFactory = scopeFactory;
        }

        public async Task SendShiftReminderAsync(string toPhoneNumber, string volunteerName, string ministry, DateTime eventDate)
        {
            string message = $"Hola {volunteerName}, this is a reminder for your service with {ministry} on {eventDate.ToString("dddd, MMM dd")} at {eventDate.ToString("t")}. See you there!";
            await SendSmsAsync(toPhoneNumber, message);
        }

        public bool ValidateRequest(string url, IDictionary<string, string> formParameters, IHeaderDictionary headers)
        {
            var authToken = _config["Twilio:AuthToken"];
            if (string.IsNullOrEmpty(authToken)) return false;
            if (!headers.ContainsKey("X-Twilio-Signature")) return false;

            var signature = headers["X-Twilio-Signature"].ToString();
            var validator = new RequestValidator(authToken);
            return validator.Validate(url, formParameters, signature);
        }

        private void InitTwilio()
        {
            var sid = _config["Twilio:AccountSid"];
            var token = _config["Twilio:AuthToken"];

            if (string.IsNullOrEmpty(sid) || string.IsNullOrEmpty(token))
                throw new Exception("CRITICAL: Twilio credentials missing from User Secrets!");

            TwilioClient.Init(sid, token);
        }

        public async Task SendSmsAsync(string toPhoneNumber, string message)
        {
            var from = _config["Twilio:PhoneNumber"];
            if (string.IsNullOrEmpty(from)) return;

            InitTwilio();

            try
            {
                await MessageResource.CreateAsync(
                    body: message,
                    from: new Twilio.Types.PhoneNumber(from),
                    to: new Twilio.Types.PhoneNumber(toPhoneNumber)
                );

                System.Diagnostics.Debug.WriteLine($"✅ SMS Sent to {toPhoneNumber}");

                // --- SAFE DATABASE LOGGING ---
                // We open a temporary "window" to the database here
                using (var scope = _scopeFactory.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                    // If you decide to re-enable logging, do it here:
                    /*
                    db.SmsLog.Add(new Models.SmsLog { ... });
                    await db.SaveChangesAsync();
                    */
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ TWILIO ERROR: {ex.Message}");
            }
        }

        public async Task StartVerificationAsync(string toPhoneNumber)
        {
            var maxSends = int.TryParse(_config["Otp:MaxSendsPerHour"], out var m) ? m : 5;
            var keySends = $"otp:sends:{toPhoneNumber}";

            int sends = 0;
            if (_cache.TryGetValue(keySends, out int cachedSends)) sends = cachedSends;

            if (sends >= maxSends) throw new InvalidOperationException("Too many OTP requests.");

            var verifySid = _config["Twilio:VerifyServiceSid"];
            InitTwilio();

            if (!string.IsNullOrEmpty(verifySid))
            {
                await VerificationResource.CreateAsync(to: toPhoneNumber, channel: "sms", pathServiceSid: verifySid);
                return;
            }

            var code = new Random().Next(100000, 999999).ToString();
            _cache.Set($"otp:{toPhoneNumber}", code, TimeSpan.FromMinutes(5));

            sends++;
            _cache.Set(keySends, sends, TimeSpan.FromHours(1));

            await SendSmsAsync(toPhoneNumber, $"Your Aliento de Vida verification code is: {code}");
        }

        public async Task<bool> CheckVerificationAsync(string toPhoneNumber, string code)
        {
            var verifySid = _config["Twilio:VerifyServiceSid"];
            InitTwilio();

            if (!string.IsNullOrEmpty(verifySid))
            {
                var check = await VerificationCheckResource.CreateAsync(to: toPhoneNumber, code: code, pathServiceSid: verifySid);
                return check.Status == "approved";
            }

            if (_cache.TryGetValue($"otp:{toPhoneNumber}", out string? expected))
            {
                if (expected == code)
                {
                    _cache.Remove($"otp:{toPhoneNumber}");
                    return true;
                }
            }
            return false;
        }
    }
}