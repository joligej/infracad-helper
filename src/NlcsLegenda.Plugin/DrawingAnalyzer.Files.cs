using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed record SourceFile(string Path, string Version, long Handle)
{
    internal static SourceFile From(ObjectId id) => new(id.Database.Filename, id.Database.VersionGuid, id.Handle.Value);

    internal static Database Open(string path)
    {
        var db = new Database(false, true);
        try
        {
            db.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, "");
            db.CloseInput(true);
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    internal Database Open()
    {
        var db = Open(Path);
        if (db.VersionGuid == Version) return db;
        db.Dispose();
        throw new IOException($"De bron is gewijzigd tijdens het bijwerken. Probeer opnieuw met {Path}.");
    }

    internal static void Reconnect(Database host, Transaction tr, LegendDefinition legend)
    {
        var settings = legend.Settings;
        var drawings = new List<(string Fingerprint, string Name, string Id)>();
        if (settings.SourceFiles.Count > 0)
        {
            foreach (string path in settings.SourceFiles)
            {
                if (string.Equals(host.Filename, path, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Kies een andere tekening als bron.");
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                using var source = Open(path);
                drawings.Add((source.FingerprintGuid, name, source.FingerprintGuid + ":" + name.ToUpperInvariant()));
            }
        }
        else
        {
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(host), OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (tr.GetObject(id, OpenMode.ForRead) is not BlockReference insert
                    || tr.GetObject(insert.BlockTableRecord, OpenMode.ForRead) is not BlockTableRecord { IsFromExternalReference: true } block
                    || block.GetXrefDatabase(false) is not { } xref) continue;
                drawings.Add((xref.FingerprintGuid, block.Name, xref.FingerprintGuid + ":" + id.NonForwardedHandle));
            }
        }

        // alleen een eenduidige wissel van dezelfde tekening
        var sources = LegendArchive.Sources(legend).Distinct().Where(s => s.SourceHandle.Length > 0 && !s.DrawingId.Contains('>'))
            .GroupBy(s => s.DrawingId.Split(':')[0], StringComparer.OrdinalIgnoreCase);
        var map = new Dictionary<LegendSource, LegendSource>();
        foreach (var group in sources.Where(g => g.Key.Length > 0))
        {
            var targets = drawings.Where(d => d.Fingerprint.Equals(group.Key, StringComparison.OrdinalIgnoreCase)).ToList();
            if (targets.Count == 0) continue;
            var old = group.Where(s => s.Id.Equals(LayerNaming.SourceName(s.Layer) + ":" + s.SourceHandle,
                StringComparison.OrdinalIgnoreCase)).ToList();
            if (old.Count == 0) continue;
            if (targets.Count != 1 || old.Select(s => s.DrawingId).Distinct().Skip(1).Any())
                throw new InvalidOperationException("Meerdere invoegingen van dezelfde bron. Kies één bron of gebruik de bestaande xrefs.");
            var target = targets[0];
            foreach (var item in old)
                map[item] = item with { DrawingId = target.Id, Id = target.Name.ToUpperInvariant() + ":" + item.SourceHandle,
                    Layer = target.Name + "|" + LayerNaming.LocalName(item.Layer) };
        }
        foreach (var link in settings.ManualEntries.Select(m => m.Link).OfType<LegendObjectLink>()
            .Where(l => l is { Component.Length: 0, MapViewportHandle.Length: 0 }))
        {
            var targets = drawings.Where(d => d.Fingerprint == link.DrawingId).ToArray();
            if (targets.Length != 1) continue;
            var target = targets[0];
            if (settings.SourceFiles.Count == 0)
            {
                if (link.SourceName.Length == 0) continue;
                link.ContainerHandles.Insert(0, target.Id[(link.DrawingId.Length + 1)..]);
                link.SourceName = "";
            }
            else
            {
                if (link.SourceName.Length == 0)
                {
                    if (link.ContainerHandles.Count == 0) continue;
                    var ids = LegendManagement.ResolveHandles(host, new[] { link.ContainerHandles[0] }, out _);
                    if (ids.Length == 0 || tr.GetObject(ids[0], OpenMode.ForRead) is not BlockReference insert
                        || tr.GetObject(insert.BlockTableRecord, OpenMode.ForRead) is not BlockTableRecord { IsFromExternalReference: true } block
                        || block.GetXrefDatabase(false)?.FingerprintGuid != link.DrawingId) continue;
                    link.ContainerHandles.RemoveAt(0);
                }
                link.SourceName = target.Name;
            }
        }

        Remap(legend, settings, map);
    }

    internal static void Remap(LegendDefinition legend, LegendSettings settings, IReadOnlyDictionary<LegendSource, LegendSource> map)
    {
        if (map.Count == 0) return;
        foreach (var list in legend.Rows.Concat(legend.ApprovedRows).Select(r => r.Sources)
            .Concat(settings.SourceRows.Concat(settings.FinalSourceRows).Select(r => r.Sources))
            .Concat(settings.RowChoices.Select(c => c.Sources))
            .Concat(settings.ManualEntries.Select(m => m.LinkedSources)))
            for (int i = 0; i < list.Count; i++)
                if (map.TryGetValue(list[i], out var mapped)) list[i] = mapped;
    }

    internal static string Stamp(LegendSettings settings, Dictionary<string, string> hashes)
    {
        if (settings.SourceFiles.Count == 0) return "";
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var path in settings.SourceFiles.Append(settings.ProjectDescriptionsPath).Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            if (!hashes.TryGetValue(path, out string? digest)) hashes[path] = digest = Hash(path);
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes(path));
            hash.AppendData(Convert.FromHexString(digest));
        }
        var library = settings.ExampleLibraryPath;
        if (!string.IsNullOrWhiteSpace(library))
        {
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes(library));
            if (File.Exists(library))
            {
                if (!hashes.TryGetValue(library, out string? digest)) hashes[library] = digest = Hash(library);
                hash.AppendData(Convert.FromHexString(digest));
            }
        }
        if (settings.IncludeDate) hash.AppendData(BitConverter.GetBytes(DateTime.Today.Ticks));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    internal static string Hash(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Convert.ToHexString(SHA256.HashData(file));
    }
}

public static partial class DrawingAnalyzer
{
    private sealed record FileLayers(List<LayerSample> Samples, Dictionary<string, string> Descriptions,
        HashSet<string> Suppressed, Dictionary<(string Layer, NlcsDrawType Type), int> Unmapped,
        Dictionary<(string Layer, string Kind, string Reason), int> Skipped);

    // alleen losse waarden en handles, geen open tekening of object-id
    private static readonly ConditionalWeakTable<object, Dictionary<string, FileLayers>> FileCache = new();

    private static string CollectFiles(Database host, Collector target, LegendSettings settings)
    {
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var cache = FileCache.GetOrCreateValue(LegendTimings.Session(host));
        bool complete = true;
        string filters = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            settings.Scale, settings.IncludeInvisibleLayers, settings.IncludedStatuses, settings.IncludedDrawTypes,
            settings.ExcludedDisciplines, settings.ExcludedHoofdgroepen, settings.ExcludedEntries, settings.CustomStatuses,
            settings.CustomLayerRules, settings.Klic, settings.GenericManholes, settings.MergeSymbolSizes,
            settings.RowChoices, excluded = target.Exclusions.Select(e => new { e.Id, e.Status, e.Type })
        })));
        foreach (var path in settings.SourceFiles)
        {
            if (string.Equals(host.Filename, path, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("De legenda kan niet naar de eigen tekening verwijzen.");
            string name = Path.GetFileNameWithoutExtension(path);
            if (target.DrawingIds.ContainsKey(name))
                throw new InvalidOperationException($"Kies één DWG met de naam '{name}'.");
            var timer = Stopwatch.StartNew();
            string digest = SourceFile.Hash(path);
            string key = digest + filters + path;
            string stage = "hergebruikt";
            if (!cache.TryGetValue(key, out var file))
            {
                file = SourceCache.Read(key);
                stage = "lokaal hergebruikt";
                if (file is null)
                {
                    stage = "gelezen";
                    file = ReadFile(host, path, name, settings, target);
                    if (SourceFile.Hash(path) != digest) throw new IOException($"Bron gewijzigd tijdens het lezen: {path}");
                    SourceCache.Save(key, file);
                }
                if (file.Samples.All(s => s.KlicObjects.All(o => o.ReadIssues.Count == 0)))
                {
                    if (cache.Count >= 12) cache.Remove(cache.Keys.First());
                    cache.Add(key, file);
                }
                else complete = false;
            }
            hashes[path] = digest;
            target.DrawingIds[name] = digest;
            target.FileSamples.AddRange(file.Samples);
            target.Suppressed.UnionWith(file.Suppressed);
            foreach (var pair in file.Descriptions) target.FileDescriptions.Add(pair.Key, pair.Value);
            foreach (var pair in file.Unmapped) target.Unmapped[pair.Key] = pair.Value;
            foreach (var pair in file.Skipped) target.Skipped[pair.Key] = pair.Value;
            foreach (var sample in file.Samples)
            {
                (sample.Description is null ? target.NlcsSourceLayers : target.CustomSourceLayers).Add(sample.Parsed.Raw);
                foreach (var source in sample.Sources) target.CurrentSources[source.Id] = source;
            }
            LegendTimings.Record(host, path, timer.ElapsedMilliseconds, stage);
        }
        return complete ? SourceFile.Stamp(settings, hashes) : "";
    }

    private static FileLayers ReadFile(Database host, string path, string name,
        LegendSettings settings, Collector target)
    {
        using var source = SourceFile.Open(path);
        using var read = source.TransactionManager.StartTransaction();
        using var metadata = new KlicSourceMetadata(settings.Klic, source, read, host);
        var layers = (LayerTable)read.GetObject(source.LayerTableId, OpenMode.ForRead);
        var c = new Collector
        {
            Klic = metadata, Layers = layers, ChoiceIndex = target.ChoiceIndex, Exclusions = target.Exclusions,
            KlicGroupFields = target.KlicGroupFields, TrackSuppressedContents = true, Direct = true
        };
        c.DrawingIds[name] = source.FingerprintGuid + ":" + name.ToUpperInvariant();
        if (((DBDictionary)read.GetObject(source.NamedObjectsDictionaryId, OpenMode.ForRead)).Contains(LegendStore.RegistryRoot))
            c.Excluded = LegendManagement.CollectManagedIds(source, read, LegendStore.Load(source, read));
        CollectFromBlock(SymbolUtilityServices.GetBlockModelSpaceId(source), read, c, settings, new(), 0, Matrix3d.Identity, name);
        var descriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (ObjectId id in layers)
        {
            var layer = (LayerTableRecord)read.GetObject(id, OpenMode.ForRead);
            if (!layer.IsDependent && !string.IsNullOrWhiteSpace(layer.Description))
                descriptions[name + "|" + layer.Name] = layer.Description;
        }
        var samples = Samples(c);
        for (int i = 0; i < samples.Count; i++)
        {
            var sample = samples[i];
            if (sample.Symbol is { } symbol)
            {
                var display = ManagedLegendExamples.Read(source, read, new[] { symbol.ReferenceId },
                    symbol.InsertionStyle, symbol.InsertionLayerStyle);
                samples[i] = sample with { Symbol = symbol with
                {
                    File = SourceFile.From(symbol.ReferenceId), ReferenceId = ObjectId.Null, FileDisplay = display
                }};
            }
            sample.Hatch?.Detach();
        }
        return new(samples, descriptions, c.Suppressed, c.Unmapped, c.Skipped);
    }
}
