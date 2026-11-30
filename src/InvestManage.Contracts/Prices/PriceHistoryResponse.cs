namespace InvestManage.Contracts.Prices;

public sealed record PriceHistoryResponse(Guid Id, Guid InvestmentItemId, DateOnly PriceDate,
    decimal Price, PriceType Type, string Source);
