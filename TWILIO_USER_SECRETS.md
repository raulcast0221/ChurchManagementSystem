Twilio User Secrets — local development

Use these exact PowerShell commands from your project root to configure Twilio secrets locally with dotnet user-secrets.

1) Open PowerShell and change to the repository root

cd "C:\Users\raulc_wut\source\repos\ChurchManagementSystem\"

2) Initialize user secrets for the project (only needed once)

dotnet user-secrets init --project "C:\Users\raulc_wut\source\repos\ChurchManagementSystem\ChurchManagementSystem.csproj"

3) Set Twilio secrets (replace the placeholder values)

dotnet user-secrets set "Twilio:AccountSid" "AC_your_account_sid" --project "C:\Users\raulc_wut\source\repos\ChurchManagementSystem\ChurchManagementSystem.csproj"

dotnet user-secrets set "Twilio:AuthToken" "your_auth_token" --project "C:\Users\raulc_wut\source\repos\ChurchManagementSystem\ChurchManagementSystem.csproj"

dotnet user-secrets set "Twilio:PhoneNumber" "+1XXXXXXXXXX" --project "C:\Users\raulc_wut\source\repos\ChurchManagementSystem\ChurchManagementSystem.csproj"

dotnet user-secrets set "Twilio:VerifyServiceSid" "VAXXXXXXXXXXXXXXXXX" --project "C:\Users\raulc_wut\source\repos\ChurchManagementSystem\ChurchManagementSystem.csproj"  # optional but recommended

4) Verify the secrets were set

dotnet user-secrets list --project "C:\Users\raulc_wut\source\repos\ChurchManagementSystem\ChurchManagementSystem.csproj"

5) Restart your application (stop debugging / IIS Express) so the secrets are loaded by the app.

Notes
- User Secrets store data locally in %APPDATA% and are NOT committed to source control.
- For CI/CD or production, use environment variables or Azure Key Vault instead. To set environment variables in Windows PowerShell:

setx Twilio__AccountSid "AC_your_account_sid"
setx Twilio__AuthToken "your_auth_token"
setx Twilio__PhoneNumber "+1XXXXXXXXXX"
setx Twilio__VerifyServiceSid "VAXXXXX"

(The double underscore maps to a colon in IConfiguration: Twilio__AccountSid => Twilio:AccountSid)

Security reminder
- Do not commit secrets to git. If you accidentally committed credentials, rotate them immediately.
