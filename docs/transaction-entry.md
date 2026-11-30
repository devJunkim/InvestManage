# Transaction entry, history, and corrections

INVEST-22 introduced buy and sell entry. INVEST-23 adds chronological history, detail lookup, traceable corrections, and distribution, fee, and transfer activity.

## API

All endpoints are scoped to an investment already assigned to an account:

```http
GET  /api/v1/investment-accounts/{accountId}/investments/{investmentItemId}/transactions
GET  /api/v1/investment-accounts/{accountId}/investments/{investmentItemId}/transactions/{transactionId}
GET  /api/v1/investment-accounts/{accountId}/investments/{investmentItemId}/transactions/holdings?asOfDate=YYYY-MM-DD
POST /api/v1/investment-accounts/{accountId}/investments/{investmentItemId}/transactions
POST /api/v1/investment-accounts/{accountId}/investments/{investmentItemId}/transactions/{transactionId}/corrections
```

History is returned in deterministic chronological order: trade date, creation timestamp, then identifier. A successful create or correction returns `201 Created`. Validation failures use standard validation problem details with field-level messages.

## Audit-friendly corrections

A correction never updates or deletes the original financial record. The API creates a replacement transaction whose `CorrectsTransactionId` points to the prior record and whose required `CorrectionReason` explains the change.

History returns both records. `IsSuperseded` identifies a record that has been replaced. Only the latest effective record in a correction chain contributes to holdings, so the audit trail remains complete without double-counting units. A superseded record cannot be corrected again; select its latest replacement instead.

The holdings endpoint returns units held at the end of the requested trade date. It includes effective buy, sell, reinvested distribution, and transfer transactions; cash distributions and fees do not change units. Corrections replace their originals even when the replacement has a different trade date.

## Transaction types and validation

| Type | Holdings effect | Required values | Values that must be zero |
| --- | --- | --- | --- |
| `Buy` | Adds units | Quantity, unit price, amount | None |
| `Sell` | Removes units | Quantity, unit price, amount | None |
| `ReinvestedDistribution` | Adds units | Quantity, unit price, amount | None |
| `CashDistribution` | No unit change | Amount | Quantity, unit price, fees |
| `Fee` | No unit change | Amount | Quantity, unit price, separate fees |
| `TransferIn` | Adds units | Quantity | None; unit price, amount, and fees may be zero |
| `TransferOut` | Removes units | Quantity | None; unit price, amount, and fees may be zero |

All transactions require a trade date and supported currency. Settlement date is optional but cannot precede trade date. Quantity supports eight decimal places, unit price supports eight, and amount and fees support four. Notes are optional and limited to 2,000 characters; correction reasons are limited to 500.

The ledger rejects sells, transfer-outs, and corrections that would make dated units held negative. Validation evaluates only effective records in trade-date, creation-time, and identifier order, including backdated activity.

## WPF workflow

After signing in, open **Transactions**:

1. Select **Load accounts**, an active account, and an assigned investment.
2. Review the chronological history on the left; selecting a row shows its notes and correction metadata.
3. To enter activity, select a type and complete the fields described in the guidance below the type selector.
4. For unit-and-price activity, enter any two of quantity, unit price, and amount and select **Calculate**, or save directly.
5. To correct a row, select it, choose **Correct selected**, edit the copied values, enter a reason, and choose **Save correction**. Use **Cancel correction** to return to normal entry.

For unit-and-price activity, the form calculates values as follows:

- Quantity and amount calculate unit price using the investment's configured price precision.
- Quantity and unit price calculate amount rounded to two decimal places.
- Unit price and amount calculate quantity rounded to eight decimal places.
- When all three are entered, confirmation is required before unit price is replaced with amount divided by quantity at the investment's configured precision.

Amount is persisted as part of the transaction record. The WPF application communicates through `InvestManage.Client`; it never connects directly to SQL Server.
