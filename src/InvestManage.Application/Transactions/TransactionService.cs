using InvestManage.Application.Common;
using InvestManage.Domain.Accounts;
using InvestManage.Domain.Transactions;

namespace InvestManage.Application.Transactions;

public sealed class TransactionService(ITransactionRepository repository)
{
    public async Task<TransactionResult> CreateAsync(CreateTransactionCommand command, CancellationToken cancellationToken = default)
    {
        var details = Validate(command.AccountId, command.InvestmentItemId, command.Type, command.TradeDate,
            command.SettlementDate, command.Quantity, command.UnitPrice, command.Amount, command.Fees,
            command.CurrencyCode, command.Notes);
        var assignment = await RequireActiveAssignmentAsync(command.AccountId, command.InvestmentItemId, cancellationToken);
        await EnsureCurrencyExistsAsync(details.CurrencyCode, cancellationToken);

        var transaction = CreateTransaction(assignment.Id, command.Type, command.TradeDate, command.SettlementDate,
            command.Quantity, command.UnitPrice, command.Amount, command.Fees, details.CurrencyCode, details.Notes);
        var ledger = await repository.ListForAssignmentAsync(assignment.Id, cancellationToken);
        EnsureLedgerNeverOversells(ledger.Append(transaction));

        repository.Add(transaction);
        await repository.SaveChangesAsync(cancellationToken);
        return new TransactionResult(transaction, command.AccountId, command.InvestmentItemId);
    }

    public async Task<IReadOnlyList<TransactionResult>> ListAsync(
        Guid accountId,
        Guid investmentItemId,
        CancellationToken cancellationToken = default)
    {
        ValidateIdentifiers(accountId, investmentItemId);
        var assignment = await RequireAssignmentAsync(accountId, investmentItemId, cancellationToken);
        var transactions = await repository.ListForAssignmentAsync(assignment.Id, cancellationToken);
        var supersededIds = transactions
            .Where(transaction => transaction.CorrectsTransactionId.HasValue)
            .Select(transaction => transaction.CorrectsTransactionId!.Value)
            .ToHashSet();

        return transactions
            .OrderBy(transaction => transaction.TradeDate)
            .ThenBy(transaction => transaction.CreatedAtUtc)
            .ThenBy(transaction => transaction.Id)
            .Select(transaction => new TransactionResult(
                transaction,
                accountId,
                investmentItemId,
                supersededIds.Contains(transaction.Id)))
            .ToList();
    }

    public async Task<decimal> UnitsHeldOnAsync(
        Guid accountId,
        Guid investmentItemId,
        DateOnly asOfDate,
        CancellationToken cancellationToken = default)
    {
        ValidateIdentifiers(accountId, investmentItemId);
        if (asOfDate == default)
        {
            throw Validation("asOfDate", "An as-of date is required.");
        }

        var assignment = await RequireAssignmentAsync(accountId, investmentItemId, cancellationToken);
        var transactions = await repository.ListForAssignmentAsync(assignment.Id, cancellationToken);
        return TransactionLedger.UnitsHeldOn(transactions, asOfDate);
    }

    public async Task<TransactionResult> GetAsync(
        Guid accountId,
        Guid investmentItemId,
        Guid transactionId,
        CancellationToken cancellationToken = default)
    {
        if (transactionId == Guid.Empty)
        {
            throw Validation("transactionId", "A non-empty transaction identifier is required.");
        }

        var transactions = await ListAsync(accountId, investmentItemId, cancellationToken);
        return transactions.SingleOrDefault(result => result.Transaction.Id == transactionId)
            ?? throw new ResourceNotFoundException("Transaction", transactionId);
    }

    public async Task<TransactionResult> CorrectAsync(
        CorrectTransactionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.TransactionId == Guid.Empty)
        {
            throw Validation("transactionId", "A non-empty transaction identifier is required.");
        }

        var details = Validate(command.AccountId, command.InvestmentItemId, command.Type, command.TradeDate,
            command.SettlementDate, command.Quantity, command.UnitPrice, command.Amount, command.Fees,
            command.CurrencyCode, command.Notes, command.CorrectionReason, requireCorrectionReason: true);
        var assignment = await RequireActiveAssignmentAsync(command.AccountId, command.InvestmentItemId, cancellationToken);
        var ledger = await repository.ListForAssignmentAsync(assignment.Id, cancellationToken);
        var original = ledger.SingleOrDefault(transaction => transaction.Id == command.TransactionId)
            ?? throw new ResourceNotFoundException("Transaction", command.TransactionId);
        if (ledger.Any(transaction => transaction.CorrectsTransactionId == original.Id))
        {
            throw Validation("transactionId", "This transaction has already been superseded. Correct the latest replacement instead.");
        }

        await EnsureCurrencyExistsAsync(details.CurrencyCode, cancellationToken);
        var correction = CreateTransaction(assignment.Id, command.Type, command.TradeDate, command.SettlementDate,
            command.Quantity, command.UnitPrice, command.Amount, command.Fees, details.CurrencyCode, details.Notes,
            original.Id, details.CorrectionReason);
        EnsureLedgerNeverOversells(ledger.Append(correction));

        repository.Add(correction);
        await repository.SaveChangesAsync(cancellationToken);
        return new TransactionResult(correction, command.AccountId, command.InvestmentItemId);
    }

    private async Task<AccountInvestment> RequireActiveAssignmentAsync(
        Guid accountId,
        Guid investmentItemId,
        CancellationToken cancellationToken) =>
        await repository.FindActiveAssignmentAsync(accountId, investmentItemId, cancellationToken)
        ?? throw new ResourceNotFoundException("Active account investment assignment", investmentItemId);

    private async Task<AccountInvestment> RequireAssignmentAsync(
        Guid accountId,
        Guid investmentItemId,
        CancellationToken cancellationToken) =>
        await repository.FindAssignmentAsync(accountId, investmentItemId, cancellationToken)
        ?? throw new ResourceNotFoundException("Account investment assignment", investmentItemId);

    private async Task EnsureCurrencyExistsAsync(string currencyCode, CancellationToken cancellationToken)
    {
        if (!await repository.CurrencyExistsAsync(currencyCode, cancellationToken))
        {
            throw Validation("currencyCode", "The specified currency does not exist.");
        }
    }

    private static Transaction CreateTransaction(
        Guid assignmentId,
        TransactionType type,
        DateOnly tradeDate,
        DateOnly? settlementDate,
        decimal quantity,
        decimal unitPrice,
        decimal amount,
        decimal fees,
        string currencyCode,
        string? notes,
        Guid? correctsTransactionId = null,
        string? correctionReason = null) =>
        new(Guid.NewGuid(), assignmentId, type, tradeDate, quantity, unitPrice, amount, fees, currencyCode,
            settlementDate, notes, correctsTransactionId: correctsTransactionId, correctionReason: correctionReason);

    private static TransactionDetails Validate(
        Guid accountId,
        Guid investmentItemId,
        TransactionType type,
        DateOnly tradeDate,
        DateOnly? settlementDate,
        decimal quantity,
        decimal unitPrice,
        decimal amount,
        decimal fees,
        string? currencyCode,
        string? notes,
        string? correctionReason = null,
        bool requireCorrectionReason = false)
    {
        var errors = new Dictionary<string, string[]>();
        AddIdentifierErrors(accountId, investmentItemId, errors);

        if (!Enum.IsDefined(type))
        {
            errors["type"] = ["The transaction type is not supported."];
        }

        if (tradeDate == default)
        {
            errors["tradeDate"] = ["A trade date is required."];
        }

        if (settlementDate < tradeDate)
        {
            errors["settlementDate"] = ["The settlement date cannot be before the trade date."];
        }

        ValidateValues(type, quantity, unitPrice, amount, fees, errors);

        var normalizedCurrencyCode = currencyCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalizedCurrencyCode.Length != 3 || normalizedCurrencyCode.Any(character => !char.IsAsciiLetterUpper(character)))
        {
            errors["currencyCode"] = ["A currency code must contain exactly three ASCII letters."];
        }

        var normalizedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (normalizedNotes?.Length > 2000)
        {
            errors["notes"] = ["Notes cannot exceed 2000 characters."];
        }

        var normalizedReason = string.IsNullOrWhiteSpace(correctionReason) ? null : correctionReason.Trim();
        if (requireCorrectionReason && normalizedReason is null)
        {
            errors["correctionReason"] = ["A correction reason is required."];
        }
        else if (normalizedReason?.Length > 500)
        {
            errors["correctionReason"] = ["A correction reason cannot exceed 500 characters."];
        }

        if (errors.Count > 0)
        {
            throw new ApplicationValidationException(errors);
        }

        return new TransactionDetails(normalizedCurrencyCode, normalizedNotes, normalizedReason);
    }

    private static void ValidateValues(
        TransactionType type,
        decimal quantity,
        decimal unitPrice,
        decimal amount,
        decimal fees,
        IDictionary<string, string[]> errors)
    {
        ValidateNonNegativeDecimal(quantity, 8, 100_000_000_000_000_000_000m, "quantity", "Quantity", errors);
        ValidateNonNegativeDecimal(unitPrice, 8, 100_000_000_000m, "unitPrice", "Unit price", errors);
        ValidateNonNegativeDecimal(amount, 4, 1_000_000_000_000_000m, "amount", "Amount", errors);
        ValidateNonNegativeDecimal(fees, 4, 1_000_000_000_000_000m, "fees", "Fees", errors);

        switch (type)
        {
            case TransactionType.Buy:
            case TransactionType.Sell:
            case TransactionType.ReinvestedDistribution:
                RequirePositive(quantity, "quantity", "Quantity", errors);
                RequirePositive(unitPrice, "unitPrice", "Unit price", errors);
                RequirePositive(amount, "amount", "Amount", errors);
                break;
            case TransactionType.CashDistribution:
            case TransactionType.Fee:
                RequireZero(quantity, "quantity", "Quantity", errors);
                RequireZero(unitPrice, "unitPrice", "Unit price", errors);
                RequirePositive(amount, "amount", "Amount", errors);
                RequireZero(fees, "fees", "Fees", errors);
                break;
            case TransactionType.TransferIn:
            case TransactionType.TransferOut:
                RequirePositive(quantity, "quantity", "Quantity", errors);
                break;
        }
    }

    private static void ValidateNonNegativeDecimal(
        decimal value,
        int maximumDecimalPlaces,
        decimal maximumExclusive,
        string key,
        string label,
        IDictionary<string, string[]> errors)
    {
        if (value < 0)
        {
            errors[key] = [$"{label} cannot be negative."];
        }
        else if (DecimalPlaces(value) > maximumDecimalPlaces)
        {
            errors[key] = [$"{label} cannot exceed {maximumDecimalPlaces} decimal places."];
        }
        else if (value >= maximumExclusive)
        {
            errors[key] = [$"{label} exceeds the supported value range."];
        }
    }

    private static void RequirePositive(decimal value, string key, string label, IDictionary<string, string[]> errors)
    {
        if (value <= 0)
        {
            errors[key] = [$"{label} must be greater than zero for this transaction type."];
        }
    }

    private static void RequireZero(decimal value, string key, string label, IDictionary<string, string[]> errors)
    {
        if (value != 0)
        {
            errors[key] = [$"{label} must be zero for this cash-only transaction type."];
        }
    }

    private static void ValidateIdentifiers(Guid accountId, Guid investmentItemId)
    {
        var errors = new Dictionary<string, string[]>();
        AddIdentifierErrors(accountId, investmentItemId, errors);
        if (errors.Count > 0)
        {
            throw new ApplicationValidationException(errors);
        }
    }

    private static void AddIdentifierErrors(Guid accountId, Guid investmentItemId, IDictionary<string, string[]> errors)
    {
        if (accountId == Guid.Empty)
        {
            errors["accountId"] = ["A non-empty investment account identifier is required."];
        }

        if (investmentItemId == Guid.Empty)
        {
            errors["investmentItemId"] = ["A non-empty investment item identifier is required."];
        }
    }

    private static int DecimalPlaces(decimal value) => (decimal.GetBits(value)[3] >> 16) & 0x7F;

    private static void EnsureLedgerNeverOversells(IEnumerable<Transaction> transactions)
    {
        var transactionsList = transactions.ToList();
        var supersededIds = transactionsList
            .Where(transaction => transaction.CorrectsTransactionId.HasValue)
            .Select(transaction => transaction.CorrectsTransactionId!.Value)
            .ToHashSet();

        decimal balance = 0;
        foreach (var transaction in transactionsList
                     .Where(transaction => !supersededIds.Contains(transaction.Id))
                     .OrderBy(transaction => transaction.TradeDate)
                     .ThenBy(transaction => transaction.CreatedAtUtc)
                     .ThenBy(transaction => transaction.Id))
        {
            if (transaction.AddsUnits)
            {
                balance += transaction.Quantity;
            }
            else if (transaction.RemovesUnits)
            {
                balance -= transaction.Quantity;
            }

            if (balance < 0)
            {
                throw Validation("quantity", "The transaction would make units held negative at that point in the transaction history.");
            }
        }
    }

    private static ApplicationValidationException Validation(string key, string message) =>
        new(new Dictionary<string, string[]> { [key] = [message] });

    private sealed record TransactionDetails(string CurrencyCode, string? Notes, string? CorrectionReason);
}
