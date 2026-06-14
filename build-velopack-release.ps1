param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+([\-+][0-9A-Za-z.-]+)?$')]
    [string]$Version,

    [ValidateSet("Folder", "Http", "GitHub")]
    [string]$SourceType = "Folder",

    [string]$Source = "",
    [string]$GitHubRepositoryUrl = "",
    [string]$Channel = "win",
    [switch]$IncludePrereleases
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$localDotnet = Join-Path $root ".dotnet\dotnet.exe"
$dotnet = if (Test-Path $localDotnet) { $localDotnet } else { "dotnet" }
$publishDir = Join-Path $root "artifacts\velopack-publish"
$releaseDir = Join-Path $root "artifacts\velopack-releases"
$releaseNotes = Join-Path $root "RELEASE_NOTES.md"
$appProject = Join-Path $root "src\EnterpriseTimePlanner.App\EnterpriseTimePlanner.App.csproj"
$numericVersion = ($Version -split '[-+]')[0]

if ($SourceType -eq "GitHub" -and [string]::IsNullOrWhiteSpace($GitHubRepositoryUrl)) {
    throw "GitHubRepositoryUrl is required for a GitHub release source."
}
if ($SourceType -ne "GitHub" -and [string]::IsNullOrWhiteSpace($Source)) {
    throw "Source is required for a Folder or Http release source."
}
if (-not (Test-Path $releaseNotes)) {
    throw "RELEASE_NOTES.md was not found."
}

New-Item -ItemType Directory -Force $publishDir, $releaseDir | Out-Null

Push-Location $root
try {
    & $dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw "Velopack tool restore failed." }

    if ($SourceType -eq "Folder" -and (Test-Path $Source)
        -and (Get-ChildItem -LiteralPath $Source -File -ErrorAction SilentlyContinue | Select-Object -First 1)) {
        & $dotnet tool run vpk -- download local --path $Source --outputDir $releaseDir --channel $Channel
        if ($LASTEXITCODE -ne 0) { Write-Warning "Previous folder release could not be downloaded; creating a full release." }
    }
    elseif ($SourceType -eq "Http") {
        & $dotnet tool run vpk -- download http --url $Source --outputDir $releaseDir --channel $Channel
        if ($LASTEXITCODE -ne 0) { Write-Warning "Previous HTTP release could not be downloaded; creating a full release." }
    }
    elseif ($SourceType -eq "GitHub") {
        $downloadArgs = @(
            "tool", "run", "vpk", "--", "download", "github",
            "--repoUrl", $GitHubRepositoryUrl,
            "--outputDir", $releaseDir,
            "--channel", $Channel
        )
        if ($IncludePrereleases) { $downloadArgs += @("--pre", "true") }
        if (-not [string]::IsNullOrWhiteSpace($env:ETP_GITHUB_TOKEN)) {
            $downloadArgs += @("--token", $env:ETP_GITHUB_TOKEN)
        }
        & $dotnet @downloadArgs
        if ($LASTEXITCODE -ne 0) { Write-Warning "Previous GitHub release could not be downloaded; creating a full release." }
    }

    & $dotnet publish $appProject `
        -c Release -r win-x64 --self-contained true `
        -p:Version=$Version `
        -p:AssemblyVersion="$numericVersion.0" `
        -p:FileVersion="$numericVersion.0" `
        -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "Application publish failed." }

    $settings = [ordered]@{
        enabled = $true
        sourceType = $SourceType
        source = $Source
        githubRepositoryUrl = $GitHubRepositoryUrl
        includePrereleases = [bool]$IncludePrereleases
        channel = $Channel
    }
    $settings | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $publishDir "update-settings.json") -Encoding UTF8

    & $dotnet tool run vpk -- pack `
        --packId "EnterpriseTimePlanner" `
        --packVersion $Version `
        --packDir $publishDir `
        --mainExe "EnterpriseTimePlanner.exe" `
        --packTitle "Enterprise Time Planner" `
        --packAuthors "Enterprise Time Planner" `
        --releaseNotes $releaseNotes `
        --channel $Channel `
        --runtime "win-x64" `
        --outputDir $releaseDir `
        --shortcuts "StartMenuRoot" `
        --msi true
    if ($LASTEXITCODE -ne 0) { throw "Velopack packaging failed." }

    Write-Host "Velopack release $Version created in $releaseDir"
}
finally {
    Pop-Location
}
