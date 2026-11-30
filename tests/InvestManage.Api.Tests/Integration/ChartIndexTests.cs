using InvestManage.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvestManage.Api.Tests.Integration;

public sealed class ChartIndexTests(InvestManageApiFactory factory) : IClassFixture<InvestManageApiFactory>
{
    [Theory]
    [InlineData("SELECT * FROM \"InvestmentAccounts\" WHERE \"UserId\" = 'x' AND \"IsArchived\" = 0",
        "IX_InvestmentAccounts_UserId_IsArchived_Name")]
    [InlineData("SELECT * FROM \"AccountInvestments\" WHERE \"InvestmentAccountId\" = 'x'",
        "IX_AccountInvestments_InvestmentAccountId_InvestmentItemId")]
    [InlineData("SELECT * FROM \"Transactions\" WHERE \"AccountInvestmentId\" = 'x' AND \"TradeDate\" <= '2026-11-30'",
        "IX_Transactions_AccountInvestmentId_TradeDate_CreatedAtUtc_Id")]
    [InlineData("SELECT * FROM \"PriceHistory\" WHERE \"InvestmentItemId\" = 'x' AND \"PriceDate\" <= '2026-11-30'",
        "IX_PriceHistory_InvestmentItemId_PriceDate_Type_Source")]
    public async Task ChartLookupsUseConfiguredIndexes(string query, string expectedIndex)
    {
        await factory.ResetDatabaseAsync();
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<InvestManageDbContext>();
        var connection = context.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.CommandText = "EXPLAIN QUERY PLAN " + query;
        await using var reader = await command.ExecuteReaderAsync();
        var details = new List<string>();
        while (await reader.ReadAsync()) details.Add(reader.GetString(3));
        Assert.Contains(details, detail => detail.Contains(expectedIndex, StringComparison.Ordinal));
    }
}
