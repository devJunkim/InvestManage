using System.Collections.ObjectModel;
using InvestManage.Client.Services;
using InvestManage.Contracts.Portfolio;
using InvestManage.Contracts.Users;
using InvestManage.Contracts.Investments;

namespace InvestManage.Wpf.ViewModels;

public sealed record DashboardAccountOption(Guid? Id, string Name);
public enum DashboardChartRange
{
    Last7Days, LastMonth, Last30Days, Last90Days, Last12Months,
    ThisQuarter, LastQuarter, Last6Months, YearToDate, LastYear
}
public sealed record DashboardChartRangeOption(DashboardChartRange Range, string Label);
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
    private DashboardChartRangeOption selectedChartRange;
    private DateOnly? chartDate;
    private Guid? chartAccountId;
    private int chartRequestVersion;
    private bool isChartLoading;
    private string? chartErrorMessage;

    public DashboardViewModel(IInvestManageApiClient client)
    {
        this.client = client;
        selectedChartRange = ChartRanges[4];
        RefreshCommand = new AsyncCommand(RefreshAsync);
    }

    public ObservableCollection<DashboardAccountOption> Accounts { get; } = [];
    public ObservableCollection<DashboardHolding> Holdings { get; } = [];
    public ObservableCollection<DashboardMover> TopMovers { get; } = [];
    public IReadOnlyList<DashboardChartRangeOption> ChartRanges { get; } =
    [
        new(DashboardChartRange.Last7Days, "Last 7 days"),
        new(DashboardChartRange.LastMonth, "Last month"),
        new(DashboardChartRange.Last30Days, "Last 30 days"),
        new(DashboardChartRange.Last90Days, "Last 90 days"),
        new(DashboardChartRange.Last12Months, "Last 12 months"),
        new(DashboardChartRange.ThisQuarter, "This quarter"),
        new(DashboardChartRange.LastQuarter, "Last quarter"),
        new(DashboardChartRange.Last6Months, "Last 6 months"),
        new(DashboardChartRange.YearToDate, "Year to date"),
        new(DashboardChartRange.LastYear, "Last year")
    ];
    public DashboardChartRangeOption SelectedChartRange
    {
        get => selectedChartRange;
        set
        {
            if (value is not null && SetProperty(ref selectedChartRange, value) && chartDate is { } date)
                _ = LoadChartAsync(chartAccountId, date);
        }
    }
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
    public bool IsChartLoading { get => isChartLoading; private set => SetProperty(ref isChartLoading, value); }
    public string? ChartErrorMessage { get => chartErrorMessage; private set => SetProperty(ref chartErrorMessage, value); }

    public Task SetCurrentUserAsync(UserResponse? user)
    {
        currentUser = user;
        chartRequestVersion++;
        chartDate = null;
        chartAccountId = null;
        Accounts.Clear();
        Holdings.Clear();
        TopMovers.Clear();
        MarketValue = null;
        TotalGain = null;
        DailyChange = null;
        PeriodChange = null;
        PortfolioChartLines = [];
        ChartErrorMessage = null;
        IsChartLoading = false;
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
        chartRequestVersion++;
        chartDate = null;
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
        }
        chartDate = date;
        chartAccountId = SelectedAccount.Id;
        await LoadChartAsync(chartAccountId, date);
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

    private async Task LoadChartAsync(Guid? accountId, DateOnly date)
    {
        if (currentUser is null) return;
        var requestVersion = ++chartRequestVersion;
        var userId = currentUser.Id;
        var (from, to) = GetChartDates(SelectedChartRange.Range, date);
        ChartErrorMessage = null;
        IsChartLoading = true;
        PortfolioChartLines = [];
        PeriodChange = null;
        PeriodChangePercent = null;
        try
        {
            var series = accountId is Guid id
                ? await client.GetAccountSeriesAsync(id, from, to)
                : await client.GetPortfolioSeriesAsync(userId, from, to);
            if (requestVersion == chartRequestVersion)
                BuildChart(series);
        }
        catch (Exception exception)
        {
            if (requestVersion == chartRequestVersion)
                ChartErrorMessage = exception.Message;
        }
        finally
        {
            if (requestVersion == chartRequestVersion)
                IsChartLoading = false;
        }
    }

    public static (DateOnly From, DateOnly To) GetChartDates(DashboardChartRange range, DateOnly asOfDate)
    {
        var monthStart = new DateOnly(asOfDate.Year, asOfDate.Month, 1);
        var quarterStart = new DateOnly(asOfDate.Year, (asOfDate.Month - 1) / 3 * 3 + 1, 1);
        return range switch
        {
            DashboardChartRange.Last7Days => (asOfDate.AddDays(-6), asOfDate),
            DashboardChartRange.LastMonth => (monthStart.AddMonths(-1), monthStart.AddDays(-1)),
            DashboardChartRange.Last30Days => (asOfDate.AddDays(-29), asOfDate),
            DashboardChartRange.Last90Days => (asOfDate.AddDays(-89), asOfDate),
            DashboardChartRange.Last12Months => (asOfDate.AddYears(-1), asOfDate),
            DashboardChartRange.ThisQuarter => (quarterStart, asOfDate),
            DashboardChartRange.LastQuarter => (quarterStart.AddMonths(-3), quarterStart.AddDays(-1)),
            DashboardChartRange.Last6Months => (asOfDate.AddMonths(-6), asOfDate),
            DashboardChartRange.YearToDate => (new DateOnly(asOfDate.Year, 1, 1), asOfDate),
            DashboardChartRange.LastYear => (new DateOnly(asOfDate.Year - 1, 1, 1),
                new DateOnly(asOfDate.Year - 1, 12, 31)),
            _ => throw new ArgumentOutOfRangeException(nameof(range))
        };
    }
}
