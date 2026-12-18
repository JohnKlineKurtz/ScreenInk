using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ScreenInk.Helpers;
using ScreenInk.Models;
using ScreenInk.Services;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace ScreenInk
{
    public partial class OverlayWindow
    {
        private bool HasSelection() => _selectedItems.Count > 0;

        private void BeginShapeDraw(Point point, MouseButtonEventArgs e)
        {
            if (!_shapeLayers.TryGetValue(_manager.CurrentToolMode, out var targetLayer))
                return;

            _dragStart = e.GetPosition(targetLayer);
            _currentShapeLayer = targetLayer;
            _isDrawingShape = true;
            InputCanvas.CaptureMouse();
            double thickness = _settings.CurrentSettings.ShapeThickness;
            switch (_manager.CurrentToolMode)
            {
                case ToolMode.Arrow:
                    _currentShape = new Path
                    {
                        Fill = new SolidColorBrush(_currentShapeColor),
                        StrokeThickness = 0,
                        Data = GeometryHelper.CreateArrowGeometry(_dragStart, _dragStart, thickness),
                        Tag = new AnnotationData { Tool = ToolMode.Arrow, Start = _dragStart, End = _dragStart, StrokeColorHex = _currentShapeColor.ToString(), StrokeThickness = thickness }
                    };
                    break;
                case ToolMode.Line:
                    _currentShape = new Path
                    {
                        Stroke = new SolidColorBrush(_currentShapeColor),
                        StrokeThickness = thickness,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        StrokeLineJoin = PenLineJoin.Round,
                        Fill = Brushes.Transparent,
                        Tag = new AnnotationData { Tool = ToolMode.Line, Start = _dragStart, End = _dragStart, StrokeColorHex = _currentShapeColor.ToString(), StrokeThickness = thickness }
                    };
                    break;
                case ToolMode.Rectangle:
                    _currentShape = new Rectangle { Tag = CreateShapeData(ToolMode.Rectangle, new Rect(_dragStart, _dragStart), thickness) };
                    ApplyShapeAppearance(_currentShape, (AnnotationData)_currentShape.Tag);
                    Canvas.SetLeft(_currentShape, _dragStart.X);
                    Canvas.SetTop(_currentShape, _dragStart.Y);
                    break;
                case ToolMode.Circle:
                    _currentShape = new Ellipse { Tag = CreateShapeData(ToolMode.Circle, new Rect(_dragStart, _dragStart), thickness) };
                    ApplyShapeAppearance(_currentShape, (AnnotationData)_currentShape.Tag);
                    Canvas.SetLeft(_currentShape, _dragStart.X);
                    Canvas.SetTop(_currentShape, _dragStart.Y);
                    break;
                case ToolMode.Orbit:
                    _currentShape = new Ellipse { Tag = CreateShapeData(ToolMode.Orbit, new Rect(_dragStart, _dragStart), thickness) };
                    ApplyShapeAppearance(_currentShape, (AnnotationData)_currentShape.Tag);
                    Canvas.SetLeft(_currentShape, _dragStart.X);
                    Canvas.SetTop(_currentShape, _dragStart.Y);
                    break;
            }

            if (_currentShape != null)
                targetLayer.Children.Add(_currentShape);
        }

        private AnnotationData CreateShapeData(ToolMode tool, Rect bounds, double thickness)
        {
            return new AnnotationData
            {
                Tool = tool,
                Bounds = bounds,
                StrokeColorHex = _currentShapeColor.ToString(),
                FillColorHex = ParseColor(_settings.CurrentSettings.ShapeFillColorHex, Color.FromArgb(64, 0, 191, 255)).ToString(),
                StrokeThickness = thickness,
                FillMode = _settings.CurrentSettings.ShapeFillMode
            };
        }

        private void UpdateShapeDraw(Point point)
        {
            if (!_isDrawingShape || _currentShape == null || _currentShapeLayer == null)
                return;

            var rawPoint = Mouse.GetPosition(_currentShapeLayer);
            bool shiftHeld = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            var drawPoint = shiftHeld && (_manager.CurrentToolMode == ToolMode.Line || _manager.CurrentToolMode == ToolMode.Arrow)
                ? GeometryHelper.SnapAngle(_dragStart, rawPoint)
                : rawPoint;

            switch (_manager.CurrentToolMode)
            {
                case ToolMode.Arrow:
                    ((Path)_currentShape).Data = GeometryHelper.CreateArrowGeometry(_dragStart, drawPoint, _settings.CurrentSettings.ShapeThickness);
                    UpdateAnnotationEndpoints((AnnotationData)_currentShape.Tag, _dragStart, drawPoint);
                    break;
                case ToolMode.Line:
                    ((Path)_currentShape).Data = GeometryHelper.CreateLineGeometry(_dragStart, drawPoint);
                    UpdateAnnotationEndpoints((AnnotationData)_currentShape.Tag, _dragStart, drawPoint);
                    break;
                case ToolMode.Rectangle:
                    var rect = GeometryHelper.GetRect(_dragStart, drawPoint);
                    Canvas.SetLeft(_currentShape, rect.X);
                    Canvas.SetTop(_currentShape, rect.Y);
                    _currentShape.Width = rect.Width;
                    _currentShape.Height = rect.Height;
                    ((AnnotationData)_currentShape.Tag).Bounds = rect;
                    break;
                case ToolMode.Circle:
                    var circle = GeometryHelper.GetPerfectCircleRect(_dragStart, drawPoint);
                    Canvas.SetLeft(_currentShape, circle.X);
                    Canvas.SetTop(_currentShape, circle.Y);
                    _currentShape.Width = circle.Width;
                    _currentShape.Height = circle.Height;
                    ((AnnotationData)_currentShape.Tag).Bounds = circle;
                    break;
                case ToolMode.Orbit:
                    var orbit = GeometryHelper.GetRect(_dragStart, drawPoint);
                    Canvas.SetLeft(_currentShape, orbit.X);
                    Canvas.SetTop(_currentShape, orbit.Y);
                    _currentShape.Width = orbit.Width;
                    _currentShape.Height = orbit.Height;
                    ((AnnotationData)_currentShape.Tag).Bounds = orbit;
                    break;
            }
        }

        private void CompleteShapeDraw(MouseButtonEventArgs e)
        {
            if (!_isDrawingShape || _currentShape == null || _currentShapeLayer == null || e.ChangedButton != MouseButton.Left)
                return;

            _commandManager.Execute(new AddAnnotationCommand(_currentShape, _currentShapeLayer));
            ScheduleFadeForElement(_currentShape, _currentShapeLayer);
            _currentShape = null;
            _currentShapeLayer = null;
            _isDrawingShape = false;
            InputCanvas.ReleaseMouseCapture();
        }

        private bool TryEraseAt(Point pos) => TryEraseShapeAt(pos) || TryEraseInkAt(pos);

        private bool TryEraseShapeAt(Point pos)
        {
            foreach (var pair in _shapeLayers.OrderByDescending(layer => _manager.GetLayerPriority(layer.Key)))
            {
                for (int i = pair.Value.Children.Count - 1; i >= 0; i--)
                {
                    if (pair.Value.Children[i] is not FrameworkElement child || !HitTestElement(child, pos))
                        continue;

                    if (IsSelected(child))
                        ClearSelection();

                    _commandManager.Execute(new RemoveAnnotationCommand(child, pair.Value));
                    return true;
                }
            }

            return false;
        }

        private bool TryEraseInkAt(Point pos)
        {
            foreach (var pair in _inkLayers.OrderByDescending(layer => _manager.GetLayerPriority(layer.Key)))
            {
                var before = new StrokeCollection(pair.Value.Strokes);
                for (int i = pair.Value.Strokes.Count - 1; i >= 0; i--)
                {
                    if (!pair.Value.Strokes[i].HitTest(pos, EraseTolerance))
                        continue;

                    _suppressInkEvents = true;
                    pair.Value.Strokes.RemoveAt(i);
                    _suppressInkEvents = false;
                    _commandManager.RecordExternal(new InkStrokeCommand(pair.Value, before, new StrokeCollection(pair.Value.Strokes)));
                    return true;
                }
            }

            return false;
        }

        private void BeginSelectionAction(Point point)
        {
            CommitPendingTextEditor();

            if (HasSelection() && IsPointOnResizeHandle(point))
            {
                if (_selectedItems.Count == 1 || (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    _isResizingSelection = true;
                    _selectionBeforeEdit = CaptureSelectionSnapshot();
                    _selectionBoundsBeforeEdit = GetSelectionBounds();
                    _selectionDragStart = point;
                    InputCanvas.CaptureMouse();
                }
                return;
            }

            var hit = HitTestSelectableElement(point);
            if (hit == null)
            {
                ClearSelection();
                BeginMarqueeSelection(point);
                return;
            }

            if (!IsSelected(hit.Element))
                SelectElement(hit.Element, hit.Layer);

            _isMovingSelection = true;
            _selectionBeforeEdit = CaptureSelectionSnapshot();
            _selectionBoundsBeforeEdit = GetSelectionBounds();
            _selectionDragStart = point;
            InputCanvas.CaptureMouse();
        }

        private void UpdateSelectionAction(Point point)
        {
            if (_isDrawingMarquee)
            {
                UpdateMarqueeSelection(point);
                return;
            }

            if (!HasSelection() || _selectionBeforeEdit == null)
                return;

            if (_isMovingSelection)
            {
                var delta = point - _selectionDragStart;
                foreach (var item in _selectedItems)
                {
                    var moved = _selectionBeforeEdit[item.Element].Clone();
                    ApplyTranslation(moved, delta);
                    ApplyAnnotationData(item.Element, moved);
                }
                UpdateSelectionVisual();
            }
            else if (_isResizingSelection)
            {
                if (_selectedItems.Count == 1 && _primarySelection != null)
                {
                    var resized = _selectionBeforeEdit[_primarySelection.Element].Clone();
                    var origin = GetAnnotationBounds(_selectionBeforeEdit[_primarySelection.Element]);
                    var target = new Rect(origin.X, origin.Y, Math.Max(MinResizeSize, point.X - origin.X), Math.Max(MinResizeSize, point.Y - origin.Y));
                    ApplyResize(resized, GeometryHelper.NormalizeRect(target));
                    ApplyAnnotationData(_primarySelection.Element, resized);
                    UpdateSelectionVisual();
                }
                else if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    var target = new Rect(
                        _selectionBoundsBeforeEdit.X,
                        _selectionBoundsBeforeEdit.Y,
                        Math.Max(MinResizeSize, point.X - _selectionBoundsBeforeEdit.X),
                        Math.Max(MinResizeSize, point.Y - _selectionBoundsBeforeEdit.Y));
                    ApplyGroupResize(GeometryHelper.NormalizeRect(target));
                    UpdateSelectionVisual();
                }
            }
        }

        private void EndSelectionAction()
        {
            if (_isDrawingMarquee)
            {
                CompleteMarqueeSelection();
                return;
            }

            if (!_isMovingSelection && !_isResizingSelection)
                return;

            InputCanvas.ReleaseMouseCapture();
            _isMovingSelection = false;
            _isResizingSelection = false;
            if (_selectionBeforeEdit == null)
                return;

            var before = _selectionBeforeEdit.ToDictionary(pair => pair.Key, pair => pair.Value.Clone());
            var after = CaptureSelectionSnapshot();
            _selectionBeforeEdit = null;
            if (after.Count == 0 || SelectionSnapshotsEqual(before, after))
                return;

            _commandManager.RecordExternal(new DelegateCommand(
                () => ApplySelectionSnapshot(after),
                () => ApplySelectionSnapshot(before)));
        }

        private void ApplyGroupResize(Rect targetBounds)
        {
            if (_selectionBeforeEdit == null)
                return;

            foreach (var item in _selectedItems)
            {
                var resized = _selectionBeforeEdit[item.Element].Clone();
                var oldBounds = GetAnnotationBounds(_selectionBeforeEdit[item.Element]);
                var scaledBounds = GeometryHelper.ScaleRect(oldBounds, _selectionBoundsBeforeEdit, targetBounds);
                ApplyResize(resized, scaledBounds);
                ApplyAnnotationData(item.Element, resized);
            }
        }

        private Dictionary<FrameworkElement, AnnotationData> CaptureSelectionSnapshot()
        {
            var snapshot = new Dictionary<FrameworkElement, AnnotationData>();
            foreach (var item in _selectedItems)
            {
                var data = GetAnnotationData(item.Element);
                if (data != null)
                    snapshot[item.Element] = data.Clone();
            }
            return snapshot;
        }

        private void ApplySelectionSnapshot(Dictionary<FrameworkElement, AnnotationData> snapshot)
        {
            foreach (var pair in snapshot)
                ApplyAnnotationData(pair.Key, pair.Value.Clone());

            UpdateSelectionVisual();
        }

        private static bool SelectionSnapshotsEqual(Dictionary<FrameworkElement, AnnotationData> before, Dictionary<FrameworkElement, AnnotationData> after)
        {
            if (before.Count != after.Count)
                return false;

            foreach (var pair in before)
            {
                if (!after.TryGetValue(pair.Key, out var afterData))
                    return false;

                if (!AnnotationEquals(pair.Value, afterData))
                    return false;
            }

            return true;
        }

        private void BeginMarqueeSelection(Point point)
        {
            _isDrawingMarquee = true;
            _marqueeStart = point;
            InputCanvas.CaptureMouse();
            MarqueeSelectionBox.Visibility = Visibility.Visible;
            Canvas.SetLeft(MarqueeSelectionBox, point.X);
            Canvas.SetTop(MarqueeSelectionBox, point.Y);
            MarqueeSelectionBox.Width = 0;
            MarqueeSelectionBox.Height = 0;
        }

        private void UpdateMarqueeSelection(Point point)
        {
            var rect = GeometryHelper.GetRect(_marqueeStart, point);
            Canvas.SetLeft(MarqueeSelectionBox, rect.X);
            Canvas.SetTop(MarqueeSelectionBox, rect.Y);
            MarqueeSelectionBox.Width = rect.Width;
            MarqueeSelectionBox.Height = rect.Height;
        }

        private void CompleteMarqueeSelection()
        {
            InputCanvas.ReleaseMouseCapture();
            _isDrawingMarquee = false;
            var selectionRect = new Rect(Canvas.GetLeft(MarqueeSelectionBox), Canvas.GetTop(MarqueeSelectionBox), MarqueeSelectionBox.Width, MarqueeSelectionBox.Height);
            HideMarqueeSelection();
            if (selectionRect.Width < 2 && selectionRect.Height < 2)
            {
                ClearSelection();
                return;
            }

            var selected = new List<SelectionItem>();
            foreach (var pair in _shapeLayers.OrderByDescending(layer => _manager.GetLayerPriority(layer.Key)))
            {
                for (int i = pair.Value.Children.Count - 1; i >= 0; i--)
                {
                    if (pair.Value.Children[i] is not FrameworkElement child)
                        continue;

                    var data = GetAnnotationData(child);
                    if (data == null)
                        continue;

                    if (selectionRect.IntersectsWith(GetAnnotationBounds(data)))
                        selected.Add(new SelectionItem { Element = child, Layer = pair.Value });
                }
            }

            SetSelection(selected);
        }

        private void HideMarqueeSelection()
        {
            MarqueeSelectionBox.Visibility = Visibility.Collapsed;
            MarqueeSelectionBox.Width = 0;
            MarqueeSelectionBox.Height = 0;
        }

        private bool IsSelected(FrameworkElement element) => _selectedItems.Any(item => ReferenceEquals(item.Element, element));

        private void SelectElement(FrameworkElement element, Canvas layer)
        {
            SetSelection(new[] { new SelectionItem { Element = element, Layer = layer } });
        }

        private void SetSelection(IEnumerable<SelectionItem> items)
        {
            _selectedItems.Clear();
            foreach (var item in items)
            {
                if (_selectedItems.Any(existing => ReferenceEquals(existing.Element, item.Element)))
                    continue;

                _selectedItems.Add(item);
            }

            _primarySelection = _selectedItems.LastOrDefault();
            UpdateSelectionVisual();
        }

        private void ClearSelection()
        {
            _selectedItems.Clear();
            _primarySelection = null;
            _selectionBeforeEdit = null;
            _isMovingSelection = false;
            _isResizingSelection = false;
            _isDrawingMarquee = false;
            SelectionBorder.Visibility = Visibility.Collapsed;
            ResizeHandle.Visibility = Visibility.Collapsed;
            HideMarqueeSelection();
        }

        private Rect GetSelectionBounds()
        {
            if (_selectedItems.Count == 0)
                return Rect.Empty;

            Rect bounds = Rect.Empty;
            foreach (var item in _selectedItems)
            {
                var data = GetAnnotationData(item.Element);
                if (data == null)
                    continue;

                bounds = bounds.IsEmpty ? GetAnnotationBounds(data) : Rect.Union(bounds, GetAnnotationBounds(data));
            }

            return bounds;
        }

        private void UpdateSelectionVisual()
        {
            if (!HasSelection())
            {
                SelectionBorder.Visibility = Visibility.Collapsed;
                ResizeHandle.Visibility = Visibility.Collapsed;
                return;
            }

            var bounds = GetSelectionBounds();
            SelectionBorder.Visibility = Visibility.Visible;
            ResizeHandle.Visibility = Visibility.Visible;
            Canvas.SetLeft(SelectionBorder, bounds.X - 3);
            Canvas.SetTop(SelectionBorder, bounds.Y - 3);
            SelectionBorder.Width = Math.Max(6, bounds.Width + 6);
            SelectionBorder.Height = Math.Max(6, bounds.Height + 6);
            Canvas.SetLeft(ResizeHandle, bounds.Right - (SelectionHandleSize / 2));
            Canvas.SetTop(ResizeHandle, bounds.Bottom - (SelectionHandleSize / 2));
        }

        private bool IsPointOnResizeHandle(Point point)
        {
            if (ResizeHandle.Visibility != Visibility.Visible)
                return false;

            var rect = new Rect(Canvas.GetLeft(ResizeHandle) - 4, Canvas.GetTop(ResizeHandle) - 4, SelectionHandleSize + 8, SelectionHandleSize + 8);
            return rect.Contains(point);
        }

        private SelectionItem? HitTestSelectableElement(Point pos)
        {
            foreach (var pair in _shapeLayers.OrderByDescending(layer => _manager.GetLayerPriority(layer.Key)))
            {
                for (int i = pair.Value.Children.Count - 1; i >= 0; i--)
                {
                    if (pair.Value.Children[i] is FrameworkElement child && HitTestElement(child, pos))
                        return new SelectionItem { Element = child, Layer = pair.Value };
                }
            }

            return null;
        }

        private static bool HitTestElement(FrameworkElement child, Point pos)
        {
            if (child is Path path && path.Data != null)
            {
                if (path.Data.FillContains(pos))
                    return true;

                return path.Data.GetWidenedPathGeometry(new Pen(Brushes.Black, Math.Max(path.StrokeThickness, EraseTolerance * 1.5))).FillContains(pos);
            }

            double left = Canvas.GetLeft(child);
            if (double.IsNaN(left))
                left = 0;

            double top = Canvas.GetTop(child);
            if (double.IsNaN(top))
                top = 0;

            return new Rect(left - 6, top - 6, Math.Max(child.Width, child.ActualWidth) + 12, Math.Max(child.Height, child.ActualHeight) + 12).Contains(pos);
        }
    }
}
