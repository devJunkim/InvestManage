using System.IO;
using System.Text.Json;

namespace InvestManage.Wpf.Configuration;

public sealed class ApiEndpointSettings(string filePath)
{
    public static readonly Uri DefaultAddress = new("https://localhost:7094/");

    public static ApiEndpointSettings ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "InvestManage", "settings.json"));

    public Uri Load()
    {
        if (!File.Exists(filePath))
        {
            return DefaultAddress;
        }

        var settings = JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(filePath));
        return ParseAddress(settings?.ApiBaseUrl ?? throw new InvalidDataException("The API settings file is invalid."));
    }

    public Uri Save(string address)
    {
        var uri = ParseAddress(address);
        var directory = Path.GetDirectoryName(filePath)
            ?? throw new InvalidOperationException("A settings directory is required.");
        Directory.CreateDirectory(directory);
        var temporaryPath = filePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(new StoredSettings(uri.AbsoluteUri)));
        File.Move(temporaryPath, filePath, true);
        return uri;
    }

    public static Uri ParseAddress(string address)
    {
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ArgumentException("Enter a valid HTTP or HTTPS API base URL.", nameof(address));
        }

        return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }

    private sealed record StoredSettings(string ApiBaseUrl);
}
