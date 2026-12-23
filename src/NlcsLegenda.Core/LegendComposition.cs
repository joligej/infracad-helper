namespace NlcsLegenda.Core;

public sealed record CompositionResult(IReadOnlyList<LegendEntry> Entries, IReadOnlyList<LegendEntry> Proposals,
    IReadOnlyList<LegendChange> Notices);

public static class LegendComposition
{
    public static bool Matches(SavedLegendRow row, LegendEntry entry) => row.Id == entry.ApprovedRowId
        || row.OrderKey == LegendOrder.Key(entry) || LegendContinuity.Related(row.Sources, entry.Sources)
        || entry.IsManual && entry.Element == "EIGEN_" + row.Id
        || row.Manual && entry.IsManual && SameManualRow(row.OrderKey, entry);

    internal static bool SameManualRow(string previousKey, LegendEntry entry)
    {
        if (!entry.Element.StartsWith("EIGEN_", StringComparison.Ordinal)) return false;
        try { return System.Text.Json.JsonSerializer.Deserialize<string[]>(previousKey) is { Length: 4 } fields
            && fields[0].Equals(LegendSettings.EntryKey(entry), StringComparison.OrdinalIgnoreCase); }
        catch (System.Text.Json.JsonException) { return false; }
    }

    public static CompositionResult Apply(LegendDefinition definition, IReadOnlyList<LegendEntry> entries,
        bool refresh = false)
    {
        var choices = definition.Settings.RowChoices.Where(c => c.PreviousRowId.Length > 0)
            .ToLookup(c => c.PreviousRowId);
        if (!definition.CompositionLocked)
        {
            var linked = definition.Rows.Where(r => choices.Contains(r.Id)).Select(row =>
            {
                var link = choices[row.Id].Last();
                var sources = entries.Where(e => link.MatchesSource(e, row.Status)).Take(2).ToArray();
                return (Row: row, Sources: sources);
            });
            var unique = linked.Where(p => p.Sources.Length == 1).GroupBy(p => p.Sources[0]);
            foreach (var group in unique.Where(g => g.Count() == 1))
            {
                var row = group.Single().Row;
                group.Key.ApprovedRowId = row.Id;
                group.Key.CustomStatusName = row.CustomStatusName;
            }
            return new(entries, Array.Empty<LegendEntry>(), Array.Empty<LegendChange>());
        }
        var approved = definition.ApprovedRows;
        var positions = definition.Rows.Select((r, i) => (r.Id, i)).DistinctBy(p => p.Id).ToDictionary(p => p.Id, p => p.i);
        var matches = new LegendMatches(approved, entries);
        var output = new List<LegendEntry>(); var used = new HashSet<LegendEntry>(); var notices = new List<LegendChange>();
        foreach (var row in approved)
        {
            var link = choices[row.Id].LastOrDefault();
            var candidates = link is null ? matches.For(row).ToArray()
                : entries.Where(e => link.MatchesSource(e, row.Status)).ToArray();
            if (link is not null && candidates.Length == 0)
                candidates = matches.For(row).Where(e => e.Retained && e.ApprovedRowId == row.Id).ToArray();
            if (link is null)
            {
                candidates = candidates.Where(e => (!e.Retained || e.ApprovedRowId == row.Id)
                    && (!refresh || e.Status == row.Status)).ToArray();
                var linked = candidates.Where(e => e.IsManual && e.Element == "EIGEN_" + row.Id).ToArray();
                var automatic = candidates.Where(e => !e.IsManual && !e.Retained).ToArray();
                if (refresh && !row.Manual && row.ExampleMode == ExampleMode.FollowSource && automatic.Length > 0)
                    candidates = automatic;
                else if (linked.Length == 1) candidates = linked;
            }
            if (refresh && link is null && candidates.Length > 1
                && candidates.All(e => !used.Contains(e) && matches.For(e).Count == 1)
                && SameFixedGroup(row, candidates))
            {
                var group = row.RetainedEntry();
                group.MissingSource = false;
                group.SourceNotice = "";
                output.Add(group);
                used.UnionWith(candidates);
                continue;
            }
            var exact = candidates.Where(e => LegendOrder.Key(e) == row.OrderKey).ToArray();
            if (exact.Length == 1) candidates = exact;
            if (candidates.Length == 1 && !used.Contains(candidates[0]))
            {
                var entry = candidates[0]; entry.ApprovedRowId = row.Id;
                if (refresh || link is not null) entry.CustomStatusName = row.CustomStatusName;
                if (refresh)
                {
                    if (row.Description.Length > 0) entry.ApprovedDescription = row.Description;
                    if (link is null && row.SampleBlock.Length > 0
                        && (KeepSavedRow(row, entry) || row.ExampleMode == ExampleMode.Fixed))
                    {
                        entry.ExampleMode = row.ExampleMode;
                        entry.SampleBlock = row.SampleBlock;
                        entry.SampleScale = row.Scale;
                    }
                    else if (HasApprovedVariant(row, entry))
                    {
                        entry.SourceDisplay = row.SourceDisplay;
                        entry.SourceAppearance = entry.SampleIdentity = row.SourceAppearance;
                        entry.SampleBlock = row.SampleBlock;
                        entry.SampleScale = row.Scale;
                    }
                    else if (SameOpaqueLine(row, entry))
                    {
                        // bij herbouw de lijn opnieuw uit de bron tekenen
                        entry.SourceAppearance = row.SourceAppearance;
                        entry.SampleIdentity = row.Appearance;
                    }
                }
                output.Add(entry); used.Add(entry);
            }
            else if (candidates.Length > 0)
            {
                var retained = row.RetainedEntry(); retained.MissingSource = false;
                retained.SourceNotice = "De bron is gesplitst of samengevoegd. Kies het juiste voorbeeld in Overzicht. Tot die tijd blijft de vorige regel staan.";
                output.Add(retained);
                notices.Add(new("Bronkeuze nodig", row.Description, retained.SourceNotice));
            }
        }
        // alleen bij een bewuste wijziging aan de samenstelling
        if (!refresh)
        {
            foreach (var entry in entries.Where(e => (e.IsManual || e.IsBlank) && !e.Retained && !used.Contains(e)))
            {
                entry.ApprovedRowId = "";
                output.Add(entry);
                used.Add(entry);
            }
        }
        var proposals = entries.Where(e => !used.Contains(e) && !e.Retained).ToArray();
        notices.AddRange(proposals.Select(e => new LegendChange("Voorstel", e.DisplayDescription,
            LegendUpdatePlan.Describe(e))));
        if (refresh && output.All(e => positions.ContainsKey(e.ApprovedRowId)))
            return new(output.OrderBy(e => positions[e.ApprovedRowId]).ToList(), proposals, notices);
        return new(LegendGrouping.Sort(output, definition.Settings), proposals, notices);
    }

    // dezelfde objecten, nu verdeeld over meerdere varianten
    private static bool SameFixedGroup(SavedLegendRow row, IEnumerable<LegendEntry> entries)
    {
        if (row.ExampleMode != ExampleMode.Fixed || row.Manual || row.SampleBlock.Length == 0
            || row.Sources.Count < 2 || row.Sources.Any(s => s.DrawingId.Length == 0 || s.SourceHandle.Length == 0)) return false;
        var remaining = row.Sources.Select(s => (s.DrawingId, s.SourceHandle, s.Status, s.Type)).ToHashSet();
        foreach (var entry in entries)
        {
            if (entry.IsManual || entry.Retained || entry.Status != row.Status || entry.Sources.Count == 0) return false;
            foreach (var s in entry.Sources)
                if (!remaining.Remove((s.DrawingId, s.SourceHandle, s.Status, s.Type))) return false;
        }
        return remaining.Count == 0;
    }

    // bijvoorbeeld de gekozen boomgrootte binnen een samengevoegde regel
    private static bool HasApprovedVariant(SavedLegendRow row, LegendEntry entry) =>
        !entry.Retained && !entry.IsManual && entry.ExampleMode == ExampleMode.FollowSource
        && row.SampleBlock.Length > 0 && row.SourceAppearance.Length > 0 && row.SourceDisplay.Count > 0
        && entry.SourceVariants.Count > 1 && entry.SourceVariants.Contains(row.SourceAppearance)
        && row.SourceDisplay.All(entry.SourceDisplay.Contains) && !LineSampleChanged(row, entry)
        && LegendContinuity.Related(row.Sources, entry.Sources);

    public static bool IsSourceLine(LegendEntry entry) => !entry.IsManual && !entry.Retained
        && entry.ExampleMode == ExampleMode.FollowSource && entry.LayersByType.Count == 1
        && entry.GeometryLayer is not null && SeparationBandProfile.For(entry) is null;

    private static bool LineSampleChanged(SavedLegendRow row, LegendEntry entry)
    {
        if (!IsSourceLine(entry) || row.SourceDisplay.Count != 1) return false;
        if (row.ExampleDisplay.Count > 0 && !row.ExampleDisplay.SequenceEqual(row.SourceDisplay)) return true;
        return entry.CapturedSampleBlock.Length > 0 && entry.CapturedSampleBlock == row.SampleBlock
            && !entry.ExampleDisplay.SequenceEqual(row.SourceDisplay);
    }

    // volledig dekkend, rechtstreeks of via de laag
    private static bool SameOpaqueLine(SavedLegendRow row, LegendEntry entry)
    {
        if (row.Manual || !IsSourceLine(entry) || row.SampleBlock.Length == 0 || entry.SourceVariants.Count != 1
            || row.SourceDisplay.Count != 1 || row.SourceDisplay[0].Transparency != 0
            || !row.SourceDisplay.SequenceEqual(entry.SourceDisplay) || row.SourceAppearance == entry.SourceAppearance) return false;
        static string Opaque(string value) => value.Replace("|ByAlpha:255|", "|ByLayer:0|", StringComparison.Ordinal);
        return Opaque(row.SourceAppearance) == Opaque(entry.SourceAppearance);
    }

    public static bool KeepSavedRow(SavedLegendRow row, LegendEntry entry)
    {
        if (row.SampleBlock.Length == 0 || entry.Retained || entry.IsBlank) return false;
        if (row.Manual != entry.IsManual) return true;
        // een vast voorbeeld kan dezelfde naam hebben als een ander bronobject
        return row.ExampleMode == ExampleMode.Fixed && row.Sources.Count > 0
            && (row.Manual || row.Sources.Any(s => s.Id.StartsWith("GEKOPPELD:", StringComparison.OrdinalIgnoreCase)))
            && !row.Sources.SequenceEqual(entry.Sources);
    }

    public static bool CanKeepDrawing(LegendDefinition legend, IReadOnlyList<LegendEntry> entries)
    {
        var settings = legend.Settings;
        if (!legend.CompositionLocked || legend.Rows.Count != entries.Count || settings.IncludeDate
            || settings.IncludeQuantities || settings.IncludeTotalsRow) return false;

        for (int i = 0; i < entries.Count; i++)
        {
            var row = legend.Rows[i];
            var entry = entries[i];
            if (row.Id != entry.ApprovedRowId || row.Status != entry.Status || row.CustomStatusName != entry.CustomStatusName
                || row.Description != entry.DisplayDescription) return false;
            if (entry.Retained || entry.IsBlank || KeepSavedRow(row, entry)) continue;
            if (row.ExampleMode == ExampleMode.Fixed && row.SampleBlock.Length > 0) continue;
            if (entry.IsManual && settings.ManualEntries.Any(m => m.Link is not null && entry.Element == "EIGEN_" + m.Id))
                return false;
            if (entry.SourceAppearance.Length == 0)
            {
                if (entry.IsManual && entry.ExampleMode == ExampleMode.Fixed) continue;
                return false;
            }
            if (entry.SourceAppearance != row.SourceAppearance || !entry.SourceDisplay.SequenceEqual(row.SourceDisplay)
                || LineSampleChanged(row, entry))
                return false;
        }
        return true;
    }

    // actuele bronobjecten bij ongewijzigde geometrie
    public static void RefreshSources(LegendDefinition legend, IReadOnlyList<LegendEntry> entries, LegendSettings original)
    {
        var changed = new HashSet<string>(StringComparer.Ordinal);
        var rows = new List<SavedLegendRow>();
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var row = legend.Rows[i];
            if (entry.Retained || entry.IsBlank || KeepSavedRow(row, entry) || entry.Sources.Count == 0 || row.Sources.SequenceEqual(entry.Sources)) continue;
            if (KeepSelection(legend, row, entry.Sources)) continue;
            changed.UnionWith(entry.ExclusionKeys);
            changed.Add(LegendSettings.SelectionKey(entry));
            if (!entry.IsManual && row.Sources.Count == 1 && entry.Sources.Count == 1 && row.OrderKey == LegendOrder.Key(entry))
                foreach (var choice in original.RowChoices.Where(c => c.Scope == ChoiceScope.Variant && c.Sources.SequenceEqual(row.Sources)))
                    choice.Sources = entry.Sources.ToList();
            row.Sources = entry.Sources.ToList();
            rows.Add(row);
        }
        if (changed.Count > 0)
        {
            void Refresh(List<SourceRow> previous, List<SourceRow> current)
            {
                var byKey = current.Where(r => changed.Contains(r.SelectionKey)).ToLookup(r => r.SelectionKey);
                foreach (var old in previous.Where(r => byKey.Contains(r.SelectionKey)))
                    old.Sources = new(byKey[old.SelectionKey].First().Sources);
            }
            Refresh(original.SourceRows, legend.Settings.SourceRows);
            Refresh(original.FinalSourceRows, legend.Settings.FinalSourceRows);
            Remember(legend, rows);
        }
        legend.Settings = original;
    }

    public static Func<LegendEntry, string> ApprovalCheck(LegendDefinition definition, IReadOnlyList<LegendEntry> entries)
    {
        var index = new LegendMatches(definition.ApprovedRows, entries);
        var problems = new Dictionary<LegendEntry, string>();
        foreach (var row in definition.ApprovedRows)
        {
            var candidates = index.For(row);
            if (candidates.Count <= 1 || candidates.Any(e => LegendOrder.Key(e) == row.OrderKey)) continue;
            if (definition.Settings.RowChoices.Any(c => c.PreviousRowId == row.Id && entries.Any(e => c.MatchesSource(e, row.Status)))) continue;
            foreach (var entry in candidates)
                problems.TryAdd(entry, $"Kies eerst het voorbeeld voor ‘{row.Description}’ via Overzicht > Bron koppelen.");
        }
        return entry => problems.GetValueOrDefault(entry, "");
    }

    public static void Lock(LegendDefinition definition)
    {
        definition.CompositionLocked = true;
        definition.ApprovedRows = definition.Rows.Select(r => r.Clone()).ToList();
    }

    // de regel zelf is hier de enige bewaarde objectselectie
    private static bool KeepSelection(LegendDefinition legend, SavedLegendRow previous, IReadOnlyList<LegendSource> current)
    {
        if (legend.Scope != LegendScope.Selection || legend.SourceHandles.Count != 0 || previous.Manual
            || legend.Settings.SourceFiles.Count != 0 || legend.Settings.SourceViewportHandles.Count != 0
            || current.Count == 0 || current.Count >= previous.Sources.Count
            || legend.Settings.RowChoices.Any(c => c.PreviousRowId == previous.Id)
            || previous.Sources.Any(s => s.SourceHandle.Length == 0 || s.DrawingId.Length == 0)) return false;
        var known = previous.Sources.Select(s => (s.DrawingId, s.SourceHandle, s.Status, s.Type)).ToHashSet();
        return current.All(s => known.Contains((s.DrawingId, s.SourceHandle, s.Status, s.Type)));
    }

    public static void Remember(LegendDefinition definition, IReadOnlyList<SavedLegendRow> rows, bool refresh = false)
    {
        if (!definition.CompositionLocked) return;
        foreach (var row in rows)
        {
            int index = definition.ApprovedRows.FindIndex(r => r.Id == row.Id);
            if (index >= 0)
            {
                var previous = definition.ApprovedRows[index];
                if (refresh && !row.Manual && KeepSelection(definition, previous, row.Sources))
                    row.Sources = new(previous.Sources);
                definition.ApprovedRows[index] = row.Clone();
            }
            else if (row.Manual) definition.ApprovedRows.Add(row.Clone());
        }
    }
}
