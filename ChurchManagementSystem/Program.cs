using ChurchManagementSystem.Data;
using ChurchManagementSystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Database Connection
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// 2. IDENTITY UPGRADE (Standardized)
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options => {
    options.SignIn.RequireConfirmedAccount = false; // Changed to false for easier testing
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
})
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddDefaultUI();

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

// 3. YOUR SERVICES
builder.Services.AddMemoryCache();
builder.Services.AddScoped<SmsService>();

// --- THE AUTOMATED REMINDER ROBOT ---
builder.Services.AddHostedService<ReminderService>();

var app = builder.Build();

// 4. ROLE SEEDING (The "Await" fix)
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    // We use .GetAwaiter().GetResult() here to ensure the roles 
    // are created before the app fully starts up.
    await DbSeeder.SeedRolesAndAdminAsync(services);
}

// Startup-time check: log Twilio configuration status so admins see if secrets are missing
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    var cfg = app.Configuration;
    var sid = cfg["Twilio:AccountSid"];
    var token = cfg["Twilio:AuthToken"];
    var from = cfg["Twilio:From"] ?? cfg["Twilio:PhoneNumber"];
    if (string.IsNullOrEmpty(sid) || string.IsNullOrEmpty(token))
    {
        logger.LogWarning("Twilio AccountSid/AuthToken not set. Store them in user-secrets or environment variables so SMS can send.");
    }
    else if (string.IsNullOrEmpty(from))
    {
        logger.LogWarning("Twilio From phone number is not configured. Set Twilio:From in configuration.");
    }
    else
    {
        logger.LogInformation("Twilio appears configured. From={From}", from);
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles(); // Use the standard static files middleware

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();

app.Run();
