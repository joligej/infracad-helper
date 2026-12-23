using NlcsLegenda.Core;
using NlcsLegenda.Plugin;

internal static partial class Program
{
    internal static LegendDefinition[] ExampleLegends() => new[]
    {
        "0050 – Wegen", "0051 – Riolering", "0052 – Ondergrondse infra", "0053 – Bestaande situatie",
        "0060 – Overzicht", "0061 – Putdetail", "0062 – Dwarsprofielen"
    }.Select((name, i) => new LegendDefinition
    {
        Name = name, CompositionLocked = i != 3,
        Settings = new LegendSettings { Scale = i == 4 ? 1000 : 500, PaperSpace = i > 4 },
        Rows = Enumerable.Range(1, 21 - i * 2).Select(_ => new SavedLegendRow()).ToList()
    }).ToArray();

    internal static string SourceName(LegendDefinition legend) => legend.Settings.PaperSpace ? "eigen regels" : "2 kaartvensters";

    private static void CheckLegendList()
    {
        var legends = ExampleLegends();
        using var form = new LegendListDialog(legends, SourceName);
        OpenOffscreen(form);
        var grid = Descendants(form).OfType<DataGridView>().Single();
        var search = Descendants(form).OfType<TextBox>().Single();
        Check(grid.RowCount == legends.Length, "alle legenda’s in beheer");
        search.Text = "*put* papier";
        Check(grid.RowCount == 1 && form.Selected == legends[5], "zoeken op naam en ruimte");
        search.Clear();
        Check(form.Selected == legends[5], "gekozen legenda blijft geselecteerd");
        search.Text = "onbekend";
        Check(form.Selected is null && !((Button)form.AcceptButton!).Enabled, "geen actie op verborgen legenda");
        search.Text = "vrij 500";
        var update = Descendants(form).OfType<Button>().Single(b => b.Text == "Bijwerken");
        update.PerformClick();
        Check(form.Command == "Bijwerken" && form.Selected == legends[3], "bijwerken van de gefilterde legenda");
    }

    private static void CheckProposalFilters()
    {
        CheckLegendList();
        var legend = new LegendDefinition { Name = "Situatie", CompositionLocked = true };
        var entries = new[] { Entry("Waterleiding"), Entry("Gasleiding"), Entry("GWA-put") };
        using var form = new CompositionDialog(legend, entries, e => e == entries[1] ? "Bron koppelen" : "");
        OpenOffscreen(form);
        var grid = Descendants(form).OfType<DataGridView>().Single();
        var search = Descendants(form).OfType<TextBox>().Single();
        grid.Rows[0].Cells[0].Value = true;
        search.Text = "*put*";
        grid.Rows[2].Cells[0].Value = true;
        Check(!grid.Rows[0].Visible && grid.Rows[2].Visible && form.Approved.Count == 2, "zoeken behoudt goedgekeurde voorstellen");
        search.Clear();
        Check(grid.Rows[1].Cells[0].ReadOnly && form.Approved.SequenceEqual(new[] { entries[0], entries[2] }), "bronkeuze nodig vóór goedkeuring");
        var locked = Descendants(form).OfType<CheckBox>().Single();
        locked.Checked = false;
        Check(!grid.Visible && form.Approved.Count == 0, "bij vrijgeven geen verborgen goedkeuringen");
        locked.Checked = true;
        Check(grid.Visible && form.Approved.Count == 2, "vinkjes blijven bij wisselen bewaard");

        var changes = Enumerable.Range(1, 308).Select(i => new LegendChange("Voorstel", "Regel " + i, "KLIC"))
            .Append(new LegendChange("Bronkeuze nodig", "Bebouwing", "Kadaster")).ToArray();
        using var preview = new UpdatePreviewDialog("Situatie", changes);
        OpenOffscreen(preview);
        var category = Descendants(preview).OfType<ComboBox>().Single();
        grid = Descendants(preview).OfType<DataGridView>().Single();
        search = Descendants(preview).OfType<TextBox>().Single();
        Check(grid.RowCount == 309, "voorvertoning begint met de hele lijst");
        category.SelectedIndex = 1;
        Check(grid.RowCount == 1 && Equals(grid.Rows[0].Cells[1].Value, "Bebouwing"), "filter op bronkeuze");
        search.Text = "klic *308";
        Check(grid.RowCount == 0, "zoekterm en filter samen");
        category.SelectedIndex = 0;
        Check(grid.RowCount == 1 && Equals(grid.Rows[0].Cells[1].Value, "Regel 308"), "opnieuw zoeken in alle regels");
        search.Clear();
        Check(grid.RowCount == changes.Length, "hele lijst na wissen zoekterm");
    }
}
