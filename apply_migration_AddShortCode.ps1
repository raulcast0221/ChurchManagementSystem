# Applies the migration_AddShortCode.sql to the ChurchMgmtDb LocalDB database.
# Run from PowerShell in the repo root:
# pwsh -NoProfile -ExecutionPolicy Bypass -File .\apply_migration_AddShortCode.ps1

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$sqlFile = Join-Path $repoRoot "ChurchManagementSystem\Data\Migrations\migration_AddShortCode.sql"

if (-not (Test-Path $sqlFile)) {
    Write-Error "SQL file not found: $sqlFile"
    exit 1
}

$server = "(localdb)\\MSSQLLocalDB"
$database = "ChurchMgmtDb"

# Prefer sqlcmd
try {
    $sqlcmd = Get-Command sqlcmd -ErrorAction SilentlyContinue
    if ($sqlcmd) {
        Write-Host "Running sqlcmd against $server/$database..."
        & sqlcmd -S $server -d $database -i $sqlFile
        if ($LASTEXITCODE -ne 0) { Write-Error "sqlcmd exited with code $LASTEXITCODE"; exit $LASTEXITCODE }
        Write-Host "SQL applied successfully."
        exit 0
    }
    else {
        Write-Host "sqlcmd not found. Trying Invoke-Sqlcmd (requires SqlServer module)."
        if (-not (Get-Module -ListAvailable -Name SqlServer)) {
            Write-Host "SqlServer module not found. Attempting to install (CurrentUser)."
            try {
                Install-Module -Name SqlServer -Scope CurrentUser -Force -ErrorAction Stop
            }
            catch {
                Write-Error "Failed to install SqlServer module. Please install sqlcmd or the SqlServer PowerShell module and retry.";
                exit 1
            }
        }

        try {
            Import-Module SqlServer -ErrorAction Stop
            Invoke-Sqlcmd -ServerInstance $server -Database $database -InputFile $sqlFile -ErrorAction Stop
            Write-Host "SQL applied successfully via Invoke-Sqlcmd."
            exit 0
        }
        catch {
            Write-Error "Invoke-Sqlcmd failed: $_"
            exit 1
        }
    }
}
catch {
    Write-Error "Unexpected error: $_"
    exit 1
}
