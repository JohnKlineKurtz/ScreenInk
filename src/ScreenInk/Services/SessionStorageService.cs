using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using ScreenInk.Models;

namespace ScreenInk.Services
{
    public sealed class SessionStorageService
    {
        public static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() }
        };

        private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private readonly string _sessionsRoot;

        public SessionStorageService()
            : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenInk", "sessions"))
        {
        }

        public SessionStorageService(string sessionsRoot)
        {
            _sessionsRoot = sessionsRoot;
            Directory.CreateDirectory(_sessionsRoot);
        }

        public string SessionsRoot => _sessionsRoot;

        public SessionManifest SaveSession(
            string? sessionId,
            string name,
            IEnumerable<SessionMonitorData> currentMonitors,
            IReadOnlyDictionary<string, byte[]>? assets = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("Session name is required.");

            var now = DateTime.UtcNow;
            var isNew = string.IsNullOrWhiteSpace(sessionId);
            var id = isNew ? Guid.NewGuid().ToString("N") : sessionId!;
            var previous = isNew || !ManifestExists(id) ? null : ReadManifest(id);
            var current = currentMonitors.Select(CloneMonitor).ToList();

            foreach (var monitor in current)
                ValidateMonitorReferences(monitor, assets);

            var manifest = new SessionManifest
            {
                Id = id,
                Name = name.Trim(),
                CreatedUtc = previous?.CreatedUtc ?? now,
                UpdatedUtc = now,
                Monitors = MergeMonitors(previous?.Monitors, current)
            };

            var sessionDirectory = GetSessionDirectory(id);
            var assetDirectory = Path.Combine(sessionDirectory, "assets");
            Directory.CreateDirectory(assetDirectory);

            if (assets != null)
            {
                foreach (var pair in assets)
                    WriteAsset(sessionDirectory, pair.Key, pair.Value);
            }

            WriteManifest(manifest);
            RemoveUnusedAssets(sessionDirectory, manifest);
            return manifest;
        }

        public SessionManifest RenameSession(string sessionId, string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("Session name is required.");

            var manifest = ReadManifest(sessionId);
            manifest.Name = name.Trim();
            manifest.UpdatedUtc = DateTime.UtcNow;
            WriteManifest(manifest);
            return manifest;
        }

        public SessionManifest DuplicateSession(string sessionId)
        {
            var source = LoadValidatedSession(sessionId);
            var duplicateId = Guid.NewGuid().ToString("N");
            var sourceDirectory = GetSessionDirectory(sessionId);
            var duplicateDirectory = GetSessionDirectory(duplicateId);
            CopyDirectory(sourceDirectory, duplicateDirectory);

            var now = DateTime.UtcNow;
            source.Id = duplicateId;
            source.Name = $"{source.Name} Copy";
            source.CreatedUtc = now;
            source.UpdatedUtc = now;
            WriteManifest(source);
            return source;
        }

        public void DeleteSession(string sessionId)
        {
            var directory = GetSessionDirectory(sessionId);
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }

        public IReadOnlyList<SessionSummary> ListRecentSessions()
        {
            if (!Directory.Exists(_sessionsRoot))
                return Array.Empty<SessionSummary>();

            var summaries = new List<SessionSummary>();
            foreach (var directory in Directory.EnumerateDirectories(_sessionsRoot))
            {
                try
                {
                    var manifest = ReadManifest(Path.GetFileName(directory));
                    summaries.Add(new SessionSummary
                    {
                        Id = manifest.Id,
                        Name = manifest.Name,
                        CreatedUtc = manifest.CreatedUtc,
                        UpdatedUtc = manifest.UpdatedUtc
                    });
                }
                catch
                {
                    // Ignore broken sessions in the recent list.
                }
            }

            return summaries
                .OrderByDescending(summary => summary.UpdatedUtc)
                .ToList();
        }

        public SessionManifest ReadManifest(string sessionId)
        {
            try
            {
                var path = GetManifestPath(sessionId);
                if (!File.Exists(path))
                    throw new InvalidOperationException("Session file is missing.");

                var json = File.ReadAllText(path);
                var manifest = JsonSerializer.Deserialize<SessionManifest>(json, JsonOptions)
                    ?? throw new InvalidOperationException("Session file is empty.");

                ValidateManifestShape(manifest);
                return manifest;
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException("Session file is invalid.", ex);
            }
        }

        public SessionManifest LoadValidatedSession(string sessionId)
        {
            var manifest = ReadManifest(sessionId);
            if (manifest.SchemaVersion != SessionManifest.CurrentSchemaVersion)
                throw new InvalidOperationException("Session schema version is not supported.");

            foreach (var monitor in manifest.Monitors)
            {
                SessionInkSerializer.FromBase64(monitor.Layers.PenInkBase64);
                SessionInkSerializer.FromBase64(monitor.Layers.HighlighterInkBase64);
                ValidateMonitorReferences(monitor, null);
                foreach (var assetRef in monitor.Layers.Annotations.Select(annotation => annotation.AssetRef).Where(assetRef => !string.IsNullOrWhiteSpace(assetRef)))
                    ValidateExistingAsset(GetSessionDirectory(sessionId), assetRef!);
            }

            return manifest;
        }

        public byte[] ReadAssetBytes(string sessionId, string assetRef)
        {
            var sessionDirectory = GetSessionDirectory(sessionId);
            ValidateExistingAsset(sessionDirectory, assetRef);
            return File.ReadAllBytes(Path.Combine(sessionDirectory, assetRef.Replace('/', Path.DirectorySeparatorChar)));
        }

        public void WriteManifestForTests(SessionManifest manifest)
        {
            WriteManifest(manifest);
        }

        public string GetSessionDirectory(string sessionId) => Path.Combine(_sessionsRoot, sessionId);

        public string GetManifestPath(string sessionId) => Path.Combine(GetSessionDirectory(sessionId), "session.json");

        private bool ManifestExists(string sessionId) => File.Exists(GetManifestPath(sessionId));

        private void WriteManifest(SessionManifest manifest)
        {
            ValidateManifestShape(manifest);
            var directory = GetSessionDirectory(manifest.Id);
            Directory.CreateDirectory(directory);
            var path = GetManifestPath(manifest.Id);
            var tempPath = path + ".tmp";
            var json = JsonSerializer.Serialize(manifest, JsonOptions);

            try
            {
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, path, true);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        private static List<SessionMonitorData> MergeMonitors(
            IReadOnlyList<SessionMonitorData>? previous,
            IReadOnlyList<SessionMonitorData> current)
        {
            var merged = current.Select(CloneMonitor).ToList();
            if (previous == null)
                return merged;

            foreach (var oldMonitor in previous)
            {
                if (merged.Any(newMonitor => SessionMonitorMatcher.SameMonitor(oldMonitor, newMonitor)))
                    continue;

                merged.Add(CloneMonitor(oldMonitor));
            }

            return merged;
        }

        private void WriteAsset(string sessionDirectory, string assetRef, byte[] bytes)
        {
            ValidateAssetRef(assetRef);
            ValidatePngBytes(bytes);
            var path = Path.Combine(sessionDirectory, assetRef.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }

        private static void ValidateMonitorReferences(SessionMonitorData monitor, IReadOnlyDictionary<string, byte[]>? pendingAssets)
        {
            foreach (var annotation in monitor.Layers.Annotations)
            {
                if (string.IsNullOrWhiteSpace(annotation.AssetRef))
                    continue;

                ValidateAssetRef(annotation.AssetRef);
                if (pendingAssets != null && pendingAssets.TryGetValue(annotation.AssetRef, out var bytes))
                    ValidatePngBytes(bytes);
            }
        }

        private static void ValidateAssetRef(string assetRef)
        {
            if (Path.IsPathRooted(assetRef)
                || assetRef.Contains("..", StringComparison.Ordinal)
                || assetRef.Contains('\\', StringComparison.Ordinal)
                || !assetRef.StartsWith("assets/", StringComparison.Ordinal)
                || !assetRef.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Session asset reference must be a relative assets/*.png path.");
            }
        }

        private static void ValidatePngBytes(byte[] bytes)
        {
            if (bytes.Length < PngSignature.Length || !PngSignature.SequenceEqual(bytes.Take(PngSignature.Length)))
                throw new InvalidOperationException("Session image asset is not a valid PNG.");
        }

        private static void ValidateExistingAsset(string sessionDirectory, string assetRef)
        {
            ValidateAssetRef(assetRef);
            var path = Path.Combine(sessionDirectory, assetRef.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
                throw new InvalidOperationException("Session image asset is missing.");

            ValidatePngBytes(File.ReadAllBytes(path));
        }

        private static void ValidateManifestShape(SessionManifest manifest)
        {
            if (string.IsNullOrWhiteSpace(manifest.Id))
                throw new InvalidOperationException("Session id is missing.");

            if (manifest.SchemaVersion <= 0)
                throw new InvalidOperationException("Session schema version is missing.");

            manifest.Monitors ??= new List<SessionMonitorData>();
            foreach (var monitor in manifest.Monitors)
            {
                monitor.Bounds ??= new SessionRectData();
                monitor.WorkingArea ??= new SessionRectData();
                monitor.Layers ??= new SessionLayerData();
                monitor.Layers.Annotations ??= new List<SessionAnnotationData>();
            }
        }

        private static void RemoveUnusedAssets(string sessionDirectory, SessionManifest manifest)
        {
            var assetDirectory = Path.Combine(sessionDirectory, "assets");
            if (!Directory.Exists(assetDirectory))
                return;

            var used = manifest.Monitors
                .SelectMany(monitor => monitor.Layers.Annotations)
                .Select(annotation => annotation.AssetRef)
                .Where(assetRef => !string.IsNullOrWhiteSpace(assetRef))
                .Select(assetRef => Path.GetFullPath(Path.Combine(sessionDirectory, assetRef!.Replace('/', Path.DirectorySeparatorChar))))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var file in Directory.EnumerateFiles(assetDirectory, "*.png", SearchOption.AllDirectories))
            {
                if (!used.Contains(Path.GetFullPath(file)))
                    File.Delete(file);
            }
        }

        private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
        {
            Directory.CreateDirectory(destinationDirectory);
            foreach (var directory in Directory.EnumerateDirectories(sourceDirectory, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(sourceDirectory, directory);
                Directory.CreateDirectory(Path.Combine(destinationDirectory, relative));
            }

            foreach (var file in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(sourceDirectory, file);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(destinationDirectory, relative))!);
                File.Copy(file, Path.Combine(destinationDirectory, relative), true);
            }
        }

        private static SessionMonitorData CloneMonitor(SessionMonitorData monitor)
        {
            return new SessionMonitorData
            {
                DeviceName = monitor.DeviceName,
                Bounds = monitor.Bounds,
                WorkingArea = monitor.WorkingArea,
                Primary = monitor.Primary,
                DpiScaleX = monitor.DpiScaleX,
                DpiScaleY = monitor.DpiScaleY,
                Layers = new SessionLayerData
                {
                    PenInkBase64 = monitor.Layers.PenInkBase64,
                    HighlighterInkBase64 = monitor.Layers.HighlighterInkBase64,
                    Annotations = monitor.Layers.Annotations.Select(CloneAnnotation).ToList()
                }
            };
        }

        private static SessionAnnotationData CloneAnnotation(SessionAnnotationData annotation)
        {
            return new SessionAnnotationData
            {
                Tool = annotation.Tool,
                Layer = annotation.Layer,
                Order = annotation.Order,
                Bounds = annotation.Bounds,
                Start = annotation.Start,
                End = annotation.End,
                Text = annotation.Text,
                FontSize = annotation.FontSize,
                IsBold = annotation.IsBold,
                StrokeColorHex = annotation.StrokeColorHex,
                FillColorHex = annotation.FillColorHex,
                StrokeThickness = annotation.StrokeThickness,
                FillMode = annotation.FillMode,
                AssetRef = annotation.AssetRef
            };
        }
    }
}
