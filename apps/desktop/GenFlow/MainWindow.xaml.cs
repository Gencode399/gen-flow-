using System.Diagnostics;
using GenFlow.Models;
using GenFlow.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GenFlow;

public sealed partial class MainWindow : Window
{
    private int _step = 1;
    private readonly PortalSettings _settings = new();
    private string? _lastZip;

    private static readonly string[] StepTitles =
    {
        "Portal kimliği", "Görünüm", "Aktarım sınırları", "Alan adı ve dağıtım", "Paketi üret"
    };

    public MainWindow()
    {
        InitializeComponent();
        Title = "Gen Flow — Portal Kurulum Sihirbazı";
        ShowStep(1);
    }

    private void ShowStep(int step)
    {
        _step = Math.Clamp(step, 1, 5);
        Step1.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
        Step3.Visibility = _step == 3 ? Visibility.Visible : Visibility.Collapsed;
        Step4.Visibility = _step == 4 ? Visibility.Visible : Visibility.Collapsed;
        Step5.Visibility = _step == 5 ? Visibility.Visible : Visibility.Collapsed;
        StepIndicator.Text = $"Adım {_step} / 5 — {StepTitles[_step - 1]}";
        WizardProgress.Value = _step;
        BackBtn.IsEnabled = _step > 1;
        NextBtn.Visibility = _step == 5 ? Visibility.Collapsed : Visibility.Visible;
        ErrorText.Visibility = Visibility.Collapsed;
        if (_step == 5) UpdateSummary();
    }

    private bool Collect()
    {
        _settings.DisplayName = DisplayNameBox.Text.Trim();
        _settings.PortalSlug = SlugBox.Text.Trim().ToLowerInvariant();
        _settings.OwnerName = OwnerBox.Text.Trim();
        _settings.Theme = (ThemeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "dark";
        _settings.MaxFileSizeMb = (long)Math.Round(MaxSizeBox.Value);
        _settings.Platform = (PlatformBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "vercel";
        _settings.CustomDomain = DomainBox.Text.Trim();
        var error = _settings.Validate();
        if (error != null)
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            return false;
        }
        return true;
    }

    private void UpdateSummary()
    {
        SummaryText.Text =
            $"Portal: {_settings.DisplayName} ({_settings.PortalSlug})\n" +
            $"Tema: {(_settings.Theme == "light" ? "Açık" : "Koyu")} · Dosya sınırı: {_settings.MaxFileSizeMb} MB\n" +
            $"Hedef: {(_settings.Platform == "netlify" ? "Netlify" : "Vercel")}" +
            (string.IsNullOrWhiteSpace(_settings.CustomDomain) ? "" : $" · Alan adı: {_settings.CustomDomain}") +
            "\nPaket masaüstünüze ZIP olarak kaydedilecek.";
    }

    private void BackBtn_Click(object sender, RoutedEventArgs e) => ShowStep(_step - 1);

    private void NextBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_step == 1 && !Collect()) return;
        if (_step == 3) Collect();
        if (_step == 4 && !Collect()) return;
        ShowStep(_step + 1);
    }

    private async void GenerateBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!Collect()) { ShowStep(1); return; }
        GenerateBtn.IsEnabled = false;
        ResultText.Visibility = Visibility.Visible;
        ResultText.Text = "Paket hazırlanıyor…";
        try
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            _lastZip = Path.Combine(desktop, $"{_settings.PortalSlug}-genflow.zip");
            await PackageBuilder.BuildAsync(_settings, _lastZip);
            ResultText.Text = $"✓ Hazır: {_lastZip}\nŞimdi ZIP'i {( _settings.Platform == "netlify" ? "Netlify Drop" : "Vercel")} üzerine sürükleyin. Ayrıntılar ZIP içindeki DEPLOY.txt dosyasında.";
            OpenFolderBtn.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            ResultText.Text = "Hata: " + ex.Message;
        }
        finally
        {
            GenerateBtn.IsEnabled = true;
        }
    }

    private void OpenFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_lastZip == null) return;
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_lastZip}\"") { UseShellExecute = true });
    }
}
