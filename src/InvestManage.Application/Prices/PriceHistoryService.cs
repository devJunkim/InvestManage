using InvestManage.Application.Common;
using InvestManage.Domain.Prices;

namespace InvestManage.Application.Prices;

public sealed class PriceHistoryService(IPriceHistoryRepository repository)
{
    private const string ManualSource = "Manual";

    public async Task<IReadOnlyList<PriceHistory>> ListAsync(Guid itemId, DateOnly? from, DateOnly? to,
        CancellationToken cancellationToken = default)
    {
        if (from > to)
        {
            throw Error("dateRange", "The start date cannot be after the end date.");
        }

        await RequireItemAsync(itemId, cancellationToken);
        return await repository.ListAsync(itemId, from, to, cancellationToken);
    }

    public async Task<PriceHistory> SaveManualAsync(Guid itemId, DateOnly date, PriceType type,
        decimal price, CancellationToken cancellationToken = default)
    {
        if (date == default) throw Error("priceDate", "A price date is required.");
        if (!Enum.IsDefined(type)) throw Error("type", "The price type is not supported.");
        if (price <= 0 || price >= 100_000_000_000m || DecimalPlaces(price) > 8)
            throw Error("price", "Price must be positive and have at most eight decimal places.");

        var item = await RequireItemAsync(itemId, cancellationToken);
        if (DecimalPlaces(price) > item.PricePrecision)
            throw Error("price", $"Price exceeds this investment's {item.PricePrecision}-decimal precision.");

        var existing = await repository.FindAsync(itemId, date, type, ManualSource, cancellationToken);
        if (existing is null)
        {
            existing = new PriceHistory(Guid.NewGuid(), itemId, date, price, type, ManualSource);
            repository.Add(existing);
        }
        else
        {
            existing.UpdatePrice(price);
        }

        await repository.SaveChangesAsync(cancellationToken);
        return existing;
    }

    private async Task<InvestManage.Domain.Investments.InvestmentItem> RequireItemAsync(Guid itemId,
        CancellationToken cancellationToken)
    {
        if (itemId == Guid.Empty) throw Error("investmentItemId", "An investment item is required.");
        return await repository.FindItemAsync(itemId, cancellationToken)
            ?? throw new ResourceNotFoundException("Investment item", itemId);
    }

    private static int DecimalPlaces(decimal value) => (decimal.GetBits(value)[3] >> 16) & 0x7F;
    private static ApplicationValidationException Error(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
