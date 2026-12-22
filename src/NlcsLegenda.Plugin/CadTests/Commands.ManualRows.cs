using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDABLANCOTEST", CommandFlags.Modal)]
    public void NlcsLegendaBlancoTest()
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
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                foreach (var n in new[] { "N-WE-VH-BLTEST1-G", "N-WE-RI-BLTEST2-G" })
                {
                    using var line = new Line(new Point3d(0, 0, 0), new Point3d(5, 0, 0)) { LayerId = L(n) };
                    ms.AppendEntity(line); tr.AddNewlyCreatedDBObject(line, true);
                }
                tr.Commit();
            }

            (int issues, int hatches, int symbols, int samples, int frames) InspectBlankOnly(int blankCount, bool swatchFrame)
            {
                var s = LoadGlobalDefaults();
                s.DrawSwatchFrame = swatchFrame;
                s.IncludeScaleBar = false; s.DrawBorder = false; s.IncludeTitle = false;
                s.IncludeFooter = false; s.IncludeRemarks = false;
                for (int i = 0; i < blankCount; i++) s.BlankEntries.Add(new BlankEntry());
                using var tr = db.TransactionManager.StartTransaction();
                var entries = LegendGrouping.Build(System.Array.Empty<NlcsLayerName>(), s);
                var analysis = new AnalysisResult { Entries = entries };
                var btrId = LegendBuilder.BuildBlock(db, tr, analysis, s, out _, out var issues);
                int hatches = 0, symbols = 0, samples = 0, frames = 0;
                var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
                foreach (ObjectId id in btr)
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is not Entity e) continue;
                    if (e is Hatch) hatches++;
                    else if (e is BlockReference) symbols++;
                    else if (e is Curve)
                    {
                        if (string.Equals(e.Layer, s.SwatchFrameLayer, StringComparison.OrdinalIgnoreCase)) frames++;
                        else samples++;
                    }
                }
                tr.Commit();
                PurgeTempBlock(db, btrId);
                return (issues.Count, hatches, symbols, samples, frames);
            }

            (int rows, double height, int blanks, bool textSeen) BuildManaged(int blankCount, bool includeText)
            {
                var s = LoadGlobalDefaults();
                s.IncludeText = includeText;
                for (int i = 0; i < blankCount; i++) s.BlankEntries.Add(new BlankEntry());
                using var tr = db.TransactionManager.StartTransaction();
                var reg = LegendStore.Load(db, tr);
                var def = IsoDef(reg, s);
                reg.Add(def);
                BuildManagedLegend(db, tr, reg, def, out int rows, out _);
                LegendStore.Save(db, tr, reg);
                LegendManagement.TryGetGroupExtents(db, tr, def.GroupName, out var ext);
                double h = ext.MaxPoint.Y - ext.MinPoint.Y;
                var analysis = DrawingAnalyzer.Analyze(db, tr, s, catalog: LoadGlobalCatalog());
                int blanks = analysis.Entries.Count(e => e.IsBlank);
                bool txt = analysis.Entries.Any(e => e.IsBlank && e.Description == "[blanco]");
                tr.Commit();
                PurgePending(db);
                return (rows, h, blanks, txt);
            }

            var withFrame = InspectBlankOnly(5, swatchFrame: true);
            var noFrame = InspectBlankOnly(5, swatchFrame: false);
            var b0 = BuildManaged(0, includeText: true);
            var b1 = BuildManaged(1, includeText: true);
            var b5 = BuildManaged(5, includeText: true);
            var bText = BuildManaged(3, includeText: false);

            bool swatchOk = withFrame.issues == 0 && noFrame.issues == 0
                && withFrame.hatches == 0 && withFrame.symbols == 0 && withFrame.samples == 0
                && noFrame.samples == 0 && withFrame.frames > noFrame.frames;
            bool rowsOk = b1.rows == b0.rows + 1 && b5.rows == b0.rows + 5;
            bool growOk = b5.height > b1.height && b1.height > b0.height;
            bool blankOk = b1.blanks == 1 && b5.blanks == 5 && b1.textSeen;
            bool textOffOk = bText.blanks == 3;
            ed.WriteMessage($"\nBLANCO: leeg vakje issues={withFrame.issues} arcering={withFrame.hatches} symbool={withFrame.symbols} sample={withFrame.samples} kaders kader-aan={withFrame.frames}>kader-uit={noFrame.frames} -> {(swatchOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nBLANCO: rijen 0={b0.rows} 1={b1.rows} 5={b5.rows} (verw +1/+5) -> {(rowsOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nBLANCO: hoogte groeit {b0.height:0.0}<{b1.height:0.0}<{b5.height:0.0} -> {(growOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nBLANCO: entries IsBlank 1={b1.blanks} 5={b5.blanks} tekst=\"[blanco]\" -> {(blankOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nBLANCO: tekst-uit behoudt {bText.blanks} blanco-rijen -> {(textOffOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nBLANCO: totaal -> {(swatchOk && rowsOk && growOk && blankOk && textOffOk ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaBlancoTest");
    }

    [CommandMethod("NLCSLEGENDACUSTOMTEST", CommandFlags.Modal)]
    public void NlcsLegendaCustomTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            ObjectId line5;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var msId = SymbolUtilityServices.GetBlockModelSpaceId(db);
                var ms = (BlockTableRecord)tr.GetObject(msId, OpenMode.ForWrite);
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                ObjectId EnsureLayer(string name)
                {
                    if (lt.Has(name)) return lt[name];
                    var ltr = new LayerTableRecord { Name = name };
                    var id = lt.Add(ltr); tr.AddNewlyCreatedDBObject(ltr, true); return id;
                }
                var kabels = EnsureLayer("Eigen kabels");
                var putten = EnsureLayer("Speciale putten");
                var verharding = EnsureLayer("Eigen verharding");

                using var l5 = new Line(new Point3d(0, 0, 0), new Point3d(5, 0, 0)) { LayerId = kabels };
                line5 = ms.AppendEntity(l5); tr.AddNewlyCreatedDBObject(l5, true);
                using var pl = new Polyline();
                pl.AddVertexAt(0, new Point2d(0, 10), 0, 0, 0);
                pl.AddVertexAt(1, new Point2d(7, 10), 0, 0, 0);
                pl.LayerId = kabels;
                ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);

                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                ObjectId putBlock;
                if (bt.Has("PUT")) { putBlock = bt["PUT"]; }
                else
                {
                    var bd = new BlockTableRecord { Name = "PUT" };
                    putBlock = bt.Add(bd); tr.AddNewlyCreatedDBObject(bd, true);
                    using var circ = new Circle(Point3d.Origin, Vector3d.ZAxis, 0.5);
                    bd.AppendEntity(circ); tr.AddNewlyCreatedDBObject(circ, true);
                }
                for (int i = 0; i < 3; i++)
                {
                    using var brf = new BlockReference(new Point3d(i * 2.0, 20, 0), putBlock) { LayerId = putten };
                    ms.AppendEntity(brf); tr.AddNewlyCreatedDBObject(brf, true);
                }

                using var area = new Polyline();
                area.AddVertexAt(0, new Point2d(0, 30), 0, 0, 0);
                area.AddVertexAt(1, new Point2d(10, 30), 0, 0, 0);
                area.AddVertexAt(2, new Point2d(10, 35), 0, 0, 0);
                area.AddVertexAt(3, new Point2d(0, 35), 0, 0, 0);
                area.Closed = true;
                area.LayerId = verharding;
                ms.AppendEntity(area); tr.AddNewlyCreatedDBObject(area, true);
                tr.Commit();
            }

            var settings = LoadGlobalDefaults();
            settings.CustomLayerRules.Add(new CustomLayerRule { Layer = "Eigen kabels", Element = "Datakabel", Type = NlcsDrawType.Geometrie, Description = "Datakabel", QuantityMode = CustomQuantityMode.Lengte });
            settings.CustomLayerRules.Add(new CustomLayerRule { Layer = "Speciale putten", Element = "Straatput", Type = NlcsDrawType.Symbool, Description = "Straatput", QuantityMode = CustomQuantityMode.Aantal, BlockName = "PUT" });
            settings.CustomLayerRules.Add(new CustomLayerRule { Layer = "Eigen verharding", Element = "Eigen verharding", Type = NlcsDrawType.Vlak, Description = "Eigen verharding", QuantityMode = CustomQuantityMode.Oppervlak });
            settings.BlankEntries.Add(new BlankEntry());
            settings.BlankEntries.Add(new BlankEntry { Text = "Handmatig in te vullen" });

            LegendEntry? Find(IReadOnlyList<LegendEntry> es, string el) =>
                es.FirstOrDefault(e => e.Element == el);

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var whole = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog()).Entries;
                var kabel = Find(whole, "Datakabel");
                var put = Find(whole, "Straatput");
                var verh = Find(whole, "Eigen verharding");
                ed.WriteMessage($"\nCUSTOM: hele tekening kabel={kabel?.Metric.Length:0.0}m (verw 12) put={put?.Metric.Count}x (verw 3) verharding={verh?.Metric.Area:0.0}m2 (verw 50)");
                bool wholeOk = kabel is not null && Math.Abs(kabel.Metric.Length - 12) < 0.1
                    && put is not null && put.Metric.Count == 3
                    && verh is not null && Math.Abs(verh.Metric.Area - 50) < 0.1;
                ed.WriteMessage($"\nCUSTOM: block-identiteit put={put?.SymbolBlockName} (verw PUT); hele tekening -> {(wholeOk ? "OK" : "FAIL")}");

                var sel = DrawingAnalyzer.Analyze(db, tr, settings, new[] { line5 }, LoadGlobalCatalog()).Entries;
                var selKabel = Find(sel, "Datakabel");
                bool selOk = selKabel is not null && Math.Abs(selKabel.Metric.Length - 5) < 0.1;
                ed.WriteMessage($"\nCUSTOM: selectie (1e lijn) kabel={selKabel?.Metric.Length:0.0}m (verw 5) -> {(selOk ? "OK" : "FAIL")}");
                tr.Commit();
            }

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var def = IsoDef(reg, settings);
                reg.Add(def);
                BuildManagedLegend(db, tr, reg, def, out int rows, out _);
                LegendStore.Save(db, tr, reg);
                tr.Commit();
                PurgePending(db);
                ed.WriteMessage($"\nCUSTOM: legenda gebouwd met {rows} regels (incl. eigen lagen)");
            }
        }, message => ed.WriteMessage(message), "NlcsLegendaCustomTest");
    }

    [CommandMethod("NLCSLEGENDAEIGENXREFTEST", CommandFlags.Modal)]
    public void NlcsLegendaEigenXrefTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        string pathA = Path.Join(dir, "eigen_xref_a.dwg");
        string pathB = Path.Join(dir, "eigen_xref_b.dwg");
        try
        {
            DiagnosticRun.Execute(() =>
            {
                CreateXrefLineDwg(pathA, "Eigen kabels", 5.0);
                CreateXrefLineDwg(pathB, "Eigen kabels", 11.0);

                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                    ObjectId host = lt.Has("Eigen kabels") ? lt["Eigen kabels"]
                        : AddLayer(lt, tr, "Eigen kabels");
                    var msId = SymbolUtilityServices.GetBlockModelSpaceId(db);
                    var ms = (BlockTableRecord)tr.GetObject(msId, OpenMode.ForWrite);
                    using var l3 = new Line(new Point3d(0, 0, 0), new Point3d(3, 0, 0)) { LayerId = host };
                    ms.AppendEntity(l3); tr.AddNewlyCreatedDBObject(l3, true);
                    tr.Commit();
                }

                ObjectId xrefA = db.AttachXref(pathA, "EIGENXREFA");
                ObjectId xrefB = db.AttachXref(pathB, "EIGENXREFB");
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var msId = SymbolUtilityServices.GetBlockModelSpaceId(db);
                    var ms = (BlockTableRecord)tr.GetObject(msId, OpenMode.ForWrite);
                    foreach (var id in new[] { xrefA, xrefB })
                        AddTestReference(ms, tr, id);
                    tr.Commit();
                }

                LegendSettings Config(CustomSourceScope scope, string xref, bool includeXref,
                    bool? incA = null, bool? incB = null)
                {
                    var s = LoadGlobalDefaults();
                    s.IncludeXrefLayers = includeXref;
                    if (incA is not null) s.XrefInclusion["EIGENXREFA"] = incA.Value;
                    if (incB is not null) s.XrefInclusion["EIGENXREFB"] = incB.Value;
                    s.CustomLayerRules.Add(new CustomLayerRule
                    {
                        Layer = "Eigen kabels",
                        Element = "Kabel",
                        Type = NlcsDrawType.Geometrie,
                        Description = "Kabel",
                        QuantityMode = CustomQuantityMode.Lengte,
                        Scope = scope,
                        XrefName = xref
                    });
                    return s;
                }

                double Length(LegendSettings s)
                {
                    using var tr = db.TransactionManager.StartTransaction();
                    var e = DrawingAnalyzer.Analyze(db, tr, s, catalog: LoadGlobalCatalog()).Entries
                        .FirstOrDefault(x => x.Element == "Kabel");
                    tr.Commit();
                    return e?.Metric.Length ?? -1;
                }

                double local = Length(Config(CustomSourceScope.Local, "", includeXref: true));
                double specA = Length(Config(CustomSourceScope.SpecificXref, "EIGENXREFA", includeXref: true));
                double any = Length(Config(CustomSourceScope.AnySource, "", includeXref: true));
                double overruled = Length(Config(CustomSourceScope.SpecificXref, "EIGENXREFA",
                    includeXref: false, incA: false, incB: false));

                bool ok = Math.Abs(local - 3) < 0.1 && Math.Abs(specA - 5) < 0.1
                    && Math.Abs(any - 19) < 0.1 && overruled < 0;
                ed.WriteMessage($"\nEIGENXREF: lokaal={local:0.0} (verw 3) specifiekA={specA:0.0} (verw 5) " +
                    $"elkeBron={any:0.0} (verw 19) uitgesloten={(overruled < 0 ? "geen regel" : overruled.ToString("0.0"))} (verw geen regel)");
                ed.WriteMessage($"\nEIGENXREF: matrix -> {(ok ? "OK" : "FAIL")}");
            }, message => ed.WriteMessage(message), "NlcsLegendaEigenXrefTest");
        }
        finally
        {
            DiagnosticRun.Execute(() =>
            {
                using var cleanup = new ResourceScope();
                cleanup.Defer(() => File.Delete(pathA));
                cleanup.Defer(() => File.Delete(pathB));
            }, message => ed.WriteMessage(message), "EIGENXREF opruimen");
        }
    }

    private static ObjectId AddLayer(LayerTable lt, Transaction tr, string name)
    {
        var ltr = new LayerTableRecord { Name = name };
        var id = lt.Add(ltr);
        tr.AddNewlyCreatedDBObject(ltr, true);
        return id;
    }

    private static ObjectId AddLayer(LayerTable lt, Transaction tr, string name, short colorIndex)
    {
        var ltr = new LayerTableRecord { Name = name };
        if (colorIndex > 0)
            ltr.Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, colorIndex);
        var id = lt.Add(ltr);
        tr.AddNewlyCreatedDBObject(ltr, true);
        return id;
    }
}
