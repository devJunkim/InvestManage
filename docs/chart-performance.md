# Chart performance

The series API allows at most ten years and ten selected investments, so a selected-investment response has at most 36,530 daily points. The WPF plot uses a smaller drawing sample that retains extrema and missing-value gaps; hover details continue to use the full response.

The series calculator loads transactions and prices through the end date once. It advances a transaction cursor and a price cursor as each day is calculated. Portfolio and selected-investment queries also reuse price history for an investment held in more than one account.

Run `dotnet run --project benchmarks/SeriesCalculationBenchmark/SeriesCalculationBenchmark.csproj -c Release` to compare the repeated ledger calculation with the rolling calculation. On the development machine, 3,653 days and 1,000 buys took 342.3 ms with repeated scans and 1.0 ms with a rolling calculation. These are calculation timings, not end-to-end API timings; hardware and data distribution will change them.

The API integration tests use SQLite `EXPLAIN QUERY PLAN` to verify index use for account, assignment, transaction, and price lookups. The development SQL Server database was checked separately: it contains `IX_InvestmentAccounts_UserId_IsArchived_Name`, `IX_AccountInvestments_InvestmentAccountId_InvestmentItemId`, `IX_Transactions_AccountInvestmentId_TradeDate_CreatedAtUtc_Id`, and `IX_PriceHistory_InvestmentItemId_PriceDate_Type_Source`. SQL Server query-plan timing against a representative populated database remains a separate production-sizing exercise.
