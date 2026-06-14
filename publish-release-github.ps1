param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+([\-+][0-9A-Za-z.-]+)?$')]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$RepositoryUrl,

    [string]$Channel = "win",
    [switch]$Prerelease
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$localDotnet = Join-Path $root ".dotnet\dotnet.exe"
$dotnet = if (Test-Path $localDotnet) { $localDotnet } else { "dotnet" }
$releaseDir = Join-Path $root "artifacts\velopack-releases"

if ([string]::IsNullOrWhiteSpace($env:ETP_GITHUB_TOKEN)) {
    throw "Set ETP_GITHUB_TOKEN to a GitHub token with release access."
}
if (-not (Test-Path $releaseDir)) {
    throw "No Velopack release exists. Run build-velopack-release.ps1 first."
}

$arguments = @(
    "tool", "run", "vpk", "--", "upload", "github",
    "--repoUrl", $RepositoryUrl,
    "--token", $env:ETP_GITHUB_TOKEN,
    "--outputDir", $releaseDir,
    "--channel", $Channel,
    "--publish", "true",
    "--releaseName", "Enterprise Time Planner $Version",
    "--tag", "v$Version"
)
if ($Prerelease) { $arguments += @("--pre", "true") }

Push-Location $root
try {
    & $dotnet tool restore
    & $dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw "Publishing the GitHub release failed." }
    Write-Host "GitHub release v$Version published."
}
finally {
    Pop-Location
}
