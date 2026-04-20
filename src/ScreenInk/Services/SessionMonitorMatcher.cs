using System;
using System.Collections.Generic;
using System.Linq;
using ScreenInk.Models;

namespace ScreenInk.Services
{
    public static class SessionMonitorMatcher
    {
        public static Dictionary<SessionMonitorData, SessionMonitorData> Match(
            IEnumerable<SessionMonitorData> savedMonitors,
            IEnumerable<SessionMonitorData> currentMonitors)
        {
            var saved = savedMonitors.ToList();
            var remaining = new List<SessionMonitorData>(saved);
            var matches = new Dictionary<SessionMonitorData, SessionMonitorData>();

            foreach (var current in currentMonitors)
            {
                var deviceMatch = remaining.FirstOrDefault(savedMonitor =>
                    !string.IsNullOrWhiteSpace(savedMonitor.DeviceName)
                    && savedMonitor.DeviceName.Equals(current.DeviceName, StringComparison.OrdinalIgnoreCase));

                if (deviceMatch != null)
                {
                    matches[current] = deviceMatch;
                    remaining.Remove(deviceMatch);
                }
            }

            foreach (var current in currentMonitors)
            {
                if (matches.ContainsKey(current))
                    continue;

                var fallback = remaining
                    .Where(savedMonitor => SameSize(savedMonitor.Bounds, current.Bounds))
                    .OrderBy(savedMonitor => Distance(savedMonitor.Bounds, current.Bounds))
                    .FirstOrDefault();

                if (fallback == null)
                    continue;

                matches[current] = fallback;
                remaining.Remove(fallback);
            }

            return matches;
        }

        public static bool SameMonitor(SessionMonitorData left, SessionMonitorData right)
        {
            if (!string.IsNullOrWhiteSpace(left.DeviceName)
                && left.DeviceName.Equals(right.DeviceName, StringComparison.OrdinalIgnoreCase))
                return true;

            return SameSize(left.Bounds, right.Bounds)
                && Distance(left.Bounds, right.Bounds) < 32;
        }

        private static bool SameSize(SessionRectData left, SessionRectData right)
        {
            return Math.Abs(left.Width - right.Width) < 1
                && Math.Abs(left.Height - right.Height) < 1;
        }

        private static double Distance(SessionRectData left, SessionRectData right)
        {
            return Math.Abs(left.X - right.X) + Math.Abs(left.Y - right.Y);
        }
    }
}
