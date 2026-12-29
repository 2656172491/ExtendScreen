# Requires a single already-authorized device. No driver or debug setting changes.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidateSet("HarmonyOS","Android")][string]$Platform,
    [ValidatePattern("^(extend|[0-9]{1,2})$")][string]$Display = "0",
    [ValidateRange(1024,65535)][int]$Port = 47832,
    [switch]$Touch
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$binary = Join-Path $root "ExtendScreen.Host.exe"
$project = Join-Path $root "windows/ExtendScreen.Host.csproj"
if (!(Test-Path $binary) -and !(Test-Path $project)) { throw "Missing host executable or project." }
$endpoint = "tcp:$Port"
$android = $Platform -eq "Android"
$tool = if ($android) { "adb" } else { "hdc" }
$bridge = (Get-Command $tool -CommandType Application -ErrorAction Stop).Source

function Invoke-DeviceBridge([string[]]$Parameters) {
    $text = (& $bridge @Parameters | Out-String)
    if ($LASTEXITCODE -ne 0 -or $text -match '(?i)\[fail\]|\[error\]|failed|unauthorized|offline') {
        throw "Device bridge error. Check USB, device authorization and occupied ports. $text"
    }
    return $text
}

if ($android) {
    $id = (Invoke-DeviceBridge @("-d","get-serialno")).Trim()
    if (!$id -or $id -eq "unknown") { throw "Connect one Android device over USB." }
    $selector = @("-s",$id)
    $connect = $selector + @("reverse","--no-rebind",$endpoint,$endpoint)
    $disconnect = $selector + @("reverse","--remove",$endpoint)
} else {
    $devices = @((Invoke-DeviceBridge @("list","targets")) -split "\r?\n" |
        Where-Object { $_.Trim() -and $_ -notmatch '^\[' })
    if ($devices.Count -ne 1 -or $devices[0] -match ':') { throw "Connect one HarmonyOS device over USB." }
    $selector = @("-t",$devices[0].Trim())
    $existing = Invoke-DeviceBridge ($selector + @("fport","ls"))
    if ($existing.Contains($endpoint)) { throw "Port already mapped. Choose another -Port." }
    $connect = $selector + @("rport",$endpoint,$endpoint)
    $disconnect = $selector + @("fport","rm",$endpoint,$endpoint)
}
$serverArgs = @("screen","127.0.0.1","$Display","$Port")
if ($Touch) { $serverArgs += "--touch" }
$created = $false
try {
    Invoke-DeviceBridge $connect | Out-Host
    $created = $true
    if (Test-Path $binary) { & $binary @serverArgs }
    else { & dotnet run --project $project -- @serverArgs }
    if ($LASTEXITCODE -ne 0) { throw "ExtendScreen exited with an error." }
} finally {
    if ($created) {
        try { Invoke-DeviceBridge $disconnect | Out-Host }
        catch { Write-Warning "Check the device mapping manually: $tool $disconnect" }
    }
}
