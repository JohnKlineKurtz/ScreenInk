using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenInk.Models;
using ScreenInk.Services;
using WinForms = System.Windows.Forms;
using Point = System.Windows.Point;

namespace ScreenInk
{
    public partial class OverlayWindow
    {
        public SessionMonitorData ExportSessionMonitor(Dictionary<string, byte[]> assets)
        {
            CommitPendingTextEditor();

            var dpi = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice ?? Matrix.Identity;
            var monitor = new SessionMonitorData
            {
                DeviceName = _screen.DeviceName,
                Bounds = ToSessionRect(_screen.Bounds),
                WorkingArea = ToSessionRect(_screen.WorkingArea),
                Primary = _screen.Primary,
                DpiScaleX = dpi.M11 == 0 ? 1.0 : dpi.M11,
                DpiScaleY = dpi.M22 == 0 ? 1.0 : dpi.M22,
                Layers = new SessionLayerData
                {
                    PenInkBase64 = SessionInkSerializer.ToBase64(PenCanvas.Strokes),
                    HighlighterInkBase64 = SessionInkSerializer.ToBase64(HighlighterCanvas.Strokes)
                }
            };

            foreach (var pair in _shapeLayers)
            {
                var layerName = pair.Key.ToString();
                for (int i = 0; i < pair.Value.Children.Count; i++)
                {
                    if (pair.Value.Children[i] is not FrameworkElement element)
                        continue;

                    var data = GetAnnotationData(element);
                    if (data == null)
                        continue;

                    var annotation = ToSessionAnnotation(data, layerName, i);
                    if (data.Tool == ToolMode.PastedImage && element is System.Windows.Controls.Image image && image.Source != null)
                    {
                        var assetRef = $"assets/{Guid.NewGuid():N}.png";
                        assets[assetRef] = EncodeImageSource(image.Source);
                        annotation.AssetRef = assetRef;
                    }

                    monitor.Layers.Annotations.Add(annotation);
                }
            }

            return monitor;
        }

        public void ImportSessionMonitor(SessionMonitorData monitor, Func<string, ImageSource?> loadImage)
        {
            ClearAnnotationsForSessionLoad();

            PenCanvas.Strokes = SessionInkSerializer.FromBase64(monitor.Layers.PenInkBase64);
            HighlighterCanvas.Strokes = SessionInkSerializer.FromBase64(monitor.Layers.HighlighterInkBase64);

            foreach (var annotation in monitor.Layers.Annotations.OrderBy(a => a.Layer).ThenBy(a => a.Order))
            {
                var data = ToAnnotationData(annotation);
                ImageSource? imageSource = null;
                if (data.Tool == ToolMode.PastedImage)
                {
                    if (string.IsNullOrWhiteSpace(annotation.AssetRef))
                        continue;

                    imageSource = loadImage(annotation.AssetRef);
                    if (imageSource == null)
                        continue;
                }

                var element = CreateElementFromAnnotation(data, imageSource);
                if (element == null)
                    continue;

                var target = GetTargetLayerForSessionAnnotation(annotation, data);
                target.Children.Add(element);
            }

            _commandManager.ClearHistory();
        }

        public SessionMonitorData GetCurrentMonitorMetadata()
        {
            var dpi = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice ?? Matrix.Identity;
            return new SessionMonitorData
            {
                DeviceName = _screen.DeviceName,
                Bounds = ToSessionRect(_screen.Bounds),
                WorkingArea = ToSessionRect(_screen.WorkingArea),
                Primary = _screen.Primary,
                DpiScaleX = dpi.M11 == 0 ? 1.0 : dpi.M11,
                DpiScaleY = dpi.M22 == 0 ? 1.0 : dpi.M22
            };
        }

        private void ClearAnnotationsForSessionLoad()
        {
            CancelPendingTextEditor();
            ClearSelection();
            HideMarqueeSelection();
            EndStraightInkPreview();
            foreach (var layer in _shapeLayers.Values)
                layer.Children.Clear();

            foreach (var canvas in _inkLayers.Values)
                canvas.Strokes.Clear();

            _commandManager.ClearHistory();
        }

        private Canvas GetTargetLayerForSessionAnnotation(SessionAnnotationData annotation, AnnotationData data)
        {
            if (Enum.TryParse<ToolMode>(annotation.Layer, out var layerTool) && _shapeLayers.TryGetValue(layerTool, out var layer))
                return layer;

            return GetTargetLayerForAnnotation(data);
        }

        private static SessionAnnotationData ToSessionAnnotation(AnnotationData data, string layer, int order)
        {
            return new SessionAnnotationData
            {
                Tool = data.Tool,
                Layer = layer,
                Order = order,
                Bounds = ToSessionRect(data.Bounds),
                Start = ToSessionPoint(data.Start),
                End = ToSessionPoint(data.End),
                Text = data.Text,
                FontSize = data.FontSize,
                IsBold = data.IsBold,
                StrokeColorHex = data.StrokeColorHex,
                FillColorHex = data.FillColorHex,
                StrokeThickness = data.StrokeThickness,
                FillMode = data.FillMode
            };
        }

        private static AnnotationData ToAnnotationData(SessionAnnotationData annotation)
        {
            return new AnnotationData
            {
                Tool = annotation.Tool,
                Bounds = ToWpfRect(annotation.Bounds),
                Start = ToWpfPoint(annotation.Start),
                End = ToWpfPoint(annotation.End),
                Text = annotation.Text,
                FontSize = annotation.FontSize,
                IsBold = annotation.IsBold,
                StrokeColorHex = annotation.StrokeColorHex,
                FillColorHex = annotation.FillColorHex,
                StrokeThickness = annotation.StrokeThickness,
                FillMode = annotation.FillMode
            };
        }

        private static SessionRectData ToSessionRect(System.Drawing.Rectangle rect)
        {
            return new SessionRectData(rect.X, rect.Y, rect.Width, rect.Height);
        }

        private static SessionRectData ToSessionRect(Rect rect)
        {
            return new SessionRectData(rect.X, rect.Y, rect.Width, rect.Height);
        }

        private static Rect ToWpfRect(SessionRectData rect)
        {
            return new Rect(rect.X, rect.Y, rect.Width, rect.Height);
        }

        private static SessionPointData ToSessionPoint(Point point)
        {
            return new SessionPointData(point.X, point.Y);
        }

        private static Point ToWpfPoint(SessionPointData point)
        {
            return new Point(point.X, point.Y);
        }

        private static byte[] EncodeImageSource(ImageSource source)
        {
            BitmapSource bitmap;
            if (source is BitmapSource bitmapSource)
            {
                bitmap = bitmapSource;
            }
            else
            {
                var width = Math.Max(1, (int)Math.Ceiling(source.Width));
                var height = Math.Max(1, (int)Math.Ceiling(source.Height));
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                    dc.DrawImage(source, new Rect(0, 0, width, height));

                var rendered = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                rendered.Render(visual);
                bitmap = rendered;
            }

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            return stream.ToArray();
        }

        public static ImageSource LoadPngImage(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
    }
}
