using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcAp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDAXREFHOSTTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefHostTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var ed = doc.Editor;
        string dir = Path.GetDirectoryName(doc.Database.Filename) ?? Path.GetTempPath();
        const string layer = "N-WE-VH-WEG-G";
        DiagnosticRun.Execute(() =>
        {
            string samePath = Path.Join(dir, "hostxref_same.dwg");
            string diffPath = Path.Join(dir, "hostxref_diff.dwg");
            CreateXrefLineDwg(samePath, layer, 1, 7.0);
            CreateXrefLineDwg(diffPath, layer, 3, 7.0);

            var same = AnalyzeHostAndXref(samePath, 1, 5.0, "HOSTSAME");
            var sameRows = same.Entries.Where(entry => entry.GeometryLayer is not null).ToList();
            var sameRow = sameRows.SingleOrDefault();
            bool sameOk = sameRow is not null
                && System.Math.Abs(sameRow.Metric.Length - 12.0) < 0.01
                && EntryAci(same, sameRow) == "1"
                && sameRow.SourceLayers.Count == 2;
            bool sameExportOk = sameOk
                && ExportedLengths(sameRows).SequenceEqual(new[] { 12.0 })
                && InfoRowCountMatches(same, new LegendSettings());

            var different = AnalyzeHostAndXref(diffPath, 1, 5.0, "HOSTDIFF");
            var differentRows = different.Entries.Where(entry => entry.GeometryLayer is not null).ToList();
            double red = differentRows.Where(entry => EntryAci(different, entry) == "1").Sum(entry => entry.Metric.Length);
            double green = differentRows.Where(entry => EntryAci(different, entry) == "3").Sum(entry => entry.Metric.Length);
            bool differentOk = differentRows.Count == 2
                && System.Math.Abs(red - 5.0) < 0.01
                && System.Math.Abs(green - 7.0) < 0.01;
            bool differentExportOk = differentOk
                && ExportedLengths(differentRows).SequenceEqual(new[] { 5.0, 7.0 })
                && InfoRowCountMatches(different, new LegendSettings());
            ed.WriteMessage($"\nHOSTXREF gelijk: regels={sameRows.Count} rood={sameRow?.Metric.Length:0.#} m kleur={(sameRow is null ? "geen" : EntryAci(same, sameRow))} -> {(sameOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nHOSTXREF verschillend: regels={differentRows.Count} rood={red:0.#} m groen={green:0.#} m -> {(differentOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nHOSTXREF export/info: gelijk={sameExportOk} verschillend={differentExportOk}");
            ed.WriteMessage($"\nHOSTXREF totaal: {(sameOk && differentOk && sameExportOk && differentExportOk ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefHostTest");
    }

    [CommandMethod("NLCSLEGENDAXREFSPLITTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefSplitTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database; var ed = doc.Editor;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        const string layer = "N-WE-VH-WEG-G";
        DiagnosticRun.Execute(() =>
        {
            var a = Path.Join(dir, "split_a.dwg");
            var b = Path.Join(dir, "split_b.dwg");
            var cpath = Path.Join(dir, "split_c.dwg");
            CreateXrefLineDwg(a, layer, 1, 5.0);
            CreateXrefLineDwg(b, layer, 1, 7.0);
            CreateXrefLineDwg(cpath, layer, 3, 3.0);
            AttachAndInsert(db, a, "SPLITA");
            AttachAndInsert(db, b, "SPLITB");
            AttachAndInsert(db, cpath, "SPLITC");

            var settings = new LegendSettings();
            settings.IncludeXrefLayers = true;
            settings.IncludeQuantities = true;
            using var tr = db.TransactionManager.StartTransaction();
            var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog());
            var rows = analysis.Entries.Where(e => e.GeometryLayer is not null).ToList();
            ed.WriteMessage($"\nSPLIT: regels={rows.Count}");
            foreach (var e in rows)
                ed.WriteMessage($"\nSPLIT: element='{e.Element}' lengte={e.Metric.Length:0.#} kleur={EntryAci(analysis, e)} laag={e.GeometryLayer}");
            double red = rows.Where(e => EntryAci(analysis, e) == "1").Sum(e => e.Metric.Length);
            double green = rows.Where(e => EntryAci(analysis, e) == "3").Sum(e => e.Metric.Length);
            bool rowsOk = rows.Count == 2, redOk = System.Math.Abs(red - 12.0) < 0.01, greenOk = System.Math.Abs(green - 3.0) < 0.01;
            bool exportOk = ExportedLengths(rows).SequenceEqual(new[] { 3.0, 12.0 });
            bool infoOk = InfoRowCountMatches(analysis, settings);
            ed.WriteMessage($"\nSPLIT: rood={red:0.#}(verw 12) groen={green:0.#}(verw 3) regels={rows.Count}(verw 2) export={exportOk} info={infoOk} -> {(rowsOk && redOk && greenOk && exportOk && infoOk ? "OK" : "FAIL")}");
            tr.Commit();

            int built = BuildPlaceXrefLegend(db, settings, out string err, out _, out _);
            string c1 = ReadAci(db, "N-WE-VH-WEG-G"), c2 = ReadAci(db, "N-WE-VH-WEG-G #2");
            bool noErr = err == "geen";
            bool swatchOk = (c1 == "1" && c2 == "3") || (c1 == "3" && c2 == "1");
            ed.WriteMessage($"\nSPLIT: gebouwd regels={built} fout={err} swatchkleuren={c1}/{c2} -> {(noErr && swatchOk ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefSplitTest");
    }

    [CommandMethod("NLCSLEGENDAXREFSTYLETEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefStyleTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database; var ed = doc.Editor;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        const string layer = "N-WE-VH-WEG-G";
        DiagnosticRun.Execute(() =>
        {
            var thin1 = Path.Join(dir, "style_thin1.dwg");
            var thin2 = Path.Join(dir, "style_thin2.dwg");
            var thick = Path.Join(dir, "style_thick.dwg");
            CreateXrefLineDwg(thin1, layer, 1, 4.0, LineWeight.LineWeight025);
            CreateXrefLineDwg(thin2, layer, 1, 6.0, LineWeight.LineWeight025);
            CreateXrefLineDwg(thick, layer, 1, 2.0, LineWeight.LineWeight100);
            AttachAndInsert(db, thin1, "STYLETHIN1");
            AttachAndInsert(db, thin2, "STYLETHIN2");
            AttachAndInsert(db, thick, "STYLETHICK");

            var settings = new LegendSettings();
            settings.IncludeXrefLayers = true;
            settings.IncludeQuantities = true;
            using var tr = db.TransactionManager.StartTransaction();
            var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog());
            var rows = analysis.Entries.Where(e => e.GeometryLayer is not null).ToList();
            ed.WriteMessage($"\nSTYLE: regels={rows.Count}");
            foreach (var e in rows)
                ed.WriteMessage($"\nSTYLE: lengte={e.Metric.Length:0.#} laag={e.GeometryLayer}");
            bool rowsOk = rows.Count == 2;
            var thinRow = rows.SingleOrDefault(e => System.Math.Abs(e.Metric.Length - 10.0) < 0.01);
            var thickRow = rows.SingleOrDefault(e => System.Math.Abs(e.Metric.Length - 2.0) < 0.01);
            bool thinOk = thinRow is not null
                && analysis.LayerStyles.TryGetValue(thinRow.GeometryLayer!, out var thinStyle)
                && thinStyle.LineWeight == LineWeight.LineWeight025;
            bool thickOk = thickRow is not null
                && analysis.LayerStyles.TryGetValue(thickRow.GeometryLayer!, out var thickStyle)
                && thickStyle.LineWeight == LineWeight.LineWeight100;
            bool styleSplitOk = thinRow is not null && thickRow is not null
                && thinRow.RenderIdentity != thickRow.RenderIdentity;
            tr.Commit();

            int built = BuildPlaceXrefLegend(db, settings, out string err, out _, out _);
            string[] renderLayers = { "N-WE-VH-WEG-G", "N-WE-VH-WEG-G #2" };
            var renderedWeights = renderLayers.Select(name => ReadLineWeight(db, name)).ToArray();
            bool renderedStyleOk = built == 2 && err == "geen"
                && renderedWeights.Contains(LineWeight.LineWeight025)
                && renderedWeights.Contains(LineWeight.LineWeight100);
            ed.WriteMessage($"\nSTYLE: dun-samen(10m)={thinOk} dik-apart(2m)={thickOk} aparte-render-id={styleSplitOk} -> {(rowsOk && thinOk && thickOk && styleSplitOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nSTYLE: echte swatches 0.25/1.00 mm={renderedStyleOk} fout={err} weights={string.Join("/", renderedWeights)} -> {(renderedStyleOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nSTYLE: totaal -> {(rowsOk && thinOk && thickOk && styleSplitOk && renderedStyleOk ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefStyleTest");
    }
}
