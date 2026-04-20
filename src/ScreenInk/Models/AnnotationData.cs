using System.Windows;
using Point = System.Windows.Point;

namespace ScreenInk.Models
{
    public sealed class AnnotationData
    {
        public ToolMode Tool { get; set; }
        public Rect Bounds { get; set; }
        public Point Start { get; set; }
        public Point End { get; set; }
        public string Text { get; set; } = string.Empty;
        public double FontSize { get; set; }
        public bool IsBold { get; set; }
        public string StrokeColorHex { get; set; } = "#FFFFFFFF";
        public string FillColorHex { get; set; } = "#00FFFFFF";
        public double StrokeThickness { get; set; }
        public ShapeFillMode FillMode { get; set; }

        public AnnotationData Clone()
        {
            return new AnnotationData
            {
                Tool = Tool,
                Bounds = Bounds,
                Start = Start,
                End = End,
                Text = Text,
                FontSize = FontSize,
                IsBold = IsBold,
                StrokeColorHex = StrokeColorHex,
                FillColorHex = FillColorHex,
                StrokeThickness = StrokeThickness,
                FillMode = FillMode
            };
        }
    }
}
