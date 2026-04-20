using System;
using System.IO;
using System.Windows.Ink;

namespace ScreenInk.Services
{
    public static class SessionInkSerializer
    {
        public static string ToBase64(StrokeCollection strokes)
        {
            if (strokes.Count == 0)
                return string.Empty;

            using var stream = new MemoryStream();
            strokes.Save(stream);
            return Convert.ToBase64String(stream.ToArray());
        }

        public static StrokeCollection FromBase64(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return new StrokeCollection();

            try
            {
                var bytes = Convert.FromBase64String(value);
                using var stream = new MemoryStream(bytes);
                return new StrokeCollection(stream);
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException or IOException)
            {
                throw new InvalidOperationException("Session ink payload is invalid.", ex);
            }
        }
    }
}
