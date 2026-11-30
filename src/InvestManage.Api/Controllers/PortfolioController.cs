using InvestManage.Application.Portfolio;
using InvestManage.Contracts.Portfolio;
using Microsoft.AspNetCore.Mvc;

namespace InvestManage.Api.Controllers;

[ApiController]
[Route("api/v1/investment-accounts/{accountId:guid}/investments/{investmentItemId:guid}/valuation")]
public sealed class PortfolioController(InvestmentValuationService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<InvestmentValuationResponse>> Get(Guid accountId, Guid investmentItemId,
        [FromQuery] DateOnly? asOfDate, CancellationToken cancellationToken)
    {
        if (asOfDate is null)
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            { ["asOfDate"] = ["An as-of date is required."] }));

        var result = await service.CalculateAsync(accountId, investmentItemId, asOfDate.Value, cancellationToken);
        var p = result.Performance;
        return Ok(new InvestmentValuationResponse(accountId, investmentItemId, result.AsOfDate,
            result.CurrencyCode, p.Units, p.BookCost, p.NetContributions, p.RealizedGain,
            p.Distributions, p.Expenses, p.MarketValue, p.UnrealizedGain, p.TotalGain,
            p.ReturnPercent, result.Price, result.PriceDate, result.PriceSource));
    }
}
