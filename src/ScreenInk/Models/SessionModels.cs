using System;
using System.Collections.Generic;

namespace ScreenInk.Models
{
    public sealed class SessionManifest
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; }
        public DateTime UpdatedUtc { get; set; }
        public List<SessionMonitorData> Monitors { get; set; } = new();
    }

    public sealed class SessionMonitorData
    {
        public string DeviceName { get; set; } = string.Empty;
        public SessionRectData Bounds { get; set; } = new();
        public SessionRectData WorkingArea { get; set; } = new();
        public bool Primary { get; set; }
        public double DpiScaleX { get; set; } = 1.0;
        public double DpiScaleY { get; set; } = 1.0;
        public SessionLayerData Layers { get; set; } = new();
    }

    public sealed class SessionLayerData
    {
        public string PenInkBase64 { get; set; } = string.Empty;
        public string HighlighterInkBase64 { get; set; } = string.Empty;
        public List<SessionAnnotationData> Annotations { get; set; } = new();
    }

    public sealed class SessionAnnotationData
    {
        public ToolMode Tool { get; set; }
        public string Layer { get; set; } = string.Empty;
        public int Order { get; set; }
        public SessionRectData Bounds { get; set; } = new();
        public SessionPointData Start { get; set; } = new();
        public SessionPointData End { get; set; } = new();
        public string Text { get; set; } = string.Empty;
        public double FontSize { get; set; }
        public bool IsBold { get; set; }
        public string StrokeColorHex { get; set; } = "#FFFFFFFF";
        public string FillColorHex { get; set; } = "#00FFFFFF";
        public double StrokeThickness { get; set; }
        public ShapeFillMode FillMode { get; set; }
        public string? AssetRef { get; set; }
    }

    public sealed class SessionSummary
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; }
        public DateTime UpdatedUtc { get; set; }
    }

    public sealed record SessionRectData(double X, double Y, double Width, double Height)
    {
        public SessionRectData() : this(0, 0, 0, 0)
        {
        }
    }

    public sealed record SessionPointData(double X, double Y)
    {
        public SessionPointData() : this(0, 0)
        {
        }
    }
}
