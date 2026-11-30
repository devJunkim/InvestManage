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
public sealed record InvestmentSelectionSeries(Guid InvestmentItemId, string Code, string Name,
    PortfolioSeries Series);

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
        var priceCache = new Dictionary<Guid, IReadOnlyList<PriceHistory>>();
        foreach (var account in owned)
            loaded.AddRange(await LoadAccountAsync(account, to, cancellationToken, priceCache: priceCache));
        return Build(owned.FirstOrDefault()?.CurrencyCode ?? "CAD", from, to, loaded);
    }

    public async Task<IReadOnlyList<InvestmentSelectionSeries>> InvestmentsAsync(Guid userId,
        IReadOnlyList<Guid> investmentItemIds, DateOnly from, DateOnly to,
        CancellationToken cancellationToken = default)
    {
        ValidateRange(from, to);
        var selected = investmentItemIds.Distinct().ToArray();
        if (selected.Length is 0 or > 10 || selected.Any(id => id == Guid.Empty))
            throw Error("investmentItemIds", "Select between one and ten investments.");
        if (!await accounts.UserExistsAsync(userId, cancellationToken))
            throw new ResourceNotFoundException("User", userId);

        var loaded = new List<InvestmentData>();
        var priceCache = new Dictionary<Guid, IReadOnlyList<PriceHistory>>();
        foreach (var account in await accounts.ListAsync(userId, true, cancellationToken))
            loaded.AddRange(await LoadAccountAsync(account, to, cancellationToken, selected, priceCache));

        if (loaded.Select(data => data.Item.Id).Distinct().Count() != selected.Length)
            throw Error("investmentItemIds", "Every selected investment must be assigned to one of your accounts.");
        if (loaded.Select(data => data.Item.CurrencyCode).Distinct().Skip(1).Any())
            throw Error("currencyCode", "Selected investments must share one currency until FX conversion is available.");

        return selected.Select(id =>
        {
            var matching = loaded.Where(data => data.Item.Id == id).ToArray();
            var item = matching[0].Item;
            return new InvestmentSelectionSeries(id, item.Code, item.Name,
                Build(item.CurrencyCode, from, to, matching));
        }).ToArray();
    }

    private async Task<IReadOnlyList<InvestmentData>> LoadAccountAsync(InvestmentAccount account, DateOnly to,
        CancellationToken cancellationToken, IReadOnlyCollection<Guid>? selectedIds = null,
        Dictionary<Guid, IReadOnlyList<PriceHistory>>? priceCache = null)
    {
        var items = await investments.ListForAccountAsync(account.Id, true, cancellationToken);
        var result = new List<InvestmentData>();
        foreach (var item in selectedIds is null ? items : items.Where(item => selectedIds.Contains(item.Id)))
        {
            if (item.CurrencyCode != account.CurrencyCode)
                throw Error("currencyCode", "Account investments must match the account currency.");
            var assignment = await transactions.FindAssignmentAsync(account.Id, item.Id, cancellationToken)
                ?? throw new ResourceNotFoundException("Account investment assignment", item.Id);
            var ledger = await transactions.ListForAssignmentAsync(assignment.Id, cancellationToken);
            if (ledger.Any(transaction => transaction.CurrencyCode != item.CurrencyCode))
                throw Error("currencyCode", "Transactions must match the investment currency.");
            if (priceCache is null || !priceCache.TryGetValue(item.Id, out var history))
            {
                history = await prices.ListAsync(item.Id, null, to, cancellationToken);
                priceCache?.Add(item.Id, history);
            }
            var preferred = item.Type is InvestmentType.MutualFund or InvestmentType.SegregatedFund
                ? PriceType.NetAssetValue : PriceType.MarketClose;
            var orderedPrices = history.OrderBy(price => price.PriceDate)
                .ThenBy(price => price.Type == preferred ? 1 : 0)
                .ThenBy(price => price.Source == "Manual" ? 1 : 0)
                .ThenBy(price => price.Source, StringComparer.Ordinal)
                .ToList();
            result.Add(new InvestmentData(item, TransactionLedger.EffectiveThrough(ledger, to), orderedPrices));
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
                var value = item.PerformanceOn(date, selected?.Price);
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
        private int transactionIndex;
        private PriceHistory? currentPrice;
        private readonly InvestmentPerformanceAccumulator performance = new();

        public InvestmentItem Item { get; } = item;

        public InvestmentPerformance PerformanceOn(DateOnly date, decimal? price)
        {
            while (transactionIndex < transactions.Count && transactions[transactionIndex].TradeDate <= date)
                performance.Apply(transactions[transactionIndex++]);
            return performance.Snapshot(price);
        }

        public PriceHistory? PriceOn(DateOnly date)
        {
            while (priceIndex < prices.Count && prices[priceIndex].PriceDate <= date)
                currentPrice = prices[priceIndex++];
            return currentPrice;
        }
    }
}
