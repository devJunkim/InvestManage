using InvestManage.Domain.Transactions;

namespace InvestManage.Domain.Tests.Transactions;

public sealed class TransactionLedgerTests
{
    private static readonly Guid AssignmentId = Guid.NewGuid();

    [Fact]
    public void UnitsHeldOn_UsesEffectiveTransactionsThroughRequestedTradeDate()
    {
        var purchase = Make(TransactionType.Buy, 1, 10m, 10);
        var correction = Make(TransactionType.Buy, 2, 12.34567891m, 10, purchase.Id);
        var sell = Make(TransactionType.Sell, 3, 2.5m, 12);
        var distribution = Make(TransactionType.CashDistribution, 4, 0m, 13);
        var transfer = Make(TransactionType.TransferIn, 5, 0.25m, 14);
        var ledger = new[] { transfer, sell, purchase, distribution, correction };

        Assert.Equal(0m, TransactionLedger.UnitsHeldOn(ledger, new DateOnly(2026, 9, 9)));
        Assert.Equal(12.34567891m, TransactionLedger.UnitsHeldOn(ledger, new DateOnly(2026, 9, 10)));
        Assert.Equal(9.84567891m, TransactionLedger.UnitsHeldOn(ledger, new DateOnly(2026, 9, 13)));
        Assert.Equal(10.09567891m, TransactionLedger.UnitsHeldOn(ledger, new DateOnly(2026, 9, 14)));
    }

    private static Transaction Make(TransactionType type, int dayOffset, decimal quantity, int tradeDay,
        Guid? corrects = null) => new(
            Guid.NewGuid(), AssignmentId, type, new DateOnly(2026, 9, tradeDay),
            quantity, type is TransactionType.CashDistribution ? 0m : 1m,
            1m, 0m, "CAD", createdAtUtc: new DateTimeOffset(2026, 9, dayOffset, 0, 0, 0, TimeSpan.Zero),
            correctsTransactionId: corrects, correctionReason: corrects.HasValue ? "Correct units" : null);
}
