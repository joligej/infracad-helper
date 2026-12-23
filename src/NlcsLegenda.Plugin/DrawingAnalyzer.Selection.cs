using Autodesk.AutoCAD.DatabaseServices;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

public static partial class DrawingAnalyzer
{
    internal static AnalysisResult AnalyzeLegend(Database db, Transaction tr, LegendDefinition? legend,
        LegendSettings settings, IReadOnlySet<ObjectId>? excluded, DescriptionCatalog? catalog = null,
        bool trackSources = false, bool trackSuppressedContents = false, LegendSettings? originalSettings = null)
    {
        var ids = LegendManagement.SourceSelection(db, legend, settings, excluded, out int missing);
        Dictionary<ObjectId, LegendSource>? saved = null;
        var notices = new List<LegendChange>();
        if (ids is { Length: 0 } && legend is { CompositionLocked: true, SourceHandles.Count: 0 })
        {
            saved = new();
            ids = SavedInserts(db, tr, legend, settings, saved, notices, originalSettings);
        }
        else if (legend is { CompositionLocked: true, Scope: LegendScope.WholeDrawing }
            && settings.SourceFiles.Count == 0 && settings.SourceViewportHandles.Count == 0)
            SavedInserts(db, tr, legend, settings, null, notices, originalSettings);
        else if (missing > 0)
            notices.Add(new("Bron ontbreekt", legend!.Name, missing == 1
                ? "Eén geselecteerd object ontbreekt." : $"{missing} geselecteerde objecten ontbreken."));

        var result = Analyze(db, tr, settings, ids, catalog ?? DescriptionCatalog.Default(), excluded,
            trackSources: trackSources, trackSuppressedContents: trackSuppressedContents, saved: saved);
        result.SelectionNotes = notices;
        return result;
    }

    // overgenomen regels zonder selectie in de hoofdtekening
    private static ObjectId[] SavedInserts(Database db, Transaction tr, LegendDefinition legend, LegendSettings settings,
        Dictionary<ObjectId, LegendSource>? saved, List<LegendChange> notices, LegendSettings? originalSettings)
    {
        var inserts = new HashSet<ObjectId>();
        var mapped = new Dictionary<LegendSource, LegendSource>();
        var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        ILookup<ObjectId, ObjectId>? placementsByBlock = null;
        ILookup<ObjectId, ObjectId> Placements()
        {
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            var insertType = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            return model.Cast<ObjectId>().Where(id => !id.IsErased && id.ObjectClass.IsDerivedFrom(insertType))
                .ToLookup(id => ((BlockReference)tr.GetObject(id, OpenMode.ForRead)).BlockTableRecord);
        }
        static bool IsLink(LegendSource s) => s.Id.StartsWith("GEKOPPELD:", StringComparison.OrdinalIgnoreCase);
        bool Matches(Entity entity, LegendSource source) =>
            source.Layer.Equals(entity.Layer, StringComparison.OrdinalIgnoreCase) && EntityMatchesType(entity, source.Type)
            && (entity is not BlockReference br || source.Symbol.Length == 0 && IsLink(source)
                || LayerNaming.LocalName(BlockName(br, tr)).Equals(source.Symbol, StringComparison.OrdinalIgnoreCase));

        var links = settings.RowChoices.Where(c => c.PreviousRowId.Length > 0).ToLookup(c => c.PreviousRowId);
        IEnumerable<LegendSource> Selection(SavedLegendRow row)
        {
            if (links[row.Id].LastOrDefault() is { } choice)
                return choice.Excluded == true ? Array.Empty<LegendSource>() : choice.Sources;
            return row.Manual ? Array.Empty<LegendSource>() : row.Sources;
        }

        var sources = legend.ApprovedRows.SelectMany(Selection)
            .Where(s => s.SourceHandle.Length > 0 && !s.DrawingId.Contains('>'))
            .GroupBy(s => LayerNaming.SourceName(s.Layer), StringComparer.OrdinalIgnoreCase);
        foreach (var group in sources)
        {
            string name = group.Key;
            if (name.Length == 0 && saved is not null)
            {
                var model = SymbolUtilityServices.GetBlockModelSpaceId(db);
                string drawingId = db.FingerprintGuid.ToString();
                var local = group.Where(s => s.DrawingId == drawingId && s.Id == ":" + s.SourceHandle)
                    .DistinctBy(s => s.SourceHandle).ToDictionary(s => s.SourceHandle);
                bool SameLocalObject(ObjectId id) => tr.GetObject(id, OpenMode.ForRead) is Entity entity
                    && entity.OwnerId == model && local.TryGetValue(id.NonForwardedHandle.ToString(), out var source)
                    && Matches(entity, source);

                var ids = LegendManagement.ResolveHandles(db, local.Keys, out _);
                foreach (var id in ids.Where(SameLocalObject))
                {
                    saved[id] = local[id.NonForwardedHandle.ToString()];
                    inserts.Add(id);
                }
            }
            if (name.Length == 0 || name.Contains('|') || !settings.IsXrefIncluded(name)) continue;
            if (!blocks.Has(name) || tr.GetObject(blocks[name], OpenMode.ForRead) is not BlockTableRecord
                { IsFromExternalReference: true, IsUnloaded: false } block || block.GetXrefDatabase(false) is not { } xref)
            {
                notices.Add(new("Bron ontbreekt", name, "Controleer of de xref geladen is."));
                continue;
            }
            string prefix = xref.FingerprintGuid + ":";
            var candidates = group.Where(s => s.DrawingId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && long.TryParse(s.DrawingId.AsSpan(prefix.Length), System.Globalization.NumberStyles.HexNumber, null, out _)
                && (s.Id.Equals(name + ":" + s.SourceHandle, StringComparison.OrdinalIgnoreCase)
                    || s.Id.Equals($"GEKOPPELD:{s.DrawingId[prefix.Length..]}:{s.SourceHandle}", StringComparison.OrdinalIgnoreCase))).ToArray();
            if (candidates.Length == 0) continue;
            placementsByBlock ??= Placements();
            var placements = placementsByBlock[block.ObjectId].ToArray();
            var old = candidates.Select(s => s.DrawingId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var exact = placements.Where(id => old.Contains(prefix + id.NonForwardedHandle, StringComparer.OrdinalIgnoreCase)).ToArray();
            if (saved is null && exact.Length == old.Length) continue;
            // gekoppelde voorbeelden en gewone regels kunnen uit verschillende tekeningen komen
            bool unique = placements.Length == 1 && candidates.GroupBy(IsLink)
                .All(g => g.Select(s => s.DrawingId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1);
            if (exact.Length > 1 || exact.Length == 0 && !unique)
            {
                notices.Add(new("Bronkeuze nodig", name, "De plaatsing van deze xref is niet eenduidig. Kies de bron via Legenda’s > Herkomst."));
                continue;
            }

            var insert = exact.Length == 1 ? exact[0] : placements[0];
            string drawing = prefix + insert.NonForwardedHandle;
            LegendSource AtInsert(LegendSource source) => source with
            {
                DrawingId = drawing,
                Id = IsLink(source)
                    ? $"GEKOPPELD:{insert.NonForwardedHandle}:{source.SourceHandle}" : source.Id
            };
            if (old.Length > 1 && !unique)
            {
                candidates = candidates.Where(s => s.DrawingId.Equals(drawing, StringComparison.OrdinalIgnoreCase)).ToArray();
                notices.Add(new("Bronkeuze nodig", name, "Alleen de bekende plaatsing is gebruikt. Controleer de andere regels in Overzicht."));
            }
            var handles = candidates.ToLookup(s => s.SourceHandle, StringComparer.OrdinalIgnoreCase);
            int found = 0;
            foreach (ObjectId id in block)
            {
                var matches = handles[id.NonForwardedHandle.ToString()];
                if (!matches.Any() || id.IsErased || tr.GetObject(id, OpenMode.ForRead) is not Entity entity) continue;
                var source = matches.FirstOrDefault(s => Matches(entity, s));
                if (source is null) continue;
                if (saved is not null) saved[id] = AtInsert(source);
                found++;
            }
            if (found == 0) continue;
            inserts.Add(insert);
            if (unique && old.Any(id => !id.Equals(drawing, StringComparison.OrdinalIgnoreCase)))
            {
                // ook verdwenen objecten aan dezelfde plaatsing gekoppeld houden
                foreach (var source in candidates) mapped[source] = AtInsert(source);
                notices.Add(new("Bron herkend", name, found == 1 ? "Eén opgeslagen object teruggevonden." : $"{found} opgeslagen objecten teruggevonden."));
            }
        }
        SourceFile.Remap(legend, settings, mapped);
        if (originalSettings is not null) SourceFile.Remap(legend, originalSettings, mapped);
        return inserts.ToArray();
    }
}
