using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Hardcodet.Wpf.TaskbarNotification;
using MouseFlow.Core;
using MouseFlow.Models;
using MouseFlow.Services;
using MouseFlow.UI;

namespace MouseFlow;

public partial class App : Application
{
    private const string MutexName = "MouseFlow_SingleInstance_Mutex_V9Soft";
    private Mutex? _mutex;
    private bool _ownsMutex;

    private TaskbarIcon? _tray;
    private MenuItem? _toggleItem;

    public static SettingsService Settings { get; private set; } = null!;
    public static AppConfig Config { get; private set; } = null!;
    public static InputEngine Engine { get; private set; } = null!;

    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Kurulum doğrulama modu: GUI açmadan testleri çalıştır ve çık.
        if (e.Args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
        {
            int code = Core.SelfTest.Run();
            Environment.Exit(code);
            return;
        }

        // Tek örnek koruması — ikinci kopya kanca çakışması yaratmasın.
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool isNew);
        _ownsMutex = isNew;
        if (!isNew)
        {
            MessageBox.Show("MouseFlow zaten çalışıyor.\nSistem tepsisindeki simgeyi kullanabilirsiniz.",
                "MouseFlow", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Ana pencere gizli kalabilsin diye yalnızca açıkça kapatınca çık.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        Settings = new SettingsService();
        bool firstRun = !Settings.ConfigExists;
        Config = Settings.Load();

        ThemeManager.Apply(Config.Theme);

        // Kayıt defteri otomatik başlatma durumunu yapılandırmayla eşitle.
        SyncAutostart();

        Engine = new InputEngine();
        Engine.Start(Config);

        CreateTray();

        // Elle başlatmada pencereyi göster; "--tray" ile (otomatik başlatma)
        // gizli başla. İlk çalıştırmada her durumda göster.
        bool startHidden = e.Args.Any(a =>
            string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
        if (firstRun || !startHidden)
            ShowMainWindow();
    }

    public void ShowMainWindow()
    {
        if (_mainWindow == null)
        {
            _mainWindow = new MainWindow();
            _mainWindow.Closed += (_, _) => _mainWindow = null;
        }
        _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    public void OpenSettings()
    {
        ShowMainWindow();
        _mainWindow?.OpenSettings();
    }

    /// <summary>Yapılandırma değiştiğinde: kaydet + motoru güncelle + tepsi.</summary>
    public static void PersistAndApply()
    {
        Settings.Save(Config);
        Engine.ApplyConfig(Config);
        (Current as App)?.RefreshTrayToggle();
    }

    private void SyncAutostart()
    {
        // Config kaynak doğrudur; kayıt defterini ona göre ayarla.
        bool regEnabled = AutostartService.IsEnabled();
        if (regEnabled != Config.StartWithWindows)
            AutostartService.SetEnabled(Config.StartWithWindows);
    }

    // ------------------------------------------------------------ tepsi
    private void CreateTray()
    {
        _tray = new TaskbarIcon
        {
            IconSource = new BitmapImage(new Uri("pack://application:,,,/Assets/app.ico")),
            ToolTipText = "MouseFlow — fare eylemleri etkin",
            Visibility = Visibility.Visible,
        };
        _tray.TrayMouseDoubleClick += (_, _) => ShowMainWindow();

        var menu = new ContextMenu();

        var openItem = new MenuItem { Header = "Aç" };
        openItem.Click += (_, _) => ShowMainWindow();
        menu.Items.Add(openItem);

        var settingsItem = new MenuItem { Header = "Ayarlar" };
        settingsItem.Click += (_, _) => OpenSettings();
        menu.Items.Add(settingsItem);

        _toggleItem = new MenuItem { Header = Config.Enabled ? "Duraklat" : "Devam Et" };
        _toggleItem.Click += (_, _) => ToggleEnabled();
        menu.Items.Add(_toggleItem);

        menu.Items.Add(new Separator());

        var exitItem = new MenuItem { Header = "Çıkış" };
        exitItem.Click += (_, _) => ExitApplication();
        menu.Items.Add(exitItem);

        _tray.ContextMenu = menu;
    }

    private void ToggleEnabled()
    {
        Config.Enabled = !Config.Enabled;
        Engine.SetEnabled(Config.Enabled);
        Settings.Save(Config);
        RefreshTrayToggle();
        _mainWindow?.RefreshEnabledState();
    }

    public void RefreshTrayToggle()
    {
        if (_toggleItem != null)
            _toggleItem.Header = Config.Enabled ? "Duraklat" : "Devam Et";
        if (_tray != null)
            _tray.ToolTipText = Config.Enabled
                ? "MouseFlow — fare eylemleri etkin"
                : "MouseFlow — duraklatıldı";
    }

    public void ExitApplication()
    {
        try
        {
            // Motoru durdurmadan ÖNCE pencere aboneliğini çöz: giriş thread'i
            // kapanırken UI'a olay göndermeye çalışmasın.
            _mainWindow?.DetachFromEngine();
            Engine?.Stop();
            _tray?.Dispose();
        }
        finally
        {
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            Engine?.Stop();
            _tray?.Dispose();
            // ReleaseMutex yalnızca mutex'e gerçekten sahipsek çağrılmalı;
            // ikinci örnek sahiplik almadığı için çağırırsa istisna atar.
            if (_ownsMutex)
                _mutex?.ReleaseMutex();
            _mutex?.Dispose();
        }
        catch
        {
            // kapanışta hata yut
        }
        base.OnExit(e);
    }
}
