using InvestManage.Client.Services;
using InvestManage.Wpf.Configuration;

namespace InvestManage.Wpf.ViewModels;

public sealed class MainViewModel : OperationalViewModel
{
    private readonly IInvestManageApiClient apiClient;
    private string apiStatus = "API connection not checked";
    private int selectedTabIndex = 2;

    public MainViewModel(IInvestManageApiClient apiClient, ApiEndpointSettings? settings = null,
        Uri? currentAddress = null, string? settingsWarning = null)
    {
        this.apiClient = apiClient;
        UserAccess = new UserAccessViewModel(apiClient);
        Accounts = new AccountsViewModel(apiClient);
        Investments = new InvestmentsViewModel(apiClient);
        Transactions = new TransactionsViewModel(apiClient);
        Prices = new PricesViewModel(apiClient);
        Dashboard = new DashboardViewModel(apiClient);
        Charts = new ChartsViewModel(apiClient);
        Settings = new ApiSettingsViewModel(settings ?? ApiEndpointSettings.ForCurrentUser(),
            currentAddress ?? ApiEndpointSettings.DefaultAddress, settingsWarning);
        UserAccess.CurrentUserChanged += user =>
        {
            Accounts.SetCurrentUser(user);
            Transactions.SetCurrentUser(user);
            _ = Dashboard.SetCurrentUserAsync(user);
            _ = Charts.SetCurrentUserAsync(user);
            OnPropertyChanged(nameof(IsAuthenticated));
            OnPropertyChanged(nameof(ShowUserAccess));
            SelectedTabIndex = user is null ? 2 : 0;
        };
        CheckApiCommand = new AsyncCommand(CheckApiAsync);
    }

    public AccountsViewModel Accounts { get; }

    public UserAccessViewModel UserAccess { get; }

    public InvestmentsViewModel Investments { get; }

    public TransactionsViewModel Transactions { get; }
    public PricesViewModel Prices { get; }
    public DashboardViewModel Dashboard { get; }
    public ChartsViewModel Charts { get; }
    public ApiSettingsViewModel Settings { get; }

    public bool IsAuthenticated => UserAccess.IsAuthenticated;
    public bool ShowUserAccess => !IsAuthenticated;

    public int SelectedTabIndex
    {
        get => selectedTabIndex;
        set
        {
            if (SetProperty(ref selectedTabIndex, value) && value == 0 && IsAuthenticated)
            {
                _ = Dashboard.RefreshAsync();
            }
        }
    }

    public string ApiStatus
    {
        get => apiStatus;
        private set => SetProperty(ref apiStatus, value);
    }

    public AsyncCommand CheckApiCommand { get; }

    public async Task CheckApiAsync()
    {
        await RunAsync(async () =>
        {
            var status = await apiClient.GetSystemStatusAsync();
            ApiStatus = $"Connected to {status.Service} ({status.Environment})";
            StatusMessage = "API connection succeeded.";
        }, "Checking API connection…");

        if (ErrorMessage is not null)
        {
            ApiStatus = $"API unavailable: {ErrorMessage}";
        }
    }
}
