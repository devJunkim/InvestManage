namespace InvestManage.Contracts.Portfolio;

public sealed record PortfolioSeriesPointResponse(DateOnly Date, decimal NetContributions,
    decimal? MarketValue, decimal? TotalGain, int MissingPriceCount);
public sealed record PortfolioSeriesResponse(string CurrencyCode, DateOnly From, DateOnly To,
    IReadOnlyList<PortfolioSeriesPointResponse> Points);
