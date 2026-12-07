# Aliento de Vida – Volunteer Management System

## What it is
- Volunteer management web app for the Aliento de Vida church community in Salina, Kansas.
- Built and maintained by Raul. It will be handed off to the church's day-to-day administrator, so keep it simple to run and understand.

## Stack and hosting
- ASP.NET Core MVC (C#). Solution: `ChurchManagementSystem.slnx`, web project in `ChurchManagementSystem/`.
- Hosted on Azure App Service (Central US): https://aliento-de-vida-dnbrdyhdcsgefhha.centralus-01.azurewebsites.net
- Azure SQL Server database, EF Core models (`Data/ApplicationDbContext.cs`).
- Twilio SMS (`Services/SmsService.cs`): reminders, broadcasts, shift replies. Reply webhook: `/sms/reply` (`Controllers/SmsWebhookController.cs`).
- Production config: `appsettings.Production.json`.

## Key features
- Volunteers, church events, shift assignments, QR check-in and check-in dashboard.
- Phone-number login with SMS verification, plus leader login (Identity).
- `ReminderBackgroundService`, SMS log, SMS admin page (`Controllers/Admin/SmsAdminController.cs`).
- Volunteer analytics and data export.
- Department filtering works by matching email prefixes.

## How Raul works
- Schema changes are applied by running SQL directly in the Azure SQL Query Editor, NOT by applying EF Core migrations to production. When a model changes, provide the SQL script to run, and ask before touching the production database.
- Give complete file replacements, not partial snippets, when showing code.
- Walk through things one step at a time instead of large batches of instructions.
- Keep separate issues clearly separated.
- Ask before publishing to Azure or doing anything that affects the live site or real volunteers (for example, sending SMS).

## Secrets
- Never put secrets (Twilio keys, connection strings, passwords) in code, CLAUDE.md, or committed config.
- Use .NET user secrets locally (see `tools/Set-TwilioUserSecrets.ps1`) and Azure App Service settings in production.

## Design
- Clean and minimal, dark green and gold, inspired by Apple's design approach: confident, not overly decorative.
- Logo: `wwwroot/images/AlientodeVidaLogo.jpg`. Styles: `wwwroot/css/site.css`, `wwwroot/css/custom.css`, `Views/Shared/_Layout.cshtml`.

## Parked for later (remind Raul when the setup steps are done)
1. **Lower the Azure bill.** October invoice was $65.78: Compute (App Service plan) $55.80, Databases $9.98. Check the App Service plan's OS, tier and size and whether a cheaper plan would work for a small church app. Read-only until Raul decides.
2. **Extra database.** `ChurchMgmtDb_2026-07-20T19-56Z` (Basic) on `aliento-de-vida-server` looks like a restored copy from July 20 and bills separately. First confirm which database the live site connects to; only then, and only with Raul's OK, consider deleting the copy.
3. **Check before next publish: EF migrations run at startup.** `Program.cs` calls `db.Database.MigrateAsync()` on every app start, so a publish can apply EF migrations to the production database automatically, which conflicts with applying schema changes by hand in the Query Editor. Decide what to do about it before the next publish to Azure.
4. **Login code: no wrong-code limit, weak random.** With `Twilio:VerifyServiceSid` empty, `SmsService` makes its own 6-digit code using `System.Random` (predictable) and `CheckVerificationAsync` allows unlimited guesses during the 5-minute window. `Otp:MaxAttempts` and `Otp:BlockMinutes` exist in `appsettings.json` but no code reads them. Fix with Twilio Verify, or an attempt limit plus a cryptographic random generator.
5. **Login codes lost on restart.** Pending codes are kept in server memory (`IMemoryCache`), so any app restart or settings change cancels codes in flight; volunteers have to request a new one. Twilio Verify would also solve this.
6. **Reminder texts go out at the wrong time.** Volunteers should get a text **the day before** the event and again **2 hours before** it, but the timing is off. Check `Services/ReminderBackgroundService.cs` (and the `AddReminderFlag` logic) for both reminders. A likely cause to check first: Azure App Service runs on UTC, while events are in Kansas Central Time (America/Chicago, with daylight saving), so times may be compared in the wrong time zone. Confirm the actual cause before changing anything, and don't send test texts to real volunteers.

## Azure details (found Dec 2026)
- Subscription: "Azure subscription 1" (Default Directory). Resource group: `aliento-de-vida-rg1`.
- App Service: `aliento-de-vida` (Central US). SQL server: `aliento-de-vida-server.database.windows.net`, main database `ChurchMgmtDb` (Basic).
- Network note: az commands sometimes fail with "connection forcibly closed" from the sandboxed shell; run them in the Terminal panel and retry once.
