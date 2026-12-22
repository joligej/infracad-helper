using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDATEMPLATEMETEN", CommandFlags.Modal)]
    public void NlcsLegendaTemplateMeten()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            double scale = 200.0;
            if (double.TryParse(Environment.GetEnvironmentVariable("NLCS_MEET_SCALE"), out var s) && s > 0)
                scale = s;
            int insunits = db.Insunits == UnitsValue.Meters ? 6 : (int)db.Insunits;
            double mmPerModel = (db.Insunits == UnitsValue.Millimeters ? 1.0 : 1000.0) / scale;

            var samples = new List<(double w, double h, double cx, double cy)>();
            var frames = new List<double>();
            var symbols = new List<(string block, double sx, double sy, double rot, double w, double h)>();
            var texts = new List<(double height, double x, double y)>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var ent = tr.GetObject(id, OpenMode.ForRead);
                    if (ent is Polyline pl && pl.Closed && pl.NumberOfVertices is 4 or 5)
                    {
                        var ext = pl.GeometricExtents;
                        double fw = ext.MaxPoint.X - ext.MinPoint.X, fh = ext.MaxPoint.Y - ext.MinPoint.Y;
                        if (fw > 2 && fw < 8 && fh > 0.3 && fh < 3 && fw > fh)
                            frames.Add(fw);
                    }
                    else if (ent is Curve crv and (Polyline or Line))
                    {
                        var ext = crv.GeometricExtents;
                        double w = ext.MaxPoint.X - ext.MinPoint.X;
                        double h = ext.MaxPoint.Y - ext.MinPoint.Y;
                        if (w > 2 && w < 8 && h < 1.5)
                            samples.Add((w, h, (ext.MinPoint.X + ext.MaxPoint.X) / 2.0, (ext.MinPoint.Y + ext.MaxPoint.Y) / 2.0));
                    }
                    else if (ent is BlockReference br)
                    {
                        double w = 0, h = 0;
                        try { var ext = br.GeometricExtents; w = ext.MaxPoint.X - ext.MinPoint.X; h = ext.MaxPoint.Y - ext.MinPoint.Y; }
                        catch (Autodesk.AutoCAD.Runtime.Exception) { continue; }
                        if (br.ScaleFactors.X > 0 && w > 0 && w < 12 && h < 12)
                            symbols.Add((br.Name, br.ScaleFactors.X, br.ScaleFactors.Y, br.Rotation, w, h));
                    }
                    else if (ent is DBText t && t.Height > 0)
                        texts.Add((t.Height, t.Position.X, t.Position.Y));
                    else if (ent is MText m && m.TextHeight > 0)
                        texts.Add((m.TextHeight, m.Location.X, m.Location.Y));
                }
                tr.Commit();
            }

            if (samples.Count == 0 || texts.Count == 0)
            {
                ed.WriteMessage("\nMETEN: te weinig meetbare geometrie (samples/teksten).");
                return;
            }

            static double Mode(IEnumerable<double> values, double bucket)
            {
                return values.GroupBy(v => Math.Round(v / bucket) * bucket)
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                    .Select(g => g.Average()).First();
            }

            double swW = Mode(samples.Select(x => x.w), 0.2);
            double frameW = frames.Count > 0 ? Mode(frames, 0.2) : 0;

            double symScale = 0, symPaperW = 0, symPaperH = 0;
            int symCount = symbols.Count;
            string symBlock = "";
            if (symbols.Count > 0)
            {
                symScale = Mode(symbols.Select(s => s.sx), 0.05);
                var dom = symbols.Where(s => Math.Abs(s.sx - symScale) <= 0.05).ToList();
                symBlock = dom.GroupBy(s => s.block).OrderByDescending(g => g.Count()).First().Key;
                symPaperW = Mode(dom.Select(s => s.w), 0.2) * mmPerModel;
                symPaperH = Mode(dom.Select(s => s.h), 0.2) * mmPerModel;
            }

            double descH = Mode(texts.Select(t => t.height), 0.05);
            var desc = texts.Where(t => Math.Abs(t.height - descH) <= descH * 0.1).ToList();
            double colX = Mode(desc.Select(t => t.x), 1.0);
            var column = desc.Where(t => Math.Abs(t.x - colX) <= 2.0).OrderByDescending(t => t.y).ToList();
            var gaps = new List<double>();
            for (int i = 1; i < column.Count; i++)
            {
                double g = column[i - 1].y - column[i].y;
                if (g > descH * 0.5 && g < descH * 6) gaps.Add(g);
            }
            gaps.Sort();
            double pitch = gaps.Count > 0 ? gaps[gaps.Count / 2] : 0;

            var txtModes = texts.Select(t => t.height).GroupBy(v => Math.Round(v / 0.05) * 0.05)
                .OrderByDescending(g => g.Count()).Take(3)
                .Select(g => g.Average() * mmPerModel).OrderBy(v => v).ToList();

            double swWmm = swW * mmPerModel, pitchMm = pitch * mmPerModel, frameWmm = frameW * mmPerModel;
            ed.WriteMessage($"\nMETEN: INSUNITS={insunits} schaal 1:{scale:0} mm/model={mmPerModel:0.###}");
            ed.WriteMessage($"\nMETEN: lijnsample {swWmm:0.0} mm (n={samples.Count}); swatchkader {frameWmm:0.0} mm (n={frames.Count})");
            ed.WriteMessage($"\nMETEN: rijafstand {pitchMm:0.0} mm (n={gaps.Count}, kolom {column.Count})");
            ed.WriteMessage($"\nMETEN: teksthoogtes mm = {string.Join(", ", txtModes.Select(v => v.ToString("0.0")))}");
            ed.WriteMessage($"\nMETEN: symbool insertschaal {symScale:0.###} ({symBlock}) -> {symPaperW:0.0}x{symPaperH:0.0} mm (n={symCount})");

            var json = System.Text.Json.JsonSerializer.Serialize(new
            {
                bron = Path.GetFileName(db.Filename),
                schaal = scale,
                insunits,
                lijnSampleBreedteMm = swWmm,
                swatchKaderBreedteMm = frameWmm,
                rijafstandMm = pitchMm,
                teksthoogtesMm = txtModes,
                symbool = new { insertSchaal = symScale, paperBreedteMm = symPaperW, paperHoogteMm = symPaperH, aantal = symCount }
            }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            string outPath = Environment.GetEnvironmentVariable("NLCS_METING_OUT")
                ?? Path.Join(Path.GetTempPath(), "nlcs-template-meting.json");
            File.WriteAllText(outPath, json);
            ed.WriteMessage($"\nMETEN: meting geschreven naar {outPath}");
        }, message => ed.WriteMessage(message), "NlcsLegendaTemplateMeten");
    }

    [CommandMethod("NLCSLEGENDAPERFTEST", CommandFlags.Modal)]
    public void NlcsLegendaPerfTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            var settings = LoadGlobalDefaults();
            settings.ExcludedDisciplines.Clear();
            settings.ExcludedHoofdgroepen.Clear();

            int entities = 0, layers = 0, entries = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (var _ in ms) entities++;
                layers = ((LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead)).Cast<ObjectId>().Count();
                tr.Commit();
            }

            double Median(List<double> xs) { xs.Sort(); return xs.Count == 0 ? 0 : xs[xs.Count / 2]; }
            var tAnalyze = new List<double>();
            var tGroup = new List<double>();
            var tTree = new List<double>();
            var tCsv = new List<double>();
            var tJson = new List<double>();
            const int runs = 5;
            for (int i = 0; i < runs; i++)
            {
                using var tr = db.TransactionManager.StartTransaction();
                var excluded = LegendManagement.CollectManagedIds(db, tr, LegendStore.Load(db, tr));
                var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog(), excludedIds: excluded,
                    reportTimings: (analyze, group) => { tAnalyze.Add(analyze); tGroup.Add(group); });
                var sw = new System.Diagnostics.Stopwatch();
                entries = analysis.Entries.Count;

                var items = analysis.Entries.Select(e =>
                    (LegendSettings.EntryKey(e), $"[{e.Status.DisplayName()}] {e.Description}", EntryGroupLabel(e)));
                sw.Restart();
                CompositionTree.Build(items, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                sw.Stop(); tTree.Add(sw.Elapsed.TotalMilliseconds);

                sw.Restart(); LegendExport.ToCsv(analysis.Entries); sw.Stop(); tCsv.Add(sw.Elapsed.TotalMilliseconds);
                sw.Restart(); LegendExport.ToJson(analysis.Entries); sw.Stop(); tJson.Add(sw.Elapsed.TotalMilliseconds);
                tr.Commit();
            }

            ed.WriteMessage($"\nPERF: entities={entities} layers={layers} entries={entries} runs={runs}");
            ed.WriteMessage($"\nPERF: analyse mediaan {Median(tAnalyze):0.0} ms");
            ed.WriteMessage($"\nPERF: groepering mediaan {Median(tGroup):0.0} ms");
            ed.WriteMessage($"\nPERF: tree mediaan {Median(tTree):0.0} ms");
            ed.WriteMessage($"\nPERF: csv mediaan {Median(tCsv):0.0} ms");
            ed.WriteMessage($"\nPERF: json mediaan {Median(tJson):0.0} ms");
        }, message => ed.WriteMessage(message), "NlcsLegendaPerfTest");
    }

    [CommandMethod("NLCSLEGENDAKLICATTRTEST", CommandFlags.Modal)]
    public void NlcsLegendaKlicAttrTest()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null)
            return;
        var ed = doc.Editor;
        var db = doc.Database;
        DiagnosticRun.Execute(() =>
        {
            var settings = LoadGlobalDefaults();
            settings.ExcludedDisciplines.Clear();
            settings.ExcludedHoofdgroepen.Clear();
            settings.IncludeInvisibleLayers = true;
            settings.IncludeXrefLayers = true;
            using var tr = db.TransactionManager.StartTransaction();
            var excluded = LegendManagement.CollectManagedIds(db, tr, LegendStore.Load(db, tr));
            var an = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog(), excludedIds: excluded);
            var fromDrawing = an.Entries
                .Where(e => e.DescriptionSource == DescriptionSource.Laagbeschrijving)
                .ToList();
            ed.WriteMessage($"\nKLICATTR: entries={an.Entries.Count} attr-lagen={an.AttrDescribedLayerCount} laagdesc-lagen={an.DescribedLayerCount} met laagbeschrijving-bron={fromDrawing.Count}");
            foreach (var e in fromDrawing.Take(6))
                ed.WriteMessage($"\n  {e.Element} -> \"{e.Description}\"");
            tr.Commit();
        }, message => ed.WriteMessage(message), "NlcsLegendaKlicAttrTest");
    }
}
