namespace InvestManage.Contracts.Prices;

public sealed record SaveManualPriceRequest(DateOnly PriceDate, decimal Price, PriceType Type);
