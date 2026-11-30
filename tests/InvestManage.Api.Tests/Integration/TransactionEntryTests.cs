using System.Net;
using System.Net.Http.Json;
using InvestManage.Contracts.Accounts;
using InvestManage.Contracts.Investments;
using InvestManage.Contracts.Transactions;
using InvestManage.Contracts.Portfolio;
using InvestManage.Contracts.Prices;
using Microsoft.AspNetCore.Mvc;

namespace InvestManage.Api.Tests.Integration;

public sealed class TransactionEntryTests(InvestManageApiFactory factory)
    : IClassFixture<InvestManageApiFactory>
{
    [Fact]
    public async Task SelectedInvestmentSeries_AggregatesAcrossAccountsAndRejectsUnownedSelection()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();
        var (firstAccount, itemId) = await CreateAssignedInvestmentAsync(client);
        var secondResponse = await client.PostAsJsonAsync("/api/v1/investment-accounts",
            new CreateInvestmentAccountRequest(InvestManageApiFactory.UserId, "TFSA",
                InvestmentAccountType.TaxFreeSavingsAccount, "CAD"));
        secondResponse.EnsureSuccessStatusCode();
        var second = await secondResponse.Content.ReadFromJsonAsync<InvestmentAccountResponse>();
        var secondAccount = Assert.IsType<InvestmentAccountResponse>(second).Id;
        (await client.PostAsync($"/api/v1/investment-accounts/{secondAccount:D}/investments/{itemId:D}", null))
            .EnsureSuccessStatusCode();

        foreach (var (accountId, quantity, amount) in new[]
                 {
                     (firstAccount, 10m, 200m), (secondAccount, 5m, 100m)
                 })
        {
            (await PostAsync(client, accountId, itemId,
                new CreateTransactionRequest(TransactionType.Buy, new DateOnly(2026, 10, 8), null,
                    quantity, 20m, amount, 0m, "CAD", null))).EnsureSuccessStatusCode();
        }
        (await client.PutAsJsonAsync($"/api/v1/investment-items/{itemId:D}/prices/manual",
            new SaveManualPriceRequest(new DateOnly(2026, 10, 9), 21m, PriceType.NetAssetValue)))
            .EnsureSuccessStatusCode();

        var path = $"/api/v1/users/{InvestManageApiFactory.UserId:D}/portfolio/investment-series"
            + $"?from=2026-10-08&to=2026-10-10&investmentItemIds={itemId:D}";
        var result = await client.GetFromJsonAsync<List<InvestmentSelectionSeriesResponse>>(path);
        var selected = Assert.Single(result!);
        Assert.Equal("TDB3046", selected.Code);
        Assert.Equal(300m, selected.Series.Points[1].NetContributions);
        Assert.Equal(315m, selected.Series.Points[1].MarketValue);
        Assert.Null(selected.Series.Points[0].MarketValue);

        var unowned = await client.GetAsync(path.Replace(itemId.ToString("D"), Guid.NewGuid().ToString("D")));
        Assert.Equal(HttpStatusCode.BadRequest, unowned.StatusCode);

        var tooMany = await client.GetAsync(
            $"/api/v1/users/{InvestManageApiFactory.UserId:D}/portfolio/investment-series"
            + "?from=2026-10-08&to=2026-10-10"
            + string.Concat(Enumerable.Range(0, 11).Select(_ => $"&investmentItemIds={Guid.NewGuid():D}")));
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }

    [Fact]
    public async Task DailySeries_CarriesForwardPricesAndMarksMissingValueDates()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();
        var (accountId, itemId) = await CreateAssignedInvestmentAsync(client);
        var buy = await PostAsync(client, accountId, itemId,
            new CreateTransactionRequest(TransactionType.Buy, new DateOnly(2026, 10, 8), null,
                10m, 20m, 200m, 0m, "CAD", null));
        Assert.Equal(HttpStatusCode.Created, buy.StatusCode);
        var saved = await client.PutAsJsonAsync($"/api/v1/investment-items/{itemId:D}/prices/manual",
            new SaveManualPriceRequest(new DateOnly(2026, 10, 9), 21m,
                InvestManage.Contracts.Prices.PriceType.NetAssetValue));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var series = await client.GetFromJsonAsync<PortfolioSeriesResponse>(
            $"/api/v1/investment-accounts/{accountId:D}/series?from=2026-10-08&to=2026-10-10");
        Assert.Equal(3, series?.Points.Count);
        Assert.Null(series?.Points[0].MarketValue);
        Assert.Equal(1, series?.Points[0].MissingPriceCount);
        Assert.Equal(210m, series?.Points[1].MarketValue);
        Assert.Equal(210m, series?.Points[2].MarketValue);

        var portfolio = await client.GetFromJsonAsync<PortfolioSeriesResponse>(
            $"/api/v1/users/{InvestManageApiFactory.UserId:D}/portfolio/series?from=2026-10-08&to=2026-10-10");
        Assert.Equal(210m, portfolio?.Points[2].MarketValue);

        var invalid = await client.GetAsync(
            $"/api/v1/investment-accounts/{accountId:D}/series?from=2026-10-11&to=2026-10-10");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task AccountAndPortfolioSummary_AggregateInvestmentAndShowMissingPrice()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();
        var (accountId, itemId) = await CreateAssignedInvestmentAsync(client);
        var buy = await PostAsync(client, accountId, itemId,
            new CreateTransactionRequest(TransactionType.Buy, new DateOnly(2026, 10, 8), null,
                10m, 20m, 200m, 0m, "CAD", null));
        Assert.Equal(HttpStatusCode.Created, buy.StatusCode);

        var path = $"/api/v1/investment-accounts/{accountId:D}/valuation?asOfDate=2026-10-10";
        var withoutPrice = await client.GetFromJsonAsync<AccountValuationResponse>(path);
        Assert.Equal(1, withoutPrice?.MissingPriceCount);
        Assert.Null(withoutPrice?.MarketValue);

        var saved = await client.PutAsJsonAsync($"/api/v1/investment-items/{itemId:D}/prices/manual",
            new SaveManualPriceRequest(new DateOnly(2026, 10, 9), 21m,
                InvestManage.Contracts.Prices.PriceType.NetAssetValue));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var account = await client.GetFromJsonAsync<AccountValuationResponse>(path);
        Assert.Equal(210m, account?.MarketValue);
        Assert.Equal(10m, account?.TotalGain);
        Assert.Single(account!.Investments);

        var portfolio = await client.GetFromJsonAsync<PortfolioValuationResponse>(
            $"/api/v1/users/{InvestManageApiFactory.UserId:D}/portfolio/valuation?asOfDate=2026-10-10");
        Assert.Equal(210m, portfolio?.MarketValue);
        Assert.Equal(0, portfolio?.MissingPriceCount);
    }

    [Fact]
    public async Task Valuation_UsesLatestPriorPriceAndReportsMissingPrices()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();
        var (accountId, itemId) = await CreateAssignedInvestmentAsync(client);
        var buy = await PostAsync(client, accountId, itemId,
            new CreateTransactionRequest(TransactionType.Buy, new DateOnly(2026, 10, 8), null,
                10m, 20m, 200m, 0m, "CAD", null));
        Assert.Equal(HttpStatusCode.Created, buy.StatusCode);
        var path = $"/api/v1/investment-accounts/{accountId:D}/investments/{itemId:D}/valuation?asOfDate=2026-10-10";
        var missing = await client.GetFromJsonAsync<InvestmentValuationResponse>(path);
        Assert.Null(missing?.MarketValue);

        var saved = await client.PutAsJsonAsync($"/api/v1/investment-items/{itemId:D}/prices/manual",
            new SaveManualPriceRequest(new DateOnly(2026, 10, 9), 21.1234m,
                InvestManage.Contracts.Prices.PriceType.NetAssetValue));
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var valued = await client.GetFromJsonAsync<InvestmentValuationResponse>(path);
        Assert.Equal(10m, valued?.Units);
        Assert.Equal(211.23m, valued?.MarketValue);
        Assert.Equal(11.23m, valued?.UnrealizedGain);
        Assert.Equal(new DateOnly(2026, 10, 9), valued?.PriceDate);
    }

    [Fact]
    public async Task BuyAndSell_ArePersisted_WhileOversellingIsRejected()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();
        var (accountId, itemId) = await CreateAssignedInvestmentAsync(client);

        var buyResponse = await PostAsync(client, accountId, itemId, new CreateTransactionRequest(
            TransactionType.Buy,
            new DateOnly(2026, 10, 8),
            new DateOnly(2026, 10, 10),
            10.5m,
            20.0812m,
            210.85m,
            9.99m,
            "cad",
            "Opening purchase"));
        Assert.True(buyResponse.StatusCode == HttpStatusCode.Created,
            await buyResponse.Content.ReadAsStringAsync());
        var buy = await buyResponse.Content.ReadFromJsonAsync<TransactionResponse>();
        Assert.Equal(10.5m, buy?.Quantity);
        Assert.Equal(20.0812m, buy?.UnitPrice);
        Assert.Equal("CAD", buy?.CurrencyCode);
        Assert.Equal("Opening purchase", buy?.Notes);

        var sellResponse = await PostAsync(client, accountId, itemId, new CreateTransactionRequest(
            TransactionType.Sell,
            new DateOnly(2026, 10, 9),
            null,
            4.25m,
            21.1234m,
            89.77m,
            0m,
            "CAD",
            null));
        Assert.Equal(HttpStatusCode.Created, sellResponse.StatusCode);

        var beforeSale = await client.GetFromJsonAsync<HoldingsResponse>(
            $"api/v1/investment-accounts/{accountId:D}/investments/{itemId:D}/transactions/holdings?asOfDate=2026-10-08");
        var afterSale = await client.GetFromJsonAsync<HoldingsResponse>(
            $"api/v1/investment-accounts/{accountId:D}/investments/{itemId:D}/transactions/holdings?asOfDate=2026-10-09");
        Assert.Equal(10.5m, beforeSale?.UnitsHeld);
        Assert.Equal(6.25m, afterSale?.UnitsHeld);

        var oversellResponse = await PostAsync(client, accountId, itemId, new CreateTransactionRequest(
            TransactionType.Sell,
            new DateOnly(2026, 10, 9),
            null,
            6.25000001m,
            21.1234m,
            132.02m,
            0m,
            "CAD",
            null));
        Assert.Equal(HttpStatusCode.BadRequest, oversellResponse.StatusCode);
        var problem = await oversellResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("quantity", problem?.Errors.Keys ?? []);
    }

    [Fact]
    public async Task InvalidTransaction_ReturnsFieldLevelValidation()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();
        var (accountId, itemId) = await CreateAssignedInvestmentAsync(client);

        var response = await PostAsync(client, accountId, itemId, new CreateTransactionRequest(
            TransactionType.Buy,
            new DateOnly(2026, 10, 9),
            new DateOnly(2026, 10, 8),
            0,
            -1,
            -1,
            -1,
            "CA",
            null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(
            ["amount", "currencyCode", "fees", "quantity", "settlementDate", "unitPrice"],
            (problem?.Errors.Keys ?? []).OrderBy(key => key).ToArray());
    }

    [Fact]
    public async Task HistoryAndCorrection_PreserveOriginalAndReturnChronologicalAuditTrail()
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();
        var (accountId, itemId) = await CreateAssignedInvestmentAsync(client);

        var buyResponse = await PostAsync(client, accountId, itemId, new CreateTransactionRequest(
            TransactionType.Buy, new DateOnly(2026, 10, 3), null, 10, 20, 200, 0, "CAD", "Original"));
        var original = await buyResponse.Content.ReadFromJsonAsync<TransactionResponse>();
        var originalId = Assert.IsType<TransactionResponse>(original).Id;

        var cashResponse = await PostAsync(client, accountId, itemId, new CreateTransactionRequest(
            TransactionType.CashDistribution, new DateOnly(2026, 10, 2), null, 0, 0, 15.25m, 0, "CAD", "Dividend"));
        Assert.Equal(HttpStatusCode.Created, cashResponse.StatusCode);

        var correctionResponse = await client.PostAsJsonAsync(
            $"/api/v1/investment-accounts/{accountId:D}/investments/{itemId:D}/transactions/{originalId:D}/corrections",
            new CorrectTransactionRequest(
                TransactionType.Buy, new DateOnly(2026, 10, 3), null, 12, 20, 240, 0, "CAD",
                "Corrected", "Broker statement correction"));
        Assert.Equal(HttpStatusCode.Created, correctionResponse.StatusCode);
        var correction = await correctionResponse.Content.ReadFromJsonAsync<TransactionResponse>();
        Assert.Equal(originalId, correction?.CorrectsTransactionId);

        var history = await client.GetFromJsonAsync<List<TransactionResponse>>(
            $"/api/v1/investment-accounts/{accountId:D}/investments/{itemId:D}/transactions");

        Assert.Equal(3, history?.Count);
        Assert.Equal(TransactionType.CashDistribution, history?[0].Type);
        Assert.True(history?.Single(item => item.Id == originalId).IsSuperseded);
        Assert.False(history?.Single(item => item.Id == correction!.Id).IsSuperseded);

        var detail = await client.GetFromJsonAsync<TransactionResponse>(
            $"/api/v1/investment-accounts/{accountId:D}/investments/{itemId:D}/transactions/{correction!.Id:D}");
        Assert.Equal("Broker statement correction", detail?.CorrectionReason);
    }

    [Theory]
    [InlineData(TransactionType.ReinvestedDistribution, 2, 10, 20)]
    [InlineData(TransactionType.CashDistribution, 0, 0, 20)]
    [InlineData(TransactionType.Fee, 0, 0, 20)]
    [InlineData(TransactionType.TransferIn, 2, 0, 0)]
    public async Task AdditionalTransactionType_ValidShape_IsAccepted(
        TransactionType type,
        decimal quantity,
        decimal unitPrice,
        decimal amount)
    {
        await factory.ResetDatabaseAsync();
        using var client = factory.CreateClient();
        var (accountId, itemId) = await CreateAssignedInvestmentAsync(client);

        var response = await PostAsync(client, accountId, itemId, new CreateTransactionRequest(
            type, new DateOnly(2026, 10, 9), null, quantity, unitPrice, amount, 0, "CAD", null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        Guid accountId,
        Guid itemId,
        CreateTransactionRequest request) =>
        client.PostAsJsonAsync(
            $"/api/v1/investment-accounts/{accountId:D}/investments/{itemId:D}/transactions",
            request);

    private static async Task<(Guid AccountId, Guid ItemId)> CreateAssignedInvestmentAsync(HttpClient client)
    {
        var accountResponse = await client.PostAsJsonAsync(
            "/api/v1/investment-accounts",
            new CreateInvestmentAccountRequest(
                InvestManageApiFactory.UserId,
                "RRSP",
                InvestmentAccountType.RegisteredRetirementSavingsPlan,
                "CAD"));
        accountResponse.EnsureSuccessStatusCode();
        var account = await accountResponse.Content.ReadFromJsonAsync<InvestmentAccountResponse>();

        var itemResponse = await client.PostAsJsonAsync(
            "/api/v1/investment-items",
            new CreateInvestmentItemRequest(
                "TDB3046",
                "TD mutual fund",
                InvestmentType.MutualFund,
                "CAD",
                "TD",
                4,
                null));
        itemResponse.EnsureSuccessStatusCode();
        var item = await itemResponse.Content.ReadFromJsonAsync<InvestmentItemResponse>();

        var accountId = Assert.IsType<InvestmentAccountResponse>(account).Id;
        var itemId = Assert.IsType<InvestmentItemResponse>(item).Id;
        var assignmentResponse = await client.PostAsync(
            $"/api/v1/investment-accounts/{accountId:D}/investments/{itemId:D}",
            null);
        assignmentResponse.EnsureSuccessStatusCode();
        return (accountId, itemId);
    }
}
