using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;
using Color = Autodesk.AutoCAD.Colors.Color;

namespace NlcsLegenda.Plugin;

public static partial class DrawingAnalyzer
{
    // lokale kopie van de analyse, nooit van de tekening
    private static class SourceCache
    {
        private const int MaxBytes = 128 * 1024 * 1024;
        private static readonly string Folder = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NlcsLegenda", "Bronnen");
        private static readonly JsonSerializerOptions Options = new()
        {
            IgnoreReadOnlyProperties = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { FileProperties } },
            Converters = { new ColorConverter(), new VectorConverter(), new MatrixConverter() }
        };

        private static void FileProperties(JsonTypeInfo info)
        {
            if (info.Type != typeof(SymbolSample) && info.Type != typeof(LayerSample)) return;
            foreach (var property in info.Properties)
                if (property.PropertyType == typeof(ObjectId) || property.PropertyType == typeof(IReadOnlySet<ObjectId>))
                    property.ShouldSerialize = (_, _) => false;
        }

        private sealed record Unmapped(string Layer, NlcsDrawType Type, int Count);
        private sealed record Skipped(string Layer, string Kind, string Reason, int Count);
        private sealed record Snapshot(List<LayerSample> Samples, Dictionary<string, string> Descriptions,
            HashSet<string> Suppressed, Unmapped[] Unmapped, Skipped[] Skipped);

        private static byte[] Key(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(
            typeof(SourceCache).Module.ModuleVersionId + "|" + typeof(LegendSettings).Module.ModuleVersionId + "|"
            + typeof(Database).Module.ModuleVersionId + "|" + Environment.ProcessPath + "|"
            + HostEnvironment.IsCoreConsole + "|" + System.Globalization.CultureInfo.CurrentCulture.Name + "|" + key));

        public static FileLayers? Read(string key)
        {
            try
            {
                byte[] id = Key(key);
                var file = new FileInfo(Path.Join(Folder, Convert.ToHexString(id) + ".nlcs"));
                if (!file.Exists || file.Length > MaxBytes) return null;
                var packed = ProtectedData.Unprotect(File.ReadAllBytes(file.FullName), id, DataProtectionScope.CurrentUser);
                using var buffer = new MemoryStream(packed, false);
                using var stream = new BrotliStream(buffer, CompressionMode.Decompress);
                var data = JsonSerializer.Deserialize<Snapshot>(stream, Options)!;
                return new(data.Samples.Select(s => s with { Objects = EmptyObjectIds }).ToList(), new(data.Descriptions, StringComparer.OrdinalIgnoreCase),
                    new(data.Suppressed, StringComparer.OrdinalIgnoreCase),
                    data.Unmapped.ToDictionary(u => (u.Layer, u.Type), u => u.Count),
                    data.Skipped.ToDictionary(s => (s.Layer, s.Kind, s.Reason), s => s.Count));
            }
            catch (Exception ex) when (!ExceptionSafety.IsFatal(ex)) { System.Diagnostics.Debug.WriteLine(ex.Message); return null; }
        }

        public static void Save(string key, FileLayers data)
        {
            try
            {
                if (data.Samples.Any(s => s.KlicObjects.Any(o => o.ReadIssues.Count > 0))) return;
                byte[] id = Key(key);
                using var buffer = new MemoryStream();
                using (var stream = new BrotliStream(buffer, CompressionLevel.Fastest, true))
                    JsonSerializer.Serialize(stream, new Snapshot(data.Samples, data.Descriptions, data.Suppressed,
                        data.Unmapped.Select(p => new Unmapped(p.Key.Layer, p.Key.Type, p.Value)).ToArray(),
                        data.Skipped.Select(p => new Skipped(p.Key.Layer, p.Key.Kind, p.Key.Reason, p.Value)).ToArray()), Options);
                if (buffer.Length > MaxBytes / 2) return;
                var bytes = ProtectedData.Protect(buffer.ToArray(), id, DataProtectionScope.CurrentUser);
                Directory.CreateDirectory(Folder);
                string target = Path.Join(Folder, Convert.ToHexString(id) + ".nlcs");
                string temp = Path.Join(Folder, Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        file.Write(bytes);
                    File.Move(temp, target, true);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
                long total = 0;
                foreach (var file in Files())
                {
                    total += file.Length;
                    if (total > MaxBytes) file.Delete();
                }
            }
            catch (Exception ex) when (!ExceptionSafety.IsFatal(ex)) { System.Diagnostics.Debug.WriteLine(ex.Message); }
        }

        internal static IEnumerable<FileInfo> Files() => !Directory.Exists(Folder) ? Array.Empty<FileInfo>() :
            new DirectoryInfo(Folder).EnumerateFiles("*.nlcs")
                .Where(f => f.Name.Length == 69 && f.Name[..64].All(Uri.IsHexDigit) && f.LinkTarget is null)
                .OrderByDescending(f => f.LastWriteTimeUtc);

        private sealed class ColorConverter : JsonConverter<Color>
        {
            public override Color Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                int[] value = JsonSerializer.Deserialize<int[]>(ref reader)!;
                return value.Length == 3 ? Color.FromRgb((byte)value[0], (byte)value[1], (byte)value[2])
                    : Color.FromColorIndex((ColorMethod)value[0], (short)value[1]);
            }

            public override void Write(Utf8JsonWriter writer, Color color, JsonSerializerOptions options)
            {
                if (color.HasBookName || color.HasColorName) throw new NotSupportedException("Kleurboek");
                int[] value = color.ColorMethod == ColorMethod.ByColor ? new int[] { color.Red, color.Green, color.Blue }
                    : new[] { (int)color.ColorMethod, color.ColorIndex };
                JsonSerializer.Serialize(writer, value);
            }
        }

        private sealed class VectorConverter : JsonConverter<Vector3d>
        {
            public override Vector3d Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
                new(JsonSerializer.Deserialize<double[]>(ref reader)!);
            public override void Write(Utf8JsonWriter writer, Vector3d value, JsonSerializerOptions options) =>
                JsonSerializer.Serialize(writer, value.ToArray());
        }

        private sealed class MatrixConverter : JsonConverter<Matrix3d>
        {
            public override Matrix3d Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
                new(JsonSerializer.Deserialize<double[]>(ref reader)!);
            public override void Write(Utf8JsonWriter writer, Matrix3d value, JsonSerializerOptions options) =>
                JsonSerializer.Serialize(writer, value.ToArray());
        }
    }

    internal static long CacheSize() => SourceCache.Files().Sum(f => f.Length);

    internal static void ClearCache()
    {
        FileCache.Clear();
        foreach (var file in SourceCache.Files()) file.Delete();
    }
}
