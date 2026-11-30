using System.Net.Http;
using System.IO;
using System.Text.Json;
using System.Windows;
using InvestManage.Client.Services;
using InvestManage.Wpf.Configuration;
using InvestManage.Wpf.ViewModels;

namespace InvestManage.Wpf;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = ApiEndpointSettings.ForCurrentUser();
        Uri address;
        string? settingsWarning = null;
        try
        {
            address = settings.Load();
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException
            or ArgumentException or IOException or UnauthorizedAccessException)
        {
            address = ApiEndpointSettings.DefaultAddress;
            settingsWarning = $"Could not load saved API settings: {exception.Message} Using the default address.";
        }

        var httpClient = new HttpClient
        {
            BaseAddress = address,
            Timeout = TimeSpan.FromSeconds(15)
        };
        var apiClient = new InvestManageApiClient(httpClient);
        var viewModel = new MainViewModel(apiClient, settings, address, settingsWarning);
        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
    }
}
