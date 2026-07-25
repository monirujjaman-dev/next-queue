[CmdletBinding(SupportsShouldProcess)]
param([string] $ServiceName = "NextQueueWorker")

$ErrorActionPreference = "Stop"
$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if (-not $service) {
    Write-Host "Service '$ServiceName' is not installed."
    return
}
if ($PSCmdlet.ShouldProcess($ServiceName, "Stop and remove Windows service")) {
    if ($service.Status -ne "Stopped") {
        Stop-Service -Name $ServiceName -Force
    }
    sc.exe delete $ServiceName | Out-Null
    Write-Host "Removed '$ServiceName'. Published files were preserved."
}
