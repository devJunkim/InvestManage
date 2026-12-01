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
public sealed record DashboardMover(string Code, string Name, decimal? MarketValue,
    decimal? Change, decimal? ChangePercent)
{
    public bool IsNegative => Change < 0;
    public string ChangeText => Change is null ? "Previous price unavailable"
        : $"{(Change > 0 ? "+" : "")}{Change.Value:N2}{(ChangePercent.HasValue ? $" ({ChangePercent:N2}%)" : "")} {(Change < 0 ? "▼" : Change > 0 ? "▲" : "●")}";
}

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
    private decimal? dailyChange;
    private decimal? dailyChangePercent;
    private decimal? periodChange;
    private decimal? periodChangePercent;
    private IReadOnlyList<ChartLine> portfolioChartLines = [];

    public DashboardViewModel(IInvestManageApiClient client)
    {
        this.client = client;
        RefreshCommand = new AsyncCommand(RefreshAsync);
    }

    public ObservableCollection<DashboardAccountOption> Accounts { get; } = [];
    public ObservableCollection<DashboardHolding> Holdings { get; } = [];
    public ObservableCollection<DashboardMover> TopMovers { get; } = [];
    public AsyncCommand RefreshCommand { get; }
    public DashboardAccountOption? SelectedAccount { get => selectedAccount; set => SetProperty(ref selectedAccount, value); }
    public DateTime? AsOfDate { get => asOfDate; set => SetProperty(ref asOfDate, value); }
    public string Currency { get => currency; private set => SetProperty(ref currency, value); }
    public decimal? MarketValue { get => marketValue; private set => SetProperty(ref marketValue, value); }
    public decimal? TotalGain { get => totalGain; private set => SetProperty(ref totalGain, value); }
    public decimal NetContributions { get => netContributions; private set => SetProperty(ref netContributions, value); }
    public int MissingPriceCount { get => missingPriceCount; private set => SetProperty(ref missingPriceCount, value); }
    public decimal? DailyChange { get => dailyChange; private set { if (SetProperty(ref dailyChange, value)) { OnPropertyChanged(nameof(DailyChangeText)); OnPropertyChanged(nameof(IsDailyChangeNegative)); } } }
    public decimal? DailyChangePercent { get => dailyChangePercent; private set { if (SetProperty(ref dailyChangePercent, value)) OnPropertyChanged(nameof(DailyChangeText)); } }
    public string DailyChangeText => DailyChange is null ? "Unavailable"
        : $"{Currency} {(DailyChange > 0 ? "+" : "")}{DailyChange.Value:N2}{(DailyChangePercent.HasValue ? $" ({DailyChangePercent:N2}%)" : "")} {(DailyChange < 0 ? "▼" : DailyChange > 0 ? "▲" : "●")}";
    public bool IsDailyChangeNegative => DailyChange < 0;
    public decimal? PeriodChange { get => periodChange; private set { if (SetProperty(ref periodChange, value)) { OnPropertyChanged(nameof(PeriodChangeText)); OnPropertyChanged(nameof(IsPeriodChangeNegative)); } } }
    public decimal? PeriodChangePercent { get => periodChangePercent; private set { if (SetProperty(ref periodChangePercent, value)) OnPropertyChanged(nameof(PeriodChangeText)); } }
    public string PeriodChangeText => PeriodChange is null ? "Unavailable"
        : $"{Currency} {(PeriodChange > 0 ? "+" : "")}{PeriodChange.Value:N2}{(PeriodChangePercent.HasValue ? $" ({PeriodChangePercent:N2}%)" : "")} {(PeriodChange < 0 ? "▼" : PeriodChange > 0 ? "▲" : "●")}";
    public bool IsPeriodChangeNegative => PeriodChange < 0;
    public IReadOnlyList<ChartLine> PortfolioChartLines { get => portfolioChartLines; private set => SetProperty(ref portfolioChartLines, value); }

    public Task SetCurrentUserAsync(UserResponse? user)
    {
        currentUser = user;
        Accounts.Clear();
        Holdings.Clear();
        TopMovers.Clear();
        MarketValue = null;
        TotalGain = null;
        DailyChange = null;
        PeriodChange = null;
        PortfolioChartLines = [];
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
        TopMovers.Clear();
        DailyChange = null;
        DailyChangePercent = null;
        PeriodChange = null;
        PeriodChangePercent = null;
        PortfolioChartLines = [];
        var previousDate = date.AddDays(-1);
        if (SelectedAccount.Id is Guid accountId)
        {
            var result = await client.GetAccountValuationAsync(accountId, date);
            var previous = await client.GetAccountValuationAsync(accountId, previousDate);
            Currency = result.CurrencyCode;
            MarketValue = result.MarketValue;
            TotalGain = result.TotalGain;
            NetContributions = result.NetContributions;
            MissingPriceCount = result.MissingPriceCount;
            AddRows(result, catalog);
            BuildMovers(result.Investments, previous.Investments, catalog);
            var series = await client.GetAccountSeriesAsync(accountId, date.AddYears(-1), date);
            BuildChart(series);
        }
        else
        {
            var result = await client.GetPortfolioValuationAsync(currentUser.Id, date);
            var previous = await client.GetPortfolioValuationAsync(currentUser.Id, previousDate);
            Currency = result.CurrencyCode;
            MarketValue = result.MarketValue;
            TotalGain = result.TotalGain;
            NetContributions = result.NetContributions;
            MissingPriceCount = result.MissingPriceCount;
            foreach (var account in result.Accounts) AddRows(account, catalog);
            BuildMovers(result.Accounts.SelectMany(account => account.Investments),
                previous.Accounts.SelectMany(account => account.Investments), catalog);
            var series = await client.GetPortfolioSeriesAsync(currentUser.Id, date.AddYears(-1), date);
            BuildChart(series);
        }
        OnPropertyChanged(nameof(DailyChangeText));
        OnPropertyChanged(nameof(PeriodChangeText));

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

    private void BuildMovers(IEnumerable<InvestmentValuationResponse> current,
        IEnumerable<InvestmentValuationResponse> previous,
        IReadOnlyDictionary<Guid, InvestmentItemResponse> catalog)
    {
        var previousByHolding = previous.ToDictionary(value => (value.AccountId, value.InvestmentItemId));
        var rows = current.Where(value => value.Units > 0).Select(value =>
        {
            previousByHolding.TryGetValue((value.AccountId, value.InvestmentItemId), out var prior);
            var change = value.Price.HasValue && prior?.Price.HasValue == true
                ? value.Units * (value.Price.Value - prior.Price.Value) : (decimal?)null;
            var priorValue = prior?.Price is > 0 ? value.Units * prior.Price.Value : (decimal?)null;
            return (Value: value, Change: change, PriorValue: priorValue);
        }).ToArray();

        foreach (var group in rows.GroupBy(row => row.Value.InvestmentItemId)
                     .OrderByDescending(group => group.Sum(row => Math.Abs(row.Change ?? 0m))))
        {
            catalog.TryGetValue(group.Key, out var item);
            var comparable = group.All(row => row.Change.HasValue && row.PriorValue.HasValue);
            var change = comparable ? group.Sum(row => row.Change!.Value) : (decimal?)null;
            var priorValue = comparable ? group.Sum(row => row.PriorValue!.Value) : 0m;
            TopMovers.Add(new DashboardMover(item?.Code ?? "?", item?.Name ?? "Unknown investment",
                group.All(row => row.Value.MarketValue.HasValue)
                    ? group.Sum(row => row.Value.MarketValue!.Value) : null,
                change, priorValue > 0 && change.HasValue ? change / priorValue * 100m : null));
        }

        if (rows.All(row => row.Change.HasValue && row.PriorValue.HasValue))
        {
            DailyChange = rows.Sum(row => row.Change!.Value);
            var priorValue = rows.Sum(row => row.PriorValue!.Value);
            DailyChangePercent = priorValue > 0 ? DailyChange / priorValue * 100m : null;
        }
    }

    private void BuildChart(PortfolioSeriesResponse series)
    {
        PortfolioChartLines = [new ChartLine("Portfolio", series.CurrencyCode,
            ChartsViewModel.BuildValues(series.Points, ChartMode.MarketValue))];
        var first = series.Points.FirstOrDefault(point => point.MarketValue.HasValue)?.MarketValue;
        var last = series.Points.LastOrDefault(point => point.MarketValue.HasValue)?.MarketValue;
        if (first.HasValue && last.HasValue)
        {
            PeriodChange = last - first;
            PeriodChangePercent = first > 0 ? PeriodChange / first * 100m : null;
        }
    }
}
