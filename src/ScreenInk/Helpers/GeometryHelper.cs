using System;
using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;

namespace ScreenInk.Helpers
{
    public static class GeometryHelper
    {
        // ── Arrow / Line geometry ─────────────────────────────────────────────

        public static Geometry CreateArrowGeometry(Point start, Point end,
            double headLength = 18, double headWidth = 10)
        {
            if (start == end) return new PathGeometry();

            double theta = Math.Atan2(end.Y - start.Y, end.X - start.X);

            Point pt1 = new Point(
                end.X - headLength * Math.Cos(theta) + headWidth * Math.Sin(theta),
                end.Y - headLength * Math.Sin(theta) - headWidth * Math.Cos(theta));

            Point pt2 = new Point(
                end.X - headLength * Math.Cos(theta) - headWidth * Math.Sin(theta),
                end.Y - headLength * Math.Sin(theta) + headWidth * Math.Cos(theta));

            var fig = new PathFigure { StartPoint = start, IsClosed = false };
            fig.Segments.Add(new LineSegment(end, true));
            fig.Segments.Add(new LineSegment(pt1, true));
            fig.Segments.Add(new LineSegment(end, false));
            fig.Segments.Add(new LineSegment(pt2, true));

            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            return geo;
        }

        public static Geometry CreateLineGeometry(Point start, Point end)
        {
            var fig = new PathFigure { StartPoint = start, IsClosed = false };
            fig.Segments.Add(new LineSegment(end, true));
            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            return geo;
        }

        // ── Angle snapping ────────────────────────────────────────────────────

        /// <summary>
        /// Constrains <paramref name="end"/> to the nearest multiple of
        /// <paramref name="snapDegrees"/> (default 45°) relative to <paramref name="start"/>.
        /// </summary>
        public static Point SnapAngle(Point start, Point end, double snapDegrees = 45.0)
        {
            double dx = end.X - start.X;
            double dy = end.Y - start.Y;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1) return end;

            double angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
            double snapped = Math.Round(angle / snapDegrees) * snapDegrees;
            double rad = snapped * Math.PI / 180.0;
            return new Point(start.X + length * Math.Cos(rad),
                             start.Y + length * Math.Sin(rad));
        }

        // ── Shape hit testing ─────────────────────────────────────────────────

        /// <summary>
        /// Returns true if <paramref name="pos"/> is within <paramref name="tolerance"/>
        /// pixels of the line segment from <paramref name="a"/> to <paramref name="b"/>.
        /// </summary>
        public static bool HitTestSegment(Point a, Point b, Point pos, double tolerance)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double lenSq = dx * dx + dy * dy;
            double dist;

            if (lenSq < 0.001)
            {
                // Degenerate segment — treat as a point.
                dist = Math.Sqrt((pos.X - a.X) * (pos.X - a.X) + (pos.Y - a.Y) * (pos.Y - a.Y));
            }
            else
            {
                double t = ((pos.X - a.X) * dx + (pos.Y - a.Y) * dy) / lenSq;
                t = Math.Max(0, Math.Min(1, t));
                double cx = a.X + t * dx;
                double cy = a.Y + t * dy;
                dist = Math.Sqrt((pos.X - cx) * (pos.X - cx) + (pos.Y - cy) * (pos.Y - cy));
            }

            return dist <= tolerance;
        }

        // ── Geometry helpers ──────────────────────────────────────────────────

        public static Rect GetPerfectCircleRect(Point start, Point end)
        {
            double dx = end.X - start.X;
            double dy = end.Y - start.Y;
            double radius = Math.Max(Math.Abs(dx), Math.Abs(dy));
            double x = dx >= 0 ? start.X : start.X - radius;
            double y = dy >= 0 ? start.Y : start.Y - radius;
            return new Rect(x, y, radius, radius);
        }

        public static Rect GetRect(Point start, Point end)
        {
            double x = Math.Min(start.X, end.X);
            double y = Math.Min(start.Y, end.Y);
            double w = Math.Abs(start.X - end.X);
            double h = Math.Abs(start.Y - end.Y);
            return new Rect(x, y, w, h);
        }
    }
}
