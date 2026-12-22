using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDALAAGNAAMTEST", CommandFlags.Modal)]
    public void NlcsLegendaLaagnaamTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        DiagnosticRun.Execute(() =>
        {
            const string src = "N-WE-KL-RENTEST-G";
            const string dst = "N-WE-KL-RENDONE-G";
            const string merge = "N-WE-KL-MERGED-G";

            void MakeLayerLine(string layer, bool locked)
            {
                using var tr = db.TransactionManager.StartTransaction();
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                if (!lt.Has(layer))
                {
                    var ltr = new LayerTableRecord { Name = layer, IsLocked = locked };
                    lt.Add(ltr);
                    tr.AddNewlyCreatedDBObject(ltr, true);
                }
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                using var line = new Autodesk.AutoCAD.DatabaseServices.Line(Point3d.Origin, new Point3d(1, 1, 0)) { Layer = layer };
                ms.AppendEntity(line);
                tr.AddNewlyCreatedDBObject(line, true);
                tr.Commit();
            }

            MakeLayerLine(src, locked: true);

            LayerRename.Plan plan;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                plan = LayerRename.Analyze(db, tr, src, dst);
                tr.Commit();
            }
            ed.WriteMessage($"\nRENTEST: dry-run {src}->{dst} affected={plan.AffectedEntities} locked={plan.SourceLocked} targetExists={plan.TargetExists}");

            bool renamed;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var p = LayerRename.Analyze(db, tr, src, dst);
                renamed = LayerRename.Apply(db, tr, p, false, out var err);
                if (!renamed) ed.WriteMessage($"\nRENTEST: rename fout {err}");
                tr.Commit();
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                ed.WriteMessage($"\nRENTEST: na rename src bestaat={lt.Has(src)} dst bestaat={lt.Has(dst)} dstCount={LayerRename.CountOnLayer(db, tr, dst)}");
                tr.Commit();
            }

            MakeLayerLine(merge, locked: false);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var p = LayerRename.Analyze(db, tr, dst, merge);
                var ok = LayerRename.Apply(db, tr, p, true, out var err);
                if (!ok) ed.WriteMessage($"\nRENTEST: merge fout {err}");
                tr.Commit();
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                int c = LayerRename.CountOnLayer(db, tr, merge);
                bool ok = !lt.Has(dst) && lt.Has(merge) && c == 2;
                ed.WriteMessage($"\nRENTEST: na merge dst weg={!lt.Has(dst)} mergeCount={c} -> {(ok ? "OK" : "FAIL")}");
                tr.Commit();
            }
        }, message => ed.WriteMessage(message), "NlcsLegendaLaagnaamTest");
    }

    [CommandMethod("NLCSLEGENDADESCTEST", CommandFlags.Modal)]
    public void NlcsLegendaDescTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;

        using var userSettings = new GlobalSettingsSnapshot();
        DiagnosticRun.Execute(() =>
        {
            string descKey = string.Empty;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var excluded = LegendManagement.CollectManagedIds(db, tr, LegendStore.Load(db, tr));
                var probe = DrawingAnalyzer.Analyze(db, tr, LoadGlobalDefaults(), catalog: DescriptionCatalog.Default(), excludedIds: excluded);
                if (probe.Entries.Count > 0)
                    descKey = $"{probe.Entries[^1].Hoofdgroep}|{probe.Entries[^1].Element.ToUpperInvariant()}";
                tr.Commit();
            }
            if (descKey.Length == 0) { ed.WriteMessage("\nDESC: geen entries."); return; }

            void SetGlobal(string text)
            {
                var cat = new DescriptionCatalog();
                cat.Elementen[descKey] = new DescriptionEntry { Specifiek = text };
                SaveGlobalCatalog(cat);
            }

            string TextOf(string id)
            {
                using var tr = db.TransactionManager.StartTransaction();
                var reg = LegendStore.Load(db, tr);
                var def = reg.FindById(id)!;
                var excluded = LegendManagement.CollectManagedIds(db, tr, reg);
                var an = DrawingAnalyzer.Analyze(db, tr, def.Settings, catalog: DescriptionCatalog.Default(), excludedIds: excluded);
                var e = an.Entries.FirstOrDefault(x => $"{x.Hoofdgroep}|{x.Element.ToUpperInvariant()}" == descKey);
                tr.Commit();
                return e?.Description ?? "(geen)";
            }

            SetGlobal("GLOBAL-V1");
            string idG1;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var s = LoadGlobalDefaults();
                s.DescriptionOverrides = LoadGlobalDescriptionDefaults();
                var def = IsoDef(reg, s);
                reg.Add(def);
                idG1 = def.Id;
                BuildManagedLegend(db, tr, reg, def, out _, out _);
                LegendStore.Save(db, tr, reg);
                tr.Commit();
            }
            PurgePending(db);
            ed.WriteMessage($"\nDESC: G1 na creatie = \"{TextOf(idG1)}\" (verwacht GLOBAL-V1)");

            SetGlobal("GLOBAL-V2");
            string g1after = TextOf(idG1);
            string idG2;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                var s = LoadGlobalDefaults();
                s.DescriptionOverrides = LoadGlobalDescriptionDefaults();
                var def = IsoDef(reg, s);
                reg.Add(def);
                idG2 = def.Id;
                BuildManagedLegend(db, tr, reg, def, out _, out _);
                LegendStore.Save(db, tr, reg);
                tr.Commit();
            }
            PurgePending(db);
            string g2 = TextOf(idG2);
            bool ok = g1after == "GLOBAL-V1" && g2 == "GLOBAL-V2";
            ed.WriteMessage($"\nDESC: na globaal V2 -> G1=\"{g1after}\" (verwacht GLOBAL-V1) G2=\"{g2}\" (verwacht GLOBAL-V2) -> {(ok ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaDescTest");
    }

    [CommandMethod("NLCSLEGENDAUNDOSETUP", CommandFlags.Modal)]
    public void NlcsLegendaUndoSetup()
    {
        var db = AcApp.DocumentManager.MdiActiveDocument?.Database;
        if (db is null) return;
        using var tr = db.TransactionManager.StartTransaction();
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
        if (!lt.Has("N-WE-KL-UNDOSRC-G"))
        {
            var ltr = new LayerTableRecord { Name = "N-WE-KL-UNDOSRC-G" };
            lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }
        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
        using var line = new Autodesk.AutoCAD.DatabaseServices.Line(Point3d.Origin, new Point3d(1, 1, 0)) { Layer = "N-WE-KL-UNDOSRC-G" };
        ms.AppendEntity(line);
        tr.AddNewlyCreatedDBObject(line, true);
        tr.Commit();
    }

    [CommandMethod("NLCSLEGENDAUNDORENAME", CommandFlags.Modal)]
    public void NlcsLegendaUndoRename()
    {
        var db = AcApp.DocumentManager.MdiActiveDocument?.Database;
        if (db is null) return;
        using var tr = db.TransactionManager.StartTransaction();
        var p = LayerRename.Analyze(db, tr, "N-WE-KL-UNDOSRC-G", "N-WE-KL-UNDODST-G");
        LayerRename.Apply(db, tr, p, false, out _);
        tr.Commit();
    }
}
