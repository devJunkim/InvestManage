using InvestManage.Application.Transactions;
using InvestManage.Contracts.Transactions;
using Microsoft.AspNetCore.Mvc;
using ContractTransactionType = InvestManage.Contracts.Transactions.TransactionType;
using DomainTransactionType = InvestManage.Domain.Transactions.TransactionType;

namespace InvestManage.Api.Controllers;

[ApiController]
[Route("api/v1/investment-accounts/{accountId:guid}/investments/{investmentItemId:guid}/transactions")]
public sealed class TransactionsController(TransactionService service) : ControllerBase
{
    [HttpGet("holdings")]
    [ProducesResponseType<HoldingsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HoldingsResponse>> Holdings(
        Guid accountId,
        Guid investmentItemId,
        [FromQuery] DateOnly? asOfDate,
        CancellationToken cancellationToken)
    {
        if (asOfDate is null)
        {
            return ValidationProblem(new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["asOfDate"] = ["An as-of date is required."] }));
        }

        var units = await service.UnitsHeldOnAsync(accountId, investmentItemId, asOfDate.Value, cancellationToken);
        return Ok(new HoldingsResponse(accountId, investmentItemId, asOfDate.Value, units));
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TransactionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<TransactionResponse>>> List(
        Guid accountId,
        Guid investmentItemId,
        CancellationToken cancellationToken)
    {
        var results = await service.ListAsync(accountId, investmentItemId, cancellationToken);
        return Ok(results.Select(Map).ToList());
    }

    [HttpGet("{transactionId:guid}")]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionResponse>> Get(
        Guid accountId,
        Guid investmentItemId,
        Guid transactionId,
        CancellationToken cancellationToken) =>
        Ok(Map(await service.GetAsync(accountId, investmentItemId, transactionId, cancellationToken)));

    [HttpPost]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionResponse>> Create(
        Guid accountId,
        Guid investmentItemId,
        CreateTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(
            new CreateTransactionCommand(
                accountId,
                investmentItemId,
                (DomainTransactionType)(int)request.Type,
                request.TradeDate,
                request.SettlementDate,
                request.Quantity,
                request.UnitPrice,
                request.Amount,
                request.Fees,
                request.CurrencyCode,
                request.Notes),
            cancellationToken);
        return Created(
            $"api/v1/investment-accounts/{accountId:D}/investments/{investmentItemId:D}/transactions/{result.Transaction.Id:D}",
            Map(result));
    }

    [HttpPost("{transactionId:guid}/corrections")]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionResponse>> Correct(
        Guid accountId,
        Guid investmentItemId,
        Guid transactionId,
        CorrectTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await service.CorrectAsync(
            new CorrectTransactionCommand(
                accountId,
                investmentItemId,
                transactionId,
                (DomainTransactionType)(int)request.Type,
                request.TradeDate,
                request.SettlementDate,
                request.Quantity,
                request.UnitPrice,
                request.Amount,
                request.Fees,
                request.CurrencyCode,
                request.Notes,
                request.CorrectionReason),
            cancellationToken);

        return Created(
            $"api/v1/investment-accounts/{accountId:D}/investments/{investmentItemId:D}/transactions/{result.Transaction.Id:D}",
            Map(result));
    }

    private static TransactionResponse Map(TransactionResult result)
    {
        var transaction = result.Transaction;
        return new TransactionResponse(
            transaction.Id,
            result.AccountId,
            result.InvestmentItemId,
            (ContractTransactionType)(int)transaction.Type,
            transaction.TradeDate,
            transaction.SettlementDate,
            transaction.Quantity,
            transaction.UnitPrice,
            transaction.Amount,
            transaction.Fees,
            transaction.CurrencyCode,
            transaction.Notes,
            transaction.CreatedAtUtc,
            transaction.CorrectsTransactionId,
            transaction.CorrectionReason,
            result.IsSuperseded);
    }
}
