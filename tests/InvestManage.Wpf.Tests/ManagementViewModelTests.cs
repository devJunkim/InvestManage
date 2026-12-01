using InvestManage.Client.Services;
using InvestManage.Contracts;
using InvestManage.Contracts.Accounts;
using InvestManage.Contracts.Investments;
using InvestManage.Contracts.Transactions;
using InvestManage.Contracts.Prices;
using InvestManage.Contracts.Portfolio;
using InvestManage.Contracts.Users;
using InvestManage.Wpf.ViewModels;
using InvestManage.Wpf.Views;

namespace InvestManage.Wpf.Tests;

public sealed class ManagementViewModelTests
{
    [Fact]
    public void DashboardChartAxis_UsesReadableCurrencyLabels()
    {
        Assert.Equal("$280K", ChartPlot.FormatCurrencyAxisLabel(280_000m, 50_000m, "CAD", 300_000m));
        Assert.Equal("$1,986", ChartPlot.FormatCurrencyAxisLabel(1_986.15m, 1m, "CAD", 2_000m));
        Assert.Equal("€1.5M", ChartPlot.FormatCurrencyAxisLabel(1_500_000m, 100_000m, "EUR", 2_000_000m));
    }

    [Fact]
    public async Task Charts_LoadSelectedInvestmentAndSwitchDisplayMode()
    {
        var api = new FakeApiClient();
        api.Accounts.Add(new InvestmentAccountResponse(AccountId, UserId, "RRSP",
            InvestmentAccountType.RegisteredRetirementSavingsPlan, "CAD", false));
        api.Assigned.Add(Item());
        var date = new DateOnly(2026, 11, 29);
        api.InvestmentSeriesResult =
        [
            new InvestmentSelectionSeriesResponse(ItemId, "TDB3046", "Fund",
                new PortfolioSeriesResponse("CAD", date, date,
                    [new PortfolioSeriesPointResponse(date, 100m, 120m, 20m, 0)]))
        ];
        var viewModel = new ChartsViewModel(api);
        await viewModel.SetCurrentUserAsync(User());
        viewModel.Scope = ChartScope.Investments;
        Assert.Single(viewModel.Investments).IsSelected = true;
        viewModel.Range = ChartRange.Custom;
        viewModel.FromDate = date.ToDateTime(TimeOnly.MinValue);
        viewModel.ToDate = date.ToDateTime(TimeOnly.MinValue);

        await viewModel.RefreshAsync();

        Assert.Equal(ItemId, Assert.Single(api.LastChartSelection!));
        Assert.Equal(120m, Assert.Single(Assert.Single(viewModel.ChartLines).Points).Value);
        viewModel.Mode = ChartMode.ReturnPercent;
        Assert.Equal(20m, Assert.Single(Assert.Single(viewModel.ChartLines).Points).Value);
    }

    [Fact]
    public async Task NewUser_OpensDashboardWithAccountGuidance()
    {
        var api = new FakeApiClient
        {
            PortfolioResult = new PortfolioValuationResponse(UserId, "CAD", DateOnly.FromDateTime(DateTime.Today),
                [], 0m, 0m, 0m, 0m, 0m, null, 0)
        };
        var viewModel = new MainViewModel(api);
        Assert.Equal(2, viewModel.SelectedTabIndex);
        Assert.False(viewModel.IsAuthenticated);
        Assert.True(viewModel.ShowUserAccess);

        viewModel.UserAccess.LoginIdentifier = "jun";
        viewModel.UserAccess.LoginPassword = "password123";
        await viewModel.UserAccess.LoginAsync();
        await viewModel.Dashboard.RefreshAsync();

        Assert.Equal(0, viewModel.SelectedTabIndex);
        Assert.True(viewModel.IsAuthenticated);
        Assert.False(viewModel.ShowUserAccess);
        Assert.Contains("create your first account", viewModel.Dashboard.StatusMessage);
        viewModel.UserAccess.LogoutCommand.Execute(null);
        Assert.Equal(2, viewModel.SelectedTabIndex);
        Assert.False(viewModel.IsAuthenticated);
        Assert.True(viewModel.ShowUserAccess);
    }

    [Fact]
    public async Task Dashboard_ShowsPortfolioTotalsAndInvestmentNames()
    {
        var api = new FakeApiClient();
        api.Items.Add(Item());
        api.Accounts.Add(new InvestmentAccountResponse(AccountId, UserId, "RRSP",
            InvestmentAccountType.RegisteredRetirementSavingsPlan, "CAD", false));
        var date = new DateOnly(2026, 11, 29);
        var value = new InvestmentValuationResponse(AccountId, ItemId, date, "CAD",
            10m, 200m, 200m, 0m, 0m, 0m, 210m, 10m, 10m, 5m, 21m, date, "Manual");
        var account = new AccountValuationResponse(AccountId, "RRSP", "CAD", date,
            [value], 200m, 200m, 0m, 210m, 10m, 5m, 0);
        api.PortfolioResult = new PortfolioValuationResponse(UserId, "CAD", date,
            [account], 200m, 200m, 0m, 210m, 10m, 5m, 0);
        var viewModel = new DashboardViewModel(api) { AsOfDate = date.ToDateTime(TimeOnly.MinValue) };
        await viewModel.SetCurrentUserAsync(User());

        Assert.Equal(210m, viewModel.MarketValue);
        Assert.Equal("TDB3046", Assert.Single(viewModel.Holdings).Code);
        Assert.Equal(0, viewModel.MissingPriceCount);
        Assert.Equal(DashboardChartRange.Last12Months, viewModel.SelectedChartRange.Range);
        Assert.Equal("Last 12 months", viewModel.SelectedChartRange.Label);
        viewModel.SelectedChartRange = viewModel.ChartRanges.Single(option =>
            option.Range == DashboardChartRange.LastMonth);
        Assert.Equal((new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31)),
            api.LastPortfolioSeriesRange);
    }

    [Fact]
    public void Dashboard_ChartRangesUseRollingAndCalendarBoundaries()
    {
        var date = new DateOnly(2026, 1, 15);
        Assert.Equal((new DateOnly(2026, 1, 9), date),
            DashboardViewModel.GetChartDates(DashboardChartRange.Last7Days, date));
        Assert.Equal((new DateOnly(2025, 12, 1), new DateOnly(2025, 12, 31)),
            DashboardViewModel.GetChartDates(DashboardChartRange.LastMonth, date));
        Assert.Equal((new DateOnly(2025, 10, 1), new DateOnly(2025, 12, 31)),
            DashboardViewModel.GetChartDates(DashboardChartRange.LastQuarter, date));
        Assert.Equal((new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)),
            DashboardViewModel.GetChartDates(DashboardChartRange.LastYear, date));
        Assert.Equal((new DateOnly(2026, 1, 1), date),
            DashboardViewModel.GetChartDates(DashboardChartRange.YearToDate, date));
    }

    [Fact]
    public async Task Dashboard_DailyMoverUsesPriceChangeEvenWhenUnitsIncrease()
    {
        var date = new DateOnly(2026, 11, 30);
        var previousDate = date.AddDays(-1);
        var api = new FakeApiClient();
        api.Items.Add(Item());
        api.Accounts.Add(new InvestmentAccountResponse(AccountId, UserId, "RRSP",
            InvestmentAccountType.RegisteredRetirementSavingsPlan, "CAD", false));
        var current = new InvestmentValuationResponse(AccountId, ItemId, date, "CAD",
            12m, 240m, 240m, 0m, 0m, 0m, 240m, 0m, 0m, 0m, 20m, date, "Manual");
        var previous = current with
        {
            AsOfDate = previousDate, Units = 10m, MarketValue = 210m, Price = 21m,
            PriceDate = previousDate
        };
        api.PortfolioResultsByDate[date] = new PortfolioValuationResponse(UserId, "CAD", date,
            [new AccountValuationResponse(AccountId, "RRSP", "CAD", date,
                [current], 240m, 240m, 0m, 240m, 0m, 0m, 0)], 240m, 240m, 0m, 240m, 0m, 0m, 0);
        api.PortfolioResultsByDate[previousDate] = new PortfolioValuationResponse(UserId, "CAD", previousDate,
            [new AccountValuationResponse(AccountId, "RRSP", "CAD", previousDate,
                [previous], 210m, 210m, 0m, 210m, 0m, 0m, 0)], 210m, 210m, 0m, 210m, 0m, 0m, 0);
        api.PortfolioSeriesResult = new PortfolioSeriesResponse("CAD", date.AddYears(-1), date,
            [new PortfolioSeriesPointResponse(previousDate, 210m, 210m, 0m, 0),
             new PortfolioSeriesPointResponse(date, 240m, 240m, 0m, 0)]);
        var viewModel = new DashboardViewModel(api) { AsOfDate = date.ToDateTime(TimeOnly.MinValue) };

        await viewModel.SetCurrentUserAsync(User());

        Assert.Null(viewModel.ErrorMessage);
        Assert.Equal(-12m, viewModel.DailyChange);
        Assert.True(viewModel.IsDailyChangeNegative);
        Assert.Contains("▼", viewModel.DailyChangeText);
        Assert.Equal(-12m, Assert.Single(viewModel.TopMovers).Change);
        Assert.Equal(30m, viewModel.PeriodChange);
        Assert.Equal(2, Assert.Single(viewModel.PortfolioChartLines).Points.Count);
    }

    [Fact]
    public async Task Prices_SavesManualNavAndRefreshesHistory()
    {
        var api = new FakeApiClient();
        api.Items.Add(Item());
        var viewModel = new PricesViewModel(api);

        await viewModel.LoadInvestmentsAsync();
        viewModel.SelectedInvestment = Assert.Single(viewModel.Investments);
        viewModel.PriceDate = new DateTime(2026, 11, 28);
        viewModel.PriceText = 20.0812m.ToString(System.Globalization.CultureInfo.CurrentCulture);
        viewModel.SelectedType = PriceType.NetAssetValue;
        await viewModel.SaveAsync();

        Assert.Equal(20.0812m, api.LastManualPrice?.Price);
        Assert.Equal(ItemId, api.LastManualPriceTarget);
        Assert.Equal(20.0812m, Assert.Single(viewModel.History).Price);
    }

    private static readonly Guid UserId = Guid.Parse("7fcb8eb1-a0ec-49ad-8d25-72042c1b269f");
    private static readonly Guid AccountId = Guid.Parse("23bcd69b-6806-4981-a4fc-0ee93a27c123");
    private static readonly Guid ItemId = Guid.Parse("1fe4ca47-03e6-4be9-87de-178b66e3e550");

    [Fact]
    public async Task UserAccess_RegistersAndLogsInWithoutExposingGuidInput()
    {
        var api = new FakeApiClient();
        var viewModel = new UserAccessViewModel(api)
        {
            FirstName = "Jun",
            LastName = "Kim",
            Email = "jun@example.test",
            LoginId = "junkim",
            RegistrationPassword = "password123"
        };

        Assert.False(viewModel.IsRegistrationVisible);
        viewModel.ShowRegistrationCommand.Execute(null);
        Assert.True(viewModel.IsRegistrationVisible);
        viewModel.CancelRegistrationCommand.Execute(null);
        Assert.False(viewModel.IsRegistrationVisible);
        Assert.Empty(viewModel.FirstName);
        Assert.Empty(viewModel.RegistrationPassword);
        viewModel.FirstName = "Jun";
        viewModel.LastName = "Kim";
        viewModel.Email = "jun@example.test";
        viewModel.LoginId = "junkim";
        viewModel.RegistrationPassword = "password123";
        viewModel.ShowRegistrationCommand.Execute(null);

        await viewModel.RegisterAsync();

        Assert.True(viewModel.IsAuthenticated);
        Assert.Equal("Jun Kim", viewModel.CurrentUser?.DisplayName);
        Assert.Equal("password123", api.LastRegistration?.Password);
        Assert.Empty(viewModel.RegistrationPassword);
        Assert.False(viewModel.IsRegistrationVisible);
        Assert.Equal("Jun Kim", viewModel.SessionDescription);
    }

    [Fact]
    public async Task Investments_RefreshPassesAllFiltersAndPopulatesGrid()
    {
        var api = new FakeApiClient();
        api.Items.Add(Item());
        var viewModel = new InvestmentsViewModel(api)
        {
            SearchText = "Canadian index",
            SelectedFilterType = nameof(InvestmentType.MutualFund),
            FilterCurrency = "CAD",
            FilterProvider = "TD",
            IncludeArchived = true
        };

        await viewModel.RefreshAsync();

        Assert.Single(viewModel.Investments);
        Assert.Equal(
            new InvestmentItemFilter("Canadian index", InvestmentType.MutualFund, "CAD", "TD", true),
            api.LastFilter);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task Investments_NewFormSavesEveryEditableField()
    {
        var api = new FakeApiClient();
        var viewModel = new InvestmentsViewModel(api);
        viewModel.StartNew();
        viewModel.Code = "ML1436";
        viewModel.Name = "Manulife fund";
        viewModel.SelectedType = InvestmentType.SegregatedFund;
        viewModel.CurrencyCode = "CAD";
        viewModel.Provider = "Manulife";
        viewModel.PricePrecision = 6;
        viewModel.Notes = "Long-term holding";

        await viewModel.SaveAsync();

        Assert.NotNull(api.LastCreatedItem);
        Assert.Equal(InvestmentType.SegregatedFund, api.LastCreatedItem.Type);
        Assert.Equal(6, api.LastCreatedItem.PricePrecision);
        Assert.Equal("Manulife", api.LastCreatedItem.Provider);
        Assert.Equal("Long-term holding", api.LastCreatedItem.Notes);
    }

    [Fact]
    public async Task Accounts_LoadAndAssignReusesCatalogInvestment()
    {
        var api = new FakeApiClient();
        var account = new InvestmentAccountResponse(
            AccountId,
            UserId,
            "Retirement",
            InvestmentAccountType.RegisteredRetirementSavingsPlan,
            "CAD",
            false);
        api.Accounts.Add(account);
        api.Items.Add(Item());
        var viewModel = new AccountsViewModel(api);
        viewModel.SetCurrentUser(User());

        await viewModel.RefreshAsync();
        viewModel.SelectedAccount = account;
        await viewModel.LoadAssignmentsAsync();
        viewModel.SelectedAvailableInvestment = Assert.Single(viewModel.AvailableInvestments);
        await viewModel.AssignAsync();

        Assert.Equal((AccountId, ItemId), api.LastAssignment);
        Assert.Equal(ItemId, Assert.Single(viewModel.AssignedInvestments).Id);
        Assert.Empty(viewModel.AvailableInvestments);
    }

    [Fact]
    public async Task Accounts_NewFormUsesSignedInUserWithoutGuidEntry()
    {
        var api = new FakeApiClient();
        var viewModel = new AccountsViewModel(api);
        viewModel.SetCurrentUser(User());
        viewModel.StartNew();
        viewModel.Name = "RRSP";
        viewModel.SelectedType = InvestmentAccountType.RegisteredRetirementSavingsPlan;
        viewModel.CurrencyCode = "CAD";

        await viewModel.SaveAsync();

        Assert.Equal(UserId, api.LastCreatedAccount?.UserId);
        Assert.Equal("RRSP", api.LastCreatedAccount?.Name);
        Assert.Equal("Account saved.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task Accounts_WithoutLoginProducesActionableError()
    {
        var viewModel = new AccountsViewModel(new FakeApiClient());

        await viewModel.RefreshAsync();

        Assert.Contains("Sign in", viewModel.ErrorMessage);
        Assert.Empty(viewModel.Accounts);
    }

    [Fact]
    public async Task Transactions_SavesBuyForSelectedAccountInvestment()
    {
        var api = new FakeApiClient();
        var account = new InvestmentAccountResponse(
            AccountId,
            UserId,
            "RRSP",
            InvestmentAccountType.RegisteredRetirementSavingsPlan,
            "CAD",
            false);
        api.Accounts.Add(account);
        api.Assigned.Add(Item());
        var viewModel = new TransactionsViewModel(api);
        viewModel.SetCurrentUser(User());

        await viewModel.RefreshAccountsAsync();
        viewModel.SelectedAccount = account;
        await viewModel.LoadInvestmentsAsync();
        viewModel.SelectedInvestment = Assert.Single(viewModel.Investments);
        viewModel.SelectedType = TransactionType.Buy;
        viewModel.TradeDate = new DateTime(2026, 10, 9);
        viewModel.Quantity = 12.345678m;
        viewModel.UnitPrice = 20.0812m;
        viewModel.Notes = "Opening purchase";

        await viewModel.SaveAsync();

        Assert.Equal((AccountId, ItemId), api.LastTransactionTarget);
        Assert.Equal(12.345678m, api.LastTransaction?.Quantity);
        Assert.Equal(20.0812m, api.LastTransaction?.UnitPrice);
        Assert.Equal("Buy transaction saved.", viewModel.StatusMessage);
    }

    [Fact]
    public void Transactions_QuantityAndAmount_CalculateUnitPriceAtInvestmentPrecision()
    {
        var viewModel = TransactionCalculator();
        viewModel.Quantity = 3;
        viewModel.Amount = 10;

        Assert.True(viewModel.Calculate(true));

        Assert.Equal(3.3333m, viewModel.UnitPrice);
        Assert.Equal("3.3333", viewModel.UnitPriceText);
    }

    [Fact]
    public void Transactions_QuantityAndUnitPrice_CalculateTwoDecimalAmount()
    {
        var viewModel = TransactionCalculator();
        viewModel.Quantity = 3;
        viewModel.UnitPrice = 3.3333m;

        Assert.True(viewModel.Calculate(true));

        Assert.Equal(10m, viewModel.Amount);
        Assert.Equal("10.00", viewModel.AmountText);
    }

    [Fact]
    public void Transactions_UnitPriceAndAmount_CalculateEightDecimalQuantity()
    {
        var viewModel = TransactionCalculator();
        viewModel.UnitPrice = 4;
        viewModel.Amount = 10;

        Assert.True(viewModel.Calculate(true));

        Assert.Equal(2.5m, viewModel.Quantity);
        Assert.Equal("2.50000000", viewModel.QuantityText);
    }

    [Fact]
    public void Transactions_AllValues_RequireConfirmationAndRecalculateUnitPrice()
    {
        var viewModel = TransactionCalculator();
        viewModel.Quantity = 3;
        viewModel.UnitPrice = 9;
        viewModel.Amount = 10;

        Assert.True(viewModel.RequiresCalculationConfirmation);
        Assert.False(viewModel.Calculate(false));
        Assert.Equal(9m, viewModel.UnitPrice);

        Assert.True(viewModel.Calculate(true));
        Assert.Equal(3.3333m, viewModel.UnitPrice);
        Assert.Equal("3.3333", viewModel.UnitPriceText);
        Assert.Equal(10m, viewModel.Amount);
        Assert.False(viewModel.RequiresCalculationConfirmation);
    }

    [Fact]
    public async Task Transactions_LoadHistoryAndSaveCorrectionWithoutRemovingOriginal()
    {
        var api = new FakeApiClient();
        var account = new InvestmentAccountResponse(AccountId, UserId, "RRSP",
            InvestmentAccountType.RegisteredRetirementSavingsPlan, "CAD", false);
        api.Accounts.Add(account);
        api.Assigned.Add(Item());
        api.Transactions.Add(TransactionResponse(TransactionType.Buy, new DateOnly(2026, 10, 1), 10));
        var viewModel = new TransactionsViewModel(api);
        viewModel.SetCurrentUser(User());
        await viewModel.RefreshAccountsAsync();
        viewModel.SelectedAccount = account;
        await viewModel.LoadInvestmentsAsync();
        viewModel.SelectedInvestment = Assert.Single(viewModel.Investments);
        await viewModel.LoadHistoryAsync();
        viewModel.SelectedHistoryTransaction = Assert.Single(viewModel.TransactionHistory);

        viewModel.BeginCorrectionCommand.Execute(null);
        viewModel.Quantity = 12;
        viewModel.Amount = 240.97m;
        viewModel.CorrectionReason = "Broker statement correction";
        await viewModel.SaveAsync();

        Assert.Equal(2, viewModel.TransactionHistory.Count);
        Assert.True(viewModel.TransactionHistory.Single(item => item.CorrectionReason is null).IsSuperseded);
        Assert.Equal("Broker statement correction", api.LastCorrection?.CorrectionReason);
        Assert.False(viewModel.IsCorrectionMode);
    }

    [Theory]
    [InlineData(TransactionType.CashDistribution)]
    [InlineData(TransactionType.Fee)]
    public async Task Transactions_CashOnlyTypes_SaveAmountWithoutCalculation(TransactionType type)
    {
        var api = new FakeApiClient();
        var account = new InvestmentAccountResponse(AccountId, UserId, "RRSP",
            InvestmentAccountType.RegisteredRetirementSavingsPlan, "CAD", false);
        api.Accounts.Add(account);
        api.Assigned.Add(Item());
        var viewModel = new TransactionsViewModel(api);
        viewModel.SetCurrentUser(User());
        await viewModel.RefreshAccountsAsync();
        viewModel.SelectedAccount = account;
        await viewModel.LoadInvestmentsAsync();
        viewModel.SelectedInvestment = Assert.Single(viewModel.Investments);
        viewModel.SelectedType = type;
        viewModel.Amount = 25.50m;

        await viewModel.SaveAsync();

        Assert.Equal(25.50m, api.LastTransaction?.Amount);
        Assert.Equal(0, api.LastTransaction?.Quantity);
    }

    private static TransactionResponse TransactionResponse(TransactionType type, DateOnly date, decimal quantity) =>
        new(Guid.NewGuid(), AccountId, ItemId, type, date, null, quantity, 20.0812m,
            Math.Round(quantity * 20.0812m, 2), 0, "CAD", null, DateTimeOffset.UtcNow,
            null, null, false);

    private static InvestmentItemResponse Item() =>
        new(ItemId, "TDB3046", "TD Canadian Index Fund", InvestmentType.MutualFund, "CAD", "TD", 4, null, false);

    private static UserResponse User() =>
        new(UserId, "Jun", "Kim", "Jun Kim", "jun@example.test", "junkim");

    private static TransactionsViewModel TransactionCalculator()
    {
        var viewModel = new TransactionsViewModel(new FakeApiClient())
        {
            SelectedInvestment = Item()
        };
        return viewModel;
    }

    private sealed class FakeApiClient : IInvestManageApiClient
    {
        public List<InvestmentAccountResponse> Accounts { get; } = [];
        public List<InvestmentItemResponse> Items { get; } = [];
        public List<InvestmentItemResponse> Assigned { get; } = [];
        public InvestmentItemFilter? LastFilter { get; private set; }
        public CreateInvestmentItemRequest? LastCreatedItem { get; private set; }
        public RegisterUserRequest? LastRegistration { get; private set; }
        public CreateInvestmentAccountRequest? LastCreatedAccount { get; private set; }
        public (Guid AccountId, Guid ItemId)? LastAssignment { get; private set; }
        public (Guid AccountId, Guid ItemId)? LastTransactionTarget { get; private set; }
        public CreateTransactionRequest? LastTransaction { get; private set; }
        public CorrectTransactionRequest? LastCorrection { get; private set; }
        public List<TransactionResponse> Transactions { get; } = [];
        public List<PriceHistoryResponse> Prices { get; } = [];
        public PortfolioValuationResponse? PortfolioResult { get; set; }
        public Dictionary<DateOnly, PortfolioValuationResponse> PortfolioResultsByDate { get; } = [];
        public PortfolioSeriesResponse? PortfolioSeriesResult { get; set; }
        public (DateOnly From, DateOnly To)? LastPortfolioSeriesRange { get; private set; }
        public IReadOnlyList<InvestmentSelectionSeriesResponse> InvestmentSeriesResult { get; set; } = [];
        public IReadOnlyList<Guid>? LastChartSelection { get; private set; }
        public SaveManualPriceRequest? LastManualPrice { get; private set; }
        public Guid? LastManualPriceTarget { get; private set; }

        public Task<SystemStatusResponse> GetSystemStatusAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SystemStatusResponse("InvestManage API", "1.0.0", "Test", DateTimeOffset.UtcNow));

        public Task<UserResponse> RegisterUserAsync(RegisterUserRequest request, CancellationToken cancellationToken = default)
        {
            LastRegistration = request;
            return Task.FromResult(User());
        }

        public Task<UserResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(User());

        public Task<IReadOnlyList<InvestmentAccountResponse>> GetAccountsAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<InvestmentAccountResponse>>(Accounts.Where(item => includeArchived || !item.IsArchived).ToList());

        public Task<InvestmentAccountResponse> CreateAccountAsync(CreateInvestmentAccountRequest request, CancellationToken cancellationToken = default)
        {
            LastCreatedAccount = request;
            var account = new InvestmentAccountResponse(Guid.NewGuid(), request.UserId, request.Name ?? string.Empty, request.Type, request.CurrencyCode ?? string.Empty, false);
            Accounts.Add(account);
            return Task.FromResult(account);
        }

        public Task<InvestmentAccountResponse> UpdateAccountAsync(Guid id, UpdateInvestmentAccountRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new InvestmentAccountResponse(id, UserId, request.Name ?? string.Empty, request.Type, request.CurrencyCode ?? string.Empty, false));

        public Task ArchiveAccountAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ReactivateAccountAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<InvestmentItemResponse>> GetInvestmentItemsAsync(InvestmentItemFilter filter, CancellationToken cancellationToken = default)
        {
            LastFilter = filter;
            return Task.FromResult<IReadOnlyList<InvestmentItemResponse>>(Items.Where(item => filter.IncludeArchived || !item.IsArchived).ToList());
        }

        public Task<InvestmentItemResponse> CreateInvestmentItemAsync(CreateInvestmentItemRequest request, CancellationToken cancellationToken = default)
        {
            LastCreatedItem = request;
            var item = new InvestmentItemResponse(Guid.NewGuid(), request.Code ?? string.Empty, request.Name ?? string.Empty, request.Type, request.CurrencyCode ?? string.Empty, request.Provider, request.PricePrecision, request.Notes, false);
            Items.Add(item);
            return Task.FromResult(item);
        }

        public Task<InvestmentItemResponse> UpdateInvestmentItemAsync(Guid id, UpdateInvestmentItemRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new InvestmentItemResponse(id, request.Code ?? string.Empty, request.Name ?? string.Empty, request.Type, request.CurrencyCode ?? string.Empty, request.Provider, request.PricePrecision, request.Notes, false));

        public Task ArchiveInvestmentItemAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ReactivateInvestmentItemAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<InvestmentItemResponse>> GetAccountInvestmentsAsync(Guid accountId, bool includeArchived, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<InvestmentItemResponse>>(Assigned.ToList());

        public Task<InvestmentAssignmentResponse> AssignInvestmentAsync(Guid accountId, Guid investmentItemId, CancellationToken cancellationToken = default)
        {
            LastAssignment = (accountId, investmentItemId);
            var item = Items.Single(value => value.Id == investmentItemId);
            if (Assigned.All(value => value.Id != investmentItemId))
            {
                Assigned.Add(item);
            }

            return Task.FromResult(new InvestmentAssignmentResponse(Guid.NewGuid(), accountId, investmentItemId));
        }

        public Task<TransactionResponse> CreateTransactionAsync(Guid accountId, Guid investmentItemId, CreateTransactionRequest request, CancellationToken cancellationToken = default)
        {
            LastTransactionTarget = (accountId, investmentItemId);
            LastTransaction = request;
            var response = new TransactionResponse(
                Guid.NewGuid(),
                accountId,
                investmentItemId,
                request.Type,
                request.TradeDate,
                request.SettlementDate,
                request.Quantity,
                request.UnitPrice,
                request.Amount,
                request.Fees,
                request.CurrencyCode ?? string.Empty,
                request.Notes,
                DateTimeOffset.UtcNow,
                null,
                null,
                false);
            Transactions.Add(response);
            return Task.FromResult(response);
        }

        public Task<IReadOnlyList<TransactionResponse>> GetTransactionsAsync(Guid accountId, Guid investmentItemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TransactionResponse>>(Transactions.OrderBy(item => item.TradeDate).ToList());

        public Task<HoldingsResponse> GetHoldingsAsync(Guid accountId, Guid investmentItemId, DateOnly asOfDate, CancellationToken cancellationToken = default) =>
            Task.FromResult(new HoldingsResponse(accountId, investmentItemId, asOfDate, 0m));

        public Task<IReadOnlyList<InvestManage.Contracts.Prices.PriceHistoryResponse>> GetPricesAsync(Guid investmentItemId,
            DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<InvestManage.Contracts.Prices.PriceHistoryResponse>>(Prices.ToList());

        public Task<InvestManage.Contracts.Prices.PriceHistoryResponse> SaveManualPriceAsync(Guid investmentItemId,
            InvestManage.Contracts.Prices.SaveManualPriceRequest request, CancellationToken cancellationToken = default)
        {
            LastManualPrice = request;
            LastManualPriceTarget = investmentItemId;
            var saved = new PriceHistoryResponse(Guid.NewGuid(), investmentItemId, request.PriceDate, request.Price,
                request.Type, "Manual");
            Prices.Add(saved);
            return Task.FromResult(saved);
        }

        public Task<PriceCsvPreviewResponse> PreviewPriceCsvAsync(Guid investmentItemId, PriceCsvRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PriceCsvPreviewResponse([], [], true));

        public Task<PriceCsvImportResponse> ImportPriceCsvAsync(Guid investmentItemId, PriceCsvRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PriceCsvImportResponse(0));

        public Task<InvestManage.Contracts.Portfolio.InvestmentValuationResponse> GetInvestmentValuationAsync(
            Guid accountId, Guid investmentItemId, DateOnly asOfDate, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<InvestManage.Contracts.Portfolio.AccountValuationResponse> GetAccountValuationAsync(
            Guid accountId, DateOnly asOfDate, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<InvestManage.Contracts.Portfolio.PortfolioValuationResponse> GetPortfolioValuationAsync(
            Guid userId, DateOnly asOfDate, CancellationToken cancellationToken = default) =>
            Task.FromResult(PortfolioResultsByDate.GetValueOrDefault(asOfDate) ?? PortfolioResult!);

        public Task<InvestManage.Contracts.Portfolio.PortfolioSeriesResponse> GetAccountSeriesAsync(Guid accountId,
            DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<InvestManage.Contracts.Portfolio.PortfolioSeriesResponse> GetPortfolioSeriesAsync(Guid userId,
            DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
        {
            LastPortfolioSeriesRange = (from, to);
            return Task.FromResult(PortfolioSeriesResult ?? new PortfolioSeriesResponse("CAD", from, to, []));
        }

        public Task<IReadOnlyList<InvestmentSelectionSeriesResponse>> GetInvestmentSeriesAsync(Guid userId,
            IReadOnlyList<Guid> investmentItemIds, DateOnly from, DateOnly to,
            CancellationToken cancellationToken = default)
        {
            LastChartSelection = investmentItemIds;
            return Task.FromResult(InvestmentSeriesResult);
        }

        public Task<TransactionResponse> GetTransactionAsync(Guid accountId, Guid investmentItemId, Guid transactionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Transactions.Single(item => item.Id == transactionId));

        public Task<TransactionResponse> CorrectTransactionAsync(Guid accountId, Guid investmentItemId, Guid transactionId, CorrectTransactionRequest request, CancellationToken cancellationToken = default)
        {
            LastCorrection = request;
            var index = Transactions.FindIndex(item => item.Id == transactionId);
            Transactions[index] = Transactions[index] with { IsSuperseded = true };
            var response = new TransactionResponse(
                Guid.NewGuid(), accountId, investmentItemId, request.Type, request.TradeDate,
                request.SettlementDate, request.Quantity, request.UnitPrice, request.Amount, request.Fees,
                request.CurrencyCode ?? string.Empty, request.Notes, DateTimeOffset.UtcNow,
                transactionId, request.CorrectionReason, false);
            Transactions.Add(response);
            return Task.FromResult(response);
        }
    }
}
