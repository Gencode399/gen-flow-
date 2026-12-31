using System.Text.Json;

namespace GenFlow.Services;

/// <summary>
/// Small local settings store (JSON in %LocalAppData%\GenFlow).
/// The app is unpackaged, so settings live in a plain file — fully offline,
/// nothing is sent anywhere.
/// </summary>
public sealed class AppSettings
{
    public string PortalUrl { get; set; } = "";
    public string PeerId { get; set; } = Guid.NewGuid().ToString("N");
    public string InboxFolder { get; set; } = DefaultInbox();

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GenFlow", "settings.json");

    private static string DefaultInbox() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Downloads", "GenFlow");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { /* corrupted settings must never block startup */ }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* best effort */ }
    }
}
