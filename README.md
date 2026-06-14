# Enterprise Time Planner

Enterprise Time Planner is an installable Windows desktop application for offline activity scheduling and approval. It uses C# WPF, MVVM, Entity Framework Core, SQLite, and a WiX MSI installer.

## Features

- Local users with Employee, Approver, and Administrator roles
- Configurable category-to-approver routing
- Activity requests with multiple time blocks
- Overlap detection across active requests
- Approve and reject actions for routed approvers
- Administrator approve/reject overrides with mandatory comments
- Immutable terminal status and row locking after a decision
- Full decision audit trail
- Weekly calendar and dashboard category charts
- Excel and PDF reports
- Per-user offline SQLite database under `%LOCALAPPDATA%\Enterprise Time Planner\planner.db`
- Self-contained x64 MSI installer for normal Windows installation
- Velopack startup update checks, release notes, download progress, installation, and automatic restart

## Build

Install the .NET 8 SDK. The WiX SDK is restored automatically as a NuGet SDK dependency.

```powershell
dotnet restore .\EnterpriseTimePlanner.sln
dotnet test .\tests\EnterpriseTimePlanner.Tests\EnterpriseTimePlanner.Tests.csproj
dotnet run --project .\src\EnterpriseTimePlanner.App\EnterpriseTimePlanner.App.csproj
```

## Create the Windows installer

```powershell
.\build-installer.ps1
```

The MSI is emitted under `installer\bin\Release`. It installs a self-contained `win-x64` application under Program Files and creates a Start Menu shortcut. The target PC does not need a separate .NET runtime.

The WiX MSI remains available for legacy/manual enterprise deployment. Velopack auto-update is active only when the application is installed from a Velopack-generated `Setup.exe` or MSI.

## Velopack Releases and Auto-Update

The application version is defined in `Directory.Build.props`. Keep it in semantic version format such as `1.1.0`, and update `RELEASE_NOTES.md` before every release.

The app checks for updates after its main window opens. When a newer release is found, it:

1. shows the new version and Markdown release notes;
2. asks the user whether to download;
3. displays download progress;
4. installs the downloaded release; and
5. restarts automatically.

Developer builds and legacy WiX installations skip update checks because they are not registered as Velopack installations.

### Private or Network Release Folder

Build a release whose installed clients read from a private UNC/network folder:

```powershell
.\build-velopack-release.ps1 `
  -Version 1.1.0 `
  -SourceType Folder `
  -Source "\\fileserver\software\EnterpriseTimePlanner\releases"

.\publish-release-folder.ps1 `
  -Path "\\fileserver\software\EnterpriseTimePlanner\releases"
```

Install the generated `EnterpriseTimePlanner-Setup.exe` or Velopack MSI from `artifacts\velopack-releases`.

### Static HTTPS Release Folder

Build against an HTTPS folder that serves `releases.win.json` and the package files:

```powershell
.\build-velopack-release.ps1 `
  -Version 1.1.0 `
  -SourceType Http `
  -Source "https://updates.example.com/enterprise-time-planner"
```

Upload the contents of `artifacts\velopack-releases` to that URL.

### GitHub Releases

For a public repository:

```powershell
.\build-velopack-release.ps1 `
  -Version 1.1.0 `
  -SourceType GitHub `
  -GitHubRepositoryUrl "https://github.com/your-organization/enterprise-time-planner"
```

For publishing or downloading from a private GitHub repository, set a token outside source control:

```powershell
$env:ETP_GITHUB_TOKEN = "github-token"
```

Then publish:

```powershell
.\publish-release-github.ps1 `
  -Version 1.1.0 `
  -RepositoryUrl "https://github.com/your-organization/enterprise-time-planner"
```

Clients reading a private GitHub repository also require `ETP_GITHUB_TOKEN` in their user or machine environment. For managed internal deployments, a private network/HTTPS release folder is usually easier because no GitHub token needs to be distributed to desktops.

The pinned Velopack SDK and CLI versions are both `1.2.0`; update them together.

The GitHub Actions workflow `.github/workflows/enterprise-time-planner-release.yml` provides a manual release action. Enter the semantic version and prerelease choice; it runs tests, packages the app, publishes the GitHub Release, and uploads the generated artifacts to the workflow run.

## First run

The application seeds three local demonstration identities:

- Alex Employee
- Morgan Approver
- Jordan Administrator

Use the identity selector in the header to exercise employee, routed approver, and administrator override workflows. Production deployments can replace this local identity selector with an organization identity provider while preserving the domain services.
