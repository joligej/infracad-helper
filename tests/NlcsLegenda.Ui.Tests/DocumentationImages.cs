using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using NlcsLegenda.Core;
using NlcsLegenda.Plugin;

internal static class DocumentationImages
{
    public static void Write(string directory)
    {
        Directory.CreateDirectory(directory);
        var settings = new LegendSettings { Scale = 500, IncludeQuantities = true, SortMode = LegendSortMode.Handmatig };
        settings.Klic.Columns.Clear();
        settings.ManualEntryOrder = new();
        var entries = new[] {
            Entry("B-WE-KL-WATER-G", "Waterleiding", NlcsDrawType.Geometrie, 164, "KLIC"),
            Entry("B-WE-KL-DATA-G", "Datakabel", NlcsDrawType.Geometrie, 208, "KLIC"),
            Entry("B-WE-KL-GAS-G", "Gasleiding", NlcsDrawType.Geometrie, 92, "KLIC"),
            Entry("N-WE-VH-OPENVERHARDING_BETONSTRAATSTEEN-A", "Betonstraatsteen", NlcsDrawType.Arcering, 846),
            Entry("N-WE-VH-OPENVERHARDING_TEGEL-A", "Betontegel", NlcsDrawType.Arcering, 324),
            Entry("N-WE-VH-KANTOPSLUITING_TROTTOIRBAND-G", "Trottoirband", NlcsDrawType.Geometrie, 156),
            Entry("N-WE-GR-GRAS-V", "Gras", NlcsDrawType.Vlakvulling, 610),
            Entry("N-WE-GR-BOOM-S", "Boom", NlcsDrawType.Symbool, 12),
            Entry("N-WE-IE-MEUBILAIR_AFVALBAK-S", "Afvalbak", NlcsDrawType.Symbool, 4),
            Entry("N-WE-OV-LICHTMAST-S", "Lichtmast", NlcsDrawType.Symbool, 8)
        };
        settings.ManualEntryOrder = LegendOrder.Remember(Array.Empty<string>(), entries);
        var legend = new OverviewLegend { Id = "demo", Name = "Inrichting – demonstratie", Settings = settings, Entries = entries };
        using (var form = new OverviewDialog(new[] { legend }, _ => null, _ => entries))
            Capture(form, directory, "overzicht.png", new Size(1180, 650));
        string[] pages = { "instellingen", "bronnen", "samenvoegen", "opmaak", "teksten", "hoeveelheden", "schaalbalk", "maten" };
        for (int page = 0; page < pages.Length; page++)
        {
            using var form = new SettingsDialog(settings.Clone(), "Legenda: Inrichting – demonstratie",
                composition: Array.Empty<EntryCheckItem>(), xrefNames: new[] { "KLIC", "ONDERGROND" }, sourcePicker: (_, _) => { });
            Capture(form, directory, pages[page] + ".png", new Size(840, 650), f =>
                Descendants(f).OfType<TabControl>().Single().SelectedIndex = page);
        }
        var checks = entries.Select(e => new EntryCheckItem(LegendSettings.EntryKey(e), e.Description,
            e.Status.DisplayName(), string.Join(" ", e.SourceLayers.Select(s => s.SourceLayerName)))).ToArray();
        using (var form = new XrefInclusionDialog(new[] { "KLIC", "ONDERGROND", "SIT-NW-WEGEN", "SIT-NW-RIOOL" },
            new LegendSettings { IncludeXrefLayers = true, XrefInclusion = new() { ["KLIC"] = true, ["SIT-NW-RIOOL"] = false } }))
            Capture(form, directory, "xrefs.png", new Size(540, 340));
        using (var form = new LegendManageDialog(checks, new LegendSettings(), new[] {
            new ManualEntry { Layer = "PROJECT_GRENS", Description = "Werkgrens", Type = NlcsDrawType.Geometrie } }, allowPicking: true))
            Capture(form, directory, "samenstellen.png", new Size(840, 600), f =>
                Descendants(f).OfType<TextBox>().Single().Text = "-kl-");
        using (var form = new RowChoiceDialog(entries[7]))
            Capture(form, directory, "regel-aanpassen.png", new Size(650, 420));
        using (var form = new UpdatePreviewDialog("Inrichting – demonstratie", new[] {
            new LegendChange("Toegevoegd", "GWA-put", "Nieuw · Symbool · ONTWERP|N-WE-RI-PUT_GWA-S"),
            new LegendChange("Voorbeeld gewijzigd", "Waterleiding", "Bestaand · Geometrie · kleur 5 · KLIC|B-WE-KL-WATER-G"),
            new LegendChange("Bewaard", "Eigen hoogte (m NAP)", "Het vorige voorbeeld blijft staan omdat de bron ontbreekt of uitstaat.") }))
            Capture(form, directory, "bijwerken.png", new Size(900, 480));
        using (var form = new LegendListDialog(Program.ExampleLegends(), Program.SourceName))
            Capture(form, directory, "legendas.png", new Size(800, 390));
        using (var form = new CompositionDialog(new LegendDefinition { Name = "Inrichting – demonstratie", CompositionLocked = true,
            Rows = entries.Take(8).Select(e => new SavedLegendRow { Description = e.Description }).ToList() }, entries.Skip(8).ToArray()))
            Capture(form, directory, "vaste-samenstelling.png", new Size(880, 420));
        using (var form = new LinkedExampleDialog(new LegendDefinition { Name = "Profielen – demonstratie" },
            new[] { new CivilExampleComponent("Line", "Lengteprofiel · Maaiveldlijn", "AB") }, "RIOOL | profielonderdeel"))
            Capture(form, directory, "gekoppeld-voorbeeld.png", new Size(720, 570));
        using (var form = new SourceViewportDialog(new[] {
            new SourceViewOption("A12", "01 Situatie", 1, 500, 300, 300, 560, 480, "Vergrendeld"),
            new SourceViewOption("A16", "01 Situatie", 2, 5000, 710, 120, 120, 85, "Vergrendeld"),
            new SourceViewOption("B24", "02 Details", 1, 100, 210, 310, 350, 400, "Vergrendeld"),
            new SourceViewOption("B31", "02 Details", 2, 100, 610, 310, 350, 400, "Vergrendeld") }, new[] { "A12" }))
            Capture(form, directory, "kaartvensters.png", new Size(1000, 640));
        using (var form = Program.SoftwareDialog())
            Capture(form, directory, "updates.png", new Size(720, 520));
        Console.WriteLine("Documentatiebeelden geschreven met synthetische gegevens.");
    }

    private static LegendEntry Entry(string layer, string text, NlcsDrawType type, double quantity, string xref = "")
    {
        if (!NlcsLayerParser.TryParse(layer, out var parsed) || parsed is null) throw new InvalidOperationException(layer);
        return new LegendEntry { Status = parsed.Status, Discipline = parsed.Discipline, Hoofdgroep = parsed.Hoofdgroep,
            Element = parsed.Element, Description = text,
            Sources = new[] { new LegendSource(layer, xref.Length == 0 ? layer : xref + "|" + layer, type,
                type == NlcsDrawType.Symbool ? (parsed.Element == "BOOM" ? "SGR-BOOM_2E GROOTTE" : "SIE-" + parsed.Element + "-SO") : "", parsed.Status) },
            VariantDetails = parsed.Element == "BOOM" ? "SGR-BOOM_2E GROOTTE; grootte 1; hoek 0°" : "",
            LayersByType = new() { [type] = layer },
            SourceLayers = new[] { new NlcsLayerSource(layer, xref.Length == 0 ? layer : xref + "|" + layer, xref) },
            Metric = type == NlcsDrawType.Symbool ? new((int)quantity, 0, 0)
                : type == NlcsDrawType.Geometrie ? new(1, quantity, 0) : new(1, 0, quantity) };
    }

    private static void Capture(Form form, string directory, string name, Size size, Action<Form>? configure = null)
    {
        form.StartPosition = FormStartPosition.Manual;
        form.Location = Screen.PrimaryScreen!.WorkingArea.Location;
        form.Opacity = 0;
        form.ShowInTaskbar = false;
        form.ClientSize = size;
        form.Show();
        configure?.Invoke(form);
        Application.DoEvents();
        using var image = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
        image.Save(Path.Join(directory, name), ImageFormat.Png);
        form.DialogResult = DialogResult.Cancel;
        form.Close();
    }

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
}
