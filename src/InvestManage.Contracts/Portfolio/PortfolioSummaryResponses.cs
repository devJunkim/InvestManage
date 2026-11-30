namespace InvestManage.Contracts.Portfolio;

public sealed record AccountValuationResponse(Guid AccountId, string AccountName, string CurrencyCode,
    DateOnly AsOfDate, IReadOnlyList<InvestmentValuationResponse> Investments,
    decimal NetContributions, decimal BookCost, decimal RealizedGain, decimal? MarketValue,
    decimal? TotalGain, decimal? ReturnPercent, int MissingPriceCount);

public sealed record PortfolioValuationResponse(Guid UserId, string CurrencyCode, DateOnly AsOfDate,
    IReadOnlyList<AccountValuationResponse> Accounts, decimal NetContributions, decimal BookCost,
    decimal RealizedGain, decimal? MarketValue, decimal? TotalGain, decimal? ReturnPercent,
    int MissingPriceCount);
