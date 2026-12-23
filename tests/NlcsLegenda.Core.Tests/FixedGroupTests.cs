using NlcsLegenda.Core;
using Xunit;

namespace NlcsLegenda.Core.Tests;

public class FixedGroupTests
{
    [Theory]
    [InlineData(ExampleMode.Fixed, "B", true)]
    [InlineData(ExampleMode.Fixed, "C", false)]
    [InlineData(ExampleMode.FollowSource, "B", false)]
    public void KeepOnlyTheOriginalFixedGroup(ExampleMode mode, string second, bool same)
    {
        static LegendSource Source(string handle) => new("bron:" + handle, "bron|leiding", NlcsDrawType.Geometrie, "", NlcsStatus.Nieuw)
            { DrawingId = "bron:1", SourceHandle = handle };
        static LegendEntry Pipe(params string[] handles) => new()
        {
            Status = NlcsStatus.Nieuw, Discipline = "WE", Hoofdgroep = "RI", Element = "GWA",
            Description = "GWA", Sources = handles.Select(Source).ToArray()
        };
        var row = new SavedLegendRow { Sources = { Source("A"), Source("B"), Source("D") },
            SampleBlock = "detail", ExampleMode = mode, Status = NlcsStatus.Nieuw, Description = "Kruising" };
        var legend = new LegendDefinition { Rows = { row } };
        LegendComposition.Lock(legend);
        var result = LegendComposition.Apply(legend, new[] { Pipe("A"), Pipe(second, "D") }, refresh: true);
        var kept = Assert.Single(result.Entries);
        Assert.Equal(row.Id, kept.ApprovedRowId);
        Assert.Equal("detail", kept.SampleBlock);
        Assert.False(kept.MissingSource);
        Assert.Equal(same, result.Notices.Count == 0);
        Assert.Equal(same ? 0 : 2, result.Proposals.Count);
    }
}
