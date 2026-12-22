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
        if (!definition.CompositionLocked) return new(entries, Array.Empty<LegendEntry>(), Array.Empty<LegendChange>());
        var approved = definition.ApprovedRows;
        var positions = definition.Rows.Select((r, i) => (r.Id, i)).DistinctBy(p => p.Id).ToDictionary(p => p.Id, p => p.i);
        var matches = new LegendMatches(approved, entries);
        var output = new List<LegendEntry>(); var used = new HashSet<LegendEntry>(); var notices = new List<LegendChange>();
        foreach (var row in approved)
        {
            var chosen = definition.Settings.RowChoices.Where(c => c.PreviousRowId == row.Id).ToArray();
            var explicitCandidates = chosen.Length == 0 ? Array.Empty<LegendEntry>() : entries.Where(e => chosen.Any(c => c.Matches(e))).ToArray();
            var candidates = explicitCandidates.Length > 0 ? explicitCandidates : matches.For(row).ToArray();
            if (explicitCandidates.Length == 0)
            {
                candidates = candidates.Where(e => (!e.Retained || e.ApprovedRowId == row.Id)
                    && (!refresh || e.Status == row.Status)).ToArray();
                var linked = candidates.Where(e => e.IsManual && e.Element == "EIGEN_" + row.Id).ToArray();
                if (linked.Length == 1) candidates = linked;
            }
            var exact = candidates.Where(e => LegendOrder.Key(e) == row.OrderKey).ToArray();
            if (exact.Length == 1) candidates = exact;
            if (candidates.Length == 1 && !used.Contains(candidates[0]))
            {
                var entry = candidates[0]; entry.ApprovedRowId = row.Id;
                if (refresh)
                {
                    if (row.Description.Length > 0) entry.ApprovedDescription = row.Description;
                    entry.CustomStatusName = row.CustomStatusName;
                    if (row.ExampleMode == ExampleMode.Fixed && row.SampleBlock.Length > 0)
                    {
                        entry.ExampleMode = ExampleMode.Fixed;
                        entry.SampleBlock = row.SampleBlock;
                        entry.SampleScale = row.Scale;
                    }
                }
                output.Add(entry); used.Add(entry);
            }
            else if (candidates.Length > 0)
            {
                var retained = row.RetainedEntry(); retained.MissingSource = false;
                retained.SourceNotice = "Vaste regel: de bron is gesplitst of gecombineerd. Kies het juiste bronvoorbeeld; de vorige regel blijft staan.";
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
            "Niet toegevoegd: de samenstelling staat vast. " + LegendUpdatePlan.Describe(e))));
        if (refresh && output.All(e => positions.ContainsKey(e.ApprovedRowId)))
            return new(output.OrderBy(e => positions[e.ApprovedRowId]).ToList(), proposals, notices);
        return new(LegendGrouping.Sort(output, definition.Settings), proposals, notices);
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
            if (entry.Retained || entry.IsBlank) continue;
            if (row.ExampleMode == ExampleMode.Fixed && row.SampleBlock.Length > 0) continue;
            if (entry.IsManual && settings.ManualEntries.Any(m => m.Link is not null && entry.Element == "EIGEN_" + m.Id))
                return false;
            if (entry.SourceAppearance.Length == 0)
            {
                if (entry.IsManual && entry.ExampleMode == ExampleMode.Fixed) continue;
                return false;
            }
            if (entry.SourceAppearance != row.SourceAppearance || !entry.SourceDisplay.SequenceEqual(row.SourceDisplay))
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
            if (entry.Retained || entry.IsBlank || entry.Sources.Count == 0 || row.Sources.SequenceEqual(entry.Sources)) continue;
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
                foreach (var old in previous.Where(r => changed.Contains(r.SelectionKey)))
                    if (byKey[old.SelectionKey].FirstOrDefault() is { } updated)
                        old.Sources = new(updated.Sources);
            }
            Refresh(original.SourceRows, legend.Settings.SourceRows);
            Refresh(original.FinalSourceRows, legend.Settings.FinalSourceRows);
            Remember(legend, rows);
        }
        legend.Settings = original;
    }

    public static string ApprovalProblem(LegendDefinition definition, LegendEntry proposal, IReadOnlyList<LegendEntry> entries)
    {
        foreach (var row in definition.ApprovedRows.Where(r => Matches(r, proposal)))
        {
            var candidates = entries.Where(e => Matches(row, e)).ToArray();
            bool chosen = definition.Settings.RowChoices.Any(c => c.PreviousRowId == row.Id && entries.Any(c.Matches));
            if (candidates.Length > 1 && !candidates.Any(e => LegendOrder.Key(e) == row.OrderKey) && !chosen)
                return "Koppel eerst de bestaande regel '" + row.Description + "' via Overzicht > Bron koppelen aan het juiste voorbeeld. Keur daarna eventuele extra regels goed.";
        }
        return "";
    }

    public static void Lock(LegendDefinition definition)
    {
        definition.CompositionLocked = true;
        definition.ApprovedRows = definition.Rows.Select(r => r.Clone()).ToList();
    }

    public static void Remember(LegendDefinition definition, IReadOnlyList<SavedLegendRow> rows)
    {
        if (!definition.CompositionLocked) return;
        foreach (var row in rows)
        {
            int index = definition.ApprovedRows.FindIndex(r => r.Id == row.Id);
            if (index >= 0) definition.ApprovedRows[index] = row.Clone();
            else if (row.Manual) definition.ApprovedRows.Add(row.Clone());
        }
    }
}
