using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using ScreenInk.Helpers;
using ScreenInk.Models;
using ScreenInk.Services;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Path = System.Windows.Shapes.Path;
using Point = System.Windows.Point;

namespace ScreenInk
{
    public partial class OverlayWindow
    {
        private bool IsCurrentInkCanvas(InkCanvas inkCanvas)
        {
            return (_manager.CurrentToolMode == ToolMode.Pen && inkCanvas == PenCanvas)
                || (_manager.CurrentToolMode == ToolMode.Highlighter && inkCanvas == HighlighterCanvas);
        }

        private void InkCanvas_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_isActive || _manager.IsZoomActive || e.ChangedButton != MouseButton.Left)
                return;

            var inkCanvas = (InkCanvas)sender;
            if (!IsCurrentInkCanvas(inkCanvas))
                return;

            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                BeginStraightInk(inkCanvas, e.GetPosition(RootGrid));
                e.Handled = true;
                return;
            }

            _strokeTargetCanvas = inkCanvas;
            _strokesBeforeDraw = new StrokeCollection(inkCanvas.Strokes);
        }

        private void InkCanvas_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDrawingStraightInk && _straightInkCanvas == sender)
            {
                UpdateStraightInkPreview(e.GetPosition(RootGrid));
                e.Handled = true;
            }
        }

        private void InkCanvas_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDrawingStraightInk && _straightInkCanvas == sender && e.ChangedButton == MouseButton.Left)
            {
                CommitStraightInk(e.GetPosition(RootGrid));
                e.Handled = true;
            }
        }

        private void BeginStraightInk(InkCanvas inkCanvas, Point start)
        {
            EndStraightInkPreview();
            _isDrawingStraightInk = true;
            _straightInkCanvas = inkCanvas;
            _strokeTargetCanvas = inkCanvas;
            _straightInkStart = start;
            _strokesBeforeDraw = new StrokeCollection(inkCanvas.Strokes);
            var attrs = CloneDrawingAttributes(inkCanvas.DefaultDrawingAttributes);
            _straightInkPreview = new Path
            {
                Stroke = new SolidColorBrush(attrs.Color),
                StrokeThickness = attrs.Width,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Fill = Brushes.Transparent,
                Opacity = attrs.IsHighlighter ? 0.9 : 1.0
            };
            PreviewCanvas.Children.Add(_straightInkPreview);
            inkCanvas.CaptureMouse();
            UpdateStraightInkPreview(start);
        }

        private void UpdateStraightInkPreview(Point currentPoint)
        {
            if (_straightInkPreview == null)
                return;

            var snapped = GeometryHelper.SnapAngle(_straightInkStart, currentPoint);
            _straightInkPreview.Data = GeometryHelper.CreateLineGeometry(_straightInkStart, snapped);
        }

        private void CommitStraightInk(Point endPoint)
        {
            if (_straightInkCanvas == null || _strokesBeforeDraw == null)
            {
                EndStraightInkPreview();
                return;
            }

            var snapped = GeometryHelper.SnapAngle(_straightInkStart, endPoint);
            var stroke = new Stroke(new StylusPointCollection(new[]
            {
                new StylusPoint(_straightInkStart.X, _straightInkStart.Y),
                new StylusPoint(snapped.X, snapped.Y)
            }))
            {
                DrawingAttributes = CloneDrawingAttributes(_straightInkCanvas.DefaultDrawingAttributes)
            };
            _suppressInkEvents = true;
            _straightInkCanvas.Strokes.Add(stroke);
            _suppressInkEvents = false;
            _commandManager.RecordExternal(new InkStrokeCommand(_straightInkCanvas, _strokesBeforeDraw, new StrokeCollection(_straightInkCanvas.Strokes)));
            ScheduleFadeForStroke(_straightInkCanvas, stroke);
            EndStraightInkPreview();
            _strokesBeforeDraw = null;
            _strokeTargetCanvas = null;
        }

        private void EndStraightInkPreview()
        {
            if (_straightInkCanvas != null && Mouse.Captured == _straightInkCanvas)
                _straightInkCanvas.ReleaseMouseCapture();

            if (_straightInkPreview != null)
                PreviewCanvas.Children.Remove(_straightInkPreview);

            _straightInkPreview = null;
            _straightInkCanvas = null;
            _isDrawingStraightInk = false;
        }

        private static DrawingAttributes CloneDrawingAttributes(DrawingAttributes source)
        {
            return new DrawingAttributes
            {
                Color = source.Color,
                Width = source.Width,
                Height = source.Height,
                FitToCurve = source.FitToCurve,
                IgnorePressure = source.IgnorePressure,
                IsHighlighter = source.IsHighlighter,
                StylusTip = source.StylusTip
            };
        }

        private void InkCanvas_StrokeCollected(object sender, InkCanvasStrokeCollectedEventArgs e)
        {
            if (_suppressInkEvents)
                return;

            var inkCanvas = (InkCanvas)sender;
            if (_strokesBeforeDraw == null || _strokeTargetCanvas != inkCanvas)
                return;

            _commandManager.RecordExternal(new InkStrokeCommand(inkCanvas, _strokesBeforeDraw, new StrokeCollection(inkCanvas.Strokes)));
            ScheduleFadeForStroke(inkCanvas, e.Stroke);
            _strokesBeforeDraw = null;
            _strokeTargetCanvas = null;
        }

        private void InputCanvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_isActive || _manager.IsZoomActive || e.ChangedButton != MouseButton.Left)
                return;

            var point = e.GetPosition(RootGrid);
            switch (_manager.CurrentToolMode)
            {
                case ToolMode.Eraser:
                    if (TryEraseAt(point))
                        e.Handled = true;
                    return;
                case ToolMode.Selection:
                    BeginSelectionAction(point);
                    e.Handled = true;
                    return;
                case ToolMode.Text:
                    StartTextEntry(point);
                    e.Handled = true;
                    return;
                case ToolMode.Spotlight:
                    ShowSpotlight(point);
                    e.Handled = true;
                    return;
                case ToolMode.Neutral:
                    return;
            }

            BeginShapeDraw(point, e);
        }

        private void InputCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (_manager.IsZoomActive)
                return;

            var point = e.GetPosition(RootGrid);
            if (_manager.CurrentToolMode == ToolMode.Spotlight)
                ShowSpotlight(point);

            if (_manager.CurrentToolMode == ToolMode.Eraser)
            {
                if (_isActive && e.LeftButton == MouseButtonState.Pressed)
                    TryEraseAt(point);
                return;
            }

            if (_manager.CurrentToolMode == ToolMode.Selection)
            {
                UpdateSelectionAction(point);
                return;
            }

            UpdateShapeDraw(point);
        }

        private void InputCanvas_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_manager.IsZoomActive)
                return;

            if (_manager.CurrentToolMode == ToolMode.Selection)
            {
                EndSelectionAction();
                return;
            }

            CompleteShapeDraw(e);
        }

        private void Window_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_isActive && _manager.CurrentToolMode == ToolMode.Spotlight && !_manager.IsZoomActive)
                ShowSpotlight(e.GetPosition(RootGrid));
        }

        private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_isActive || !_manager.IsZoomActive)
                return;

            _manager.AdjustZoom(e.Delta, System.Windows.Forms.Cursor.Position);
            e.Handled = true;
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_isActive)
                return;

            if (_textEditor != null && _textEditor.IsKeyboardFocusWithin)
                return;

            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
            bool alt = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
            bool noMod = Keyboard.Modifiers == ModifierKeys.None;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            var s = _settings.CurrentSettings;

            if (key == Key.Escape)
            {
                if (_textEditor != null)
                    CancelPendingTextEditor();
                else if (_manager.IsZoomActive)
                {
                    _manager.ExitZoomMode();
                    _manager.EnterNeutralMode();
                }
                else if (HasSelection())
                {
                    ClearSelection();
                    _manager.EnterNeutralMode();
                }
                else if (_manager.CurrentToolMode != ToolMode.Neutral)
                    _manager.EnterNeutralMode();
                else
                    _manager.ExitDrawMode();

                e.Handled = true;
                return;
            }

            if (_manager.CurrentToolMode == ToolMode.Neutral)
                return;

            if (key == s.KeyClear && noMod)
            {
                if (HasSelection())
                    DeleteSelection();
                else
                    _manager.ClearAllAnnotations();

                e.Handled = true;
                return;
            }

            if (key == s.KeyUndo && ctrl) { Undo(); e.Handled = true; return; }
            if (key == s.KeyRedo && ctrl) { Redo(); e.Handled = true; return; }
            if (key == s.KeyPaste && ctrl) { CommitPendingTextEditor(); PasteFromClipboard(); e.Handled = true; return; }
            if (key == Key.C && ctrl) { CommitPendingTextEditor(); CopySelectionOrScreen(); e.Handled = true; return; }
            if (key == Key.S && ctrl && (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift) { CommitPendingTextEditor(); _manager.SaveAnnotatedImage(); e.Handled = true; return; }

            if (key == s.KeySelection && noMod) { _manager.SetToolMode(ToolMode.Selection); e.Handled = true; return; }
            if (key == s.KeyPen && noMod) { _manager.SetToolMode(ToolMode.Pen); e.Handled = true; return; }
            if (key == s.KeyHighlighter && noMod) { _manager.SetToolMode(ToolMode.Highlighter); e.Handled = true; return; }
            if (key == s.KeyText && noMod) { _manager.SetToolMode(ToolMode.Text); e.Handled = true; return; }
            if (key == s.KeyArrow && noMod) { _manager.SetToolMode(ToolMode.Arrow); e.Handled = true; return; }
            if (key == s.KeyRectangle && noMod) { _manager.SetToolMode(ToolMode.Rectangle); e.Handled = true; return; }
            if (key == s.KeyCircle && noMod) { _manager.SetToolMode(ToolMode.Circle); e.Handled = true; return; }
            if (key == s.KeyOrbit && noMod) { _manager.SetToolMode(ToolMode.Orbit); e.Handled = true; return; }
            if (key == s.KeyLine && noMod) { _manager.SetToolMode(ToolMode.Line); e.Handled = true; return; }
            if (key == s.KeyEraser && noMod) { _manager.SetToolMode(ToolMode.Eraser); e.Handled = true; return; }
            if (key == s.KeySpotlight && noMod) { _manager.SetToolMode(ToolMode.Spotlight); e.Handled = true; return; }
            if (key == s.KeyZoomSnapshot && noMod) { _manager.ToggleSnapshotZoom(); e.Handled = true; return; }
            if (key == s.KeyZoomLive && noMod) { _manager.ToggleLiveZoom(); e.Handled = true; return; }
            if (key == s.KeyKeepToggle && noMod) { _manager.ToggleKeepMode(); e.Handled = true; return; }
            if (key == s.KeyHudToggle && noMod) { _manager.ToggleHudVisibility(); e.Handled = true; return; }

            if (_manager.IsZoomActive)
                return;

            if (noMod && key is Key.D1 or Key.D2 or Key.D3 or Key.D4 or Key.D5) { ApplyQuickColor(key); e.Handled = true; return; }
            if (key == Key.OemOpenBrackets && noMod) { if (_manager.CurrentToolMode == ToolMode.Spotlight) AdjustSpotlightSize(-20); else AdjustThickness(-2); e.Handled = true; return; }
            if (key == Key.OemCloseBrackets && noMod) { if (_manager.CurrentToolMode == ToolMode.Spotlight) AdjustSpotlightSize(20); else AdjustThickness(2); e.Handled = true; return; }
            if (key == Key.OemOpenBrackets && alt) { _manager.AdjustCurrentToolLayerPriority(-1); e.Handled = true; return; }
            if (key == Key.OemCloseBrackets && alt) { _manager.AdjustCurrentToolLayerPriority(1); e.Handled = true; }
        }

        private void ApplyQuickColor(Key key)
        {
            ApplyColor(key switch
            {
                Key.D1 => Colors.Red,
                Key.D2 => Color.FromArgb(255, 255, 220, 0),
                Key.D3 => Colors.DodgerBlue,
                Key.D4 => Colors.LimeGreen,
                _ => Colors.Black
            });
        }
    }
}
