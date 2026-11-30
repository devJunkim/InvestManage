using InvestManage.Wpf.Configuration;
using InvestManage.Wpf.ViewModels;

namespace InvestManage.Wpf.Tests;

public sealed class ApiEndpointSettingsTests
{
    [Fact]
    public void SavesAndLoadsTheApiAddress()
    {
        var path = Path.Combine(Path.GetTempPath(), "InvestManage.Tests", Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            var settings = new ApiEndpointSettings(path);
            Assert.Equal(ApiEndpointSettings.DefaultAddress, settings.Load());

            var viewModel = new ApiSettingsViewModel(settings, ApiEndpointSettings.DefaultAddress)
            {
                ApiBaseUrl = "http://localhost:5000"
            };
            viewModel.Save();

            Assert.Null(viewModel.ErrorMessage);
            Assert.Contains("Restart", viewModel.StatusMessage);
            Assert.Equal("http://localhost:5000/", new ApiEndpointSettings(path).Load().AbsoluteUri);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, true);
        }
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("file:///C:/settings")]
    [InlineData("https://user:password@example.com/")]
    [InlineData("https://example.com/?key=secret")]
    public void RejectsInvalidApiAddresses(string address)
    {
        Assert.Throws<ArgumentException>(() => ApiEndpointSettings.ParseAddress(address));
    }
}
