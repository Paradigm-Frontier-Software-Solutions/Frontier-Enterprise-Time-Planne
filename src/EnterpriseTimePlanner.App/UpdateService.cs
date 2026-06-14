using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using Velopack;
using Velopack.Sources;

namespace EnterpriseTimePlanner.App;

public sealed class UpdateService
{
    private const string TokenEnvironmentVariable = "ETP_GITHUB_TOKEN";

    public async Task CheckOnStartupAsync(Window owner)
    {
        var settings = LoadSettings();
        if (!settings.Enabled)
            return;

        var manager = CreateManager(settings);
        if (!manager.IsInstalled)
            return;

        var update = await manager.CheckForUpdatesAsync();
        if (update is null)
            return;

        var release = update.TargetFullRelease;
        var currentVersion = manager.CurrentVersion?.ToString()
            ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)
            ?? "Unknown";
        var releaseNotes = string.IsNullOrWhiteSpace(release.NotesMarkdown)
            ? "No release notes were supplied."
            : release.NotesMarkdown.Trim();

        var answer = MessageBox.Show(
            owner,
            $"Enterprise Time Planner {release.Version} is available.\n\n" +
            $"Installed version: {currentVersion}\n\n" +
            $"Release notes:\n{releaseNotes}\n\n" +
            "Download the update now? The application will restart automatically.",
            "Update available",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        if (answer != MessageBoxResult.Yes)
            return;

        var progressWindow = new UpdateProgressWindow
        {
            Owner = owner
        };
        progressWindow.Show();

        try
        {
            IProgress<int> progress = new Progress<int>(value => progressWindow.SetProgress(value));
            await manager.DownloadUpdatesAsync(update, value => progress.Report(value));
            progressWindow.SetProgress(100, "Update downloaded. Restarting...");
            manager.ApplyUpdatesAndRestart(release);
        }
        catch (Exception exception)
        {
            progressWindow.Close();
            MessageBox.Show(
                owner,
                $"The update could not be installed.\n\n{exception.Message}",
                "Update failed",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static UpdateManager CreateManager(UpdateSettings settings)
    {
        var options = new UpdateOptions
        {
            ExplicitChannel = string.IsNullOrWhiteSpace(settings.Channel) ? null : settings.Channel
        };

        if (settings.SourceType.Equals("GitHub", StringComparison.OrdinalIgnoreCase))
        {
            var token = Environment.GetEnvironmentVariable(TokenEnvironmentVariable);
            var source = new GithubSource(
                settings.GithubRepositoryUrl,
                string.IsNullOrWhiteSpace(token) ? null : token,
                settings.IncludePrereleases);
            return new UpdateManager(source, options);
        }

        if (string.IsNullOrWhiteSpace(settings.Source))
            throw new InvalidOperationException("The Velopack update source is not configured.");

        return new UpdateManager(settings.Source, options);
    }

    private static UpdateSettings LoadSettings()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "update-settings.json");
        if (!File.Exists(path))
            return new UpdateSettings();

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<UpdateSettings>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new UpdateSettings();
    }

    private sealed class UpdateSettings
    {
        public bool Enabled { get; init; }
        public string SourceType { get; init; } = "Folder";
        public string Source { get; init; } = "";
        public string GithubRepositoryUrl { get; init; } = "";
        public bool IncludePrereleases { get; init; }
        public string Channel { get; init; } = "win";
    }
}
