[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Server,
    [string] $UserName,
    [string] $SqlCmd = "sqlcmd"
)

$ErrorActionPreference = "Stop"
$scripts = @(
    "000_DATABASE_OPTIONS.sql",
    "001_APPLICATION_SCHEMA.sql",
    "002_TICKER_SCHEMA.sql",
    "003_SECURITY_EXTENSION.sql",
    "010_FUNCTIONS_AND_VIEWS.sql",
    "020_QUEUE_PROCEDURES.sql",
    "025_REFERENCE_SEED.sql",
    "030_ROLES_AND_GRANTS.sql"
)

foreach ($script in $scripts) {
    $path = Join-Path $PSScriptRoot $script
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Database script not found: $path"
    }
    Write-Host "Applying $script"
    $database = if ($script -eq "000_DATABASE_OPTIONS.sql") { "master" } else { "NextQueue" }
    $arguments = @("-C", "-b", "-d", $database, "-S", $Server, "-i", $path)
    if ($UserName) {
        $arguments += @("-U", $UserName)
    }
    & $SqlCmd @arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Database deployment failed while applying $script."
    }
}
