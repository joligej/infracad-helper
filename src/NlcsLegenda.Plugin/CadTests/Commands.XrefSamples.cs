using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;
using AcColor = Autodesk.AutoCAD.Colors;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    private static Database CreateXrefLineDatabase(string path, string layerName, short colorIndex, double lengthM,
        out ObjectId sourceLineId, LineWeight lineWeight = LineWeight.ByLineWeightDefault,
        string? symbolLayerName = null, string? symbolBlockName = null, string? symbolLabel = null,
        double symbolScale = 1.0, double symbolRotation = 0.0, bool symbolMirrorX = false)
    {
        var xdb = new Database(true, true);
        try
        {
            using (var tr = xdb.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(xdb.LayerTableId, OpenMode.ForWrite);
                var r = new LayerTableRecord { Name = layerName, Color = AcColor.Color.FromColorIndex(AcColor.ColorMethod.ByAci, colorIndex), LineWeight = lineWeight };
                var lid = lt.Add(r); tr.AddNewlyCreatedDBObject(r, true);
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(xdb), OpenMode.ForWrite);
                using var line = new Line(new Point3d(0, 0, 0), new Point3d(lengthM, 0, 0)) { LayerId = lid };
                sourceLineId = ms.AppendEntity(line); tr.AddNewlyCreatedDBObject(line, true);
                if (symbolLayerName is not null || symbolBlockName is not null)
                {
                    if (string.IsNullOrWhiteSpace(symbolLayerName) || string.IsNullOrWhiteSpace(symbolBlockName))
                        throw new ArgumentException("Een symboolfixture vereist zowel een laagnaam als een bloknaam.");
                    var symbolLayer = new LayerTableRecord
                    {
                        Name = symbolLayerName,
                        Color = AcColor.Color.FromColorIndex(AcColor.ColorMethod.ByAci, colorIndex)
                    };
                    var symbolLayerId = lt.Add(symbolLayer);
                    tr.AddNewlyCreatedDBObject(symbolLayer, true);
                    var blocks = (BlockTable)tr.GetObject(xdb.BlockTableId, OpenMode.ForWrite);
                    var symbol = new BlockTableRecord { Name = symbolBlockName };
                    var symbolId = blocks.Add(symbol);
                    tr.AddNewlyCreatedDBObject(symbol, true);
                    var zeroLayer = lt["0"];
                    using var circle = new Circle(Point3d.Origin, Vector3d.ZAxis, 2.0) { LayerId = zeroLayer };
                    symbol.AppendEntity(circle); tr.AddNewlyCreatedDBObject(circle, true);
                    using var marker = new Line(new Point3d(0, 0, 0), new Point3d(2, 1, 0)) { LayerId = zeroLayer };
                    symbol.AppendEntity(marker); tr.AddNewlyCreatedDBObject(marker, true);
                    using var label = new DBText
                    {
                        Position = new Point3d(-1.0, -3.0, 0),
                        Height = 1.0,
                        TextString = symbolLabel ?? "XREF-PLACEMENT-SYMBOL",
                        LayerId = zeroLayer
                    };
                    label.SetDatabaseDefaults(xdb);
                    symbol.AppendEntity(label); tr.AddNewlyCreatedDBObject(label, true);
                    using var symbolReference = new BlockReference(new Point3d(20, 0, 0), symbolId)
                    {
                        LayerId = symbolLayerId,
                        ScaleFactors = new Scale3d(symbolMirrorX ? -symbolScale : symbolScale, symbolScale, symbolScale),
                        Rotation = symbolRotation
                    };
                    ms.AppendEntity(symbolReference); tr.AddNewlyCreatedDBObject(symbolReference, true);
                }
                tr.Commit();
            }
            xdb.SaveAs(path, DwgVersion.Current);
            return xdb;
        }
        catch
        {
            xdb.Dispose();
            throw;
        }
    }

    private static void CreateXrefLineDwg(string path, string layerName, short colorIndex, double lengthM,
        LineWeight lineWeight = LineWeight.ByLineWeightDefault,
        string? symbolLayerName = null, string? symbolBlockName = null, string? symbolLabel = null,
        double symbolScale = 1.0, double symbolRotation = 0.0, bool symbolMirrorX = false)
    {
        using var xdb = CreateXrefLineDatabase(
            path, layerName, colorIndex, lengthM, out _, lineWeight, symbolLayerName, symbolBlockName, symbolLabel,
            symbolScale, symbolRotation, symbolMirrorX);
    }

    private static void CreateXrefHatchDwg(
        string path, string layerName, short colorIndex, string patternName, double patternScale, double patternAngle)
    {
        var previousWorkingDatabase = HostApplicationServices.WorkingDatabase;
        using var xdb = new Database(true, true);
        HostApplicationServices.WorkingDatabase = xdb;
        try
        {
            using (var tr = xdb.TransactionManager.StartTransaction())
            {
                var layers = (LayerTable)tr.GetObject(xdb.LayerTableId, OpenMode.ForWrite);
                var layer = new LayerTableRecord
                {
                    Name = layerName,
                    Color = AcColor.Color.FromColorIndex(AcColor.ColorMethod.ByAci, colorIndex)
                };
                var layerId = layers.Add(layer);
                tr.AddNewlyCreatedDBObject(layer, true);

                var modelSpace = (BlockTableRecord)tr.GetObject(
                    SymbolUtilityServices.GetBlockModelSpaceId(xdb), OpenMode.ForWrite);
                using var boundary = new Polyline { LayerId = layerId };
                boundary.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);
                boundary.AddVertexAt(1, new Point2d(10, 0), 0, 0, 0);
                boundary.AddVertexAt(2, new Point2d(10, 10), 0, 0, 0);
                boundary.AddVertexAt(3, new Point2d(0, 10), 0, 0, 0);
                boundary.Closed = true;
                var boundaryId = modelSpace.AppendEntity(boundary);
                tr.AddNewlyCreatedDBObject(boundary, true);

                using var hatch = new Hatch();
                hatch.SetDatabaseDefaults();
                hatch.LayerId = layerId;
                hatch.Associative = false;
                modelSpace.AppendEntity(hatch);
                tr.AddNewlyCreatedDBObject(hatch, true);
                hatch.SetHatchPattern(HatchPatternType.PreDefined, patternName);
                hatch.PatternScale = patternScale;
                hatch.PatternAngle = patternAngle;
                using var loop = new ObjectIdCollection { boundaryId };
                hatch.AppendLoop(HatchLoopTypes.External, loop);
                hatch.EvaluateHatch(true);
                tr.Commit();
            }
            xdb.SaveAs(path, DwgVersion.Current);
        }
        finally
        {
            HostApplicationServices.WorkingDatabase = previousWorkingDatabase;
        }
    }

    private static void CreateConflictingHatchDwg(string path, string layerName)
    {
        var previousWorkingDatabase = HostApplicationServices.WorkingDatabase;
        using var xdb = new Database(true, true);
        HostApplicationServices.WorkingDatabase = xdb;
        try
        {
            using (var tr = xdb.TransactionManager.StartTransaction())
            {
                var layers = (LayerTable)tr.GetObject(xdb.LayerTableId, OpenMode.ForWrite);
                var layer = new LayerTableRecord
                {
                    Name = layerName,
                    Color = AcColor.Color.FromColorIndex(AcColor.ColorMethod.ByAci, 3)
                };
                var layerId = layers.Add(layer);
                tr.AddNewlyCreatedDBObject(layer, true);
                var modelSpace = (BlockTableRecord)tr.GetObject(
                    SymbolUtilityServices.GetBlockModelSpaceId(xdb), OpenMode.ForWrite);
                string[] patterns = { "SOLID", "ANSI31" };
                for (int i = 0; i < patterns.Length; i++)
                {
                    double x = i * 10.0;
                    using var boundary = new Polyline();
                    boundary.AddVertexAt(0, new Point2d(x, 0), 0, 0, 0);
                    boundary.AddVertexAt(1, new Point2d(x + 5, 0), 0, 0, 0);
                    boundary.AddVertexAt(2, new Point2d(x + 5, 5), 0, 0, 0);
                    boundary.AddVertexAt(3, new Point2d(x, 5), 0, 0, 0);
                    boundary.Closed = true;
                    boundary.LayerId = layerId;
                    var boundaryId = modelSpace.AppendEntity(boundary);
                    tr.AddNewlyCreatedDBObject(boundary, true);

                    using var hatch = new Hatch { LayerId = layerId, Associative = false };
                    modelSpace.AppendEntity(hatch);
                    tr.AddNewlyCreatedDBObject(hatch, true);
                    hatch.SetHatchPattern(HatchPatternType.PreDefined, patterns[i]);
                    hatch.PatternScale = 1.0;
                    using var loop = new ObjectIdCollection { boundaryId };
                    hatch.AppendLoop(HatchLoopTypes.Default, loop);
                    hatch.EvaluateHatch(true);
                }
                tr.Commit();
            }
            xdb.SaveAs(path, DwgVersion.Current);
        }
        finally
        {
            HostApplicationServices.WorkingDatabase = previousWorkingDatabase;
        }
    }

    private static void CreateConflictingSymbolDwg(string path, string layerName)
    {
        var previousWorkingDatabase = HostApplicationServices.WorkingDatabase;
        using var xdb = new Database(true, true);
        HostApplicationServices.WorkingDatabase = xdb;
        try
        {
            using (var tr = xdb.TransactionManager.StartTransaction())
            {
                var layers = (LayerTable)tr.GetObject(xdb.LayerTableId, OpenMode.ForWrite);
                var layer = new LayerTableRecord
                {
                    Name = layerName,
                    Color = AcColor.Color.FromColorIndex(AcColor.ColorMethod.ByAci, 3)
                };
                var layerId = layers.Add(layer);
                tr.AddNewlyCreatedDBObject(layer, true);
                var blocks = (BlockTable)tr.GetObject(xdb.BlockTableId, OpenMode.ForWrite);
                var modelSpace = (BlockTableRecord)tr.GetObject(
                    SymbolUtilityServices.GetBlockModelSpaceId(xdb), OpenMode.ForWrite);
                string[] names = { "SYMBOL_RENDER_A", "SYMBOL_RENDER_B" };
                for (int i = 0; i < names.Length; i++)
                {
                    var definition = new BlockTableRecord { Name = names[i] };
                    var definitionId = blocks.Add(definition);
                    tr.AddNewlyCreatedDBObject(definition, true);
                    using var circle = new Circle(Point3d.Origin, Vector3d.ZAxis, 1.0 + i);
                    definition.AppendEntity(circle);
                    tr.AddNewlyCreatedDBObject(circle, true);
                    using var reference = new BlockReference(new Point3d(i * 5.0, 0, 0), definitionId)
                    {
                        LayerId = layerId
                    };
                    modelSpace.AppendEntity(reference);
                    tr.AddNewlyCreatedDBObject(reference, true);
                }
                tr.Commit();
            }
            xdb.SaveAs(path, DwgVersion.Current);
        }
        finally
        {
            HostApplicationServices.WorkingDatabase = previousWorkingDatabase;
        }
    }

    private static void AddHostLine(Database db, string layerName, short colorIndex, double lengthM)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
        ObjectId layerId;
        if (layers.Has(layerName))
            layerId = layers[layerName];
        else
        {
            var layer = new LayerTableRecord
            {
                Name = layerName,
                Color = AcColor.Color.FromColorIndex(AcColor.ColorMethod.ByAci, colorIndex)
            };
            layerId = layers.Add(layer);
            tr.AddNewlyCreatedDBObject(layer, true);
        }
        var modelSpace = (BlockTableRecord)tr.GetObject(
            SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
        using var line = new Line(new Point3d(0, 0, 0), new Point3d(lengthM, 0, 0)) { LayerId = layerId };
        modelSpace.AppendEntity(line);
        tr.AddNewlyCreatedDBObject(line, true);
        tr.Commit();
    }

    private static AnalysisResult AnalyzeHostAndXref(string xrefPath, short hostColor, double hostLength, string xrefName)
    {
        var previousWorkingDatabase = HostApplicationServices.WorkingDatabase;
        using var hostDb = new Database(true, true);
        HostApplicationServices.WorkingDatabase = hostDb;
        try
        {
            AddHostLine(hostDb, "N-WE-VH-WEG-G", hostColor, hostLength);
            AttachAndInsert(hostDb, xrefPath, xrefName);
            var settings = new LegendSettings();
            settings.IncludeXrefLayers = true;
            settings.IncludeQuantities = true;
            using var tr = hostDb.TransactionManager.StartTransaction();
            var result = DrawingAnalyzer.Analyze(hostDb, tr, settings, catalog: LoadGlobalCatalog());
            tr.Commit();
            return result;
        }
        finally
        {
            HostApplicationServices.WorkingDatabase = previousWorkingDatabase;
        }
    }

    private static string EntryAci(AnalysisResult a, LegendEntry e) =>
        e.GeometryLayer is { } g && a.LayerStyles.TryGetValue(g, out var s) ? s.Color.ColorIndex.ToString() : "?";

    private static double[] ExportedLengths(IEnumerable<LegendEntry> entries)
    {
        using var json = System.Text.Json.JsonDocument.Parse(LegendExport.ToJson(entries));
        return json.RootElement.EnumerateArray()
            .Select(row => row.GetProperty("lengteM").GetDouble())
            .OrderBy(length => length)
            .ToArray();
    }

    private static int[] ExportedCounts(IEnumerable<LegendEntry> entries)
    {
        using var json = System.Text.Json.JsonDocument.Parse(LegendExport.ToJson(entries));
        return json.RootElement.EnumerateArray()
            .Select(row => row.GetProperty("aantal").GetInt32())
            .OrderBy(count => count)
            .ToArray();
    }

    private static bool InfoRowCountMatches(AnalysisResult analysis, LegendSettings settings) =>
        BuildInfoReport(analysis, settings, "acceptance")
            .Contains($"Overzicht: {analysis.Entries.Count} regel(s)", System.StringComparison.Ordinal);
}
