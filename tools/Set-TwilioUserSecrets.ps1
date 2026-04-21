<#
PowerShell helper to store Twilio secrets in dotnet user-secrets for this project.
Run from PowerShell on your development machine.
#>
param(
    [string]$ProjectPath = "C:\Users\raulc_wut\source\repos\ChurchManagementSystem\ChurchManagementSystem.csproj",
    [string]$AccountSid,
    [string]$AuthToken
)

if (-not (Test-Path $ProjectPath)) {
    Write-Error "Project file not found: $ProjectPath. Update the script parameter -ProjectPath to point to your .csproj file."
    exit 1
}

if (-not $AccountSid) {
    $AccountSid = Read-Host "Enter Twilio AccountSid (AC...)"
}
if (-not $AuthToken) {
    $AuthToken = Read-Host "Enter Twilio AuthToken (hidden)" -AsSecureString
    $AuthToken = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($AuthToken))
}

Write-Host "Initializing user-secrets for project: $ProjectPath"
dotnet user-secrets init --project "$ProjectPath"

Write-Host "Storing Twilio:AccountSid"
dotnet user-secrets set "Twilio:AccountSid" "$AccountSid" --project "$ProjectPath"

Write-Host "Storing Twilio:AuthToken"
dotnet user-secrets set "Twilio:AuthToken" "$AuthToken" --project "$ProjectPath"

Write-Host "Done. Restart your application in Visual Studio to pick up the secrets."
