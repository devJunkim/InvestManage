using InvestManage.Contracts.Portfolio;
using InvestManage.Wpf.ViewModels;

namespace InvestManage.Wpf.Tests;

public sealed class ChartSeriesTests
{
    [Fact]
    public void DisplayModesUseExactApiValues()
    {
        var start = new DateOnly(2026, 1, 1);
        PortfolioSeriesPointResponse[] points =
        [
            new(start, 100m, 100m, 0m, 0),
            new(start.AddDays(1), 100m, 120m, 20m, 0),
            new(start.AddDays(2), 100m, null, null, 1)
        ];

        Assert.Equal(120m, ChartsViewModel.BuildValues(points, ChartMode.MarketValue)[1].Value);
        Assert.Equal(20m, ChartsViewModel.BuildValues(points, ChartMode.ReturnPercent)[1].Value);
        Assert.Equal(120m, ChartsViewModel.BuildValues(points, ChartMode.Normalized)[1].Value);
        Assert.Null(ChartsViewModel.BuildValues(points, ChartMode.Normalized)[2].Value);
    }

    [Fact]
    public void SamplingRetainsExtremesAndMissingPriceGap()
    {
        var start = new DateOnly(2026, 1, 1);
        var points = Enumerable.Range(0, 1000).Select(index =>
            new ChartValue(start.AddDays(index), index == 500 ? null : index == 501 ? 1000m : 10m,
                null, 0m, null, index == 500 ? 1 : 0)).ToArray();

        var sampled = ChartLineSampler.Reduce(points);

        Assert.True(sampled.Count < points.Length);
        Assert.Contains(sampled, point => point.Date == start.AddDays(500) && point.Value is null);
        Assert.Contains(sampled, point => point.Date == start.AddDays(501) && point.Value == 1000m);
        Assert.Equal(start, sampled[0].Date);
        Assert.Equal(start.AddDays(999), sampled[^1].Date);
    }
}
