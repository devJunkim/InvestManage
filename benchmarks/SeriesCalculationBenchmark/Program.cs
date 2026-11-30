using System.Diagnostics;
using InvestManage.Domain.Portfolio;
using InvestManage.Domain.Transactions;

var from = new DateOnly(2020, 1, 1);
var to = from.AddDays(3652);
var assignmentId = Guid.NewGuid();
var ledger = Enumerable.Range(0, 1000).Select(index => new Transaction(
    Guid.NewGuid(), assignmentId, TransactionType.Buy, from.AddDays(index * 3),
    1m, 20m, 20m, 0m, "CAD")).ToArray();

InvestmentPerformanceCalculator.Calculate(ledger, to, 21m);
var stopwatch = Stopwatch.StartNew();
InvestmentPerformance? baseline = null;
for (var day = from; day <= to; day = day.AddDays(1))
    baseline = InvestmentPerformanceCalculator.Calculate(ledger, day, 21m);
stopwatch.Stop();
var baselineTime = stopwatch.Elapsed;

var effective = TransactionLedger.EffectiveThrough(ledger, to);
var accumulator = new InvestmentPerformanceAccumulator();
var cursor = 0;
stopwatch.Restart();
InvestmentPerformance? rolling = null;
for (var day = from; day <= to; day = day.AddDays(1))
{
    while (cursor < effective.Count && effective[cursor].TradeDate <= day)
        accumulator.Apply(effective[cursor++]);
    rolling = accumulator.Snapshot(21m);
}
stopwatch.Stop();

if (baseline != rolling)
    throw new InvalidOperationException("Rolling and baseline calculations disagreed.");

Console.WriteLine($"Days: {to.DayNumber - from.DayNumber + 1}; transactions: {ledger.Length}");
Console.WriteLine($"Repeated ledger calculation: {baselineTime.TotalMilliseconds:N1} ms");
Console.WriteLine($"Rolling calculation: {stopwatch.Elapsed.TotalMilliseconds:N1} ms");
