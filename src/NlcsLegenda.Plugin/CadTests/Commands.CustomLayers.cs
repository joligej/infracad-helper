using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Exception = System.Exception;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDAEIGENANYTEST", CommandFlags.Modal)]
    public void NlcsLegendaEigenAnyTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        string divXref = Path.Join(dir, "any_div.dwg");
        string eqXref = Path.Join(dir, "any_eq.dwg");
        try
        {
            DiagnosticRun.Execute(() =>
            {
                CreateXrefLineDwg(divXref, "Div kabels", 6.0, colorIndex: 3);
                CreateXrefLineDwg(eqXref, "Eq kabels", 6.0, colorIndex: 0);

                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                    var divLayer = lt.Has("Div kabels") ? lt["Div kabels"] : AddLayer(lt, tr, "Div kabels", 1);
                    var eqLayer = lt.Has("Eq kabels") ? lt["Eq kabels"] : AddLayer(lt, tr, "Eq kabels");
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    using var l1 = new Line(new Point3d(0, 0, 0), new Point3d(4, 0, 0)) { LayerId = divLayer };
                    ms.AppendEntity(l1); tr.AddNewlyCreatedDBObject(l1, true);
                    using var l2 = new Line(new Point3d(0, 50, 0), new Point3d(4, 50, 0)) { LayerId = eqLayer };
                    ms.AppendEntity(l2); tr.AddNewlyCreatedDBObject(l2, true);
                    tr.Commit();
                }
                ObjectId xDiv = db.AttachXref(divXref, "ANYDIV");
                ObjectId xEq = db.AttachXref(eqXref, "ANYEQ");
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    foreach (var id in new[] { xDiv, xEq })
                        AddTestReference(ms, tr, id);
                    tr.Commit();
                }

                List<LegendEntry> Build(string layer, string element)
                {
                    var s = LoadGlobalDefaults();
                    s.IncludeXrefLayers = true;
                    s.CustomLayerRules.Add(new CustomLayerRule
                    {
                        Layer = layer,
                        Element = element,
                        Type = NlcsDrawType.Geometrie,
                        Description = element,
                        QuantityMode = CustomQuantityMode.Lengte,
                        Scope = CustomSourceScope.AnySource
                    });
                    using var tr = db.TransactionManager.StartTransaction();
                    var es = DrawingAnalyzer.Analyze(db, tr, s, catalog: LoadGlobalCatalog()).Entries
                        .Where(e => e.Element.StartsWith(element, StringComparison.Ordinal)).ToList();
                    tr.Commit();
                    return es;
                }

                var div = Build("Div kabels", "Div kabel");
                var eq = Build("Eq kabels", "Eq kabel");

                bool divOk = div.Count == 2
                    && div.Any(e => Math.Abs(e.Metric.Length - 4) < 0.1)
                    && div.Any(e => Math.Abs(e.Metric.Length - 6) < 0.1);
                bool eqOk = eq.Count == 1 && Math.Abs(eq[0].Metric.Length - 10) < 0.1;

                int issues = -1; int rows = 0;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var s = LoadGlobalDefaults();
                    s.IncludeXrefLayers = true;
                    s.CustomLayerRules.Add(new CustomLayerRule { Layer = "Div kabels", Element = "Div kabel", Type = NlcsDrawType.Geometrie, Description = "Div kabel", QuantityMode = CustomQuantityMode.Lengte, Scope = CustomSourceScope.AnySource });
                    var analysis = DrawingAnalyzer.Analyze(db, tr, s, catalog: LoadGlobalCatalog());
                    LegendBuilder.BuildBlock(db, tr, analysis, s, out rows, out var iss);
                    issues = iss.Count;
                    tr.Commit();
                }
                bool renderOk = issues == 0 && rows >= 2;

                ed.WriteMessage($"\nEIGENANY: divergent regels={div.Count} lengtes=[{string.Join(",", div.Select(e => e.Metric.Length.ToString("0")))}] (verw 2: 4 en 6) -> {(divOk ? "OK" : "FAIL")}");
                ed.WriteMessage($"\nEIGENANY: gelijk regels={eq.Count} lengte={(eq.Count > 0 ? eq[0].Metric.Length.ToString("0") : "-")} (verw 1: 10) -> {(eqOk ? "OK" : "FAIL")}");
                ed.WriteMessage($"\nEIGENANY: divergent render rijen={rows} renderissues={issues} (verw 0) -> {(renderOk ? "OK" : "FAIL")}");
                ed.WriteMessage($"\nEIGENANY: totaal -> {(divOk && eqOk && renderOk ? "OK" : "FAIL")}");
            }, message => ed.WriteMessage(message), "NlcsLegendaEigenAnyTest");
        }
        finally
        {
            foreach (string path in new[] { divXref, eqXref })
            {
                try { File.Delete(path); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                { ed.WriteMessage($"\nEIGENANY FAIL: testbestand niet verwijderd: {path}: {ex.Message}"); }
            }
        }
    }

    [CommandMethod("NLCSLEGENDAEIGENHATCHTEST", CommandFlags.Modal)]
    public void NlcsLegendaEigenHatchTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                ObjectId L(string n) { if (lt.Has(n)) return lt[n]; var r = new LayerTableRecord { Name = n }; var id = lt.Add(r); tr.AddNewlyCreatedDBObject(r, true); return id; }
                var arc = L("Eigen arcering");
                var kast = L("Eigen kast");
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);

                using var bnd = new Polyline();
                bnd.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);
                bnd.AddVertexAt(1, new Point2d(5, 0), 0, 0, 0);
                bnd.AddVertexAt(2, new Point2d(5, 5), 0, 0, 0);
                bnd.AddVertexAt(3, new Point2d(0, 5), 0, 0, 0);
                bnd.Closed = true; bnd.LayerId = arc;
                var bndId = ms.AppendEntity(bnd); tr.AddNewlyCreatedDBObject(bnd, true);
                using var hatch = new Hatch { LayerId = arc };
                ms.AppendEntity(hatch); tr.AddNewlyCreatedDBObject(hatch, true);
                hatch.SetHatchPattern(HatchPatternType.PreDefined, "ANSI31");
                hatch.Associative = false;
                using (var loop = new ObjectIdCollection { bndId })
                    hatch.AppendLoop(HatchLoopTypes.Default, loop);
                hatch.EvaluateHatch(true);

                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                ObjectId kb;
                if (bt.Has("KAST")) kb = bt["KAST"];
                else
                {
                    var bd = new BlockTableRecord { Name = "KAST" };
                    kb = bt.Add(bd); tr.AddNewlyCreatedDBObject(bd, true);
                    using var sq = new Polyline();
                    sq.AddVertexAt(0, new Point2d(-0.5, -0.5), 0, 0, 0);
                    sq.AddVertexAt(1, new Point2d(0.5, -0.5), 0, 0, 0);
                    sq.AddVertexAt(2, new Point2d(0.5, 0.5), 0, 0, 0);
                    sq.AddVertexAt(3, new Point2d(-0.5, 0.5), 0, 0, 0);
                    sq.Closed = true;
                    bd.AppendEntity(sq); tr.AddNewlyCreatedDBObject(sq, true);
                }
                using var brf = new BlockReference(new Point3d(10, 0, 0), kb) { LayerId = kast };
                ms.AppendEntity(brf); tr.AddNewlyCreatedDBObject(brf, true);
                tr.Commit();
            }

            var settings = LoadGlobalDefaults();
            settings.InsertSymbolBlocks = true;
            settings.CustomLayerRules.Add(new CustomLayerRule { Layer = "Eigen arcering", Element = "Eigen arcering", Type = NlcsDrawType.Arcering, Description = "Eigen arcering" });
            settings.CustomLayerRules.Add(new CustomLayerRule { Layer = "Eigen kast", Element = "Eigen kast", Type = NlcsDrawType.Symbool, Description = "Eigen kast", BlockName = "KAST" });

            int hatchCount = 0, blockCount = 0; string sampleName = "";
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var def = IsoDef(reg, settings);
                reg.Add(def);
                BuildManagedLegend(db, tr, reg, def, out _, out _);
                LegendStore.Save(db, tr, reg);
                var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog());
                var arcEntry = analysis.Entries.FirstOrDefault(e => e.Element == "Eigen arcering");
                sampleName = analysis.HatchSamples.TryGetValue(arcEntry?.HatchLayer ?? "", out var hs) ? hs.PatternName : "";
                var gd = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                var g = (Group)tr.GetObject(gd.GetAt(def.GroupName), OpenMode.ForRead);
                void CountIn(ObjectId btrId)
                {
                    if (tr.GetObject(btrId, OpenMode.ForRead) is not BlockTableRecord rec) return;
                    foreach (ObjectId eid in rec)
                    {
                        var e = tr.GetObject(eid, OpenMode.ForRead);
                        if (e is Hatch) hatchCount++;
                        else if (e is BlockReference nbr && !nbr.BlockTableRecord.IsNull) { blockCount++; CountIn(nbr.BlockTableRecord); }
                    }
                }
                foreach (var e in g.GetAllEntityIds().Select(id => tr.GetObject(id, OpenMode.ForRead)))
                {
                    if (e is Hatch) hatchCount++;
                    else if (e is BlockReference br && !br.BlockTableRecord.IsNull) { blockCount++; CountIn(br.BlockTableRecord); }
                }
                tr.Commit();
            }
            PurgePending(db);
            bool ok = hatchCount >= 1 && blockCount >= 1 && sampleName == "ANSI31";
            ed.WriteMessage($"\nEIGENHATCH: gerenderde hatches={hatchCount} (verw >=1) symbolen={blockCount} (verw >=1) patroon={sampleName} (verw ANSI31) -> {(ok ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaEigenHatchTest");
    }

    [CommandMethod("NLCSLEGENDAEIGENBATCHTEST", CommandFlags.Modal)]
    public void NlcsLegendaEigenBatchTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        string dir = Path.Join(Path.GetTempPath(), "nlcs_eigenbatch_" + Guid.NewGuid().ToString("N"));
        try
        {
            DiagnosticRun.Execute(() =>
            {
                Directory.CreateDirectory(dir);
                string a = Path.Join(dir, "a_met.dwg");
                string b = Path.Join(dir, "b_zonder.dwg");
                CreateXrefLineDwg(a, "Eigen batchkabel", 8.0);
                CreateXrefLineDwg(b, "Iets anders", 3.0);
                string ha1 = Sha256(a), hb1 = Sha256(b);

                var settings = LoadGlobalDefaults();
                settings.CustomLayerRules.Add(new CustomLayerRule { Layer = "Eigen batchkabel", Element = "Batchkabel", Type = NlcsDrawType.Geometrie, Description = "Batchkabel", QuantityMode = CustomQuantityMode.Lengte });

                var results = BatchExport.AnalyzeFolder(dir, settings, LoadGlobalCatalog());
                var ra = results.FirstOrDefault(r => r.Drawing == "a_met.dwg");
                var rb = results.FirstOrDefault(r => r.Drawing == "b_zonder.dwg");
                var aEntry = ra?.Entries.FirstOrDefault(e => e.Element == "Batchkabel");
                bool aOk = aEntry is not null && Math.Abs(aEntry.Metric.Length - 8) < 0.1;
                bool bOk = rb is not null && !rb.Entries.Any(e => e.Element == "Batchkabel");
                bool hashOk = Sha256(a) == ha1 && Sha256(b) == hb1;
                ed.WriteMessage($"\nEIGENBATCH: A batchkabel={aEntry?.Metric.Length:0.0}m (verw 8) B geen eigen regel={bOk} bron-hashes ongewijzigd={hashOk} -> {(aOk && bOk && hashOk ? "OK" : "FAIL")}");
            }, message => ed.WriteMessage(message), "NlcsLegendaEigenBatchTest");
        }
        finally
        {
            DiagnosticRun.Execute(() => { if (Directory.Exists(dir)) Directory.Delete(dir, true); },
                message => ed.WriteMessage(message), "EIGENBATCH opruimen");
        }
    }

    private static string Sha256(string path)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        using var fs = File.OpenRead(path);
        return Convert.ToHexString(sha.ComputeHash(fs));
    }

    [CommandMethod("NLCSLEGENDAEIGENUPDATETEST", CommandFlags.Modal)]
    public void NlcsLegendaEigenUpdateTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                ObjectId id = lt.Has("Eigen upd") ? lt["Eigen upd"] : AddLayer(lt, tr, "Eigen upd");
                ObjectId nid = lt.Has("N-WE-VH-UPDTEST-G") ? lt["N-WE-VH-UPDTEST-G"] : AddLayer(lt, tr, "N-WE-VH-UPDTEST-G");
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                using var line = new Line(new Point3d(0, 0, 0), new Point3d(9, 0, 0)) { LayerId = id };
                ms.AppendEntity(line); tr.AddNewlyCreatedDBObject(line, true);
                using var nline = new Line(new Point3d(0, 20, 0), new Point3d(7, 20, 0)) { LayerId = nid };
                ms.AppendEntity(nline); tr.AddNewlyCreatedDBObject(nline, true);
                tr.Commit();
            }
            var settings = LoadGlobalDefaults();
            settings.CustomLayerRules.Add(new CustomLayerRule { Layer = "Eigen upd", Element = "Updkabel", Type = NlcsDrawType.Geometrie, Description = "Updkabel", QuantityMode = CustomQuantityMode.Lengte });

            string groupName;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var def = IsoDef(reg, settings);
                reg.Add(def);
                BuildManagedLegend(db, tr, reg, def, out _, out _);
                LegendStore.Save(db, tr, reg);
                groupName = def.GroupName;
                tr.Commit();
            }
            PurgePending(db);

            (int rows, double len, int refs, double nlen) Snapshot()
            {
                using var tr = db.TransactionManager.StartTransaction();
                var reg = LegendStore.Load(db, tr);
                var def = reg.Legends.First(l => l.GroupName == groupName);
                var managed = LegendManagement.CollectManagedIds(db, tr, reg);
                var analysis = DrawingAnalyzer.Analyze(db, tr, def.Settings, catalog: LoadGlobalCatalog(),
                    excludedIds: managed);
                var e = analysis.Entries.FirstOrDefault(x => x.Element == "Updkabel");
                var ne = analysis.Entries.FirstOrDefault(x => x.Element == "UPDTEST");
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                int unmanagedRefs = 0;
                foreach (ObjectId id in ms)
                    if (tr.GetObject(id, OpenMode.ForRead) is BlockReference && !managed.Contains(id))
                        unmanagedRefs++;
                tr.Commit();
                return (analysis.Entries.Count, e?.Metric.Length ?? -1, unmanagedRefs, ne?.Metric.Length ?? -1);
            }

            void UpdateN(int n)
            {
                for (int i = 0; i < n; i++)
                {
                    using var tr = db.TransactionManager.StartTransaction();
                    var reg = LegendStore.Load(db, tr);
                    var def = reg.Legends.First(l => l.GroupName == groupName);
                    BuildManagedLegend(db, tr, reg, def, out _, out _);
                    LegendStore.Save(db, tr, reg);
                    tr.Commit();
                    PurgePending(db);
                }
            }

            var s0 = Snapshot();
            UpdateN(10);
            var s10 = Snapshot();
            UpdateN(50);
            var s50 = Snapshot();
            bool ok = s0.rows == s10.rows && s10.rows == s50.rows
                && Math.Abs(s0.len - 9) < 0.1 && Math.Abs(s50.len - 9) < 0.1
                && Math.Abs(s50.nlen - 7) < 0.1
                && s0.refs == s50.refs;
            ed.WriteMessage($"\nEIGENUPD: rijen {s0.rows}/{s10.rows}/{s50.rows} eigen-lengte {s0.len:0.0}/{s10.len:0.0}/{s50.len:0.0} (verw 9) nlcs-lengte {s0.nlen:0.0}/{s10.nlen:0.0}/{s50.nlen:0.0} (verw 7) verweesde-blokken {s0.refs}/{s10.refs}/{s50.refs} (verw 0) -> {(ok ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaEigenUpdateTest");
    }

    [CommandMethod("NLCSLEGENDAEIGENZICHTBAARTEST", CommandFlags.Modal)]
    public void NlcsLegendaEigenZichtbaarTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                var eigen = AddLayer(lt, tr, "Eigen vis");
                var nlcs = AddLayer(lt, tr, "N-WE-VH-ZICHTTEST-G");
                ((LayerTableRecord)tr.GetObject(eigen, OpenMode.ForWrite)).IsFrozen = true;
                ((LayerTableRecord)tr.GetObject(nlcs, OpenMode.ForWrite)).IsFrozen = true;
                var msId = SymbolUtilityServices.GetBlockModelSpaceId(db);
                var ms = (BlockTableRecord)tr.GetObject(msId, OpenMode.ForWrite);
                using var le = new Line(new Point3d(0, 0, 0), new Point3d(4, 0, 0)) { LayerId = eigen };
                ms.AppendEntity(le); tr.AddNewlyCreatedDBObject(le, true);
                using var ln = new Line(new Point3d(0, 5, 0), new Point3d(6, 5, 0)) { LayerId = nlcs };
                ms.AppendEntity(ln); tr.AddNewlyCreatedDBObject(ln, true);
                tr.Commit();
            }

            (bool eigen, bool nlcs) Measure(bool includeInvisible)
            {
                var s = LoadGlobalDefaults();
                s.IncludeInvisibleLayers = includeInvisible;
                s.CustomLayerRules.Add(new CustomLayerRule
                {
                    Layer = "Eigen vis",
                    Element = "Eigen vis element",
                    Type = NlcsDrawType.Geometrie,
                    Description = "Eigen vis",
                    QuantityMode = CustomQuantityMode.Lengte
                });
                using var tr = db.TransactionManager.StartTransaction();
                var es = DrawingAnalyzer.Analyze(db, tr, s, catalog: LoadGlobalCatalog()).Entries;
                tr.Commit();
                return (es.Any(e => e.Element == "Eigen vis element"), es.Any(e => e.Element == "ZICHTTEST"));
            }

            var off = Measure(includeInvisible: false);
            var on = Measure(includeInvisible: true);
            bool ok = !off.eigen && !off.nlcs && on.eigen && on.nlcs;
            ed.WriteMessage($"\nEIGENZICHT: bevroren eigen={off.eigen} nlcs={off.nlcs} (verw false/false); " +
                $"meenemen eigen={on.eigen} nlcs={on.nlcs} (verw true/true) -> {(ok ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaEigenZichtbaarTest");
    }

    private static void AddTestReference(BlockTableRecord target, Transaction tr, ObjectId definition)
    {
        using var reference = new BlockReference(Point3d.Origin, definition);
        target.AppendEntity(reference);
        tr.AddNewlyCreatedDBObject(reference, true);
    }

    private static void CreateXrefLineDwg(string path, string layer, double length, short colorIndex = 0)
    {
        var prev = HostApplicationServices.WorkingDatabase;
        using var xdb = new Database(buildDefaultDrawing: true, noDocument: true);
        HostApplicationServices.WorkingDatabase = xdb;
        try
        {
            using (var tr = xdb.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(xdb.LayerTableId, OpenMode.ForWrite);
                if (!lt.Has(layer))
                {
                    var ltr = new LayerTableRecord { Name = layer };
                    if (colorIndex > 0)
                        ltr.Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, colorIndex);
                    lt.Add(ltr); tr.AddNewlyCreatedDBObject(ltr, true);
                }
                var msId = SymbolUtilityServices.GetBlockModelSpaceId(xdb);
                var ms = (BlockTableRecord)tr.GetObject(msId, OpenMode.ForWrite);
                using var line = new Line(new Point3d(0, 0, 0), new Point3d(length, 0, 0)) { Layer = layer };
                ms.AppendEntity(line); tr.AddNewlyCreatedDBObject(line, true);
                tr.Commit();
            }
            xdb.SaveAs(path, DwgVersion.Current);
        }
        finally
        {
            HostApplicationServices.WorkingDatabase = prev;
        }
    }

    private static void CreateXrefSourceDwg(string path, string layer)
    {
        var prev = HostApplicationServices.WorkingDatabase;
        using var xdb = new Database(buildDefaultDrawing: true, noDocument: true);
        HostApplicationServices.WorkingDatabase = xdb;
        try
        {
            using (var tr = xdb.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(xdb.LayerTableId, OpenMode.ForWrite);
                if (!lt.Has(layer))
                {
                    var ltr = new LayerTableRecord { Name = layer };
                    lt.Add(ltr);
                    tr.AddNewlyCreatedDBObject(ltr, true);
                }
                var msId = SymbolUtilityServices.GetBlockModelSpaceId(xdb);
                var ms = (BlockTableRecord)tr.GetObject(msId, OpenMode.ForWrite);
                using var pl = new Polyline();
                pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);
                pl.AddVertexAt(1, new Point2d(5, 0), 0, 0, 0);
                pl.Layer = layer;
                ms.AppendEntity(pl);
                tr.AddNewlyCreatedDBObject(pl, true);
                tr.Commit();
            }
            xdb.SaveAs(path, DwgVersion.Current);
        }
        finally
        {
            HostApplicationServices.WorkingDatabase = prev;
        }
    }
}
