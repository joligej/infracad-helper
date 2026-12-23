using NlcsLegenda.Core;
using Xunit;

namespace NlcsLegenda.Core.Tests;

public class XrefChoiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwitchingAllRemovesSavedExceptions(bool included)
    {
        var settings = new LegendSettings { IncludeXrefLayers = !included };
        settings.XrefInclusion["KLIC"] = !included;
        settings.XrefInclusion["SITUATIE|KLIC"] = !included;
        settings.SetAllXrefs(included);
        Assert.Equal(included, settings.IsXrefIncluded("KLIC"));
        Assert.Equal(included, settings.IsXrefIncluded("SITUATIE|KLIC"));
        Assert.Equal(included, settings.IsXrefIncluded("NIEUWE XREF"));
        Assert.Empty(settings.XrefInclusion);
    }

    [Fact]
    public void ExcludedParentCannotLeakGrandchild()
    {
        var settings = new LegendSettings { IncludeXrefLayers = true };
        settings.XrefInclusion["SITUATIE|KLIC"] = false;
        settings.XrefInclusion["SITUATIE|KLIC|GAS"] = true;
        Assert.True(settings.IsXrefIncluded("SITUATIE"));
        Assert.False(settings.IsXrefIncluded("SITUATIE|KLIC"));
        Assert.False(settings.IsXrefIncluded("SITUATIE|KLIC|GAS"));
        Assert.True(settings.IsXrefIncluded("SITUATIE|WEGEN"));
    }

    [Fact]
    public void KeepOwnChoicesDropsOnlyAutomaticXrefs()
    {
        var settings = new LegendSettings { IncludeXrefLayers = true };
        settings.XrefInclusion["WEGEN"] = true;
        settings.XrefInclusion["RIOOL"] = true;
        settings.XrefInclusion["RIOOL|KLIC"] = false;
        settings.XrefInclusion["TIJDELIJK LOS"] = true;
        settings.XrefInclusion["KADASTER"] = false;
        var names = Enumerable.Range(1, 19).Select(i => $"BLAD-{i}")
            .Concat(new[] { "wegen", "Wegen", "Riool", "Kadaster" });
        var selection = new XrefSelection(names, settings);
        Assert.Equal(21, selection.IncludedCount);
        Assert.Equal(19, selection.AutomaticCount);

        selection.KeepOwnChoices();
        Assert.Equal(2, selection.IncludedCount);
        Assert.Equal(0, selection.AutomaticCount);
        Assert.True(settings.IsXrefIncluded("BLAD-1"));
        selection.ApplyTo(settings);
        Assert.True(settings.IsXrefIncluded("wegen"));
        Assert.True(settings.IsXrefIncluded("riool"));
        Assert.True(settings.IsXrefIncluded("tijdelijk los"));
        Assert.False(settings.IsXrefIncluded("RIOOL|KLIC"));
        Assert.False(settings.IsXrefIncluded("BLAD-1"));
        Assert.False(settings.IsXrefIncluded("nieuw"));
        Assert.Equal(5, settings.XrefInclusion.Count);
    }

    [Fact]
    public void OpeningAndSavingPreservesTheGeneralChoice()
    {
        var settings = new LegendSettings { IncludeXrefLayers = true };
        settings.XrefInclusion["KLIC"] = false;
        string original = settings.ToJson();
        var selection = new XrefSelection(new[] { "KLIC", "WEGEN" }, settings);
        selection.ApplyTo(settings);
        Assert.Equal(original, settings.ToJson());
        Assert.True(settings.IsXrefIncluded("RIOOL"));
    }

    [Fact]
    public void EditingOneXrefKeepsTheOthersButExcludesNewOnesByDefault()
    {
        var settings = new LegendSettings { IncludeXrefLayers = true };
        var selection = new XrefSelection(new[] { "KLIC", "WEGEN" }, settings);
        selection.SetIncluded("KLIC", false);
        Assert.False(selection.IncludeNew);
        Assert.True(settings.IsXrefIncluded("KLIC"));
        Assert.True(settings.IncludeXrefLayers);
        selection.ApplyTo(settings);
        Assert.False(settings.IsXrefIncluded("KLIC"));
        Assert.True(settings.IsXrefIncluded("WEGEN"));
        Assert.False(settings.IsXrefIncluded("RIOOL"));
    }

    [Fact]
    public void ExplicitlyIncludingFutureXrefsPreservesUncheckedNames()
    {
        var settings = new LegendSettings();
        var selection = new XrefSelection(new[] { "KLIC", "WEGEN" }, settings) { IncludeNew = true };
        selection.SetIncluded("WEGEN", true);
        selection.ApplyTo(settings);
        Assert.False(settings.IsXrefIncluded("KLIC"));
        Assert.True(settings.IsXrefIncluded("WEGEN"));
        Assert.True(settings.IsXrefIncluded("RIOOL"));
    }
}
