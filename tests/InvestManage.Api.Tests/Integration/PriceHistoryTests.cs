using System.Net;
using System.Net.Http.Json;
using InvestManage.Contracts.Prices;
using InvestManage.Domain.Investments;
using InvestManage.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace InvestManage.Api.Tests.Integration;

public sealed class PriceHistoryTests(InvestManageApiFactory factory) : IClassFixture<InvestManageApiFactory>
{
    [Fact]
    public async Task ManualPrice_CanBeEnteredCorrectedAndListedAtInvestmentPrecision()
    {
        await factory.ResetDatabaseAsync();
        var itemId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<InvestManageDbContext>();
            context.InvestmentItems.Add(new InvestmentItem(itemId, "PCS112", "Fund", InvestmentType.MutualFund, "CAD", pricePrecision: 4));
            await context.SaveChangesAsync();
        }

        using var client = factory.CreateClient();
        var path = $"/api/v1/investment-items/{itemId:D}/prices";
        var first = await client.PutAsJsonAsync(path + "/manual",
            new SaveManualPriceRequest(new DateOnly(2026, 11, 28), 20.0812m, PriceType.NetAssetValue));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var initial = await first.Content.ReadFromJsonAsync<PriceHistoryResponse>();

        var corrected = await client.PutAsJsonAsync(path + "/manual",
            new SaveManualPriceRequest(new DateOnly(2026, 11, 28), 20.0813m, PriceType.NetAssetValue));
        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);
        var latest = await corrected.Content.ReadFromJsonAsync<PriceHistoryResponse>();
        Assert.Equal(initial?.Id, latest?.Id);

        var history = await client.GetFromJsonAsync<List<PriceHistoryResponse>>(path + "?from=2026-11-01&to=2026-11-30");
        Assert.Equal(20.0813m, Assert.Single(history!).Price);

        var invalid = await client.PutAsJsonAsync(path + "/manual",
            new SaveManualPriceRequest(new DateOnly(2026, 11, 28), 20.08123m, PriceType.NetAssetValue));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }
}
