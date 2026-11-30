namespace InvestManage.Contracts.Portfolio;

public sealed record InvestmentSelectionSeriesResponse(Guid InvestmentItemId, string Code,
    string Name, PortfolioSeriesResponse Series);
