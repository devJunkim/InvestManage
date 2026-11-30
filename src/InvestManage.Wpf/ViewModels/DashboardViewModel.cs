using System.Collections.ObjectModel;
using InvestManage.Client.Services;
using InvestManage.Contracts.Portfolio;
using InvestManage.Contracts.Users;
using InvestManage.Contracts.Investments;

namespace InvestManage.Wpf.ViewModels;

public sealed record DashboardAccountOption(Guid? Id, string Name);
public sealed record DashboardHolding(string Account, string Code, string Name, string Currency,
    decimal Units, decimal BookCost, decimal? MarketValue, decimal? TotalGain,
    DateOnly? PriceDate);

public sealed class DashboardViewModel : OperationalViewModel
{
    private readonly IInvestManageApiClient client;
    private UserResponse? currentUser;
    private DashboardAccountOption? selectedAccount;
    private DateTime? asOfDate = DateTime.Today;
    private string currency = "CAD";
    private decimal? marketValue;
    private decimal? totalGain;
    private decimal netContributions;
    private int missingPriceCount;

    public DashboardViewModel(IInvestManageApiClient client)
    {
        this.client = client;
        RefreshCommand = new AsyncCommand(RefreshAsync);
    }

    public ObservableCollection<DashboardAccountOption> Accounts { get; } = [];
    public ObservableCollection<DashboardHolding> Holdings { get; } = [];
    public AsyncCommand RefreshCommand { get; }
    public DashboardAccountOption? SelectedAccount { get => selectedAccount; set => SetProperty(ref selectedAccount, value); }
    public DateTime? AsOfDate { get => asOfDate; set => SetProperty(ref asOfDate, value); }
    public string Currency { get => currency; private set => SetProperty(ref currency, value); }
    public decimal? MarketValue { get => marketValue; private set => SetProperty(ref marketValue, value); }
    public decimal? TotalGain { get => totalGain; private set => SetProperty(ref totalGain, value); }
    public decimal NetContributions { get => netContributions; private set => SetProperty(ref netContributions, value); }
    public int MissingPriceCount { get => missingPriceCount; private set => SetProperty(ref missingPriceCount, value); }

    public Task SetCurrentUserAsync(UserResponse? user)
    {
        currentUser = user;
        Accounts.Clear();
        Holdings.Clear();
        MarketValue = null;
        TotalGain = null;
        return user is null ? Task.CompletedTask : RefreshAsync();
    }

    public Task RefreshAsync() => RunAsync(async () =>
    {
        if (currentUser is null) return;
        if (AsOfDate is null) throw new InvalidOperationException("Select a valuation date.");
        var selectedId = SelectedAccount?.Id;
        var accounts = await client.GetAccountsAsync(currentUser.Id, true);
        Accounts.Clear();
        Accounts.Add(new DashboardAccountOption(null, "All accounts"));
        foreach (var account in accounts) Accounts.Add(new DashboardAccountOption(account.Id, account.Name));
        SelectedAccount = Accounts.FirstOrDefault(account => account.Id == selectedId) ?? Accounts[0];

        var date = DateOnly.FromDateTime(AsOfDate.Value);
        var catalog = (await client.GetInvestmentItemsAsync(
            new InvestmentItemFilter(null, null, null, null, true))).ToDictionary(item => item.Id);
        Holdings.Clear();
        if (SelectedAccount.Id is Guid accountId)
        {
            var result = await client.GetAccountValuationAsync(accountId, date);
            Currency = result.CurrencyCode;
            MarketValue = result.MarketValue;
            TotalGain = result.TotalGain;
            NetContributions = result.NetContributions;
            MissingPriceCount = result.MissingPriceCount;
            AddRows(result, catalog);
        }
        else
        {
            var result = await client.GetPortfolioValuationAsync(currentUser.Id, date);
            Currency = result.CurrencyCode;
            MarketValue = result.MarketValue;
            TotalGain = result.TotalGain;
            NetContributions = result.NetContributions;
            MissingPriceCount = result.MissingPriceCount;
            foreach (var account in result.Accounts) AddRows(account, catalog);
        }

        StatusMessage = accounts.Count == 0
            ? "No accounts yet. Open Accounts to create your first account."
            : Holdings.Count == 0 || Holdings.All(holding => holding.Units == 0)
                ? "No holdings yet. Assign an investment to an account, then record a buy transaction."
                : MissingPriceCount > 0
                    ? $"{MissingPriceCount} held investment(s) lack a price as of {date:yyyy-MM-dd}. Open Prices to add one."
                    : $"Showing {Holdings.Count} investments as of {date:yyyy-MM-dd}.";
    }, "Loading dashboard…");

    private void AddRows(AccountValuationResponse account, IReadOnlyDictionary<Guid, InvestmentItemResponse> catalog)
    {
        foreach (var value in account.Investments)
        {
            catalog.TryGetValue(value.InvestmentItemId, out var item);
            Holdings.Add(new DashboardHolding(account.AccountName, item?.Code ?? "?", item?.Name ?? "Unknown investment",
                value.CurrencyCode, value.Units, value.BookCost, value.MarketValue, value.TotalGain, value.PriceDate));
        }
    }
}
