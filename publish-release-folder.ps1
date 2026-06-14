param(
    [Parameter(Mandatory = $true)]
    [string]$Path,
    [string]$Channel = "win"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$localDotnet = Join-Path $root ".dotnet\dotnet.exe"
$dotnet = if (Test-Path $localDotnet) { $localDotnet } else { "dotnet" }
$releaseDir = Join-Path $root "artifacts\velopack-releases"

if (-not (Test-Path $releaseDir)) {
    throw "No Velopack release exists. Run build-velopack-release.ps1 first."
}

New-Item -ItemType Directory -Force $Path | Out-Null
Push-Location $root
try {
    & $dotnet tool restore
    & $dotnet tool run vpk -- upload local `
        --path $Path `
        --outputDir $releaseDir `
        --channel $Channel `
        --regenerate true
    if ($LASTEXITCODE -ne 0) { throw "Publishing the release folder failed." }
    Write-Host "Release feed published to $Path"
}
finally {
    Pop-Location
}
