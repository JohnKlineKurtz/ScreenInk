using System;

namespace ScreenInk.Models
{
    public enum ToolMode
    {
        Neutral,
        Selection,
        Pen,
        Highlighter,
        Text,
        PastedImage,
        Arrow,
        Rectangle,
        Circle,
        Orbit,
        Line,
        Eraser,
        Spotlight
    }

    public enum ZoomMode
    {
        None,
        Snapshot,
        Live
    }

    public enum ShapeFillMode
    {
        OutlineOnly,
        FillOnly,
        FillAndOutline
    }
}
