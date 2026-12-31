using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GenFlow.Models;

namespace GenFlow.Services;

/// <summary>
/// Builds a ready-to-deploy Vercel/Netlify package from the embedded portal template.
/// Everything runs locally; no data leaves the machine.
/// </summary>
public static class PackageBuilder
{
    public static async Task<string> BuildAsync(PortalSettings s, string outputZip)
    {
        var templateDir = Path.Combine(AppContext.BaseDirectory, "PortalTemplate");
        if (!Directory.Exists(templateDir))
            throw new DirectoryNotFoundException($"Portal şablonu bulunamadı: {templateDir}");

        var staging = Path.Combine(Path.GetTempPath(), "genflow-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(staging);
        try
        {
            CopyAll(templateDir, staging);

            var config = new
            {
                maxBytes = s.MaxBytes,
                theme = s.Theme,
                peerId = s.PortalId,
                owner = s.OwnerName,
                portal = s.PortalSlug,
                generatedAt = DateTimeOffset.UtcNow.ToString("o")
            };
            var configJson = JsonSerializer.Serialize(config);

            var indexPath = Path.Combine(staging, "public", "index.html");
            var html = await File.ReadAllTextAsync(indexPath);
            html = html
                .Replace("__GENFLOW_TITLE__", Escape(s.DisplayName))
                .Replace("__GENFLOW_OWNER__", Escape(string.IsNullOrWhiteSpace(s.OwnerName) ? s.PortalSlug : s.OwnerName))
                .Replace("__GENFLOW_MAXSIZE__", FormatSize(s.MaxBytes))
                .Replace("__GENFLOW_CONFIG__", configJson);
            await File.WriteAllTextAsync(indexPath, html);

            // Integrity stamp of the generated portal, computed by the C++
            // native layer when present (managed CRC-32 fallback otherwise).
            var (crc, engine) = NativeInterop.Crc32File(indexPath);

            await File.WriteAllTextAsync(Path.Combine(staging, "genflow.json"),
                JsonSerializer.Serialize(new
                {
                    app = "Gen Flow",
                    version = "1.0.0",
                    portal = s.PortalSlug,
                    displayName = s.DisplayName,
                    customDomain = s.CustomDomain,
                    platform = s.Platform,
                    maxBytes = s.MaxBytes,
                    fingerprint = $"crc32:{crc:x8}",
                    fingerprintEngine = engine,
                    note = "Dosyalar sunucuda saklanmaz; aktarım WebRTC ile tarayıcıdan tarayıcıya yapılır."
                }, new JsonSerializerOptions { WriteIndented = true }));

            await File.WriteAllTextAsync(Path.Combine(staging, "DEPLOY.txt"), DeployGuide(s));

            if (File.Exists(outputZip)) File.Delete(outputZip);
            ZipFile.CreateFromDirectory(staging, outputZip, CompressionLevel.Optimal, includeBaseDirectory: false);
            return outputZip;
        }
        finally
        {
            try { Directory.Delete(staging, recursive: true); } catch { /* temp cleanup best-effort */ }
        }
    }

    private static void CopyAll(string src, string dst)
    {
        foreach (var dir in Directory.GetDirectories(src, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(src, dst));
        foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            File.Copy(file, file.Replace(src, dst), overwrite: true);
    }

    private static string Escape(string v) =>
        v.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    private static string FormatSize(long bytes) =>
        bytes >= 1024L * 1024 * 1024 ? $"{bytes / (1024.0 * 1024 * 1024):0.#} GB" : $"{bytes / (1024.0 * 1024):0.#} MB";

    private static string DeployGuide(PortalSettings s) => $"""
        GEN FLOW — DAĞITIM REHBERİ
        ==========================
        Portal: {s.DisplayName} ({s.PortalSlug})
        Hedef: {(s.Platform == "netlify" ? "Netlify" : "Vercel")}
        {(string.IsNullOrWhiteSpace(s.CustomDomain) ? "" : $"Özel alan adı: {s.CustomDomain}")}

        VERCEL
        1. Bu ZIP'i bir klasöre çıkarın.
        2. Terminalde klasörde:  npm i -g vercel && vercel --prod
           veya vercel.com/new adresinden klasörü sürükleyip bırakın.

        NETLIFY
        1. app.netlify.com/drop adresine bu ZIP'i doğrudan sürükleyin.
           Fonksiyonlar netlify.toml ile otomatik tanınır.

        ÖZEL ALAN ADI
        - Vercel: Project → Settings → Domains → alan adınızı ekleyin, verilen CNAME'i DNS'e girin.
        - Netlify: Site settings → Domain management → Custom domain ekleyin, CNAME'i DNS'e girin.

        NASIL ÇALIŞIR?
        - Dosyalar sunucuya YÜKLENMEZ. Tarayıcılar WebRTC ile birbirine doğrudan bağlanır.
        - /api/signal yalnızca bağlantı kurulum mesajlarını (SDP/ICE) taşır; dosya geçmez.
        - Oda kayıtları 7 gün sonra otomatik silinir. Gönderen ve alıcı aynı anda çevrimiçi olmalıdır.
        """;
}
