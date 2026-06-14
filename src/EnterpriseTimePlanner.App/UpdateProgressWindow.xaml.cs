using System.Windows;

namespace EnterpriseTimePlanner.App;

public partial class UpdateProgressWindow : Window
{
    public UpdateProgressWindow()
    {
        InitializeComponent();
    }

    public void SetProgress(int value, string? status = null)
    {
        DownloadProgress.Value = value;
        StatusText.Text = status ?? $"Downloaded {value}%";
    }
}
