# Builds PC Meters in Release, installs it for the current user and starts it. Re-run after changes.
# Needs the .NET 11 SDK. On its first run the app registers its own delayed "start with Windows" task.
$ErrorActionPreference = 'Stop'
$target = Join-Path $env:LOCALAPPDATA 'Programs\PcMeters'

$running = Get-Process PcMeters -ErrorAction SilentlyContinue
if ($running) {
    $running | Stop-Process -Force
    $running | Wait-Process -Timeout 10
}

dotnet publish (Join-Path $PSScriptRoot 'PcMeters\PcMeters.csproj') -c Release -o $target --nologo
if ($LASTEXITCODE -ne 0) { throw "Publish failed ($LASTEXITCODE)" }

# Launched through Explorer so it does not stay tied to this terminal.
explorer.exe (Join-Path $target 'PcMeters.exe')
