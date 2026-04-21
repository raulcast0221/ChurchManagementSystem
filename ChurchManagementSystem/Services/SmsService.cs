using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Twilio.Rest.Verify.V2.Service;
using Twilio.Rest.Verify.V2.Service.Entity;
using Twilio.Security;
using Microsoft.Extensions.Logging;

namespace ChurchManagementSystem.Services
{
    public class SmsService
    {
        private readonly IConfiguration _config;
        private readonly IMemoryCache _cache;

        private readonly ChurchManagementSystem.Data.ApplicationDbContext _db;

        // Constructor will be defined below with ILogger injected

        // Validate Twilio request signature for incoming webhooks using form parameters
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
            // These should always be the "Names" of the secrets, not the actual codes
            var sid = _config["Twilio:AccountSid"];
            var token = _config["Twilio:AuthToken"];

            if (!string.IsNullOrEmpty(sid) && !string.IsNullOrEmpty(token))
            {
                TwilioClient.Init(sid, token);
            }
        }

        private readonly ILogger<SmsService> _logger;

        public SmsService(IConfiguration config, IMemoryCache cache, ChurchManagementSystem.Data.ApplicationDbContext db, ILogger<SmsService> logger)
        {
            _config = config;
            _cache = cache;
            _db = db;
            _logger = logger;
        }

        public async Task<bool> SendSmsAsync(string toPhoneNumber, string message)
        {
            // Normalize destination phone to E.164 if possible (accept 10-digit local input)
            if (!string.IsNullOrEmpty(toPhoneNumber))
            {
                var digitsOnlyDest = new string(toPhoneNumber.Where(char.IsDigit).ToArray());
                if (digitsOnlyDest.Length == 10)
                {
                    toPhoneNumber = "+1" + digitsOnlyDest;
                }
                else if (digitsOnlyDest.Length == 11 && digitsOnlyDest.StartsWith("1"))
                {
                    toPhoneNumber = "+" + digitsOnlyDest;
                }
            }

            // Ensure Twilio credentials exist before attempting to send
            var sidCheck = _config["Twilio:AccountSid"];
            var tokenCheck = _config["Twilio:AuthToken"];
            if (string.IsNullOrEmpty(sidCheck) || string.IsNullOrEmpty(tokenCheck))
            {
                _logger.LogWarning("Twilio credentials missing; SMS not sent to {Phone}", toPhoneNumber);
                try
                {
                    _db.SmsLog.Add(new ChurchManagementSystem.Models.SmsLog { AssignmentId = null, VolunteerId = null, PhoneNumber = toPhoneNumber, Message = "Twilio credentials missing", Direction = "Skipped", CreatedAt = DateTime.UtcNow });
                    await _db.SaveChangesAsync();
                }
                catch { }
                return false;
            }
            // Look for common configuration keys for the sender number
            var from = _config["Twilio:From"]
                       ?? _config["Twilio:FromNumber"]
                       ?? _config["Twilio:PhoneNumber"]
                       ?? _config["Twilio:FromPhone"];

            InitTwilio();

            if (string.IsNullOrEmpty(from))
            {
                // No from configured, skip sending in dev to avoid exceptions
                _logger.LogWarning("SMS SKIPPED to {Phone}: {Message} (no Twilio From configured)", toPhoneNumber, message);
                try
                {
                    _db.SmsLog.Add(new ChurchManagementSystem.Models.SmsLog { AssignmentId = null, VolunteerId = null, PhoneNumber = toPhoneNumber, Message = message, Direction = "Skipped", CreatedAt = DateTime.UtcNow });
                    await _db.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to write skipped SmsLog for {Phone}", toPhoneNumber);
                }
                return false;
            }

            // Send the message and catch exceptions from the Twilio client so the caller
            // can continue to operate even if SMS fails.
            try
            {
                var msg = await MessageResource.CreateAsync(
                    body: message,
                    from: new Twilio.Types.PhoneNumber(from),
                    to: new Twilio.Types.PhoneNumber(toPhoneNumber)
                );
                _logger.LogInformation("SMS SENT to {Phone}: {Sid}", toPhoneNumber, msg.Sid);

                // Log outbound
                try
                {
                    _db.SmsLog.Add(new ChurchManagementSystem.Models.SmsLog { AssignmentId = null, VolunteerId = null, PhoneNumber = toPhoneNumber, Message = message, Direction = "Outbound", CreatedAt = DateTime.UtcNow });
                    await _db.SaveChangesAsync();
                }
                catch (Exception logEx)
                {
                    _logger.LogWarning(logEx, "Failed to write SmsLog for {Phone}", toPhoneNumber);
                }

                return true;
            }
            catch (Twilio.Exceptions.ApiException apiEx)
            {
                _logger.LogError(apiEx, "Twilio API error sending SMS to {Phone}", toPhoneNumber);
                var failureMsg = $"{apiEx.Message} (Code={apiEx.Code}, Status={apiEx.Status})";
                try
                {
                    _db.SmsLog.Add(new ChurchManagementSystem.Models.SmsLog { AssignmentId = null, VolunteerId = null, PhoneNumber = toPhoneNumber, Message = failureMsg, Direction = "Failed", CreatedAt = DateTime.UtcNow });
                    await _db.SaveChangesAsync();
                }
                catch (Exception logEx)
                {
                    _logger.LogDebug(logEx, "Failed to write failed SmsLog for {Phone}", toPhoneNumber);
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMS FAILED to {Phone}", toPhoneNumber);
                try
                {
                    _db.SmsLog.Add(new ChurchManagementSystem.Models.SmsLog { AssignmentId = null, VolunteerId = null, PhoneNumber = toPhoneNumber, Message = ex.Message, Direction = "Failed", CreatedAt = DateTime.UtcNow });
                    await _db.SaveChangesAsync();
                }
                catch (Exception logEx)
                {
                    _logger.LogDebug(logEx, "Failed to write failed SmsLog for {Phone}", toPhoneNumber);
                }
                return false;
            }
        }

        // Start verification: use Twilio Verify if configured, otherwise fallback to in-memory OTP
        public async Task StartVerificationAsync(string toPhoneNumber)
        {
            // Rate-limit sends per phone number using configuration
            var maxSends = int.TryParse(_config["Otp:MaxSendsPerHour"], out var m) ? m : 5;
            var blockMinutes = int.TryParse(_config["Otp:BlockMinutes"], out var b) ? b : 60;
            var keySends = $"otp:sends:{toPhoneNumber}";
            int sends = 0;
            if (_cache.TryGetValue(keySends, out int cachedSends)) sends = cachedSends;
            if (sends >= maxSends)
            {
                // block further sends for blockMinutes
                _cache.Set($"otp:blocked:{toPhoneNumber}", true, TimeSpan.FromMinutes(blockMinutes));
                throw new InvalidOperationException("Too many OTP requests. Try later.");
            }

            // If blocked, throw
            if (_cache.TryGetValue($"otp:blocked:{toPhoneNumber}", out bool blocked) && blocked)
            {
                throw new InvalidOperationException("Phone temporarily blocked from OTP requests.");
            }
            var verifySid = _config["Twilio:VerifyServiceSid"];
            InitTwilio();

            if (!string.IsNullOrEmpty(verifySid))
            {
                await VerificationResource.CreateAsync(to: toPhoneNumber, channel: "sms", pathServiceSid: verifySid);
                return;
            }

            // Fallback: generate short code and cache it
            var code = new Random().Next(100000, 999999).ToString();
            _cache.Set($"otp:{toPhoneNumber}", code, TimeSpan.FromMinutes(5));
            // increment sends counter
            sends++;
            _cache.Set(keySends, sends, TimeSpan.FromHours(1));
            await SendSmsAsync(toPhoneNumber, $"Your verification code is: {code}");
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
    } // Closes SmsService
} // Closes Namespace