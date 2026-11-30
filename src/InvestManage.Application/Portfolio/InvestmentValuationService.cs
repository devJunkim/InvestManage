using InvestManage.Application.Common;
using InvestManage.Application.Prices;
using InvestManage.Application.Transactions;
using InvestManage.Domain.Investments;
using InvestManage.Domain.Portfolio;
using InvestManage.Domain.Prices;
using InvestManage.Domain.Transactions;

namespace InvestManage.Application.Portfolio;

public sealed record InvestmentValuation(DateOnly AsOfDate, InvestmentPerformance Performance,
    decimal? Price, DateOnly? PriceDate, string? PriceSource, string CurrencyCode);

public sealed class InvestmentValuationService(ITransactionRepository transactions, IPriceHistoryRepository prices)
{
    public async Task<InvestmentValuation> CalculateAsync(Guid accountId, Guid investmentItemId, DateOnly asOfDate,
        CancellationToken cancellationToken = default)
    {
        if (asOfDate == default)
            throw new ApplicationValidationException(new Dictionary<string, string[]>
            { ["asOfDate"] = ["An as-of date is required."] });

        var assignment = await transactions.FindAssignmentAsync(accountId, investmentItemId, cancellationToken)
            ?? throw new ResourceNotFoundException("Account investment assignment", investmentItemId);
        var item = await prices.FindItemAsync(investmentItemId, cancellationToken)
            ?? throw new ResourceNotFoundException("Investment item", investmentItemId);
        var ledger = await transactions.ListForAssignmentAsync(assignment.Id, cancellationToken);
        if (TransactionLedger.EffectiveThrough(ledger, asOfDate)
            .Any(transaction => transaction.CurrencyCode != item.CurrencyCode))
            throw new ApplicationValidationException(new Dictionary<string, string[]>
            { ["currencyCode"] = ["Valuation requires transaction and investment currencies to match. Currency conversion is not available yet."] });
        var history = await prices.ListAsync(investmentItemId, null, asOfDate, cancellationToken);
        var preferredType = item.Type == InvestmentType.MutualFund || item.Type == InvestmentType.SegregatedFund
            ? PriceType.NetAssetValue : PriceType.MarketClose;
        var selected = history.OrderByDescending(price => price.PriceDate)
            .ThenBy(price => price.Type == preferredType ? 0 : 1)
            .ThenBy(price => price.Source == "Manual" ? 0 : 1)
            .ThenBy(price => price.Source, StringComparer.Ordinal)
            .FirstOrDefault();
        var performance = InvestmentPerformanceCalculator.Calculate(ledger, asOfDate, selected?.Price);
        return new InvestmentValuation(asOfDate, performance, selected?.Price, selected?.PriceDate,
            selected?.Source, item.CurrencyCode);
    }
}
