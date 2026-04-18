using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ScreenInk.Models;
using ScreenInk.Services;
using MessageBox = System.Windows.MessageBox;
using MessageBoxResult = System.Windows.MessageBoxResult;
using Button = System.Windows.Controls.Button;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ScreenInk
{
    public partial class SettingsWindow : Window
    {
        private readonly SettingsService _settingsService;
        private readonly App? _app;

        // ─── Pending captured values (applied on Save) ────────────────────────
        private uint _pendingMainMod;
        private uint _pendingMainKey;
        private uint _pendingSetMod;
        private uint _pendingSetKey;

        // Tool keys indexed by tag name
        private readonly Dictionary<string, Key> _pendingToolKeys = new();

        // Which global button is currently in capture mode (null = none)
        private Button? _capturingGlobalBtn;

        // Whether a tool button is in capture mode
        private Button? _capturingToolBtn;

        public SettingsWindow(SettingsService settingsService, App? app = null)
        {
            InitializeComponent();
            _settingsService = settingsService;
            _app = app;

            LoadSettings();

            // Esc inside this window cancels capture, not closes window
            this.PreviewKeyDown += Window_PreviewKeyDown;
        }

        // ── Load ─────────────────────────────────────────────────────────────

        private void LoadSettings()
        {
            var s = _settingsService.CurrentSettings;

            // General
            ChkShowHud.IsChecked    = s.ShowHud;
            ChkDefaultKeep.IsChecked = s.DefaultKeepMode;
            SelectThemeCombo(s.Theme);

            // Colors / thickness
            TxtPenColor.Text          = s.PenColorHex;
            SldPenThickness.Value     = s.PenThickness;
            TxtHighlighterColor.Text  = s.HighlighterColorHex;
            SldHighlighterThickness.Value = s.HighlighterThickness;
            TxtShapeColor.Text        = s.ShapeColorHex;
            SldShapeThickness.Value   = s.ShapeThickness;

            // Global hotkeys — copy into pending
            _pendingMainMod = s.MainHotkeyModifiers;
            _pendingMainKey = s.MainHotkeyKey;
            _pendingSetMod  = s.SettingsHotkeyModifiers;
            _pendingSetKey  = s.SettingsHotkeyKey;

            RefreshGlobalLabels();

            // Tool keys
            _pendingToolKeys["Pen"]   = s.KeyPen;
            _pendingToolKeys["Hi"]    = s.KeyHighlighter;
            _pendingToolKeys["Arrow"] = s.KeyArrow;
            _pendingToolKeys["Rect"]  = s.KeyRectangle;
            _pendingToolKeys["Circle"]= s.KeyCircle;
            _pendingToolKeys["Line"]  = s.KeyLine;
            _pendingToolKeys["Erase"] = s.KeyEraser;
            _pendingToolKeys["Keep"]  = s.KeyKeepToggle;

            RefreshToolLabels();
        }

        private void SelectThemeCombo(string theme)
        {
            foreach (ComboBoxItem item in CmbTheme.Items)
                if ((string)item.Tag == theme) { CmbTheme.SelectedItem = item; return; }
            CmbTheme.SelectedIndex = 0;
        }

        // ── Label helpers ─────────────────────────────────────────────────────

        private void RefreshGlobalLabels()
        {
            BtnCaptureMain.Content     = FormatGlobal(_pendingMainMod, _pendingMainKey);
            BtnCaptureSettings.Content = FormatGlobal(_pendingSetMod, _pendingSetKey);
        }

        private void RefreshToolLabels()
        {
            BtnCapturePen.Content   = FormatKey(_pendingToolKeys.GetValueOrDefault("Pen",   Key.P));
            BtnCaptureHi.Content    = FormatKey(_pendingToolKeys.GetValueOrDefault("Hi",    Key.H));
            BtnCaptureArr.Content   = FormatKey(_pendingToolKeys.GetValueOrDefault("Arrow", Key.A));
            BtnCaptureRec.Content   = FormatKey(_pendingToolKeys.GetValueOrDefault("Rect",  Key.R));
            BtnCaptureCirc.Content  = FormatKey(_pendingToolKeys.GetValueOrDefault("Circle",Key.C));
            BtnCaptureLine.Content  = FormatKey(_pendingToolKeys.GetValueOrDefault("Line",  Key.L));
            BtnCaptureErase.Content = FormatKey(_pendingToolKeys.GetValueOrDefault("Erase", Key.E));
            BtnCaptureKeep.Content  = FormatKey(_pendingToolKeys.GetValueOrDefault("Keep",  Key.K));
        }

        // ── Friendly format helpers ───────────────────────────────────────────

        private static string FormatGlobal(uint mods, uint vk)
        {
            var sb = new StringBuilder();
            if ((mods & 2) != 0) sb.Append("Ctrl+");
            if ((mods & 1) != 0) sb.Append("Alt+");
            if ((mods & 4) != 0) sb.Append("Shift+");
            sb.Append(VkToFriendly(vk));
            return sb.ToString();
        }

        private static string FormatKey(Key k) => FriendlyKeyName(k);

        private static string FriendlyKeyName(Key k) => k switch
        {
            Key.D0 => "0", Key.D1 => "1", Key.D2 => "2", Key.D3 => "3",
            Key.D4 => "4", Key.D5 => "5", Key.D6 => "6", Key.D7 => "7",
            Key.D8 => "8", Key.D9 => "9",
            Key.OemPeriod     => ".",  Key.OemComma      => ",",
            Key.OemSemicolon  => ";",  Key.OemQuestion   => "?",
            Key.OemOpenBrackets => "[", Key.OemCloseBrackets => "]",
            Key.OemMinus      => "-",  Key.OemPlus       => "=",
            Key.Space         => "Space",
            Key.Delete        => "Delete",
            Key.Back          => "Backspace",
            _ => k.ToString()
        };

        private static string VkToFriendly(uint vk) => vk switch
        {
            0x41 => "A", 0x42 => "B", 0x43 => "C", 0x44 => "D", 0x45 => "E",
            0x46 => "F", 0x47 => "G", 0x48 => "H", 0x49 => "I", 0x4A => "J",
            0x4B => "K", 0x4C => "L", 0x4D => "M", 0x4E => "N", 0x4F => "O",
            0x50 => "P", 0x51 => "Q", 0x52 => "R", 0x53 => "S", 0x54 => "T",
            0x55 => "U", 0x56 => "V", 0x57 => "W", 0x58 => "X", 0x59 => "Y",
            0x5A => "Z",
            0x30 => "0", 0x31 => "1", 0x32 => "2", 0x33 => "3", 0x34 => "4",
            0x35 => "5", 0x36 => "6", 0x37 => "7", 0x38 => "8", 0x39 => "9",
            0x70 => "F1",  0x71 => "F2",  0x72 => "F3",  0x73 => "F4",
            0x74 => "F5",  0x75 => "F6",  0x76 => "F7",  0x77 => "F8",
            0x78 => "F9",  0x79 => "F10", 0x7A => "F11", 0x7B => "F12",
            0x20 => "Space", 0x2E => "Delete",
            _ => $"0x{vk:X2}"
        };

        // ── Global capture handlers ───────────────────────────────────────────

        private void CaptureGlobal_Click(object sender, RoutedEventArgs e)
        {
            var btn = (Button)sender;
            EnterGlobalCapture(btn);
        }

        private void EnterGlobalCapture(Button btn)
        {
            if (_capturingGlobalBtn == btn)
            {
                ExitGlobalCapture();
                return;
            }
            _capturingGlobalBtn = btn;
            btn.Content = "Press shortcut…";
            btn.Focus();
        }

        private void ExitGlobalCapture()
        {
            _capturingGlobalBtn = null;
            RefreshGlobalLabels();
        }

        private void CaptureGlobal_KeyDown(object sender, KeyEventArgs e)
        {
            if (_capturingGlobalBtn != sender) return;

            e.Handled = true;

            var key = e.Key == Key.System ? e.SystemKey : e.Key;

            // Esc cancels
            if (key == Key.Escape) { ExitGlobalCapture(); return; }

            // Ignore lone modifier presses
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                     or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
                return;

            // Build modifiers
            uint mods = 0;
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) mods |= 2;
            if ((Keyboard.Modifiers & ModifierKeys.Alt)     != 0) mods |= 1;
            if ((Keyboard.Modifiers & ModifierKeys.Shift)   != 0) mods |= 4;

            // Require at least one modifier for global hotkeys
            if (mods == 0) return;

            uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);

            var tag = (string)_capturingGlobalBtn.Tag;
            if (tag == "Main")    { _pendingMainMod = mods; _pendingMainKey = vk; }
            else                  { _pendingSetMod  = mods; _pendingSetKey  = vk; }

            ExitGlobalCapture();
        }

        // ── Tool key capture handlers ─────────────────────────────────────────

        private void CaptureTool_Click(object sender, RoutedEventArgs e)
        {
            var btn = (Button)sender;
            if (_capturingToolBtn == btn) { ExitToolCapture(); return; }
            _capturingToolBtn = btn;
            btn.Content = "Press key…";
            btn.Focus();
        }

        private void ExitToolCapture()
        {
            _capturingToolBtn = null;
            RefreshToolLabels();
        }

        private void CaptureTool_KeyDown(object sender, KeyEventArgs e)
        {
            if (_capturingToolBtn != sender) return;

            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;

            // Esc cancels
            if (key == Key.Escape) { ExitToolCapture(); return; }

            // Ignore lone modifiers
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
                     or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
                return;

            var tag = (string)_capturingToolBtn.Tag;
            _pendingToolKeys[tag] = key;
            ExitToolCapture();
        }

        // Window-level Esc: cancel any active capture first; close only if none
        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (_capturingGlobalBtn != null) { ExitGlobalCapture(); e.Handled = true; return; }
                if (_capturingToolBtn   != null) { ExitToolCapture();   e.Handled = true; return; }
                // Neither active — let Esc propagate to close the window
            }
        }

        // ── Theme live preview ────────────────────────────────────────────────

        private void CmbTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var tag = (CmbTheme.SelectedItem as ComboBoxItem)?.Tag as string ?? "Dark";
            App.ApplyTheme(tag);
        }

        // ── Save / Cancel / Reset ─────────────────────────────────────────────

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            var s = _settingsService.CurrentSettings;

            s.ShowHud        = ChkShowHud.IsChecked ?? true;
            s.DefaultKeepMode = ChkDefaultKeep.IsChecked ?? false;
            s.Theme          = (CmbTheme.SelectedItem as ComboBoxItem)?.Tag as string ?? "Dark";

            s.PenColorHex           = TxtPenColor.Text;
            s.PenThickness          = SldPenThickness.Value;
            s.HighlighterColorHex   = TxtHighlighterColor.Text;
            s.HighlighterThickness  = SldHighlighterThickness.Value;
            s.ShapeColorHex         = TxtShapeColor.Text;
            s.ShapeThickness        = SldShapeThickness.Value;

            // Global hotkeys
            s.MainHotkeyModifiers    = _pendingMainMod;
            s.MainHotkeyKey          = _pendingMainKey;
            s.SettingsHotkeyModifiers = _pendingSetMod;
            s.SettingsHotkeyKey      = _pendingSetKey;

            // Tool keys
            s.KeyPen          = _pendingToolKeys.GetValueOrDefault("Pen",    Key.P);
            s.KeyHighlighter  = _pendingToolKeys.GetValueOrDefault("Hi",     Key.H);
            s.KeyArrow        = _pendingToolKeys.GetValueOrDefault("Arrow",  Key.A);
            s.KeyRectangle    = _pendingToolKeys.GetValueOrDefault("Rect",   Key.R);
            s.KeyCircle       = _pendingToolKeys.GetValueOrDefault("Circle", Key.C);
            s.KeyLine         = _pendingToolKeys.GetValueOrDefault("Line",   Key.L);
            s.KeyEraser       = _pendingToolKeys.GetValueOrDefault("Erase",  Key.E);
            s.KeyKeepToggle   = _pendingToolKeys.GetValueOrDefault("Keep",   Key.K);

            _settingsService.Save();
            _app?.RegisterMainHotkey();
            this.Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            // Revert any live theme change back to the saved value
            App.ApplyTheme(_settingsService.CurrentSettings.Theme);
            this.Close();
        }

        private void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Reset all settings to defaults?", "Confirm",
                MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                var d = new AppSettings();
                _settingsService.CurrentSettings.ShowHud         = d.ShowHud;
                _settingsService.CurrentSettings.DefaultKeepMode = d.DefaultKeepMode;
                _settingsService.CurrentSettings.Theme           = d.Theme;
                _settingsService.CurrentSettings.PenColorHex     = d.PenColorHex;
                _settingsService.CurrentSettings.PenThickness    = d.PenThickness;
                _settingsService.CurrentSettings.HighlighterColorHex = d.HighlighterColorHex;
                _settingsService.CurrentSettings.HighlighterThickness = d.HighlighterThickness;
                _settingsService.CurrentSettings.ShapeColorHex   = d.ShapeColorHex;
                _settingsService.CurrentSettings.ShapeThickness  = d.ShapeThickness;
                _settingsService.CurrentSettings.MainHotkeyModifiers = d.MainHotkeyModifiers;
                _settingsService.CurrentSettings.MainHotkeyKey   = d.MainHotkeyKey;
                _settingsService.CurrentSettings.SettingsHotkeyModifiers = d.SettingsHotkeyModifiers;
                _settingsService.CurrentSettings.SettingsHotkeyKey = d.SettingsHotkeyKey;
                _settingsService.CurrentSettings.KeyPen          = d.KeyPen;
                _settingsService.CurrentSettings.KeyHighlighter  = d.KeyHighlighter;
                _settingsService.CurrentSettings.KeyArrow        = d.KeyArrow;
                _settingsService.CurrentSettings.KeyRectangle    = d.KeyRectangle;
                _settingsService.CurrentSettings.KeyCircle       = d.KeyCircle;
                _settingsService.CurrentSettings.KeyLine         = d.KeyLine;
                _settingsService.CurrentSettings.KeyEraser       = d.KeyEraser;
                _settingsService.CurrentSettings.KeyKeepToggle   = d.KeyKeepToggle;

                LoadSettings();
                App.ApplyTheme(d.Theme);
            }
        }
    }
}
