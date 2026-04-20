using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ScreenInk.Models;
using ScreenInk.Services;
using MessageBox = System.Windows.MessageBox;
using MessageBoxResult = System.Windows.MessageBoxResult;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using WinForms = System.Windows.Forms;

namespace ScreenInk
{
    public partial class SettingsWindow : Window
    {
        private enum ColorTarget { Pen, Highlighter, ShapeOutline, ShapeFill, Text }

        private readonly SettingsService _settingsService;
        private readonly App? _app;
        private readonly Dictionary<string, Key> _pendingToolKeys = new();
        private Button? _capturingGlobalBtn;
        private Button? _capturingToolBtn;
        private uint _pendingMainMod;
        private uint _pendingMainKey;
        private uint _pendingSetMod;
        private uint _pendingSetKey;
        private uint _pendingFreezeMod;
        private uint _pendingFreezeKey;
        private Color _pendingPenColor;
        private Color _pendingHighlighterColor;
        private Color _pendingShapeColor;
        private Color _pendingFillColor;
        private Color _pendingTextColor;
        private Color _pickerColor;
        private ColorTarget? _activeColorTarget;
        private bool _updatingPickerControls;

        public SettingsWindow(SettingsService settingsService, App? app = null)
        {
            InitializeComponent();
            _settingsService = settingsService;
            _app = app;
            LoadSettings();
            PreviewKeyDown += Window_PreviewKeyDown;
        }

        private static Color ParseColor(string value, Color fallback)
        {
            try { return (Color)ColorConverter.ConvertFromString(value); }
            catch { return fallback; }
        }

        private void LoadSettings()
        {
            var s = _settingsService.CurrentSettings;
            ChkShowHud.IsChecked = s.ShowHud;
            ChkDefaultKeep.IsChecked = s.DefaultKeepMode;
            ChkFadeOut.IsChecked = s.EnableFadeOut;
            SelectComboByTag(CmbFadeSeconds, s.FadeOutSeconds.ToString());
            SelectComboByTag(CmbTheme, s.Theme);
            SelectComboByTag(CmbHudTheme, s.ToolUiTheme);
            SelectComboByTag(CmbShapeFillMode, s.ShapeFillMode.ToString());

            _pendingPenColor = ParseColor(s.PenColorHex, Colors.Red);
            _pendingHighlighterColor = ParseColor(s.HighlighterColorHex, Color.FromArgb(128, 255, 255, 0));
            _pendingShapeColor = ParseColor(s.ShapeColorHex, Colors.DodgerBlue);
            _pendingFillColor = ParseColor(s.ShapeFillColorHex, Color.FromArgb(64, 0, 191, 255));
            _pendingTextColor = ParseColor(s.TextColorHex, Colors.White);
            RefreshColorButtons();
            CloseColorPicker();

            SldPenThickness.Value = s.PenThickness;
            SldHighlighterThickness.Value = s.HighlighterThickness;
            SldShapeThickness.Value = s.ShapeThickness;
            SldTextSize.Value = s.TextFontSize;
            ChkTextBold.IsChecked = s.TextBold;
            SldSpotlightRadius.Value = s.SpotlightRadius;
            SldSpotlightOpacity.Value = s.SpotlightOpacity;
            SldHudScale.Value = Math.Clamp(s.ToolUiScale, 0.8, 2.0);

            _pendingMainMod = s.MainHotkeyModifiers;
            _pendingMainKey = s.MainHotkeyKey;
            _pendingSetMod = s.SettingsHotkeyModifiers;
            _pendingSetKey = s.SettingsHotkeyKey;
            _pendingFreezeMod = s.FreezeHotkeyModifiers;
            _pendingFreezeKey = s.FreezeHotkeyKey;
            RefreshGlobalLabels();

            _pendingToolKeys["Selection"] = s.KeySelection;
            _pendingToolKeys["Pen"] = s.KeyPen;
            _pendingToolKeys["Hi"] = s.KeyHighlighter;
            _pendingToolKeys["Text"] = s.KeyText;
            _pendingToolKeys["Arrow"] = s.KeyArrow;
            _pendingToolKeys["Rect"] = s.KeyRectangle;
            _pendingToolKeys["Circle"] = s.KeyCircle;
            _pendingToolKeys["Line"] = s.KeyLine;
            _pendingToolKeys["Erase"] = s.KeyEraser;
            _pendingToolKeys["Spot"] = s.KeySpotlight;
            _pendingToolKeys["Keep"] = s.KeyKeepToggle;
            _pendingToolKeys["Paste"] = s.KeyPaste;
            _pendingToolKeys["Hud"] = s.KeyHudToggle;
            _pendingToolKeys["ZoomSnapshot"] = s.KeyZoomSnapshot;
            _pendingToolKeys["ZoomLive"] = s.KeyZoomLive;
            RefreshToolLabels();
        }

        private static void SelectComboByTag(ComboBox comboBox, string tag)
        {
            foreach (ComboBoxItem item in comboBox.Items)
                if ((string)item.Tag == tag) { comboBox.SelectedItem = item; return; }
            if (comboBox.Items.Count > 0) comboBox.SelectedIndex = 0;
        }

        private void RefreshColorButtons()
        {
            ApplyColorPreview(PenColorPreview, _pendingPenColor); PenColorValue.Text = FormatColorLabel(_pendingPenColor, false);
            ApplyColorPreview(HighlighterColorPreview, _pendingHighlighterColor); HighlighterColorValue.Text = FormatColorLabel(_pendingHighlighterColor, true);
            ApplyColorPreview(ShapeColorPreview, _pendingShapeColor); ShapeColorValue.Text = FormatColorLabel(_pendingShapeColor, false);
            ApplyColorPreview(FillColorPreview, _pendingFillColor); FillColorValue.Text = FormatColorLabel(_pendingFillColor, true);
            ApplyColorPreview(TextColorPreview, _pendingTextColor); TextColorValue.Text = FormatColorLabel(_pendingTextColor, false);
        }

        private static void ApplyColorPreview(Border border, Color color) => border.Background = new SolidColorBrush(color);
        private static string FormatColorLabel(Color color, bool includeAlpha) => includeAlpha ? $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}" : $"RGB {color.R}, {color.G}, {color.B}";

        private void RefreshGlobalLabels()
        {
            BtnCaptureMain.Content = FormatGlobal(_pendingMainMod, _pendingMainKey);
            BtnCaptureSettings.Content = FormatGlobal(_pendingSetMod, _pendingSetKey);
            BtnCaptureFreeze.Content = FormatGlobal(_pendingFreezeMod, _pendingFreezeKey);
        }

        private void RefreshToolLabels()
        {
            BtnCaptureSelection.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Selection", Key.V));
            BtnCapturePen.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Pen", Key.P));
            BtnCaptureHi.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Hi", Key.H));
            BtnCaptureText.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Text", Key.T));
            BtnCaptureArr.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Arrow", Key.A));
            BtnCaptureRec.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Rect", Key.R));
            BtnCaptureCirc.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Circle", Key.C));
            BtnCaptureLine.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Line", Key.L));
            BtnCaptureErase.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Erase", Key.E));
            BtnCaptureSpot.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Spot", Key.Q));
            BtnCaptureKeep.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Keep", Key.K));
            BtnCapturePaste.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Paste", Key.V));
            BtnCaptureHud.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("Hud", Key.U));
            BtnCaptureZoomSnapshot.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("ZoomSnapshot", Key.X));
            BtnCaptureZoomLive.Content = FriendlyKeyName(_pendingToolKeys.GetValueOrDefault("ZoomLive", Key.M));
        }

        private static string FormatGlobal(uint mods, uint vk)
        {
            var sb = new StringBuilder();
            if ((mods & 2) != 0) sb.Append("Ctrl+");
            if ((mods & 1) != 0) sb.Append("Alt+");
            if ((mods & 4) != 0) sb.Append("Shift+");
            sb.Append(VkToFriendly(vk));
            return sb.ToString();
        }

        private static string FriendlyKeyName(Key k) => k switch
        {
            Key.D0 => "0", Key.D1 => "1", Key.D2 => "2", Key.D3 => "3", Key.D4 => "4",
            Key.D5 => "5", Key.D6 => "6", Key.D7 => "7", Key.D8 => "8", Key.D9 => "9",
            Key.OemOpenBrackets => "[", Key.OemCloseBrackets => "]", Key.OemMinus => "-", Key.OemPlus => "=",
            Key.Space => "Space", Key.Delete => "Delete", _ => k.ToString()
        };

        private static string VkToFriendly(uint vk) => vk switch
        {
            >= 0x41 and <= 0x5A => ((char)vk).ToString(),
            >= 0x30 and <= 0x39 => ((char)vk).ToString(),
            0x20 => "Space", 0x2E => "Delete", _ => $"0x{vk:X2}"
        };

        private void CaptureGlobal_Click(object sender, RoutedEventArgs e)
        {
            var btn = (Button)sender;
            if (_capturingGlobalBtn == btn) { ExitGlobalCapture(); return; }
            _capturingGlobalBtn = btn; btn.Content = "Press shortcut..."; btn.Focus();
        }

        private void ExitGlobalCapture() { _capturingGlobalBtn = null; RefreshGlobalLabels(); }

        private void CaptureGlobal_KeyDown(object sender, KeyEventArgs e)
        {
            if (_capturingGlobalBtn != sender) return;
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape) { ExitGlobalCapture(); return; }
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
            uint mods = 0; if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) mods |= 2; if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) mods |= 1; if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) mods |= 4; if (mods == 0) return;
            uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
            switch ((string)_capturingGlobalBtn.Tag)
            {
                case "Main": _pendingMainMod = mods; _pendingMainKey = vk; break;
                case "Settings": _pendingSetMod = mods; _pendingSetKey = vk; break;
                case "Freeze": _pendingFreezeMod = mods; _pendingFreezeKey = vk; break;
            }
            ExitGlobalCapture();
        }

        private void CaptureTool_Click(object sender, RoutedEventArgs e)
        {
            var btn = (Button)sender;
            if (_capturingToolBtn == btn) { ExitToolCapture(); return; }
            _capturingToolBtn = btn; btn.Content = "Press key..."; btn.Focus();
        }

        private void ExitToolCapture() { _capturingToolBtn = null; RefreshToolLabels(); }

        private void CaptureTool_KeyDown(object sender, KeyEventArgs e)
        {
            if (_capturingToolBtn != sender) return;
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape) { ExitToolCapture(); return; }
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
            _pendingToolKeys[(string)_capturingToolBtn.Tag] = key;
            ExitToolCapture();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            if (_capturingGlobalBtn != null) { ExitGlobalCapture(); e.Handled = true; return; }
            if (_capturingToolBtn != null) { ExitToolCapture(); e.Handled = true; return; }
            if (ColorPickerPanel.Visibility == Visibility.Visible) { CloseColorPicker(); e.Handled = true; }
        }

        private void CmbTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            App.ApplyTheme((CmbTheme.SelectedItem as ComboBoxItem)?.Tag as string ?? "Dark");
        }
        private void BtnPenColor_Click(object sender, RoutedEventArgs e) => OpenColorPicker(ColorTarget.Pen);
        private void BtnHighlighterColor_Click(object sender, RoutedEventArgs e) => OpenColorPicker(ColorTarget.Highlighter);
        private void BtnShapeColor_Click(object sender, RoutedEventArgs e) => OpenColorPicker(ColorTarget.ShapeOutline);
        private void BtnFillColor_Click(object sender, RoutedEventArgs e) => OpenColorPicker(ColorTarget.ShapeFill);
        private void BtnTextColor_Click(object sender, RoutedEventArgs e) => OpenColorPicker(ColorTarget.Text);

        private void OpenColorPicker(ColorTarget target)
        {
            _activeColorTarget = target;
            _pickerColor = target switch
            {
                ColorTarget.Pen => _pendingPenColor,
                ColorTarget.Highlighter => _pendingHighlighterColor,
                ColorTarget.ShapeOutline => _pendingShapeColor,
                ColorTarget.ShapeFill => _pendingFillColor,
                _ => _pendingTextColor
            };
            PickerTitleText.Text = target switch
            {
                ColorTarget.Pen => "Pen color",
                ColorTarget.Highlighter => "Highlighter color",
                ColorTarget.ShapeOutline => "Shape outline color",
                ColorTarget.ShapeFill => "Shape fill color",
                _ => "Text color"
            };
            AlphaRow.Visibility = target is ColorTarget.Highlighter or ColorTarget.ShapeFill ? Visibility.Visible : Visibility.Collapsed;
            UpdatePickerControlsFromColor(_pickerColor);
            ColorPickerPanel.Visibility = Visibility.Visible;
        }

        private void CloseColorPicker() { ColorPickerPanel.Visibility = Visibility.Collapsed; _activeColorTarget = null; }

        private void UpdatePickerControlsFromColor(Color color)
        {
            _updatingPickerControls = true;
            SldPickerRed.Value = color.R; SldPickerGreen.Value = color.G; SldPickerBlue.Value = color.B; SldPickerAlpha.Value = color.A;
            _updatingPickerControls = false;
            PickerPreview.Background = new SolidColorBrush(color);
            TxtPickerRed.Text = color.R.ToString(); TxtPickerGreen.Text = color.G.ToString(); TxtPickerBlue.Text = color.B.ToString(); TxtPickerAlpha.Text = color.A.ToString();
        }

        private void PickerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingPickerControls || _activeColorTarget == null) return;
            byte alpha = _activeColorTarget is ColorTarget.Highlighter or ColorTarget.ShapeFill ? (byte)SldPickerAlpha.Value : (byte)255;
            _pickerColor = Color.FromArgb(alpha, (byte)SldPickerRed.Value, (byte)SldPickerGreen.Value, (byte)SldPickerBlue.Value);
            UpdatePickerControlsFromColor(_pickerColor);
        }

        private void ColorSwatch_Click(object sender, RoutedEventArgs e)
        {
            if (_activeColorTarget == null) return;
            var swatch = ParseColor((string)((Button)sender).Tag, Colors.White);
            byte alpha = _activeColorTarget is ColorTarget.Highlighter or ColorTarget.ShapeFill ? (_pickerColor.A == 0 ? (byte)128 : _pickerColor.A) : (byte)255;
            _pickerColor = Color.FromArgb(alpha, swatch.R, swatch.G, swatch.B);
            UpdatePickerControlsFromColor(_pickerColor);
        }

        private void BtnPickerMore_Click(object sender, RoutedEventArgs e)
        {
            if (_activeColorTarget == null) return;
            using var dialog = new WinForms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(_pickerColor.R, _pickerColor.G, _pickerColor.B) };
            if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;
            byte alpha = _activeColorTarget is ColorTarget.Highlighter or ColorTarget.ShapeFill ? _pickerColor.A : (byte)255;
            _pickerColor = Color.FromArgb(alpha, dialog.Color.R, dialog.Color.G, dialog.Color.B);
            UpdatePickerControlsFromColor(_pickerColor);
        }

        private void BtnPickerCancel_Click(object sender, RoutedEventArgs e) => CloseColorPicker();

        private void BtnPickerApply_Click(object sender, RoutedEventArgs e)
        {
            if (_activeColorTarget == null) return;
            switch (_activeColorTarget)
            {
                case ColorTarget.Pen: _pendingPenColor = Color.FromArgb(255, _pickerColor.R, _pickerColor.G, _pickerColor.B); break;
                case ColorTarget.Highlighter: _pendingHighlighterColor = _pickerColor.A == 255 ? Color.FromArgb(128, _pickerColor.R, _pickerColor.G, _pickerColor.B) : _pickerColor; break;
                case ColorTarget.ShapeOutline: _pendingShapeColor = Color.FromArgb(255, _pickerColor.R, _pickerColor.G, _pickerColor.B); break;
                case ColorTarget.ShapeFill: _pendingFillColor = _pickerColor; break;
                case ColorTarget.Text: _pendingTextColor = Color.FromArgb(255, _pickerColor.R, _pickerColor.G, _pickerColor.B); break;
            }
            RefreshColorButtons();
            CloseColorPicker();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            var s = _settingsService.CurrentSettings;
            s.ShowHud = ChkShowHud.IsChecked ?? true;
            s.DefaultKeepMode = ChkDefaultKeep.IsChecked ?? false;
            s.EnableFadeOut = ChkFadeOut.IsChecked ?? false;
            s.FadeOutSeconds = int.Parse((string)((ComboBoxItem)CmbFadeSeconds.SelectedItem).Tag);
            s.Theme = (CmbTheme.SelectedItem as ComboBoxItem)?.Tag as string ?? "Dark";
            s.ToolUiTheme = (CmbHudTheme.SelectedItem as ComboBoxItem)?.Tag as string ?? "System";
            s.ToolUiScale = Math.Clamp(SldHudScale.Value, 0.8, 2.0);
            s.PenColorHex = _pendingPenColor.ToString();
            s.HighlighterColorHex = _pendingHighlighterColor.ToString();
            s.ShapeColorHex = _pendingShapeColor.ToString();
            s.ShapeFillColorHex = _pendingFillColor.ToString();
            s.TextColorHex = _pendingTextColor.ToString();
            s.PenThickness = SldPenThickness.Value;
            s.HighlighterThickness = SldHighlighterThickness.Value;
            s.ShapeThickness = SldShapeThickness.Value;
            s.TextFontSize = SldTextSize.Value;
            s.TextBold = ChkTextBold.IsChecked ?? false;
            s.ShapeFillMode = Enum.Parse<ShapeFillMode>((string)((ComboBoxItem)CmbShapeFillMode.SelectedItem).Tag);
            s.SpotlightRadius = SldSpotlightRadius.Value;
            s.SpotlightOpacity = SldSpotlightOpacity.Value;
            s.MainHotkeyModifiers = _pendingMainMod; s.MainHotkeyKey = _pendingMainKey;
            s.SettingsHotkeyModifiers = _pendingSetMod; s.SettingsHotkeyKey = _pendingSetKey;
            s.FreezeHotkeyModifiers = _pendingFreezeMod; s.FreezeHotkeyKey = _pendingFreezeKey;
            s.KeySelection = _pendingToolKeys.GetValueOrDefault("Selection", Key.V);
            s.KeyPen = _pendingToolKeys.GetValueOrDefault("Pen", Key.P);
            s.KeyHighlighter = _pendingToolKeys.GetValueOrDefault("Hi", Key.H);
            s.KeyText = _pendingToolKeys.GetValueOrDefault("Text", Key.T);
            s.KeyArrow = _pendingToolKeys.GetValueOrDefault("Arrow", Key.A);
            s.KeyRectangle = _pendingToolKeys.GetValueOrDefault("Rect", Key.R);
            s.KeyCircle = _pendingToolKeys.GetValueOrDefault("Circle", Key.C);
            s.KeyLine = _pendingToolKeys.GetValueOrDefault("Line", Key.L);
            s.KeyEraser = _pendingToolKeys.GetValueOrDefault("Erase", Key.E);
            s.KeySpotlight = _pendingToolKeys.GetValueOrDefault("Spot", Key.Q);
            s.KeyKeepToggle = _pendingToolKeys.GetValueOrDefault("Keep", Key.K);
            s.KeyPaste = _pendingToolKeys.GetValueOrDefault("Paste", Key.V);
            s.KeyHudToggle = _pendingToolKeys.GetValueOrDefault("Hud", Key.U);
            s.KeyZoomSnapshot = _pendingToolKeys.GetValueOrDefault("ZoomSnapshot", Key.X);
            s.KeyZoomLive = _pendingToolKeys.GetValueOrDefault("ZoomLive", Key.M);
            _settingsService.Save();
            _app?.RegisterMainHotkey();
            _app?.ApplyOverlayUiSettings();
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e) { App.ApplyTheme(_settingsService.CurrentSettings.Theme); Close(); }

        private void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Reset all settings to defaults?", "Confirm", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            var d = new AppSettings();
            var s = _settingsService.CurrentSettings;
            s.ShowHud = d.ShowHud; s.DefaultKeepMode = d.DefaultKeepMode; s.EnableFadeOut = d.EnableFadeOut; s.FadeOutSeconds = d.FadeOutSeconds; s.Theme = d.Theme; s.ToolUiTheme = d.ToolUiTheme; s.ToolUiScale = d.ToolUiScale;
            s.PenColorHex = d.PenColorHex; s.HighlighterColorHex = d.HighlighterColorHex; s.ShapeColorHex = d.ShapeColorHex; s.ShapeFillColorHex = d.ShapeFillColorHex; s.TextColorHex = d.TextColorHex;
            s.PenThickness = d.PenThickness; s.HighlighterThickness = d.HighlighterThickness; s.ShapeThickness = d.ShapeThickness; s.TextFontSize = d.TextFontSize; s.TextBold = d.TextBold;
            s.ShapeFillMode = d.ShapeFillMode; s.SpotlightRadius = d.SpotlightRadius; s.SpotlightOpacity = d.SpotlightOpacity;
            s.MainHotkeyModifiers = d.MainHotkeyModifiers; s.MainHotkeyKey = d.MainHotkeyKey; s.SettingsHotkeyModifiers = d.SettingsHotkeyModifiers; s.SettingsHotkeyKey = d.SettingsHotkeyKey; s.FreezeHotkeyModifiers = d.FreezeHotkeyModifiers; s.FreezeHotkeyKey = d.FreezeHotkeyKey;
            s.HighlighterLayerPriority = d.HighlighterLayerPriority; s.RectangleLayerPriority = d.RectangleLayerPriority; s.CircleLayerPriority = d.CircleLayerPriority; s.LineLayerPriority = d.LineLayerPriority; s.ArrowLayerPriority = d.ArrowLayerPriority; s.PenLayerPriority = d.PenLayerPriority; s.TextLayerPriority = d.TextLayerPriority;
            s.KeySelection = d.KeySelection; s.KeyPen = d.KeyPen; s.KeyHighlighter = d.KeyHighlighter; s.KeyText = d.KeyText; s.KeyArrow = d.KeyArrow; s.KeyRectangle = d.KeyRectangle; s.KeyCircle = d.KeyCircle; s.KeyLine = d.KeyLine; s.KeyEraser = d.KeyEraser; s.KeySpotlight = d.KeySpotlight; s.KeyKeepToggle = d.KeyKeepToggle; s.KeyPaste = d.KeyPaste; s.KeyHudToggle = d.KeyHudToggle; s.KeyZoomSnapshot = d.KeyZoomSnapshot; s.KeyZoomLive = d.KeyZoomLive;
            LoadSettings();
            App.ApplyTheme(d.Theme);
            _app?.ApplyOverlayUiSettings();
        }
    }
}
