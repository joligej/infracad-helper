using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;
using AcColor = Autodesk.AutoCAD.Colors;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    private const string XrefGLayer = "N-WE-VH-KANTVERHARDING-G";
    private const string XrefALayer = "N-WE-VH-VERHARDING_ASFALT_ZWART-A";
    private const string XrefSymbolLayer = "N-WE-RI-VWA_RIOOLPUT-S";

    private static void CreateXrefRenderDwg(string path)
    {
        var prev = HostApplicationServices.WorkingDatabase;
        using var xdb = new Database(true, true);
        HostApplicationServices.WorkingDatabase = xdb;
        try
        {
            using (var tr = xdb.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(xdb.LayerTableId, OpenMode.ForWrite);
                ObjectId LayerC(string n, short ci) { var r = new LayerTableRecord { Name = n, Color = AcColor.Color.FromColorIndex(AcColor.ColorMethod.ByAci, ci) }; var id = lt.Add(r); tr.AddNewlyCreatedDBObject(r, true); return id; }
                var gLayer = LayerC(XrefGLayer, 1);
                var aLayer = LayerC(XrefALayer, 3);
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(xdb), OpenMode.ForWrite);
                using var line = new Line(new Point3d(0, 0, 0), new Point3d(10, 0, 0)) { LayerId = gLayer };
                ms.AppendEntity(line); tr.AddNewlyCreatedDBObject(line, true);
                using var pl = new Polyline();
                pl.AddVertexAt(0, new Point2d(0, 5), 0, 0, 0); pl.AddVertexAt(1, new Point2d(5, 5), 0, 0, 0);
                pl.AddVertexAt(2, new Point2d(5, 10), 0, 0, 0); pl.AddVertexAt(3, new Point2d(0, 10), 0, 0, 0);
                pl.Closed = true; pl.LayerId = aLayer;
                var plId = ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                using var hatch = new Hatch { LayerId = aLayer };
                ms.AppendEntity(hatch); tr.AddNewlyCreatedDBObject(hatch, true);
                hatch.SetHatchPattern(HatchPatternType.PreDefined, "ANSI31");
                hatch.PatternScale = 1.5;
                hatch.PatternAngle = Math.PI / 4.0;
                hatch.Associative = false;
                using (var loop = new ObjectIdCollection { plId }) hatch.AppendLoop(HatchLoopTypes.External, loop);
                hatch.EvaluateHatch(true);

                var symbolLayer = LayerC(XrefSymbolLayer, 2);
                var blocks = (BlockTable)tr.GetObject(xdb.BlockTableId, OpenMode.ForWrite);
                var symbol = new BlockTableRecord { Name = "XREF_RIOOLPUT" };
                var symbolId = blocks.Add(symbol);
                tr.AddNewlyCreatedDBObject(symbol, true);
                var zeroLayer = lt["0"];
                using var circle = new Circle(Point3d.Origin, Vector3d.ZAxis, 2.0) { LayerId = zeroLayer };
                symbol.AppendEntity(circle); tr.AddNewlyCreatedDBObject(circle, true);
                using var label = new DBText
                {
                    Position = new Point3d(-1.0, -3.0, 0),
                    Height = 1.0,
                    TextString = "XREF-SYMBOL",
                    LayerId = zeroLayer
                };
                label.SetDatabaseDefaults();
                symbol.AppendEntity(label); tr.AddNewlyCreatedDBObject(label, true);
                using var symbolReference = new BlockReference(new Point3d(20, 0, 0), symbolId)
                {
                    LayerId = symbolLayer
                };
                ms.AppendEntity(symbolReference); tr.AddNewlyCreatedDBObject(symbolReference, true);
                tr.Commit();
            }
            xdb.SaveAs(path, DwgVersion.Current);
        }
        finally { HostApplicationServices.WorkingDatabase = prev; }
    }

    private static void CreateNestedXrefDwgs(string innerPath, string outerPath)
    {
        CreateXrefRenderDwg(innerPath);
        var prev = HostApplicationServices.WorkingDatabase;
        using var odb = new Database(true, true);
        HostApplicationServices.WorkingDatabase = odb;
        try
        {
            ObjectId iid = odb.AttachXref(innerPath, "INNER");
            using (var tr = odb.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(odb), OpenMode.ForWrite);
                using var br = new BlockReference(Point3d.Origin, iid);
                ms.AppendEntity(br); tr.AddNewlyCreatedDBObject(br, true);
                tr.Commit();
            }
            odb.SaveAs(outerPath, DwgVersion.Current);
        }
        finally { HostApplicationServices.WorkingDatabase = prev; }
    }

    private static ObjectId AttachAndInsert(Database db, string path, string name)
    {
        ObjectId xid = db.AttachXref(path, name);
        using var tr = db.TransactionManager.StartTransaction();
        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
        using var br = new BlockReference(Point3d.Origin, xid);
        ms.AppendEntity(br); tr.AddNewlyCreatedDBObject(br, true);
        tr.Commit();
        return br.ObjectId;
    }

    private static int BuildPlaceXrefLegend(
        Database db, LegendSettings settings, out string err, out string groupName, out ObjectId blockRecordId)
    {
        int entryCount = 0;
        err = "geen";
        groupName = string.Empty;
        blockRecordId = ObjectId.Null;
        try
        {
            using var tr = db.TransactionManager.StartTransaction();
            var registry = LegendStore.Load(db, tr);
            var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog());
            entryCount = analysis.Entries.Count;
            settings.RememberEntries(analysis.Entries);
            var btrId = LegendBuilder.BuildBlock(db, tr, analysis, settings, out _, out var issues);
            if (issues.Count > 0)
                throw new InvalidOperationException("Tekenfouten in legenda: "
                    + string.Join("; ", issues.Select(issue =>
                        $"{issue.Entry} [{issue.SourceLayer}; {issue.Kind}]: {issue.Reason}")));
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            using var br = new BlockReference(Point3d.Origin, btrId);
            ms.AppendEntity(br); tr.AddNewlyCreatedDBObject(br, true);
            var definition = PlaceLegendAtPoint(tr, db, registry, settings, null, btrId, br, new Point3d(200, 0, 0));
            groupName = definition.GroupName;
            blockRecordId = btrId;
            tr.Commit();
        }
        catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException) { err = ex.ToString(); }
        return entryCount;
    }

    private static (int Members, int Entities, int Hatches, int MTexts, int DbTexts) AssertLegendHostOwnership(
        Database db, Transaction tr, string groupName, ObjectId blockRecordId)
    {
        RequireHostObjectId(db, blockRecordId, "legend block record");
        var groupDictionary = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
        RequireHostObjectId(db, groupDictionary.GetAt(groupName), "legend group");
        var group = (Group)tr.GetObject(groupDictionary.GetAt(groupName), OpenMode.ForRead);
        var visitedBlocks = new HashSet<ObjectId>();
        int members = 0, entities = 0, hatches = 0, mtexts = 0, dbtexts = 0;

        void VisitEntity(ObjectId id)
        {
            RequireHostObjectId(db, id, "legend entity");
            if (tr.GetObject(id, OpenMode.ForRead) is not Entity entity)
                return;
            entities++;
            RequireHostObjectId(db, entity.LinetypeId, "entity linetype");
            if (tr.GetObject(entity.LinetypeId, OpenMode.ForRead) is not LinetypeTableRecord)
                throw new InvalidOperationException("Een legenda-entiteit verwijst niet naar een host-linetype.");
            if (!entity.LayerId.IsNull)
            {
                RequireHostObjectId(db, entity.LayerId, "entity layer");
                var layer = (LayerTableRecord)tr.GetObject(entity.LayerId, OpenMode.ForRead);
                RequireHostObjectId(db, layer.LinetypeObjectId, "layer linetype");
            }
            if (entity is MText mt)
            {
                mtexts++;
                RequireHostObjectId(db, mt.TextStyleId, "MText style");
            }
            if (entity is DBText)
                dbtexts++;
            if (entity is Hatch hatch)
            {
                hatches++;
                for (int i = 0; i < hatch.NumberOfLoops; i++)
                    foreach (ObjectId boundary in hatch.GetAssociatedObjectIdsAt(i))
                        RequireHostObjectId(db, boundary, "hatch boundary");
            }
            if (entity is BlockReference blockReference)
            {
                RequireHostObjectId(db, blockReference.BlockTableRecord, "referenced block record");
                VisitBlock(blockReference.BlockTableRecord);
            }
        }

        void VisitBlock(ObjectId id)
        {
            RequireHostObjectId(db, id, "block record");
            if (!visitedBlocks.Add(id))
                return;
            var btr = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
            foreach (ObjectId child in btr)
                VisitEntity(child);
        }

        var groupMembers = group.GetAllEntityIds();
        foreach (ObjectId member in groupMembers)
        {
            members++;
            VisitEntity(member);
        }
        VisitBlock(blockRecordId);
        return (members, entities, hatches, mtexts, dbtexts);
    }

    private sealed record PlacementFingerprint(
        int ModelspaceEntities, int Groups, int LegendBlocks, int RegistryEntries, int Layers, int TextStyles);

    private static PlacementFingerprint ReadPlacementFingerprint(Database db)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
        int modelspaceEntities = ms.Cast<ObjectId>().Count();
        var groups = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
        int groupCount = 0;
        foreach (var _ in groups)
            groupCount++;
        var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        int legendBlocks = 0;
        foreach (ObjectId id in blocks)
            if (tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord btr
                && btr.Name.StartsWith("NLCS_LEGENDA_", System.StringComparison.OrdinalIgnoreCase))
                legendBlocks++;
        var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        int layerCount = layers.Cast<ObjectId>().Count();
        var textStyles = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
        int textStyleCount = textStyles.Cast<ObjectId>().Count();
        int registryCount = LegendStore.Load(db, tr).Legends.Count;
        tr.Commit();
        return new PlacementFingerprint(modelspaceEntities, groupCount, legendBlocks, registryCount, layerCount, textStyleCount);
    }

    private static string[] ReadLegendBlockTexts(Transaction tr, ObjectId blockRecordId)
    {
        var btr = (BlockTableRecord)tr.GetObject(blockRecordId, OpenMode.ForRead);
        return btr.Cast<ObjectId>()
            .Select(id => tr.GetObject(id, OpenMode.ForRead))
            .OfType<MText>()
            .Select(text => text.Contents)
            .ToArray();
    }

    private static string ReadAci(Database db, string layerName)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        string res = lt.Has(layerName) && tr.GetObject(lt[layerName], OpenMode.ForRead) is LayerTableRecord r
            ? r.Color.ColorIndex.ToString() : "geen";
        tr.Commit();
        return res;
    }

    private static LineWeight ReadLineWeight(Database db, string layerName)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        var result = layers.Has(layerName)
            && tr.GetObject(layers[layerName], OpenMode.ForRead) is LayerTableRecord layer
                ? layer.LineWeight
                : LineWeight.ByLineWeightDefault;
        tr.Commit();
        return result;
    }

    private static (int Rows, double Length) AnalyzeXrefRows(Database db, LegendSettings settings)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: DescriptionCatalog.Default());
        var rows = analysis.Entries.Where(entry => entry.GeometryLayer is not null).ToList();
        var result = (rows.Count, rows.Sum(entry => entry.Metric.Length));
        tr.Commit();
        return result;
    }

    private static string FindXrefDependentLayer(Database db, string localLayerName)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        string suffix = "|" + localLayerName;
        string? name = layers.Cast<ObjectId>()
            .Select(id => tr.GetObject(id, OpenMode.ForRead) as LayerTableRecord)
            .Where(layer => layer is { IsDependent: true }
                && layer.Name.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase))
            .Select(layer => layer!.Name)
            .SingleOrDefault();
        tr.Commit();
        return name ?? throw new InvalidOperationException(
            $"De xref-afhankelijke laag voor '{localLayerName}' ontbreekt.");
    }

    private static void SetXrefLayerFlags(Database db, string layerName, bool isOff, bool isFrozen)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        if (!layers.Has(layerName))
            throw new InvalidOperationException($"Xref-laag '{layerName}' ontbreekt.");
        var layer = (LayerTableRecord)tr.GetObject(layers[layerName], OpenMode.ForWrite);
        layer.IsOff = isOff;
        layer.IsFrozen = isFrozen;
        tr.Commit();
    }
}
