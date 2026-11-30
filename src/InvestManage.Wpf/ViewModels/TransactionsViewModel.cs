using System.Collections.ObjectModel;
using System.Globalization;
using InvestManage.Client.Services;
using InvestManage.Contracts.Accounts;
using InvestManage.Contracts.Investments;
using InvestManage.Contracts.Transactions;
using InvestManage.Contracts.Users;

namespace InvestManage.Wpf.ViewModels;

public sealed class TransactionsViewModel : OperationalViewModel
{
    private readonly IInvestManageApiClient apiClient;
    private UserResponse? currentUser;
    private InvestmentAccountResponse? selectedAccount;
    private InvestmentItemResponse? selectedInvestment;
    private TransactionType selectedType = TransactionType.Buy;
    private DateTime? tradeDate = DateTime.Today;
    private DateTime? settlementDate;
    private string quantityText = string.Empty;
    private string unitPriceText = string.Empty;
    private string amountText = string.Empty;
    private decimal fees;
    private string currencyCode = "CAD";
    private string? notes;
    private string? correctionReason;
    private TransactionResponse? selectedHistoryTransaction;
    private Guid? correctionTargetId;
    private bool calculationIsCurrent;

    public TransactionsViewModel(IInvestManageApiClient apiClient)
    {
        this.apiClient = apiClient;
        TransactionTypes = Enum.GetValues<TransactionType>();
        RefreshAccountsCommand = new AsyncCommand(RefreshAccountsAsync);
        RefreshHistoryCommand = new AsyncCommand(LoadHistoryAsync);
        BeginCorrectionCommand = new RelayCommand(BeginCorrection, CanBeginCorrection);
        CancelCorrectionCommand = new RelayCommand(CancelCorrection, () => IsCorrectionMode);
        SaveCommand = new AsyncCommand(SaveAsync);
    }

    public ObservableCollection<InvestmentAccountResponse> Accounts { get; } = [];

    public ObservableCollection<InvestmentItemResponse> Investments { get; } = [];

    public ObservableCollection<TransactionResponse> TransactionHistory { get; } = [];

    public IReadOnlyList<TransactionType> TransactionTypes { get; }

    public AsyncCommand RefreshAccountsCommand { get; }

    public AsyncCommand RefreshHistoryCommand { get; }

    public RelayCommand BeginCorrectionCommand { get; }

    public RelayCommand CancelCorrectionCommand { get; }

    public AsyncCommand SaveCommand { get; }

    public InvestmentAccountResponse? SelectedAccount
    {
        get => selectedAccount;
        set
        {
            if (SetProperty(ref selectedAccount, value))
            {
                SelectedInvestment = null;
                _ = LoadInvestmentsAsync();
            }
        }
    }

    public InvestmentItemResponse? SelectedInvestment
    {
        get => selectedInvestment;
        set
        {
            if (SetProperty(ref selectedInvestment, value))
            {
                TransactionHistory.Clear();
                SelectedHistoryTransaction = null;
                if (value is not null)
                {
                    CurrencyCode = value.CurrencyCode;
                    _ = LoadHistoryAsync();
                }

                CancelCorrection();
                calculationIsCurrent = false;
                OnPropertyChanged(nameof(RequiresCalculationConfirmation));
            }
        }
    }

    public TransactionType SelectedType
    {
        get => selectedType;
        set
        {
            if (SetProperty(ref selectedType, value))
            {
                OnPropertyChanged(nameof(TypeGuidance));
            }
        }
    }

    public DateTime? TradeDate { get => tradeDate; set => SetProperty(ref tradeDate, value); }

    public DateTime? SettlementDate { get => settlementDate; set => SetProperty(ref settlementDate, value); }

    public string QuantityText
    {
        get => quantityText;
        set => SetEntryText(ref quantityText, value, nameof(QuantityText));
    }

    public string UnitPriceText
    {
        get => unitPriceText;
        set => SetEntryText(ref unitPriceText, value, nameof(UnitPriceText));
    }

    public string AmountText
    {
        get => amountText;
        set => SetEntryText(ref amountText, value, nameof(AmountText));
    }

    public decimal Quantity
    {
        get => ParseEntry(QuantityText);
        set => QuantityText = FormatInput(value);
    }

    public decimal UnitPrice
    {
        get => ParseEntry(UnitPriceText);
        set => UnitPriceText = FormatInput(value);
    }

    public decimal Amount
    {
        get => ParseEntry(AmountText);
        set => AmountText = FormatInput(value);
    }

    public decimal Fees { get => fees; set => SetProperty(ref fees, value); }

    public string CurrencyCode { get => currencyCode; set => SetProperty(ref currencyCode, value); }

    public string? Notes { get => notes; set => SetProperty(ref notes, value); }

    public string? CorrectionReason { get => correctionReason; set => SetProperty(ref correctionReason, value); }

    public TransactionResponse? SelectedHistoryTransaction
    {
        get => selectedHistoryTransaction;
        set
        {
            if (SetProperty(ref selectedHistoryTransaction, value))
            {
                BeginCorrectionCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsCorrectionMode => correctionTargetId.HasValue;

    public string SaveButtonText => IsCorrectionMode ? "Save correction" : "Save transaction";

    public string TypeGuidance => SelectedType switch
    {
        TransactionType.CashDistribution => "Enter the cash amount; quantity, unit price, and fees must be zero.",
        TransactionType.Fee => "Enter the fee as the amount; quantity, unit price, and separate fees must be zero.",
        TransactionType.TransferIn or TransactionType.TransferOut => "Quantity is required. Unit price, amount, and fees may be zero.",
        TransactionType.ReinvestedDistribution => "Quantity, unit price, and amount are required; units are added to holdings.",
        _ => "Quantity, unit price, and amount are required."
    };

    public bool RequiresCalculationConfirmation =>
        SelectedType is not TransactionType.CashDistribution and not TransactionType.Fee &&
        !calculationIsCurrent && Quantity > 0 && UnitPrice > 0 && Amount > 0;

    public bool Calculate(bool allValuesConfirmed)
    {
        ErrorMessage = null;
        if (SelectedInvestment is null)
        {
            ErrorMessage = "Select an investment before calculating transaction values.";
            StatusMessage = "The calculation failed.";
            return false;
        }

        if (SelectedType is TransactionType.CashDistribution or TransactionType.Fee)
        {
            calculationIsCurrent = true;
            StatusMessage = "Cash-only transactions use the entered amount without quantity or unit-price calculation.";
            return true;
        }

        if (SelectedType is TransactionType.TransferIn or TransactionType.TransferOut && Quantity > 0 &&
            (UnitPrice <= 0 || Amount <= 0))
        {
            calculationIsCurrent = true;
            StatusMessage = "Transfer will use the entered quantity; cost information is optional.";
            return true;
        }

        var quantity = Quantity;
        var unitPrice = UnitPrice;
        var amount = Amount;
        var suppliedValues = (quantity > 0 ? 1 : 0) + (unitPrice > 0 ? 1 : 0) + (amount > 0 ? 1 : 0);
        if (suppliedValues < 2)
        {
            ErrorMessage = "Enter any two positive values for quantity, unit price, and amount.";
            StatusMessage = "The calculation failed.";
            return false;
        }

        if (suppliedValues == 3 && !allValuesConfirmed)
        {
            StatusMessage = "Confirm recalculating the unit price from quantity and amount.";
            return false;
        }

        calculationIsCurrent = true;
        if (quantity > 0 && amount > 0 && suppliedValues == 3)
        {
            var precision = SelectedInvestment.PricePrecision;
            var calculated = Math.Round(amount / quantity, precision, MidpointRounding.AwayFromZero);
            SetCalculatedText(
                ref unitPriceText,
                calculated.ToString($"F{precision}", CultureInfo.CurrentCulture),
                nameof(UnitPriceText));
            StatusMessage = $"Unit price recalculated to {precision} decimal place(s).";
        }
        else if (quantity > 0 && unitPrice > 0)
        {
            SetCalculatedText(
                ref amountText,
                Math.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero).ToString("F2", CultureInfo.CurrentCulture),
                nameof(AmountText));
            StatusMessage = "Amount calculated from quantity and unit price.";
        }
        else if (quantity > 0 && amount > 0)
        {
            var precision = SelectedInvestment.PricePrecision;
            var calculated = Math.Round(amount / quantity, precision, MidpointRounding.AwayFromZero);
            SetCalculatedText(
                ref unitPriceText,
                calculated.ToString($"F{precision}", CultureInfo.CurrentCulture),
                nameof(UnitPriceText));
            StatusMessage = $"Unit price calculated to {precision} decimal place(s).";
        }
        else
        {
            var calculated = Math.Round(amount / unitPrice, 8, MidpointRounding.AwayFromZero);
            SetCalculatedText(
                ref quantityText,
                calculated.ToString("F8", CultureInfo.CurrentCulture),
                nameof(QuantityText));
            StatusMessage = "Quantity calculated to eight decimal places.";
        }

        OnPropertyChanged(nameof(RequiresCalculationConfirmation));
        return true;
    }

    public Task RefreshAccountsAsync() => RunAsync(async () =>
    {
        var user = currentUser ?? throw new InvalidOperationException("Sign in before entering transactions.");
        var accounts = await apiClient.GetAccountsAsync(user.Id, false);
        Accounts.Clear();
        foreach (var account in accounts)
        {
            Accounts.Add(account);
        }

        StatusMessage = Accounts.Count == 0
            ? "Create an active account before entering transactions."
            : $"Loaded {Accounts.Count} active account(s).";
    }, "Loading accounts…");

    public Task LoadInvestmentsAsync() => RunAsync(async () =>
    {
        Investments.Clear();
        TransactionHistory.Clear();
        if (SelectedAccount is null)
        {
            StatusMessage = "Select an account.";
            return;
        }

        var investments = await apiClient.GetAccountInvestmentsAsync(SelectedAccount.Id, false);
        foreach (var investment in investments)
        {
            Investments.Add(investment);
        }

        CurrencyCode = SelectedAccount.CurrencyCode;
        StatusMessage = Investments.Count == 0
            ? "Assign an active investment to this account before entering transactions."
            : $"Loaded {Investments.Count} assigned investment(s).";
    }, "Loading assigned investments…");

    public Task LoadHistoryAsync() => RunAsync(async () =>
    {
        TransactionHistory.Clear();
        if (SelectedAccount is null || SelectedInvestment is null)
        {
            StatusMessage = "Select an account and investment to review transaction history.";
            return;
        }

        var transactions = await apiClient.GetTransactionsAsync(SelectedAccount.Id, SelectedInvestment.Id);
        foreach (var transaction in transactions)
        {
            TransactionHistory.Add(transaction);
        }

        StatusMessage = TransactionHistory.Count == 0
            ? "No transactions have been recorded for this investment."
            : $"Loaded {TransactionHistory.Count} transaction(s) in chronological order.";
    }, "Loading transaction history…");

    public Task SaveAsync() => RunAsync(async () =>
    {
        var account = SelectedAccount ?? throw new InvalidOperationException("Select an account.");
        var investment = SelectedInvestment ?? throw new InvalidOperationException("Select an investment.");
        var selectedTradeDate = TradeDate ?? throw new InvalidOperationException("Select a trade date.");
        if (!Calculate(true))
        {
            return;
        }

        if (IsCorrectionMode)
        {
            await apiClient.CorrectTransactionAsync(
                account.Id,
                investment.Id,
                correctionTargetId!.Value,
                new CorrectTransactionRequest(
                    SelectedType,
                    DateOnly.FromDateTime(selectedTradeDate),
                    SettlementDate.HasValue ? DateOnly.FromDateTime(SettlementDate.Value) : null,
                    Quantity,
                    UnitPrice,
                    Amount,
                    Fees,
                    CurrencyCode,
                    Notes,
                    CorrectionReason));
            StatusMessage = "Correction saved; the original transaction remains in the audit history.";
        }
        else
        {
            await apiClient.CreateTransactionAsync(
                account.Id,
                investment.Id,
                new CreateTransactionRequest(
                    SelectedType,
                    DateOnly.FromDateTime(selectedTradeDate),
                    SettlementDate.HasValue ? DateOnly.FromDateTime(SettlementDate.Value) : null,
                    Quantity,
                    UnitPrice,
                    Amount,
                    Fees,
                    CurrencyCode,
                    Notes));
            StatusMessage = $"{SelectedType} transaction saved.";
        }

        ClearEntry();
        await LoadHistoryCoreAsync(account.Id, investment.Id);
    }, "Saving transaction…");

    public void SetCurrentUser(UserResponse? user)
    {
        currentUser = user;
        SelectedAccount = null;
        Accounts.Clear();
        Investments.Clear();
        TransactionHistory.Clear();
        CancelCorrection();
        StatusMessage = user is null ? "Sign in to enter transactions." : "Select Load accounts to continue.";
        ErrorMessage = null;
    }

    private bool CanBeginCorrection() =>
        SelectedHistoryTransaction is { IsSuperseded: false };

    private void BeginCorrection()
    {
        var selected = SelectedHistoryTransaction;
        if (selected is null || selected.IsSuperseded)
        {
            return;
        }

        correctionTargetId = selected.Id;
        SelectedType = selected.Type;
        TradeDate = selected.TradeDate.ToDateTime(TimeOnly.MinValue);
        SettlementDate = selected.SettlementDate?.ToDateTime(TimeOnly.MinValue);
        Quantity = selected.Quantity;
        UnitPrice = selected.UnitPrice;
        Amount = selected.Amount;
        Fees = selected.Fees;
        CurrencyCode = selected.CurrencyCode;
        Notes = selected.Notes;
        CorrectionReason = null;
        calculationIsCurrent = true;
        RaiseCorrectionProperties();
        StatusMessage = "Edit the values, enter a correction reason, then save the correction.";
    }

    private void CancelCorrection()
    {
        if (!IsCorrectionMode)
        {
            return;
        }

        correctionTargetId = null;
        CorrectionReason = null;
        RaiseCorrectionProperties();
        StatusMessage = "Correction cancelled.";
    }

    private void ClearEntry()
    {
        correctionTargetId = null;
        Quantity = 0;
        UnitPrice = 0;
        Amount = 0;
        Fees = 0;
        Notes = null;
        CorrectionReason = null;
        RaiseCorrectionProperties();
    }

    private async Task LoadHistoryCoreAsync(Guid accountId, Guid investmentItemId)
    {
        var transactions = await apiClient.GetTransactionsAsync(accountId, investmentItemId);
        TransactionHistory.Clear();
        foreach (var transaction in transactions)
        {
            TransactionHistory.Add(transaction);
        }
    }

    private void RaiseCorrectionProperties()
    {
        OnPropertyChanged(nameof(IsCorrectionMode));
        OnPropertyChanged(nameof(SaveButtonText));
        CancelCorrectionCommand.RaiseCanExecuteChanged();
        BeginCorrectionCommand.RaiseCanExecuteChanged();
    }

    private void SetEntryText(ref string field, string value, string propertyName)
    {
        if (SetProperty(ref field, value, propertyName))
        {
            calculationIsCurrent = false;
            OnPropertyChanged(nameof(RequiresCalculationConfirmation));
        }
    }

    private void SetCalculatedText(ref string field, string value, string propertyName) =>
        SetProperty(ref field, value, propertyName);

    private static decimal ParseEntry(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0;
        }

        if (decimal.TryParse(value, NumberStyles.Number, CultureInfo.CurrentCulture, out var currentCultureValue))
        {
            return currentCultureValue;
        }

        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var invariantValue)
            ? invariantValue
            : 0;
    }

    private static string FormatInput(decimal value) =>
        value == 0 ? string.Empty : value.ToString(CultureInfo.CurrentCulture);
}
