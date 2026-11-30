using InvestManage.Domain.Transactions;

namespace InvestManage.Application.Transactions;

public sealed record CreateTransactionCommand(
    Guid AccountId,
    Guid InvestmentItemId,
    TransactionType Type,
    DateOnly TradeDate,
    DateOnly? SettlementDate,
    decimal Quantity,
    decimal UnitPrice,
    decimal Amount,
    decimal Fees,
    string? CurrencyCode,
    string? Notes);

public sealed record CorrectTransactionCommand(
    Guid AccountId,
    Guid InvestmentItemId,
    Guid TransactionId,
    TransactionType Type,
    DateOnly TradeDate,
    DateOnly? SettlementDate,
    decimal Quantity,
    decimal UnitPrice,
    decimal Amount,
    decimal Fees,
    string? CurrencyCode,
    string? Notes,
    string? CorrectionReason);
