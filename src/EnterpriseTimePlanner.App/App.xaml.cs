using System.IO;
using System.Windows;
using EnterpriseTimePlanner.Core;
using EnterpriseTimePlanner.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Velopack;

namespace EnterpriseTimePlanner.App;

public partial class App : Application
{
    private ServiceProvider? _services;

    [STAThread]
    private static void Main(string[] args)
    {
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var dataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Enterprise Time Planner");
            Directory.CreateDirectory(dataDirectory);
            var databasePath = Path.Combine(dataDirectory, "planner.db");

            var services = new ServiceCollection();
            services.AddDbContext<PlannerDbContext>(options =>
                options.UseSqlite($"Data Source={databasePath}"));
            services.AddScoped<IPlannerRepository, PlannerRepository>();
            services.AddScoped<IActivityRequestService, ActivityRequestService>();
            services.AddSingleton<IReportExporter, ReportExporter>();
            services.AddSingleton<UpdateService>();
            services.AddScoped<MainViewModel>();
            services.AddScoped<MainWindow>();
            _services = services.BuildServiceProvider();

            using var scope = _services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IPlannerRepository>().InitializeAsync();

            var window = _services.GetRequiredService<MainWindow>();
            window.Show();
            _ = CheckForUpdatesAsync(window);
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Enterprise Time Planner could not start.\n\n{exception.Message}",
                "Startup error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private async Task CheckForUpdatesAsync(Window owner)
    {
        if (_services is null)
            return;

        try
        {
            await _services.GetRequiredService<UpdateService>().CheckOnStartupAsync(owner);
        }
        catch
        {
            // Updates must never prevent the offline application from starting.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
