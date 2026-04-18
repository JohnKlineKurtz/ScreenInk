using System.Windows.Input;

namespace ScreenInk.Models
{
    public class AppSettings
    {
        public bool LaunchAtStartup { get; set; } = true;
        public uint MainHotkeyModifiers { get; set; } = 3; // MOD_CONTROL | MOD_ALT
        public uint MainHotkeyKey { get; set; } = 0x44; // 'D'

        public uint SettingsHotkeyModifiers { get; set; } = 3; // MOD_CONTROL | MOD_ALT
        public uint SettingsHotkeyKey { get; set; } = 0x53; // 'S'

        public string PenColorHex { get; set; } = "#FFFF0000"; // Red
        public double PenThickness { get; set; } = 4.0;

        public string HighlighterColorHex { get; set; } = "#80FFFF00"; // Semi-transparent yellow
        public double HighlighterThickness { get; set; } = 20.0;

        public string ShapeColorHex { get; set; } = "#FF0000FF"; // Blue
        public double ShapeThickness { get; set; } = 4.0;

        public bool ShowHud { get; set; } = true;
        public bool DefaultKeepMode { get; set; } = false;
        public string Theme { get; set; } = "Dark"; // Light | Dark | System

        // Tool Hotkeys
        public Key KeyPen { get; set; } = Key.P;
        public Key KeyHighlighter { get; set; } = Key.H;
        public Key KeyArrow { get; set; } = Key.A;
        public Key KeyRectangle { get; set; } = Key.R;
        public Key KeyCircle { get; set; } = Key.C;
        public Key KeyLine { get; set; } = Key.L;
        public Key KeyEraser { get; set; } = Key.E;
        public Key KeyUndo { get; set; } = Key.Z; // Usually with Ctrl
        public Key KeyRedo { get; set; } = Key.Y; // Usually with Ctrl
        public Key KeyClear { get; set; } = Key.Delete;
        public Key KeyKeepToggle { get; set; } = Key.K;
        public Key KeySettings { get; set; } = Key.S; // Within app
    }
}
