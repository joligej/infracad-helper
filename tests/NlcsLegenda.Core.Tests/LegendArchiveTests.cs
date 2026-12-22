using NlcsLegenda.Core;
using Xunit;

namespace NlcsLegenda.Core.Tests;

public class LegendArchiveTests
{
    private static LegendSource Pipe(string handle) =>
        new("RIOOL:" + handle, "Riool|N-WE-RI-GWA-G", NlcsDrawType.Geometrie, "", NlcsStatus.Nieuw)
        { DrawingId = "riool", SourceHandle = handle };

    [Fact]
    public void SharedSources_KeepIndependentChoices()
    {
        var source = Pipe("A3");
        var first = new LegendDefinition
        {
            Name = "Situatie", GroupName = LegendRegistry.NewGroupName(), SourceStamp = "A123",
            Rows = { new SavedLegendRow { Sources = { source }, Description = "GWA-riool", SampleBlock = "NLCS_ROW_1" } }
        };
        first.Settings.SourceFiles.Add(Path.GetFullPath("Riool.dwg"));
        first.Settings.ManualEntryOrder.Add("riool");
        first.Settings.RowChoices.Add(new RowChoice { Sources = { source }, Excluded = true });
        first.Settings.ManualEntries.Add(new ManualEntry { Description = "Eigen lijn", Layer = "0", LinkedSources = { source } });
        first.Settings.SourceRows.Add(SourceRow.From(first.Settings.ManualEntries[0].ToLegendEntry()));
        first.Settings.FinalSourceRows.Add(first.Settings.SourceRows[0].Clone());
        LegendComposition.Lock(first);
        var second = first.Clone();
        second.Id = Guid.NewGuid().ToString("N");
        second.GroupName = LegendRegistry.NewGroupName();
        second.Settings.RowChoices[0].Excluded = false;
        var registry = new LegendRegistry { Legends = { first, second } };
        registry.Normalize();
        var data = LegendArchive.Pack(registry);
        var saved = LegendArchive.Unpack(data);
        Assert.Equal(registry.ToJson(), saved.ToJson());
        Assert.Equal(data, LegendArchive.Pack(saved));
        var sources = saved.Legends.SelectMany(LegendArchive.Sources).ToArray();
        Assert.Equal(12, sources.Length);
        Assert.All(sources, item => Assert.Same(sources[0], item));
        saved.Legends[0].Settings.SourceFiles.Clear();
        saved.Legends[0].Rows[0].Sources.Clear();
        Assert.Single(saved.Legends[1].Settings.SourceFiles);
        Assert.Single(saved.Legends[0].ApprovedRows[0].Sources);
        Assert.Single(saved.Legends[1].Rows[0].Sources);
    }

    [Fact]
    public void ReplacedPipe_UpdatesLinksWithoutChangingTheApprovedExample()
    {
        LegendEntry Entry(string handle, string appearance) => new()
        {
            Status = NlcsStatus.Nieuw, Discipline = "WE", Hoofdgroep = "RI", Element = "GWA",
            Description = "GWA", Sources = new[] { Pipe(handle) }, SourceAppearance = appearance, RenderIdentity = appearance
        };
        var old = Entry("A3", "rood");
        var row = new SavedLegendRow
        {
            Description = "Vrijvervalriool", Status = old.Status, OrderKey = LegendOrder.Key(old),
            SampleBlock = "NLCS_ROW_1", Sources = old.Sources.ToList(), SourceAppearance = old.SourceAppearance
        };
        var legend = new LegendDefinition { Rows = { row } };
        legend.Settings.RowChoices.Add(new RowChoice { Sources = old.Sources.ToList(), Description = row.Description });
        legend.Settings.ManualEntryOrder.Add(row.OrderKey);
        legend.Settings.SourceRows.Add(SourceRow.From(old));
        legend.Settings.FinalSourceRows.Add(SourceRow.From(old));
        LegendComposition.Lock(legend);
        var initial = legend.Settings.Clone();
        var replacement = Entry("B7", "rood");
        var proposal = Entry("C1", "blauw");
        var candidates = new[] { replacement, proposal };
        LegendContinuity.Reconcile(legend.Settings, candidates, false);
        LegendContinuity.Reconcile(legend.Settings, candidates, true);
        var result = LegendComposition.Apply(legend, candidates, refresh: true);
        Assert.True(LegendComposition.CanKeepDrawing(legend, result.Entries));
        LegendComposition.RefreshSources(legend, result.Entries, initial);

        var data = LegendArchive.Pack(new LegendRegistry { Legends = { legend } });
        var saved = Assert.Single(LegendArchive.Unpack(data).Legends);
        Assert.Equal("NLCS_ROW_1", Assert.Single(saved.Rows).SampleBlock);
        Assert.Equal("Vrijvervalriool", Assert.Single(saved.ApprovedRows).Description);
        Assert.Equal(row.OrderKey, Assert.Single(saved.Settings.ManualEntryOrder));
        Assert.All(LegendArchive.Sources(saved), source => Assert.Equal(Pipe("B7"), source));
        var updated = Entry("B7", "groen");
        Assert.True(Assert.Single(saved.Settings.RowChoices).Matches(updated));
        var next = LegendComposition.Apply(saved, new[] { updated }, refresh: true);
        Assert.Same(updated, Assert.Single(next.Entries));
        Assert.False(LegendComposition.CanKeepDrawing(saved, next.Entries));
    }

    [Fact]
    public void SameHandle_DifferentAppearanceOrDrawing()
    {
        var source = Pipe("12");
        var row = new SavedLegendRow { Sources = { source, source with { Layer = "anders" },
            source with { Symbol = "boom" }, source with { DrawingId = "tweede" },
            source with { Type = NlcsDrawType.Vlak }, source with { Status = NlcsStatus.Bestaand } } };
        var registry = new LegendRegistry { Legends = { new LegendDefinition { Rows = { row } } } };
        var saved = LegendArchive.Unpack(LegendArchive.Pack(registry));
        Assert.Equal(row.Sources, saved.Legends.Single().Rows.Single().Sources);
    }

    [Fact]
    public void DamagedArchive_CannotBecomeAnEmptyRegistry()
    {
        var bytes = LegendArchive.Pack(new LegendRegistry());
        Assert.Throws<InvalidDataException>(() => LegendArchive.Unpack(bytes[..^1]));
        Assert.Throws<InvalidDataException>(() => LegendArchive.Unpack(bytes[..14]));
        bytes[4] ^= 1;
        Assert.Throws<InvalidDataException>(() => LegendArchive.Unpack(bytes));
        bytes[4] ^= 1;
        bytes[^1] ^= 1;
        Assert.Throws<InvalidDataException>(() => LegendArchive.Unpack(bytes));
    }

    [Fact]
    public void IndexedMatches_AgreeWithPairwiseComparison()
    {
        var pipe = Pipe("33");
        var sources = new[] { pipe, Pipe("34"), pipe with { Id = "ANDERS:33" },
            pipe with { DrawingId = "" }, pipe with { DrawingId = "andere tekening" },
            pipe with { Status = NlcsStatus.Bestaand }, pipe with { Type = NlcsDrawType.Vlak } };
        var rows = sources.Select(s => new SavedLegendRow { Sources = { s } }).ToList();
        var entries = sources.Select(s => new LegendEntry
        {
            Status = s.Status, Discipline = "WE", Hoofdgroep = "RI", Element = "GWA",
            Description = "GWA", Sources = new[] { s }
        }).ToList();
        var matches = new LegendMatches(rows, entries);
        foreach (var row in rows)
            Assert.Equal(entries.Where(e => LegendComposition.Matches(row, e)), matches.For(row));
        foreach (var entry in entries)
            Assert.True(rows.Where(r => LegendComposition.Matches(r, entry)).ToHashSet().SetEquals(matches.For(entry)));
    }
}
