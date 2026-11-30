using InvestManage.Domain.Common;

namespace InvestManage.Domain.Transactions;

public sealed class Transaction
{
    private Transaction()
    {
        CurrencyCode = null!;
    }

    public Transaction(
        Guid id,
        Guid accountInvestmentId,
        TransactionType type,
        DateOnly tradeDate,
        decimal quantity,
        decimal unitPrice,
        decimal amount,
        decimal fees,
        string currencyCode,
        DateOnly? settlementDate = null,
        string? notes = null,
        DateTimeOffset? createdAtUtc = null,
        Guid? correctsTransactionId = null,
        string? correctionReason = null)
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "The transaction type is not supported.");
        }

        if (settlementDate < tradeDate)
        {
            throw new ArgumentException("The settlement date cannot be before the trade date.", nameof(settlementDate));
        }

        Id = Guard.Required(id, nameof(id));
        AccountInvestmentId = Guard.Required(accountInvestmentId, nameof(accountInvestmentId));
        Type = type;
        TradeDate = tradeDate;
        SettlementDate = settlementDate;
        if (correctsTransactionId == id)
        {
            throw new ArgumentException("A transaction cannot correct itself.", nameof(correctsTransactionId));
        }

        ValidateFinancialValues(type, quantity, unitPrice, amount, fees);

        Quantity = quantity;
        UnitPrice = unitPrice;
        Amount = amount;
        Fees = Guard.NotNegative(fees, nameof(fees));
        CurrencyCode = NormalizeCurrencyCode(currencyCode);
        Notes = NormalizeNotes(notes);
        CreatedAtUtc = createdAtUtc ?? DateTimeOffset.UtcNow;
        CorrectsTransactionId = correctsTransactionId;
        CorrectionReason = NormalizeCorrectionReason(correctsTransactionId, correctionReason);
    }

    public Guid Id { get; private set; }

    public Guid AccountInvestmentId { get; private set; }

    public TransactionType Type { get; private set; }

    public DateOnly TradeDate { get; private set; }

    public DateOnly? SettlementDate { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public decimal Amount { get; private set; }

    public decimal Fees { get; private set; }

    public string CurrencyCode { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public Guid? CorrectsTransactionId { get; private set; }

    public string? CorrectionReason { get; private set; }

    public bool AddsUnits => Type is TransactionType.Buy
        or TransactionType.ReinvestedDistribution
        or TransactionType.TransferIn;

    public bool RemovesUnits => Type is TransactionType.Sell or TransactionType.TransferOut;

    private static void ValidateFinancialValues(
        TransactionType type,
        decimal quantity,
        decimal unitPrice,
        decimal amount,
        decimal fees)
    {
        Guard.NotNegative(quantity, nameof(quantity));
        Guard.NotNegative(unitPrice, nameof(unitPrice));
        Guard.NotNegative(amount, nameof(amount));
        Guard.NotNegative(fees, nameof(fees));

        switch (type)
        {
            case TransactionType.Buy:
            case TransactionType.Sell:
            case TransactionType.ReinvestedDistribution:
                Guard.Positive(quantity, nameof(quantity));
                Guard.Positive(unitPrice, nameof(unitPrice));
                Guard.Positive(amount, nameof(amount));
                break;
            case TransactionType.CashDistribution:
            case TransactionType.Fee:
                if (quantity != 0 || unitPrice != 0)
                {
                    throw new ArgumentException("Cash-only transactions cannot contain quantity or unit price.");
                }

                Guard.Positive(amount, nameof(amount));
                if (fees != 0)
                {
                    throw new ArgumentException("Cash-only transactions cannot contain separate fees.", nameof(fees));
                }

                break;
            case TransactionType.TransferIn:
            case TransactionType.TransferOut:
                Guard.Positive(quantity, nameof(quantity));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, "The transaction type is not supported.");
        }
    }

    private static string NormalizeCurrencyCode(string currencyCode)
    {
        var currency = Guard.Required(currencyCode, nameof(currencyCode)).ToUpperInvariant();

        if (currency.Length != 3 || currency.Any(character => !char.IsAsciiLetterUpper(character)))
        {
            throw new ArgumentException("A currency code must contain exactly three ASCII letters.", nameof(currencyCode));
        }

        return currency;
    }

    private static string? NormalizeNotes(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return null;
        }

        var normalized = notes.Trim();
        if (normalized.Length > 2000)
        {
            throw new ArgumentException("Notes cannot exceed 2000 characters.", nameof(notes));
        }

        return normalized;
    }

    private static string? NormalizeCorrectionReason(Guid? correctsTransactionId, string? correctionReason)
    {
        if (correctsTransactionId is null)
        {
            return null;
        }

        var normalized = Guard.Required(correctionReason, nameof(correctionReason));
        if (normalized.Length > 500)
        {
            throw new ArgumentException("A correction reason cannot exceed 500 characters.", nameof(correctionReason));
        }

        return normalized;
    }
}
