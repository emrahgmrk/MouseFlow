using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MouseFlow.Core;
using MouseFlow.Models;

namespace MouseFlow.UI;

public partial class MappingEditorWindow : Window
{
    private sealed record ActionOption(ActionType Type, string Name)
    {
        // ComboBox öğe metni bu değeri gösterir (record varsayılan ToString'i
        // tüm alanları basardığı için geçersiz kılınır).
        public override string ToString() => Name;
    }

    private static readonly ActionOption[] Options =
    {
        new(ActionType.None, "— (atanmadı)"),
        new(ActionType.SendText, "Metin gönder (düz metin yaz)"),
        new(ActionType.SendKeys, "Tuş kombinasyonu gönder"),
        new(ActionType.LaunchApp, "Uygulama / dosya başlat"),
        new(ActionType.ClipboardCopy, "Kopyala (Ctrl+C)"),
        new(ActionType.ClipboardCut, "Kes (Ctrl+X)"),
        new(ActionType.ClipboardPaste, "Yapıştır (Ctrl+V)"),
        new(ActionType.Screenshot, "Ekran görüntüsü (Win+Shift+S)"),
        new(ActionType.MediaPlayPause, "Medya: Oynat/Duraklat"),
        new(ActionType.MediaNext, "Medya: Sonraki parça"),
        new(ActionType.MediaPrevious, "Medya: Önceki parça"),
        new(ActionType.MediaVolumeUp, "Ses: Artır"),
        new(ActionType.MediaVolumeDown, "Ses: Azalt"),
        new(ActionType.MediaMute, "Ses: Sessize al"),
        new(ActionType.VirtualDesktopLeft, "Sanal masaüstü: Sol"),
        new(ActionType.VirtualDesktopRight, "Sanal masaüstü: Sağ"),
    };

    private readonly ButtonMapping _mapping;

    public ButtonMapping Result { get; private set; }

    public MappingEditorWindow(ButtonMapping mapping, int longPressThreshold)
    {
        InitializeComponent();
        _mapping = mapping;
        Result = mapping;

        HeaderText.Text = $"{ButtonMapping.ButtonLabel(mapping.Button)} — Eylem Ata";
        LongHeader.Text = $"UZUN BASMA (≥ {longPressThreshold} ms)";

        ShortAction.ItemsSource = Options;
        LongAction.ItemsSource = Options;

        SelectOption(ShortAction, mapping.ShortPress.Type);
        ShortParamBox.Text = mapping.ShortPress.Parameter;
        SelectOption(LongAction, mapping.LongPress.Type);
        LongParamBox.Text = mapping.LongPress.Parameter;

        UpdateParamRow(ShortAction, ShortParamBox, ShortBrowse);
        UpdateParamRow(LongAction, LongParamBox, LongBrowse);

        SourceInitialized += (_, _) => ThemeManager.ApplyTitleBar(this);
    }

    private static void SelectOption(ComboBox combo, ActionType type)
    {
        foreach (var item in combo.Items)
            if (item is ActionOption opt && opt.Type == type)
            {
                combo.SelectedItem = item;
                return;
            }
        combo.SelectedIndex = 0;
    }

    private static ActionType SelectedType(ComboBox combo) =>
        (combo.SelectedItem as ActionOption)?.Type ?? ActionType.None;

    private void ShortAction_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => UpdateParamRow(ShortAction, ShortParamBox, ShortBrowse);

    private void LongAction_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => UpdateParamRow(LongAction, LongParamBox, LongBrowse);

    private static void UpdateParamRow(ComboBox combo, TextBox param, Button browse)
    {
        var type = SelectedType(combo);
        bool needsParam = type is ActionType.SendKeys or ActionType.LaunchApp or ActionType.SendText;
        param.IsEnabled = needsParam;
        param.Visibility = needsParam ? Visibility.Visible : Visibility.Collapsed;
        browse.Visibility = type == ActionType.LaunchApp ? Visibility.Visible : Visibility.Collapsed;

        if (!needsParam)
            return;
        // İlgili türe uygun ipucu
        param.ToolTip = type switch
        {
            ActionType.SendKeys => "Örn. Ctrl+Shift+T",
            ActionType.SendText => "Örn. 001  (yazılacak düz metin)",
            _ => "Örn. C:\\Windows\\notepad.exe",
        };
    }

    private void ShortBrowse_Click(object sender, RoutedEventArgs e) => Browse(ShortParamBox);
    private void LongBrowse_Click(object sender, RoutedEventArgs e) => Browse(LongParamBox);

    private void Browse(TextBox target)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Başlatılacak uygulama veya dosya",
            Filter = "Programlar (*.exe)|*.exe|Tüm dosyalar (*.*)|*.*",
        };
        if (dlg.ShowDialog(this) == true)
            target.Text = dlg.FileName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var shortAction = BuildAction(ShortAction, ShortParamBox, "Kısa basma");
        if (shortAction == null)
            return;
        var longAction = BuildAction(LongAction, LongParamBox, "Uzun basma");
        if (longAction == null)
            return;

        _mapping.ShortPress = shortAction;
        _mapping.LongPress = longAction;
        Result = _mapping;
        DialogResult = true;
    }

    /// <summary>Geçersizse null döner ve kullanıcıya uyarı gösterir.</summary>
    private MappedAction? BuildAction(ComboBox combo, TextBox param, string label)
    {
        var type = SelectedType(combo);
        var value = param.Text.Trim();

        if (type == ActionType.SendKeys)
        {
            if (string.IsNullOrEmpty(value))
            {
                Warn($"{label}: tuş kombinasyonu boş olamaz.");
                return null;
            }
            if (!ActionExecutor.IsValidGesture(value))
            {
                Warn($"{label}: '{value}' geçerli bir tuş kombinasyonu değil.\n" +
                     "Örnek: Ctrl+Shift+T");
                return null;
            }
        }
        else if (type == ActionType.SendText)
        {
            // Metni AYNEN sakla (baş/son boşluklar kasıtlı olabilir); yalnızca
            // tamamen boş olmadığını doğrula.
            var raw = param.Text;
            if (raw.Length == 0)
            {
                Warn($"{label}: gönderilecek metin boş olamaz.");
                return null;
            }
            return new MappedAction { Type = type, Parameter = raw };
        }
        else if (type == ActionType.LaunchApp)
        {
            if (string.IsNullOrEmpty(value))
            {
                Warn($"{label}: başlatılacak uygulama/dosya yolu boş olamaz.");
                return null;
            }
        }
        else
        {
            value = string.Empty; // parametresiz eylemler
        }

        return new MappedAction { Type = type, Parameter = value };
    }

    private void Warn(string message) =>
        MessageBox.Show(this, message, "MouseFlow", MessageBoxButton.OK, MessageBoxImage.Warning);

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
