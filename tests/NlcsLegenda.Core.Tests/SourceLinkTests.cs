using NlcsLegenda.Core;
using Xunit;

namespace NlcsLegenda.Core.Tests;

public class SourceLinkTests
{
    private static LegendEntry Pipe(string drawing, NlcsStatus status = NlcsStatus.Bestaand) => new()
    {
        Status = status, Discipline = "WE", Hoofdgroep = "RI", Element = "GWA", Description = "Riool",
        Sources = new[] { new LegendSource("RIOOL:A", "RIOOL|GWA", NlcsDrawType.Geometrie, "", status)
            { DrawingId = drawing, SourceHandle = "A" } }
    };

    [Fact]
    public void ReplacingAChoiceKeepsOnlyTheLastPlacementLinked()
    {
        var first = Pipe("bron:1");
        var second = Pipe("bron:2");
        var old = new SavedLegendRow { Description = "Leiding", Status = first.Status, SampleBlock = "oud",
            Sources = first.Sources.Concat(second.Sources).ToList() };
        var legend = new LegendDefinition { Rows = { old } };
        LegendComposition.Lock(legend);
        LegendContinuity.LinkRow(legend.Settings, old.RetainedEntry(), first, keepExample: true);
        LegendContinuity.LinkRow(legend.Settings, old.RetainedEntry(), second, keepExample: false);
        var choice = Assert.Single(legend.Settings.RowChoices, c => c.PreviousRowId == old.Id);
        Assert.False(choice.Matches(first));
        Assert.True(choice.Matches(second));
        Assert.Equal(ExampleMode.FollowSource, choice.Mode);
        var result = LegendComposition.Apply(legend, new[] { old.RetainedEntry(), first, second }, refresh: true);
        Assert.Same(second, Assert.Single(result.Entries));
        Assert.Same(first, Assert.Single(result.Proposals));
        Assert.Equal("Leiding", second.DisplayDescription);
    }

    [Fact]
    public void MissingChoiceDoesNotSwitchToAnIdenticalLineFromAnotherDrawing()
    {
        var chosen = Pipe("bron:1");
        var other = Pipe("bron:2");
        var old = new SavedLegendRow { Description = "GWA", Status = chosen.Status, OrderKey = LegendOrder.Key(chosen),
            Sources = chosen.Sources.ToList(), SampleBlock = "oud", CustomStatusName = "Te handhaven" };
        var legend = new LegendDefinition { Rows = { old } };
        LegendComposition.Lock(legend);
        LegendContinuity.LinkRow(legend.Settings, old.RetainedEntry(), chosen, keepExample: false);
        var saved = old.RetainedEntry();
        var result = LegendComposition.Apply(legend, new[] { other, saved }, refresh: true);
        Assert.Same(saved, Assert.Single(result.Entries));
        Assert.Same(other, Assert.Single(result.Proposals));
        Assert.Empty(LegendComposition.Apply(legend, new[] { other }).Entries);
        var restored = LegendComposition.Apply(legend, new[] { other, chosen });
        Assert.Same(chosen, Assert.Single(restored.Entries));
        Assert.Equal("Te handhaven", chosen.CustomStatusName);
    }

    [Fact]
    public void AutomaticCompositionKeepsTheRowIdAfterRelinking()
    {
        var entry = Pipe("bron:1");
        var old = new SavedLegendRow { Status = entry.Status, SampleBlock = "oud", Scale = 500 };
        var legend = new LegendDefinition { Rows = { old } };
        LegendContinuity.LinkRow(legend.Settings, old.RetainedEntry(), entry, keepExample: true);
        var result = LegendComposition.Apply(legend, new[] { entry });
        Assert.Equal(old.Id, Assert.Single(result.Entries).ApprovedRowId);
        Assert.Equal(500, Assert.Single(legend.Settings.RowChoices).ExampleScale);
    }

    [Fact]
    public void MergedSourcesDoNotTakeTheLastRowId()
    {
        var first = Pipe("bron:1");
        var second = Pipe("bron:2");
        var legend = new LegendDefinition();
        foreach (var pipe in new[] { first, second })
        {
            var row = new SavedLegendRow { Status = pipe.Status, SampleBlock = "oud" };
            legend.Rows.Add(row);
            LegendContinuity.LinkRow(legend.Settings, row.RetainedEntry(), pipe, keepExample: false);
        }
        var merged = new LegendEntry
        {
            Discipline = "WE", Hoofdgroep = "RI", Element = "GWA", Description = "Riool",
            Status = first.Status, Sources = first.Sources.Concat(second.Sources).ToArray()
        };
        var result = LegendComposition.Apply(legend, new[] { merged });
        Assert.Empty(Assert.Single(result.Entries).ApprovedRowId);
    }

    [Fact]
    public void ExistingLinkCannotBeTakenByAnotherRowOrChangedToAnotherStatus()
    {
        var entry = Pipe("bron:1");
        var settings = new LegendSettings();
        var saved = new SavedLegendRow { Status = entry.Status, SampleBlock = "oud" };
        var other = new SavedLegendRow { Status = entry.Status };
        LegendContinuity.LinkRow(settings, saved.RetainedEntry(), entry, keepExample: true);
        Assert.Throws<InvalidOperationException>(() => LegendContinuity.LinkRow(settings, other.RetainedEntry(), entry, false));
        Assert.Throws<InvalidOperationException>(() => LegendContinuity.LinkRow(settings, saved.RetainedEntry(), Pipe("bron:2", NlcsStatus.Nieuw), false));
        var link = Assert.Single(settings.RowChoices);
        Assert.Equal(saved.Id, link.PreviousRowId);
        Assert.Equal("oud", link.Example);
    }
}
