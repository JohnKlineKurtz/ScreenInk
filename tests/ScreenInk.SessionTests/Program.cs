using System.IO;
using System.Text.Json;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using ScreenInk.Models;
using ScreenInk.Services;

internal static class Program
{
    private static int Main()
    {
        var tests = new List<(string Name, Action Body)>
        {
            ("create session writes schema and one directory", CreateSessionWritesSchemaAndDirectory),
            ("recent sessions sort by updated descending", RecentSessionsSortByUpdatedDescending),
            ("save update preserves unmatched monitors", SaveUpdatePreservesUnmatchedMonitors),
            ("rename updates only name and timestamp", RenameUpdatesOnlyNameAndTimestamp),
            ("duplicate creates new id and copies assets", DuplicateCreatesNewIdAndCopiesAssets),
            ("delete removes selected session directory", DeleteRemovesSelectedSessionDirectory),
            ("relative asset refs are validated", RelativeAssetRefsAreValidated),
            ("invalid manifest and assets fail validation", InvalidManifestAndAssetsFailValidation),
            ("monitor matching prefers device and falls back to bounds", MonitorMatchingPrefersDeviceAndFallsBack),
            ("ink base64 round trips strokes", InkBase64RoundTripsStrokes),
            ("visible annotation data round trips", VisibleAnnotationDataRoundTrips)
        };

        var failed = 0;
        foreach (var test in tests)
        {
            try
            {
                test.Body();
                Console.WriteLine($"PASS {test.Name}");
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine($"FAIL {test.Name}");
                Console.WriteLine(ex);
            }
        }

        if (failed > 0)
        {
            Console.WriteLine($"{failed} test(s) failed.");
            return 1;
        }

        Console.WriteLine($"{tests.Count} test(s) passed.");
        return 0;
    }

    private static void CreateSessionWritesSchemaAndDirectory()
    {
        using var temp = TempSessions();
        var service = new SessionStorageService(temp.Path);
        var manifest = service.SaveSession(null, "First", new[] { Monitor("DISPLAY1", 0, 0, 1920, 1080) });

        AssertEqual(1, manifest.SchemaVersion);
        AssertTrue(Directory.Exists(Path.Combine(temp.Path, manifest.Id)));
        AssertTrue(File.Exists(Path.Combine(temp.Path, manifest.Id, "session.json")));
        AssertEqual("First", service.ReadManifest(manifest.Id).Name);
    }

    private static void RecentSessionsSortByUpdatedDescending()
    {
        using var temp = TempSessions();
        var service = new SessionStorageService(temp.Path);
        var older = service.SaveSession(null, "Older", new[] { Monitor("DISPLAY1", 0, 0, 1920, 1080) });
        Thread.Sleep(20);
        var newer = service.SaveSession(null, "Newer", new[] { Monitor("DISPLAY1", 0, 0, 1920, 1080) });

        var recent = service.ListRecentSessions().ToList();
        AssertEqual(newer.Id, recent[0].Id);
        AssertEqual(older.Id, recent[1].Id);
    }

    private static void SaveUpdatePreservesUnmatchedMonitors()
    {
        using var temp = TempSessions();
        var service = new SessionStorageService(temp.Path);
        var first = service.SaveSession(null, "Multi", new[]
        {
            Monitor("DISPLAY1", 0, 0, 1920, 1080),
            Monitor("DISPLAY2", 1920, 0, 1280, 720)
        });

        var replacement = Monitor("DISPLAY1", 0, 0, 1920, 1080);
        replacement.Layers.Annotations.Add(Annotation(ToolMode.Text, "Text", 5));
        var updated = service.SaveSession(first.Id, "Multi Updated", new[] { replacement });

        AssertEqual(2, updated.Monitors.Count);
        AssertTrue(updated.Monitors.Any(m => m.DeviceName == "DISPLAY2"));
        AssertEqual("Multi Updated", updated.Name);
        AssertEqual(first.CreatedUtc, updated.CreatedUtc);
    }

    private static void RenameUpdatesOnlyNameAndTimestamp()
    {
        using var temp = TempSessions();
        var service = new SessionStorageService(temp.Path);
        var first = service.SaveSession(null, "Original", new[] { Monitor("DISPLAY1", 0, 0, 1920, 1080) });
        Thread.Sleep(20);

        var renamed = service.RenameSession(first.Id, "Renamed");
        AssertEqual(first.Id, renamed.Id);
        AssertEqual(first.CreatedUtc, renamed.CreatedUtc);
        AssertEqual("Renamed", renamed.Name);
        AssertTrue(renamed.UpdatedUtc > first.UpdatedUtc);
        AssertEqual(first.Monitors.Count, renamed.Monitors.Count);
    }

    private static void DuplicateCreatesNewIdAndCopiesAssets()
    {
        using var temp = TempSessions();
        var service = new SessionStorageService(temp.Path);
        var monitor = Monitor("DISPLAY1", 0, 0, 1920, 1080);
        monitor.Layers.Annotations.Add(Annotation(ToolMode.PastedImage, "Text", 2, "assets/image-one.png"));
        var original = service.SaveSession(null, "Original", new[] { monitor }, new Dictionary<string, byte[]>
        {
            ["assets/image-one.png"] = ValidPng()
        });

        var duplicate = service.DuplicateSession(original.Id);
        AssertNotEqual(original.Id, duplicate.Id);
        AssertEqual("Original Copy", duplicate.Name);
        AssertTrue(File.Exists(Path.Combine(temp.Path, duplicate.Id, "assets", "image-one.png")));
        AssertEqual("assets/image-one.png", duplicate.Monitors[0].Layers.Annotations[0].AssetRef);
    }

    private static void DeleteRemovesSelectedSessionDirectory()
    {
        using var temp = TempSessions();
        var service = new SessionStorageService(temp.Path);
        var manifest = service.SaveSession(null, "Delete", new[] { Monitor("DISPLAY1", 0, 0, 1920, 1080) });
        var directory = Path.Combine(temp.Path, manifest.Id);

        service.DeleteSession(manifest.Id);
        AssertFalse(Directory.Exists(directory));
    }

    private static void RelativeAssetRefsAreValidated()
    {
        using var temp = TempSessions();
        var service = new SessionStorageService(temp.Path);
        var monitor = Monitor("DISPLAY1", 0, 0, 1920, 1080);
        monitor.Layers.Annotations.Add(Annotation(ToolMode.PastedImage, "Text", 0, "assets/pasted.png"));
        var manifest = service.SaveSession(null, "Image", new[] { monitor }, new Dictionary<string, byte[]>
        {
            ["assets/pasted.png"] = ValidPng()
        });

        var loaded = service.LoadValidatedSession(manifest.Id);
        AssertEqual("assets/pasted.png", loaded.Monitors[0].Layers.Annotations[0].AssetRef);
        AssertThrows<InvalidOperationException>(() => service.SaveSession(null, "Bad", new[] { MonitorWithAsset("..\\bad.png") }));
        AssertThrows<InvalidOperationException>(() => service.SaveSession(null, "Bad", new[] { MonitorWithAsset("C:\\bad.png") }));
    }

    private static void InvalidManifestAndAssetsFailValidation()
    {
        using var temp = TempSessions();
        var service = new SessionStorageService(temp.Path);

        var badJsonDir = Directory.CreateDirectory(Path.Combine(temp.Path, "badjson")).FullName;
        File.WriteAllText(Path.Combine(badJsonDir, "session.json"), "{ bad json");
        AssertThrows<InvalidOperationException>(() => service.LoadValidatedSession("badjson"));

        var future = service.SaveSession(null, "Future", new[] { Monitor("DISPLAY1", 0, 0, 1920, 1080) });
        var path = Path.Combine(temp.Path, future.Id, "session.json");
        var json = File.ReadAllText(path).Replace("\"schemaVersion\": 1", "\"schemaVersion\": 999");
        File.WriteAllText(path, json);
        AssertThrows<InvalidOperationException>(() => service.LoadValidatedSession(future.Id));

        var missingAsset = service.SaveSession(null, "Missing", new[] { MonitorWithAsset("assets/missing.png") }, new Dictionary<string, byte[]>());
        AssertThrows<InvalidOperationException>(() => service.LoadValidatedSession(missingAsset.Id));

        var corruptAsset = service.SaveSession(null, "Corrupt", new[] { MonitorWithAsset("assets/corrupt.png") }, new Dictionary<string, byte[]>
        {
            ["assets/corrupt.png"] = ValidPng()
        });
        File.WriteAllBytes(Path.Combine(temp.Path, corruptAsset.Id, "assets", "corrupt.png"), new byte[] { 1, 2, 3, 4 });
        AssertThrows<InvalidOperationException>(() => service.LoadValidatedSession(corruptAsset.Id));

        var invalidInk = service.SaveSession(null, "Ink", new[] { Monitor("DISPLAY1", 0, 0, 1920, 1080) });
        invalidInk.Monitors[0].Layers.PenInkBase64 = "not-base64";
        service.WriteManifestForTests(invalidInk);
        AssertThrows<InvalidOperationException>(() => service.LoadValidatedSession(invalidInk.Id));
    }

    private static void MonitorMatchingPrefersDeviceAndFallsBack()
    {
        var saved = new[]
        {
            Monitor("DISPLAY1", 0, 0, 1920, 1080),
            Monitor("DISPLAY2", 1920, 0, 1280, 720)
        };
        var current = new[]
        {
            Monitor("RENAMED", 1920, 0, 1280, 720),
            Monitor("DISPLAY1", 99, 99, 800, 600)
        };

        var matches = SessionMonitorMatcher.Match(saved, current);
        AssertEqual("DISPLAY1", matches[current[1]].DeviceName);
        AssertEqual("DISPLAY2", matches[current[0]].DeviceName);
    }

    private static void InkBase64RoundTripsStrokes()
    {
        var strokes = new StrokeCollection();
        var points = new StylusPointCollection(new[] { new StylusPoint(1, 2), new StylusPoint(10, 20) });
        var stroke = new Stroke(points)
        {
            DrawingAttributes = new DrawingAttributes
            {
                Color = Colors.Red,
                Width = 5,
                Height = 5,
                IsHighlighter = false
            }
        };
        strokes.Add(stroke);

        var encoded = SessionInkSerializer.ToBase64(strokes);
        var decoded = SessionInkSerializer.FromBase64(encoded);

        AssertEqual(1, decoded.Count);
        AssertEqual(Colors.Red, decoded[0].DrawingAttributes.Color);
        AssertAlmost(5d, decoded[0].DrawingAttributes.Width);
        AssertEqual(2, decoded[0].StylusPoints.Count);
    }

    private static void VisibleAnnotationDataRoundTrips()
    {
        var manifest = new SessionManifest
        {
            Id = "abc",
            Name = "Round Trip",
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            Monitors =
            {
                Monitor("DISPLAY1", 0, 0, 1920, 1080)
            }
        };

        manifest.Monitors[0].Layers.Annotations.Add(Annotation(ToolMode.Rectangle, "Rectangle", 0));
        manifest.Monitors[0].Layers.Annotations.Add(Annotation(ToolMode.Circle, "Circle", 1));
        manifest.Monitors[0].Layers.Annotations.Add(Annotation(ToolMode.Line, "Line", 2));
        manifest.Monitors[0].Layers.Annotations.Add(Annotation(ToolMode.Arrow, "Arrow", 3));
        manifest.Monitors[0].Layers.Annotations.Add(Annotation(ToolMode.Text, "Text", 4));
        manifest.Monitors[0].Layers.Annotations.Add(Annotation(ToolMode.PastedImage, "Text", 5, "assets/pasted.png"));

        var json = JsonSerializer.Serialize(manifest, SessionStorageService.JsonOptions);
        var copy = JsonSerializer.Deserialize<SessionManifest>(json, SessionStorageService.JsonOptions)!;
        var annotations = copy.Monitors[0].Layers.Annotations;

        AssertEqual(6, annotations.Count);
        AssertEqual(ToolMode.Rectangle, annotations[0].Tool);
        AssertEqual(ToolMode.PastedImage, annotations[5].Tool);
        AssertEqual("assets/pasted.png", annotations[5].AssetRef);
        AssertEqual("#FF112233", annotations[0].StrokeColorHex);
        AssertEqual(ShapeFillMode.FillAndOutline, annotations[0].FillMode);
        AssertEqual("Text", annotations[4].Layer);
        AssertEqual(4, annotations[4].Order);
    }

    private static SessionMonitorData MonitorWithAsset(string assetRef)
    {
        var monitor = Monitor("DISPLAY1", 0, 0, 1920, 1080);
        monitor.Layers.Annotations.Add(Annotation(ToolMode.PastedImage, "Text", 0, assetRef));
        return monitor;
    }

    private static SessionMonitorData Monitor(string deviceName, int x, int y, int width, int height)
    {
        return new SessionMonitorData
        {
            DeviceName = deviceName,
            Bounds = new SessionRectData(x, y, width, height),
            WorkingArea = new SessionRectData(x, y, width, height - 40),
            Primary = x == 0 && y == 0,
            DpiScaleX = 1,
            DpiScaleY = 1
        };
    }

    private static SessionAnnotationData Annotation(ToolMode tool, string layer, int order, string? assetRef = null)
    {
        return new SessionAnnotationData
        {
            Tool = tool,
            Layer = layer,
            Order = order,
            Bounds = new SessionRectData(10 + order, 20 + order, 100, 50),
            Start = new SessionPointData(10, 20),
            End = new SessionPointData(110, 70),
            Text = tool == ToolMode.Text ? "Hello" : string.Empty,
            FontSize = tool == ToolMode.Text ? 24 : 0,
            IsBold = tool == ToolMode.Text,
            StrokeColorHex = "#FF112233",
            FillColorHex = "#44112233",
            StrokeThickness = 3,
            FillMode = ShapeFillMode.FillAndOutline,
            AssetRef = assetRef
        };
    }

    private static byte[] ValidPng() => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII=");

    private static TempDirectory TempSessions() => new();

    private static void AssertTrue(bool condition, string? message = null)
    {
        if (!condition)
            throw new Exception(message ?? "Expected true.");
    }

    private static void AssertFalse(bool condition, string? message = null)
    {
        if (condition)
            throw new Exception(message ?? "Expected false.");
    }

    private static void AssertEqual<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"Expected {expected}, got {actual}.");
    }

    private static void AssertNotEqual<T>(T notExpected, T actual)
    {
        if (EqualityComparer<T>.Default.Equals(notExpected, actual))
            throw new Exception($"Did not expect {actual}.");
    }

    private static void AssertAlmost(double expected, double actual)
    {
        if (Math.Abs(expected - actual) > 0.01)
            throw new Exception($"Expected {expected}, got {actual}.");
    }

    private static void AssertThrows<TException>(Action action)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new Exception($"Expected {typeof(TException).Name}.");
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ScreenInkSessionTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, true);
        }
    }
}
