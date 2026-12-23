using NlcsLegenda.Core;
using NlcsLegenda.Plugin;

internal static partial class Program
{
    private static void CheckSourceChoices()
    {
        static LegendEntry Pipe(string label, string handle, NlcsStatus status = NlcsStatus.Bestaand) => new()
        {
            Status = status, Discipline = "WE", Hoofdgroep = "RI", Element = "GWA", Description = label,
            Sources = new[] { new LegendSource(handle, "Riool|GWA", NlcsDrawType.Geometrie, "", status) }
        };
        var a = Pipe("Groen", "A");
        var b = Pipe("Rood", "B");
        var other = Pipe("Blauw", "C");
        var old = new SavedLegendRow { Description = "GWA", Status = a.Status, SampleBlock = "oud",
            Sources = a.Sources.Concat(b.Sources).ToList() }.RetainedEntry();
        int reads = 0;
        using var form = new SourceMatchDialog(old, new[] { a, b, other, Pipe("Nieuw", "D", NlcsStatus.Nieuw), old },
            more: () => { reads++; return new[] { other }; });
        OpenOffscreen(form);
        var grid = Descendants(form).OfType<DataGridView>().Single();
        var search = Descendants(form).OfType<TextBox>().Single();
        var ok = (Button)form.AcceptButton!;
        Check(reads == 0 && grid.RowCount == 2, "Eerst de twee eerdere bronobjecten zonder nieuwe analyse");
        Check(!ok.Enabled && !form.KeepExample, "Geen voorselectie en een bronvolgend voorbeeld blijft bronvolgend");
        grid.Rows[1].Selected = true;
        Check(ok.Enabled && form.Selected == b, "Gekozen bronobject komt overeen met de regel");
        search.Text = "*gro* riool bestaand geometrie";
        Check(grid.RowCount == 1 && !ok.Enabled && form.Selected is null, "Geen koppeling aan een weggefilterde bron");
        search.Text = "onbekende laag";
        Check(grid.RowCount == 0 && !ok.Enabled && Descendants(form).OfType<Label>().Any(l => l.Text == "Geen zoekresultaten"),
            "Zoekopdracht zonder resultaat geeft geen oude keuze terug");
        search.Clear();
        Descendants(form).OfType<CheckBox>().Single(c => c.Text.StartsWith("Alleen")).Checked = false;
        Check(grid.RowCount == 3, "Ook andere bronnen met dezelfde status, zonder bewaarde regels");
        Descendants(form).OfType<Button>().Single(b => b.Text == "Andere bronnen zoeken").PerformClick();
        Check(reads == 1 && grid.RowCount == 1 && ReferenceEquals(grid.Rows[0].Tag, other), "Pas op verzoek ook buiten de oude selectie zoeken");
    }
}
