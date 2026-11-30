using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using InvestManage.Client.Services;
using InvestManage.Contracts.Accounts;
using InvestManage.Contracts.Investments;
using InvestManage.Contracts.Prices;
using InvestManage.Contracts.Transactions;
using InvestManage.Contracts.Users;

var address = new Uri(args.Length == 0 ? "https://localhost:7094/" : args[0]);
using var http = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromMinutes(2) };
var client = new InvestManageApiClient(http);
await client.GetSystemStatusAsync();

var suffix = Guid.NewGuid().ToString("N")[..6];
var loginId = "chartdemo" + suffix;
var email = loginId + "@example.test";
var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
var user = await client.RegisterUserAsync(new RegisterUserRequest(
    "Chart", "Demo", email, loginId, password));
Console.WriteLine($"Demo login ID: {loginId}");
Console.WriteLine($"Demo email: {email}");
Console.WriteLine($"Demo password: {password}");
Console.WriteLine("Save these credentials: the password is displayed only for this run.");

var rrsp = await client.CreateAccountAsync(new CreateInvestmentAccountRequest(user.Id,
    "Demo RRSP", InvestmentAccountType.RegisteredRetirementSavingsPlan, "CAD"));
var tfsa = await client.CreateAccountAsync(new CreateInvestmentAccountRequest(user.Id,
    "Demo TFSA", InvestmentAccountType.TaxFreeSavingsAccount, "CAD"));

var growth = await CreateItemAsync("GROW" + suffix, "Sample Growth Fund",
    InvestmentType.MutualFund, 4);
var income = await CreateItemAsync("INCO" + suffix, "Sample Income Fund",
    InvestmentType.MutualFund, 4);
var stock = await CreateItemAsync("STCK" + suffix, "Sample Stock",
    InvestmentType.Stock, 2);

await client.AssignInvestmentAsync(rrsp.Id, growth.Id);
await client.AssignInvestmentAsync(tfsa.Id, growth.Id);
await client.AssignInvestmentAsync(rrsp.Id, income.Id);
await client.AssignInvestmentAsync(tfsa.Id, stock.Id);

var end = DateOnly.FromDateTime(DateTime.Today);
var start = end.AddMonths(-7);
var firstTradingDay = NextWeekday(start);
var assets = new[]
{
    new DemoAsset(growth, PriceType.NetAssetValue, 20m, 0.009m, 0.42m, 13d, 4),
    new DemoAsset(income, PriceType.NetAssetValue, 15m, -0.004m, 0.33m, 19d, 4),
    new DemoAsset(stock, PriceType.MarketClose, 42m, 0.021m, 1.9m, 11d, 2)
};
var priceByItem = new Dictionary<Guid, Dictionary<DateOnly, decimal>>();
var imported = 0;
foreach (var asset in assets)
{
    var prices = new Dictionary<DateOnly, decimal>();
    var csv = new StringBuilder("Date,Price,Type\n");
    for (var date = firstTradingDay; date <= end; date = date.AddDays(1))
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
        var day = date.DayNumber - firstTradingDay.DayNumber;
        var price = decimal.Round(asset.BasePrice + asset.DailyChange * day
            + asset.Wave * (decimal)Math.Sin(day / asset.WavePeriod),
            asset.Precision, MidpointRounding.AwayFromZero);
        prices.Add(date, price);
        csv.Append(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
            .Append(price.ToString($"F{asset.Precision}", CultureInfo.InvariantCulture)).Append(',')
            .Append(asset.PriceType).Append('\n');
    }
    priceByItem.Add(asset.Item.Id, prices);
    var result = await client.ImportPriceCsvAsync(asset.Item.Id, new PriceCsvRequest(csv.ToString()));
    imported += result.ImportedCount;
}

var transactionCount = 0;
await BuyAsync(rrsp.Id, growth.Id, firstTradingDay, 25m);
await BuyAsync(tfsa.Id, growth.Id, firstTradingDay, 12m);
await BuyAsync(rrsp.Id, income.Id, firstTradingDay, 30m);
await BuyAsync(tfsa.Id, stock.Id, firstTradingDay, 8m);
for (var month = 1; month <= 6; month++)
{
    var date = NextWeekday(firstTradingDay.AddMonths(month));
    if (date > end) break;
    await BuyAsync(rrsp.Id, growth.Id, date, 2m);
    await BuyAsync(rrsp.Id, income.Id, date, 1m);
    if (month % 2 == 0) await BuyAsync(tfsa.Id, stock.Id, date, 1m);
    if (month == 4) await SellAsync(tfsa.Id, stock.Id, date, 2m);
}

var series = await client.GetInvestmentSeriesAsync(user.Id,
    [growth.Id, income.Id, stock.Id], firstTradingDay, end);
if (series.Count != 3 || series.Any(line => line.Series.Points.Count < 180 ||
    line.Series.Points.All(point => point.MarketValue is null)))
    throw new InvalidOperationException("The chart sample data did not produce three complete series.");

Console.WriteLine($"Created 2 accounts, 3 investments, {transactionCount} transactions, and {imported} prices.");
Console.WriteLine($"Chart range: {firstTradingDay:yyyy-MM-dd} through {end:yyyy-MM-dd}.");
Console.WriteLine("Open Charts and select Portfolio, Account, or Investments to explore the sample data.");

async Task<InvestmentItemResponse> CreateItemAsync(string code, string name,
    InvestmentType type, int precision) => await client.CreateInvestmentItemAsync(
    new CreateInvestmentItemRequest(code, name, type, "CAD", "Chart demo", precision,
        "Generated sample data; not a real security."));

async Task BuyAsync(Guid accountId, Guid itemId, DateOnly date, decimal quantity) =>
    await TradeAsync(accountId, itemId, date, quantity, TransactionType.Buy);

async Task SellAsync(Guid accountId, Guid itemId, DateOnly date, decimal quantity) =>
    await TradeAsync(accountId, itemId, date, quantity, TransactionType.Sell);

async Task TradeAsync(Guid accountId, Guid itemId, DateOnly date, decimal quantity,
    TransactionType type)
{
    var price = priceByItem[itemId][date];
    var amount = decimal.Round(quantity * price, 2, MidpointRounding.AwayFromZero);
    await client.CreateTransactionAsync(accountId, itemId,
        new CreateTransactionRequest(type, date, null, quantity, price, amount,
            0m, "CAD", "Chart demo transaction"));
    transactionCount++;
}

static DateOnly NextWeekday(DateOnly date)
{
    while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        date = date.AddDays(1);
    return date;
}

internal sealed record DemoAsset(InvestmentItemResponse Item, PriceType PriceType,
    decimal BasePrice, decimal DailyChange, decimal Wave, double WavePeriod, int Precision);
