using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using SettingsSensei.Core.GameData;
using SettingsSensei.Core.Support;

namespace SettingsSensei.App.Services;

/// <summary>A message for the user when the relay cannot do a request.</summary>
public sealed class RelayException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Sensei's relay (a small Cloudflare Worker, see relay/). Sensei talks only to the relay, never to the
/// owner's accounts. Nothing goes out when Sensei is Offline (see Network).
/// </summary>
public static class Relay
{
    /// <summary>The relay address. When it is empty, Send, Suggest and updates are off.</summary>
    public const string BaseUrl = "https://sensei-relay.quiet-lantern-b36d.workers.dev";

    public static bool IsReady => BaseUrl.Length > 0;

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SettingsSensei/1.0");
        client.DefaultRequestHeaders.Add("X-Settings-Sensei", "1");
        return client;
    }

    public static async Task<string> GetAsync(string path)
    {
        if (Network.WhyOffline is { } why) throw new RelayException(why);
        try
        {
            using var response = await Http.GetAsync(BaseUrl.TrimEnd('/') + path);
            if (!response.IsSuccessStatusCode) throw new RelayException(Message(response.StatusCode));
            return await response.Content.ReadAsStringAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new RelayException("Sensei could not reach his relay. Check your internet connection and try again.", ex);
        }
    }

    public static async Task PostAsync(string path, object body)
    {
        if (Network.WhyOffline is { } why) throw new RelayException(why);
        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var response = await Http.PostAsync(BaseUrl.TrimEnd('/') + path, content);
            if (!response.IsSuccessStatusCode) throw new RelayException(Message(response.StatusCode));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new RelayException("Sensei could not reach his relay. Check your internet connection and try again.", ex);
        }
    }

    private static string Message(HttpStatusCode status) => status switch
    {
        HttpStatusCode.TooManyRequests => "Too many messages in a short time. Wait a minute and try again.",
        HttpStatusCode.NotFound => "The relay does not know this request. A newer Sensei may be needed.",
        _ => "The relay had a problem. Try again later.",
    };
}

/// <summary>
/// Newer game data from the relay. Every file is checked against the manifest hash and read once
/// before it is saved. The new data is used after Sensei starts again.
/// </summary>
public static class DataUpdate
{
    /// <summary>The relay's manifest when it is newer than the data Sensei uses now, or null.</summary>
    public static async Task<DataManifest?> CheckAsync()
    {
        DataManifest remote;
        try { remote = DataManifest.FromJson(await Relay.GetAsync("/data/manifest.json")); }
        catch (InvalidDataException ex) { throw new RelayException("The relay sent a damaged data list. Sensei did not use it.", ex); }
        return remote.Version > (AppData.CurrentManifest?.Version ?? 0) ? remote : null;
    }

    /// <summary>Files that must be downloaded for this manifest (the others are already on this PC).</summary>
    public static IReadOnlyList<string> FilesToDownload(DataManifest remote) =>
        remote.Files.Keys.Where(path => LocalCopy(remote, path) is null).ToList();

    /// <summary>Downloads, checks and saves the new data. Returns the number of downloaded files.</summary>
    public static async Task<int> DownloadAsync(DataManifest remote)
    {
        var staging = AppData.UpdateFolder + ".new";
        if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        Directory.CreateDirectory(staging);

        var downloaded = 0;
        foreach (var path in remote.Files.Keys)
        {
            var text = LocalCopy(remote, path);
            if (text is null)
            {
                text = await Relay.GetAsync("/data/" + path);
                if (!remote.Matches(path, text))
                    throw new RelayException($"A downloaded file did not pass Sensei's check ({path}). Sensei did not use the update.");
                Check(path, text);
                downloaded++;
            }
            var target = Path.Combine(staging, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await File.WriteAllTextAsync(target, text, new UTF8Encoding(false));
        }
        await File.WriteAllTextAsync(Path.Combine(staging, "manifest.json"),
            JsonSerializer.Serialize(new { version = remote.Version, files = remote.Files }), new UTF8Encoding(false));

        // Swap the folders only when everything is checked, so a failed update never leaves half a data set.
        var old = AppData.UpdateFolder + ".old";
        if (Directory.Exists(old)) Directory.Delete(old, recursive: true);
        if (Directory.Exists(AppData.UpdateFolder)) Directory.Move(AppData.UpdateFolder, old);
        Directory.Move(staging, AppData.UpdateFolder);
        if (Directory.Exists(old)) Directory.Delete(old, recursive: true);
        return downloaded;
    }

    /// <summary>A file this PC already has with the right hash (downloaded earlier or built in), or null.</summary>
    private static string? LocalCopy(DataManifest remote, string path)
    {
        try
        {
            var file = Path.Combine(AppData.UpdateFolder, path.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(file) && File.ReadAllText(file) is var saved && remote.Matches(path, saved)) return saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        try
        {
            var builtIn = AppData.ReadBuiltIn("data/" + path);
            return remote.Matches(path, builtIn) ? builtIn : null;
        }
        catch (FileNotFoundException) { return null; }
    }

    private const string DojoPath = "games/templates/setting-dojo.json";

    /// <summary>The file must be valid JSON, and a game file must pass the safe-path check.</summary>
    private static void Check(string path, string text)
    {
        try
        {
            using (JsonDocument.Parse(text)) { }
            // The Setting Dojo lessons live next to the templates, but they are not game data.
            if (path == DojoPath)
                SettingsSensei.Core.Dojo.SettingDojo.FromJson(text);
            else if (path.StartsWith("games/settings/") || path.StartsWith("games/templates/"))
                GameSettingsData.FromJson(text).Config?.Validate();
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            throw new RelayException($"A downloaded file is not valid ({path}). Sensei did not use the update.", ex);
        }
    }
}
