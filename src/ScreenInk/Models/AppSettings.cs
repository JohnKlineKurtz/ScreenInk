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

        public uint FreezeHotkeyModifiers { get; set; } = 3; // MOD_CONTROL | MOD_ALT
        public uint FreezeHotkeyKey { get; set; } = 0x46; // 'F'

        public string PenColorHex { get; set; } = "#FFFF0000";
        public double PenThickness { get; set; } = 4.0;

        public string HighlighterColorHex { get; set; } = "#80FFFF00";
        public double HighlighterThickness { get; set; } = 20.0;

        public string ShapeColorHex { get; set; } = "#FF1E90FF";
        public string ShapeFillColorHex { get; set; } = "#3300BFFF";
        public ShapeFillMode ShapeFillMode { get; set; } = ShapeFillMode.OutlineOnly;
        public double ShapeThickness { get; set; } = 4.0;

        public string TextColorHex { get; set; } = "#FFFFFFFF";
        public double TextFontSize { get; set; } = 28.0;
        public bool TextBold { get; set; } = false;

        public bool EnableFadeOut { get; set; } = false;
        public int FadeOutSeconds { get; set; } = 5;

        public double SpotlightRadius { get; set; } = 140.0;
        public double SpotlightOpacity { get; set; } = 0.65;

        public int HighlighterLayerPriority { get; set; } = 10;
        public int RectangleLayerPriority { get; set; } = 30;
        public int CircleLayerPriority { get; set; } = 30;
        public int OrbitLayerPriority { get; set; } = 35;
        public int LineLayerPriority { get; set; } = 40;
        public int ArrowLayerPriority { get; set; } = 50;
        public int PenLayerPriority { get; set; } = 60;
        public int TextLayerPriority { get; set; } = 70;

        public bool ShowHud { get; set; } = true;
        public bool DefaultKeepMode { get; set; } = false;
        public string Theme { get; set; } = "Dark";
        public string ToolUiTheme { get; set; } = "System";
        public double ToolUiScale { get; set; } = 1.15;

        public Key KeySelection { get; set; } = Key.V;
        public Key KeyPen { get; set; } = Key.P;
        public Key KeyHighlighter { get; set; } = Key.H;
        public Key KeyText { get; set; } = Key.T;
        public Key KeyArrow { get; set; } = Key.A;
        public Key KeyRectangle { get; set; } = Key.R;
        public Key KeyCircle { get; set; } = Key.C;
        public Key KeyOrbit { get; set; } = Key.O;
        public Key KeyLine { get; set; } = Key.L;
        public Key KeyEraser { get; set; } = Key.E;
        public Key KeySpotlight { get; set; } = Key.Q;
        public Key KeyZoomSnapshot { get; set; } = Key.X;
        public Key KeyZoomLive { get; set; } = Key.M;
        public Key KeyUndo { get; set; } = Key.Z;
        public Key KeyRedo { get; set; } = Key.Y;
        public Key KeyPaste { get; set; } = Key.V;
        public Key KeyClear { get; set; } = Key.Delete;
        public Key KeyKeepToggle { get; set; } = Key.K;
        public Key KeyHudToggle { get; set; } = Key.U;
        public Key KeySettings { get; set; } = Key.S;
    }
}
