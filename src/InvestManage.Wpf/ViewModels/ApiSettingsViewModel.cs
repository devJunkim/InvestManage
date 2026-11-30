using System.IO;
using InvestManage.Wpf.Configuration;

namespace InvestManage.Wpf.ViewModels;

public sealed class ApiSettingsViewModel : OperationalViewModel
{
    private readonly ApiEndpointSettings settings;
    private string apiBaseUrl;

    public ApiSettingsViewModel(ApiEndpointSettings settings, Uri currentAddress, string? loadWarning = null)
    {
        this.settings = settings;
        CurrentAddress = currentAddress.AbsoluteUri;
        apiBaseUrl = CurrentAddress;
        SaveCommand = new RelayCommand(Save);
        if (loadWarning is not null)
        {
            ErrorMessage = loadWarning;
        }
    }

    public string CurrentAddress { get; }

    public string ApiBaseUrl
    {
        get => apiBaseUrl;
        set => SetProperty(ref apiBaseUrl, value);
    }

    public RelayCommand SaveCommand { get; }

    public void Save()
    {
        ErrorMessage = null;
        try
        {
            var address = settings.Save(ApiBaseUrl);
            ApiBaseUrl = address.AbsoluteUri;
            StatusMessage = address.AbsoluteUri == CurrentAddress
                ? "API address saved."
                : "API address saved. Restart InvestManage to connect to the new address.";
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            ErrorMessage = exception.Message;
            StatusMessage = "The settings could not be saved.";
        }
    }
}
