# Apply SQL migration using System.Data.SqlClient (no sqlcmd required)
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File .\apply_migration_via_sqlclient.ps1

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$sqlFile = Join-Path $repoRoot "ChurchManagementSystem\Data\Migrations\migration_AddShortCode.sql"
if (-not (Test-Path $sqlFile)) { Write-Error "SQL file not found: $sqlFile"; exit 1 }

# Connection to LocalDB
$server = "(localdb)\\MSSQLLocalDB"
$database = "ChurchMgmtDb"
$connectionString = "Server=$server;Database=$database;Integrated Security=true;TrustServerCertificate=True;"

Write-Host "Using connection: $connectionString"

try {
    Add-Type -AssemblyName System.Data
    $sql = Get-Content $sqlFile -Raw

    # Split on GO batches (case-insensitive, newline delimited)
    $batches = $sql -split "(?im)^\s*GO\s*$"

    $conn = New-Object System.Data.SqlClient.SqlConnection $connectionString
    $conn.Open()

    foreach ($batch in $batches) {
        $trim = $batch.Trim()
        if ([string]::IsNullOrWhiteSpace($trim)) { continue }
        $cmd = $conn.CreateCommand()
        $cmd.CommandText = $trim
        $cmd.CommandTimeout = 120
        Write-Host "Executing batch..."
        $cmd.ExecuteNonQuery() | Out-Null
    }

    $conn.Close()
    Write-Host "Migration applied successfully."
    exit 0
}
catch {
    Write-Error "Failed to apply migration: $_"
    exit 1
}
