# Builds the downloadable copies: one self-contained exe per processor type, nothing to install first.
$ErrorActionPreference = 'Stop'

foreach ($platform in 'win-x64', 'win-arm64') {
    $out = Join-Path $PSScriptRoot "dist\$platform"
    dotnet publish (Join-Path $PSScriptRoot 'PcMeters\PcMeters.csproj') -c Release -r $platform --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none -o $out --nologo
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $platform ($LASTEXITCODE)" }
}

Get-ChildItem (Join-Path $PSScriptRoot 'dist\*\PcMeters.exe') |
    ForEach-Object { '{0}  {1:N0} MB' -f $_.FullName, ($_.Length / 1MB) }
