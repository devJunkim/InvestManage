using InvestManage.Application.Portfolio;
using InvestManage.Contracts.Portfolio;
using Microsoft.AspNetCore.Mvc;

namespace InvestManage.Api.Controllers;

[ApiController]
[Route("api/v1/investment-accounts/{accountId:guid}/investments/{investmentItemId:guid}/valuation")]
public sealed class PortfolioController(InvestmentValuationService service, PortfolioSummaryService summaries,
    PortfolioSeriesService series) : ControllerBase
{
    [HttpGet("/api/v1/investment-accounts/{accountId:guid}/series")]
    public async Task<ActionResult<PortfolioSeriesResponse>> AccountSeries(Guid accountId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
    {
        if (from is null || to is null) return MissingRange();
        return Ok(Map(await series.AccountAsync(accountId, from.Value, to.Value, cancellationToken)));
    }

    [HttpGet("/api/v1/users/{userId:guid}/portfolio/series")]
    public async Task<ActionResult<PortfolioSeriesResponse>> UserSeries(Guid userId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken)
    {
        if (from is null || to is null) return MissingRange();
        return Ok(Map(await series.UserAsync(userId, from.Value, to.Value, cancellationToken)));
    }

    [HttpGet("/api/v1/users/{userId:guid}/portfolio/investment-series")]
    public async Task<ActionResult<IReadOnlyList<InvestmentSelectionSeriesResponse>>> InvestmentSeries(Guid userId,
        [FromQuery] Guid[] investmentItemIds, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        CancellationToken cancellationToken)
    {
        if (from is null || to is null) return MissingRange();
        var result = await series.InvestmentsAsync(userId, investmentItemIds, from.Value, to.Value, cancellationToken);
        return Ok(result.Select(item => new InvestmentSelectionSeriesResponse(
            item.InvestmentItemId, item.Code, item.Name, Map(item.Series))).ToArray());
    }

    [HttpGet("/api/v1/investment-accounts/{accountId:guid}/valuation")]
    public async Task<ActionResult<AccountValuationResponse>> Account(Guid accountId,
        [FromQuery] DateOnly? asOfDate, CancellationToken cancellationToken)
    {
        if (asOfDate is null) return MissingDate();
        var result = await summaries.AccountAsync(accountId, asOfDate.Value, cancellationToken);
        return Ok(Map(result));
    }

    [HttpGet("/api/v1/users/{userId:guid}/portfolio/valuation")]
    public async Task<ActionResult<PortfolioValuationResponse>> UserPortfolio(Guid userId,
        [FromQuery] DateOnly? asOfDate, CancellationToken cancellationToken)
    {
        if (asOfDate is null) return MissingDate();
        var result = await summaries.UserAsync(userId, asOfDate.Value, cancellationToken);
        return Ok(new PortfolioValuationResponse(userId, result.CurrencyCode, result.AsOfDate,
            result.Accounts.Select(Map).ToList(), result.NetContributions, result.BookCost,
            result.RealizedGain, result.MarketValue, result.TotalGain, result.ReturnPercent,
            result.MissingPriceCount));
    }

    [HttpGet]
    public async Task<ActionResult<InvestmentValuationResponse>> Get(Guid accountId, Guid investmentItemId,
        [FromQuery] DateOnly? asOfDate, CancellationToken cancellationToken)
    {
        if (asOfDate is null) return MissingDate();

        var result = await service.CalculateAsync(accountId, investmentItemId, asOfDate.Value, cancellationToken);
        return Ok(Map(accountId, investmentItemId, result));
    }

    private static InvestmentValuationResponse Map(Guid accountId, Guid investmentItemId,
        InvestmentValuation result)
    {
        var p = result.Performance;
        return new InvestmentValuationResponse(accountId, investmentItemId, result.AsOfDate,
            result.CurrencyCode, p.Units, p.BookCost, p.NetContributions, p.RealizedGain,
            p.Distributions, p.Expenses, p.MarketValue, p.UnrealizedGain, p.TotalGain,
            p.ReturnPercent, result.Price, result.PriceDate, result.PriceSource);
    }

    private static AccountValuationResponse Map(AccountValuation result) =>
        new(result.AccountId, result.AccountName, result.CurrencyCode, result.AsOfDate,
            result.Investments.Select(value => Map(result.AccountId, value.InvestmentItemId, value.Valuation)).ToList(),
            result.NetContributions, result.BookCost, result.RealizedGain, result.MarketValue,
            result.TotalGain, result.ReturnPercent, result.MissingPriceCount);

    private static PortfolioSeriesResponse Map(PortfolioSeries result) =>
        new(result.CurrencyCode, result.From, result.To,
            result.Points.Select(point => new PortfolioSeriesPointResponse(point.Date,
                point.NetContributions, point.MarketValue, point.TotalGain, point.MissingPriceCount)).ToList());

    private ActionResult MissingDate() => ValidationProblem(new ValidationProblemDetails(
        new Dictionary<string, string[]> { ["asOfDate"] = ["An as-of date is required."] }));

    private ActionResult MissingRange() => ValidationProblem(new ValidationProblemDetails(
        new Dictionary<string, string[]> { ["dateRange"] = ["Start and end dates are required."] }));
}
