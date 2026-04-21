# Apply migration by resolving LocalDB named pipe and invoking sqlcmd
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File .\apply_migration_using_localdb_pipe.ps1

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$sqlFile = Join-Path $repoRoot "ChurchManagementSystem\Data\Migrations\migration_CreateDbAndAddShortCode.sql"
if (-not (Test-Path $sqlFile)) { Write-Error "SQL file not found: $sqlFile"; exit 1 }

$instanceName = "MSSQLLocalDB"

# Ensure instance exists
$sqllocaldb = Get-Command sqllocaldb -ErrorAction SilentlyContinue
if (-not $sqllocaldb) { Write-Error "sqllocaldb not found. Ensure SQL Server Express LocalDB is installed."; exit 1 }

try {
    $info = & sqllocaldb info $instanceName 2>&1
} catch {
    Write-Error "Failed to run sqllocaldb info: $_"; exit 1
}

if ($LASTEXITCODE -ne 0) { Write-Error "sqllocaldb returned an error: $info"; exit 1 }

# Extract the Instance pipe name line
$pipeLine = $info | Where-Object { $_ -match "Instance pipe name" }
if (-not $pipeLine) {
    Write-Host "Instance not started. Attempting to start $instanceName..."
    & sqllocaldb start $instanceName
    $info = & sqllocaldb info $instanceName
    $pipeLine = $info | Where-Object { $_ -match "Instance pipe name" }
}

if (-not $pipeLine) { Write-Error "Could not find LocalDB instance pipe name for $instanceName."; exit 1 }

# Pipe line looks like: Instance pipe name: np:\\.\pipe\LOCALDB#XXXXXX\tsql\query
$pipe = $pipeLine -replace '.*Instance pipe name:\s*', ''
$pipe = $pipe.Trim()
Write-Host "Resolved LocalDB pipe: $pipe"

# Now run sqlcmd against the named pipe
$sqlcmdPath = (Get-Command sqlcmd -ErrorAction SilentlyContinue).Source
if ($sqlcmdPath) {
    Write-Host "Running sqlcmd against pipe"
    & sqlcmd -S $pipe -i $sqlFile
    if ($LASTEXITCODE -eq 0) { Write-Host "SQL applied successfully via sqlcmd."; exit 0 } else { Write-Error "sqlcmd failed with exit code $LASTEXITCODE"; exit $LASTEXITCODE }
} else {
    Write-Host "sqlcmd not found. Trying Invoke-Sqlcmd (SqlServer module)."
    if (-not (Get-Module -ListAvailable -Name SqlServer)) {
        Write-Host "SqlServer module not found. Attempting to install (CurrentUser)."
        try { Install-Module -Name SqlServer -Scope CurrentUser -Force -ErrorAction Stop } catch { Write-Error "Failed to install SqlServer module. Please install sqlcmd or SqlServer module and retry."; exit 1 }
    }
    try { Import-Module SqlServer -ErrorAction Stop } catch { Write-Error "Failed to import SqlServer module."; exit 1 }

    try {
        Invoke-Sqlcmd -ServerInstance $pipe -InputFile $sqlFile -ErrorAction Stop
        Write-Host "SQL applied successfully via Invoke-Sqlcmd."
        exit 0
    } catch { Write-Error "Invoke-Sqlcmd failed: $_"; exit 1 }
}
