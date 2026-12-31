using System.Diagnostics;
using GenFlow.Models;
using GenFlow.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GenFlow;

public sealed partial class MainWindow : Window
{
    private int _step = 1;
    private bool _syncingNav;
    private readonly PortalSettings _settings = new();
    private string? _lastZip;

    public MainWindow()
    {
        InitializeComponent();
        Title = "Gen Flow — Portal Kurulum Sihirbazı";

        // Custom title bar (WinUI 3): content extends into the caption area.
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        try { AppWindow.SetIcon("Assets/GenFlow.ico"); } catch { /* icon is decorative */ }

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
        BackBtn.IsEnabled = _step > 1;
        NextBtn.Visibility = _step == 5 ? Visibility.Collapsed : Visibility.Visible;
        ErrorBar.IsOpen = false;
        if (_step == 5) UpdateSummary();

        _syncingNav = true;
        Nav.SelectedItem = Nav.MenuItems[_step - 1];
        _syncingNav = false;
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_syncingNav) return;
        if (args.SelectedItemContainer?.Tag is not string tag || !int.TryParse(tag, out var target)) return;
        if (target == _step) return;
        // Leaving the identity step with invalid values would produce a broken
        // package, so validate before any jump.
        if (!Collect())
        {
            ShowStep(_step);
            return;
        }
        ShowStep(target);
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
            ErrorBar.Message = error;
            ErrorBar.IsOpen = true;
            return false;
        }
        ErrorBar.IsOpen = false;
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
        if (!Collect()) return;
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
            ResultText.Text = $"Hazır: {_lastZip}\nŞimdi ZIP'i {(_settings.Platform == "netlify" ? "Netlify Drop" : "Vercel")} üzerine sürükleyin. Ayrıntılar ZIP içindeki DEPLOY.txt dosyasında.";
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
