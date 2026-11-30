using InvestManage.Domain.Portfolio;
using InvestManage.Domain.Transactions;

namespace InvestManage.Domain.Tests.Portfolio;

public sealed class InvestmentPerformanceCalculatorTests
{
    private static readonly Guid Assignment = Guid.NewGuid();

    [Fact]
    public void AverageCost_PartialSaleFeesAndDistributions_Reconcile()
    {
        var ledger = new[]
        {
            Make(TransactionType.Buy, 1, 10m, 10m, 100m, 2m),
            Make(TransactionType.Buy, 2, 10m, 20m, 200m, 0m),
            Make(TransactionType.Sell, 3, 5m, 25m, 125m, 1m),
            Make(TransactionType.CashDistribution, 4, 0m, 0m, 10m, 0m),
            Make(TransactionType.Fee, 5, 0m, 0m, 3m, 0m)
        };

        var result = InvestmentPerformanceCalculator.Calculate(ledger, new DateOnly(2026, 10, 5), 22m);

        Assert.Equal(15m, result.Units);
        Assert.Equal(226.5m, result.BookCost);
        Assert.Equal(178m, result.NetContributions);
        Assert.Equal(48.5m, result.RealizedGain);
        Assert.Equal(330m, result.MarketValue);
        Assert.Equal(103.5m, result.UnrealizedGain);
        Assert.Equal(159m, result.TotalGain);
        Assert.Equal(89.3258m, result.ReturnPercent);
    }

    [Fact]
    public void CorrectionAndMissingPrice_DoNotCreateFalseMarketValue()
    {
        var original = Make(TransactionType.Buy, 1, 10m, 10m, 100m, 0m);
        var corrected = Make(TransactionType.Buy, 1, 12m, 10m, 120m, 0m, original.Id);

        var result = InvestmentPerformanceCalculator.Calculate([original, corrected],
            new DateOnly(2026, 10, 1), null);

        Assert.Equal(12m, result.Units);
        Assert.Equal(120m, result.BookCost);
        Assert.Null(result.MarketValue);
        Assert.Null(result.TotalGain);
    }

    private static Transaction Make(TransactionType type, int day, decimal quantity, decimal unitPrice,
        decimal amount, decimal fees, Guid? corrects = null) => new(Guid.NewGuid(), Assignment,
        type, new DateOnly(2026, 10, day), quantity, unitPrice, amount, fees, "CAD",
        correctsTransactionId: corrects, correctionReason: corrects.HasValue ? "Correction" : null);
}
