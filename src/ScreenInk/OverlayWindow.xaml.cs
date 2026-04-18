using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Ink;
using ScreenInk.Models;
using ScreenInk.Services;
using ScreenInk.Helpers;
using WinForms = System.Windows.Forms;
using Point = System.Windows.Point;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Rectangle = System.Windows.Shapes.Rectangle;
using Cursors = System.Windows.Input.Cursors;
using Pen = System.Windows.Media.Pen;

namespace ScreenInk
{
    public partial class OverlayWindow : Window
    {
        // ── Hit-test tolerance for thin shapes (pixels) ───────────────────────
        private const double EraseTolerance = 12.0;

        private readonly OverlayManager _manager;
        private readonly SettingsService _settings;
        private readonly WinForms.Screen _screen;

        private bool _isActive = false;
        private Point _dragStart;
        private Shape? _currentShape;
        private bool _isDrawingShape = false;

        private readonly AnnotationCommandManager _commandManager = new();
        private StrokeCollection? _strokesBeforeDraw;

        // ── Current pen/shape color tracked in-memory ─────────────────────────
        private Color _currentPenColor;
        private Color _currentShapeColor;

        public OverlayWindow(OverlayManager manager, SettingsService settings, WinForms.Screen screen)
        {
            InitializeComponent();
            _manager = manager;
            _settings = settings;
            _screen = screen;

            _currentPenColor = (Color)ColorConverter.ConvertFromString(settings.CurrentSettings.PenColorHex);
            _currentShapeColor = (Color)ColorConverter.ConvertFromString(settings.CurrentSettings.ShapeColorHex);

            SetPositionAndSize();
        }

        private void SetPositionAndSize()
        {
            this.Left = _screen.Bounds.X;
            this.Top = _screen.Bounds.Y;
            this.Width = _screen.Bounds.Width;
            this.Height = _screen.Bounds.Height;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            InkCanvas.StrokeCollected += InkCanvas_StrokeCollected;
            InkCanvas.StrokeErased += InkCanvas_StrokeErased;
            InkCanvas.PreviewMouseDown += InkCanvas_PreviewMouseDown;
            SetClickThrough(true);
        }

        // ── Draw mode ─────────────────────────────────────────────────────────

        public void SetDrawMode(bool active)
        {
            _isActive = active;
            SetClickThrough(!active);

            HudBorder.Visibility = active && _settings.CurrentSettings.ShowHud
                ? Visibility.Visible : Visibility.Collapsed;

            if (active)
            {
                this.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
                this.Activate();
                this.Focus();
                UpdateToolMode(_manager.CurrentToolMode);
                UpdateHudKeepState(_manager.KeepMode);
                TopInfo_Updated();
            }
            else
            {
                this.Background = Brushes.Transparent;
                InkCanvas.EditingMode = InkCanvasEditingMode.None;
                InkCanvas.IsHitTestVisible = false;
                ShapeCanvas.IsHitTestVisible = false;
                this.Cursor = Cursors.Arrow;
            }
        }

        // ── Tool mode routing ─────────────────────────────────────────────────

        public void UpdateToolMode(ToolMode mode)
        {
            if (!_isActive) return;

            CurrentToolText.Text = $"Tool: {mode}";

            InkCanvas.IsHitTestVisible = false;
            ShapeCanvas.IsHitTestVisible = false;
            InkCanvas.EditingMode = InkCanvasEditingMode.None;

            switch (mode)
            {
                case ToolMode.Pen:
                    InkCanvas.IsHitTestVisible = true;
                    InkCanvas.EditingMode = InkCanvasEditingMode.Ink;
                    ApplyInkSettings(isHighlighter: false);
                    this.Cursor = Cursors.Pen;
                    break;
                case ToolMode.Highlighter:
                    InkCanvas.IsHitTestVisible = true;
                    InkCanvas.EditingMode = InkCanvasEditingMode.Ink;
                    ApplyInkSettings(isHighlighter: true);
                    this.Cursor = Cursors.Pen;
                    break;
                case ToolMode.Eraser:
                    // InkCanvas handles ink erasure; shape erase via RootGrid_PreviewMouseDown.
                    InkCanvas.IsHitTestVisible = true;
                    InkCanvas.EditingMode = InkCanvasEditingMode.EraseByStroke;
                    this.Cursor = Cursors.Hand;
                    break;
                default:
                    ShapeCanvas.IsHitTestVisible = true;
                    this.Cursor = Cursors.Cross;
                    break;
            }
        }

        private void ApplyInkSettings(bool isHighlighter)
        {
            var attributes = new DrawingAttributes();
            if (isHighlighter)
            {
                var rawColor = (Color)ColorConverter.ConvertFromString(_settings.CurrentSettings.HighlighterColorHex);
                attributes.Color = Color.FromArgb(
                    rawColor.A == 255 ? (byte)128 : rawColor.A,
                    rawColor.R, rawColor.G, rawColor.B);
                attributes.Width = _settings.CurrentSettings.HighlighterThickness;
                attributes.Height = _settings.CurrentSettings.HighlighterThickness;
                attributes.IsHighlighter = true;
                attributes.FitToCurve = false;
                attributes.StylusTip = StylusTip.Rectangle;
            }
            else
            {
                attributes.Color = _currentPenColor;
                attributes.Width = _settings.CurrentSettings.PenThickness;
                attributes.Height = _settings.CurrentSettings.PenThickness;
                attributes.IsHighlighter = false;
                attributes.FitToCurve = true;
                attributes.StylusTip = StylusTip.Ellipse;
            }
            InkCanvas.DefaultDrawingAttributes = attributes;
        }

        // ── Click-through ─────────────────────────────────────────────────────

        private void SetClickThrough(bool isClickThrough)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            int extStyle = Win32.GetWindowLong(hwnd, Win32.GWL_EXSTYLE);
            if (isClickThrough)
                extStyle |= Win32.WS_EX_TRANSPARENT | Win32.WS_EX_TOOLWINDOW;
            else
            {
                extStyle &= ~Win32.WS_EX_TRANSPARENT;
                extStyle |= Win32.WS_EX_TOOLWINDOW;
            }
            Win32.SetWindowLong(hwnd, Win32.GWL_EXSTYLE, extStyle);
            Win32.SetWindowPos(hwnd, new IntPtr(Win32.HWND_TOPMOST), 0, 0, 0, 0,
                Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_SHOWWINDOW);
        }

        // ── Ink stroke tracking ───────────────────────────────────────────────

        private void InkCanvas_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!_isActive) return;
            _strokesBeforeDraw = new StrokeCollection(InkCanvas.Strokes);
        }

        private void InkCanvas_StrokeCollected(object sender, InkCanvasStrokeCollectedEventArgs e)
        {
            if (_strokesBeforeDraw == null) return;
            var after = new StrokeCollection(InkCanvas.Strokes);
            _commandManager.RecordExternal(new InkStrokeCommand(InkCanvas, _strokesBeforeDraw, after));
            _strokesBeforeDraw = null;
        }

        private void InkCanvas_StrokeErased(object sender, RoutedEventArgs e)
        {
            if (_strokesBeforeDraw == null) return;
            var after = new StrokeCollection(InkCanvas.Strokes);
            _commandManager.RecordExternal(new InkStrokeCommand(InkCanvas, _strokesBeforeDraw, after));
            _strokesBeforeDraw = null;
        }

        // ── Shape drawing ─────────────────────────────────────────────────────

        private void ShapeCanvas_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!_isActive) return;
            if (_manager.CurrentToolMode == ToolMode.Pen ||
                _manager.CurrentToolMode == ToolMode.Highlighter ||
                _manager.CurrentToolMode == ToolMode.Eraser) return;

            _dragStart = e.GetPosition(ShapeCanvas);
            _isDrawingShape = true;
            ShapeCanvas.CaptureMouse();

            Brush brush = new SolidColorBrush(_currentShapeColor);
            double thickness = _settings.CurrentSettings.ShapeThickness;

            switch (_manager.CurrentToolMode)
            {
                case ToolMode.Arrow:
                case ToolMode.Line:
                    _currentShape = new Path
                    {
                        Stroke = brush,
                        StrokeThickness = thickness,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        Fill = Brushes.Transparent
                    };
                    break;
                case ToolMode.Rectangle:
                    _currentShape = new Rectangle { Stroke = brush, StrokeThickness = thickness };
                    Canvas.SetLeft(_currentShape, _dragStart.X);
                    Canvas.SetTop(_currentShape, _dragStart.Y);
                    break;
                case ToolMode.Circle:
                    _currentShape = new Ellipse { Stroke = brush, StrokeThickness = thickness };
                    Canvas.SetLeft(_currentShape, _dragStart.X);
                    Canvas.SetTop(_currentShape, _dragStart.Y);
                    break;
            }

            if (_currentShape != null)
                ShapeCanvas.Children.Add(_currentShape);
        }

        private void ShapeCanvas_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!_isDrawingShape || _currentShape == null) return;

            var rawPt = e.GetPosition(ShapeCanvas);
            bool shiftHeld = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;

            // Apply angle-snap for line/arrow when Shift is held.
            var pt = shiftHeld &&
                (_manager.CurrentToolMode == ToolMode.Line || _manager.CurrentToolMode == ToolMode.Arrow)
                    ? GeometryHelper.SnapAngle(_dragStart, rawPt)
                    : rawPt;

            switch (_manager.CurrentToolMode)
            {
                case ToolMode.Arrow:
                    ((Path)_currentShape).Data = GeometryHelper.CreateArrowGeometry(_dragStart, pt);
                    break;
                case ToolMode.Line:
                    ((Path)_currentShape).Data = GeometryHelper.CreateLineGeometry(_dragStart, pt);
                    break;
                case ToolMode.Rectangle:
                    var r = GeometryHelper.GetRect(_dragStart, pt);
                    Canvas.SetLeft(_currentShape, r.X); Canvas.SetTop(_currentShape, r.Y);
                    _currentShape.Width = r.Width; _currentShape.Height = r.Height;
                    break;
                case ToolMode.Circle:
                    var cr = GeometryHelper.GetPerfectCircleRect(_dragStart, pt);
                    Canvas.SetLeft(_currentShape, cr.X); Canvas.SetTop(_currentShape, cr.Y);
                    _currentShape.Width = cr.Width; _currentShape.Height = cr.Height;
                    break;
            }
        }

        private void ShapeCanvas_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_isDrawingShape && _currentShape != null)
            {
                _commandManager.Execute(new AddAnnotationCommand(_currentShape, ShapeCanvas));
                _isDrawingShape = false;
                _currentShape = null;
                ShapeCanvas.ReleaseMouseCapture();
            }
        }

        // ── Eraser ────────────────────────────────────────────────────────────

        private void RootGrid_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!_isActive || _manager.CurrentToolMode != ToolMode.Eraser) return;

            var pos = e.GetPosition(ShapeCanvas);
            if (TryEraseShapeAt(pos))
            {
                e.Handled = true;
                _strokesBeforeDraw = null; // no ink erase snapshot needed
            }
            else
            {
                // Let InkCanvas EraseByStroke handle it; snapshot for undo.
                _strokesBeforeDraw = new StrokeCollection(InkCanvas.Strokes);
            }
        }

        private void RootGrid_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!_isActive || _manager.CurrentToolMode != ToolMode.Eraser) return;
            if (e.LeftButton != MouseButtonState.Pressed) return;

            // Continuous erase for shapes while mouse is down and moving
            var pos = e.GetPosition(ShapeCanvas);
            if (TryEraseShapeAt(pos))
            {
                e.Handled = true;
            }
        }

        /// <summary>
        /// Geometry-aware hit test that works for Path (Line/Arrow), Rectangle, Circle.
        /// Uses per-segment distance for Paths so thin diagonal lines are reliably erasable.
        /// </summary>
        private bool TryEraseShapeAt(Point pos)
        {
            for (int i = ShapeCanvas.Children.Count - 1; i >= 0; i--)
            {
                var child = ShapeCanvas.Children[i];
                if (child == null) continue;

                bool hit = false;

                if (child is Path path && path.Data != null)
                {
                    // Geometry-based: widen the stroke geometry and test containment.
                    // This correctly handles thin diagonal lines and arrows.
                    var widened = path.Data.GetWidenedPathGeometry(
                        new Pen(Brushes.Black, Math.Max(path.StrokeThickness, EraseTolerance * 2)));
                    hit = widened.FillContains(pos);
                }
                else if (child is UIElement el)
                {
                    // Bounding-box test with tolerance padding for rect/circle.
                    var bounds = VisualTreeHelper.GetDescendantBounds(el);
                    var offset = el.TranslatePoint(new Point(0, 0), ShapeCanvas);
                    var padded = new Rect(
                        offset.X + bounds.Left - EraseTolerance,
                        offset.Y + bounds.Top - EraseTolerance,
                        bounds.Width + EraseTolerance * 2,
                        bounds.Height + EraseTolerance * 2);
                    hit = padded.Contains(pos);
                }

                if (hit)
                {
                    _commandManager.Execute(new RemoveAnnotationCommand(child, ShapeCanvas));
                    return true;
                }
            }
            return false;
        }

        // ── Keyboard ─────────────────────────────────────────────────────────

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (!_isActive) return;

            bool isCtrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
            bool noMod = Keyboard.Modifiers == ModifierKeys.None;

            var s = _settings.CurrentSettings;

            // ── Core commands ─────────────────────────────────────────────
            if (e.Key == Key.Escape) { _manager.ExitDrawMode(); e.Handled = true; }
            else if (e.Key == s.KeyClear) { _manager.ClearAllAnnotations(); e.Handled = true; }
            else if (e.Key == s.KeyUndo && isCtrl) { _manager.TriggerUndo(); e.Handled = true; }
            else if (e.Key == s.KeyRedo && isCtrl) { _manager.TriggerRedo(); e.Handled = true; }

            // ── Tool selection ────────────────────────────────────────────
            else if (e.Key == s.KeyPen && noMod) { _manager.SetToolMode(ToolMode.Pen); e.Handled = true; }
            else if (e.Key == s.KeyHighlighter && noMod) { _manager.SetToolMode(ToolMode.Highlighter); e.Handled = true; }
            else if (e.Key == s.KeyArrow && noMod) { _manager.SetToolMode(ToolMode.Arrow); e.Handled = true; }
            else if (e.Key == s.KeyRectangle && noMod) { _manager.SetToolMode(ToolMode.Rectangle); e.Handled = true; }
            else if (e.Key == s.KeyCircle && noMod) { _manager.SetToolMode(ToolMode.Circle); e.Handled = true; }
            else if (e.Key == s.KeyLine && noMod) { _manager.SetToolMode(ToolMode.Line); e.Handled = true; }
            else if (e.Key == s.KeyEraser && noMod) { _manager.SetToolMode(ToolMode.Eraser); e.Handled = true; }
            else if (e.Key == s.KeyKeepToggle && noMod) { _manager.ToggleKeepMode(); e.Handled = true; }

            // ── Quick colors (1=red 2=yellow 3=blue 4=green 5=black) ──────
            else if (e.Key == Key.D1 && noMod) { ApplyColor(Colors.Red); e.Handled = true; }
            else if (e.Key == Key.D2 && noMod) { ApplyColor(Color.FromArgb(255, 255, 220, 0)); e.Handled = true; }
            else if (e.Key == Key.D3 && noMod) { ApplyColor(Colors.DodgerBlue); e.Handled = true; }
            else if (e.Key == Key.D4 && noMod) { ApplyColor(Colors.LimeGreen); e.Handled = true; }
            else if (e.Key == Key.D5 && noMod) { ApplyColor(Colors.Black); e.Handled = true; }

            // ── Thickness [ decrease / ] increase ─────────────────────────
            else if (e.Key == Key.OemOpenBrackets && noMod) { AdjustThickness(-2); e.Handled = true; }
            else if (e.Key == Key.OemCloseBrackets && noMod) { AdjustThickness(+2); e.Handled = true; }
        }

        private void ApplyColor(Color color)
        {
            var mode = _manager.CurrentToolMode;
            if (mode == ToolMode.Pen || mode == ToolMode.Highlighter)
            {
                _currentPenColor = color;
                _settings.CurrentSettings.PenColorHex = color.ToString();
                ApplyInkSettings(mode == ToolMode.Highlighter);
            }
            else
            {
                _currentShapeColor = color;
                _settings.CurrentSettings.ShapeColorHex = color.ToString();
            }
        }

        private void AdjustThickness(double delta)
        {
            const double min = 1, max = 60;
            var mode = _manager.CurrentToolMode;
            if (mode == ToolMode.Pen)
            {
                _settings.CurrentSettings.PenThickness =
                    Math.Clamp(_settings.CurrentSettings.PenThickness + delta, min, max);
                ApplyInkSettings(false);
            }
            else if (mode == ToolMode.Highlighter)
            {
                _settings.CurrentSettings.HighlighterThickness =
                    Math.Clamp(_settings.CurrentSettings.HighlighterThickness + delta, min, max);
                ApplyInkSettings(true);
            }
            else
            {
                _settings.CurrentSettings.ShapeThickness =
                    Math.Clamp(_settings.CurrentSettings.ShapeThickness + delta, min, max);
            }
        }

        // ── Public API ────────────────────────────────────────────────────────

        public void ClearAnnotations()
            => _commandManager.Execute(new ClearAnnotationsCommand(ShapeCanvas, InkCanvas));

        public void Undo() => _commandManager.Undo();
        public void Redo() => _commandManager.Redo();

        public void UpdateHudKeepState(bool keepOn)
        {
            var s = _settings.CurrentSettings;
            if (KeepStateText != null)
                KeepStateText.Text = keepOn ? $"Keep: ON  ({s.KeyKeepToggle})" : $"Keep: OFF ({s.KeyKeepToggle})";
        }
        
        private void TopInfo_Updated()
        {
            var s = _settings.CurrentSettings;
            if (HudInfoKeys != null)
            {
                HudInfoKeys.Text = $"{s.KeyPen}:Pen | {s.KeyHighlighter}:Highlight | {s.KeyArrow}:Arr | {s.KeyRectangle}:Rect | {s.KeyCircle}:Circ | {s.KeyLine}:Line | {s.KeyEraser}:Erase | Settings: See Tray";
                HudInfoShortcuts.Text = $"Ctrl+{s.KeyUndo}:Undo | Ctrl+{s.KeyRedo}:Redo | {s.KeyClear}:Clear | Esc:Exit | [/]:Thick | 1-5:Color";
            }
        }
    }
}
