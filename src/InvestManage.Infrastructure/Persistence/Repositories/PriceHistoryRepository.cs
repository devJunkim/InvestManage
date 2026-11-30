using InvestManage.Application.Prices;
using InvestManage.Domain.Investments;
using InvestManage.Domain.Prices;
using Microsoft.EntityFrameworkCore;

namespace InvestManage.Infrastructure.Persistence.Repositories;

public sealed class PriceHistoryRepository(InvestManageDbContext context) : IPriceHistoryRepository
{
    public Task<InvestmentItem?> FindItemAsync(Guid itemId, CancellationToken cancellationToken) =>
        context.InvestmentItems.AsNoTracking().SingleOrDefaultAsync(item => item.Id == itemId, cancellationToken);

    public async Task<IReadOnlyList<PriceHistory>> ListAsync(Guid itemId, DateOnly? from, DateOnly? to,
        CancellationToken cancellationToken)
    {
        var query = context.PriceHistory.AsNoTracking().Where(price => price.InvestmentItemId == itemId);
        if (from.HasValue) query = query.Where(price => price.PriceDate >= from.Value);
        if (to.HasValue) query = query.Where(price => price.PriceDate <= to.Value);
        return await query.OrderByDescending(price => price.PriceDate).ThenBy(price => price.Type)
            .ThenBy(price => price.Source).ToListAsync(cancellationToken);
    }

    public Task<PriceHistory?> FindAsync(Guid itemId, DateOnly date, PriceType type, string source,
        CancellationToken cancellationToken) =>
        context.PriceHistory.SingleOrDefaultAsync(price => price.InvestmentItemId == itemId &&
            price.PriceDate == date && price.Type == type && price.Source == source, cancellationToken);

    public async Task<IReadOnlyList<PriceHistory>> ListBySourceAsync(Guid itemId, string source,
        CancellationToken cancellationToken) =>
        await context.PriceHistory.AsNoTracking().Where(price => price.InvestmentItemId == itemId &&
            price.Source == source).ToListAsync(cancellationToken);

    public void Add(PriceHistory price) => context.PriceHistory.Add(price);
    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
