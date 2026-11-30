namespace InvestManage.Contracts.Transactions;

public sealed record HoldingsResponse(
    Guid AccountId,
    Guid InvestmentItemId,
    DateOnly AsOfDate,
    decimal UnitsHeld);
