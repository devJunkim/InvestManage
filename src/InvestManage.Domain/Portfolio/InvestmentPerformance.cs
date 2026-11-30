using InvestManage.Domain.Transactions;

namespace InvestManage.Domain.Portfolio;

public sealed record InvestmentPerformance(
    decimal Units,
    decimal BookCost,
    decimal NetContributions,
    decimal RealizedGain,
    decimal Distributions,
    decimal Expenses,
    decimal? MarketValue,
    decimal? UnrealizedGain,
    decimal? TotalGain,
    decimal? ReturnPercent);

public static class InvestmentPerformanceCalculator
{
    public static InvestmentPerformance Calculate(IEnumerable<Transaction> transactions, DateOnly asOfDate,
        decimal? price)
    {
        var accumulator = new InvestmentPerformanceAccumulator();
        foreach (var transaction in TransactionLedger.EffectiveThrough(transactions, asOfDate))
            accumulator.Apply(transaction);
        return accumulator.Snapshot(price);
    }
}

public sealed class InvestmentPerformanceAccumulator
{
    private decimal units, cost, netContributions, realized, distributions, expenses;

    public void Apply(Transaction transaction)
    {
        switch (transaction.Type)
        {
            case TransactionType.Buy:
                units += transaction.Quantity;
                cost += transaction.Amount + transaction.Fees;
                netContributions += transaction.Amount + transaction.Fees;
                break;
            case TransactionType.ReinvestedDistribution:
                units += transaction.Quantity;
                cost += transaction.Amount + transaction.Fees;
                distributions += transaction.Amount;
                expenses += transaction.Fees;
                break;
            case TransactionType.TransferIn:
                units += transaction.Quantity;
                cost += transaction.Amount;
                expenses += transaction.Fees;
                break;
            case TransactionType.Sell:
            case TransactionType.TransferOut:
                if (units < transaction.Quantity)
                    throw new InvalidOperationException("The effective ledger contains a disposition exceeding units held.");
                var removedCost = transaction.Quantity == units ? cost : cost * transaction.Quantity / units;
                units -= transaction.Quantity;
                cost -= removedCost;
                if (units == 0) cost = 0;
                if (transaction.Type == TransactionType.Sell)
                {
                    realized += transaction.Amount - transaction.Fees - removedCost;
                    netContributions -= transaction.Amount - transaction.Fees;
                }
                else expenses += transaction.Fees;
                break;
            case TransactionType.CashDistribution:
                distributions += transaction.Amount;
                break;
            case TransactionType.Fee:
                expenses += transaction.Amount;
                break;
        }
    }

    public InvestmentPerformance Snapshot(decimal? price)
    {
        var marketValue = price.HasValue ? decimal.Round(units * price.Value, 2, MidpointRounding.AwayFromZero) : (decimal?)null;
        var unrealized = marketValue - cost;
        var total = unrealized + realized + distributions - expenses;
        var returnPercent = total.HasValue && netContributions > 0
            ? decimal.Round(total.Value / netContributions * 100m, 4, MidpointRounding.AwayFromZero)
            : (decimal?)null;
        return new InvestmentPerformance(units, cost, netContributions, realized, distributions, expenses,
            marketValue, unrealized, total, returnPercent);
    }
}
