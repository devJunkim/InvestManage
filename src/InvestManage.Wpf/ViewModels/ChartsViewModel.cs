using System.Collections.ObjectModel;
using InvestManage.Client.Services;
using InvestManage.Contracts.Accounts;
using InvestManage.Contracts.Investments;
using InvestManage.Contracts.Portfolio;
using InvestManage.Contracts.Users;

namespace InvestManage.Wpf.ViewModels;

public enum ChartScope { Portfolio, Account, Investments }
public enum ChartMode { MarketValue, ReturnPercent, Normalized }
public enum ChartRange { OneMonth, YearToDate, OneYear, All, Custom }

public sealed class ChartInvestmentOption(InvestmentItemResponse item) : ObservableObject
{
    private bool isSelected;
    public Guid Id => item.Id;
    public string Label => $"{item.Code} — {item.Name}";
    public bool IsSelected { get => isSelected; set => SetProperty(ref isSelected, value); }
}

public sealed record ChartValue(DateOnly Date, decimal? Value, decimal? MarketValue,
    decimal NetContributions, decimal? TotalGain, int MissingPriceCount);
public sealed record ChartLine(string Name, string CurrencyCode, IReadOnlyList<ChartValue> Points);

public sealed class ChartsViewModel : OperationalViewModel
{
    private readonly IInvestManageApiClient client;
    private UserResponse? currentUser;
    private InvestmentAccountResponse? selectedAccount;
    private ChartScope scope;
    private ChartMode mode;
    private ChartRange range = ChartRange.OneYear;
    private DateTime? fromDate = DateTime.Today.AddYears(-1);
    private DateTime? toDate = DateTime.Today;
    private IReadOnlyList<ChartLine> chartLines = [];
    private IReadOnlyList<(string Name, string Currency, IReadOnlyList<PortfolioSeriesPointResponse> Points)> raw = [];

    public ChartsViewModel(IInvestManageApiClient client)
    {
        this.client = client;
        Scopes = Enum.GetValues<ChartScope>();
        Modes = Enum.GetValues<ChartMode>();
        Ranges = Enum.GetValues<ChartRange>();
        LoadOptionsCommand = new AsyncCommand(LoadOptionsAsync);
        RefreshCommand = new AsyncCommand(RefreshAsync);
    }

    public ObservableCollection<InvestmentAccountResponse> Accounts { get; } = [];
    public ObservableCollection<ChartInvestmentOption> Investments { get; } = [];
    public IReadOnlyList<ChartScope> Scopes { get; }
    public IReadOnlyList<ChartMode> Modes { get; }
    public IReadOnlyList<ChartRange> Ranges { get; }
    public AsyncCommand LoadOptionsCommand { get; }
    public AsyncCommand RefreshCommand { get; }
    public InvestmentAccountResponse? SelectedAccount { get => selectedAccount; set => SetProperty(ref selectedAccount, value); }
    public ChartScope Scope { get => scope; set => SetProperty(ref scope, value); }
    public ChartMode Mode
    {
        get => mode;
        set { if (SetProperty(ref mode, value)) RebuildLines(); }
    }
    public ChartRange Range
    {
        get => range;
        set
        {
            if (SetProperty(ref range, value) && value != ChartRange.Custom)
                ApplyRange(value);
        }
    }
    public DateTime? FromDate { get => fromDate; set => SetProperty(ref fromDate, value); }
    public DateTime? ToDate { get => toDate; set => SetProperty(ref toDate, value); }
    public IReadOnlyList<ChartLine> ChartLines { get => chartLines; private set => SetProperty(ref chartLines, value); }

    public Task SetCurrentUserAsync(UserResponse? user)
    {
        currentUser = user;
        Accounts.Clear();
        Investments.Clear();
        raw = [];
        ChartLines = [];
        return user is null ? Task.CompletedTask : LoadOptionsAsync();
    }

    public Task LoadOptionsAsync() => RunAsync(async () =>
    {
        if (currentUser is null) return;
        var previousAccount = SelectedAccount?.Id;
        var selectedIds = Investments.Where(option => option.IsSelected).Select(option => option.Id).ToHashSet();
        var accounts = await client.GetAccountsAsync(currentUser.Id, true);
        Accounts.Clear();
        foreach (var account in accounts) Accounts.Add(account);
        SelectedAccount = Accounts.FirstOrDefault(account => account.Id == previousAccount) ?? Accounts.FirstOrDefault();

        var items = new Dictionary<Guid, InvestmentItemResponse>();
        foreach (var account in accounts)
            foreach (var item in await client.GetAccountInvestmentsAsync(account.Id, true))
                items.TryAdd(item.Id, item);
        Investments.Clear();
        foreach (var item in items.Values.OrderBy(item => item.Code))
            Investments.Add(new ChartInvestmentOption(item) { IsSelected = selectedIds.Contains(item.Id) });
        StatusMessage = accounts.Count == 0
            ? "Create an account and assign an investment to start charting."
            : $"Loaded {accounts.Count} account(s) and {Investments.Count} investment(s).";
    }, "Loading chart choices…");

    public Task RefreshAsync() => RunAsync(async () =>
    {
        if (currentUser is null) throw new InvalidOperationException("Sign in to view charts.");
        if (FromDate is null || ToDate is null) throw new InvalidOperationException("Choose both chart dates.");
        var from = DateOnly.FromDateTime(FromDate.Value);
        var to = DateOnly.FromDateTime(ToDate.Value);
        if (from > to || to.DayNumber - from.DayNumber > 3652)
            throw new InvalidOperationException("Choose a date range of at most ten years.");

        IReadOnlyList<(string Name, string Currency, IReadOnlyList<PortfolioSeriesPointResponse> Points)> loaded;
        if (Scope == ChartScope.Portfolio)
        {
            var result = await client.GetPortfolioSeriesAsync(currentUser.Id, from, to);
            loaded = [("Portfolio", result.CurrencyCode, result.Points)];
        }
        else if (Scope == ChartScope.Account)
        {
            var account = SelectedAccount ?? throw new InvalidOperationException("Select an account.");
            var result = await client.GetAccountSeriesAsync(account.Id, from, to);
            loaded = [(account.Name, result.CurrencyCode, result.Points)];
        }
        else
        {
            var ids = Investments.Where(option => option.IsSelected).Select(option => option.Id).ToArray();
            if (ids.Length is 0 or > 10)
                throw new InvalidOperationException("Select between one and ten investments.");
            var result = await client.GetInvestmentSeriesAsync(currentUser.Id, ids, from, to);
            loaded = result.Select(item => (item.Code, item.Series.CurrencyCode, item.Series.Points)).ToArray();
        }

        raw = loaded;
        RebuildLines();
        StatusMessage = ChartLines.Count == 0 || ChartLines.All(line => line.Points.All(point => point.Value is null))
            ? "No chart values in this range. Record transactions and prices, or choose another range."
            : $"Showing {ChartLines.Count} series from {from:yyyy-MM-dd} to {to:yyyy-MM-dd}.";
    }, "Loading chart…");

    private void RebuildLines() => ChartLines = raw.Select(item => new ChartLine(item.Name, item.Currency,
        BuildValues(item.Points, Mode))).ToArray();

    public static IReadOnlyList<ChartValue> BuildValues(IReadOnlyList<PortfolioSeriesPointResponse> points, ChartMode mode)
    {
        var firstValue = points.FirstOrDefault(point => point.MarketValue > 0)?.MarketValue;
        return points.Select(point => new ChartValue(point.Date, mode switch
        {
            ChartMode.MarketValue => point.MarketValue,
            ChartMode.ReturnPercent => point.TotalGain.HasValue && point.NetContributions > 0
                ? decimal.Round(point.TotalGain.Value / point.NetContributions * 100m, 4) : null,
            ChartMode.Normalized => point.MarketValue.HasValue && firstValue > 0
                ? decimal.Round(point.MarketValue.Value / firstValue.Value * 100m, 4) : null,
            _ => null
        }, point.MarketValue, point.NetContributions, point.TotalGain, point.MissingPriceCount)).ToArray();
    }

    private void ApplyRange(ChartRange selected)
    {
        var today = DateTime.Today;
        ToDate = today;
        FromDate = selected switch
        {
            ChartRange.OneMonth => today.AddMonths(-1),
            ChartRange.YearToDate => new DateTime(today.Year, 1, 1),
            ChartRange.OneYear => today.AddYears(-1),
            ChartRange.All => today.AddDays(-3652),
            _ => FromDate
        };
    }
}
