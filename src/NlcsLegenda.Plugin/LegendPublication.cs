using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

internal static class LegendPublication
{
    internal static int Write(Database db, Transaction tr, LegendRegistry registry, string target, ObjectId space)
    {
        target = Path.GetFullPath(target);
        if (!Path.GetExtension(target).Equals(".dwg", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Kies een DWG voor de publicatie.");

        var previous = new FileInfo(target);
        bool replace = previous.Exists;
        FileIdentity? identity = null;
        if (replace) identity = FileIdentity.Read(target) ?? throw new IOException("Het doelbestand is verdwenen.");
        var checkedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool IsTarget(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string full = Path.GetFullPath(path);
            return full.Equals(target, StringComparison.OrdinalIgnoreCase)
                || identity.HasValue && checkedPaths.Add(full) && FileIdentity.Read(full) == identity;
        }

        foreach (Autodesk.AutoCAD.ApplicationServices.Document open in AcApp.DocumentManager)
            if (IsTarget(open.Name)) throw new InvalidOperationException("Kies een bestand dat niet geopend is.");
        if (IsTarget(db.Filename) || registry.Legends.Any(l => IsTarget(l.Settings.ExampleLibraryPath)
                || IsTarget(l.Settings.ProjectDescriptionsPath) || l.Settings.SourceFiles.Any(IsTarget)))
            throw new InvalidOperationException("Kies een aparte DWG voor de publicatie.");
        var folder = string.IsNullOrEmpty(db.Filename) ? Environment.CurrentDirectory
            : Path.GetDirectoryName(Path.GetFullPath(db.Filename))!;
        foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
        {
            var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
            if (block.IsFromExternalReference && (IsTarget(block.GetXrefDatabase(false)?.Filename)
                || !string.IsNullOrWhiteSpace(block.PathName) && IsTarget(Path.GetFullPath(block.PathName, folder))))
                throw new InvalidOperationException("Het gekozen bestand is een bron-xref.");
        }
        if (replace)
        {
            if (previous.Length == 0) throw new InvalidOperationException("De gekozen DWG is leeg. Kies een andere naam.");
            using var existing = SourceFile.Open(target);
            using var read = existing.TransactionManager.StartTransaction();
            var data = (DBDictionary)read.GetObject(existing.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (data.Contains(LegendStore.RegistryRoot) || data.Contains(ExampleLibrary.CatalogKey))
                throw new InvalidOperationException("De gekozen DWG bevat bewerkbare legenda's of een voorbeeldenbibliotheek. Kies een andere naam.");
            read.Commit();
        }

        var groups = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
        var members = new HashSet<ObjectId>();
        var visibleBlocks = new Dictionary<ObjectId, bool>();
        bool Visible(Entity entity)
        {
            if (!Printable(entity, tr)) return false;
            if (entity is not BlockReference reference) return true;
            var id = reference.BlockTableRecord;
            if (visibleBlocks.TryGetValue(id, out bool visible)) return visible;
            visibleBlocks[id] = false;
            var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
            if (block.IsFromExternalReference) throw new InvalidOperationException("Een voorbeeld verwijst nog naar een xref.");
            return visibleBlocks[id] = LegendManagement.Entities(block.Cast<ObjectId>(), tr, OpenMode.ForRead).Any(Visible);
        }

        int count = 0;
        foreach (var legend in registry.Legends.Where(l => groups.Contains(l.GroupName)))
        {
            var group = (Group)tr.GetObject(groups.GetAt(legend.GroupName), OpenMode.ForRead);
            int before = members.Count;
            foreach (var entity in LegendManagement.Entities(group.GetAllEntityIds(), tr, OpenMode.ForRead)
                         .Where(e => e.OwnerId == space && Visible(e)))
                members.Add(entity.ObjectId);
            if (members.Count > before) count++;
        }
        if (count == 0) throw new InvalidOperationException("Geen zichtbare legenda's in deze ruimte.");

        var owner = (BlockTableRecord)tr.GetObject(space, OpenMode.ForRead);
        bool paper = space != SymbolUtilityServices.GetBlockModelSpaceId(db);
        var units = paper ? UnitsValue.Millimeters : db.Insunits;
        var origin = paper ? Point3d.Origin : db.Insbase;
        var order = (DrawOrderTable)tr.GetObject(owner.DrawOrderTableId, OpenMode.ForRead);
        using var sequence = order.GetFullDrawOrder(0);
        using var ids = new ObjectIdCollection(sequence.Cast<ObjectId>().Where(members.Contains).ToArray());
        if (ids.Count != members.Count) throw new InvalidOperationException("De tekenvolgorde is onvolledig.");
        string file = Path.Join(Path.GetDirectoryName(target)!, Guid.NewGuid().ToString("N") + ".dwg");
        try
        {
            using (var output = new Database(true, true))
            {
                output.Insunits = units;
                output.Insbase = origin;
                output.Ltscale = db.Ltscale;
                output.Measurement = db.Measurement;
                output.Pdmode = db.Pdmode;
                output.Pdsize = db.Pdsize;
                using var mapping = new IdMapping();
                var model = SymbolUtilityServices.GetBlockModelSpaceId(output);
                db.WblockCloneObjects(ids, model, mapping, DuplicateRecordCloning.Replace, false);
                using (var write = output.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)write.GetObject(model, OpenMode.ForRead);
                    using var sorted = new ObjectIdCollection(ids.Cast<ObjectId>().Select(id => mapping[id].Value).ToArray());
                    ((DrawOrderTable)write.GetObject(ms.DrawOrderTableId, OpenMode.ForWrite)).SetRelativeDrawOrder(sorted);
                    foreach (ObjectId id in (BlockTable)write.GetObject(output.BlockTableId, OpenMode.ForRead))
                    {
                        var block = (BlockTableRecord)write.GetObject(id, OpenMode.ForRead);
                        if (block.IsFromExternalReference) throw new InvalidOperationException("Een voorbeeld verwijst nog naar een xref.");
                        foreach (var entity in block.Cast<ObjectId>().ToArray()
                                     .Select(id => write.GetObject(id, OpenMode.ForRead)).OfType<Entity>().Where(e => e is not Viewport))
                        {
                            if (entity is UnderlayReference or PointCloud or PointCloudEx || entity is RasterImage and not Wipeout)
                                throw new InvalidOperationException("Een voorbeeld bevat een gekoppelde onderlegger, puntenwolk of afbeelding. Kies een zelfstandig voorbeeld.");
                            write.GetObject(entity.ObjectId, OpenMode.ForWrite, false, true);
                            if (!Printable(entity, write)) { entity.Erase(); continue; }
                            if (entity is Hatch hatch && hatch.Associative)
                            {
                                hatch.Associative = false;
                                hatch.RemoveAssociatedObjectIds();
                            }
                            LegendManagement.RemoveRowData(entity, write);
                        }
                    }
                    RestoreBlockOrder(mapping, tr, write);
                    var groupsOut = (DBDictionary)write.GetObject(output.GroupDictionaryId, OpenMode.ForRead);
                    foreach (var id in groupsOut.Cast<DBDictionaryEntry>().Select(g => g.Value).ToArray())
                        write.GetObject(id, OpenMode.ForWrite).Erase();
                    var apps = (RegAppTable)write.GetObject(output.RegAppTableId, OpenMode.ForRead);
                    if (apps.Has(LegendManagement.RowApplication))
                        write.GetObject(apps[LegendManagement.RowApplication], OpenMode.ForWrite).Erase();
                    write.Commit();
                }
                output.UpdateExt(true);
                output.SaveAs(file, DwgVersion.Current);
            }
            using (var check = new Database(false, true))
            {
                check.ReadDwgFile(file, FileOpenMode.OpenForReadAndAllShare, true, "");
                check.CloseInput(true);
                using var read = check.TransactionManager.StartTransaction();
                var model = (BlockTableRecord)read.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(check), OpenMode.ForRead);
                if (check.Insunits != units || !check.Insbase.IsEqualTo(origin) || model.Cast<ObjectId>().Count() != ids.Count
                    || ((RegAppTable)read.GetObject(check.RegAppTableId, OpenMode.ForRead)).Has(LegendManagement.RowApplication)
                    || ((DBDictionary)read.GetObject(check.NamedObjectsDictionaryId, OpenMode.ForRead)).Contains(LegendStore.RegistryRoot))
                    throw new InvalidDataException("Controle van de gepubliceerde DWG mislukt.");
                read.Commit();
            }
            if (replace && (FileIdentity.Read(target) != identity || previous.LastWriteTimeUtc != File.GetLastWriteTimeUtc(target)))
                throw new IOException("Het doelbestand is intussen gewijzigd. Controleer het bestand en publiceer opnieuw.");
            File.Move(file, target, replace);
            return count;
        }
        finally { if (File.Exists(file)) File.Delete(file); }
    }

    // arceringen achter het lijnwerk, ook binnen voorbeeldblokken
    private static void RestoreBlockOrder(IdMapping mapping, Transaction read, Transaction write)
    {
        var translated = mapping.Cast<IdPair>().Where(p => p.IsCloned && !p.Value.IsNull && !p.Value.IsErased)
            .ToDictionary(p => p.Key, p => p.Value);
        var blockClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockTableRecord));
        foreach (var (source, target) in translated)
        {
            if (!target.ObjectClass.IsDerivedFrom(blockClass)) continue;
            var block = (BlockTableRecord)read.GetObject(source, OpenMode.ForRead);
            if (block.IsLayout) continue;
            var copy = (BlockTableRecord)write.GetObject(target, OpenMode.ForRead);
            var order = (DrawOrderTable)read.GetObject(block.DrawOrderTableId, OpenMode.ForRead);
            using var ids = new ObjectIdCollection();
            using var sequence = order.GetFullDrawOrder(0);
            foreach (ObjectId id in sequence)
                if (translated.TryGetValue(id, out var clone) && write.GetObject(clone, OpenMode.ForRead).OwnerId == target)
                    ids.Add(clone);
            if (ids.Count > 1)
                ((DrawOrderTable)write.GetObject(copy.DrawOrderTableId, OpenMode.ForWrite)).SetRelativeDrawOrder(ids);
        }
    }

    private static bool Printable(Entity entity, Transaction tr) =>
        entity.Visible && entity is not Viewport && tr.GetObject(entity.LayerId, OpenMode.ForRead)
            is LayerTableRecord { IsOff: false, IsFrozen: false, IsPlottable: true };
}
