using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDATEST", CommandFlags.Modal)]
    public void NlcsLegendaTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        DiagnosticRun.Execute(() =>
        {
            var settings = LoadGlobalDefaults();
            int rows = 0;

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var registry = LegendStore.Load(db, tr);
                var excluded = LegendManagement.CollectManagedIds(db, tr, registry);
                var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog(), excludedIds: excluded);
                ed.WriteMessage(
                    $"\nNLCSTEST entries={analysis.Entries.Count} usedLayers={analysis.UsedNlcsLayerCount} " +
                    $"describedLayers={analysis.DescribedLayerCount} legends={registry.Legends.Count}");
                if (analysis.Entries.Count == 0)
                {
                    tr.Commit();
                    return;
                }

                var btrId = LegendBuilder.BuildBlock(db, tr, analysis, settings, out rows, out var issues);
                if (issues.Count > 0)
                    ed.WriteMessage($"\nNLCSTEST renderissues={issues.Count} first={issues[0].SourceLayer}:{issues[0].Reason}");
                var insert = ComputeInsertPoint(db, settings);
                var ms = (BlockTableRecord)tr.GetObject(
                    SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                using var br = new BlockReference(insert, btrId);
                LegendBuilder.SetLegendDefaults(br, db);
                LegendBuilder.AppendEntity(ms, br);
                tr.AddNewlyCreatedDBObject(br, true);

                var def = new LegendDefinition
                {
                    Name = registry.NextDefaultName(),
                    Scope = LegendScope.WholeDrawing,
                    GroupName = LegendRegistry.NewGroupName(),
                    Settings = settings.Clone(),
                    CreatedWithVersion = PluginVersion
                };
                FinalizePlacement(tr, db, br, settings, def.GroupName);
                registry.Add(def);
                LegendStore.Save(db, tr, registry);

                ed.WriteMessage($"\nNLCSTEST placed rows={rows} at {insert.X:0.0},{insert.Y:0.0} name={def.Name}");
                tr.Commit();
            }
            PurgePending(db);
        }, message => ed.WriteMessage(message), "NlcsLegendaTest");
    }

    [CommandMethod("NLCSLEGENDAISOLATIETEST", CommandFlags.Modal)]
    public void NlcsLegendaIsolatieTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        DiagnosticRun.Execute(() =>
        {
            string idA, idB, idC = string.Empty, firstKey = string.Empty, descKey = string.Empty;
            string bGeomBefore = string.Empty;
            int aRows, bRows;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var excluded = LegendManagement.CollectManagedIds(db, tr, reg);
                var probe = DrawingAnalyzer.Analyze(db, tr, LoadGlobalDefaults(), catalog: LoadGlobalCatalog(), excludedIds: excluded);
                if (probe.Entries.Count > 0)
                    firstKey = LegendSettings.EntryKey(probe.Entries[0]);
                var descEntry = probe.Entries.Count > 0 ? probe.Entries[^1] : null;
                if (descEntry is not null)
                    descKey = $"{descEntry.Hoofdgroep}|{descEntry.Element.ToUpperInvariant()}";

                var sA = LoadGlobalDefaults();
                var sB = LoadGlobalDefaults();
                sB.Scale = 500;
                if (firstKey.Length > 0)
                    sB.ExcludedEntries.Add(firstKey);
                if (descKey.Length > 0)
                    sB.DescriptionOverrides.Elementen[descKey] = new DescriptionEntry { Specifiek = "EIGEN-B-TEKST" };
                sA.ManualEntries.Add(new ManualEntry { Layer = "N-WE-VV-ISO-G", Type = NlcsDrawType.Geometrie, Description = "ISO-handregel A" });
                sA.CustomStatuses.Add(new CustomStatus { Name = "ISO-STATUS-A" });

                var defA = IsoDef(reg, sA);
                reg.Add(defA);
                var defB = IsoDef(reg, sB);
                reg.Add(defB);
                var defC = IsoDef(reg, LoadGlobalDefaults());
                reg.Add(defC);
                idA = defA.Id;
                idB = defB.Id;
                idC = defC.Id;
                BuildManagedLegend(db, tr, reg, defA, out aRows, out _);
                BuildManagedLegend(db, tr, reg, defB, out bRows, out _);
                BuildManagedLegend(db, tr, reg, defC, out _, out _);
                bGeomBefore = GeomHash(db, tr, defB.GroupName);
                LegendStore.Save(db, tr, reg);
                tr.Commit();
            }
            PurgePending(db);
            ed.WriteMessage($"\nISO: A rows={aRows} B rows={bRows} (B schaal 500, 1 uitgevinkt)");

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var a = reg.FindById(idA)!;
                var b = reg.FindById(idB)!;
                ed.WriteMessage(
                    $"\nISO: persisted A.scale={a.Settings.Scale:0} A.excl={a.Settings.ExcludedEntries.Count} " +
                    $"B.scale={b.Settings.Scale:0} B.excl={b.Settings.ExcludedEntries.Count}");
                var gd = LoadGlobalDefaults();
                var cDef = reg.FindById(idC)!;
                bool cOk = cDef.Settings.ToJson() == gd.ToJson();
                ed.WriteMessage($"\nISO: C.scale={cDef.Settings.Scale:0} (globaal {gd.Scale:0}) C.excl={cDef.Settings.ExcludedEntries.Count} -> {(cOk ? "OK" : "FAIL")}");
                bool dimOk = a.Settings.ManualEntries.Count == 1 && a.Settings.CustomStatuses.Count == 1
                    && b.Settings.ManualEntries.Count == 0 && b.Settings.CustomStatuses.Count == 0
                    && cDef.Settings.ManualEntries.Count == 0 && cDef.Settings.CustomStatuses.Count == 0;
                ed.WriteMessage($"\nISO: A.manual={a.Settings.ManualEntries.Count}/status={a.Settings.CustomStatuses.Count} " +
                    $"B.manual={b.Settings.ManualEntries.Count} C.manual={cDef.Settings.ManualEntries.Count} -> {(dimOk ? "OK" : "FAIL")}");
                tr.Commit();
            }

            int aRows2, bAfter;
            string bGeomAfter = string.Empty;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var a = reg.FindById(idA)!;
                var bDef = reg.FindById(idB)!;
                if (firstKey.Length > 0)
                    a.Settings.ExcludedEntries.Add(firstKey);
                BuildManagedLegend(db, tr, reg, a, out aRows2, out _);
                BuildManagedLegend(db, tr, reg, bDef, out bAfter, out _);
                bGeomAfter = GeomHash(db, tr, bDef.GroupName);
                LegendStore.Save(db, tr, reg);
                tr.Commit();
            }
            PurgePending(db);

            bool geomOk = bGeomBefore == bGeomAfter;
            ed.WriteMessage($"\nISO: B-geometrie {(geomOk ? "ongewijzigd" : "GEWIJZIGD")} ({bGeomAfter})");

            bool ok = (firstKey.Length == 0 || aRows2 == aRows - 1) && bAfter == bRows && geomOk;
            ed.WriteMessage(
                $"\nISO: na A bewerken A rows={aRows2} (verwacht {(firstKey.Length > 0 ? aRows - 1 : aRows)}) " +
                $"B rows={bAfter} (verwacht {bRows})");
            ed.WriteMessage($"\nISO: isolatie {(ok ? "OK" : "FAIL")}");

            if (descKey.Length > 0)
            {
                using var tr = db.TransactionManager.StartTransaction();
                var reg = LegendStore.Load(db, tr);
                var excluded = LegendManagement.CollectManagedIds(db, tr, reg);
                string Text(LegendDefinition d)
                {
                    var an = DrawingAnalyzer.Analyze(db, tr, d.Settings, catalog: LoadGlobalCatalog(), excludedIds: excluded);
                    var e = an.Entries.FirstOrDefault(x => $"{x.Hoofdgroep}|{x.Element.ToUpperInvariant()}" == descKey);
                    return e?.Description ?? "(geen)";
                }
                var aText = Text(reg.FindById(idA)!);
                var bText = Text(reg.FindById(idB)!);
                bool descOk = bText.Contains("EIGEN-B-TEKST") && !aText.Contains("EIGEN-B-TEKST");
                ed.WriteMessage($"\nISO: tekst A=\"{aText}\" B=\"{bText}\" -> {(descOk ? "OK" : "FAIL")}");
                tr.Commit();
            }
        }, message => ed.WriteMessage(message), "NlcsLegendaIsolatieTest");
    }

    private static LegendDefinition IsoDef(LegendRegistry reg, LegendSettings settings) => new()
    {
        Name = reg.NextDefaultName(),
        Scope = LegendScope.WholeDrawing,
        GroupName = LegendRegistry.NewGroupName(),
        Settings = settings.Clone(),
        CreatedWithVersion = PluginVersion
    };

    private static string GeomHash(Database db, Transaction tr, string groupName) =>
        LegendManagement.TryGetGroupExtents(db, tr, groupName, out var e)
            ? $"{e.MinPoint.X:0.0},{e.MinPoint.Y:0.0},{e.MaxPoint.X:0.0},{e.MaxPoint.Y:0.0}"
            : string.Empty;

    private static string ContentFingerprint(Database db, Transaction tr, string groupName)
    {
        var gd = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
        if (!gd.Contains(groupName) || tr.GetObject(gd.GetAt(groupName), OpenMode.ForRead) is not Group g)
            return string.Empty;

        var parts = new List<string>();
        void Add(Entity e)
        {
            string bounds = e.Bounds is { } b
                ? $"{b.MinPoint.X:0.0},{b.MinPoint.Y:0.0},{b.MaxPoint.X:0.0},{b.MaxPoint.Y:0.0}"
                : "-";
            string text = e switch { DBText t => t.TextString, MText m => m.Contents, _ => string.Empty };
            string detail = e switch
            {
                Hatch h => $"hatch:{h.PatternName}:{h.PatternScale:0.##}",
                BlockReference b2 when tr.GetObject(b2.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord r => $"blk:{r.Name}",
                _ => string.Empty
            };
            parts.Add($"{e.GetType().Name}|{e.Layer}|{bounds}|{text}|{detail}");
        }

        foreach (var e in LegendManagement.Entities(g.GetAllEntityIds(), tr, OpenMode.ForRead))
        {
            if (e is BlockReference br && tr.GetObject(br.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord btr)
                foreach (ObjectId bid in btr)
                {
                    if (tr.GetObject(bid, OpenMode.ForRead) is Entity be && !be.IsErased)
                        Add(be);
                }
            else
                Add(e);
        }
        parts.Sort(StringComparer.Ordinal);
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", parts)));
        return parts.Count + ":" + Convert.ToHexString(hash, 0, 6);
    }

    private static List<string> CollectNlcsHandles(Database db, Transaction tr, int max)
    {
        var handles = new List<string>();
        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
        foreach (ObjectId id in ms)
        {
            if (tr.GetObject(id, OpenMode.ForRead) is Entity e && !e.IsErased
                && NlcsLayerParser.TryParse(e.Layer, out _))
            {
                handles.Add(e.Handle.ToString());
                if (handles.Count >= max)
                    break;
            }
        }
        return handles;
    }
}
