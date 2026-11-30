namespace InvestManage.Contracts.Portfolio;

public sealed record InvestmentValuationResponse(
    Guid AccountId, Guid InvestmentItemId, DateOnly AsOfDate, string CurrencyCode,
    decimal Units, decimal BookCost, decimal NetContributions, decimal RealizedGain,
    decimal Distributions, decimal Expenses, decimal? MarketValue, decimal? UnrealizedGain,
    decimal? TotalGain, decimal? ReturnPercent, decimal? Price, DateOnly? PriceDate,
    string? PriceSource);
