using ChurchManagementSystem.Data;
using ChurchManagementSystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. DATABASE CONNECTION
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// 2. IDENTITY CONFIGURATION
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options => {
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
})
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddDefaultUI();

// 3. COOKIE & SECURITY POLICIES
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(60);
    options.LoginPath = "/Auth/PhoneLogin";
    options.AccessDeniedPath = "/Auth/AccessDenied";
    options.SlidingExpiration = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

// 4. CUSTOM SERVICES
builder.Services.AddMemoryCache();

// IMPORTANT: Background services need the service to be "Singleton" or "Transient" 
// to avoid scope errors. We will use Singleton for the SmsService.
builder.Services.AddSingleton<SmsService>();

// --- THE AUTOMATED REMINDER ROBOT (Updated to match your file name) ---
builder.Services.AddHostedService<ReminderBackgroundService>();

var app = builder.Build();

// 5. DATABASE MIGRATION & ROLE SEEDING
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();
        await DbSeeder.SeedRolesAndAdminAsync(services);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while migrating or seeding the database.");
    }
}

// 6. TWILIO STARTUP CHECK
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    var cfg = app.Configuration;
    var sid = cfg["Twilio:AccountSid"];
    var token = cfg["Twilio:AuthToken"];
    var from = cfg["Twilio:PhoneNumber"] ?? cfg["Twilio:From"];

    if (string.IsNullOrEmpty(sid) || string.IsNullOrEmpty(token))
    {
        logger.LogWarning("Twilio AccountSid/AuthToken not set in user-secrets.");
    }
    else if (string.IsNullOrEmpty(from))
    {
        logger.LogWarning("Twilio From phone number is not configured.");
    }
    else
    {
        logger.LogInformation("Twilio configured successfully. From={From}", from);
    }
}

// 7. HTTP REQUEST PIPELINE
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseStatusCodePagesWithReExecute("/Home/NotFound");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();

app.Run();