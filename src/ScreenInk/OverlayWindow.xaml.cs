using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using ScreenInk.Helpers;
using ScreenInk.Models;
using ScreenInk.Services;
using WinForms = System.Windows.Forms;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Cursors = System.Windows.Input.Cursors;
using Path = System.Windows.Shapes.Path;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;
using TextBox = System.Windows.Controls.TextBox;
using Panel = System.Windows.Controls.Panel;

namespace ScreenInk
{
    public partial class OverlayWindow : Window
    {
        private sealed class SelectionItem
        {
            public required FrameworkElement Element { get; init; }
            public required Canvas Layer { get; init; }
        }

        private sealed class ClipboardAnnotation
        {
            public required AnnotationData Data { get; init; }
            public ImageSource? ImageSource { get; init; }
        }

        private const double EraseTolerance = 12.0;
        private const double SelectionHandleSize = 12.0;
        private const double MinResizeSize = 24.0;

        private readonly OverlayManager _manager;
        private readonly SettingsService _settings;
        private readonly WinForms.Screen _screen;
        private readonly AnnotationCommandManager _commandManager = new();
        private readonly Dictionary<ToolMode, FrameworkElement> _toolLayers = new();
        private readonly Dictionary<ToolMode, InkCanvas> _inkLayers = new();
        private readonly Dictionary<ToolMode, Canvas> _shapeLayers = new();
        private readonly Dictionary<TextBlock, double> _hudBaseFontSizes = new();
        private readonly Thickness _hudBasePadding = new(18, 12, 18, 13);
        private readonly CornerRadius _hudBaseCornerRadius = new(10);

        private bool _isActive;
        private bool _isDrawingShape;
        private bool _isDrawingStraightInk;
        private bool _suppressInkEvents;
        private bool _isMovingSelection;
        private bool _isResizingSelection;
        private bool _isDrawingMarquee;

        private Point _dragStart;
        private Point _straightInkStart;
        private Point _marqueeStart;
        private Shape? _currentShape;
        private Canvas? _currentShapeLayer;
        private Path? _straightInkPreview;
        private StrokeCollection? _strokesBeforeDraw;
        private InkCanvas? _strokeTargetCanvas;
        private InkCanvas? _straightInkCanvas;

        private readonly List<SelectionItem> _selectedItems = new();
        private SelectionItem? _primarySelection;
        private Dictionary<FrameworkElement, AnnotationData>? _selectionBeforeEdit;
        private Rect _selectionBoundsBeforeEdit;
        private Point _selectionDragStart;
        private List<ClipboardAnnotation> _copiedAnnotations = new();

        private TextBox? _textEditor;
        private Color _currentPenColor;
        private Color _currentShapeColor;
        private Color _currentTextColor;

        public OverlayWindow(OverlayManager manager, SettingsService settings, WinForms.Screen screen)
        {
            InitializeComponent();
            _manager = manager;
            _settings = settings;
            _screen = screen;

            _toolLayers[ToolMode.Highlighter] = HighlighterCanvas;
            _toolLayers[ToolMode.Pen] = PenCanvas;
            _toolLayers[ToolMode.Rectangle] = RectangleLayer;
            _toolLayers[ToolMode.Circle] = CircleLayer;
            _toolLayers[ToolMode.Orbit] = OrbitLayer;
            _toolLayers[ToolMode.Line] = LineLayer;
            _toolLayers[ToolMode.Arrow] = ArrowLayer;
            _toolLayers[ToolMode.Text] = TextLayer;

            _inkLayers[ToolMode.Highlighter] = HighlighterCanvas;
            _inkLayers[ToolMode.Pen] = PenCanvas;

            _shapeLayers[ToolMode.Rectangle] = RectangleLayer;
            _shapeLayers[ToolMode.Circle] = CircleLayer;
            _shapeLayers[ToolMode.Orbit] = OrbitLayer;
            _shapeLayers[ToolMode.Line] = LineLayer;
            _shapeLayers[ToolMode.Arrow] = ArrowLayer;
            _shapeLayers[ToolMode.Text] = TextLayer;

            _currentPenColor = ParseColor(settings.CurrentSettings.PenColorHex, Colors.Red);
            _currentShapeColor = ParseColor(settings.CurrentSettings.ShapeColorHex, Colors.DodgerBlue);
            _currentTextColor = ParseColor(settings.CurrentSettings.TextColorHex, Colors.White);

            FrozenBackgroundImage.RenderTransformOrigin = new Point(0, 0);
            PresentationRoot.RenderTransformOrigin = new Point(0, 0);

            Left = _screen.Bounds.X;
            Top = _screen.Bounds.Y;
            Width = _screen.Bounds.Width;
            Height = _screen.Bounds.Height;
        }

        public string ScreenDeviceName => _screen.DeviceName;
        public System.Drawing.Rectangle ScreenBounds => _screen.Bounds;

        private static Color ParseColor(string value, Color fallback)
        {
            try { return (Color)ColorConverter.ConvertFromString(value); }
            catch { return fallback; }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ConfigureInkCanvas(PenCanvas);
            ConfigureInkCanvas(HighlighterCanvas);
            ConfigureTouchRejection(InputCanvas);
            ConfigureTouchRejection(TextLayer);
            CacheHudBaseMetrics();
            ApplyHudPreferences();
            UpdateLayerPriorities();
            RefreshInkSettings();
            SetClickThrough(true);
        }

        private void ConfigureInkCanvas(InkCanvas inkCanvas)
        {
            inkCanvas.StrokeCollected += InkCanvas_StrokeCollected;
            inkCanvas.PreviewMouseDown += InkCanvas_PreviewMouseDown;
            inkCanvas.PreviewMouseMove += InkCanvas_PreviewMouseMove;
            inkCanvas.PreviewMouseUp += InkCanvas_PreviewMouseUp;
            ConfigureTouchRejection(inkCanvas);
        }

        private static void ConfigureTouchRejection(UIElement element)
        {
            element.PreviewTouchDown += (_, e) => e.Handled = true;
            element.PreviewTouchMove += (_, e) => e.Handled = true;
            element.PreviewTouchUp += (_, e) => e.Handled = true;
        }

        public void SetFreezeBackground(ImageSource? background)
        {
            FrozenBackgroundImage.Source = background;
            FrozenBackgroundImage.Visibility = background == null ? Visibility.Collapsed : Visibility.Visible;
        }

        public void SetDrawMode(bool active)
        {
            _isActive = active;
            SetClickThrough(!active);
            UpdateHudVisibility(_manager.IsHudVisible);

            if (active)
            {
                Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
                Activate();
                Focus();
                UpdateLayerPriorities();
                UpdateToolMode(_manager.CurrentToolMode);
                UpdateHudKeepState(_manager.KeepMode);
                UpdateHudShortcuts();
                UpdateModeState(_manager.IsFreezeModeActive, _manager.CurrentZoomMode, _manager.ZoomFactor);
            }
            else
            {
                CommitPendingTextEditor();
                ClearSelection();
                HideMarqueeSelection();
                HideSpotlight();
                PenCanvas.EditingMode = InkCanvasEditingMode.None;
                PenCanvas.IsHitTestVisible = false;
                HighlighterCanvas.EditingMode = InkCanvasEditingMode.None;
                HighlighterCanvas.IsHitTestVisible = false;
                InputCanvas.IsHitTestVisible = false;
                Cursor = Cursors.Arrow;
                EndStraightInkPreview();
                ResetSnapshotZoom();
                Background = Brushes.Transparent;
                HudBorder.Visibility = Visibility.Collapsed;
            }
        }

        public void UpdateHudVisibility(bool isVisible)
        {
            if (!_isActive)
            {
                HudBorder.Visibility = Visibility.Collapsed;
                return;
            }

            HudBorder.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        }

        public void ApplyHudPreferences()
        {
            var s = _settings.CurrentSettings;
            var theme = (s.ToolUiTheme ?? "System").Trim();
            if (theme.Equals("System", StringComparison.OrdinalIgnoreCase))
                theme = IsWindowsDarkMode() ? "Dark" : "Light";

            bool invisibleTheme = theme.Equals("Invisible", StringComparison.OrdinalIgnoreCase);
            bool darkTheme = theme.Equals("Dark", StringComparison.OrdinalIgnoreCase);

            if (invisibleTheme)
            {
                HudBorder.Background = Brushes.Transparent;
                HudBorder.BorderThickness = new Thickness(0);
                HudDivider.Visibility = Visibility.Collapsed;
                ApplyHudColors(
                    Colors.White,
                    Color.FromRgb(235, 235, 235),
                    Color.FromRgb(195, 195, 195));
            }
            else if (darkTheme)
            {
                HudBorder.Background = new SolidColorBrush(Color.FromArgb(220, 0, 0, 0));
                HudBorder.BorderThickness = new Thickness(0);
                HudDivider.Visibility = Visibility.Visible;
                ApplyHudColors(
                    Colors.White,
                    Color.FromRgb(214, 214, 214),
                    Color.FromRgb(164, 164, 164));
            }
            else
            {
                HudBorder.Background = new SolidColorBrush(Color.FromArgb(235, 255, 255, 255));
                HudBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(206, 206, 206));
                HudBorder.BorderThickness = new Thickness(1);
                HudDivider.Visibility = Visibility.Visible;
                ApplyHudColors(
                    Color.FromRgb(22, 22, 22),
                    Color.FromRgb(58, 58, 58),
                    Color.FromRgb(88, 88, 88));
            }

            ApplyHudScale(Math.Clamp(s.ToolUiScale, 0.8, 2.0));
        }

        public void UpdateModeState(bool freezeMode, ZoomMode zoomMode, double zoomFactor)
        {
            ModeStateText.Text = zoomMode switch
            {
                ZoomMode.Snapshot => $"Mode: Snapshot Zoom ({zoomFactor:F1}x)",
                ZoomMode.Live => $"Mode: Live Zoom ({zoomFactor:F1}x)",
                _ => freezeMode ? "Mode: Freeze Snapshot" : "Mode: Live Overlay"
            };
            UpdateCurrentColorHud();
            UpdateHudShortcuts();
        }

        public void UpdateLayerPriorities()
        {
            foreach (var pair in _toolLayers)
                Panel.SetZIndex(pair.Value, _manager.GetLayerPriority(pair.Key));

            Panel.SetZIndex(SelectionCanvas, 1000000);
            Panel.SetZIndex(PreviewCanvas, 1000001);
            Panel.SetZIndex(InputCanvas, 1000002);
            Panel.SetZIndex(HudBorder, 1000003);
            UpdateLayerPriorityHud();
        }

        public void UpdateToolMode(ToolMode mode)
        {
            if (!_isActive) return;

            SetClickThrough(mode == ToolMode.Neutral);

            CurrentToolText.Text = $"Tool: {mode}";
            UpdateLayerPriorityHud();
            UpdateCurrentColorHud();
            UpdateHudShortcuts();
            RefreshInkSettings();

            PenCanvas.IsHitTestVisible = false;
            PenCanvas.EditingMode = InkCanvasEditingMode.None;
            HighlighterCanvas.IsHitTestVisible = false;
            HighlighterCanvas.EditingMode = InkCanvasEditingMode.None;
            InputCanvas.IsHitTestVisible = false;

            if (_manager.IsZoomActive)
                ClearSelection();
            else if (mode != ToolMode.Selection)
                ClearSelection();
            if (mode != ToolMode.Text) CommitPendingTextEditor();
            if (mode == ToolMode.Spotlight) ShowSpotlight(Mouse.GetPosition(RootGrid)); else HideSpotlight();

            if (_manager.IsZoomActive)
            {
                Cursor = Cursors.Arrow;
                return;
            }

            switch (mode)
            {
                case ToolMode.Neutral:
                    Cursor = Cursors.Arrow;
                    break;
                case ToolMode.Selection:
                    InputCanvas.IsHitTestVisible = true;
                    Cursor = Cursors.Arrow;
                    break;
                case ToolMode.Pen:
                    PenCanvas.IsHitTestVisible = true;
                    PenCanvas.EditingMode = InkCanvasEditingMode.Ink;
                    Cursor = Cursors.Pen;
                    break;
                case ToolMode.Highlighter:
                    HighlighterCanvas.IsHitTestVisible = true;
                    HighlighterCanvas.EditingMode = InkCanvasEditingMode.Ink;
                    Cursor = Cursors.Pen;
                    break;
                case ToolMode.Text:
                    InputCanvas.IsHitTestVisible = true;
                    Cursor = Cursors.IBeam;
                    break;
                case ToolMode.Eraser:
                    InputCanvas.IsHitTestVisible = true;
                    Cursor = Cursors.Hand;
                    break;
                case ToolMode.Spotlight:
                    InputCanvas.IsHitTestVisible = true;
                    Cursor = Cursors.None;
                    break;
                default:
                    InputCanvas.IsHitTestVisible = true;
                    Cursor = Cursors.Cross;
                    break;
            }
        }

        public ImageSource? GetFreezeBackgroundSource() => FrozenBackgroundImage.Source;

        public void ApplySnapshotZoom(double zoomFactor, System.Drawing.Point globalCursor)
        {
            var localAnchor = new Point(globalCursor.X - _screen.Bounds.X, globalCursor.Y - _screen.Bounds.Y);
            var matrix = Matrix.Identity;
            matrix.Scale(zoomFactor, zoomFactor);
            matrix.Translate((1 - zoomFactor) * localAnchor.X, (1 - zoomFactor) * localAnchor.Y);
            var transform = new MatrixTransform(matrix);
            FrozenBackgroundImage.RenderTransform = transform;
            PresentationRoot.RenderTransform = transform;
        }

        public void ResetSnapshotZoom()
        {
            FrozenBackgroundImage.RenderTransform = Transform.Identity;
            PresentationRoot.RenderTransform = Transform.Identity;
        }

        private void RefreshInkSettings()
        {
            PenCanvas.DefaultDrawingAttributes = BuildDrawingAttributes(false);
            HighlighterCanvas.DefaultDrawingAttributes = BuildDrawingAttributes(true);
        }

        private void CacheHudBaseMetrics()
        {
            _hudBaseFontSizes[ModeStateText] = ModeStateText.FontSize;
            _hudBaseFontSizes[CurrentToolText] = CurrentToolText.FontSize;
            _hudBaseFontSizes[CurrentColorText] = CurrentColorText.FontSize;
            _hudBaseFontSizes[LayerPriorityText] = LayerPriorityText.FontSize;
            _hudBaseFontSizes[KeepStateText] = KeepStateText.FontSize;
            _hudBaseFontSizes[HudInfoKeys] = HudInfoKeys.FontSize;
            _hudBaseFontSizes[HudInfoShortcuts] = HudInfoShortcuts.FontSize;
        }

        private void ApplyHudScale(double scale)
        {
            scale = Math.Clamp(scale, 0.8, 2.0);
            foreach (var pair in _hudBaseFontSizes)
            {
                pair.Key.FontSize = Math.Round(pair.Value * scale, 2);
            }

            HudBorder.Padding = new Thickness(
                Math.Round(_hudBasePadding.Left * scale, 2),
                Math.Round(_hudBasePadding.Top * scale, 2),
                Math.Round(_hudBasePadding.Right * scale, 2),
                Math.Round(_hudBasePadding.Bottom * scale, 2));
            HudBorder.CornerRadius = new CornerRadius(
                Math.Round(_hudBaseCornerRadius.TopLeft * scale, 2),
                Math.Round(_hudBaseCornerRadius.TopRight * scale, 2),
                Math.Round(_hudBaseCornerRadius.BottomRight * scale, 2),
                Math.Round(_hudBaseCornerRadius.BottomLeft * scale, 2));
            HudDivider.Margin = new Thickness(0, 0, 0, Math.Round(5 * scale, 2));
        }

        private void ApplyHudColors(Color fg, Color subFg, Color hintFg)
        {
            CurrentToolText.Foreground = new SolidColorBrush(fg);
            ModeStateText.Foreground = new SolidColorBrush(subFg);
            CurrentColorText.Foreground = new SolidColorBrush(subFg);
            LayerPriorityText.Foreground = new SolidColorBrush(subFg);
            KeepStateText.Foreground = new SolidColorBrush(subFg);
            HudDivider.Fill = new SolidColorBrush(subFg);
            HudInfoKeys.Foreground = new SolidColorBrush(hintFg);
            HudInfoShortcuts.Foreground = new SolidColorBrush(hintFg);
        }

        private static bool IsWindowsDarkMode()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var val = key?.GetValue("AppsUseLightTheme");
                return val is int i && i == 0;
            }
            catch
            {
                return false;
            }
        }

        private DrawingAttributes BuildDrawingAttributes(bool isHighlighter)
        {
            var attributes = new DrawingAttributes
            {
                IgnorePressure = false,
                IsHighlighter = isHighlighter,
                FitToCurve = !isHighlighter,
                StylusTip = isHighlighter ? StylusTip.Rectangle : StylusTip.Ellipse
            };

            if (isHighlighter)
            {
                var raw = ParseColor(_settings.CurrentSettings.HighlighterColorHex, Color.FromArgb(128, 255, 255, 0));
                attributes.Color = raw.A == 255 ? Color.FromArgb(128, raw.R, raw.G, raw.B) : raw;
                attributes.Width = _settings.CurrentSettings.HighlighterThickness;
                attributes.Height = _settings.CurrentSettings.HighlighterThickness;
            }
            else
            {
                attributes.Color = _currentPenColor;
                attributes.Width = _settings.CurrentSettings.PenThickness;
                attributes.Height = _settings.CurrentSettings.PenThickness;
            }

            return attributes;
        }

        private void SetClickThrough(bool clickThrough)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int extStyle = Win32.GetWindowLong(hwnd, Win32.GWL_EXSTYLE);
            if (clickThrough) extStyle |= Win32.WS_EX_TRANSPARENT | Win32.WS_EX_TOOLWINDOW;
            else { extStyle &= ~Win32.WS_EX_TRANSPARENT; extStyle |= Win32.WS_EX_TOOLWINDOW; }
            Win32.SetWindowLong(hwnd, Win32.GWL_EXSTYLE, extStyle);
            Win32.SetWindowPos(hwnd, new IntPtr(Win32.HWND_TOPMOST), 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_SHOWWINDOW);
        }
    }
}

