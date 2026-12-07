using ChurchManagementSystem.Data;
using Microsoft.EntityFrameworkCore;

namespace ChurchManagementSystem.Services
{
    public class ReminderBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ReminderBackgroundService> _logger;

        public ReminderBackgroundService(IServiceProvider serviceProvider, ILogger<ReminderBackgroundService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    _logger.LogInformation("ReminderBackgroundService checking for upcoming shifts...");

                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                        var smsService = scope.ServiceProvider.GetRequiredService<SmsService>();

                        var now = DateTime.Now;

                        // --- 24 HOUR REMINDER ---
                        var window24Start = now.AddHours(24);
                        var window24End = now.AddHours(24).AddMinutes(15);

                        var shifts24h = await context.Assignment
                            .Include(a => a.Volunteer)
                            .Include(a => a.ChurchEvent)
                            .Where(a => a.Status == "Confirmed" &&
                                        a.Reminder24hSent == false &&
                                        a.ChurchEvent.EventDate >= window24Start &&
                                        a.ChurchEvent.EventDate <= window24End)
                            .ToListAsync();

                        foreach (var a in shifts24h)
                        {
                            if (a.Volunteer != null && !string.IsNullOrEmpty(a.Volunteer.PhoneNumber))
                            {
                                try
                                {
                                    string msg = $"Aliento de Vida: {a.Volunteer.FirstName}, te recordamos que mañana tienes servicio en {a.ChurchEvent.MinistryName} a las {a.ChurchEvent.EventDate.ToString("h:mm tt")}. ¡Que Dios te bendiga!";
                                    await smsService.SendSmsAsync(a.Volunteer.PhoneNumber, msg);
                                    a.Reminder24hSent = true;
                                    _logger.LogInformation($"Sent 24h reminder to {a.Volunteer.FirstName} for {a.ChurchEvent.MinistryName}");
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex, $"Failed to send 24h SMS to volunteer {a.Volunteer.Id}");
                                }
                            }
                        }

                        // --- 2 HOUR REMINDER ---
                        var window2Start = now.AddHours(2);
                        var window2End = now.AddHours(2).AddMinutes(15);

                        var shifts2h = await context.Assignment
                            .Include(a => a.Volunteer)
                            .Include(a => a.ChurchEvent)
                            .Where(a => a.Status == "Confirmed" &&
                                        a.Reminder2hSent == false &&
                                        a.ChurchEvent.EventDate >= window2Start &&
                                        a.ChurchEvent.EventDate <= window2End)
                            .ToListAsync();

                        foreach (var a in shifts2h)
                        {
                            if (a.Volunteer != null && !string.IsNullOrEmpty(a.Volunteer.PhoneNumber))
                            {
                                try
                                {
                                    string msg = $"Aliento de Vida: {a.Volunteer.FirstName}, tu servicio en {a.ChurchEvent.MinistryName} comienza en 2 horas a las {a.ChurchEvent.EventDate.ToString("h:mm tt")}. ¡Te esperamos!";
                                    await smsService.SendSmsAsync(a.Volunteer.PhoneNumber, msg);
                                    a.Reminder2hSent = true;
                                    _logger.LogInformation($"Sent 2h reminder to {a.Volunteer.FirstName} for {a.ChurchEvent.MinistryName}");
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex, $"Failed to send 2h SMS to volunteer {a.Volunteer.Id}");
                                }
                            }
                        }

                        // Save all reminder flags at once
                        if (shifts24h.Any() || shifts2h.Any())
                            await context.SaveChangesAsync(stoppingToken);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "ReminderBackgroundService encountered an error; will retry after delay.");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }
}
