using System;
using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;

namespace ScreenInk.Helpers
{
    public static class GeometryHelper
    {
        public static Geometry CreateArrowGeometry(Point start, Point end, double thickness)
        {
            var direction = end - start;
            var length = direction.Length;
            if (length < 0.001)
                return new EllipseGeometry(start, thickness * 0.5, thickness * 0.5);

            direction.Normalize();
            var normal = new Vector(-direction.Y, direction.X);

            double shaftWidth = Math.Max(2.0, thickness);
            double headLength = Math.Max(18.0, thickness * 4.0);
            double headWidth = Math.Max(12.0, thickness * 2.5);
            double usableHeadLength = Math.Min(headLength, Math.Max(thickness * 1.5, length * 0.75));
            double shaftLength = Math.Max(0.0, length - usableHeadLength);
            Point headBaseCenter = start + (direction * shaftLength);

            var figure = new PathFigure { StartPoint = start + (normal * (shaftWidth / 2.0)), IsClosed = true, IsFilled = true };
            figure.Segments.Add(new LineSegment(headBaseCenter + (normal * (shaftWidth / 2.0)), true));
            figure.Segments.Add(new LineSegment(headBaseCenter + (normal * (headWidth / 2.0)), true));
            figure.Segments.Add(new LineSegment(end, true));
            figure.Segments.Add(new LineSegment(headBaseCenter - (normal * (headWidth / 2.0)), true));
            figure.Segments.Add(new LineSegment(headBaseCenter - (normal * (shaftWidth / 2.0)), true));
            figure.Segments.Add(new LineSegment(start - (normal * (shaftWidth / 2.0)), true));

            return new PathGeometry(new[] { figure });
        }

        public static Geometry CreateLineGeometry(Point start, Point end)
        {
            var fig = new PathFigure { StartPoint = start, IsClosed = false };
            fig.Segments.Add(new LineSegment(end, true));
            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            return geo;
        }

        public static Point SnapAngle(Point start, Point end, double snapDegrees = 45.0)
        {
            double dx = end.X - start.X;
            double dy = end.Y - start.Y;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 1)
                return end;

            double angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
            double snapped = Math.Round(angle / snapDegrees) * snapDegrees;
            double rad = snapped * Math.PI / 180.0;
            return new Point(start.X + length * Math.Cos(rad), start.Y + length * Math.Sin(rad));
        }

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

        public static Point ScalePoint(Point point, Rect fromBounds, Rect toBounds)
        {
            double xRatio = fromBounds.Width < 1 ? 0.5 : (point.X - fromBounds.X) / fromBounds.Width;
            double yRatio = fromBounds.Height < 1 ? 0.5 : (point.Y - fromBounds.Y) / fromBounds.Height;

            return new Point(
                toBounds.X + (toBounds.Width * xRatio),
                toBounds.Y + (toBounds.Height * yRatio));
        }

        public static Rect NormalizeRect(Rect rect)
        {
            return new Rect(
                Math.Min(rect.Left, rect.Right),
                Math.Min(rect.Top, rect.Bottom),
                Math.Abs(rect.Width),
                Math.Abs(rect.Height));
        }

        public static Rect ScaleRect(Rect rect, Rect fromBounds, Rect toBounds)
        {
            var topLeft = ScalePoint(rect.TopLeft, fromBounds, toBounds);
            var bottomRight = ScalePoint(rect.BottomRight, fromBounds, toBounds);
            return NormalizeRect(new Rect(topLeft, bottomRight));
        }
    }
}
