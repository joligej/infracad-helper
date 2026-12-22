namespace NlcsLegenda.Core;

public sealed class LegendMatches
{
    private readonly Dictionary<SavedLegendRow, List<LegendEntry>> _entries = new();
    private readonly Dictionary<LegendEntry, List<SavedLegendRow>> _rows = new();

    private readonly record struct Key(string Id, NlcsStatus Status, NlcsDrawType Type);

    public LegendMatches(IEnumerable<SavedLegendRow> previous, IEnumerable<LegendEntry> current, bool manual = true)
    {
        var byObject = new Dictionary<Key, List<SavedLegendRow>>();
        var byId = new Dictionary<Key, List<SavedLegendRow>>();
        var legacy = new Dictionary<Key, List<SavedLegendRow>>();
        var byOrder = previous.ToLookup(r => r.OrderKey);
        var byRow = previous.ToLookup(r => r.Id);
        var own = manual ? previous.Where(r => r.Manual).ToArray() : Array.Empty<SavedLegendRow>();

        static void Add(Dictionary<Key, List<SavedLegendRow>> index, Key key, SavedLegendRow row)
        {
            if (!index.TryGetValue(key, out var matches)) index[key] = matches = new();
            if (matches.Count == 0 || matches[^1] != row) matches.Add(row);
        }
        foreach (var row in previous)
        {
            foreach (var source in row.Sources)
            {
                var id = new Key(source.Id, source.Status, source.Type);
                Add(byId, id, row);
                if (source.DrawingId.Length == 0) Add(legacy, id, row);
                foreach (string key in source.IdentityKeys) Add(byObject, id with { Id = key }, row);
            }
        }

        foreach (var entry in current)
        {
            var found = new HashSet<SavedLegendRow>(byOrder[LegendOrder.Key(entry)]);
            if (manual) found.UnionWith(byRow[entry.ApprovedRowId]);
            if (entry.Retained && entry.Element.StartsWith("BEWAARD_", StringComparison.Ordinal))
                found.UnionWith(byRow[entry.Element["BEWAARD_".Length..]]);
            if (entry.IsManual && entry.Element.StartsWith("EIGEN_", StringComparison.Ordinal))
                found.UnionWith(byRow[entry.Element["EIGEN_".Length..]]);
            if (entry.IsManual)
                foreach (var row in own)
                    if (LegendComposition.SameManualRow(row.OrderKey, entry)) found.Add(row);
            foreach (var source in entry.Sources)
            {
                var id = new Key(source.Id, source.Status, source.Type);
                if ((source.DrawingId.Length == 0 ? byId : legacy).TryGetValue(id, out var old)) found.UnionWith(old);
                foreach (string key in source.IdentityKeys)
                    if (byObject.TryGetValue(id with { Id = key }, out var rows)) found.UnionWith(rows);
            }
            _rows[entry] = found.ToList();
            foreach (var row in found)
            {
                if (!_entries.TryGetValue(row, out var matches)) _entries[row] = matches = new();
                matches.Add(entry);
            }
        }
    }

    public IReadOnlyList<LegendEntry> For(SavedLegendRow row) =>
        _entries.TryGetValue(row, out var entries) ? entries : Array.Empty<LegendEntry>();

    public IReadOnlyList<SavedLegendRow> For(LegendEntry entry) => _rows[entry];
}
