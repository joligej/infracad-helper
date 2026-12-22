using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDAVIEWPORTTEST", CommandFlags.Modal)]
    public void NlcsLegendaViewportTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        DiagnosticRun.Execute(() =>
        {
            string layoutName = "Model";
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var layouts = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry entry in layouts)
                {
                    if (!string.Equals(entry.Key, "Model", StringComparison.OrdinalIgnoreCase))
                    {
                        layoutName = entry.Key;
                        break;
                    }
                }
                tr.Commit();
            }
            if (string.Equals(layoutName, "Model", StringComparison.OrdinalIgnoreCase))
            {
                ed.WriteMessage("\nVPTEST: geen papier-layout aanwezig.");
                return;
            }
            string originalLayout = LayoutManager.Current.CurrentLayout;
            try
            {
                LayoutManager.Current.CurrentLayout = layoutName;
                RunViewportScaleChecks(ed, db);
            }
            finally
            {
                LayoutManager.Current.CurrentLayout = originalLayout;
            }
        }, message => ed.WriteMessage(message), "NlcsLegendaViewportTest");
    }

    private void RunViewportScaleChecks(Editor ed, Database db)
    {
        {
            bool allChecks = true;
            int checks = 0;
            bool Measure(LegendSettings s, out double mw, out double mh, out Point2d center)
            {
                mw = mh = 0; center = default;
                using var tr = db.TransactionManager.StartTransaction();
                var reg = LegendStore.Load(db, tr);
                var def = IsoDef(reg, s);
                reg.Add(def);
                BuildManagedLegend(db, tr, reg, def, out _, out _);
                LegendStore.Save(db, tr, reg);
                LegendManagement.TryGetGroupExtents(db, tr, def.GroupName, out var ext);
                mw = ext.MaxPoint.X - ext.MinPoint.X;
                mh = ext.MaxPoint.Y - ext.MinPoint.Y;
                center = new Point2d((ext.MinPoint.X + ext.MaxPoint.X) / 2.0, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2.0);
                tr.Commit();
                return true;
            }

            void CheckAt(string label, double mw, double mh, Point2d center, double scale,
                double? expectedWidth = null, double? expectedHeight = null)
            {
                const double margin = 5.0;
                var plan = ViewportMath.Compute(mw, mh, scale, margin);
                double paperPerModel = 1000.0 / scale;
                double w, h, vh, vw;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lm = LayoutManager.Current;
                    var layout = (Layout)tr.GetObject(lm.GetLayoutId(lm.CurrentLayout), OpenMode.ForRead);
                    var ps = (BlockTableRecord)tr.GetObject(layout.BlockTableRecordId, OpenMode.ForWrite);
                    using var vp = new Viewport();
                    ps.AppendEntity(vp);
                    tr.AddNewlyCreatedDBObject(vp, true);
                    vp.CenterPoint = new Point3d(200, 150, 0);
                    vp.Width = plan.PaperWidthMm;
                    vp.Height = plan.PaperHeightMm;
                    vp.ViewCenter = center;
                    vp.ViewHeight = plan.PaperHeightMm / paperPerModel;
                    w = vp.Width; h = vp.Height; vh = vp.ViewHeight;
                    vw = vp.ViewHeight * (vp.Width / vp.Height);
                    tr.Commit();
                }
                double implied = h / vh;
                bool exact = Math.Abs(implied - paperPerModel) < 1e-6;
                double expW = expectedWidth ?? mw * paperPerModel + 2 * margin;
                double expH = expectedHeight ?? mh * paperPerModel + 2 * margin;
                bool marginsOk = Math.Abs(w - expW) < 1e-3 && Math.Abs(h - expH) < 1e-3;
                bool noClip = vw + 1e-6 >= mw && vh + 1e-6 >= mh;
                checks++;
                allChecks &= exact && marginsOk && noClip;
                ed.WriteMessage(
                    $"\nVPTEST: {label} 1:{scale:0} vp {w:0.0}x{h:0.0}mm schaal {(exact ? "OK" : "FAIL")} " +
                    $"marges {(marginsOk ? "OK" : "FAIL")} clipping {(noClip ? "geen" : "FAIL")}");
            }

            CheckAt("referentie", 12, 8, new Point2d(6, 4), 200, 70, 50);
            CheckAt("referentie", 12, 8, new Point2d(6, 4), 500, 34, 26);
            CheckAt("referentie", 12, 8, new Point2d(6, 4), 1000, 22, 18);

            if (!Measure(new LegendSettings { Scale = 200 }, out var mw0, out var mh0, out var c0))
            {
                ed.WriteMessage("\nVPTEST: geen legenda om omheen te meten.");
                return;
            }
            PurgePending(db);
            ed.WriteMessage($"\nVPTEST: standaard {mw0:0.0} x {mh0:0.0} modeleenheden");
            foreach (var scale in new[] { 100.0, 200.0, 500.0, 1000.0 })
                CheckAt("standaard", mw0, mh0, c0, scale);

            var twoCol = new LegendSettings { Scale = 200 };
            twoCol.Columns = 2;
            if (Measure(twoCol, out var mw1, out var mh1, out var c1))
            {
                PurgePending(db);
                ed.WriteMessage($"\nVPTEST: 2-koloms {mw1:0.0} x {mh1:0.0} modeleenheden");
                CheckAt("2-koloms", mw1, mh1, c1, 200.0);
            }

            var bare = new LegendSettings { Scale = 200 };
            bare.DrawBorder = false;
            bare.IncludeRemarks = false;
            bare.IncludeScaleBar = false;
            if (Measure(bare, out var mw2, out var mh2, out var c2))
            {
                PurgePending(db);
                ed.WriteMessage($"\nVPTEST: kaal {mw2:0.0} x {mh2:0.0} modeleenheden");
                CheckAt("kaal", mw2, mh2, c2, 200.0);
            }

            var threeCol = new LegendSettings { Scale = 200 };
            threeCol.Columns = 3;
            if (Measure(threeCol, out var mw3, out var mh3, out var c3))
            {
                PurgePending(db);
                ed.WriteMessage($"\nVPTEST: 3-koloms {mw3:0.0} x {mh3:0.0} modeleenheden");
                CheckAt("3-koloms", mw3, mh3, c3, 200.0);
            }

            var full = new LegendSettings { Scale = 200 };
            full.IncludeQuantities = true;
            full.IncludeRemarks = true;
            full.IncludeScaleBar = true;
            if (Measure(full, out var mw4, out var mh4, out var c4))
            {
                PurgePending(db);
                ed.WriteMessage($"\nVPTEST: volledig {mw4:0.0} x {mh4:0.0} modeleenheden");
                CheckAt("volledig", mw4, mh4, c4, 500.0);
            }

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var def = IsoDef(reg, new LegendSettings { Scale = 200 });
                reg.Add(def);
                BuildManagedLegend(db, tr, reg, def, out _, out _);
                {
                    LegendStore.Save(db, tr, reg);
                    LegendManagement.TryGetGroupExtents(db, tr, def.GroupName, out var before);
                    var cBefore = new Point2d(
                        (before.MinPoint.X + before.MaxPoint.X) / 2.0,
                        (before.MinPoint.Y + before.MaxPoint.Y) / 2.0);

                    var move = Matrix3d.Displacement(new Vector3d(1000, 500, 0));
                    var gd = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                    var g = (Group)tr.GetObject(gd.GetAt(def.GroupName), OpenMode.ForRead);
                    foreach (var entity in LegendManagement.Entities(g.GetAllEntityIds(), tr, OpenMode.ForWrite))
                        entity.TransformBy(move);

                    LegendManagement.TryGetGroupExtents(db, tr, def.GroupName, out var after);
                    var cAfter = new Point2d(
                        (after.MinPoint.X + after.MaxPoint.X) / 2.0,
                        (after.MinPoint.Y + after.MaxPoint.Y) / 2.0);
                    double mwm = after.MaxPoint.X - after.MinPoint.X;
                    double mhm = after.MaxPoint.Y - after.MinPoint.Y;
                    bool moved = Math.Abs(cAfter.X - (cBefore.X + 1000)) < 1e-3
                        && Math.Abs(cAfter.Y - (cBefore.Y + 500)) < 1e-3;
                    tr.Commit();
                    PurgePending(db);
                    ed.WriteMessage($"\nVPTEST: verplaatst center {(moved ? "OK" : "FAIL")}");
                    allChecks &= moved;
                    CheckAt("verplaatst", mwm, mhm, cAfter, 200.0);
                }
            }

            var sym = new LegendSettings { Scale = 200 };
            sym.ToonGeometrie = false; sym.ToonVlakken = false; sym.ToonArceringen = false;
            sym.ToonVlakvullingen = false; sym.ToonSymbolen = true; sym.InsertSymbolBlocks = true;
            if (Measure(sym, out var mw5, out var mh5, out var c5))
            {
                PurgePending(db);
                ed.WriteMessage($"\nVPTEST: symboolzwaar {mw5:0.0} x {mh5:0.0} modeleenheden");
                CheckAt("symboolzwaar", mw5, mh5, c5, 200.0);
            }

            var rem = new LegendSettings { Scale = 200 };
            rem.IncludeRemarks = true;
            rem.RemarksText = string.Join("\n",
                Enumerable.Range(1, 18).Select(i => $"Opmerkingregel {i} met wat extra tekst om te laten teruglopen"));
            if (Measure(rem, out var mw6, out var mh6, out var c6))
            {
                PurgePending(db);
                ed.WriteMessage($"\nVPTEST: opmerkingzwaar {mw6:0.0} x {mh6:0.0} modeleenheden");
                CheckAt("opmerkingzwaar", mw6, mh6, c6, 200.0);
            }
            ed.WriteMessage($"\nVPTEST totaal: {checks} controles -> {(allChecks && checks == 14 ? "OK" : "FAIL")}");
        }
    }
}
