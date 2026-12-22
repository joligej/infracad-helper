using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcAp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDAXREFSYMBOLTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefSymbolTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database;
        var ed = doc.Editor;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        const string layer = "N-WE-VH-WEG-G";
        const string symbolLayer = "N-WE-VH-WEG-S";
        DiagnosticRun.Execute(() =>
        {
            string pathA = Path.Join(dir, "symbol_a.dwg");
            string pathB = Path.Join(dir, "symbol_b.dwg");
            string pathC = Path.Join(dir, "symbol_c.dwg");
            string pathD = Path.Join(dir, "symbol_d.dwg");
            string pathE = Path.Join(dir, "symbol_e.dwg");
            string pathF = Path.Join(dir, "symbol_f.dwg");
            CreateXrefLineDwg(pathA, layer, 1, 5.0,
                symbolLayerName: symbolLayer, symbolBlockName: "SYMBOL_A", symbolLabel: "SHARED");
            CreateXrefLineDwg(pathB, layer, 1, 7.0,
                symbolLayerName: symbolLayer, symbolBlockName: "SYMBOL_B", symbolLabel: "SHARED");
            CreateXrefLineDwg(pathC, layer, 1, 3.0,
                symbolLayerName: symbolLayer, symbolBlockName: "SYMBOL_A", symbolLabel: "DIFFERENT");
            CreateXrefLineDwg(pathD, layer, 1, 2.0,
                symbolLayerName: symbolLayer, symbolBlockName: "SYMBOL_A", symbolLabel: "SHARED",
                symbolRotation: Math.PI / 2.0);
            CreateXrefLineDwg(pathE, layer, 1, 4.0,
                symbolLayerName: symbolLayer, symbolBlockName: "SYMBOL_A", symbolLabel: "SHARED",
                symbolScale: 0.5);
            CreateXrefLineDwg(pathF, layer, 1, 1.0,
                symbolLayerName: symbolLayer, symbolBlockName: "SYMBOL_A", symbolLabel: "SHARED",
                symbolMirrorX: true);
            AttachAndInsert(db, pathA, "SYMBOLA");
            AttachAndInsert(db, pathB, "SYMBOLB");
            AttachAndInsert(db, pathC, "SYMBOLC");
            AttachAndInsert(db, pathD, "SYMBOLD");
            AttachAndInsert(db, pathE, "SYMBOLE");
            AttachAndInsert(db, pathF, "SYMBOLF");

            var settings = new LegendSettings();
            settings.IncludeXrefLayers = true;
            settings.IncludeQuantities = true;
            List<LegendEntry> rows;
            bool symbolGroupingOk, exportOk, infoOk;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog());
                rows = analysis.Entries.Where(entry => entry.SymbolLayer is not null).ToList();
                foreach (var row in rows)
                {
                    var sources = string.Join(",", row.SourceLayers.Select(source => source.SourceIdentity)
                        .Distinct(System.StringComparer.OrdinalIgnoreCase).OrderBy(source => source, System.StringComparer.Ordinal));
                    ed.WriteMessage($"\nSYMBOL row: length={row.Metric.Length:0.###} sources={sources}");
                }
                var shared = rows.SingleOrDefault(entry => entry.SourceLayers.Any(source => source.SourceIdentity == "SYMBOLA"));
                var different = rows.SingleOrDefault(entry => entry.SourceLayers.Any(source => source.SourceIdentity == "SYMBOLC"));
                var rotated = rows.SingleOrDefault(entry => entry.SourceLayers.Any(source => source.SourceIdentity == "SYMBOLD"));
                var scaled = rows.SingleOrDefault(entry => entry.SourceLayers.Any(source => source.SourceIdentity == "SYMBOLE"));
                var mirrored = rows.SingleOrDefault(entry => entry.SourceLayers.Any(source => source.SourceIdentity == "SYMBOLF"));
                var distinctIdentities = rows.Select(entry => entry.RenderIdentity)
                    .Distinct(StringComparer.Ordinal).Count();
                symbolGroupingOk = rows.Count == 5
                    && shared is not null && different is not null && rotated is not null
                    && scaled is not null && mirrored is not null
                    && rows.Select(entry => entry.Description).Distinct(StringComparer.Ordinal).Count() == 1
                    && distinctIdentities == 5
                    && shared.SymbolBlockName?.EndsWith("SYMBOL_A", System.StringComparison.OrdinalIgnoreCase) == true
                    && different.SymbolBlockName?.EndsWith("SYMBOL_A", System.StringComparison.OrdinalIgnoreCase) == true
                    && shared.Description == different.Description
                    && shared.SourceLayers.Select(source => source.SourceIdentity)
                        .Distinct(System.StringComparer.OrdinalIgnoreCase).OrderBy(source => source, System.StringComparer.Ordinal)
                        .SequenceEqual(new[] { "SYMBOLA", "SYMBOLB" })
                    && different.SourceLayers.Select(source => source.SourceIdentity)
                        .Distinct(System.StringComparer.OrdinalIgnoreCase).SequenceEqual(new[] { "SYMBOLC" })
                    && rotated.SourceLayers.Select(source => source.SourceIdentity)
                        .Distinct(System.StringComparer.OrdinalIgnoreCase).SequenceEqual(new[] { "SYMBOLD" })
                    && scaled.SourceLayers.Select(source => source.SourceIdentity)
                        .Distinct(System.StringComparer.OrdinalIgnoreCase).SequenceEqual(new[] { "SYMBOLE" })
                    && mirrored.SourceLayers.Select(source => source.SourceIdentity)
                        .Distinct(System.StringComparer.OrdinalIgnoreCase).SequenceEqual(new[] { "SYMBOLF" });
                exportOk = ExportedCounts(rows).SequenceEqual(new[] { 1, 1, 1, 1, 2 })
                    && ExportedLengths(analysis.Entries).SequenceEqual(new[] { 0.0, 0.0, 0.0, 0.0, 0.0, 22.0 })
                    && rows.All(entry => entry.GeometryLayer is null);
                infoOk = InfoRowCountMatches(analysis, settings);
                tr.Commit();
            }

            int built = BuildPlaceXrefLegend(db, settings, out string error, out string groupName, out ObjectId blockId);
            bool ownershipOk = false, primitivesOk = false, textOk = false, transformsOk = false;
            if (error == "geen")
            {
                using var tr = db.TransactionManager.StartTransaction();
                var ownership = AssertLegendHostOwnership(db, tr, groupName, blockId);
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                int circles = block.Cast<ObjectId>()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead))
                    .OfType<Circle>()
                    .Count();
                var markerLines = block.Cast<ObjectId>()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead))
                    .OfType<Line>()
                    .Where(line => line.Layer.StartsWith(symbolLayer, System.StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var texts = ReadLegendBlockTexts(tr, blockId);
                var symbolTexts = block.Cast<ObjectId>()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead))
                    .OfType<MText>()
                    .Where(text => text.Contents.Contains("SHARED", System.StringComparison.Ordinal))
                    .Select(text => text.Rotation)
                    .ToList();
                ownershipOk = ownership.Entities > 0 && ownership.DbTexts == 0;
                primitivesOk = circles == 5 && markerLines.Count == 5;
                textOk = texts.Any(text => text.Contains("SHARED", System.StringComparison.Ordinal))
                    && texts.Any(text => text.Contains("DIFFERENT", System.StringComparison.Ordinal));
                var markerAngles = markerLines.Select(line =>
                {
                    var vector = line.EndPoint - line.StartPoint;
                    double angle = Math.Atan2(vector.Y, vector.X);
                    return angle < 0 ? angle + 2 * Math.PI : angle;
                }).ToList();
                bool hasNormal = markerAngles.Any(angle => Math.Abs(angle - Math.Atan2(1.0, 2.0)) < 0.05);
                bool hasRotated = markerAngles.Any(angle => Math.Abs(angle - (Math.Atan2(1.0, 2.0) + Math.PI / 2.0)) < 0.05);
                bool hasMirrored = markerAngles.Any(angle => Math.Abs(angle - (Math.PI - Math.Atan2(1.0, 2.0))) < 0.05);
                bool scaledSmaller = block.Cast<ObjectId>()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead))
                    .OfType<Circle>()
                    .Select(circle => circle.Radius)
                    .Distinct()
                    .Count() > 1;
                transformsOk = symbolTexts.All(angle => Math.Abs(angle - Math.PI / 2.0) > 0.05)
                    && hasNormal && !hasRotated && hasMirrored && scaledSmaller;
                tr.Commit();
            }

            bool totalOk = symbolGroupingOk && exportOk && infoOk && built == 6
                && error == "geen" && ownershipOk && primitivesOk && textOk && transformsOk;
            ed.WriteMessage($"\nSYMBOL: gelijke symbolen over blocknamen 1+1=2 st; andere inhoud/rotatie/schaal/mirror splitst={symbolGroupingOk}");
            ed.WriteMessage($"\nSYMBOL: export/info behouden vijf symboolregels en een losse lijnregel={exportOk}/{infoOk}");
            ed.WriteMessage($"\nSYMBOL: legenda gebouwd={built} geometrie={primitivesOk} bronlabels={textOk} rotatie/schaal/mirror={transformsOk} host-owned/MText-only={ownershipOk}; fout={error}");
            ed.WriteMessage($"\nSYMBOL totaal: {(totalOk ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefSymbolTest");
    }

    [CommandMethod("NLCSLEGENDAXREFHATCHTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefHatchTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database;
        var ed = doc.Editor;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        const string layer = "N-WE-VH-VERHARDING_ASFALT_ZWART-A";
        DiagnosticRun.Execute(() =>
        {
            var fixtures = new[]
            {
                (Name: "HATCHA", File: "hatch_a.dwg", Pattern: "ANSI31", Scale: 1.25, Angle: 0.25),
                (Name: "HATCHB", File: "hatch_b.dwg", Pattern: "ANSI31", Scale: 1.25, Angle: 0.25),
                (Name: "HATCHC", File: "hatch_c.dwg", Pattern: "ANSI31", Scale: 2.0, Angle: 0.25),
                (Name: "HATCHD", File: "hatch_d.dwg", Pattern: "ANSI31", Scale: 1.25, Angle: 0.75),
                (Name: "HATCHE", File: "hatch_e.dwg", Pattern: "ANSI32", Scale: 1.25, Angle: 0.25)
            };
            foreach (var fixture in fixtures)
            {
                string path = Path.Join(dir, fixture.File);
                CreateXrefHatchDwg(path, layer, 3, fixture.Pattern, fixture.Scale, fixture.Angle);
                AttachAndInsert(db, path, fixture.Name);
            }

            var settings = new LegendSettings();
            settings.IncludeXrefLayers = true;
            settings.IncludeQuantities = true;
            settings.HatchScaleFactor = 1.0;
            List<LegendEntry> rows;
            bool groupsOk, exportOk, infoOk;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var analysis = DrawingAnalyzer.Analyze(db, tr, settings, catalog: LoadGlobalCatalog());
                rows = analysis.Entries.Where(entry => entry.HatchLayer is not null).ToList();
                var shared = rows.SingleOrDefault(entry =>
                    entry.SourceLayers.Select(source => source.SourceIdentity)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase)
                        .SetEquals(new[] { "HATCHA", "HATCHB" }));
                string[] expectedSources = { "HATCHC", "HATCHD", "HATCHE" };
                var separate = expectedSources.Select(source => rows.SingleOrDefault(entry =>
                    entry.SourceLayers.Any(layerSource => layerSource.SourceIdentity.Equals(
                        source, StringComparison.OrdinalIgnoreCase)))).ToArray();

                bool SharedSampleMatches() =>
                    shared?.HatchLayer is { } key
                    && analysis.HatchSamples.TryGetValue(key, out var sample)
                    && sample.PatternName.Equals("ANSI31", StringComparison.OrdinalIgnoreCase)
                    && Math.Abs(sample.PatternScale - 1.25) < 1e-9
                    && Math.Abs(sample.PatternAngle - 0.25) < 1e-9;
                bool SeparateSamplesMatch()
                {
                    if (separate.Any(entry => entry?.HatchLayer is null))
                        return false;
                    var samples = separate
                        .Select(entry => analysis.HatchSamples[entry!.HatchLayer!])
                        .ToArray();
                    return samples[0].PatternName.Equals("ANSI31", StringComparison.OrdinalIgnoreCase)
                        && Math.Abs(samples[0].PatternScale - 2.0) < 1e-9
                        && Math.Abs(samples[0].PatternAngle - 0.25) < 1e-9
                        && samples[1].PatternName.Equals("ANSI31", StringComparison.OrdinalIgnoreCase)
                        && Math.Abs(samples[1].PatternScale - 1.25) < 1e-9
                        && Math.Abs(samples[1].PatternAngle - 0.75) < 1e-9
                        && samples[2].PatternName.Equals("ANSI32", StringComparison.OrdinalIgnoreCase)
                        && Math.Abs(samples[2].PatternScale - 1.25) < 1e-9
                        && Math.Abs(samples[2].PatternAngle - 0.25) < 1e-9;
                }

                groupsOk = rows.Count == 4 && shared is not null && shared.Metric.Count == 2 && Math.Abs(shared.Metric.Area - 200) < 1e-8
                    && separate.All(entry => entry is not null && entry.Metric.Count == 1 && Math.Abs(entry.Metric.Area - 100) < 1e-8)
                    && rows.Select(entry => entry.RenderIdentity).Distinct(StringComparer.Ordinal).Count() == 4
                    && SharedSampleMatches() && SeparateSamplesMatch();
                exportOk = ExportedCounts(rows).SequenceEqual(new[] { 1, 1, 1, 2 });
                infoOk = InfoRowCountMatches(analysis, settings);
                tr.Commit();
            }

            int built = BuildPlaceXrefLegend(db, settings, out string error, out string groupName, out ObjectId blockId);
            bool ownershipOk = false, renderedPatternsOk = false, renderedColorsOk = false;
            if (error == "geen")
            {
                using var tr = db.TransactionManager.StartTransaction();
                var ownership = AssertLegendHostOwnership(db, tr, groupName, blockId);
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                var hatches = block.Cast<ObjectId>()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead))
                    .OfType<Hatch>()
                    .Where(hatch => hatch.PatternName.StartsWith("ANSI", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var actual = hatches.Select(hatch =>
                    $"{hatch.PatternName.ToUpperInvariant()}|{Math.Round(hatch.PatternScale, 6)}|{Math.Round(hatch.PatternAngle, 6)}")
                    .OrderBy(signature => signature, StringComparer.Ordinal)
                    .ToArray();
                var expected = new[]
                {
                    "ANSI31|1.25|0.25",
                    "ANSI31|1.25|0.75",
                    "ANSI31|2|0.25",
                    "ANSI32|1.25|0.25"
                }.OrderBy(signature => signature, StringComparer.Ordinal).ToArray();
                renderedPatternsOk = actual.SequenceEqual(expected);
                var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                renderedColorsOk = hatches.Count == 4 && hatches.All(hatch =>
                    layers.Has(hatch.Layer)
                    && tr.GetObject(layers[hatch.Layer], OpenMode.ForRead) is LayerTableRecord layerRecord
                    && layerRecord.Color.ColorIndex == 3);
                ownershipOk = ownership.Entities > 0 && ownership.Hatches >= hatches.Count
                    && ownership.DbTexts == 0;
                tr.Commit();
            }

            bool totalOk = groupsOk && exportOk && infoOk && built == 4 && error == "geen"
                && ownershipOk && renderedPatternsOk && renderedColorsOk;
            ed.WriteMessage($"\nHATCH: zelfde patroon/hoek/schaal 1 regel, verschil in patroon/hoek/schaal 4 regels={groupsOk}");
            ed.WriteMessage("\nHATCH oppervlakken: " + string.Join("/", rows.Select(e => e.Metric.Area)));
            ed.WriteMessage($"\nHATCH: aantallen/export/info behouden {string.Join("/", ExportedCounts(rows))}={exportOk}/{infoOk}");
            ed.WriteMessage($"\nHATCH: gebouwd={built} werkelijke ANSI-patterns/hoeken/schalen={renderedPatternsOk} groen={renderedColorsOk} host-owned/MText-only={ownershipOk}; fout={error}");
            ed.WriteMessage($"\nHATCH totaal: {(totalOk ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefHatchTest");
    }

    [CommandMethod("NLCSLEGENDAXREFSAMPLECONFLICTTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefSampleConflictTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database;
        var ed = doc.Editor;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        const string hatchLayer = "N-WE-VH-VERHARDING_ASFALT_ZWART-A";
        const string symbolLayer = "N-WE-VH-OPENVERHARDING_BETONSTRAATSTEEN-S";
        DiagnosticRun.Execute(() =>
        {
            string hatchPath = Path.Join(dir, "sample_hatch_conflict.dwg");
            string symbolPath = Path.Join(dir, "sample_symbol_conflict.dwg");
            CreateConflictingHatchDwg(hatchPath, hatchLayer);
            CreateConflictingSymbolDwg(symbolPath, symbolLayer);
            ObjectId hatchReference = AttachAndInsert(db, hatchPath, "HATCHCONFLICT");
            AttachAndInsert(db, symbolPath, "SYMBOLCONFLICT");
            var settings = new LegendSettings();
            settings.IncludeXrefLayers = true;

            settings.ExplodeOnPlace = false;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                ((BlockReference)tr.GetObject(hatchReference, OpenMode.ForWrite)).ScaleFactors = new Scale3d(2);
                tr.Commit();
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var analysis = DrawingAnalyzer.Analyze(db, tr, settings);
                var hatches = analysis.Entries.Where(e => e.HatchLayer is not null).ToList();
                var symbols = analysis.Entries.Where(e => e.SymbolLayer is not null).ToList();
                bool hatchOk = hatches.Count == 2 && hatches.All(e => Math.Abs(e.Metric.Area - 100) < 1e-8 && e.Metric.Count == 1)
                    && hatches.Select(e => analysis.HatchSamples[e.HatchLayer!].PatternName).OrderBy(x => x)
                        .SequenceEqual(new[] { "ANSI31", "SOLID" });
                bool symbolOk = symbols.Count == 2 && symbols.All(e => e.Metric.Count == 1);
                if (!hatchOk || !symbolOk) throw new InvalidOperationException("Patroon-/symboolvarianten of hoeveelheden onjuist: " + string.Join("; ", analysis.Entries.Select(e => e.PrimaryLayer + " count=" + e.Metric.Count + " area=" + e.Metric.Area)));
                tr.Commit();
            }
            int built = BuildPlaceXrefLegend(db, settings, out var error, out var group, out var blockId);
            if (built != 4 || error != "geen") throw new InvalidOperationException($"Verwacht 4 regels, gevonden {built}; {error}");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                AssertLegendHostOwnership(db, tr, group, blockId);
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                var entities = block.Cast<ObjectId>().Select(id => tr.GetObject(id, OpenMode.ForRead)).OfType<Entity>().ToList();
                var circles = entities.OfType<Circle>().OrderBy(c => c.Radius).ToList();
                if (circles.Count != 2 || Math.Abs(circles[1].Radius / circles[0].Radius - 2) > 1e-8)
                    throw new InvalidOperationException("Symboolafmetingen verloren.");
                var patterns = entities.OfType<Hatch>().Where(h => h.Layer.StartsWith(hatchLayer, StringComparison.Ordinal)).Select(h => h.PatternName).OrderBy(x => x);
                if (!patterns.SequenceEqual(new[] { "ANSI31", "SOLID" })) throw new InvalidOperationException("Patroonswatches onjuist.");
                tr.Commit();
            }
            ed.WriteMessage("\nSAMPLECONFLICT 2 patronen elk 100 m2; 2 symbolen elk 1; echte swatches -> OK");
            ed.WriteMessage("\nSAMPLECONFLICT totaal: OK");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefSampleConflictTest");
    }
}
