using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcAp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    private static bool PlacementSymbols(AnalysisResult analysis)
    {
        var symbols = analysis.Entries.Where(e => e.SymbolLayer is not null).ToList();
        return symbols.Count == 2 && symbols.Any(e => e.SourceLayers.Select(s => s.SourceIdentity)
            .ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(new[] { "PLACEMENTA", "PLACEMENTB" }))
            && symbols.Any(e => e.SourceLayers.All(s => s.SourceIdentity == "PLACEMENTC") && e.SourceLayers.Any());
    }

    [CommandMethod("NLCSLEGENDAXREFPLACEMENTTEST", CommandFlags.Modal)]
    public void NlcsLegendaXrefPlacementTest()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var activeDb = doc.Database;
        var db = activeDb;
        var ed = doc.Editor;
        const string layer = "N-WE-VH-WEG-G";
        const string symbolLayer = "N-WE-VH-WEG-S";
        const string symbolBlock = "PLACEMENT_SYMBOL";
        const string rollbackMarker = "NLCSLEGENDAXREFPLACEMENTTEST_ROLLBACK";
        string dir = Path.GetDirectoryName(activeDb.Filename) ?? Path.GetTempPath();
        string hostPath = Path.Join(dir, "placement_host.dwg");
        var previousWorkingDatabase = HostApplicationServices.WorkingDatabase;

        var settings = new LegendSettings();
        settings.IncludeXrefLayers = true;
        settings.IncludeQuantities = true;
        settings.IncludeText = true;
        settings.IncludeGroupHeaders = true;
        settings.TextHeightMm = 3.0;
        settings.HeaderTextHeightMm = 4.0;
        settings.TitleTextHeightMm = 6.0;
        settings.ExplodeOnPlace = false;
        settings.IncludeTitle = true;
        settings.Title = "XREF-PLACEMENT-ACCEPTANCE";
        settings.UnitLength = "m";
        settings.QuantityDecimals = 0;

        if (!PromptOptions(ed, settings, out var selection, out _))
        {
            ed.WriteMessage("\nPLACEMENT prompt: geannuleerd.");
            return;
        }
        bool enterDefault = selection is null;

        HostApplicationServices.WorkingDatabase = db;
        try
        {
            DiagnosticRun.Execute(() =>
            {
                string a = Path.Join(dir, "placement_a.dwg");
                string b = Path.Join(dir, "placement_b.dwg");
                string c = Path.Join(dir, "placement_c.dwg");
                using var sourceDb = CreateXrefLineDatabase(
                    a, layer, 1, 5.0, out var sourceLineId,
                    symbolLayerName: symbolLayer, symbolBlockName: symbolBlock);
                CreateXrefLineDwg(b, layer, 1, 7.0, symbolLayerName: symbolLayer, symbolBlockName: symbolBlock);
                CreateXrefLineDwg(c, layer, 3, 3.0, symbolLayerName: symbolLayer, symbolBlockName: symbolBlock);
                AttachAndInsert(db, a, "PLACEMENTA");
                AttachAndInsert(db, b, "PLACEMENTB");
                AttachAndInsert(db, c, "PLACEMENTC");

                bool sourceDatabaseOk = sourceLineId.Database == sourceDb && sourceDb != db;
                string error = "geen";
                string redLayer = string.Empty, greenLayer = string.Empty, groupName = string.Empty;
                int analysisRows = 0, renderedRows = 0;
                double redLength = 0, greenLength = 0;
                bool provenanceOk = false, actualTextOk = false, customHeightsOk = false, symbolOk = false;
                (int Members, int Entities, int Hatches, int MTexts, int DbTexts) ownership = default;
                (int Members, int Entities, int Hatches, int MTexts, int DbTexts) explodedOwnership = default;
                (int dbText, int mText) explodedText = default;
                bool explodedPlacementOk = false;
                string explodedError = "geen";

                try
                {
                    using var tr = db.TransactionManager.StartTransaction();
                    var registry = LegendStore.Load(db, tr);
                    var excluded = LegendManagement.CollectManagedIds(db, tr, registry);
                    var analysis = DrawingAnalyzer.Analyze(db, tr, settings, selection, LoadGlobalCatalog(), excluded);
                    var rows = analysis.Entries.Where(entry => entry.GeometryLayer is not null).ToList();
                    analysisRows = analysis.Entries.Count;
                    if (rows.Count != 2 || !PlacementSymbols(analysis)) throw new InvalidOperationException("Twee lijnen en twee symbolen verwacht.");
                    var red = rows.SingleOrDefault(entry => EntryAci(analysis, entry) == "1");
                    var green = rows.SingleOrDefault(entry => EntryAci(analysis, entry) == "3");
                    if (red is null || green is null)
                        throw new InvalidOperationException("Verwachte rode en groene render-partitie ontbreekt.");

                    redLength = red.Metric.Length;
                    greenLength = green.Metric.Length;
                    redLayer = red.GeometryLayer!;
                    greenLayer = green.GeometryLayer!;
                    var redSources = red.SourceLayers.Select(source => source.SourceIdentity)
                        .ToHashSet(System.StringComparer.OrdinalIgnoreCase);
                    var greenSources = green.SourceLayers.Select(source => source.SourceIdentity)
                        .ToHashSet(System.StringComparer.OrdinalIgnoreCase);
                    provenanceOk = redSources.SetEquals(new[] { "PLACEMENTA", "PLACEMENTB" })
                        && greenSources.SetEquals(new[] { "PLACEMENTC" })
                        && red.RenderIdentity != green.RenderIdentity;

                    var blockId = LegendBuilder.BuildBlock(db, tr, analysis, settings, out renderedRows, out var issues);
                    if (issues.Count > 0)
                        throw new InvalidOperationException("Tekenfouten in legenda: "
                            + string.Join("; ", issues.Select(issue =>
                                $"{issue.Entry} [{issue.SourceLayer}; {issue.Kind}]: {issue.Reason}")));
                    var modelSpace = (BlockTableRecord)tr.GetObject(
                        SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    using var preview = new BlockReference(Point3d.Origin, blockId);
                    modelSpace.AppendEntity(preview);
                    tr.AddNewlyCreatedDBObject(preview, true);
                    var placementPoint = new Point3d(200, 0, 0);
                    if (!HostEnvironment.IsCoreConsole)
                    {
                        var pointPrompt = ed.GetPoint("\nPlaats de xref-legenda (acceptance):");
                        if (pointPrompt.Status != PromptStatus.OK)
                            throw new InvalidOperationException("De plaatsing is geannuleerd.");
                        placementPoint = pointPrompt.Value;
                    }
                    var definition = PlaceLegendAtPoint(
                        tr, db, registry, settings, selection, blockId, preview, placementPoint);
                    groupName = definition.GroupName;
                    ownership = AssertLegendHostOwnership(db, tr, groupName, blockId);

                    var legendBlock = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                    int symbolPrimitives = 0, symbolTexts = 0;
                    foreach (ObjectId id in legendBlock)
                    {
                        var entity = tr.GetObject(id, OpenMode.ForRead);
                        if (entity is Circle)
                            symbolPrimitives++;
                        else if (entity is MText text
                            && text.Contents.Contains("XREF-PLACEMENT-SYMBOL", System.StringComparison.Ordinal))
                            symbolTexts++;
                    }
                    symbolOk = symbolPrimitives > 0 && symbolTexts > 0;

                    var blockTexts = ReadLegendBlockTexts(tr, blockId);
                    actualTextOk = blockTexts.Any(text => text.Contains("12 m", System.StringComparison.Ordinal))
                        && blockTexts.Any(text => text.Contains("3 m", System.StringComparison.Ordinal));
                    var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                    var mtexts = block.Cast<ObjectId>()
                        .Select(id => tr.GetObject(id, OpenMode.ForRead))
                        .OfType<MText>()
                        .ToList();
                    bool hasBody = mtexts.Any(text => text.Contents.Contains(red.Description, System.StringComparison.OrdinalIgnoreCase)
                        && System.Math.Abs(text.TextHeight - settings.ToModel(3.0)) < 1e-8);
                    bool hasHeader = mtexts.Any(text => text.Contents.Contains(settings.LabelNieuw, System.StringComparison.OrdinalIgnoreCase)
                        && System.Math.Abs(text.TextHeight - settings.ToModel(4.0)) < 1e-8);
                    bool hasTitle = mtexts.Any(text => text.Contents.Contains(settings.Title, System.StringComparison.Ordinal)
                        && System.Math.Abs(text.TextHeight - settings.ToModel(6.0)) < 1e-8);
                    var redSwatch = block.Cast<ObjectId>()
                        .Select(id => tr.GetObject(id, OpenMode.ForRead))
                        .OfType<Polyline>()
                        .Single(polyline => polyline.NumberOfVertices == 2
                            && polyline.Layer.Equals(redLayer, System.StringComparison.OrdinalIgnoreCase));
                    double swatchCenterY = (redSwatch.GetPoint2dAt(0).Y + redSwatch.GetPoint2dAt(1).Y) / 2.0;
                    var bodyText = mtexts
                        .Where(text => text.Contents.Contains(red.Description, System.StringComparison.OrdinalIgnoreCase))
                        .OrderBy(text => System.Math.Abs(text.Location.Y - swatchCenterY))
                        .First();
                    var bodyExtents = bodyText.GeometricExtents;
                    double mmPerModelUnit = 1.0 / settings.ToModel(1.0);
                    double anchorDeviationMm = System.Math.Abs(bodyText.Location.Y
                        - Math.Max(bodyText.TextHeight * (1 - 0.28388973), bodyText.ActualHeight / 2) - swatchCenterY) * mmPerModelUnit;
                    double extentsDeviationMm = System.Math.Abs(
                        (bodyExtents.MinPoint.Y + bodyExtents.MaxPoint.Y) / 2.0 - swatchCenterY) * mmPerModelUnit;
                    bool mtextPositionOk = anchorDeviationMm < 1e-6 && bodyText.Attachment == AttachmentPoint.TopLeft
                        && extentsDeviationMm <= settings.TextHeightMm * 0.22;
                    customHeightsOk = hasBody && hasHeader && hasTitle && mtextPositionOk;
                    tr.Commit();
                    ed.WriteMessage($"\nPLACEMENT MText-verticaal: ankerafwijking={anchorDeviationMm:0.###} mm extentsafwijking={extentsDeviationMm:0.###} mm -> {(mtextPositionOk ? "OK" : "FAIL")}");
                }
                catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
                {
                    error = ex.GetType().Name + ": " + ex.Message;
                    customHeightsOk = false;
                }

                try
                {
                    var explodedSettings = settings.Clone();
                    explodedSettings.ExplodeOnPlace = true;
                    using var tr = db.TransactionManager.StartTransaction();
                    var registry = LegendStore.Load(db, tr);
                    var excluded = LegendManagement.CollectManagedIds(db, tr, registry);
                    var analysis = DrawingAnalyzer.Analyze(db, tr, explodedSettings, selection, LoadGlobalCatalog(), excluded);
                    var blockId = LegendBuilder.BuildBlock(db, tr, analysis, explodedSettings, out int explodedRows, out var issues);
                    if (issues.Count > 0)
                        throw new InvalidOperationException("Tekenfouten in geëxplodeerde legenda: "
                            + string.Join("; ", issues.Select(issue =>
                                $"{issue.Entry} [{issue.SourceLayer}; {issue.Kind}]: {issue.Reason}")));
                    var modelSpace = (BlockTableRecord)tr.GetObject(
                        SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    using var preview = new BlockReference(Point3d.Origin, blockId);
                    modelSpace.AppendEntity(preview);
                    tr.AddNewlyCreatedDBObject(preview, true);
                    var definition = PlaceLegendAtPoint(
                        tr, db, registry, explodedSettings, selection, blockId, preview, new Point3d(400, 0, 0));
                    explodedOwnership = AssertLegendHostOwnership(db, tr, definition.GroupName, blockId);
                    explodedText = CountTextInGroup(db, tr, definition.GroupName);
                    explodedPlacementOk = explodedRows == 4 && PlacementSymbols(analysis)
                        && explodedOwnership.Members > 0 && explodedOwnership.Entities > 0
                        && explodedOwnership.MTexts > 0 && explodedOwnership.DbTexts == 0
                        && explodedText.dbText == 0 && explodedText.mText > 0;
                }
                catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
                {
                    explodedError = ex.GetType().Name + ": " + ex.Message;
                }

                string redAci = string.IsNullOrEmpty(redLayer) ? "geen" : ReadAci(db, redLayer);
                string greenAci = string.IsNullOrEmpty(greenLayer) ? "geen" : ReadAci(db, greenLayer);
                bool rowsOk = analysisRows == 4 && renderedRows == 4
                    && System.Math.Abs(redLength - 12.0) < 0.01
                    && System.Math.Abs(greenLength - 3.0) < 0.01;
                bool ownershipOk = ownership.Members > 0 && ownership.Entities > 0
                    && ownership.MTexts > 0 && ownership.DbTexts == 0;
                bool colorsOk = redAci == "1" && greenAci == "3";
                bool placementOk = error == "geen" && explodedError == "geen" && sourceDatabaseOk && enterDefault
                    && rowsOk && provenanceOk && actualTextOk && customHeightsOk && ownershipOk && colorsOk && symbolOk;

                ed.WriteMessage($"\nPLACEMENT Enter/default: selection={(selection is null ? "null" : selection.Length.ToString())} -> {(enterDefault ? "OK" : "FAIL")}");
                ed.WriteMessage($"\nPLACEMENT bronnen: bron-db-eigen={sourceDatabaseOk} A+B rood={redLength:0.#} m C groen={greenLength:0.#} m -> {(provenanceOk ? "OK" : "FAIL")}");
                ed.WriteMessage($"\nPLACEMENT rijen/hoeveelheden: analyse={analysisRows} gebouwd={renderedRows} rood={redAci}/{redLength:0.#} m groen={greenAci}/{greenLength:0.#} m tekst={actualTextOk} -> {(rowsOk && colorsOk && actualTextOk ? "OK" : "FAIL")}");
                ed.WriteMessage($"\nPLACEMENT ownership: group={ownership.Members} entities={ownership.Entities} hatches={ownership.Hatches} MText={ownership.MTexts} DBText={ownership.DbTexts} -> {(ownershipOk ? "OK" : "FAIL")}");
                ed.WriteMessage($"\nPLACEMENT xref-symbool: primitives/text={symbolOk} -> {(symbolOk ? "OK" : "FAIL")}");
                ed.WriteMessage($"\nPLACEMENT xref exploded: group={explodedOwnership.Members} entities={explodedOwnership.Entities} MText={explodedText.mText} DBText={explodedText.dbText} host-owned={explodedOwnership.DbTexts == 0} -> {(explodedPlacementOk ? "OK" : "FAIL")}; fout={explodedError}");
                ed.WriteMessage($"\nPLACEMENT custom text height 3/4/6 mm: {(customHeightsOk ? "OK" : "FAIL")}; fout={error}");

                bool rollbackAttempted = false;
                bool rollbackCaught = false;
                string rollbackError = string.Empty;
                var beforeRollback = ReadPlacementFingerprint(db);
                try
                {
                    using var tr = db.TransactionManager.StartTransaction();
                    var registry = LegendStore.Load(db, tr);
                    var excluded = LegendManagement.CollectManagedIds(db, tr, registry);
                    var analysis = DrawingAnalyzer.Analyze(db, tr, settings, selection, LoadGlobalCatalog(), excluded);
                    var blockId = LegendBuilder.BuildBlock(db, tr, analysis, settings, out _, out _);
                    var modelSpace = (BlockTableRecord)tr.GetObject(
                        SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    using var preview = new BlockReference(Point3d.Origin, blockId);
                    modelSpace.AppendEntity(preview);
                    tr.AddNewlyCreatedDBObject(preview, true);
                    PlaceLegendAtPoint(tr, db, registry, settings, selection, blockId, preview, new Point3d(300, 0, 0));
                    rollbackAttempted = true;
                    throw new InvalidOperationException(rollbackMarker);
                }
                catch (InvalidOperationException ex) when (ex.Message == rollbackMarker) { rollbackCaught = true; }
                catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException) { rollbackError = ex.GetType().Name + ": " + ex.Message; }
                bool rollbackOk = rollbackAttempted && rollbackCaught && rollbackError.Length == 0
                    && beforeRollback == ReadPlacementFingerprint(db);
                ed.WriteMessage($"\nPLACEMENT rollback: {(rollbackOk ? "atomic" : "FAIL")} fout={rollbackError}");
                ed.WriteMessage($"\nPLACEMENT totaal: {(placementOk && explodedPlacementOk && rollbackOk ? "OK" : "FAIL")}; group={groupName}");
                ed.WriteMessage($"\nPLACEMENT hostbestand na SAVEAS: {hostPath}");
            }, message => ed.WriteMessage(message), "NlcsLegendaXrefPlacementTest");
        }
        finally
        {
            HostApplicationServices.WorkingDatabase = previousWorkingDatabase;
        }
    }

    [CommandMethod("NLCSLEGENDAXREFPLACEMENTVERIFY", CommandFlags.Modal)]
    public void NlcsLegendaXrefPlacementVerify()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database;
        var ed = doc.Editor;
        string error = "geen";
        string redLayer = string.Empty, greenLayer = string.Empty;
        string originalId = string.Empty, originalGroup = string.Empty;
        int analyzedRows = 0, updatedRows = 0;
        double redLength = 0, greenLength = 0;
        bool rowsOk = false, stableIdentity = false, stablePosition = false;
        bool settingsOk = false, textOk = false, ownershipOk = false;
        (int Members, int Entities, int Hatches, int MTexts, int DbTexts) ownership = default;

        try
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var registry = LegendStore.Load(db, tr);
                if (registry.Legends.Count != 1)
                    throw new InvalidOperationException($"Verwachtte één beheerde legenda, gevonden: {registry.Legends.Count}.");
                var definition = registry.Legends[0];
                originalId = definition.Id;
                originalGroup = definition.GroupName;
                if (!LegendManagement.TryGetGroupExtents(db, tr, originalGroup, out var oldExtents))
                    throw new InvalidOperationException("Bestaande legenda-extents ontbreken.");

                var excluded = LegendManagement.CollectManagedIds(db, tr, registry);
                var analysis = DrawingAnalyzer.Analyze(
                    db, tr, definition.Settings, catalog: DescriptionCatalog.Default(), excludedIds: excluded);
                var rows = analysis.Entries.Where(entry => entry.GeometryLayer is not null).ToList();
                analyzedRows = analysis.Entries.Count;
                var red = rows.SingleOrDefault(entry => EntryAci(analysis, entry) == "1");
                var green = rows.SingleOrDefault(entry => EntryAci(analysis, entry) == "3");
                if (red is null || green is null)
                    throw new InvalidOperationException("Na heropenen ontbreken de rode/groene render-partities.");
                redLayer = red.GeometryLayer!;
                greenLayer = green.GeometryLayer!;
                redLength = red.Metric.Length;
                greenLength = green.Metric.Length;
                rowsOk = rows.Count == 2 && PlacementSymbols(analysis)
                    && System.Math.Abs(redLength - 12.0) < 0.01
                    && System.Math.Abs(greenLength - 3.0) < 0.01;

                settingsOk = definition.Settings.IncludeXrefLayers
                    && definition.Settings.TextHeightMm.Equals(3.0)
                    && definition.Settings.HeaderTextHeightMm.Equals(4.0)
                    && definition.Settings.TitleTextHeightMm.Equals(6.0)
                    && !definition.Settings.ExplodeOnPlace;
                var oldSettings = definition.Settings.Clone();
                BuildManagedLegend(db, tr, registry, definition, out updatedRows, out var note);
                LegendStore.Save(db, tr, registry);
                stableIdentity = definition.Id == originalId && definition.GroupName == originalGroup
                    && definition.Settings.TextHeightMm.Equals(oldSettings.TextHeightMm)
                    && definition.Settings.HeaderTextHeightMm.Equals(oldSettings.HeaderTextHeightMm)
                    && definition.Settings.TitleTextHeightMm.Equals(oldSettings.TitleTextHeightMm);
                stablePosition = LegendManagement.TryGetGroupExtents(db, tr, originalGroup, out var newExtents)
                    && System.Math.Abs(oldExtents.MinPoint.X - newExtents.MinPoint.X) < 1e-6
                    && System.Math.Abs(oldExtents.MaxPoint.Y - newExtents.MaxPoint.Y) < 1e-6;
                tr.Commit();
            }
            PurgePending(db);

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var registry = LegendStore.Load(db, tr);
                var definition = registry.Legends.Single();
                var groupDictionary = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                var group = (Group)tr.GetObject(groupDictionary.GetAt(definition.GroupName), OpenMode.ForRead);
                var blockReference = group.GetAllEntityIds()
                    .Cast<ObjectId>()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead))
                    .OfType<BlockReference>()
                    .Single();
                var blockId = blockReference.BlockTableRecord;
                ownership = AssertLegendHostOwnership(db, tr, definition.GroupName, blockId);
                ownershipOk = ownership.Members > 0 && ownership.Entities > 0
                    && ownership.MTexts > 0 && ownership.DbTexts == 0;
                var texts = ReadLegendBlockTexts(tr, blockId);
                textOk = texts.Any(text => text.Contains("12 m", System.StringComparison.Ordinal))
                    && texts.Any(text => text.Contains("3 m", System.StringComparison.Ordinal));
                var textObjects = ((BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead))
                    .Cast<ObjectId>()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead))
                    .OfType<MText>()
                    .ToList();
                textOk &= textObjects.Any(text => text.Contents.Contains(definition.Settings.Title, System.StringComparison.Ordinal)
                    && System.Math.Abs(text.TextHeight - definition.Settings.ToModel(6.0)) < 1e-8)
                    && textObjects.Any(text => text.Contents.Contains(definition.Settings.LabelNieuw, System.StringComparison.OrdinalIgnoreCase)
                    && System.Math.Abs(text.TextHeight - definition.Settings.ToModel(4.0)) < 1e-8);
                tr.Commit();
            }

            string redAci = ReadAci(db, redLayer);
            string greenAci = ReadAci(db, greenLayer);
            var fingerprint = ReadPlacementFingerprint(db);
            bool blocksOk = fingerprint.Groups == 1 && fingerprint.LegendBlocks == 1 && fingerprint.RegistryEntries == 1;
            bool allOk = error == "geen" && analyzedRows == 4 && updatedRows == 4 && rowsOk
                && stableIdentity && stablePosition && settingsOk && textOk && ownershipOk
                && redAci == "1" && greenAci == "3" && blocksOk;
            ed.WriteMessage($"\nPLACEMENTVERIFY heropenen: regels={analyzedRows} update={updatedRows} rood={redLength:0.#} m/{redAci} groen={greenLength:0.#} m/{greenAci} -> {(rowsOk && redAci == "1" && greenAci == "3" ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nPLACEMENTVERIFY behoud: id/groep={stableIdentity} positie={stablePosition} instellingen 3/4/6={settingsOk} -> {(stableIdentity && stablePosition && settingsOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nPLACEMENTVERIFY ownership: entities={ownership.Entities} MText={ownership.MTexts} DBText={ownership.DbTexts} groups={fingerprint.Groups} blocks={fingerprint.LegendBlocks} -> {(ownershipOk && blocksOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nPLACEMENTVERIFY totaal: {(allOk ? "OK" : "FAIL")}; fout={error}");
        }
        catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            error = ex.GetType().Name + ": " + ex.Message;
            ed.WriteMessage($"\nPLACEMENTVERIFY fout: {error}");
        }
    }
}
