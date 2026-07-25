[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $PublishDirectory,
    [string] $ServiceName = "NextQueueWorker",
    [string] $DisplayName = "Next Queue Worker",
    [string] $ServiceAccount = "NT SERVICE\NextQueueWorker"
)

$ErrorActionPreference = "Stop"
$resolvedPublishDirectory = (Resolve-Path -LiteralPath $PublishDirectory).Path
$executable = Join-Path $resolvedPublishDirectory "NextQueue.Worker.exe"
if (-not (Test-Path -LiteralPath $executable)) {
    throw "Worker executable not found: $executable"
}
if (Get-Service -Name $ServiceName -ErrorAction SilentlyContinue) {
    throw "Service '$ServiceName' already exists."
}

New-Service `
    -Name $ServiceName `
    -BinaryPathName "`"$executable`"" `
    -DisplayName $DisplayName `
    -StartupType Automatic `
    -Description "Distributed Next Queue message processor."

sc.exe failure $ServiceName reset= 86400 actions= restart/5000/restart/15000/restart/60000 | Out-Null
sc.exe failureflag $ServiceName 1 | Out-Null

$acl = Get-Acl -LiteralPath $resolvedPublishDirectory
$rule = New-Object System.Security.AccessControl.FileSystemAccessRule(
    $ServiceAccount,
    "ReadAndExecute,Write",
    "ContainerInherit,ObjectInherit",
    "None",
    "Allow")
$acl.SetAccessRule($rule)
Set-Acl -LiteralPath $resolvedPublishDirectory -AclObject $acl

Write-Host "Installed '$ServiceName'. Configure its environment and service identity before starting it."
