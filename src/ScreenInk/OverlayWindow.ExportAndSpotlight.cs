using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MediaColor = System.Windows.Media.Color;
using MediaMouse = System.Windows.Input.Mouse;
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingGraphics = System.Drawing.Graphics;
using DrawingPoint = System.Drawing.Point;
using DrawingPixelFormat = System.Drawing.Imaging.PixelFormat;
using Point = System.Windows.Point;

namespace ScreenInk
{
    public partial class OverlayWindow
    {
        private void ShowSpotlight(Point center)
        {
            if (!_isActive || _manager.CurrentToolMode != ScreenInk.Models.ToolMode.Spotlight) { HideSpotlight(); return; }
            double radius = Math.Max(40, _settings.CurrentSettings.SpotlightRadius);
            byte opacity = (byte)Math.Clamp(_settings.CurrentSettings.SpotlightOpacity * 255.0, 32, 230);
            SpotlightMask.Fill = new SolidColorBrush(MediaColor.FromArgb(opacity, 0, 0, 0));
            SpotlightMask.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, Width, Height)), new EllipseGeometry(center, radius, radius));
            SpotlightMask.Visibility = Visibility.Visible;
        }

        private void HideSpotlight()
        {
            SpotlightMask.Visibility = Visibility.Collapsed;
            SpotlightMask.Data = null;
        }

        private void AdjustSpotlightSize(double delta)
        {
            _settings.CurrentSettings.SpotlightRadius = Math.Clamp(_settings.CurrentSettings.SpotlightRadius + delta, 40, 500);
            ShowSpotlight(MediaMouse.GetPosition(RootGrid));
        }

        public BitmapSource? RenderAnnotatedBitmap(bool includeLiveBackground)
        {
            CommitPendingTextEditor();
            var hudVis = HudBorder.Visibility;
            var selectionVis = SelectionCanvas.Visibility;
            var previewVis = PreviewCanvas.Visibility;
            var inputVis = InputCanvas.Visibility;
            HudBorder.Visibility = Visibility.Collapsed;
            SelectionCanvas.Visibility = Visibility.Collapsed;
            PreviewCanvas.Visibility = Visibility.Collapsed;
            InputCanvas.Visibility = Visibility.Collapsed;
            UpdateLayout();
            try
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    if (FrozenBackgroundImage.Source is BitmapSource frozen) dc.DrawImage(frozen, new Rect(0, 0, _screen.Bounds.Width, _screen.Bounds.Height));
                    else if (includeLiveBackground)
                    {
                        var live = CaptureMonitorBitmap();
                        if (live != null) dc.DrawImage(live, new Rect(0, 0, _screen.Bounds.Width, _screen.Bounds.Height));
                    }
                    var overlay = new RenderTargetBitmap(_screen.Bounds.Width, _screen.Bounds.Height, 96, 96, PixelFormats.Pbgra32);
                    overlay.Render(PresentationRoot);
                    dc.DrawImage(overlay, new Rect(0, 0, _screen.Bounds.Width, _screen.Bounds.Height));
                }
                var composite = new RenderTargetBitmap(_screen.Bounds.Width, _screen.Bounds.Height, 96, 96, PixelFormats.Pbgra32);
                composite.Render(visual);
                composite.Freeze();
                return composite;
            }
            finally
            {
                HudBorder.Visibility = hudVis;
                SelectionCanvas.Visibility = selectionVis;
                PreviewCanvas.Visibility = previewVis;
                InputCanvas.Visibility = inputVis;
            }
        }

        private BitmapSource? CaptureMonitorBitmap()
        {
            try
            {
                using var bitmap = new DrawingBitmap(_screen.Bounds.Width, _screen.Bounds.Height, DrawingPixelFormat.Format32bppPArgb);
                using (var graphics = DrawingGraphics.FromImage(bitmap)) graphics.CopyFromScreen(_screen.Bounds.Location, DrawingPoint.Empty, _screen.Bounds.Size);
                using var memory = new MemoryStream();
                bitmap.Save(memory, ImageFormat.Png);
                memory.Position = 0;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = memory;
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch { return null; }
        }
    }
}
