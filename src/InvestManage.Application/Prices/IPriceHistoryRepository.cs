using InvestManage.Domain.Investments;
using InvestManage.Domain.Prices;

namespace InvestManage.Application.Prices;

public interface IPriceHistoryRepository
{
    Task<InvestmentItem?> FindItemAsync(Guid itemId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PriceHistory>> ListAsync(Guid itemId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);
    Task<PriceHistory?> FindAsync(Guid itemId, DateOnly date, PriceType type, string source, CancellationToken cancellationToken);
    Task<IReadOnlyList<PriceHistory>> ListBySourceAsync(Guid itemId, string source, CancellationToken cancellationToken);
    void Add(PriceHistory price);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
