using InvestManage.Application.Prices;
using InvestManage.Contracts.Prices;
using InvestManage.Domain.Prices;
using Microsoft.AspNetCore.Mvc;

namespace InvestManage.Api.Controllers;

[ApiController]
[Route("api/v1/investment-items/{investmentItemId:guid}/prices")]
public sealed class PriceHistoryController(PriceHistoryService service, PriceCsvService csvService) : ControllerBase
{
    [HttpPost("csv/preview")]
    public async Task<ActionResult<PriceCsvPreviewResponse>> PreviewCsv(Guid investmentItemId,
        PriceCsvRequest request, CancellationToken cancellationToken)
    {
        var preview = await csvService.PreviewAsync(investmentItemId, request.Csv, cancellationToken);
        return Ok(new PriceCsvPreviewResponse(
            preview.Rows.Select(row => new PriceCsvRowResponse(row.Line, row.PriceDate, row.Price,
                (InvestManage.Contracts.Prices.PriceType)(int)row.Type)).ToList(),
            preview.Issues.Select(issue => new PriceCsvIssueResponse(issue.Line, issue.Message)).ToList(),
            preview.CanImport));
    }

    [HttpPost("csv/import")]
    public async Task<ActionResult<PriceCsvImportResponse>> ImportCsv(Guid investmentItemId,
        PriceCsvRequest request, CancellationToken cancellationToken) =>
        Ok(new PriceCsvImportResponse(await csvService.ImportAsync(investmentItemId, request.Csv, cancellationToken)));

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
