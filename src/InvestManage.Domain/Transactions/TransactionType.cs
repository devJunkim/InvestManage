namespace InvestManage.Domain.Transactions;

public enum TransactionType
{
    Buy = 1,
    Sell = 2,
    ReinvestedDistribution = 3,
    CashDistribution = 4,
    Fee = 5,
    TransferIn = 6,
    TransferOut = 7
}
