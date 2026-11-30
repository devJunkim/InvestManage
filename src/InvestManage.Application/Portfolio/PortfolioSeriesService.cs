using InvestManage.Application.Accounts;
using InvestManage.Application.Common;
using InvestManage.Application.Investments;
using InvestManage.Application.Prices;
using InvestManage.Application.Transactions;
using InvestManage.Domain.Accounts;
using InvestManage.Domain.Investments;
using InvestManage.Domain.Portfolio;
using InvestManage.Domain.Prices;
using InvestManage.Domain.Transactions;

namespace InvestManage.Application.Portfolio;

public sealed record PortfolioSeriesPoint(DateOnly Date, decimal NetContributions,
    decimal? MarketValue, decimal? TotalGain, int MissingPriceCount);
public sealed record PortfolioSeries(string CurrencyCode, DateOnly From, DateOnly To,
    IReadOnlyList<PortfolioSeriesPoint> Points);

public sealed class PortfolioSeriesService(IInvestmentAccountRepository accounts,
    IInvestmentItemRepository investments, ITransactionRepository transactions,
    IPriceHistoryRepository prices)
{
    public async Task<PortfolioSeries> AccountAsync(Guid accountId, DateOnly from, DateOnly to,
        CancellationToken cancellationToken = default)
    {
        ValidateRange(from, to);
        var account = await accounts.FindAsync(accountId, true, false, cancellationToken)
            ?? throw new ResourceNotFoundException("Investment account", accountId);
        var loaded = await LoadAccountAsync(account, to, cancellationToken);
        return Build(account.CurrencyCode, from, to, loaded);
    }

    public async Task<PortfolioSeries> UserAsync(Guid userId, DateOnly from, DateOnly to,
        CancellationToken cancellationToken = default)
    {
        ValidateRange(from, to);
        if (!await accounts.UserExistsAsync(userId, cancellationToken))
            throw new ResourceNotFoundException("User", userId);
        var owned = await accounts.ListAsync(userId, true, cancellationToken);
        if (owned.Select(account => account.CurrencyCode).Distinct().Skip(1).Any())
            throw Error("currencyCode", "Portfolio series require one currency until FX conversion is available.");

        var loaded = new List<InvestmentData>();
        foreach (var account in owned)
            loaded.AddRange(await LoadAccountAsync(account, to, cancellationToken));
        return Build(owned.FirstOrDefault()?.CurrencyCode ?? "CAD", from, to, loaded);
    }

    private async Task<IReadOnlyList<InvestmentData>> LoadAccountAsync(InvestmentAccount account, DateOnly to,
        CancellationToken cancellationToken)
    {
        var items = await investments.ListForAccountAsync(account.Id, true, cancellationToken);
        var result = new List<InvestmentData>();
        foreach (var item in items)
        {
            if (item.CurrencyCode != account.CurrencyCode)
                throw Error("currencyCode", "Account investments must match the account currency.");
            var assignment = await transactions.FindAssignmentAsync(account.Id, item.Id, cancellationToken)
                ?? throw new ResourceNotFoundException("Account investment assignment", item.Id);
            var ledger = await transactions.ListForAssignmentAsync(assignment.Id, cancellationToken);
            if (ledger.Any(transaction => transaction.CurrencyCode != item.CurrencyCode))
                throw Error("currencyCode", "Transactions must match the investment currency.");
            var history = await prices.ListAsync(item.Id, null, to, cancellationToken);
            var preferred = item.Type is InvestmentType.MutualFund or InvestmentType.SegregatedFund
                ? PriceType.NetAssetValue : PriceType.MarketClose;
            var orderedPrices = history.OrderBy(price => price.PriceDate)
                .ThenBy(price => price.Type == preferred ? 1 : 0)
                .ThenBy(price => price.Source == "Manual" ? 1 : 0)
                .ThenBy(price => price.Source, StringComparer.Ordinal)
                .ToList();
            result.Add(new InvestmentData(item, ledger, orderedPrices));
        }
        return result;
    }

    private static PortfolioSeries Build(string currency, DateOnly from, DateOnly to,
        IReadOnlyList<InvestmentData> investments)
    {
        var rows = new List<PortfolioSeriesPoint>();
        for (var date = from; ; date = date.AddDays(1))
        {
            decimal net = 0, market = 0, gain = 0;
            var missing = 0;
            foreach (var item in investments)
            {
                var selected = item.PriceOn(date);
                var value = InvestmentPerformanceCalculator.Calculate(item.Transactions, date, selected?.Price);
                net += value.NetContributions;
                if (value.Units > 0 && !value.MarketValue.HasValue) missing++;
                market += value.MarketValue ?? 0m;
                gain += value.TotalGain ?? 0m;
            }
            rows.Add(new PortfolioSeriesPoint(date, net, missing == 0 ? market : null,
                missing == 0 ? gain : null, missing));
            if (date == to) break;
        }
        return new PortfolioSeries(currency, from, to, rows);
    }

    private static void ValidateRange(DateOnly from, DateOnly to)
    {
        if (from == default || to == default || from > to)
            throw Error("dateRange", "Provide a valid start and end date.");
        if (to.DayNumber - from.DayNumber > 3652)
            throw Error("dateRange", "A series cannot span more than ten years.");
    }

    private static ApplicationValidationException Error(string key, string message) =>
        new(new Dictionary<string, string[]> { [key] = [message] });

    private sealed class InvestmentData(InvestmentItem item, IReadOnlyList<Transaction> transactions,
        IReadOnlyList<PriceHistory> prices)
    {
        private int priceIndex;
        private PriceHistory? currentPrice;

        public InvestmentItem Item { get; } = item;
        public IReadOnlyList<Transaction> Transactions { get; } = transactions;

        public PriceHistory? PriceOn(DateOnly date)
        {
            while (priceIndex < prices.Count && prices[priceIndex].PriceDate <= date)
                currentPrice = prices[priceIndex++];
            return currentPrice;
        }
    }
}
