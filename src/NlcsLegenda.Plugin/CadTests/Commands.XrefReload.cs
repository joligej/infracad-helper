using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using NlcsLegenda.Core;
using AcAp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace NlcsLegenda.Plugin;

public partial class Commands
{
    [CommandMethod("NLCSLEGENDAXREFRELOADSETUP", CommandFlags.Modal)]
    public void NlcsLegendaXrefReloadSetup()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database;
        var ed = doc.Editor;
        string dir = Path.GetDirectoryName(db.Filename) ?? Path.GetTempPath();
        string sourcePath = Path.Join(dir, "reload_source.dwg");
        string replacementPath = Path.Join(dir, "reload_replacement.dwg");
        const string layerName = "N-WE-VH-WEG-G";

        DiagnosticRun.Execute(() =>
        {
            int previousVisretain = System.Convert.ToInt32(AcAp.GetSystemVariable("VISRETAIN"));
            try
            {
                CreateXrefLineDwg(sourcePath, layerName, 1, 5.0);
                CreateXrefLineDwg(replacementPath, layerName, 3, 5.0);
                AcAp.SetSystemVariable("VISRETAIN", 0);
                AttachAndInsert(db, sourcePath, "RELOADTEST");
                var settings = new LegendSettings();
                settings.IncludeXrefLayers = true;
                settings.IncludeText = true;
                settings.IncludeQuantities = true;
                settings.UnitLength = "m";
                settings.QuantityDecimals = 0;
                int rows = BuildPlaceXrefLegend(db, settings, out string error, out _, out _);
                bool ok = rows == 1 && error == "geen";
                ed.WriteMessage($"\nXREFRELOAD setup: eerst rood 5 m; plaatsing={rows} fout={error} -> {(ok ? "OK" : "FAIL")}");
                ed.WriteMessage($"\nXREFRELOAD vervang na sluiten: {sourcePath} <- {replacementPath}");
            }
            finally
            {
                AcAp.SetSystemVariable("VISRETAIN", previousVisretain);
            }
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefReloadSetup");
    }

    [CommandMethod("NLCSLEGENDAXREFRELOADVERIFY", CommandFlags.Modal)]
    public void NlcsLegendaXrefReloadVerify()
    {
        var doc = AcAp.DocumentManager.MdiActiveDocument;
        if (doc is null) return;
        var db = doc.Database;
        var ed = doc.Editor;
        string legendId;
        string groupName;
        Extents3d oldExtents;
        int analyzedRows;
        int updatedRows;
        double length;
        string swatchLayer;
        string renderedSwatchLayer = string.Empty;
        bool colorOk;
        bool exportOk;
        bool infoOk;
        string updateNote;

        DiagnosticRun.Execute(() =>
        {
            int previousVisretain = System.Convert.ToInt32(AcAp.GetSystemVariable("VISRETAIN"));
            try
            {
                AcAp.SetSystemVariable("VISRETAIN", 0);
                ed.Command("_.-XREF", "_Reload", "RELOADTEST");
            }
            finally
            {
                AcAp.SetSystemVariable("VISRETAIN", previousVisretain);
            }

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var registry = LegendStore.Load(db, tr);
                if (registry.Legends.Count != 1)
                    throw new InvalidOperationException($"Verwachtte één beheerde legenda, gevonden: {registry.Legends.Count}.");
                var definition = registry.Legends[0];
                legendId = definition.Id;
                groupName = definition.GroupName;
                if (!LegendManagement.TryGetGroupExtents(db, tr, groupName, out oldExtents))
                    throw new InvalidOperationException("De geplaatste xref-legenda heeft geen extents.");

                var excluded = LegendManagement.CollectManagedIds(db, tr, registry);
                var analysis = DrawingAnalyzer.Analyze(
                    db, tr, definition.Settings, catalog: DescriptionCatalog.Default(), excludedIds: excluded);
                var rows = analysis.Entries.Where(entry => entry.GeometryLayer is not null).ToList();
                analyzedRows = rows.Count;
                var row = rows.SingleOrDefault();
                length = row?.Metric.Length ?? 0;
                swatchLayer = row?.GeometryLayer ?? string.Empty;
                colorOk = row is not null && EntryAci(analysis, row) == "3";
                exportOk = ExportedLengths(rows).SequenceEqual(new[] { 5.0 });
                infoOk = InfoRowCountMatches(analysis, definition.Settings);
                BuildManagedLegend(db, tr, registry, definition, out updatedRows, out updateNote);
                LegendStore.Save(db, tr, registry);
                tr.Commit();
            }
            PurgePending(db);

            bool identityOk;
            bool positionOk;
            (int Members, int Entities, int Hatches, int MTexts, int DbTexts) ownership;
            bool textOk;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var registry = LegendStore.Load(db, tr);
                var definition = registry.Legends.Single();
                identityOk = definition.Id == legendId && definition.GroupName == groupName;
                positionOk = LegendManagement.TryGetGroupExtents(db, tr, groupName, out var newExtents)
                    && System.Math.Abs(oldExtents.MinPoint.X - newExtents.MinPoint.X) < 1e-6
                    && System.Math.Abs(oldExtents.MaxPoint.Y - newExtents.MaxPoint.Y) < 1e-6;
                var groupDictionary = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                var group = (Group)tr.GetObject(groupDictionary.GetAt(groupName), OpenMode.ForRead);
                var blockReference = group.GetAllEntityIds()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead))
                    .OfType<BlockReference>()
                    .Single();
                var blockId = blockReference.BlockTableRecord;
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                renderedSwatchLayer = block.Cast<ObjectId>()
                    .Select(id => tr.GetObject(id, OpenMode.ForRead))
                    .OfType<Polyline>()
                    .Select(polyline => polyline.Layer)
                    .Single(layer => layer.Equals(swatchLayer, System.StringComparison.OrdinalIgnoreCase)
                        || layer.StartsWith(swatchLayer + " #R", System.StringComparison.OrdinalIgnoreCase));
                ownership = AssertLegendHostOwnership(db, tr, groupName, blockId);
                textOk = ReadLegendBlockTexts(tr, blockId)
                    .Any(text => text.Contains("5 m", System.StringComparison.Ordinal));
                tr.Commit();
            }
            colorOk &= ReadAci(db, renderedSwatchLayer) == "3";
            bool ownershipOk = ownership.Members > 0 && ownership.Entities > 0
                && ownership.MTexts > 0 && ownership.DbTexts == 0;
            bool allOk = analyzedRows == 1 && updatedRows == 1 && System.Math.Abs(length - 5.0) < 0.01
                && colorOk && exportOk && infoOk && identityOk && positionOk && ownershipOk && textOk;
            ed.WriteMessage($"\nXREFRELOAD na heropenen: rijen={analyzedRows} hoeveelheid={length:0.#} m kleur={ReadAci(db, renderedSwatchLayer)} laag={renderedSwatchLayer} export={exportOk} info={infoOk} -> {(analyzedRows == 1 && Math.Abs(length - 5.0) < 1e-9 && colorOk && exportOk && infoOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFRELOAD update: rijen={updatedRows} id/groep={identityOk} positie={positionOk} -> {(updatedRows == 1 && identityOk && positionOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFRELOAD ownership: entities={ownership.Entities} MText={ownership.MTexts} DBText={ownership.DbTexts} tekst={textOk} -> {(ownershipOk && textOk ? "OK" : "FAIL")}");
            ed.WriteMessage($"\nXREFRELOAD totaal: {(allOk ? "OK" : "FAIL")}");
        }, message => ed.WriteMessage(message), "NlcsLegendaXrefReloadVerify");
    }
}
