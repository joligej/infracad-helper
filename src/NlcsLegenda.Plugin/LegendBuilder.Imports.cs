using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

public static partial class LegendBuilder
{
    private static Database OpenXrefSnapshot(Database loaded)
    {
        var snapshot = new Database(false, true);
        try
        {
            snapshot.ReadDwgFile(loaded.Filename, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
            snapshot.CloseInput(true);
            if (snapshot.FingerprintGuid != loaded.FingerprintGuid || snapshot.VersionGuid != loaded.VersionGuid)
                throw new InvalidOperationException($"Het bronbestand '{Path.GetFileName(loaded.Filename)}' is gewijzigd. Herlaad de xref en probeer opnieuw.");
            return snapshot;
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }

    // bronkopieën alleen hergebruiken binnen één bouwactie
    internal sealed class SymbolImportSession(Database host, Transaction tr) : IDisposable
    {
        private readonly ResourceScope _resources = new();
        public ObjectId ViewIdentity { get; set; }
        public ObjectId SourceViewportId { get; set; }
        public IReadOnlySet<ObjectId> FrozenLayers { get; set; } = new HashSet<ObjectId>();
        private readonly Dictionary<(Database, string, ObjectId), SymbolSnapshot> _sources = new();
        private readonly Dictionary<(ObjectId, string, ObjectId), ObjectId> _definitions = new();
        private readonly List<ObjectId> _importedBlocks = new();

        private readonly Dictionary<string, SymbolSnapshot> _files = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Database> _lineSources = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ObjectId> _lineTypes = new();

        internal IReadOnlyList<string> Files { get; init; } = Array.Empty<string>();

        private Database? ManualSource(string layer)
        {
            string name = LayerNaming.SourceName(layer);
            if (name.Length == 0 || Files.Count == 0) return null;
            var path = Files.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).Equals(name, StringComparison.OrdinalIgnoreCase));
            if (path is null) throw new InvalidOperationException($"Kies de bron van de eigen laag '{layer}' opnieuw.");
            if (!_lineSources.TryGetValue(path, out var source))
                _lineSources.Add(path, source = _resources.Own(SourceFile.Open(path)));
            return source;
        }

        internal LayerDisplayStyle? ManualStyle(string name)
        {
            if (ManualSource(name) is not { } source) return null;
            using var read = source.TransactionManager.StartTransaction();
            var layers = (LayerTable)read.GetObject(source.LayerTableId, OpenMode.ForRead);
            string local = LayerNaming.LocalName(name);
            if (!layers.Has(local)) throw new InvalidOperationException($"De eigen bronlaag '{name}' ontbreekt.");
            var layer = (LayerTableRecord)read.GetObject(layers[local], OpenMode.ForRead);
            var style = SourceViewport.LayerStyle(layer, read);
            style.FileLinetype = SourceFile.From(layer.LinetypeObjectId);
            return style;
        }

        internal SymbolSample? ManualSymbol(string layer, string block)
        {
            if (ManualSource(layer) is not { } source) return null;
            using var read = source.TransactionManager.StartTransaction();
            var parents = new List<BlockReference>();
            string localLayer = LayerNaming.LocalName(layer), localBlock = LayerNaming.LocalName(block);
            var symbol = Commands.ExampleEntities(source, read, includeXrefs: false, parents)
                .OfType<BlockReference>()
                .FirstOrDefault(br => br.Layer.Equals(localLayer, StringComparison.OrdinalIgnoreCase)
                    && !((BlockTableRecord)read.GetObject(br.BlockTableRecord, OpenMode.ForRead)).IsFromExternalReference
                    && DrawingAnalyzer.BlockName(br, read).Equals(localBlock, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Symbool '{block}' ontbreekt op laag '{layer}'.");

            LayerDisplayStyle? parent = null, parentLayer = null;
            foreach (var reference in parents)
            {
                parentLayer = DrawingAnalyzer.EntityLayerStyle(reference, read, parentLayer);
                parent = DrawingAnalyzer.EntityStyle(reference, read, parent, parentLayer);
            }
            var layerStyle = DrawingAnalyzer.EntityLayerStyle(symbol, read, parentLayer);
            var style = DrawingAnalyzer.EntityStyle(symbol, read, parent, layerStyle);
            style.RememberLinetype(source, read);
            layerStyle.RememberLinetype(source, read);
            return new SymbolSample(block, "", SymbolTransform.Identity)
            {
                File = SourceFile.From(symbol.ObjectId), InsertionLayerStyle = layerStyle, InsertionStyle = style
            };
        }

        private SymbolSnapshot FileSnapshot(SourceFile file)
        {
            if (!_files.TryGetValue(file.Path, out var snapshot))
                _files.Add(file.Path, snapshot = _resources.Own(new SymbolSnapshot(file.Open(), file.Path)));
            return snapshot;
        }

        public Entity ImportFileEntity(SourceFile file, ObjectId owner)
        {
            var database = FileSnapshot(file).Database;
            var id = database.GetObjectId(false, new Handle(file.Handle), 0);
            using var ids = new ObjectIdCollection { id };
            using var mapping = new IdMapping();
            database.WblockCloneObjects(ids, owner, mapping, DuplicateRecordCloning.Ignore, false);
            TrackBlocks(mapping);
            return (Entity)tr.GetObject(mapping[id].Value, OpenMode.ForWrite);
        }

        public ObjectId ResolveLinetype(LayerDisplayStyle style)
        {
            var table = (LinetypeTable)tr.GetObject(host.LinetypeTableId, OpenMode.ForRead);
            if (style.LinetypeIdentity == "Continuous" || style.Linetype.Equals("Continuous", StringComparison.OrdinalIgnoreCase)) return table["Continuous"];
            if (_lineTypes.TryGetValue(style.LinetypeIdentity, out var existing)) return existing;
            if (style.FileLinetype is { } file)
            {
                if (!_lineSources.TryGetValue(file.Path, out var source))
                    _lineSources.Add(file.Path, source = _resources.Own(file.Open()));
                using var read = source.TransactionManager.StartTransaction();
                var id = source.GetObjectId(false, new Handle(file.Handle), 0);
                return _lineTypes[style.LinetypeIdentity] = LegendLinetypes.Resolve(host, tr, id, read);
            }
            if (!table.Has(style.Linetype))
                throw new InvalidOperationException($"Linetype '{style.Linetype}' ontbreekt.");
            return LegendLinetypes.Resolve(host, tr, table[style.Linetype]);
        }

        public Hatch CopyHatch(HatchSample sample, ObjectId owner)
        {
            if (sample.File is { } file)
                return CopyPattern(FileSnapshot(file), new Handle(file.Handle), owner);
            var original = sample.SourceId.OriginalDatabase;
            if (original == host) return (Hatch)((Hatch)tr.GetObject(sample.SourceId, OpenMode.ForRead)).Clone();
            string prefix = string.IsNullOrEmpty(sample.SourceXref) ? string.Empty : sample.SourceXref + "|";
            var key = (original, prefix, ViewIdentity);
            if (!_sources.TryGetValue(key, out var snapshot))
                _sources.Add(key, snapshot = _resources.Own(new SymbolSnapshot(OpenXrefSnapshot(original), prefix + ViewIdentity)));
            return CopyPattern(snapshot, sample.SourceId.NonForwardedHandle, owner);
        }

        private Hatch CopyPattern(SymbolSnapshot snapshot, Handle handle, ObjectId owner)
        {
            ObjectId copyId;
            using (var sourceTr = snapshot.Database.TransactionManager.StartTransaction())
            {
                var sourceId = snapshot.Database.GetObjectId(false, handle, 0);
                using var copy = (Hatch)((Hatch)sourceTr.GetObject(sourceId, OpenMode.ForRead)).Clone();
                copy.XData = null;
                var model = (BlockTableRecord)sourceTr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(snapshot.Database), OpenMode.ForWrite);
                copyId = model.AppendEntity(copy); sourceTr.AddNewlyCreatedDBObject(copy, true);
                copy.Associative = false; copy.RemoveAssociatedObjectIds();
                sourceTr.Commit();
            }
            using var ids = new ObjectIdCollection { copyId };
            using var mapping = new IdMapping();
            snapshot.Database.WblockCloneObjects(ids, owner, mapping, DuplicateRecordCloning.Ignore, false);
            return (Hatch)tr.GetObject(mapping[copyId].Value, OpenMode.ForWrite);
        }

        public ObjectId ImportExploded(ObjectId sourceId, string sourceXref)
        {
            ObjectId Explode(Database database, Transaction transaction, ObjectId id)
            {
                var table = (BlockTable)transaction.GetObject(database.BlockTableId, OpenMode.ForWrite);
                using var block = new BlockTableRecord { Name = "NLCS_ROW_" + Guid.NewGuid().ToString("N") };
                table.Add(block); transaction.AddNewlyCreatedDBObject(block, true);
                var previous = HostApplicationServices.WorkingDatabase;
                try
                {
                    HostApplicationServices.WorkingDatabase = database;
                    using var pieces = new TransientObjects(); ((Entity)transaction.GetObject(id, OpenMode.ForRead)).Explode(pieces.Items);
                    foreach (var entity in pieces.Items.Cast<DBObject>().OfType<Entity>())
                    {
                        entity.SetDatabaseDefaults(database);
                        block.AppendEntity(entity); transaction.AddNewlyCreatedDBObject(entity, true);
                    }
                }
                finally { HostApplicationServices.WorkingDatabase = previous; }
                return block.ObjectId;
            }
            if (sourceId.OriginalDatabase == host)
            {
                var local = Explode(host, tr, sourceId); _importedBlocks.Add(local); return local;
            }
            string prefix = sourceXref.Length > 0 ? sourceXref + "|" : "";
            var key = (sourceId.OriginalDatabase, prefix, ViewIdentity);
            if (!_sources.TryGetValue(key, out var snapshot))
                _sources.Add(key, snapshot = _resources.Own(new SymbolSnapshot(OpenXrefSnapshot(sourceId.OriginalDatabase), prefix + ViewIdentity)));
            ObjectId copy;
            using (var sourceTr = snapshot.Database.TransactionManager.StartTransaction())
            {
                var original = snapshot.Database.GetObjectId(false, sourceId.NonForwardedHandle, 0);
                copy = Explode(snapshot.Database, sourceTr, original); sourceTr.Commit();
            }
            using var ids = new ObjectIdCollection { copy }; using var mapping = new IdMapping();
            snapshot.Database.WblockCloneObjects(ids, host.BlockTableId, mapping, DuplicateRecordCloning.Ignore, false);
            TrackBlocks(mapping); return mapping[copy].Value;
        }

        public Entity ImportPrimitive(ObjectId sourceId, ObjectId owner, string sourceXref)
        {
            using var ids = new ObjectIdCollection { sourceId };
            using var mapping = new IdMapping();
            if (sourceId.OriginalDatabase == host)
                host.DeepCloneObjects(ids, owner, mapping, false);
            else
            {
                string prefix = string.IsNullOrEmpty(sourceXref) ? string.Empty : sourceXref + "|";
                var key = (sourceId.OriginalDatabase, prefix, ViewIdentity);
                if (!_sources.TryGetValue(key, out var snapshot))
                    _sources.Add(key, snapshot = _resources.Own(new SymbolSnapshot(OpenXrefSnapshot(sourceId.OriginalDatabase), prefix + ViewIdentity)));
                sourceId = snapshot.Database.GetObjectId(false, sourceId.NonForwardedHandle, 0);
                ids.Clear(); ids.Add(sourceId);
                snapshot.Database.WblockCloneObjects(ids, owner, mapping, DuplicateRecordCloning.Ignore, false);
            }
            TrackBlocks(mapping);
            return (Entity)tr.GetObject(mapping[sourceId].Value, OpenMode.ForWrite);
        }

        public BlockReference ImportReference(ObjectId sourceId, ObjectId owner, string sourceXref)
        {
            using var ids = new ObjectIdCollection { sourceId };
            using var mapping = new IdMapping();
            if (sourceId.OriginalDatabase == host)
                host.DeepCloneObjects(ids, owner, mapping, false);
            else
            {
                var source = (BlockReference)tr.GetObject(sourceId, OpenMode.ForRead);
                Import(source.BlockTableRecord, sourceXref);
                string prefix = string.IsNullOrEmpty(sourceXref) ? string.Empty : sourceXref + "|";
                var snapshot = _sources[(sourceId.OriginalDatabase, prefix, ViewIdentity)];
                var localId = snapshot.Database.GetObjectId(false, sourceId.NonForwardedHandle, 0);
                ids.Clear(); ids.Add(localId);
                snapshot.Database.WblockCloneObjects(ids, owner, mapping, DuplicateRecordCloning.Ignore, false);
                sourceId = localId;
            }
            TrackBlocks(mapping);
            var copy = (BlockReference)tr.GetObject(mapping[sourceId].Value, OpenMode.ForWrite);
            return ResetTransform(copy);
        }

        public BlockReference ResetTransform(BlockReference copy)
        {
            var inverse = copy.BlockTransform.Inverse();
            foreach (ObjectId id in copy.AttributeCollection)
                TransformPlanarSymbol((AttributeReference)tr.GetObject(id, OpenMode.ForWrite), inverse);
            copy.BlockTransform = Matrix3d.Identity;
            return copy;
        }

        public ObjectId Import(ObjectId definitionId, string? sourceXref = null)
        {
            var original = definitionId.OriginalDatabase;
            if (original == host) return definitionId;
            var definition = (BlockTableRecord)tr.GetObject(definitionId, OpenMode.ForRead);
            int separator = definition.Name.LastIndexOf('|');
            string xrefPrefix = sourceXref is null ? (separator >= 0 ? definition.Name[..(separator + 1)] : string.Empty)
                : string.IsNullOrEmpty(sourceXref) ? string.Empty : sourceXref + "|";
            if (_definitions.TryGetValue((definitionId, xrefPrefix, ViewIdentity), out var cached)) return cached;
            var key = (original, xrefPrefix, ViewIdentity);
            if (!_sources.TryGetValue(key, out var snapshot))
                _sources.Add(key, snapshot = _resources.Own(new SymbolSnapshot(OpenXrefSnapshot(original), xrefPrefix + ViewIdentity)));
            // anonieme xref-blokken krijgen in de host een andere naam
            var sourceId = snapshot.Database.GetObjectId(false, definitionId.NonForwardedHandle, 0);
            using var ids = new ObjectIdCollection { sourceId };
            using var mapping = new IdMapping();
            snapshot.Database.WblockCloneObjects(ids, host.BlockTableId, mapping, DuplicateRecordCloning.Ignore, false);
            TrackBlocks(mapping);
            var hostLayers = (LayerTable)tr.GetObject(host.LayerTableId, OpenMode.ForRead);
            foreach (IdPair pair in mapping)
                if (snapshot.OriginalLayers.TryGetValue(pair.Key, out var layerName) && layerName != "0" && hostLayers.Has(xrefPrefix + layerName))
                {
                    var from = (LayerTableRecord)tr.GetObject(hostLayers[xrefPrefix + layerName], OpenMode.ForRead);
                    var to = (LayerTableRecord)tr.GetObject(pair.Value, OpenMode.ForWrite);
                    var style = SourceViewport.LayerStyle(from, tr, SourceViewportId);
                    to.Color = style.Color; to.LineWeight = style.LineWeight; to.Transparency = style.Transparency.ToAutoCadValue();
                    to.IsOff = from.IsOff; to.IsFrozen = from.IsFrozen || FrozenLayers.Contains(from.ObjectId); to.IsPlottable = from.IsPlottable;
                    to.LinetypeObjectId = ResolveLinetype(style);
                }
            var mapped = mapping[sourceId];
            if (mapped.Value.IsNull || mapped.Value.Database != host)
                throw new InvalidOperationException("Het symbool is niet naar de hostdatabase gekopieerd.");

            _definitions.Add((definitionId, xrefPrefix, ViewIdentity), mapped.Value);
            return mapped.Value;
        }

        private void TrackBlocks(IdMapping mapping)
        {
            foreach (IdPair pair in mapping)
                if (pair.IsCloned && pair.Value.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockTableRecord)))
                    && !_importedBlocks.Contains(pair.Value)) _importedBlocks.Add(pair.Value);
        }
        public void Dispose()
        {
            using var resources = _resources;
            {
                for (int pass = 0; pass < _importedBlocks.Count; pass++)
                {
                    bool erased = false;
                    foreach (var block in _importedBlocks.Where(id => !id.IsErased)
                        .Select(id => tr.GetObject(id, OpenMode.ForWrite)).OfType<BlockTableRecord>()
                        .Where(block => block.GetBlockReferenceIds(true, false).Count == 0))
                    { block.Erase(); erased = true; }
                    if (!erased) break;
                }
            }
        }
    }

    private sealed class SymbolSnapshot : IDisposable
    {
        public Database Database { get; }
        public Dictionary<ObjectId, string> OriginalLayers { get; }

        public SymbolSnapshot(Database loaded, string xrefPrefix)
        {
            Database = loaded;
            try
            {
                using var transaction = Database.TransactionManager.StartTransaction();
                // aparte bronruimte voor koppelingen met verschillende laaginstellingen
                string identity = Database.FingerprintGuid + Database.VersionGuid + xrefPrefix;
                string prefix = "NLCS_SRC_" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(identity)))[..20] + "_";
                var originalLayers = new Dictionary<ObjectId, string>();
                foreach (var tableId in new[] { Database.BlockTableId, Database.LayerTableId, Database.LinetypeTableId, Database.TextStyleTableId })
                    foreach (ObjectId id in (SymbolTable)transaction.GetObject(tableId, OpenMode.ForRead))
                    {
                        var record = (SymbolTableRecord)transaction.GetObject(id, OpenMode.ForRead);
                        if (record.IsDependent || record is BlockTableRecord { IsLayout: true } or BlockTableRecord { IsFromExternalReference: true }) continue;
                        if (record is LayerTableRecord layer)
                        {
                            layer.UpgradeOpen();
                            layer.IsLocked = false;
                            originalLayers[id] = record.Name;
                            if (record.Name == "0") continue;
                        }
                        if (record is LinetypeTableRecord && (record.Name.Equals("ByLayer", StringComparison.OrdinalIgnoreCase)
                            || record.Name.Equals("ByBlock", StringComparison.OrdinalIgnoreCase) || record.Name.Equals("Continuous", StringComparison.OrdinalIgnoreCase))) continue;
                        record.UpgradeOpen();
                        record.Name = prefix + record.Handle;
                    }
                var materials = (DBDictionary)transaction.GetObject(Database.MaterialDictionaryId, OpenMode.ForWrite);
                var materialEntries = new List<(string Key, ObjectId Value)>();
                foreach (DBDictionaryEntry item in materials) materialEntries.Add((item.Key, item.Value));
                var reserved = new HashSet<string>(new[] { "ByLayer", "ByBlock", "Global" }, StringComparer.OrdinalIgnoreCase);
                foreach (var item in materialEntries.Where(item => !reserved.Contains(item.Key)))
                {
                    string name = prefix + item.Value.Handle;
                    materials.SetName(item.Key, name);
                    ((Material)transaction.GetObject(item.Value, OpenMode.ForWrite)).Name = name;
                }

                OriginalLayers = originalLayers;
                transaction.Commit();
            }
            catch { Database.Dispose(); throw; }
        }
        public void Dispose() => Database.Dispose();
    }
}
