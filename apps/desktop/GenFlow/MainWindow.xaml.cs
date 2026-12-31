using System.Diagnostics;
using GenFlow.Models;
using GenFlow.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace GenFlow;

public sealed partial class MainWindow : Window
{
    private int _step = 1;
    private bool _syncingNav;
    private readonly PortalSettings _settings = new();
    private readonly AppSettings _appSettings = AppSettings.Load();
    private string? _lastZip;
    private bool _downloadHookAttached;
    private bool _autoStarted;

    public MainWindow()
    {
        InitializeComponent();
        Title = "Gen Flow — Portal Kurulum Sihirbazı";

        // Custom title bar (WinUI 3): content extends into the caption area.
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        try { AppWindow.SetIcon("Assets/GenFlow.ico"); } catch { /* icon is decorative */ }

        PortalUrlBox.Text = _appSettings.PortalUrl;
        InboxFolderBox.Text = _appSettings.InboxFolder;
        SetupPortalUrlBox.Text = _appSettings.PortalUrl;

        ShowStep(1);

        // Launched from the "Gen Flow Alım" desktop shortcut:
        // open the receiver and connect to the saved site right away.
        var argv = Environment.GetCommandLineArgs();
        if (argv.Contains("--receive"))
        {
            var portalArg = GetArgValue(argv, "--portal");
            if (!string.IsNullOrWhiteSpace(portalArg))
            {
                _appSettings.PortalUrl = portalArg;
                _appSettings.Save();
                PortalUrlBox.Text = portalArg;
                SetupPortalUrlBox.Text = portalArg;
            }
            ShowReceive();
            Activated += async (_, _) =>
            {
                if (_autoStarted) return;
                _autoStarted = true;
                await StartReceiveAsync();
            };
        }
    }

    private void ShowStep(int step)
    {
        _step = Math.Clamp(step, 1, 6);
        Step1.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
        Step3.Visibility = _step == 3 ? Visibility.Visible : Visibility.Collapsed;
        Step4.Visibility = _step == 4 ? Visibility.Visible : Visibility.Collapsed;
        Step5.Visibility = _step == 5 ? Visibility.Visible : Visibility.Collapsed;
        Step6.Visibility = _step == 6 ? Visibility.Visible : Visibility.Collapsed;
        ReceivePanel.Visibility = Visibility.Collapsed;
        WizardScroll.Visibility = Visibility.Visible;
        BackBtn.IsEnabled = _step > 1;
        BackBtn.Visibility = Visibility.Visible;
        NextBtn.Visibility = _step == 6 ? Visibility.Collapsed : Visibility.Visible;
        ErrorBar.IsOpen = false;
        if (_step == 5) UpdateSummary();
        if (_step == 6) SetupPortalUrlBox.Text = _appSettings.PortalUrl;

        _syncingNav = true;
        Nav.SelectedItem = Nav.MenuItems[_step - 1];
        _syncingNav = false;
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_syncingNav) return;
        if (args.SelectedItemContainer?.Tag is string dest && dest == "receive")
        {
            ShowReceive();
            return;
        }
        if (args.SelectedItemContainer?.Tag is not string tag || !int.TryParse(tag, out var target)) return;
        if (target == _step) return;
        // Leaving the identity step with invalid values would produce a broken
        // package, so validate before a jump — except to the receive step,
        // which only needs the site link.
        if (target != 6 && !Collect())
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

    // ---- Direct receive over the internet -------------------------------
    // The deployed portal's inbox runs inside WebView2 (full WebRTC support).
    // When the peer-to-peer transfer finishes, the portal triggers a browser
    // download; we redirect it into the user's inbox folder and fingerprint
    // the file with the C++ native layer. Bytes never touch any server.

    private void ShowReceive()
    {
        Step1.Visibility = Step2.Visibility = Step3.Visibility =
            Step4.Visibility = Step5.Visibility = Visibility.Collapsed;
        WizardScroll.Visibility = Visibility.Collapsed;
        ReceivePanel.Visibility = Visibility.Visible;
        BackBtn.Visibility = Visibility.Visible;
        BackBtn.IsEnabled = true;
        NextBtn.Visibility = Visibility.Collapsed;
    }

    private async void PickFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FolderPicker();
            picker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
            var folder = await picker.PickSingleFolderAsync();
            if (folder != null) InboxFolderBox.Text = folder.Path;
        }
        catch (Exception ex)
        {
            ReceiveBar.Severity = InfoBarSeverity.Error;
            ReceiveBar.Message = "Klasör seçilemedi: " + ex.Message;
            ReceiveBar.IsOpen = true;
        }
    }

    private async void StartReceiveBtn_Click(object sender, RoutedEventArgs e) => await StartReceiveAsync();

    private async Task StartReceiveAsync()
    {
        var url = PortalUrlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            ReceiveBar.Severity = InfoBarSeverity.Error;
            ReceiveBar.Message = "Geçerli bir portal adresi girin (https://...). Önce sihirbazla paketi üretip Vercel/Netlify'a yükleyin.";
            ReceiveBar.IsOpen = true;
            return;
        }

        _appSettings.PortalUrl = url;
        _appSettings.InboxFolder = string.IsNullOrWhiteSpace(InboxFolderBox.Text)
            ? _appSettings.InboxFolder : InboxFolderBox.Text.Trim();
        _appSettings.Save();
        Directory.CreateDirectory(_appSettings.InboxFolder);

        StartReceiveBtn.IsEnabled = false;
        ReceiveLog.Text = "Portal açılıyor...";
        try
        {
            await ReceiverWeb.EnsureCoreWebView2Async();
            if (!_downloadHookAttached)
            {
                ReceiverWeb.CoreWebView2.DownloadStarting += Core_DownloadStarting;
                _downloadHookAttached = true;
            }
            var separator = url.Contains('?') ? "&" : "?";
            ReceiverWeb.Source = new Uri(url.TrimEnd('/') + separator + "mode=inbox");
            ReceiveBar.Severity = InfoBarSeverity.Success;
            ReceiveBar.Message = $"Alım açık: {uri.Host} -> {_appSettings.InboxFolder}";
            ReceiveBar.IsOpen = true;
            ReceiveLog.Text = "Gelen Kutusu açık. Gönderen kod ürettiğinde dosyalar otomatik buraya iner.";
        }
        catch (Exception ex)
        {
            ReceiveBar.Severity = InfoBarSeverity.Error;
            ReceiveBar.Message = "WebView2 başlatılamadı: " + ex.Message;
            ReceiveBar.IsOpen = true;
        }
        finally
        {
            StartReceiveBtn.IsEnabled = true;
        }
    }

    private void Core_DownloadStarting(CoreWebView2 sender, CoreWebView2DownloadStartingEventArgs args)
    {
        var op = args.DownloadOperation;
        var folder = _appSettings.InboxFolder;
        Directory.CreateDirectory(folder);

        var name = Path.GetFileName(op.ResultFilePath);
        if (string.IsNullOrWhiteSpace(name))
            name = "genflow-dosya";
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');

        var target = Path.Combine(folder, name);
        var i = 1;
        while (File.Exists(target))
            target = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(name)} ({i++}){Path.GetExtension(name)}");

        args.ResultFilePath = target;
        args.Handled = true; // no browser save dialog; straight into the inbox folder

        op.StateChanged += (_, _) =>
        {
            if (op.State != CoreWebView2DownloadState.Completed) return;
            DispatcherQueue.TryEnqueue(() =>
            {
                var (crc, engine) = NativeInterop.Crc32File(target);
                ReceiveLog.Text = $"İndirildi: {Path.GetFileName(target)}" +
                    $" ({op.TotalBytesToReceive} bayt, CRC-32 {crc:x8}, {engine})";
            });
        };
    }

    private void OpenInboxFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        var folder = string.IsNullOrWhiteSpace(InboxFolderBox.Text) ? _appSettings.InboxFolder : InboxFolderBox.Text.Trim();
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true });
    }

    // ---- Setup step 6: link -> shortcut -> direct connection -------------

    private static string? GetArgValue(string[] argv, string name)
    {
        for (var i = 0; i < argv.Length - 1; i++)
            if (argv[i] == name) return argv[i + 1];
        return null;
    }

    private async void ConnectBtn_Click(object sender, RoutedEventArgs e)
    {
        var url = SetupPortalUrlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            SetupReceiveBar.Severity = InfoBarSeverity.Error;
            SetupReceiveBar.Message = "Geçerli bir site linki girin (https://...). Önce 5. adımda paketi üretip Vercel/Netlify'a yükleyin.";
            SetupReceiveBar.IsOpen = true;
            return;
        }

        _appSettings.PortalUrl = url;
        _appSettings.Save();
        PortalUrlBox.Text = url;

        if (ShortcutCheck.IsChecked == true)
        {
            try
            {
                CreateDesktopShortcut(url);
                SetupReceiveBar.Severity = InfoBarSeverity.Success;
                SetupReceiveBar.Message = "Masaüstü kısayolu eklendi: 'Gen Flow Alım'. Şimdi siteye bağlanılıyor...";
            }
            catch (Exception ex)
            {
                SetupReceiveBar.Severity = InfoBarSeverity.Warning;
                SetupReceiveBar.Message = "Kısayol eklenemedi (" + ex.Message + "). Bağlantı yine de açılıyor.";
            }
            SetupReceiveBar.IsOpen = true;
        }

        ShowReceive();
        await StartReceiveAsync();
    }

    /// <summary>
    /// Creates "Gen Flow Alım.lnk" on the desktop. The shortcut launches
    /// GenFlow.exe with --receive --portal so receiving starts immediately.
    /// </summary>
    private static void CreateDesktopShortcut(string portalUrl)
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var linkPath = Path.Combine(desktop, "Gen Flow Alım.lnk");
        var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "GenFlow.exe");

        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("WScript.Shell kullanılamıyor");
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(linkPath);
        shortcut.TargetPath = exe;
        shortcut.Arguments = "--receive --portal \"" + portalUrl + "\"";
        shortcut.WorkingDirectory = AppContext.BaseDirectory;
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "GenFlow.ico");
        if (File.Exists(icon)) shortcut.IconLocation = icon;
        shortcut.Description = "Gen Flow — internetten doğrudan dosya al";
        shortcut.Save();
    }
}
