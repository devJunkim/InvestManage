using InvestManage.Application.Prices;
using InvestManage.Contracts.Prices;
using InvestManage.Domain.Prices;
using Microsoft.AspNetCore.Mvc;

namespace InvestManage.Api.Controllers;

[ApiController]
[Route("api/v1/investment-items/{investmentItemId:guid}/prices")]
public sealed class PriceHistoryController(PriceHistoryService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PriceHistoryResponse>>> List(Guid investmentItemId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        Ok((await service.ListAsync(investmentItemId, from, to, cancellationToken)).Select(Map).ToList());

    [HttpPut("manual")]
    public async Task<ActionResult<PriceHistoryResponse>> SaveManual(Guid investmentItemId,
        SaveManualPriceRequest request, CancellationToken cancellationToken) =>
        Ok(Map(await service.SaveManualAsync(investmentItemId, request.PriceDate,
            (InvestManage.Domain.Prices.PriceType)(int)request.Type, request.Price, cancellationToken)));

    private static PriceHistoryResponse Map(PriceHistory price) => new(price.Id, price.InvestmentItemId,
        price.PriceDate, price.Price, (InvestManage.Contracts.Prices.PriceType)(int)price.Type, price.Source);
}
