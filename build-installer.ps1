$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$localDotnet = Join-Path $root ".dotnet\dotnet.exe"
$dotnet = if (Test-Path $localDotnet) { $localDotnet } else { "dotnet" }

Push-Location $root
try {
    & $dotnet restore .\EnterpriseTimePlanner.sln
    & $dotnet test .\tests\EnterpriseTimePlanner.Tests\EnterpriseTimePlanner.Tests.csproj -c Release --no-restore
    & $dotnet publish .\src\EnterpriseTimePlanner.App\EnterpriseTimePlanner.App.csproj `
        -c Release -r win-x64 --self-contained true `
        -o .\artifacts\publish --no-restore
    & $dotnet build .\installer\EnterpriseTimePlanner.Installer.wixproj -c Release --no-restore

    $msi = Get-ChildItem .\installer\bin -Filter "EnterpriseTimePlanner-Setup.msi" -Recurse |
        Select-Object -First 1
    if ($null -eq $msi) {
        throw "The installer build completed but the MSI was not found."
    }
    Write-Host "Installer created: $($msi.FullName)"
}
finally {
    Pop-Location
}
