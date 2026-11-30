using InvestManage.Domain.Transactions;

namespace InvestManage.Domain.Tests.Transactions;

public sealed class TransactionTests
{
    [Fact]
    public void Constructor_PreservesFractionalQuantityAndPricePrecision()
    {
        var transaction = new Transaction(
            Guid.NewGuid(),
            Guid.NewGuid(),
            TransactionType.Buy,
            new DateOnly(2026, 10, 3),
            12.345678m,
            20.0812m,
            247.93m,
            9.99m,
            "cad",
            new DateOnly(2026, 10, 5),
            "  Initial purchase  ",
            new DateTimeOffset(2026, 10, 3, 12, 0, 0, TimeSpan.Zero));

        Assert.Equal(12.345678m, transaction.Quantity);
        Assert.Equal(20.0812m, transaction.UnitPrice);
        Assert.Equal("CAD", transaction.CurrencyCode);
        Assert.Equal("Initial purchase", transaction.Notes);
        Assert.Equal(new DateTimeOffset(2026, 10, 3, 12, 0, 0, TimeSpan.Zero), transaction.CreatedAtUtc);
        Assert.IsType<DateOnly>(transaction.TradeDate);
    }

    [Fact]
    public void Constructor_RejectsSettlementBeforeTradeDate()
    {
        Assert.Throws<ArgumentException>(() => new Transaction(
            Guid.NewGuid(),
            Guid.NewGuid(),
            TransactionType.Buy,
            new DateOnly(2026, 10, 5),
            1.25m,
            20.0812m,
            25.10m,
            0m,
            "CAD",
            new DateOnly(2026, 10, 4)));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Constructor_RejectsNonPositiveQuantity(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Transaction(
            Guid.NewGuid(),
            Guid.NewGuid(),
            TransactionType.Sell,
            new DateOnly(2026, 10, 5),
            decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
            20.0812m,
            20.08m,
            0m,
            "CAD"));
    }

    [Theory]
    [InlineData(TransactionType.CashDistribution)]
    [InlineData(TransactionType.Fee)]
    public void Constructor_CashOnlyTypes_RequireAmountAndRejectUnits(TransactionType type)
    {
        var transaction = new Transaction(
            Guid.NewGuid(), Guid.NewGuid(), type, new DateOnly(2026, 10, 5),
            0, 0, 25.50m, 0, "CAD");

        Assert.Equal(25.50m, transaction.Amount);
        Assert.Throws<ArgumentException>(() => new Transaction(
            Guid.NewGuid(), Guid.NewGuid(), type, new DateOnly(2026, 10, 5),
            1, 0, 25.50m, 0, "CAD"));
    }

    [Fact]
    public void Constructor_Correction_RequiresReasonAndLinksOriginal()
    {
        var originalId = Guid.NewGuid();
        var correction = new Transaction(
            Guid.NewGuid(), Guid.NewGuid(), TransactionType.Buy, new DateOnly(2026, 10, 5),
            1, 20.0812m, 20.08m, 0, "CAD", correctsTransactionId: originalId,
            correctionReason: "  Corrected statement  ");

        Assert.Equal(originalId, correction.CorrectsTransactionId);
        Assert.Equal("Corrected statement", correction.CorrectionReason);
        Assert.Throws<ArgumentException>(() => new Transaction(
            Guid.NewGuid(), Guid.NewGuid(), TransactionType.Buy, new DateOnly(2026, 10, 5),
            1, 20.0812m, 20.08m, 0, "CAD", correctsTransactionId: originalId));
    }
}
