using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDAXREFCHOICEREGRESSION", CommandFlags.Modal)]
    public void NlcsLegendaXrefChoiceRegression()
    {
        var doc = AcApp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        DiagnosticRun.Execute(() =>
        {
            var db = doc.Database;
            var rotation = Matrix3d.Rotation(0.37, Vector3d.ZAxis, Point3d.Origin);
            var mirror = new SymbolTransform(-Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis);
            var rotatedMirror = new SymbolTransform(mirror.XAxis.TransformBy(rotation), mirror.YAxis.TransformBy(rotation), mirror.ZAxis);
            if (rotatedMirror.WithoutRotation().Signature != mirror.WithoutRotation().Signature
                || mirror.WithoutRotation().Signature == SymbolTransform.Identity.Signature)
                throw new InvalidOperationException("Draairichting samenvoegen verliest spiegeling.");
            var tilted = SymbolTransform.From(Matrix3d.Rotation(0.4, Vector3d.XAxis, Point3d.Origin));
            if (tilted.WithoutRotation() != tilted) throw new InvalidOperationException("Draairichting wijzigt gekanteld symbool.");
            string path = Path.Join(Path.GetDirectoryName(db.Filename)!, "locked-symbol-source.dwg");
            const string layerName = "N-WE-GR-BOOM-S";
            using (var source = new Database(true, true))
            {
                using var tr = source.TransactionManager.StartTransaction();
                var layers = (LayerTable)tr.GetObject(source.LayerTableId, OpenMode.ForWrite);
                var layer = new LayerTableRecord { Name = layerName };
                layers.Add(layer); tr.AddNewlyCreatedDBObject(layer, true);
                var blocks = (BlockTable)tr.GetObject(source.BlockTableId, OpenMode.ForWrite);
                var symbol = new BlockTableRecord { Name = "BOOM" };
                blocks.Add(symbol); tr.AddNewlyCreatedDBObject(symbol, true);
                using var circle = new Circle(Point3d.Origin, Vector3d.ZAxis, 8) { LayerId = layer.ObjectId };
                symbol.AppendEntity(circle); tr.AddNewlyCreatedDBObject(circle, true);
                var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source), OpenMode.ForWrite);
                AddTree(new Scale3d(1));
                AddTree(new Scale3d(2));
                AddTree(new Scale3d(2, 1, 1));

                void AddTree(Scale3d scale)
                {
                    var position = new Point3d(scale.X * 50, scale.Y * 50, 0);
                    using var tree = new BlockReference(position, symbol.ObjectId) { LayerId = layer.ObjectId, ScaleFactors = scale };
                    model.AppendEntity(tree);
                    tr.AddNewlyCreatedDBObject(tree, true);
                }

                var smaller = new BlockTableRecord { Name = "KLEINERE_BOOM" };
                blocks.Add(smaller); tr.AddNewlyCreatedDBObject(smaller, true);
                using var smallCircle = new Circle(Point3d.Origin, Vector3d.ZAxis, 4) { LayerId = layer.ObjectId };
                smaller.AppendEntity(smallCircle); tr.AddNewlyCreatedDBObject(smallCircle, true);
                using var smallReference = new BlockReference(new Point3d(250, 250, 0), smaller.ObjectId) { LayerId = layer.ObjectId };
                model.AppendEntity(smallReference); tr.AddNewlyCreatedDBObject(smallReference, true);
                using var rotated = new BlockReference(new Point3d(300, 300, 0), symbol.ObjectId)
                    { LayerId = layer.ObjectId, Rotation = 0.37 };
                model.AppendEntity(rotated); tr.AddNewlyCreatedDBObject(rotated, true);
                foreach (var (definition, radius) in new[] { (symbol, 0.8), (smaller, 0.4) })
                {
                    using var hatch = new Hatch { LayerId = layer.ObjectId };
                    definition.AppendEntity(hatch); tr.AddNewlyCreatedDBObject(hatch, true);
                    hatch.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
                    var points = new Point2dCollection { new(-radius, 0), new(radius, 0) };
                    var bulges = new DoubleCollection { 1, 1 };
                    hatch.AppendLoop(HatchLoopTypes.External | HatchLoopTypes.Polyline, points, bulges);
                    hatch.EvaluateHatch(true);
                }
                layer.IsLocked = true;
                tr.Commit();
                source.SaveAs(path, DwgVersion.Current);
            }
            File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
            var hash = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path));
            AttachAndInsert(db, path, "DTM_SOURCE");
            CheckSavedXrefSelection(db);
            var choice = BuildLayerChoices(db, new()).Single(c => c.Layer == "DTM_SOURCE|" + layerName && c.SymbolBlock == "DTM_SOURCE|BOOM");
            if (choice.Type != NlcsDrawType.Symbool || !choice.IsValid)
                throw new InvalidOperationException("Gekwalificeerde symboolkeuze ontbreekt.");
            foreach (var (merge, rotate, expected) in new[] { (false, false, 5), (true, false, 3), (true, true, 2) })
            {
                using var tr = db.TransactionManager.StartTransaction();
                var settings = new LegendSettings { IncludeXrefLayers = true, NormalizeSymbols = true, MergeSymbolSizes = merge, MergeSymbolRotations = rotate,
                    Scale = 500, IncludeRemarks = false, IncludeFooter = false, IncludeScaleBar = false };
                var analysis = DrawingAnalyzer.Analyze(db, tr, settings);
                if (analysis.Entries.Count != expected || analysis.Entries.Sum(e => e.Metric.Count) != 5)
                    throw new InvalidOperationException($"Grootte/rotatie {merge}/{rotate}: {analysis.Entries.Count}/{expected} regels, {analysis.Entries.Sum(e => e.Metric.Count)}/5 objecten.");
                var block = LegendBuilder.BuildBlock(db, tr, analysis, settings, out _, out var issues);
                if (issues.Count != 0) throw new InvalidOperationException("Vergrendelde bron niet getekend.");
                var circles = ((BlockTableRecord)tr.GetObject(block, OpenMode.ForRead)).Cast<ObjectId>()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead)).OfType<Entity>()
                    .Where(e => e is Circle or Ellipse or BlockReference && e.Layer.Contains("BOOM", StringComparison.Ordinal)).ToArray();
                if (circles.Length != analysis.Entries.Count || circles.Any(c =>
                    c.GeometricExtents.MaxPoint.Y - c.GeometricExtents.MinPoint.Y > settings.ToModel(settings.SwatchHeightMm) + 1e-7))
                    throw new InvalidOperationException($"Genormaliseerd symbool: {circles.Length}/{analysis.Entries.Count}; hoogtes: {string.Join(", ", circles.Select(c => c.GeometricExtents.MaxPoint.Y - c.GeometricExtents.MinPoint.Y))}.");
                tr.Abort();
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var settings = new LegendSettings { IncludeXrefLayers = false, NormalizeSymbols = true, ManualEntries = new() { choice } };
                var analysis = DrawingAnalyzer.Analyze(db, tr, settings);
                if (analysis.Entries.Count != 1 || !analysis.Entries[0].IsManual) throw new InvalidOperationException("Eigen xref-regel ontbreekt.");
                LegendBuilder.BuildBlock(db, tr, analysis, settings, out int count, out var issues);
                if (count != 1 || issues.Count != 0) throw new InvalidOperationException("Eigen xref-symbool niet getekend.");
                tr.Abort();
            }
            if (!hash.SequenceEqual(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))))
                throw new InvalidOperationException("Bronbestand gewijzigd.");
            doc.Editor.WriteMessage("\nXREFCHOICEREGRESSION alleen-lezen/vergrendeld, eigen symbool, grootte en normalisatie -> OK");
        }, message => doc.Editor.WriteMessage(message), nameof(NlcsLegendaXrefChoiceRegression));
    }

    private static void CheckSavedXrefSelection(Database db)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var legend = new LegendDefinition { Scope = LegendScope.Selection, CompositionLocked = true };
        var settings = legend.Settings;
        settings.IncludeXrefLayers = true;
        var trees = DrawingAnalyzer.Analyze(db, tr, settings).Entries.SelectMany(e => e.Sources).ToArray();
        var source = trees[0];
        var previous = source with { DrawingId = source.DrawingId.Split(':')[0] + ":FFFFF" };
        var row = new SavedLegendRow { Sources = { previous } };
        legend.ApprovedRows.Add(row);
        settings.RowChoices.Add(new RowChoice { Sources = { previous }, Description = "Gekozen boom" });
        AnalysisResult Read() => DrawingAnalyzer.AnalyzeLegend(db, tr, legend, settings, null);
        void Empty()
        {
            if (Read().Entries.Count > 0) throw new InvalidOperationException("Bronselectie onbedoeld uitgebreid.");
        }
        settings.IncludeXrefLayers = false;
        Empty();
        settings.IncludeXrefLayers = true;
        row.Sources[0] = previous with { DrawingId = Guid.NewGuid().ToString("B") + ":FFFFF" };
        Empty();
        row.Sources[0] = previous with { Layer = "DTM_SOURCE|B-WE-GR-OVERIG-S" };
        Empty();
        row.Sources[0] = previous;
        var result = Read().Entries.Single();
        if (result.Sources.Single() != source || result.Description != "Gekozen boom" || row.Sources.Single() != source)
            throw new InvalidOperationException("Gekozen boom of omschrijving niet hersteld.");
        row.Sources[0] = previous with { Id = "GEKOPPELD:FFFFF:" + previous.SourceHandle, Symbol = "" };
        if (Read().Entries.Single().Sources.Single() != source ||
            row.Sources.Single().Id != $"GEKOPPELD:{source.DrawingId.Split(':')[1]}:{source.SourceHandle}")
            throw new InvalidOperationException("Koppeling met de opnieuw geplaatste xref ontbreekt.");
        row.Sources.Add(previous);
        if (Read().Entries.Single().Sources.Single() != source || row.Sources.Any(s => s.DrawingId != source.DrawingId))
            throw new InvalidOperationException("Gekoppeld voorbeeld verdringt de oorspronkelijke bronselectie.");
        row.Sources.Clear();
        row.Sources.Add(previous);
        row.Status = source.Status;
        row.SampleBlock = "voorbeeld";
        row.Manual = true;
        var link = new RowChoice { PreviousRowId = row.Id, Sources = { trees[1] } };
        settings.RowChoices.Add(link);
        if (Read().Entries.Single().Sources.Single() != trees[1])
            throw new InvalidOperationException("Gekozen boom ontbreekt na opnieuw koppelen.");
        using var line = new Line(Point3d.Origin, new Point3d(20, 0, 0)) { LayerId = ReviewLayer(db, tr, "N-WE-RI-GWA-G") };
        ReviewAppend(ReviewModel(db, tr), tr, line);
        var local = DrawingAnalyzer.Analyze(db, tr, settings, new[] { line.ObjectId }).Entries.Single().Sources.Single();
        link.Sources[0] = local;
        if (Read().Entries.Single().Sources.Single() != local)
            throw new InvalidOperationException("Gekozen lijn uit de hoofdtekening ontbreekt.");
        link.Sources[0] = local with { DrawingId = Guid.NewGuid().ToString() };
        Empty();
        row.Manual = false;
        settings.RowChoices.Remove(link);
        legend.Scope = LegendScope.WholeDrawing;
        Read();
        if (row.Sources.Single() != source) throw new InvalidOperationException("Nieuwe plaatsing niet herkend in de hele tekening.");
        legend.Scope = LegendScope.Selection;
        legend.Rows.Add(row.Clone());
        var omitted = Read().Entries;
        var filtered = new AnalysisResult { Omitted = omitted };
        var kept = LegendRowSamples.Retain(filtered, legend, true).Entries.Single();
        if (kept.MissingSource || !kept.ExcludedBySource || LegendUpdatePlan.Compare(legend.Rows, new[] { kept }).Single().Change != "Bewaard")
            throw new InvalidOperationException("Uitgesloten boom gemeld als ontbrekend.");
        var other = new LegendSettings { SourceViewportHandles = { "AA" } };
        KeepSourceSelection(other, new() { SourceViewportHandles = { "BB" } });
        if (other.SourceViewportHandles.Single() != "BB") throw new InvalidOperationException("Kaartvenster vervangen.");
        row.Sources.Clear();
        row.Sources.Add(source);
        var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
        using var copy = new BlockReference(new Point3d(27, 21, 0), table["DTM_SOURCE"]);
        model.AppendEntity(copy);
        tr.AddNewlyCreatedDBObject(copy, true);
        if (Read().Entries.Single().Sources.Single() != source)
            throw new InvalidOperationException("De bekende plaatsing is vervangen.");
        row.Sources[0] = previous;
        Empty();
        if (!Read().SelectionNotes.Any(n => n.Change == "Bronkeuze nodig"))
            throw new InvalidOperationException("Geen melding bij meerdere plaatsingen.");
        tr.Abort();
    }
}
