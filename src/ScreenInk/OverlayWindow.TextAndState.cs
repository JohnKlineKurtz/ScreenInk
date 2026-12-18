using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using ScreenInk.Helpers;
using ScreenInk.Models;
using ScreenInk.Services;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Panel = System.Windows.Controls.Panel;
using Path = System.Windows.Shapes.Path;
using Point = System.Windows.Point;
using Shape = System.Windows.Shapes.Shape;
using Stroke = System.Windows.Ink.Stroke;
using TextBox = System.Windows.Controls.TextBox;

namespace ScreenInk
{
    public partial class OverlayWindow
    {
        private void StartTextEntry(Point point)
        {
            CommitPendingTextEditor();
            ClearSelection();
            TextLayer.IsHitTestVisible = true;
            _textEditor = new TextBox
            {
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinWidth = 120,
                MinHeight = 44,
                Width = 220,
                Height = 60,
                FontSize = _settings.CurrentSettings.TextFontSize,
                FontWeight = _settings.CurrentSettings.TextBold ? FontWeights.Bold : FontWeights.Normal,
                Foreground = new SolidColorBrush(_currentTextColor),
                Background = new SolidColorBrush(Color.FromArgb(48, 0, 0, 0)),
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 4, 6, 4),
                Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 0, Color = Colors.Black, Opacity = 0.8 }
            };
            _textEditor.KeyDown += TextEditor_KeyDown;
            _textEditor.LostKeyboardFocus += TextEditor_LostKeyboardFocus;
            Canvas.SetLeft(_textEditor, point.X);
            Canvas.SetTop(_textEditor, point.Y);
            TextLayer.Children.Add(_textEditor);
            _textEditor.Focus();
        }

        private void TextEditor_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { CancelPendingTextEditor(); e.Handled = true; }
            else if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0) { CommitPendingTextEditor(); e.Handled = true; }
        }

        private void TextEditor_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (_textEditor != null && !IsKeyboardFocusWithin)
                CommitPendingTextEditor();
        }

        private void CommitPendingTextEditor()
        {
            if (_textEditor == null)
                return;

            var editor = _textEditor;
            _textEditor = null;
            editor.KeyDown -= TextEditor_KeyDown;
            editor.LostKeyboardFocus -= TextEditor_LostKeyboardFocus;
            TextLayer.Children.Remove(editor);
            TextLayer.IsHitTestVisible = false;
            var text = editor.Text?.TrimEnd();
            if (string.IsNullOrWhiteSpace(text))
                return;

            var bounds = new Rect(Canvas.GetLeft(editor), Canvas.GetTop(editor), Math.Max(120, editor.Width), Math.Max(44, editor.Height));
            var data = new AnnotationData
            {
                Tool = ToolMode.Text,
                Bounds = bounds,
                Text = text,
                FontSize = editor.FontSize,
                IsBold = editor.FontWeight == FontWeights.Bold,
                StrokeColorHex = _currentTextColor.ToString()
            };
            var element = CreateTextElement(data);
            TextLayer.Children.Add(element);
            _commandManager.Execute(new AddAnnotationCommand(element, TextLayer));
            ScheduleFadeForElement(element, TextLayer);
        }

        private void CancelPendingTextEditor()
        {
            if (_textEditor == null)
                return;

            _textEditor.KeyDown -= TextEditor_KeyDown;
            _textEditor.LostKeyboardFocus -= TextEditor_LostKeyboardFocus;
            TextLayer.Children.Remove(_textEditor);
            _textEditor = null;
            TextLayer.IsHitTestVisible = false;
        }

        private void PasteFromClipboard()
        {
            if (PasteCopiedSelection())
                return;

            if (!System.Windows.Clipboard.ContainsImage())
                return;

            var imageSource = System.Windows.Clipboard.GetImage();
            if (imageSource == null)
                return;

            ClearSelection();

            double maxWidth = Math.Max(240, RootGrid.ActualWidth * 0.5);
            double maxHeight = Math.Max(180, RootGrid.ActualHeight * 0.5);
            double sourceWidth = imageSource.Width > 0 ? imageSource.Width : 320;
            double sourceHeight = imageSource.Height > 0 ? imageSource.Height : 180;
            double scale = Math.Min(maxWidth / sourceWidth, maxHeight / sourceHeight);
            scale = Math.Min(1.0, scale);
            double width = Math.Max(80, sourceWidth * scale);
            double height = Math.Max(60, sourceHeight * scale);

            var bounds = new Rect((RootGrid.ActualWidth - width) / 2, (RootGrid.ActualHeight - height) / 2, width, height);
            var data = new AnnotationData { Tool = ToolMode.PastedImage, Bounds = bounds };
            var image = new System.Windows.Controls.Image
            {
                Source = imageSource,
                Width = width,
                Height = height,
                Stretch = Stretch.Fill,
                Tag = data,
                IsHitTestVisible = false
            };

            Canvas.SetLeft(image, bounds.X);
            Canvas.SetTop(image, bounds.Y);
            TextLayer.Children.Add(image);
            _commandManager.Execute(new AddAnnotationCommand(image, TextLayer));
            SetSelection(new[] { new SelectionItem { Element = image, Layer = TextLayer } });
        }

        private void CopySelectionOrScreen()
        {
            if (!HasSelection())
            {
                _copiedAnnotations.Clear();
                _manager.CopyAnnotatedImageToClipboard();
                return;
            }

            _copiedAnnotations = _selectedItems
                .Select(item => new { Item = item, Data = GetAnnotationData(item.Element)?.Clone() })
                .Where(entry => entry.Data != null)
                .Select(entry => new ClipboardAnnotation
                {
                    Data = entry.Data!,
                    ImageSource = entry.Item.Element is System.Windows.Controls.Image image ? image.Source : null
                })
                .ToList();
        }

        private bool PasteCopiedSelection()
        {
            if (_copiedAnnotations.Count == 0)
                return false;

            var added = new List<(UIElement Element, Panel Canvas)>();
            var selections = new List<SelectionItem>();
            var nextClipboard = new List<ClipboardAnnotation>();

            foreach (var copied in _copiedAnnotations)
            {
                var data = copied.Data.Clone();
                OffsetAnnotation(data, 24, 24);
                var element = CreateElementFromAnnotation(data, copied.ImageSource);
                if (element == null)
                    continue;

                var targetLayer = GetTargetLayerForAnnotation(data);
                added.Add((element, targetLayer));
                selections.Add(new SelectionItem { Element = element, Layer = targetLayer });
                nextClipboard.Add(new ClipboardAnnotation { Data = data.Clone(), ImageSource = copied.ImageSource });
            }

            if (added.Count == 0)
                return false;

            ClearSelection();
            _commandManager.Execute(new AddAnnotationsCommand(added));
            SetSelection(selections);
            _copiedAnnotations = nextClipboard;
            return true;
        }

        private void DeleteSelection()
        {
            if (!HasSelection())
                return;

            var items = _selectedItems.Select(item => ((UIElement)item.Element, (Panel)item.Layer)).ToList();
            ClearSelection();
            _commandManager.Execute(new RemoveAnnotationsCommand(items));
        }

        private FrameworkElement CreateTextElement(AnnotationData data)
        {
            var block = new TextBlock
            {
                Text = data.Text,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(ParseColor(data.StrokeColorHex, Colors.White)),
                FontSize = data.FontSize,
                FontWeight = data.IsBold ? FontWeights.Bold : FontWeights.Normal,
                Effect = new DropShadowEffect { BlurRadius = 4, ShadowDepth = 0, Color = Colors.Black, Opacity = 0.8 }
            };
            var border = new Border
            {
                Background = Brushes.Transparent,
                Child = block,
                Width = Math.Max(120, data.Bounds.Width),
                Height = Math.Max(44, data.Bounds.Height),
                Tag = data,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(border, data.Bounds.X);
            Canvas.SetTop(border, data.Bounds.Y);
            return border;
        }

        private FrameworkElement? CreateElementFromAnnotation(AnnotationData data, ImageSource? imageSource = null)
        {
            switch (data.Tool)
            {
                case ToolMode.Text:
                    return CreateTextElement(data);
                case ToolMode.Rectangle:
                    var rect = new System.Windows.Shapes.Rectangle { Tag = data.Clone(), IsHitTestVisible = false };
                    ApplyAnnotationData(rect, data);
                    return rect;
                case ToolMode.Circle:
                    var ellipse = new System.Windows.Shapes.Ellipse { Tag = data.Clone(), IsHitTestVisible = false };
                    ApplyAnnotationData(ellipse, data);
                    return ellipse;
                case ToolMode.Orbit:
                    var orbit = new System.Windows.Shapes.Ellipse { Tag = data.Clone(), IsHitTestVisible = false };
                    ApplyAnnotationData(orbit, data);
                    return orbit;
                case ToolMode.Line:
                case ToolMode.Arrow:
                    var path = new Path { Tag = data.Clone(), IsHitTestVisible = false };
                    ApplyAnnotationData(path, data);
                    return path;
                case ToolMode.PastedImage when imageSource != null:
                    var image = new System.Windows.Controls.Image
                    {
                        Source = imageSource,
                        Stretch = Stretch.Fill,
                        Tag = data.Clone(),
                        IsHitTestVisible = false
                    };
                    ApplyAnnotationData(image, data);
                    return image;
                default:
                    return null;
            }
        }

        private AnnotationData? GetAnnotationData(FrameworkElement element) => element.Tag as AnnotationData;

        private Rect GetAnnotationBounds(AnnotationData data) => data.Tool is ToolMode.Line or ToolMode.Arrow ? GeometryHelper.GetRect(data.Start, data.End) : data.Bounds;

        private Canvas GetTargetLayerForAnnotation(AnnotationData data)
        {
            return data.Tool switch
            {
                ToolMode.Rectangle => RectangleLayer,
                ToolMode.Circle => CircleLayer,
                ToolMode.Orbit => OrbitLayer,
                ToolMode.Line => LineLayer,
                ToolMode.Arrow => ArrowLayer,
                _ => TextLayer
            };
        }

        private static void OffsetAnnotation(AnnotationData data, double dx, double dy)
        {
            if (data.Tool is ToolMode.Line or ToolMode.Arrow)
            {
                data.Start = new Point(data.Start.X + dx, data.Start.Y + dy);
                data.End = new Point(data.End.X + dx, data.End.Y + dy);
                data.Bounds = GeometryHelper.GetRect(data.Start, data.End);
                return;
            }

            data.Bounds = new Rect(data.Bounds.X + dx, data.Bounds.Y + dy, data.Bounds.Width, data.Bounds.Height);
        }

        private void ApplyTranslation(AnnotationData data, Vector delta)
        {
            if (data.Tool is ToolMode.Line or ToolMode.Arrow)
            {
                data.Start = new Point(data.Start.X + delta.X, data.Start.Y + delta.Y);
                data.End = new Point(data.End.X + delta.X, data.End.Y + delta.Y);
                data.Bounds = GeometryHelper.GetRect(data.Start, data.End);
            }
            else
            {
                data.Bounds = new Rect(data.Bounds.X + delta.X, data.Bounds.Y + delta.Y, data.Bounds.Width, data.Bounds.Height);
            }
        }

        private void ApplyResize(AnnotationData data, Rect newBounds)
        {
            if (data.Tool is ToolMode.Line or ToolMode.Arrow)
            {
                var old = GetAnnotationBounds(data);
                data.Start = GeometryHelper.ScalePoint(data.Start, old, newBounds);
                data.End = GeometryHelper.ScalePoint(data.End, old, newBounds);
                data.Bounds = GeometryHelper.GetRect(data.Start, data.End);
            }
            else
            {
                var old = data.Bounds;
                data.Bounds = newBounds;
                if (data.Tool == ToolMode.Text)
                {
                    double scale = old.Height < 1 ? 1.0 : newBounds.Height / old.Height;
                    data.FontSize = Math.Max(10, data.FontSize * scale);
                }
            }
        }

        private void ApplyAnnotationData(FrameworkElement element, AnnotationData data)
        {
            element.Tag = data.Clone();
            switch (data.Tool)
            {
                case ToolMode.Rectangle:
                case ToolMode.Circle:
                case ToolMode.Orbit:
                    var shape = (Shape)element;
                    ApplyShapeAppearance(shape, data);
                    Canvas.SetLeft(shape, data.Bounds.X);
                    Canvas.SetTop(shape, data.Bounds.Y);
                    shape.Width = Math.Max(1, data.Bounds.Width);
                    shape.Height = Math.Max(1, data.Bounds.Height);
                    break;
                case ToolMode.Line:
                    var line = (Path)element;
                    line.Stroke = new SolidColorBrush(ParseColor(data.StrokeColorHex, Colors.DodgerBlue));
                    line.StrokeThickness = data.StrokeThickness;
                    line.Data = GeometryHelper.CreateLineGeometry(data.Start, data.End);
                    break;
                case ToolMode.Arrow:
                    var arrow = (Path)element;
                    arrow.Fill = new SolidColorBrush(ParseColor(data.StrokeColorHex, Colors.DodgerBlue));
                    arrow.StrokeThickness = 0;
                    arrow.Data = GeometryHelper.CreateArrowGeometry(data.Start, data.End, data.StrokeThickness);
                    break;
                case ToolMode.Text:
                    var border = (Border)element;
                    Canvas.SetLeft(border, data.Bounds.X);
                    Canvas.SetTop(border, data.Bounds.Y);
                    border.Width = Math.Max(120, data.Bounds.Width);
                    border.Height = Math.Max(44, data.Bounds.Height);
                    if (border.Child is TextBlock tb)
                    {
                        tb.Text = data.Text;
                        tb.FontSize = data.FontSize;
                        tb.FontWeight = data.IsBold ? FontWeights.Bold : FontWeights.Normal;
                        tb.Foreground = new SolidColorBrush(ParseColor(data.StrokeColorHex, Colors.White));
                    }
                    break;
                case ToolMode.PastedImage:
                    var pasted = (System.Windows.Controls.Image)element;
                    Canvas.SetLeft(pasted, data.Bounds.X);
                    Canvas.SetTop(pasted, data.Bounds.Y);
                    pasted.Width = Math.Max(40, data.Bounds.Width);
                    pasted.Height = Math.Max(30, data.Bounds.Height);
                    break;
            }
        }

        private void ApplyShapeAppearance(Shape shape, AnnotationData data)
        {
            var stroke = new SolidColorBrush(ParseColor(data.StrokeColorHex, Colors.DodgerBlue));
            var fill = new SolidColorBrush(ParseColor(data.FillColorHex, Color.FromArgb(64, 0, 191, 255)));
            switch (data.FillMode)
            {
                case ShapeFillMode.FillOnly:
                    shape.Stroke = Brushes.Transparent;
                    shape.StrokeThickness = 0;
                    shape.Fill = fill;
                    break;
                case ShapeFillMode.FillAndOutline:
                    shape.Stroke = stroke;
                    shape.StrokeThickness = data.StrokeThickness;
                    shape.Fill = fill;
                    break;
                default:
                    shape.Stroke = stroke;
                    shape.StrokeThickness = data.StrokeThickness;
                    shape.Fill = Brushes.Transparent;
                    break;
            }
        }

        private static void UpdateAnnotationEndpoints(AnnotationData data, Point start, Point end)
        {
            data.Start = start;
            data.End = end;
            data.Bounds = GeometryHelper.GetRect(start, end);
        }

        private static bool AnnotationEquals(AnnotationData a, AnnotationData b)
        {
            return a.Tool == b.Tool
                && a.Bounds == b.Bounds
                && a.Start == b.Start
                && a.End == b.End
                && a.Text == b.Text
                && Math.Abs(a.FontSize - b.FontSize) < 0.1
                && a.IsBold == b.IsBold
                && a.StrokeColorHex == b.StrokeColorHex
                && a.FillColorHex == b.FillColorHex
                && Math.Abs(a.StrokeThickness - b.StrokeThickness) < 0.1
                && a.FillMode == b.FillMode;
        }

        private void ScheduleFadeForElement(FrameworkElement element, Panel parent)
        {
            if (!_settings.CurrentSettings.EnableFadeOut || _settings.CurrentSettings.FadeOutSeconds <= 0)
                return;

            element.BeginAnimation(OpacityProperty, null);
            var animation = new DoubleAnimation(1.0, 0.0, TimeSpan.FromSeconds(_settings.CurrentSettings.FadeOutSeconds)) { FillBehavior = FillBehavior.HoldEnd };
            animation.Completed += (_, _) =>
            {
                if (IsSelected(element))
                    ClearSelection();

                if (parent.Children.Contains(element))
                    parent.Children.Remove(element);
            };
            element.BeginAnimation(OpacityProperty, animation);
        }

        private void ScheduleFadeForStroke(InkCanvas canvas, Stroke stroke)
        {
            if (!_settings.CurrentSettings.EnableFadeOut || _settings.CurrentSettings.FadeOutSeconds <= 0)
                return;

            var original = CloneDrawingAttributes(stroke.DrawingAttributes);
            var started = DateTime.UtcNow;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            timer.Tick += (_, _) =>
            {
                if (!canvas.Strokes.Contains(stroke))
                {
                    timer.Stop();
                    return;
                }

                double progress = Math.Clamp((DateTime.UtcNow - started).TotalSeconds / _settings.CurrentSettings.FadeOutSeconds, 0, 1);
                var attrs = CloneDrawingAttributes(original);
                attrs.Color = Color.FromArgb((byte)(original.Color.A * (1 - progress)), original.Color.R, original.Color.G, original.Color.B);
                stroke.DrawingAttributes = attrs;
                if (progress >= 1)
                {
                    timer.Stop();
                    canvas.Strokes.Remove(stroke);
                }
            };
            timer.Start();
        }

        private void ApplyColor(Color color)
        {
            switch (_manager.CurrentToolMode)
            {
                case ToolMode.Pen:
                    _currentPenColor = color;
                    _settings.CurrentSettings.PenColorHex = color.ToString();
                    break;
                case ToolMode.Highlighter:
                    var hi = ParseColor(_settings.CurrentSettings.HighlighterColorHex, Color.FromArgb(128, 255, 255, 0));
                    _settings.CurrentSettings.HighlighterColorHex = Color.FromArgb(hi.A == 0 ? (byte)128 : hi.A, color.R, color.G, color.B).ToString();
                    break;
                case ToolMode.Text:
                    _currentTextColor = color;
                    _settings.CurrentSettings.TextColorHex = color.ToString();
                    if (_textEditor != null)
                        _textEditor.Foreground = new SolidColorBrush(color);
                    break;
                case ToolMode.Arrow:
                case ToolMode.Rectangle:
                case ToolMode.Circle:
                case ToolMode.Line:
                case ToolMode.Orbit:
                    _currentShapeColor = color;
                    _settings.CurrentSettings.ShapeColorHex = color.ToString();
                    break;
            }

            RefreshInkSettings();
            UpdateCurrentColorHud();
        }

        private void AdjustThickness(double delta)
        {
            var mode = _manager.CurrentToolMode;
            if (mode == ToolMode.Pen) _settings.CurrentSettings.PenThickness = Math.Clamp(_settings.CurrentSettings.PenThickness + delta, 1, 60);
            else if (mode == ToolMode.Highlighter) _settings.CurrentSettings.HighlighterThickness = Math.Clamp(_settings.CurrentSettings.HighlighterThickness + delta, 1, 100);
            else if (mode == ToolMode.Text) _settings.CurrentSettings.TextFontSize = Math.Clamp(_settings.CurrentSettings.TextFontSize + delta, 10, 120);
            else if (mode is ToolMode.Arrow or ToolMode.Rectangle or ToolMode.Circle or ToolMode.Orbit or ToolMode.Line) _settings.CurrentSettings.ShapeThickness = Math.Clamp(_settings.CurrentSettings.ShapeThickness + delta, 1, 60);
            RefreshInkSettings();
            UpdateCurrentColorHud();
        }

        public void ClearAnnotations() { CancelPendingTextEditor(); ClearSelection(); _commandManager.Execute(new ClearAnnotationsCommand(_shapeLayers.Values, _inkLayers.Values)); }
        public void Undo() { CancelPendingTextEditor(); ClearSelection(); _commandManager.Undo(); }
        public void Redo() { CancelPendingTextEditor(); ClearSelection(); _commandManager.Redo(); }

        public void UpdateHudKeepState(bool keepOn)
        {
            var s = _settings.CurrentSettings;
            KeepStateText.Text = keepOn ? $"Keep: ON  ({s.KeyKeepToggle})" : $"Keep: OFF ({s.KeyKeepToggle})";
        }

        private void UpdateLayerPriorityHud()
        {
            LayerPriorityText.Text = _manager.CurrentToolMode is ToolMode.Neutral or ToolMode.Selection or ToolMode.Eraser or ToolMode.Spotlight
                ? "Layer: n/a"
                : $"Layer: {_manager.GetLayerPriority(_manager.CurrentToolMode)}  (Alt+[ / Alt+])";
        }

        private void UpdateCurrentColorHud()
        {
            if (_manager.IsZoomActive)
            {
                CurrentColorText.Text = $"Zoom: {_manager.ZoomFactor:F1}x  Wheel to adjust";
                return;
            }

            CurrentColorText.Text = _manager.CurrentToolMode switch
            {
                ToolMode.Neutral => "Color: n/a",
                ToolMode.Pen => $"Color: {_currentPenColor}",
                ToolMode.Highlighter => $"Color: {_settings.CurrentSettings.HighlighterColorHex}",
                ToolMode.Text => $"Color: {_currentTextColor}  Size: {_settings.CurrentSettings.TextFontSize:F0}",
                ToolMode.Arrow or ToolMode.Rectangle or ToolMode.Circle or Models.ToolMode.Orbit or ToolMode.Line => $"Color: {_currentShapeColor}",
                ToolMode.Spotlight => $"Spotlight: {_settings.CurrentSettings.SpotlightRadius:F0}px",
                _ => "Color: n/a"
            };
        }

        private void UpdateHudShortcuts()
        {
            var s = _settings.CurrentSettings;
            HudInfoKeys.Text = $"{s.KeySelection}:Sel | {s.KeyPen}:Pen | {s.KeyHighlighter}:Hi | {s.KeyText}:Text | {s.KeyArrow}:Arr | {s.KeyRectangle}:Rect | {s.KeyCircle}:Circ | {s.KeyLine}:Line | {s.KeyEraser}:Erase | {s.KeySpotlight}:Spot | {s.KeyZoomSnapshot}:ZoomSnap | {s.KeyZoomLive}:ZoomLive | {s.KeyHudToggle}:HUD";
            HudInfoShortcuts.Text = _manager.IsZoomActive
                ? $"Wheel:Zoom | Esc:Neutral | Ctrl+{s.KeyUndo}:Undo | Ctrl+{s.KeyRedo}:Redo | Ctrl+C | Ctrl+{s.KeyPaste}:Paste | {s.KeyHudToggle}:HUD"
                : $"Esc:Neutral/Close | Ctrl+{s.KeyUndo}:Undo | Ctrl+{s.KeyRedo}:Redo | Ctrl+C | Ctrl+{s.KeyPaste}:Paste | Ctrl+Shift+S | {s.KeyHudToggle}:HUD";
        }
    }
}
