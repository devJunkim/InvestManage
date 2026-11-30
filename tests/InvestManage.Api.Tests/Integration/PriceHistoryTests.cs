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
    public async Task CsvPreview_ReportsDuplicates_AndImportIsAllOrNothing()
    {
        await factory.ResetDatabaseAsync();
        var itemId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<InvestManageDbContext>();
            context.InvestmentItems.Add(new InvestmentItem(itemId, "TDB3046", "Fund", InvestmentType.MutualFund, "CAD", pricePrecision: 4));
            await context.SaveChangesAsync();
        }

        using var client = factory.CreateClient();
        var path = $"/api/v1/investment-items/{itemId:D}/prices";
        const string validCsv = "Date,Price,Type\n2026-11-26,20.0812,NetAssetValue\n2026-11-27,20.1023,NetAssetValue";
        var preview = await client.PostAsJsonAsync(path + "/csv/preview", new PriceCsvRequest(validCsv));
        var details = await preview.Content.ReadFromJsonAsync<PriceCsvPreviewResponse>();
        Assert.True(details?.CanImport);
        Assert.Equal(2, details?.Rows.Count);

        var imported = await client.PostAsJsonAsync(path + "/csv/import", new PriceCsvRequest(validCsv));
        Assert.Equal(2, (await imported.Content.ReadFromJsonAsync<PriceCsvImportResponse>())?.ImportedCount);

        var duplicatePreview = await client.PostAsJsonAsync(path + "/csv/preview", new PriceCsvRequest(validCsv));
        var duplicateDetails = await duplicatePreview.Content.ReadFromJsonAsync<PriceCsvPreviewResponse>();
        Assert.False(duplicateDetails?.CanImport);
        Assert.Equal(2, duplicateDetails?.Issues.Count);

        const string mixedCsv = "Date,Price,Type\n2026-11-28,20.2000,NetAssetValue\n2026-11-29,20.20001,NetAssetValue";
        var rejected = await client.PostAsJsonAsync(path + "/csv/import", new PriceCsvRequest(mixedCsv));
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var history = await client.GetFromJsonAsync<List<PriceHistoryResponse>>(path);
        Assert.Equal(2, history?.Count);
    }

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
