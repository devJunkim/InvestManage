using InvestManage.Application.Accounts;
using InvestManage.Application.Common;
using InvestManage.Application.Investments;

namespace InvestManage.Application.Portfolio;

public sealed record AccountValuation(Guid AccountId, string AccountName, string CurrencyCode,
    DateOnly AsOfDate, IReadOnlyList<(Guid InvestmentItemId, InvestmentValuation Valuation)> Investments,
    decimal NetContributions, decimal BookCost, decimal RealizedGain, decimal? MarketValue,
    decimal? TotalGain, decimal? ReturnPercent, int MissingPriceCount);

public sealed record PortfolioValuation(Guid UserId, string CurrencyCode, DateOnly AsOfDate,
    IReadOnlyList<AccountValuation> Accounts, decimal NetContributions, decimal BookCost,
    decimal RealizedGain, decimal? MarketValue, decimal? TotalGain, decimal? ReturnPercent,
    int MissingPriceCount);

public sealed class PortfolioSummaryService(IInvestmentAccountRepository accounts,
    IInvestmentItemRepository investments, InvestmentValuationService valuations)
{
    public async Task<AccountValuation> AccountAsync(Guid accountId, DateOnly asOfDate,
        CancellationToken cancellationToken = default)
    {
        if (asOfDate == default) throw Error("asOfDate", "An as-of date is required.");
        var account = await accounts.FindAsync(accountId, true, false, cancellationToken)
            ?? throw new ResourceNotFoundException("Investment account", accountId);
        var items = await investments.ListForAccountAsync(accountId, true, cancellationToken);
        if (items.Any(item => item.CurrencyCode != account.CurrencyCode))
            throw Error("currencyCode", "All account investments must use the account currency until FX conversion is available.");

        var values = new List<(Guid InvestmentItemId, InvestmentValuation Valuation)>();
        foreach (var item in items)
            values.Add((item.Id, await valuations.CalculateAsync(accountId, item.Id, asOfDate, cancellationToken)));

        var missing = values.Count(value => value.Valuation.Performance.Units > 0 &&
            !value.Valuation.Performance.MarketValue.HasValue);
        var net = values.Sum(value => value.Valuation.Performance.NetContributions);
        var book = values.Sum(value => value.Valuation.Performance.BookCost);
        var realized = values.Sum(value => value.Valuation.Performance.RealizedGain);
        decimal? market = missing == 0 ? values.Sum(value => value.Valuation.Performance.MarketValue ?? 0m) : null;
        decimal? gain = missing == 0 ? values.Sum(value => value.Valuation.Performance.TotalGain ?? 0m) : null;
        return new AccountValuation(accountId, account.Name, account.CurrencyCode, asOfDate, values,
            net, book, realized, market, gain, ReturnPercent(gain, net), missing);
    }

    public async Task<PortfolioValuation> UserAsync(Guid userId, DateOnly asOfDate,
        CancellationToken cancellationToken = default)
    {
        if (asOfDate == default) throw Error("asOfDate", "An as-of date is required.");
        if (!await accounts.UserExistsAsync(userId, cancellationToken))
            throw new ResourceNotFoundException("User", userId);

        var owned = await accounts.ListAsync(userId, true, cancellationToken);
        if (owned.Select(account => account.CurrencyCode).Distinct().Skip(1).Any())
            throw Error("currencyCode", "Portfolio totals require one currency until FX conversion is available.");

        var results = new List<AccountValuation>();
        foreach (var account in owned)
            results.Add(await AccountAsync(account.Id, asOfDate, cancellationToken));

        var missing = results.Sum(result => result.MissingPriceCount);
        var net = results.Sum(result => result.NetContributions);
        decimal? market = missing == 0 ? results.Sum(result => result.MarketValue ?? 0m) : null;
        decimal? gain = missing == 0 ? results.Sum(result => result.TotalGain ?? 0m) : null;
        return new PortfolioValuation(userId, owned.FirstOrDefault()?.CurrencyCode ?? "CAD", asOfDate,
            results, net, results.Sum(result => result.BookCost),
            results.Sum(result => result.RealizedGain), market, gain, ReturnPercent(gain, net), missing);
    }

    private static decimal? ReturnPercent(decimal? gain, decimal net) => gain.HasValue && net > 0
        ? decimal.Round(gain.Value / net * 100m, 4, MidpointRounding.AwayFromZero) : null;

    private static ApplicationValidationException Error(string key, string message) =>
        new(new Dictionary<string, string[]> { [key] = [message] });
}
