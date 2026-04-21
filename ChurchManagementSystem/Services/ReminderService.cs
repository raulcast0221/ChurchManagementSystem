using ChurchManagementSystem.Data;
using ChurchManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ChurchManagementSystem.Services
{
    public class ReminderService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<ReminderService> _logger;

        public ReminderService(IServiceProvider serviceProvider, ILogger<ReminderService> logger)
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
                    _logger.LogInformation("Reminder Service checking for upcoming shifts...");

                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                        var smsService = scope.ServiceProvider.GetRequiredService<SmsService>();

                        var now = DateTime.Now;
                        var twoHourWindowStart = now.AddHours(2);
                        var twoHourWindowEnd = now.AddHours(2).AddMinutes(30); // 30-minute search window

                        // Find Confirmed assignments that HAVEN'T been notified yet
                        var soonAssignments = await context.Assignment
                            .Include(a => a.Volunteer)
                            .Include(a => a.ChurchEvent)
                            .Where(a => a.Status == "Confirmed" &&
                                        a.Reminder2hSent == false && // The "Memory" check
                                        a.ChurchEvent.EventDate >= twoHourWindowStart &&
                                        a.ChurchEvent.EventDate <= twoHourWindowEnd)
                            .ToListAsync();

                        foreach (var a in soonAssignments)
                        {
                            if (a.Volunteer != null && !string.IsNullOrEmpty(a.Volunteer.PhoneNumber))
                            {
                                try
                                {
                                    string msg = $"Aliento de Vida: {a.Volunteer.FirstName}, tu servicio en {a.ChurchEvent.MinistryName} comienza en 2 horas ({a.ChurchEvent.EventDate.ToString("h:mm tt")}). ¡Te esperamos!";

                                    await smsService.SendSmsAsync(a.Volunteer.PhoneNumber, msg);

                                    // Mark as sent so we don't text them again in 15 minutes
                                    a.Reminder2hSent = true;
                                    _logger.LogInformation($"Sent reminder to {a.Volunteer.FirstName} for {a.ChurchEvent.MinistryName}");
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex, $"Failed to send SMS to {a.Volunteer.Id}");
                                }
                            }
                        }

                        // Save the "Reminder2hSent = true" updates back to the database
                        if (soonAssignments.Any())
                        {
                            await context.SaveChangesAsync(stoppingToken);
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    // graceful shutdown
                    break;
                }
                catch (Exception ex)
                {
                    // Log and continue the loop to avoid crashing the host
                    _logger.LogError(ex, "ReminderService encountered an error; will retry after delay.");
                }

                // Check every 15 minutes to ensure we don't skip over a window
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