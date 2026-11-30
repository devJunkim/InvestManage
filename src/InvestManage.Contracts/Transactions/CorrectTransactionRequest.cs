namespace InvestManage.Contracts.Transactions;

public sealed record CorrectTransactionRequest(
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
