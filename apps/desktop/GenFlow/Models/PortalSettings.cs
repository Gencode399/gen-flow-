using System.Text.RegularExpressions;

namespace GenFlow.Models;

public sealed class PortalSettings
{
    public string DisplayName { get; set; } = "Gen Flow";
    public string PortalSlug { get; set; } = "benim-portalim";
    public string OwnerName { get; set; } = "";
    public string Theme { get; set; } = "dark";
    public long MaxFileSizeMb { get; set; } = 250;
    public string CustomDomain { get; set; } = "";
    public string Platform { get; set; } = "vercel";
    public string PortalId { get; set; } = Guid.NewGuid().ToString("N")[..16];

    public long MaxBytes => MaxFileSizeMb * 1024L * 1024L;

    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(DisplayName)) return "Portal adı boş olamaz.";
        // Slug rule lives in the Rust core; managed regex is the fallback.
        var slugOk = Services.NativeInterop.ValidateSlug(PortalSlug ?? "")
                     ?? Regex.IsMatch(PortalSlug ?? "", "^[a-z0-9][a-z0-9-]{2,30}$");
        if (!slugOk)
            return "Portal kısa adı 3-31 karakter, küçük harf, rakam ve tire içermelidir.";
        if (MaxFileSizeMb < 1 || MaxFileSizeMb > 10240)
            return "Dosya boyutu 1 MB ile 10 GB arasında olmalıdır.";
        if (!string.IsNullOrWhiteSpace(CustomDomain) &&
            !Regex.IsMatch(CustomDomain, "^[a-z0-9.-]+\\.[a-z]{2,}$", RegexOptions.IgnoreCase))
            return "Özel alan adı geçerli görünmüyor (örn. dosyalar.ornek.com).";
        return null;
    }
}
