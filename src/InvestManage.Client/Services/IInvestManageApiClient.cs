using InvestManage.Contracts;
using InvestManage.Contracts.Accounts;
using InvestManage.Contracts.Investments;
using InvestManage.Contracts.Transactions;
using InvestManage.Contracts.Users;
using InvestManage.Contracts.Prices;
using InvestManage.Contracts.Portfolio;

namespace InvestManage.Client.Services;

public interface IInvestManageApiClient
{
    Task<SystemStatusResponse> GetSystemStatusAsync(CancellationToken cancellationToken = default);
    Task<UserResponse> RegisterUserAsync(RegisterUserRequest request, CancellationToken cancellationToken = default);
    Task<UserResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InvestmentAccountResponse>> GetAccountsAsync(Guid userId, bool includeArchived, CancellationToken cancellationToken = default);
    Task<InvestmentAccountResponse> CreateAccountAsync(CreateInvestmentAccountRequest request, CancellationToken cancellationToken = default);
    Task<InvestmentAccountResponse> UpdateAccountAsync(Guid id, UpdateInvestmentAccountRequest request, CancellationToken cancellationToken = default);
    Task ArchiveAccountAsync(Guid id, CancellationToken cancellationToken = default);
    Task ReactivateAccountAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InvestmentItemResponse>> GetInvestmentItemsAsync(InvestmentItemFilter filter, CancellationToken cancellationToken = default);
    Task<InvestmentItemResponse> CreateInvestmentItemAsync(CreateInvestmentItemRequest request, CancellationToken cancellationToken = default);
    Task<InvestmentItemResponse> UpdateInvestmentItemAsync(Guid id, UpdateInvestmentItemRequest request, CancellationToken cancellationToken = default);
    Task ArchiveInvestmentItemAsync(Guid id, CancellationToken cancellationToken = default);
    Task ReactivateInvestmentItemAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InvestmentItemResponse>> GetAccountInvestmentsAsync(Guid accountId, bool includeArchived, CancellationToken cancellationToken = default);
    Task<InvestmentAssignmentResponse> AssignInvestmentAsync(Guid accountId, Guid investmentItemId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TransactionResponse>> GetTransactionsAsync(Guid accountId, Guid investmentItemId, CancellationToken cancellationToken = default);
    Task<HoldingsResponse> GetHoldingsAsync(Guid accountId, Guid investmentItemId, DateOnly asOfDate, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PriceHistoryResponse>> GetPricesAsync(Guid investmentItemId, DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default);
    Task<PriceHistoryResponse> SaveManualPriceAsync(Guid investmentItemId, SaveManualPriceRequest request, CancellationToken cancellationToken = default);
    Task<PriceCsvPreviewResponse> PreviewPriceCsvAsync(Guid investmentItemId, PriceCsvRequest request, CancellationToken cancellationToken = default);
    Task<PriceCsvImportResponse> ImportPriceCsvAsync(Guid investmentItemId, PriceCsvRequest request, CancellationToken cancellationToken = default);
    Task<InvestmentValuationResponse> GetInvestmentValuationAsync(Guid accountId, Guid investmentItemId, DateOnly asOfDate, CancellationToken cancellationToken = default);
    Task<AccountValuationResponse> GetAccountValuationAsync(Guid accountId, DateOnly asOfDate, CancellationToken cancellationToken = default);
    Task<PortfolioValuationResponse> GetPortfolioValuationAsync(Guid userId, DateOnly asOfDate, CancellationToken cancellationToken = default);
    Task<PortfolioSeriesResponse> GetAccountSeriesAsync(Guid accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    Task<PortfolioSeriesResponse> GetPortfolioSeriesAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InvestmentSelectionSeriesResponse>> GetInvestmentSeriesAsync(Guid userId,
        IReadOnlyList<Guid> investmentItemIds, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    Task<TransactionResponse> GetTransactionAsync(Guid accountId, Guid investmentItemId, Guid transactionId, CancellationToken cancellationToken = default);
    Task<TransactionResponse> CreateTransactionAsync(Guid accountId, Guid investmentItemId, CreateTransactionRequest request, CancellationToken cancellationToken = default);
    Task<TransactionResponse> CorrectTransactionAsync(Guid accountId, Guid investmentItemId, Guid transactionId, CorrectTransactionRequest request, CancellationToken cancellationToken = default);
}
