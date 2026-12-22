using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcAp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDAXREFRENDERTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefRenderTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database; var ed = doc.Editor;
        string xpath = Path.Join(Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath(), "xrefrender_src.dwg");
        DiagnosticRun.Execute(() =>
        {
            CreateXrefRenderDwg(xpath);
            AttachAndInsert(db, xpath, "KADER");

            var settings = new LegendSettings();
            settings.IncludeXrefLayers = true;
            settings.HatchScaleFactor = 1.0;
            int entryCount = BuildPlaceXrefLegend(db, settings, out string err, out string groupName, out ObjectId blockRecordId);
            string gColor = ReadAci(db, XrefGLayer), aColor = ReadAci(db, XrefALayer);

            bool parseOk = entryCount >= 2;
            bool noDbErr = err == "geen";
            bool colorOk = gColor == "1" && aColor == "3";
            (int Members, int Entities, int Hatches, int MTexts, int DbTexts) ownership = default;
            int symbolPrimitives = 0, symbolText = 0, hatchLoops = 0;
            bool hatchStyleOk = false;
            if (noDbErr)
            {
                using var tr = db.TransactionManager.StartTransaction();
                ownership = AssertLegendHostOwnership(db, tr, groupName, blockRecordId);
                var block = (BlockTableRecord)tr.GetObject(blockRecordId, OpenMode.ForRead);
                foreach (ObjectId id in block)
                {
                    var entity = tr.GetObject(id, OpenMode.ForRead);
                    if (entity is Circle)
                        symbolPrimitives++;
                    else if (entity is MText text
                        && text.Contents.Contains("XREF-SYMBOL", System.StringComparison.Ordinal))
                        symbolText++;
                    else if (entity is Hatch hatch)
                    {
                        hatchLoops += hatch.NumberOfLoops;
                        if (hatch.Layer.StartsWith(XrefALayer, System.StringComparison.OrdinalIgnoreCase)
                            && hatch.PatternName.Equals("ANSI31", System.StringComparison.OrdinalIgnoreCase))
                            hatchStyleOk = Math.Abs(hatch.PatternScale - 1.5) < 1e-9
                                && Math.Abs(hatch.PatternAngle - Math.PI / 4.0) < 1e-9;
                    }
                }
                tr.Commit();
            }
            bool ownershipOk = ownership.Members > 0 && ownership.Entities > 0
                && ownership.Hatches > 0 && ownership.MTexts > 0 && ownership.DbTexts == 0;
            bool symbolOk = symbolPrimitives > 0 && symbolText > 0;
            ed.WriteMessage($"\nXREFRENDER parse: entries={entryCount} -> {(parseOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFRENDER database: fout={err} -> {(noDbErr ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFRENDER kleur: G-swatch={gColor}(rood=1) A-swatch={aColor}(groen=3) -> {(colorOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFRENDER symbol: primitives={symbolPrimitives} bron-MText={symbolText} -> {(symbolOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFRENDER hatch: ANSI31 schaal=1.5 hoek=45° -> {(hatchStyleOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFRENDER ownership: entities={ownership.Entities} hatches={ownership.Hatches} hatchloops={hatchLoops} MText={ownership.MTexts} DBText={ownership.DbTexts} -> {(ownershipOk && hatchLoops > 0 ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFRENDER: totaal -> {(parseOk && noDbErr && colorOk && ownershipOk && hatchLoops > 0 && symbolOk && hatchStyleOk ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefRenderTest");
    }

    [CommandMethod("NLCSLEGENDAXREFVISIBILITYTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefVisibilityTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database;
        var ed = doc.Editor;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        string sourcePath = Path.Join(dir, "xref-visibility-" + Guid.NewGuid().ToString("N") + ".dwg");
        const string xrefName = "VISIBILITYTEST";
        string dependentLayer = string.Empty;
        string error = "geen";
        (int Rows, double Length) baseline = default;
        (int Rows, double Length) hiddenOff = default;
        (int Rows, double Length) includedOff = default;
        (int Rows, double Length) hiddenFrozen = default;
        (int Rows, double Length) includedFrozen = default;
        var settings = new LegendSettings();
        settings.IncludeXrefLayers = true;
        settings.IncludeInvisibleLayers = false;

        try
        {
            CreateXrefLineDwg(sourcePath, XrefGLayer, 1, 5.0);
            AttachAndInsert(db, sourcePath, xrefName);
            dependentLayer = FindXrefDependentLayer(db, XrefGLayer);
            baseline = AnalyzeXrefRows(db, settings);

            SetXrefLayerFlags(db, dependentLayer, isOff: true, isFrozen: false);
            hiddenOff = AnalyzeXrefRows(db, settings);
            settings.IncludeInvisibleLayers = true;
            includedOff = AnalyzeXrefRows(db, settings);

            SetXrefLayerFlags(db, dependentLayer, isOff: false, isFrozen: true);
            settings.IncludeInvisibleLayers = false;
            hiddenFrozen = AnalyzeXrefRows(db, settings);
            settings.IncludeInvisibleLayers = true;
            includedFrozen = AnalyzeXrefRows(db, settings);
        }
        catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            error = ex.GetType().Name + ": " + ex.Message;
        }
        finally
        {
            if (!string.IsNullOrEmpty(dependentLayer))
            {
                try { SetXrefLayerFlags(db, dependentLayer, isOff: false, isFrozen: false); }
                catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException) { error += "; opruimen: " + ex; }
            }
        }

        bool baselineOk = baseline.Rows == 1 && System.Math.Abs(baseline.Length - 5.0) < 0.01;
        bool offOk = hiddenOff.Rows == 0 && includedOff.Rows == 1
            && System.Math.Abs(includedOff.Length - 5.0) < 0.01;
        bool frozenOk = hiddenFrozen.Rows == 0 && includedFrozen.Rows == 1
            && System.Math.Abs(includedFrozen.Length - 5.0) < 0.01;
        bool allOk = error == "geen" && baselineOk && offOk && frozenOk;
        ed.WriteMessage($"\nXREF visibility baseline: rows={baseline.Rows} lengte={baseline.Length:0.#} m -> {(baselineOk ? "OK" : "FAIL")}");
        ed.WriteMessage($"\nXREF visibility off: standaard={hiddenOff.Rows} inclusief-onzichtbaar={includedOff.Rows}/{includedOff.Length:0.#} m -> {(offOk ? "OK" : "FAIL")}");
        ed.WriteMessage($"\nXREF visibility frozen: standaard={hiddenFrozen.Rows} inclusief-onzichtbaar={includedFrozen.Rows}/{includedFrozen.Length:0.#} m -> {(frozenOk ? "OK" : "FAIL")}");
        ed.WriteMessage($"\nXREF visibility totaal: {(allOk ? "OK" : "FAIL")}; fout={error}");
    }

    [CommandMethod("NLCSLEGENDAXREFSTATESTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefStatesTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database;
        var ed = doc.Editor;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        string sourcePath = Path.Join(dir, "xref-state-" + Guid.NewGuid().ToString("N") + ".dwg");
        string unavailablePath = sourcePath + ".unavailable";
        const string xrefName = "STATETEST";
        string error = "geen";
        bool sourceMoved = false;
        bool missingObserved = false;
        (int Rows, double Length) baseline = default;
        (int Rows, double Length) unloaded = default;
        (int Rows, double Length) unloadedIncludingInvisible = default;
        (int Rows, double Length) missing = default;
        (int Rows, double Length) restored = default;
        var settings = new LegendSettings();
        settings.IncludeXrefLayers = true;
        settings.IncludeInvisibleLayers = false;

        try
        {
            CreateXrefLineDwg(sourcePath, XrefGLayer, 1, 5.0);
            AttachAndInsert(db, sourcePath, xrefName);
            baseline = AnalyzeXrefRows(db, settings);

            ed.Command("_.-XREF", "_Unload", xrefName);
            unloaded = AnalyzeXrefRows(db, settings);
            settings.IncludeInvisibleLayers = true;
            unloadedIncludingInvisible = AnalyzeXrefRows(db, settings);
            settings.IncludeInvisibleLayers = false;

            File.Move(sourcePath, unavailablePath);
            sourceMoved = true;
            missingObserved = !File.Exists(sourcePath) && File.Exists(unavailablePath);
            ed.Command("_.-XREF", "_Reload", xrefName);
            missing = AnalyzeXrefRows(db, settings);

            File.Move(unavailablePath, sourcePath);
            sourceMoved = false;
            ed.Command("_.-XREF", "_Reload", xrefName);
            restored = AnalyzeXrefRows(db, settings);
        }
        catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            error = ex.GetType().Name + ": " + ex.Message;
        }
        finally
        {
            if (sourceMoved && File.Exists(unavailablePath) && !File.Exists(sourcePath))
            {
                try { File.Move(unavailablePath, sourcePath); }
                catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException) { error += "; xref-bron opruimen: " + ex; }
            }
        }

        bool baselineOk = baseline.Rows == 1 && System.Math.Abs(baseline.Length - 5.0) < 0.01;
        bool unloadedOk = unloaded.Rows == 0 && unloadedIncludingInvisible.Rows == 0;
        bool missingOk = missingObserved && missing.Rows == 0;
        bool restoredOk = restored.Rows == 1 && System.Math.Abs(restored.Length - 5.0) < 0.01;
        bool allOk = error == "geen" && baselineOk && unloadedOk && missingOk && restoredOk;
        ed.WriteMessage($"\nXREF status baseline: rows={baseline.Rows} lengte={baseline.Length:0.#} m -> {(baselineOk ? "OK" : "FAIL")}");
        ed.WriteMessage($"\nXREF status unloaded: standaard={unloaded.Rows} inclusief-onzichtbaar={unloadedIncludingInvisible.Rows} -> {(unloadedOk ? "OK" : "FAIL")}");
        ed.WriteMessage($"\nXREF status missing: bron-afwezig={missingObserved} rows={missing.Rows} -> {(missingOk ? "OK" : "FAIL")}");
        ed.WriteMessage($"\nXREF status restored: rows={restored.Rows} lengte={restored.Length:0.#} m -> {(restoredOk ? "OK" : "FAIL")}");
        ed.WriteMessage($"\nXREF status totaal: {(allOk ? "OK" : "FAIL")}; fout={error}");
    }

    [CommandMethod("NLCSLEGENDAXREFNESTEDTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefNestedTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database; var ed = doc.Editor;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        string inner = Path.Join(dir, "xref_inner.dwg");
        string outer = Path.Join(dir, "xref_outer.dwg");
        DiagnosticRun.Execute(() =>
        {
            CreateNestedXrefDwgs(inner, outer);
            AttachAndInsert(db, outer, "OUTER");

            string rawNested = "geen";
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId lid in lt)
                    if (tr.GetObject(lid, OpenMode.ForRead) is LayerTableRecord r
                        && r.Name.Contains('|')
                        && r.Name.EndsWith(XrefGLayer, System.StringComparison.OrdinalIgnoreCase))
                        rawNested = r.Name;
                tr.Commit();
            }

            var settings = new LegendSettings();
            settings.IncludeXrefLayers = true;
            int entryCount = BuildPlaceXrefLegend(db, settings, out string err, out _, out _);
            string gColor = ReadAci(db, XrefGLayer), aColor = ReadAci(db, XrefALayer);

            int segments = rawNested.Split('|').Length;
            bool nestedNameOk = segments >= 2;
            bool parseOk = entryCount >= 2;
            bool noDbErr = err == "geen";
            bool colorOk = gColor == "1" && aColor == "3";
            ed.WriteMessage($"\nXREFNESTED naam: {rawNested} (segmenten={segments}) -> {(nestedNameOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFNESTED parse: entries={entryCount} -> {(parseOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFNESTED database: fout={err} -> {(noDbErr ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFNESTED kleur: G={gColor}(rood=1) A={aColor}(groen=3) -> {(colorOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFNESTED: totaal -> {(nestedNameOk && parseOk && noDbErr && colorOk ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefNestedTest");
    }

    [CommandMethod("NLCSLEGENDAXREFSAVESETUP", CommandFlags.Modal)]
    public void NlcsLegendaXrefSaveSetup()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database; var ed = doc.Editor;
        string xpath = Path.Join(Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath(), "xrefrender_src.dwg");
        DiagnosticRun.Execute(() =>
        {
            CreateXrefRenderDwg(xpath);
            AttachAndInsert(db, xpath, "KADER");
            var settings = new LegendSettings();
            settings.IncludeXrefLayers = true;
            int entryCount = BuildPlaceXrefLegend(db, settings, out string err, out _, out _);
            ed.WriteMessage($"\nXREFSAVE setup: entries={entryCount} fout={err}. QSAVE, heropenen, dan NLCSLEGENDAXREFSAVEVERIFY.");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefSaveSetup");
    }

    [CommandMethod("NLCSLEGENDAXREFSAVEVERIFY", CommandFlags.Modal)]
    public void NlcsLegendaXrefSaveVerify()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database; var ed = doc.Editor;
        string err = "geen"; int updated = 0;
        try
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var reg = LegendStore.Load(db, tr);
                foreach (var def in reg.Legends.ToArray())
                {
                    BuildManagedLegend(db, tr, reg, def, out _, out _);
                    updated++;
                }
                LegendStore.Save(db, tr, reg);
                tr.Commit();
            }
            PurgePending(db);
        }
        catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException) { err = ex.ToString(); }

        string gColor = ReadAci(db, XrefGLayer), aColor = ReadAci(db, XrefALayer);
        bool noDbErr = err == "geen";
        bool updOk = updated >= 1;
        bool colorOk = gColor == "1" && aColor == "3";
        ed.WriteMessage($"\nXREFSAVE verify: bijgewerkt={updated} fout={err} -> {(noDbErr && updOk ? "OK" : "FAIL")}");
        ed.WriteMessage($"\nXREFSAVE kleur na heropenen: G={gColor}(rood=1) A={aColor}(groen=3) -> {(colorOk ? "OK" : "FAIL")}");
        ed.WriteMessage($"\nXREFSAVE: totaal -> {(noDbErr && updOk && colorOk ? "OK" : "FAIL")}");
    }
}
