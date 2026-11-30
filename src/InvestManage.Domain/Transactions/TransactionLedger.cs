namespace InvestManage.Domain.Transactions;

public static class TransactionLedger
{
    public static decimal UnitsHeldOn(IEnumerable<Transaction> transactions, DateOnly asOfDate)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        if (asOfDate == default)
        {
            throw new ArgumentException("An as-of date is required.", nameof(asOfDate));
        }

        return EffectiveThrough(transactions, asOfDate)
            .Sum(transaction => transaction.AddsUnits ? transaction.Quantity :
                transaction.RemovesUnits ? -transaction.Quantity : 0m);
    }

    public static IReadOnlyList<Transaction> EffectiveThrough(IEnumerable<Transaction> transactions, DateOnly asOfDate)
    {
        ArgumentNullException.ThrowIfNull(transactions);
        if (asOfDate == default)
            throw new ArgumentException("An as-of date is required.", nameof(asOfDate));

        var ledger = transactions.ToList();
        var adjustedIds = ledger
            .Where(transaction => transaction.CorrectsTransactionId.HasValue)
            .Select(transaction => transaction.CorrectsTransactionId!.Value)
            .ToHashSet();

        return ledger
            .Where(transaction => transaction.TradeDate <= asOfDate && !adjustedIds.Contains(transaction.Id))
            .OrderBy(transaction => transaction.TradeDate)
            .ThenBy(transaction => transaction.CreatedAtUtc)
            .ThenBy(transaction => transaction.Id)
            .ToList();
    }
}
