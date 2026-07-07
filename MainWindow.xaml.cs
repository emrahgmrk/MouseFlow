using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MouseFlow.Models;
using MouseFlow.UI;

namespace MouseFlow;

public partial class MainWindow : Window
{
    private static readonly MouseButtonKind[] ButtonOrder =
    {
        MouseButtonKind.Left, MouseButtonKind.Right, MouseButtonKind.Middle,
        MouseButtonKind.XButton1, MouseButtonKind.XButton2,
    };

    private static readonly Dictionary<MouseButtonKind, string> Glyphs = new()
    {
        [MouseButtonKind.Left] = "L",
        [MouseButtonKind.Right] = "R",
        [MouseButtonKind.Middle] = "M",
        [MouseButtonKind.XButton1] = "4",
        [MouseButtonKind.XButton2] = "5",
    };

    private readonly ObservableCollection<Profile> _profiles;
    private Profile? _selected;
    private bool _loading;
    private readonly Action<string, string> _activeHandler;

    public MainWindow()
    {
        InitializeComponent();

        _profiles = new ObservableCollection<Profile>(App.Config.Profiles);
        ProfileListBox.ItemsSource = _profiles;

        _loading = true;
        EnableToggle.IsChecked = App.Config.Enabled;
        _loading = false;

        // Aktif profil göstergesini motordan güncelle (thread → dispatcher).
        _activeHandler = OnActiveProfileChanged;
        App.Engine.ActiveProfileChanged += _activeHandler;
        ActiveProfileText.Text = App.Engine.ActiveProfileName;

        if (_profiles.Count > 0)
            ProfileListBox.SelectedIndex = 0;

        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this);
    }

    private void OnActiveProfileChanged(string process, string profileName)
    {
        // ÖNEMLİ: Bu, giriş iş parçacığından çağrılır. Senkron Dispatcher.Invoke
        // kullanılırsa, kapanışta UI thread motoru Join ederken giriş thread'i
        // UI thread'ini beklediği için kilitlenir (deadlock). Ayrıca senkron
        // çağrı, giriş thread'inin mesaj döngüsünü bloklayıp fare kancasını
        // LowLevelHooksTimeout'a takabilir. Bu yüzden async BeginInvoke kullanılır.
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            return;
        dispatcher.BeginInvoke(() =>
        {
            try
            {
                ActiveProfileText.Text = string.IsNullOrEmpty(process)
                    ? profileName
                    : $"{profileName}  ·  {process}";
            }
            catch
            {
                // kapanış yarışı — yut
            }
        });
    }

    // ------------------------------------------------------- profil seçimi
    private void ProfileListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = ProfileListBox.SelectedItem as Profile;
        LoadSelectedProfile();
    }

    private void LoadSelectedProfile()
    {
        _loading = true;
        if (_selected == null)
        {
            ProfileNameBox.Text = "";
            TargetProcessBox.Text = "";
            ButtonCards.ItemsSource = null;
            _loading = false;
            return;
        }

        ProfileNameBox.Text = _selected.Name;
        TargetProcessBox.Text = _selected.TargetProcess;
        BuildRows();
        _loading = false;
    }

    private void BuildRows()
    {
        var rows = new List<ButtonRowVm>();
        if (_selected != null)
        {
            foreach (var button in ButtonOrder)
            {
                var mapping = _selected.FindMapping(button);
                rows.Add(new ButtonRowVm
                {
                    Button = button,
                    ButtonLabel = ButtonMapping.ButtonLabel(button),
                    Glyph = Glyphs[button],
                    ShortText = mapping?.ShortPress.Describe() ?? "— (atanmadı)",
                    LongText = mapping?.LongPress.Describe() ?? "— (atanmadı)",
                });
            }
        }
        ButtonCards.ItemsSource = rows;
    }

    // ------------------------------------------------------- düzenlemeler
    private void ProfileName_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_loading || _selected == null)
            return;
        var name = ProfileNameBox.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            ProfileNameBox.Text = _selected.Name;
            return;
        }
        if (name == _selected.Name)
            return;
        _selected.Name = name;
        ProfileListBox.Items.Refresh();
        PersistAll();
    }

    private void TargetProcess_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_loading || _selected == null)
            return;
        var target = TargetProcessBox.Text.Trim();
        if (target == _selected.TargetProcess)
            return;
        _selected.TargetProcess = target;
        ProfileListBox.Items.Refresh();
        PersistAll();
    }

    private void EnableToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;
        App.Config.Enabled = EnableToggle.IsChecked == true;
        App.Engine.SetEnabled(App.Config.Enabled);
        App.Settings.Save(App.Config);
        (Application.Current as App)?.RefreshTrayToggle();
    }

    private void EditMapping_Click(object sender, RoutedEventArgs e)
    {
        if (_selected == null || sender is not FrameworkElement fe
            || fe.DataContext is not ButtonRowVm vm)
            return;

        var mapping = _selected.FindMapping(vm.Button);
        var working = mapping?.Clone() ?? new ButtonMapping { Button = vm.Button };

        var editor = new MappingEditorWindow(working, App.Config.LongPressThresholdMs)
        {
            Owner = this,
        };
        if (editor.ShowDialog() != true)
            return;

        var edited = editor.Result;
        // Profildeki haritayı güncelle veya (tümüyle boşsa) kaldır.
        _selected.Mappings.RemoveAll(m => m.Button == vm.Button);
        if (edited.HasAnyAction)
            _selected.Mappings.Add(edited);

        BuildRows();
        PersistAll();
    }

    // --------------------------------------------------------- profil CRUD
    private void NewProfile_Click(object sender, RoutedEventArgs e)
    {
        var profile = new Profile
        {
            Name = "Yeni Profil",
            TargetProcess = "uygulama",
            Mappings = new List<ButtonMapping>(),
        };
        _profiles.Add(profile);
        PersistAll();
        ProfileListBox.SelectedItem = profile;
        ProfileNameBox.Focus();
        ProfileNameBox.SelectAll();
    }

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_selected == null)
            return;
        if (_profiles.Count <= 1)
        {
            MessageBox.Show(this, "En az bir profil kalmalı.", "MouseFlow",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = MessageBox.Show(this, $"'{_selected.Name}' profili silinsin mi?",
            "MouseFlow", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes)
            return;

        _profiles.Remove(_selected);
        PersistAll();
        ProfileListBox.SelectedIndex = 0;
    }

    // ------------------------------------------------------------ alt menü
    private void Settings_Click(object sender, RoutedEventArgs e) => OpenSettings();

    public void OpenSettings()
    {
        var dlg = new SettingsWindow { Owner = this };
        dlg.ShowDialog();
        // Ayarlar penceresi temayı/eşiği anında uygular; listeyi tazele.
        ProfileListBox.Items.Refresh();
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new AboutWindow { Owner = this };
        dlg.ShowDialog();
    }

    // ------------------------------------------------------ içe / dışa aktar
    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Ayarları Dışa Aktar",
            FileName = "mouseflow-ayarlar.json",
            Filter = "JSON Dosyası (*.json)|*.json",
        };
        if (dlg.ShowDialog(this) != true)
            return;
        try
        {
            App.Config.Profiles = _profiles.ToList(); // güncel listeyi yansıt
            App.Settings.Export(dlg.FileName, App.Config);
            MessageBox.Show(this, $"Ayarlar dışa aktarıldı:\n{dlg.FileName}",
                "MouseFlow", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Dışa aktarma başarısız: {ex.Message}",
                "MouseFlow", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Ayarları İçe Aktar",
            Filter = "JSON Dosyası (*.json)|*.json",
        };
        if (dlg.ShowDialog(this) != true)
            return;

        // Evet = Birleştir, Hayır = Tümünü Değiştir, İptal = Vazgeç
        var secim = MessageBox.Show(this,
            "İçe aktarma nasıl yapılsın?\n\n"
            + "• Evet: BİRLEŞTİR — mevcut profiller korunur, aynı uygulamaya ait "
            + "profiller güncellenir.\n"
            + "• Hayır: TÜMÜNÜ DEĞİŞTİR — mevcut tüm profiller silinip dosyadakiler alınır.\n"
            + "• İptal: Vazgeç.",
            "MouseFlow — İçe Aktar", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (secim == MessageBoxResult.Cancel)
            return;

        bool replace = secim == MessageBoxResult.No;
        try
        {
            var (added, updated) = App.Settings.ImportProfiles(dlg.FileName, App.Config, replace);

            // Çalışma listesini yeniden kur.
            _profiles.Clear();
            foreach (var p in App.Config.Profiles)
                _profiles.Add(p);

            App.PersistAndApply();
            if (_profiles.Count > 0)
                ProfileListBox.SelectedIndex = 0;

            MessageBox.Show(this,
                $"İçe aktarma tamamlandı: {added} eklendi, {updated} güncellendi.",
                "MouseFlow", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"İçe aktarma başarısız: {ex.Message}",
                "MouseFlow", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ---------------------------------------------------- dış çağrı yardımı
    public void RefreshEnabledState()
    {
        _loading = true;
        EnableToggle.IsChecked = App.Config.Enabled;
        _loading = false;
    }

    /// <summary>Motor olayından ayrıl (çıkış yollarında çağrılır).</summary>
    public void DetachFromEngine()
    {
        App.Engine.ActiveProfileChanged -= _activeHandler;
    }

    private void PersistAll()
    {
        App.Config.Profiles = _profiles.ToList();
        App.PersistAndApply();
    }

    // ------------------------------------------------------- pencere kapanışı
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (App.Config.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            Hide();
        }
        else
        {
            App.Engine.ActiveProfileChanged -= _activeHandler;
            (Application.Current as App)?.ExitApplication();
        }
        base.OnClosing(e);
    }
}
