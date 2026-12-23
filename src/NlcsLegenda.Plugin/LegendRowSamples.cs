using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal static class LegendRowSamples
{
    public static void Seed(Database db, Transaction tr, LegendDefinition legend, AnalysisResult analysis)
    {
        if (legend.Rows.Count > 0) return;
        var groups = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
        if (!groups.Contains(legend.GroupName)) return;
        var group = (Group)tr.GetObject(groups.GetAt(legend.GroupName), OpenMode.ForRead);
        var entities = new List<Entity>();
        foreach (ObjectId id in group.GetAllEntityIds())
        {
            if (tr.GetObject(id, OpenMode.ForRead) is BlockReference root)
                entities.AddRange(((BlockTableRecord)tr.GetObject(root.BlockTableRecord, OpenMode.ForRead)).Cast<ObjectId>().Select(i => tr.GetObject(i, OpenMode.ForRead)).OfType<Entity>());
            else if (tr.GetObject(id, OpenMode.ForRead) is Entity entity) entities.Add(entity);
        }
        string PlainKey(string key) => key.Split("|STYLE:", 2, StringSplitOptions.None)[0];
        foreach (var row in entities.Where(e => LegendManagement.RowToken(e) is not null).GroupBy(e => LegendManagement.RowToken(e)!))
        {
            var keys = LegendManagement.ReadRowKeys(row.First(), tr);
            var candidates = analysis.Entries.Where(e => e.ExclusionKeys.Intersect(keys, StringComparer.OrdinalIgnoreCase).Any()).ToArray();
            if (candidates.Length == 0) candidates = analysis.Entries.Where(e => e.ExclusionKeys.Select(PlainKey).Intersect(keys.Select(PlainKey), StringComparer.OrdinalIgnoreCase).Any()).ToArray();
            var match = candidates.Length == 1 ? candidates[0] : null;
            var texts = row.OfType<MText>().Where(t => t.Layer == legend.Settings.TextLayer).ToArray();
            var description = texts.OrderBy(t => t.Location.X).FirstOrDefault()?.Text;
            if (string.IsNullOrWhiteSpace(description)) continue;
            var sample = row.Where(e => e.Layer != legend.Settings.SwatchFrameLayer && !texts.Any(t => t.ObjectId == e.ObjectId)).Select(e => e.ObjectId).ToArray();
            if (sample.Length == 0) continue;
            var saved = new SavedLegendRow { Id = row.Key, Description = description, Status = match?.Status ?? NlcsStatusExtensions.FromCode(keys.FirstOrDefault()?.Split('|')[0]),
                CustomStatusName = match?.CustomStatusName, SampleBlock = Capture(db, tr, sample), Scale = legend.Settings.Scale,
                OrderKey = match is null ? row.Key : LegendOrder.Key(match), ExclusionKeys = keys.ToList(),
                Sources = match?.Sources.ToList() ?? new(), Appearance = match is null ? "" : LegendUpdatePlan.Appearance(match), Manual = match?.IsManual == true };
            legend.Rows.Add(saved);
            if (match is null) continue;
            if (description != match.DisplayDescription && match.DescriptionSource != DescriptionSource.Bloknaam
                && !match.IsManual && match.Sources.Count > 0)
            {
                LegendContinuity.SetChoice(legend.Settings, match, ChoiceScope.Variant, description);
                match.Description = description;
            }
        }
    }

    public static string Capture(Database db, Transaction tr, IReadOnlyList<ObjectId> ids, LayerDisplayStyle? singleStyle = null, LayerDisplayStyle? singleLayer = null, ObjectId viewport = default, SymbolTransform? symbolTransform = null, IReadOnlyList<SymbolTransform>? symbolTransforms = null,
        Entity? fileObject = null)
    {
        var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
        using var block = new BlockTableRecord { Name = "NLCS_ROW_" + Guid.NewGuid().ToString("N") };
        table.Add(block); tr.AddNewlyCreatedDBObject(block, true);
        if (ids.Count == 0) return block.Name;
        var read = fileObject?.Database.TransactionManager.TopTransaction ?? tr;
        var ordinary = new List<ObjectId>();
        using var imports = new LegendBuilder.SymbolImportSession(db, tr) { ViewIdentity = viewport, SourceViewportId = viewport };
        if (!viewport.IsNull) imports.FrozenLayers = ((Viewport)tr.GetObject(viewport, OpenMode.ForRead)).GetFrozenLayers().Cast<ObjectId>().ToHashSet();
        foreach (var id in ids)
        {
            if (read.GetObject(id, OpenMode.ForRead) is not BlockReference reference) { ordinary.Add(id); continue; }
            var source = (BlockTableRecord)read.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (source.IsFromExternalReference) throw new InvalidOperationException("Selecteer een voorbeeld, niet een volledige xref.");
            var layerStyle = singleLayer ?? DrawingAnalyzer.EntityLayerStyle(reference, read);
            var style = singleStyle ?? DrawingAnalyzer.EntityStyle(reference, read, null, layerStyle);
            var sample = new SymbolSample(source.Name, "", SymbolTransform.From(reference.BlockTransform)) {
                File = fileObject is null ? null : SourceFile.From(id),
                ReferenceId = fileObject is null ? id : ObjectId.Null, PlacementTransforms = symbolTransforms, InsertionStyle = style, InsertionLayerStyle = layerStyle, SourceViewportId = viewport, ViewIdentity = viewport, FrozenLayers = imports.FrozenLayers };
            var transform = symbolTransform ?? sample.Transform;
            if (!LegendBuilder.TryInsertSymbol(block, tr, db, imports, source.Name, fileObject is null ? reference.Layer : "0", transform,
                sample, reference.Position.X, reference.Position.Y, 1, true, out _, out var error)) throw new InvalidOperationException(error);
        }
        if (ordinary.Count > 0)
        {
            foreach (var id in ordinary)
            {
                var original = (Entity)read.GetObject(id, OpenMode.ForRead);
                string prefix = original.Layer.Contains('|') ? original.Layer[..original.Layer.LastIndexOf('|')] : "";
                Entity clone;
                if (original is Hatch hatch)
                {
                    var pattern = HatchSample.From(hatch); pattern.SourceXref = prefix;
                    clone = imports.CopyHatch(pattern, block.ObjectId);
                    if (clone.ObjectId.IsNull) { block.AppendEntity(clone); tr.AddNewlyCreatedDBObject(clone, true); }
                    ((Hatch)clone).Associative = false; ((Hatch)clone).RemoveAssociatedObjectIds();
                }
                else clone = imports.ImportPrimitive(id, block.ObjectId, prefix);
                var style = singleStyle ?? DrawingAnalyzer.EntityStyle(original, tr, null, DrawingAnalyzer.EntityLayerStyle(original, tr));
                LegendBuilder.ApplyEntityStyle(clone, style, imports);
                if (id.OriginalDatabase != db || ((LayerTableRecord)tr.GetObject(clone.LayerId, OpenMode.ForRead)).IsDependent)
                    clone.Layer = "0";
            }
        }

        foreach (var text in block.Cast<ObjectId>().ToArray().Select(id => tr.GetObject(id, OpenMode.ForWrite)).OfType<DBText>())
            LegendBuilder.SymbolTextToMText(block, tr, text);
        var bounds = new Extents3d();
        bool hasBounds = false;
        foreach (ObjectId id in block)
        {
            var entity = (Entity)tr.GetObject(id, OpenMode.ForWrite);
            entity.XData = null;
            if (entity is Hatch hatch) hatch.Associative = false;
            if (!LegendManagement.TryGetEntityExtents(tr, entity, out var extent)) continue;
            bounds.AddExtents(extent); hasBounds = true;
        }
        if (hasBounds)
        {
            var center = bounds.MinPoint + (bounds.MaxPoint - bounds.MinPoint) / 2;
            foreach (ObjectId id in block)
                ((Entity)tr.GetObject(id, OpenMode.ForWrite)).TransformBy(Matrix3d.Displacement(-center.GetAsVector()));
        }
        return block.Name;
    }

    public static SavedLegendRow Save(Database db, Transaction tr, LegendEntry entry, IReadOnlyList<ObjectId> sample, double scale) => new()
    {
        Id = entry.ApprovedRowId.Length > 0 ? entry.ApprovedRowId : Guid.NewGuid().ToString("N"),
        Description = entry.DisplayDescription, Status = entry.Status, CustomStatusName = entry.CustomStatusName,
        ComparisonKey = entry.ComparisonKey, SourceAppearance = entry.SourceAppearance, SourceDisplay = entry.SourceDisplay.ToList(),
        ExampleDisplay = ManagedLegendExamples.Read(db, tr, sample, includeText: entry.IsManual).ToList(), ExampleMode = entry.ExampleMode,
        SampleBlock = entry.IsBlank ? "" : Capture(db, tr, sample), Scale = scale, OrderKey = LegendOrder.Key(entry),
        ExclusionKeys = entry.ExclusionKeys.ToList(), Sources = entry.Sources.ToList(), Appearance = LegendUpdatePlan.Appearance(entry),
        Manual = entry.IsManual || entry.IsBlank
    };

    public static SavedLegendRow SaveRetained(LegendDefinition legend, LegendEntry entry)
    {
        var saved = legend.Rows.Concat(legend.ApprovedRows).First(r => "BEWAARD_" + r.Id == entry.Element).Clone();
        saved.Description = entry.Description;
        return saved;
    }

    public static void ForgetRemoved(LegendDefinition legend, LegendSettings next)
    {
        if (!legend.CompositionLocked || legend.Settings.ManualEntries.Count == 0) return;
        var old = legend.Settings.ManualEntries.Select(m => m.ToLegendEntry()).ToList();
        var current = next.ManualEntries.Select(m => m.ToLegendEntry()).ToList();
        bool Removed(SavedLegendRow row) => row.Manual && old.Any(e => LegendComposition.Matches(row, e))
            && !current.Any(e => LegendComposition.Matches(row, e));
        legend.Rows.RemoveAll(Removed);
        legend.ApprovedRows.RemoveAll(Removed);
    }

    public static AnalysisResult Retain(AnalysisResult analysis, LegendDefinition legend, bool refresh = false)
    {
        if (legend.Rows.Count == 0 && (!legend.CompositionLocked || legend.ApprovedRows.Count == 0)) return analysis;
        var entries = analysis.Entries.ToList();
        var rows = legend.Rows.Concat(legend.CompositionLocked ? legend.ApprovedRows : Enumerable.Empty<SavedLegendRow>())
            .DistinctBy(r => r.Id).Where(r => r.SampleBlock.Length > 0).ToArray();
        var matches = new LegendMatches(rows, entries);
        var visible = refresh && legend.CompositionLocked ? legend.Rows.Select(r => r.Id).ToHashSet() : new();
        var links = legend.Settings.RowChoices.Where(c => c.PreviousRowId.Length > 0).ToLookup(c => c.PreviousRowId);
        foreach (var row in rows)
        {
            var link = links[row.Id].LastOrDefault();
            if (link is not null ? entries.Any(e => link.MatchesSource(e, row.Status))
                : matches.For(row).Any(e => !visible.Contains(row.Id) || e.Status == row.Status)) continue;
            // alleen eerder getekende regels, nooit verborgen voorstellen
            var sources = link?.Sources ?? row.Sources;
            bool own = link is null && (row.Manual || sources.All(s => s.SourceHandle.Length == 0));
            if (visible.Contains(row.Id) && (own || legend.Settings.RetainMissingRows)
                && (own || !sources.All(s => analysis.SuppressedSourceIds.Contains(s.Id))))
            {

                var saved = row.RetainedEntry();
                var xrefs = sources.Select(s => LayerNaming.SourceName(s.Layer))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                bool disabled = legend.Settings.SourceFiles.Count == 0 && xrefs.Length > 0
                    && xrefs.All(x => x.Length > 0 && !legend.Settings.IsXrefIncluded(x));
                bool excluded = !own && !disabled && analysis.Omitted.Count > 0
                    && LegendContinuity.Related(sources, analysis.Omitted.SelectMany(e => e.Sources));
                saved.MissingSource = !own && !disabled && !excluded;
                saved.ExcludedBySource = !own && (disabled || excluded);
                saved.SourceNotice = own ? "" : disabled
                    ? $"Xref uitgeschakeld ({string.Join(", ", xrefs)}). Het goedgekeurde voorbeeld blijft staan."
                    : excluded ? "Deze bron is uitgesloten in Samenstellen. Het goedgekeurde voorbeeld blijft staan."
                    : "Geen actuele bron gevonden. Het goedgekeurde voorbeeld blijft staan.";
                entries.Add(saved);
                continue;
            }
            // overgenomen regels zonder afzonderlijk invoerformulier
            bool standalone = row.Manual && legend.CompositionLocked
                && !row.OrderKey.EndsWith("\"blank\"]", StringComparison.Ordinal)
                && !legend.Settings.ManualEntries.Any(m => LegendComposition.Matches(row, m.ToLegendEntry()));
            if (row.Manual && !standalone || !row.Manual && !legend.Settings.RetainMissingRows) continue;
            if (Hidden(row, legend.Settings, analysis)) continue;
            var retained = row.RetainedEntry();
            if (standalone) { retained.MissingSource = false; retained.SourceNotice = ""; }
            LegendContinuity.ApplyChoices(legend.Settings, new() { retained });
            if (retained.SourceExcluded ?? row.ExclusionKeys.Any(legend.Settings.IsEntryExcluded)) continue;

            entries.Add(retained);
            int index = legend.Settings.ManualEntryOrder.IndexOf(row.OrderKey);
            if (index >= 0) legend.Settings.ManualEntryOrder[index] = LegendOrder.Key(retained);
        }
        return analysis.WithEntries(LegendGrouping.Sort(entries, legend.Settings));
    }

    private static bool Hidden(SavedLegendRow row, LegendSettings settings, AnalysisResult analysis)
    {
        // overgenomen regels zonder nlcs-status
        if (!settings.IncludedStatuses.Contains(row.Status) && string.IsNullOrEmpty(row.CustomStatusName)
            && !(row.Manual && row.Status == NlcsStatus.Overig)) return true;

        bool Suppressed(LegendSource source)
        {
            if (analysis.SuppressedSourceIds.Contains(source.Id)) return true;
            if (source.Type is not (NlcsDrawType.Tekst or NlcsDrawType.Overig) && !settings.IsDrawTypeIncluded(source.Type)) return true;
            string xref = LayerNaming.SourceName(source.Layer);
            if (source.SourceHandle.Length > 0 && analysis.SuppressedSourceIds.Contains(xref + ":" + source.SourceHandle)) return true;
            if (xref.Length == 0 || settings.IsXrefIncluded(xref)) return false;
            // een ontbrekende dwg is geen uitgeschakelde xref
            if (!row.Manual && settings.SourceFiles.Count == 0) return true;
            return settings.XrefInclusion.Any(p => !p.Value && (xref.Equals(p.Key, StringComparison.OrdinalIgnoreCase)
                || xref.StartsWith(p.Key + "|", StringComparison.OrdinalIgnoreCase)));
        }
        return row.Sources.Count > 0 && row.Sources.All(Suppressed);
    }

    internal static bool MissingApprovedRows(LegendDefinition legend, AnalysisResult analysis)
    {
        if (!legend.CompositionLocked) return false;
        var missing = legend.ApprovedRows.Select(r => r.Id).ToHashSet();
        missing.ExceptWith(analysis.Entries.Select(e => e.ApprovedRowId));
        if (missing.Count == 0) return false;
        var settings = legend.Settings;
        var choices = new RowChoiceIndex(settings.RowChoices);
        bool Expected(SavedLegendRow row)
        {
            if (!missing.Contains(row.Id) || row.OrderKey.EndsWith("\"blank\"]", StringComparison.Ordinal)
                || Hidden(row, settings, analysis)) return false;
            if (!row.Manual) return settings.RetainMissingRows;
            return !settings.ManualEntries.Any(m => !settings.IsDrawTypeIncluded(m.Type)
                && LegendComposition.Matches(row, m.ToLegendEntry()));
        }
        foreach (var row in legend.Rows.Where(Expected))
        {
            var excluded = choices.Find(row.Sources).Concat(settings.RowChoices.Where(c => c.SavedRowId == row.Id))
                .Distinct().LastOrDefault(c => c.Excluded.HasValue)?.Excluded;
            if (!(excluded ?? row.ExclusionKeys.Any(settings.IsEntryExcluded))) return true;
        }
        return false;
    }

    public static void Prune(Database db)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var registry = LegendStore.Load(db, tr);
        Prune(db, tr, registry);
        tr.Commit();
    }

    internal static int Prune(Database db, Transaction tr, LegendRegistry registry)
    {
        var keep = registry.Legends.SelectMany(d => d.Rows.Concat(d.ApprovedRows).Select(r => r.SampleBlock)
            .Concat(d.Settings.ManualEntries.SelectMany(m => new[] { m.SampleBlock, m.SymbolBlock ?? "" }))
            .Concat(d.Settings.RowChoices.Select(c => c.Example ?? ""))
            .Concat(d.Settings.ExampleOverrides.Values)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        var candidates = new List<ObjectId>();
        foreach (ObjectId id in blocks)
        {
            var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
            string name = block.Name;
            if (block.IsDependent || block.IsLayout || block.IsFromExternalReference || keep.Contains(name)) continue;
            int suffix = name.LastIndexOf('_') + 1;
            if (name[..suffix] is "NLCS_ROW_" or "NLCS_LEGENDA_" or "NLCS_LEGENDA_SYMBOL_"
                && Guid.TryParseExact(name[suffix..], "N", out _)) candidates.Add(id);
        }

        // geneste definities pas na het buitenblok
        int removed = 0;
        while (candidates.Count > 0)
        {
            using var unused = new ObjectIdCollection(candidates.ToArray());
            db.Purge(unused);
            if (unused.Count == 0) break;
            foreach (ObjectId id in unused) tr.GetObject(id, OpenMode.ForWrite).Erase();
            removed += unused.Count;
            if (candidates.RemoveAll(id => id.IsErased) == 0) break;
        }
        return removed;
    }
}
