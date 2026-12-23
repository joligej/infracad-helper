using System.Drawing;
using System.Windows.Forms;
using NlcsLegenda.Core;
using NlcsLegenda.Plugin;

internal static partial class Program
{
    private static int _checks;
    private static readonly List<string> Errors = new();
    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--icons"])
        {
            DiagnosticRun.Execute(CheckRibbonIcons, Errors.Add);
            foreach (var error in Errors) Console.WriteLine("FAIL " + error);
            Console.WriteLine($"Pictogrammen: {_checks} controles; {Errors.Count} fouten");
            return Errors.Count == 0 ? 0 : 1;
        }
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        if (args is ["--benchmark", var baseline, var input, var output])
        {
            DialogBenchmark.Run(baseline, input, output);
            return 0;
        }
        if (args is ["--docs", var directory])
        {
            DocumentationImages.Write(directory);
            return 0;
        }
        DiagnosticRun.Execute(() =>
        {
            foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
                DiagnosticRun.Execute(() => CheckSettings(scale, args.FirstOrDefault()), Errors.Add, "CheckSettings");
            DiagnosticRun.Execute(() => CheckLayerSearch(), Errors.Add, "CheckLayerSearch");
            DiagnosticRun.Execute(() => CheckSettingsSave(), Errors.Add, "CheckSettingsSave");
            DiagnosticRun.Execute(() => CheckTemplateReset(), Errors.Add, "CheckTemplateReset");
            DiagnosticRun.Execute(CheckXrefControls, Errors.Add);
            DiagnosticRun.Execute(CheckXrefFilter, Errors.Add);
            DiagnosticRun.Execute(CheckSettingsSearch, Errors.Add);
            DiagnosticRun.Execute(CheckProposalFilters, Errors.Add);
            DiagnosticRun.Execute(CheckSourceChoices, Errors.Add);
            DiagnosticRun.Execute(() => CheckOverview(), Errors.Add, "CheckOverview");
            DiagnosticRun.Execute(() => CheckOverviewLoading(), Errors.Add, "CheckOverviewLoading");
            DiagnosticRun.Execute(CheckOverviewFatalError, Errors.Add);
            DiagnosticRun.Execute(CheckSoftwareUpdates, Errors.Add);
            DiagnosticRun.Execute(CheckOfflineHelp, Errors.Add);
            using (var report = new UpdatePreviewDialog("Legenda", Array.Empty<LegendChange>(), inspectionOnly: true))
            {
                Check(report.Text.StartsWith("Broncontrole"), "Broncontrole heeft een eigen venstertitel");
                Check(report.CurrentHelpTopic == OfflineHelp.Topic("commands", "NLCSLEGENDABRONCONTROLE"), "Broncontrole opent de juiste hulp");
            }
            using (var storage = new UpdatePreviewDialog("Opslag", Array.Empty<LegendChange>(), inspectionOnly: true, storage: true))
                Check(storage.CurrentHelpTopic == "handleiding--opslag-en-opschonen", "Opslag opent de eigen hulp");
            using (var changed = new UpdatePreviewDialog("Legenda", Array.Empty<LegendChange>(), changedOnly: true))
            {
                Check(!changed.Controls.OfType<DataGridView>().Any(), "Geen lege tabel zonder wijzigingen");
                Check(changed.AcceptButton is Button { Text: "Bijwerken" }, "Opnieuw tekenen blijft mogelijk");
                Check(changed.CurrentHelpTopic == "handleiding--gewijzigde-bronbestanden", "Gewijzigde DWG’s opent de eigen hulp");
                const string source = @"C:\Bronnen\Ondergrond\Riool|B-RI-LEIDING-VRIJVERVAL-G";
                var wrapped = UpdatePreviewDialog.WrapLabel(source, changed.Font, 115);
                Check(wrapped.Contains('\n') && wrapped.Replace("\n", "") == source, "Lang bronpad past zonder tekens te verliezen");
            }
            DiagnosticRun.Execute(CheckTreeImagesDisposed, Errors.Add);
            DiagnosticRun.Execute(CheckOwnedFontsDisposed, Errors.Add);
            DiagnosticRun.Execute(CheckManagedChoices, Errors.Add);
            DiagnosticRun.Execute(CheckSourceViews, Errors.Add);
            DiagnosticRun.Execute(CheckManualMerging, Errors.Add);
            DiagnosticRun.Execute(CheckKlicRefresh, Errors.Add);
            DiagnosticRun.Execute(() => CheckKlic(args.FirstOrDefault()), Errors.Add, "CheckKlic");
            DiagnosticRun.Execute(() => CheckNestedEditors(), Errors.Add, "CheckNestedEditors");
            DiagnosticRun.Execute(() => CheckCustomizationRoundtrip(), Errors.Add, "CheckCustomizationRoundtrip");
            DiagnosticRun.Execute(() => CheckStatusReassignment(), Errors.Add, "CheckStatusReassignment");
            Func<Form>[] factories = {
                () => new SourceViewportDialog(new[] {
                    new SourceViewOption("A1", "0061 - details", 1, 200, 200, 300, 360, 480, "Vergrendeld"),
                    new SourceViewOption("A2", "0061 - details", 2, 5000, 760, 130, 120, 85, "Niet vergrendeld"),
                    new SourceViewOption("B1", "0064 - rioolkruisingen", 1, 100, 300, 280, 550, 410, "Uitgeschakeld", false) }, new[] { "A1" }),
                () => new LegendListDialog(ExampleLegends(), SourceName),
                () => new LegendListDialog(ExampleLegends(), SourceName, "bijwerken"),
                () => new CompositionDialog(new LegendDefinition { Name = "Kader 0061", CompositionLocked = true }, new[] { Entry("Nieuwe leiding") }),
                () => new LinkedExampleDialog(new LegendDefinition { Name = "Profielen" }, new[] { new CivilExampleComponent("Line", "Profielvenster IT-LP-01 · Bestaand maaiveld", "AB") }, "Riool-xref · profielstijl"),
                () => new SheetComparisonDialog(new[] { new SheetDifference("GWA", "f", "GWA-riool", "0060: rood, streep\n0061: groen, continu", false) }),
                () => new RowChoiceDialog(Entry("Boom")),
                () => new SourceMatchDialog(Entry("Eigen hoogte"), new[] { Entry("Hoogte NAP") }),
                () => new UpdatePreviewDialog("Legenda", Array.Empty<LegendChange>()),
                () => new UpdatePreviewDialog("Legenda", new[] { new LegendChange("Voorbeeld gewijzigd", "Boom", "xref | laag | bestaand | blauw") }),
                () => new OverviewDialog(new[] { new OverviewLegend { Id = "test", Name = "Voorbeeld", Settings = new(), Entries = new[] { Entry("Regel") } } }, _ => null),
                () => new LayerChoiceDialog(new[] { new ManualEntry { Layer = "N-WE-GR-BOOM-V", Description = "Boom" } }),
                () => new ExampleDialog("voorbeelden.dwg", _ => new[] { new LegendExample("b", "Scheidingband met tekst en meerdere lijnen", "WEG", 200, Array.Empty<string>()) }),
                () => new XrefInclusionDialog(new[] { "Een lange xrefnaam met veel informatie.dwg" }, new()),
                () => new CustomStatusDialog(new[] { new CustomStatus { Name = "Eigen status" } }, new[] { ("key", "Voorbeeldregel") }),
                () => new RemarksEditDialog("Notities", StandardTexts.DrawingRemarks),
                () => new MainEntryDialog(new[] { Entry("Gasleiding"), Entry("Waterleiding") }),
                () => new DescriptionsDialog(DescriptionCatalog.Default()),
                () => new TextEditDialog("VH|ELEMENT", new DescriptionEntry { Specifiek = "Een langere omschrijving" }, new()),
                () => new BlankEntryDialog(new[] { new BlankEntry() }),
                () => new CustomLayerDialog(new[] { new CustomLayerRule { Layer = "Eigen laag" } }),
                () => new LegendManageDialog(new[] { new EntryCheckItem("key", "Regel", "DATA") }, new()),
                () => new LayerEditDialog(new NlcsLayerComponents(), "N-WE-KL-DATA-G", 10, false, null),
                () => SoftwareDialog(),
                () => new NlcsLegenda.Updater.UpdaterForm(new NlcsLegenda.Update.UpdateStore(), new NlcsLegenda.Update.UpdateRequest(1, "1.42.0", new string('A', 64), 100, 2027), false),
                () => new KlicOptionsDialog(new KlicOptions()),
                () => new KlicDetailsDialog(new LegendEntry { Status = NlcsStatus.Bestaand, Discipline = "WE", Hoofdgroep = "KL", Element = "WATER", Description = "Waterleiding", KlicObjects = new[] {
                    new KlicObjectData("C:/voorbeeld/een lange bronnaam.dwg", "ABC", "KLIC", new[] {
                        new KlicRecord(KlicSource.InfraCAD, "KLIC_LeidingLijn", new Dictionary<string,string> { ["DiameterM"] = "0.11", ["Materiaal"] = "PE", ["Bijlage"] = "C:/voorbeeld/bijlage.pdf" }) },
                        new[] { "Object Data niet gecontroleerd in deze testhost." }, KlicSource.InfraCAD) } })
            };
            foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
            foreach (var factory in factories)
                DiagnosticRun.Execute(() => CheckForm(factory, scale, args.FirstOrDefault()), Errors.Add, $"venster {scale}");
        }, Errors.Add);
        foreach(var error in Errors) Console.WriteLine("FAIL " + error);
        Console.WriteLine($"UI: {_checks} controles; {Errors.Count} fouten");
        return Errors.Count == 0 ? 0 : 1;
    }

    private static void CheckForm(Func<Form> factory, float scale, string? output)
    {
        using var form = factory();
        OpenOffscreen(form);
        form.AutoScaleMode = AutoScaleMode.None;
        form.Scale(new SizeF(scale, scale));
        form.Font = new Font(form.Font.FontFamily, 9f * scale);
        form.MinimumSize = new Size(480, 340);
        form.ClientSize = new Size(720, 540);
        Application.DoEvents();
        CheckButtons(form);
        if (form is SourceViewportDialog)
        {
            var grid = Descendants(form).OfType<DataGridView>().Single();
            Check(grid.Height > grid.ColumnHeadersHeight + form.Font.Height * 2, "bronvensterlijst houdt ruimte voor regels op iedere schermschaal");
        }
        Check(Descendants(form).All(c => c is not TextBox || c.Height >= c.Font.Height), form.Text + ": teksthoogte");
        if (form is SoftwareUpdateDialog or NlcsLegenda.Updater.UpdaterForm or SourceViewportDialog or ExampleDialog or RowChoiceDialog or SourceMatchDialog or UpdatePreviewDialog or CompositionDialog or LinkedExampleDialog or SheetComparisonDialog && output is not null)
        {
            Directory.CreateDirectory(output);
            using var image = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
            image.Save(Path.Join(output, $"{form.GetType().Name}-{scale:0.00}.png"));
        }
        var controls = Descendants(form).ToArray();
        string title = form.Text;
        form.Close();
        form.Dispose();
        Check(controls.All(control => control.IsDisposed), title + ": venster geeft alle onderliggende controls vrij");
    }

    private static void CheckOverviewFatalError()
    {
        var legend = new OverviewLegend { Id = "fatal", Name = "Proef", Settings = new(), Entries = new[] { Entry("Bestaand") } };
        bool fail = false;
        var error = new OutOfMemoryException("simulatie");
        using var dialog = new OverviewDialog(new[] { legend }, _ => null,
            _ => fail ? throw error : legend.Entries);
        fail = true;
        legend.NeedsAnalysis = true;
        bool propagated = false;
        try
        {
            typeof(OverviewDialog).GetMethod("LoadLegend", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(dialog, null);
        }
        catch (System.Reflection.TargetInvocationException ex) when (ReferenceEquals(ex.InnerException, error))
        { propagated = true; }
        Check(propagated, "Overzicht behandelt geheugenuitputting niet als een gewone bronfout");
        Check(!dialog.UseWaitCursor, "Wachtcursor hersteld na ernstige bronfout");
        Check(legend.Entries.Single().Description == "Bestaand", "Ernstige bronfout overschrijft de bestaande lijst niet");
    }

    private static void CheckRibbonIcons()
    {
        var commands = RibbonGroup.All.SelectMany(g => g.Actions.Select(a => a.Command)).ToArray();
        Check(commands.Length == commands.Distinct().Count(), "elk commando staat één keer op het lint");
        var expected = OfflineHelp.Commands.Except(new[] { "NLCSLEGENDAWAAROM", "NLCSLEGENDATOEVOEGEN" });
        Check(expected.ToHashSet().SetEquals(commands), "alle lintknoppen hebben hulp en geen knoppen ontbreken");
        Check(RibbonGroup.All.All(g => g.Actions.Length is 3 or 6), "drie zichtbare knoppen, hoogstens één extra rijgroep");
        var sources = RibbonGroup.All.Single(g => g.Title == "Bronnen");
        Check(sources.Actions.Take(RibbonGroup.VisibleRows).Select(a => a.Text)
            .SequenceEqual(new[] { "Bronbestanden", "Xrefs", "Kaartvensters" }), "alle bronkeuzes direct op het lint");
        foreach (string command in commands)
        foreach (int size in new[] { 16, 32 })
        {
            var image = RibbonIcons.Get(command, size) as System.Windows.Media.Imaging.BitmapSource;
            Check(image is not null, command + ": pictogram aanwezig");
            if (image is null) continue;
            Check(image.IsFrozen && image.PixelWidth == size && image.PixelHeight == size,
                command + ": vaste afbeelding op de gevraagde maat");
            var converted = new System.Windows.Media.Imaging.FormatConvertedBitmap(
                image, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            var pixels = new byte[size * size * 4];
            converted.CopyPixels(pixels, size * 4, 0);
            int white = 0;
            for (int i = 0; i < pixels.Length; i += 4)
                if (pixels[i] > 220 && pixels[i + 1] > 150 && pixels[i + 2] > 50 && pixels[i + 3] > 127) white++;
            Check(white > 4, command + ": herkenbaar teken binnen de blauwe achtergrond");
            Check(ReferenceEquals(image, RibbonIcons.Get(command, size)), command + ": afbeelding hergebruikt");
        }
    }

    private static void CheckOwnedFontsDisposed()
    {
        using var image = new Bitmap(100, 100);
        using var graphics = Graphics.FromImage(image);
        using var settings = new SettingsDialog(new(), "Fontproef");
        using var layer = new LayerEditDialog(new NlcsLayerComponents(), "N-WE-KL-DATA-G", 0, false, null);
        foreach (var dialog in new Form[] { settings, layer })
        {
            var font = Descendants(dialog).OfType<Label>().Single(label => label.Font.Bold).Font;
            Check(graphics.MeasureString("Voorbeeld", font).Width > 0, "Eigen lettertype werkt voor sluiten");
            dialog.Dispose();
            bool disposed = false;
            try { graphics.MeasureString("Voorbeeld", font); }
            catch (ArgumentException) { disposed = true; }
            Check(disposed, dialog.Text + ": eigen lettertype vrijgegeven");
        }
        Check(graphics.MeasureString("Voorbeeld", SystemFonts.MessageBoxFont!).Width > 0,
            "Gedeeld Windows-lettertype blijft bruikbaar");
    }

    private static void CheckTreeImagesDisposed()
    {
        foreach (bool createHandle in new[] { false, true })
        {
            using var tree = new TriStateTree();
            var images = tree.StateImageList!;
            bool disposed = false;
            images.Disposed += (_, _) => disposed = true;
            if (createHandle)
            {
                tree.Nodes.Add(new TreeNode("Voorbeeld") { StateImageIndex = 1 });
                _ = tree.Handle;
                using var bitmap = new Bitmap(160, 100);
                tree.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            }
            tree.Dispose();
            Check(disposed, $"Samenstellen geeft eigen icoonlijst vrij (handle={createHandle})");
            Check(!images.HandleCreated, "Gesloten boom houdt geen afbeeldingshandle vast");
        }
    }

    private static void CheckSettingsSave()
    {
        int saves = 0;
        var settings = new LegendSettings();
        using var dialog = new SettingsDialog(settings, "Legenda: A") { SaveChanges = () => { saves++; return null; } };
        OpenOffscreen(dialog);
        var apply = Descendants(dialog).OfType<Button>().Single(b => b.Text == "Toepassen");
        var save = Descendants(dialog).OfType<Button>().Single(b => b.Text == "Opslaan");
        var title = Descendants(dialog).OfType<TextBox>().Single(t => t.Text == settings.Title);
        Check(!apply.Enabled && !save.Enabled, "Ongewijzigde instellingen hoeven niet opgeslagen");
        title.Text = "Mijn legenda";
        Check(apply.Enabled && save.Enabled, "Tekstwijziging activeert opslagknoppen direct");
        apply.PerformClick();
        Check(saves == 1 && dialog.Visible && !apply.Enabled && !save.Enabled, "Toepassen bewaart en schakelt beide opslagknoppen uit");
        Check(Descendants(dialog).OfType<Button>().Single(b => b.Text == "Annuleren").Enabled, "Sluiten na Toepassen blijft mogelijk");
        title.Text = "Andere titel";
        Check(save.Enabled, "Nieuwe wijziging mag opgeslagen");
        title.Text = "Mijn legenda";
        Check(!save.Enabled, "Terug naar toegepaste waarde is niet gewijzigd");
        title.Text = "Definitieve titel";
        save.PerformClick();
        dialog.Close();
        Check(saves == 2 && !dialog.Visible, "Opslaan gebruikt hetzelfde toepaspad");

        int compositions = 0;
        using var manage = new LegendManageDialog(new[] { new EntryCheckItem("a", "Boom", "Groen") }, new())
            { SaveChanges = () => { compositions++; return null; } };
        OpenOffscreen(manage);
        var tree = Descendants(manage).OfType<TriStateTree>().Single();
        var applyComposition = Descendants(manage).OfType<Button>().Single(b => b.Text == "Toepassen");
        tree.SelectedNode = tree.Nodes[0];
        typeof(TriStateTree).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(tree, new object[] { new KeyEventArgs(Keys.Space) });
        Check(applyComposition.Enabled, "Uitvinken activeert Toepassen direct");
        applyComposition.PerformClick();
        Check(compositions == 1 && !applyComposition.Enabled && manage.ExcludedKeys.Contains("a"), "Samenstelling toegepast en knoppen uitgeschakeld");
        manage.DialogResult = DialogResult.Cancel; manage.Close();
        Check(compositions == 1, "Annuleren na Toepassen slaat niet opnieuw op");
    }

    private static void CheckLayerSearch()
    {
        using var picker = new LayerChoiceDialog(new[] {
            new ManualEntry { Layer = "N-WE-GR-BOOM-V", Description = "Boom" },
            new ManualEntry { Layer = "N-WE-GR-GRAS-V", Description = "Gras" } });
        OpenOffscreen(picker);
        var search = Descendants(picker).OfType<TextBox>().Single();
        var grid = Descendants(picker).OfType<DataGridView>().Single();
        search.Text = "*gr*bOo*";
        Check(grid.Rows.Count == 1 && picker.Selected?.Layer == "N-WE-GR-BOOM-V", "Laag toevoegen zoekt in het midden, zonder hoofdletterverschil");
        search.Text = "ontbreekt";
        Check(grid.Rows.Count == 0 && picker.Selected is null, "Lege zoekuitslag kan geen oude laag toevoegen");
        picker.Close();
        using var manage = new LegendManageDialog(new[] {
            new EntryCheckItem("a", "Waterleiding", "KLIC", "BRON|B-WE-KL-WATER-G"),
            new EntryCheckItem("b", "Datakabel", "KLIC", "BRON|B-WE-KL-DATA-G") }, new());
        OpenOffscreen(manage);
        Descendants(manage).OfType<TextBox>().Single().Text = "-water-";
        var tree = Descendants(manage).OfType<TriStateTree>().Single();
        Check(tree.Nodes.Count == 1 && tree.Nodes[0].Nodes.Count == 1, "Samenstellen verbergt niet-passende lagen binnen de groep");
        tree.SelectedNode = tree.Nodes[0];
        typeof(TriStateTree).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(tree, new object[] { new KeyEventArgs(Keys.Space) });
        Check(manage.ExcludedKeys.SetEquals(new[] { "a" }), "Gefilterde groep schakelt alleen zichtbare lagen uit");
        manage.Close();
    }

    private static void CheckStatusReassignment()
    {
        using var dialog = new CustomStatusDialog(new[] {
            new CustomStatus { Name = "Fase 1", Members = new() { "regel" } },
            new CustomStatus { Name = "Fase 2" } }, new[] { ("regel", "Waterleiding") });
        OpenOffscreen(dialog);
        Descendants(dialog).OfType<ListBox>().Single(c => c is not CheckedListBox).SelectedIndex = 1;
        Descendants(dialog).OfType<CheckedListBox>().Single().SetItemChecked(0, true);
        Check(dialog.Result[0].Members.Count == 0 && dialog.Result[1].Members.SequenceEqual(new[] { "regel" }),
            "Toewijzen aan een andere status verplaatst de regel");
        dialog.Close();
    }

    private static void CheckCustomizationRoundtrip()
    {
        var settings = new LegendSettings { ManualEntries = new() {
            new() { Layer = "EIGEN", Type = NlcsDrawType.Symbool, SymbolBlock = "PUT", Description = "Put", Hoofdgroep = "RI", Status = NlcsStatus.Overig,
                Id = "overgenomen", SampleBlock = "PUT", SampleScale = 500 },
            new() { Layer = "EIGEN", Type = NlcsDrawType.Arcering, HatchPattern = "ANSI31", Description = "Vlak", Hoofdgroep = "VH" } } };
        using (var dialog = new LegendManageDialog(Array.Empty<EntryCheckItem>(), settings))
        {
            OpenOffscreen(dialog);
            var actual = dialog.ManualEntries;
            Check(actual[0].SymbolBlock == "PUT", "Samenstellen behoudt het eigen symboolblok");
            Check(actual[0].Id == "overgenomen" && actual[0].SampleBlock == "PUT" && Math.Abs(actual[0].SampleScale - 500) < 1e-8,
                "Samenstellen behoudt identiteit en maat van een overgenomen voorbeeld");
            Check(actual[0].Hoofdgroep == "RI" && actual[1].Hoofdgroep == "VH", "Samenstellen behoudt eigen hoofdgroepen");
            Check(actual[0].Status == NlcsStatus.Overig, "Samenstellen behoudt status Overig");
            Check(actual[1].HatchPattern == "ANSI31", "Samenstellen behoudt eigen arceringspatroon");
            dialog.Close();
        }
        var options = new KlicOptions { Columns = new() { "Materiaal", "Thema" }, DescriptionFields = new() { "DiameterM", "Materiaal" } };
        using var klic = new KlicOptionsDialog(options);
        OpenOffscreen(klic);
        klic.DialogResult = DialogResult.OK;
        klic.Close();
        Check(klic.Result.Columns.SequenceEqual(options.Columns), "KLIC-venster behoudt kolomvolgorde zonder wijziging");
        Check(klic.Result.DescriptionFields.SequenceEqual(options.DescriptionFields), "KLIC-venster behoudt volgorde van omschrijvingsvelden");
    }

    private static void CheckTemplateReset()
    {
        var settings = new LegendSettings { Columns = 7, MaxRowsPerColumn = 2, MaxLegendHeightMm = 12,
            LineSpacingFactor = 1.35, Scale = 500, RemarksText = "Eigen notitie" };
        using var form = new SettingsDialog(settings, "Templateherstel");
        OpenOffscreen(form);
        Descendants(form).OfType<Button>().Single(b => b.Text == "Templateopmaak herstellen").PerformClick();
        Check(settings.Columns == 0 && settings.MaxRowsPerColumn == 30 && Math.Abs(settings.MaxLegendHeightMm) < 1e-10,
            "Templateherstel herstelt de kolomindeling");
        Check(Math.Abs(settings.LineSpacingFactor - 0.624) < 1e-10, "Templateherstel bewaart de exacte DWT-regelafstand");
        Check(Math.Abs(settings.Scale - 500) < 1e-10 && settings.RemarksText == "Eigen notitie", "Templateherstel bewaart schaal en eigen tekst");
        var tabs = Descendants(form).OfType<TabControl>().Single();
        tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Text == "Maten");
        Application.DoEvents();
        Check(Descendants(tabs.SelectedTab!).OfType<NumericUpDown>().Any(n => n.Value == 0.624M && n.DecimalPlaces == 3),
            "Maten toont regelafstand zonder afronden");
        form.Close();
    }

    private static void CheckXrefControls()
    {
        var settings = new LegendSettings { IncludeXrefLayers = false };
        settings.XrefInclusion["KLIC"] = true;
        using var form = new SettingsDialog(settings, "Test", xrefNames: new[] { "KLIC", "WEGEN" });
        OpenOffscreen(form);
        var tabs = Descendants(form).OfType<TabControl>().Single();
        var navigation = Descendants(form).OfType<ListBox>().Single();
        navigation.SelectedIndex = 1;
        Application.DoEvents();
        Check(tabs.SelectedIndex == 1, "Navigatie kiest bronnen");
        Check(Descendants(form).OfType<CheckBox>().Count(c => c.Text == "Titel tonen") == 1, "Titelinstelling heeft een vaste plek");
        var checkbox = Descendants(form).OfType<CheckBox>().Single(c => c.Text.StartsWith("Xrefs meenemen"));
        Check(checkbox.CheckState == CheckState.Indeterminate && checkbox.Text.Contains("1 van 2"), "Gemengde xref-keuze zichtbaar");
        void Click() => typeof(CheckBox).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(checkbox, new object[] { EventArgs.Empty });
        Click();
        Check(settings.IsXrefIncluded("KLIC") && settings.IsXrefIncluded("WEGEN"), "Algemeen aan overschrijft oude uitzondering");
        Check(checkbox.Text.Contains("2 van 2"), "Xrefteller volgt de keuze");
        Click();
        Check(!settings.IsXrefIncluded("KLIC") && !settings.IsXrefIncluded("WEGEN"), "Algemeen uit overschrijft oude uitzondering");
        Check(checkbox.Text.Contains("0 van 2"), "Geen xrefs geselecteerd");
        Check(Descendants(form).OfType<Button>().Count(b => b.Text.StartsWith("Opmerkingen")) == 1, "Opmerkingen heeft een vaste plek");
        Check(tabs.TabPages.Cast<TabPage>().Single(p => p.Text == "Schaalbalk").Controls.Cast<Control>().SelectMany(Descendants).OfType<NumericUpDown>().Count() == 3,
            "Schaalbalk bevat alleen eigen maatvelden");
        form.Close();
    }

    private static void CheckXrefFilter()
    {
        var settings = new LegendSettings { IncludeXrefLayers = true };
        settings.XrefInclusion["Ontbreekt"] = true;
        settings.XrefInclusion["SIT-BS-WEGEN"] = false;
        using var form = new XrefInclusionDialog(new[] { "SIT-BS-WEGEN", "SIT-NW-WEGEN", "SIT-BS-RIOOL" }, settings);
        OpenOffscreen(form);
        var list = Descendants(form).OfType<CheckedListBox>().Single();
        var search = Descendants(form).OfType<TextBox>().Single();
        var future = Descendants(form).OfType<CheckBox>().Single(c => c.Text == "Nieuwe xrefs automatisch meenemen");
        Check(future.Checked, "De algemene keuze geldt ook voor nieuwe xrefs");
        search.Text = "*it*wegen";
        Check(list.Items.Count == 2 && list.CheckedItems.Count == 1, "xref-filter ondersteunt delen van de naam");
        Descendants(form).OfType<Button>().Single(b => b.Text == "Resultaten uit").PerformClick();
        search.Text = "riool";
        Check(!future.Checked, "Een beperkte selectie neemt nieuwe xrefs niet vanzelf mee");
        Check(list.Items.Count == 1 && list.GetItemChecked(0), "verborgen xref blijft aangevinkt");
        list.SetItemChecked(0, false);
        search.Text = "bestaat nergens";
        Check(list.Items.Count == 0 && !Descendants(form).OfType<Button>().Single(b => b.Text == "Resultaten aan").Enabled,
            "zoekopdracht zonder resultaat kan geen xrefs wijzigen");
        search.Clear();
        Check(list.CheckedItems.Count == 0 && form.Result["ontbreekt"], "filter bewaart vinkjes en ontbrekende xrefs");
        Check(settings.IsXrefIncluded("SIT-NW-WEGEN"), "zoeken en aanvinken laat de broninstellingen intact");
        form.Close();

        var old = new LegendSettings { IncludeXrefLayers = true };
        old.XrefInclusion["A"] = true;
        old.XrefInclusion["B"] = false;
        using var existing = new XrefInclusionDialog(new[] { "A", "B", "C" }, old);
        OpenOffscreen(existing);
        Check(Descendants(existing).OfType<Label>().Any(l => l.Text.Contains("2 van 3 aan, waarvan 1 automatisch")),
            "Het verschil tussen een eigen en automatische keuze is zichtbaar");
        Descendants(existing).OfType<Button>().Single(b => b.Text == "Alleen eigen keuzes").PerformClick();
        existing.ApplyTo(old);
        Check(old.IsXrefIncluded("A") && !old.IsXrefIncluded("B") && !old.IsXrefIncluded("C") && !old.IsXrefIncluded("D"),
            "Alleen eigen keuzes bewaart de eerdere selectie en sluit ook toekomstige xrefs uit");
        existing.Close();
    }

    private static void CheckSettingsSearch()
    {
        var settings = new LegendSettings();
        using var dialog = new SettingsDialog(settings, "Legenda: Ontwerp");
        OpenOffscreen(dialog);
        string before = settings.ToJson();
        var search = Descendants(dialog).OfType<TextBox>().Single(t => t.AccessibleName == "Zoek instelling");
        var menu = Descendants(dialog).OfType<ListBox>().Single();
        var tabs = Descendants(dialog).OfType<TabControl>().Single();
        search.Text = "kaDeRmarge";
        Application.DoEvents();
        Check(menu.Items.Count == 1 && tabs.SelectedTab?.Text == "Maten", "zoeken op een instelling opent het passende onderdeel");
        Check(dialog.CurrentHelpTopic == "template-maatvoering", "F1 volgt het zoekresultaat");
        search.Text = "niet-aanwezig";
        Check(menu.Items.Count == 0 && !tabs.Visible, "geen actieve velden bij een leeg zoekresultaat");
        search.Text = "segment";
        Check(tabs.Visible && tabs.SelectedTab?.Text == "Schaalbalk", "zoeken na een leeg resultaat");
        search.Clear();
        Check(menu.Items.Count == 8 && tabs.SelectedTab?.Text == "Schaalbalk", "wissen toont alle onderdelen met behoud van de keuze");
        search.Text = "symbolen attribuut";
        Check(menu.Items.Count == 1 && tabs.SelectedTab?.Text == "Samenvoegen", "zoeken combineert groep en instelling");
        dialog.ClientSize = new Size(640, 430);
        search.Text = "viewport marge";
        Application.DoEvents();
        var page = tabs.SelectedTab!;
        var margin = Descendants(page).OfType<NumericUpDown>().Single(n => n.AccessibleName == "Marge (mm)");
        var area = page.RectangleToScreen(page.ClientRectangle);
        Check(area.Contains(margin.RectangleToScreen(margin.ClientRectangle)), "zoeken toont ook het invoerveld onder het label");
        var navigation = Descendants(dialog).OfType<SettingsNavigation>().Single();
        Check(navigation.ClearSearch() && !navigation.ClearSearch() && menu.Items.Count == 8,
            "Esc wist alleen een actief filter");
        Check(settings.ToJson() == before, "zoeken laat de instellingen intact");
        dialog.Close();
    }

    private static void CheckSettings(float scale, string? output)
    {
        using (var opening = new SettingsDialog(new LegendSettings(), "Legenda: voorbeeld", new[] { new EntryCheckItem("key", "Data", "DATA") },
            xrefNames: new[] { "Groen", "Wegen" }, sourcePicker: (_, _) => { }))
        {
            opening.AutoScaleMode = AutoScaleMode.None;
            opening.ClientSize = new Size(850, 620);
            using var font = new Font(opening.Font.FontFamily, 9f * scale);
            opening.Font = font;
            OpenOffscreen(opening);
            var pages = Descendants(opening).OfType<TabControl>().Single();
            foreach (TabPage tab in pages.TabPages)
            {
                pages.SelectedTab = tab;
                Application.DoEvents();
                foreach (var row in Descendants(tab).OfType<SettingsRow>())
                {
                    var field = row.Controls.Cast<Control>().Single(c => c is not Label);
                    Check(field.Visible && field.Width >= 30 && row.ClientRectangle.Contains(field.Bounds),
                        $"{scale} / {tab.Text} / {row.Controls.OfType<Label>().Single().Text}: veld past bij openen");
                    Check(!string.IsNullOrWhiteSpace(field.AccessibleName), "Invoerveld heeft een herkenbare naam");
                }
            }
            opening.ClientSize = new Size(680, 460);
            foreach (TabPage tab in pages.TabPages)
            {
                pages.SelectedTab = tab;
                Application.DoEvents();
                foreach (var row in Descendants(tab).OfType<SettingsRow>())
                {
                    var input = row.Controls.Cast<Control>().Single(c => c is not Label);
                    tab.ScrollControlIntoView(input);
                    var bounds = tab.RectangleToClient(input.RectangleToScreen(input.ClientRectangle));
                    Check(tab.ClientRectangle.Contains(bounds),
                        $"{scale} / {tab.Text} / {row.Controls.OfType<Label>().Single().Text}: smal venster {bounds} binnen {tab.ClientRectangle}");
                }
                tab.AutoScrollPosition = Point.Empty;
                CheckButtons(opening);
                tab.AutoScrollPosition = Point.Empty;
                foreach (var check in Descendants(tab).OfType<CheckBox>().Where(c => c.Parent is SettingsStack))
                {
                    int height = TextRenderer.MeasureText(check.Text, check.Font, new Size(Math.Max(1, check.Width - check.LogicalToDeviceUnits(21)), int.MaxValue),
                        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
                    Check(check.Height >= height, $"{scale} / {tab.Text}: volledige tekst naast vinkje {check.Text}");
                }
                if (output is not null)
                {
                    Directory.CreateDirectory(output);
                    using var bitmap = new Bitmap(opening.Width, opening.Height);
                    opening.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                    bitmap.Save(Path.Join(output, $"smal-{pages.SelectedIndex}-{scale:0.00}.png"));
                }
            }
            opening.Close();
        }
        var settings = new LegendSettings();
        using var form = new SettingsDialog(settings, "Legenda: voorbeeld", new[] { new EntryCheckItem("key", "Data", "DATA") },
            xrefNames: new[] { "Groen", "Wegen" }, sourcePicker: (_, _) => { });
        OpenOffscreen(form);
        form.AutoScaleMode = AutoScaleMode.None;
        form.Scale(new SizeF(scale, scale));
        form.Font = new Font(form.Font.FontFamily, 9f * scale);
        form.MinimumSize = new Size(560, 420);
        form.ClientSize = new Size(scale.Equals(1f) ? 720 : 900, 620);
        var tabs = Descendants(form).OfType<TabControl>().Single();
        foreach(TabPage page in tabs.TabPages)
        {
            tabs.SelectedTab = page;
            Application.DoEvents();
            foreach(var group in Descendants(page).OfType<GroupBox>())
            {
                Check(group.Width > 100 && group.Height > group.Font.Height * 2, $"{scale} / {page.Text} / {group.Text}: niet ingeklapt");
                Check(group.Controls[0].Height >= 25, $"{group.Text}: inhoud zichtbaar");
            }
            foreach(var control in Descendants(page).Where(c => c is NumericUpDown or TextBox or ComboBox or CheckBox))
            {
                page.ScrollControlIntoView(control);
                Application.DoEvents();
                Check(control.Width >= 30 && control.Height >= control.Font.Height, $"{scale} / {page.Text} / {control.Text}: bedienbare afmetingen");
            }
            Descendants(form).OfType<ListBox>().First().Focus();
            page.AutoScrollPosition = Point.Empty;
            Application.DoEvents();
            foreach (var row in Descendants(page).OfType<SettingsRow>())
            {
                foreach (Control input in row.Controls)
                {
                    Check(input.Right <= row.ClientSize.Width + 1, $"{scale} / {page.Text} / {input.Text}: past binnen de invoerrij");
                    if (input is Label)
                        Check(input.Height >= input.GetPreferredSize(new Size(input.Width, 0)).Height,
                            $"{scale} / {page.Text} / {input.Text}: volledig leesbaar label");
                }
            }
            CheckButtons(form);
            if (output is not null)
            {
                page.AutoScrollPosition = Point.Empty;
                Application.DoEvents();
                Directory.CreateDirectory(output);
                using var bitmap = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                bitmap.Save(Path.Join(output, $"settings-{tabs.SelectedIndex}-{scale:0.00}.png"));
            }
        }
        tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Text == "Samenvoegen");
        var number = Descendants(tabs.SelectedTab!).OfType<CheckBox>().Single(c => c.AccessibleName == "KLIC: Volgnummers samenvoegen");
        number.Checked = true;
        Check(settings.SamenvoegenNummer, "KLIC-keuze wijzigt de instelling");
        number.Checked = false;
        Check(!settings.SamenvoegenNummer, "KLIC-keuze is omkeerbaar");
        var diameters = Descendants(tabs.SelectedTab!).OfType<CheckBox>().Where(c => c.AccessibleName?.EndsWith(": Diameters samenvoegen") == true).ToArray();
        Check(diameters.Length == 2, "Diameterkeuzes voor KLIC en overige lagen");
        diameters[0].Checked = false;
        diameters[1].Checked = true;
        Check(!settings.MergedDimensions.Contains(GroupDimension.Diameter) && settings.NonKlicMergedDimensions.Contains(GroupDimension.Diameter), "Diameterkeuzes onafhankelijk");
        diameters[0].Checked = true;
        diameters[1].Checked = false;
        Check(settings.MergedDimensions.Contains(GroupDimension.Diameter) && !settings.NonKlicMergedDimensions.Contains(GroupDimension.Diameter), "Diameterkeuzes omkeerbaar");
        var typeChoice = Descendants(tabs.SelectedTab!).OfType<ComboBox>().Single(c => c.AccessibleName == "Samenvoegen: voorbeeldtype");
        string initial = settings.ToJson();
        typeChoice.SelectedIndex = 1;
        Check(settings.ToJson() == initial, "Een voorbeeldtype bekijken wijzigt niets");
        diameters[0].Checked = false;
        Check(!settings.MergeDimensionsFor(true, NlcsDrawType.Geometrie).Contains(GroupDimension.Diameter)
            && settings.MergeDimensionsFor(true, NlcsDrawType.Symbool).Contains(GroupDimension.Diameter), "Lijnkeuze laat symbolen gelijk");
        typeChoice.SelectedIndex = 5;
        Check(diameters[0].Checked, "Symboolkeuze toont de eigen standaard");
        diameters[1].Checked = true;
        Check(settings.MergeDimensionsFor(false, NlcsDrawType.Symbool).Contains(GroupDimension.Diameter)
            && !settings.MergeDimensionsFor(false, NlcsDrawType.Geometrie).Contains(GroupDimension.Diameter), "Overige symbolen wijzigen geen lijnen");
        typeChoice.SelectedIndex = 1;
        Check(!diameters[0].Checked && !diameters[1].Checked, "Terugschakelen bewaart beide lijnkeuzes");
        Descendants(tabs.SelectedTab!).OfType<Button>().Single(b => b.Text == "KLIC: standaardkeuzes").PerformClick();
        Check(diameters[0].Checked, "Standaard herstelt alleen gekozen categorie en type");
        typeChoice.SelectedIndex = 5;
        Check(diameters[1].Checked, "Herstellen KLIC-lijnen laat overige symbolen gelijk");
        typeChoice.SelectedIndex = 0;
        Check(!Descendants(tabs.SelectedTab!).OfType<Button>().Single(b => b.Text == "KLIC: standaardkeuzes").Enabled, "Geen herstelknop zonder afwijkend type");
        foreach(var text in new[] { "Verschillende lijnschalen samenvoegen", "Verschillende arceerschalen samenvoegen", "Verschillende arceerhoeken samenvoegen" })
            Descendants(tabs.SelectedTab!).OfType<CheckBox>().Single(c => c.Text == text).Checked = true;
        Check(settings.MergeLineScales && settings.MergeHatchScales && settings.MergeHatchAngles, "Weergavekeuzes hebben eigen instellingen");
        form.Close();
    }

    private static void CheckNestedEditors()
    {
        var settings = new LegendSettings();
        settings.ManualEntries.Add(new ManualEntry { Layer = "Bron", Description = "Oud" });
        int loads = 0;
        using var parent = new SettingsDialog(settings, "Test", compositionSource: _ => { loads++; return new[] { new EntryCheckItem("key", "Data", "DATA") }; });
        OpenOffscreen(parent);
        Check(loads == 0, "Instellingen analyseert pas bij openen Samenstellen");
        Descendants(parent).OfType<TabControl>().Single().SelectedIndex = 1;
        Application.DoEvents();
        InModal("NLCS Legenda – samenstellen", dialog =>
        {
            var grid = Descendants(dialog).OfType<DataGridView>().Single();
            grid.Rows[0].Cells[2].Value = "Nieuw";
            grid.EndEdit();
            Descendants(dialog).OfType<Button>().Single(b => b.Text == "Toepassen").PerformClick();
            dialog.DialogResult = DialogResult.Cancel;
            dialog.Close();
        }, () => Descendants(parent).OfType<Button>().First(b => b.Visible && b.Text.StartsWith("Samenstellen")).PerformClick());
        Check(loads == 1 && settings.ManualEntries.Single().Description == "Nieuw", "onderliggende Samenstellen past werkkopie toe");
        var tabs = Descendants(parent).OfType<TabControl>().Single();
        tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().Single(p => p.Text == "Teksten");
        InModal("NLCS Legenda – omschrijvingen", dialog =>
        {
            var grid = Descendants(dialog).OfType<DataGridView>().Single();
            Check(grid.Rows.Count > 10, "standaardomschrijvingen zijn zichtbaar");
            grid.Rows[0].Cells[2].Value = "Eigen omschrijving";
            grid.EndEdit();
            Descendants(dialog).OfType<Button>().Single(b => b.Text == "Toepassen").PerformClick();
            dialog.DialogResult = DialogResult.Cancel;
            dialog.Close();
        }, () => Descendants(parent).OfType<Button>().First(b => b.Visible && b.Text.StartsWith("Omschrijvingen")).PerformClick());
        Check(settings.DescriptionOverrides.Elementen.Count == 1, "omschrijvingen bewaart alleen gewijzigde tekst");
        parent.Close();
        using var custom = new CustomLayerDialog(new[] { new CustomLayerRule { Layer = "Bron", Element = "DATA", Description = "Oud" } });
        OpenOffscreen(custom);
        InModal("Eigen laag", dialog =>
        {
            CheckButtons(dialog);
            Descendants(dialog).OfType<TextBox>().Single(t => t.Text == "Oud").Text = "Gewijzigd";
            Descendants(dialog).OfType<Button>().Single(b => b.Text == "OK").PerformClick();
        }, () => Descendants(custom).OfType<Button>().Single(b => b.Text.StartsWith("Bewerken")).PerformClick());
        Check(custom.Result.Single().Description == "Gewijzigd", "bestaande laag bewerken zonder valse duplicaatmelding");
        custom.Close();
        using var remarks = new RemarksEditDialog("Kop", "\nRegel\n\n");
        Check(remarks.RemarksText == "\nRegel\n\n", "bewuste lege regels blijven behouden");
    }

    private static void CheckKlicRefresh()
    {
        var infra = new Dictionary<string, string> { ["Materiaal"] = "PE", ["DiameterM"] = "0.11" };
        var map = new Dictionary<string, string>(infra);
        var obj = new KlicObjectData("bron.dwg", "AB", "KLIC", new[] {
            new KlicRecord(KlicSource.InfraCAD, "Leiding", infra),
            new KlicRecord(KlicSource.ObjectData, "leiding", map),
            new KlicRecord(KlicSource.InfraCAD, "Leiding", infra),
            new KlicRecord(KlicSource.InfraCAD, "Extra", new Dictionary<string, string> { ["Materiaal"] = "PVC" })
        }, Array.Empty<string>(), KlicSource.ObjectData);
        var entry = new LegendEntry { Status = NlcsStatus.Bestaand, Discipline = "WE", Hoofdgroep = "KL", Element = "WATER", Description = "Water", KlicObjects = new[] { obj, obj with { Handle = "AC" } } };
        var legend = new OverviewLegend { Id = "refresh", Name = "Water", Settings = new(), Entries = new[] { entry } };
        using var overview = new OverviewDialog(new[] { legend }, _ => null, _ => legend.Entries);
        OpenOffscreen(overview);
        var grid = Descendants(overview).OfType<DataGridView>().Single();
        var refresh = Descendants(overview).OfType<Button>().Single(b => b.Text == "Vernieuwen");
        Check(!grid.Columns[^1].Visible, "Overzicht verbergt broncontrole bij gelijke bronnen");
        map["Materiaal"] = "Staal";
        refresh.PerformClick();
        Check(grid.Columns[^1].Visible && ((string?)grid.Rows[0].Cells[^1].Value)?.Contains("Bronverschil: Materiaal") == true,
            "Vernieuwen leest gewijzigde bronwaarden en toont de broncontrolekolom");

        void Details(KlicSource source, string expected)
        {
            using var details = new KlicDetailsDialog(new LegendEntry { Status = NlcsStatus.Bestaand, Discipline = "WE", Hoofdgroep = "KL", Element = "WATER", Description = "Water", KlicObjects = entry.KlicObjects.Select(o => o with { PreferredSource = source }).ToArray() });
            var data = Descendants(details).OfType<TabControl>().Single().TabPages[0].Controls.OfType<DataGridView>().Single();
            var used = data.Rows.Cast<DataGridViewRow>().Where(row => (string?)row.Cells[0].Value == "Materiaal" && (string?)row.Cells[4].Value == "Ja").ToArray();
            Check(used.Select(row => (string?)row.Cells[1].Value).Order().SequenceEqual(new[] { expected, "PVC" }.Order()),
                "Details kiest per tabel de actuele voorkeursbron met terugval");
            Check(data.Rows.Cast<DataGridViewRow>().All(row => row.Cells[5].Value is 2),
                "Details telt unieke bronobjecten, ook bij dubbele records");
        }
        Details(KlicSource.ObjectData, "Staal");
        Details(KlicSource.InfraCAD, "PE");
        map["Materiaal"] = "PE";
        refresh.PerformClick();
        Check(!grid.Columns[^1].Visible && (string?)grid.Rows[0].Cells[^1].Value == "",
            "Opgeloste bronverschillen verdwijnen na Vernieuwen");
        overview.Close();
    }

    private static void CheckManualMerging()
    {
        var source = new[] { Entry("Eerste"), Entry("Tweede") };
        var item = new OverviewLegend { Id = "merge", Name = "Samenvoegen", Settings = new(), Entries = source };
        using var form = new OverviewDialog(new[] { item }, _ => null,
            current => ManualMergeGroup.Apply(source.ToList(), current.Settings.ManualMergeGroups));
        OpenOffscreen(form);
        var grid = Descendants(form).OfType<DataGridView>().Single();
        grid.ClearSelection(); grid.Rows[0].Selected = true; grid.Rows[1].Selected = true;
        InModal("Hoofdobject kiezen", dialog =>
        {
            var choices = Descendants(dialog).OfType<DataGridView>().Single();
            choices.CurrentCell = choices.Rows[1].Cells[0];
            Descendants(dialog).OfType<Button>().Single(b => b.Text == "Samenvoegen").PerformClick();
        }, () => Descendants(form).OfType<Button>().Single(b => b.Text == "Samenvoegen…").PerformClick());
        Check(grid.Rows.Count == 1 && item.Entries.Single().Description == "Tweede", "hoofdobject bepaalt samengevoegde titel");
        Check(item.Settings.ManualMergeGroups.Count == 1 && item.Changed, "handmatige samenvoeging opslaan");
        Descendants(form).OfType<Button>().Single(b => b.Text == "Samenvoeging opheffen").PerformClick();
        Check(grid.Rows.Count == 2 && item.Settings.ManualMergeGroups.Count == 0, "samenvoeging volledig omkeerbaar");
        form.Close();
    }

    private static void InModal(string title, Action<Form> inspect, Action open)
    {
        using var timer = new System.Windows.Forms.Timer { Interval = 50 };
        bool seen = false;
        timer.Tick += (_, _) =>
        {
            var dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.Text == title);
            if (dialog is null) return;
            timer.Stop();
            seen = true;
            if (!DiagnosticRun.Execute(() => inspect(dialog), Errors.Add, title))
            { dialog.DialogResult = DialogResult.Cancel; dialog.Close(); }
        };
        timer.Start();
        open();
        timer.Stop();
        Check(seen, "onderliggend venster geopend: " + title);
    }

    private static void CheckKlic(string? output)
    {
        Check(KlicDetailsDialog.ResolveAttachmentPath(@"..\bijlagen\info.pdf", @"C:\bron\dwg\klic.dwg") == @"C:\bron\bijlagen\info.pdf", "bijlagepad volgt brontekening");
        foreach (string path in new[] { @"C:info.pdf", @"\info.pdf", "https://example.invalid/file.pdf", "script.exe", @"file.pdf:stream.pdf" })
        {
            bool rejected = false;
            try { KlicDetailsDialog.ResolveAttachmentPath(path, @"C:\bron\klic.dwg"); }
            catch (InvalidOperationException) { rejected = true; }
            Check(rejected, "onbruikbaar bijlagepad geweigerd: " + path);
        }
        var original = new KlicOptions();
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            using var options = new KlicOptionsDialog(original);
            OpenOffscreen(options);
            options.AutoScaleMode = AutoScaleMode.None;
            options.Scale(new SizeF(scale, scale));
            options.Font = new Font(options.Font.FontFamily, 9f * scale);
            options.MinimumSize = new Size(480, 340);
            options.ClientSize = new Size(720, 540);
            var tabs = Descendants(options).OfType<TabControl>().Single();
            foreach (TabPage page in tabs.TabPages)
            {
                tabs.SelectedTab = page; Application.DoEvents(); CheckButtons(options);
                foreach (var list in Descendants(page).OfType<CheckedListBox>())
                {
                    Check(list.Height > list.ItemHeight * 3, "KLIC-velden bereikbaar bij vergroting");
                    list.TopIndex = list.Items.Count - 1;
                    list.SetItemChecked(list.Items.Count - 1, true);
                    Check(list.CheckedItems.Cast<KlicField>().Any(f => f.Key == "Disclaimer"), "laatste KLIC-veld te kiezen");
                    list.TopIndex = 0;
                }
                if (output is not null)
                {
                    Directory.CreateDirectory(output);
                    using var image = new Bitmap(options.Width, options.Height);
                    options.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                    image.Save(Path.Join(output, $"klic-{tabs.SelectedIndex}-{scale}.png"));
                }
            }
            options.DialogResult = DialogResult.Cancel; options.Close();
            Check(original.GroupFields.Count == 0 && original.Columns.Count == 3, "annuleren wijzigt KLIC-keuzes niet");
        }
        using var edit = new KlicOptionsDialog(original);
        OpenOffscreen(edit);
        var lists = Descendants(edit).OfType<CheckedListBox>().ToArray();
        foreach (var list in lists)
        {
            for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, ((KlicField)list.Items[i]).Key == "DiameterM");
        }
        Descendants(edit).OfType<ComboBox>().Single().SelectedIndex = (int)KlicSource.PropertySets;
        edit.DialogResult = DialogResult.OK; edit.Close();
        Check(edit.Result.GroupFields.Count == 0 && edit.Result.Columns.SequenceEqual(new[] { "DiameterM" })
            && edit.Result.DescriptionFields.SequenceEqual(new[] { "DiameterM" }) && edit.Result.PreferredSource == KlicSource.PropertySets,
            "Diameter alleen via Samenvoegen gegroepeerd; extra kolom en tekst blijven beschikbaar");
        var entry = new LegendEntry { Status = NlcsStatus.Bestaand, Discipline = "WE", Hoofdgroep = "KL", Element = "WATER", Description = "Water",
            KlicObjects = new[] { new KlicObjectData("bron.dwg", "AB", "XREF", new[] {
            new KlicRecord(KlicSource.InfraCAD, "KLIC_LeidingLijn", new Dictionary<string,string> { ["Materiaal"] = "PE" }),
            new KlicRecord(KlicSource.PropertySets, "KLIC_LeidingLijn", new Dictionary<string,string> { ["Materiaal"] = "PVC" })
        }, Array.Empty<string>(), KlicSource.PropertySets) } };
        var legend = new OverviewLegend { Id = "A", Name = "KLIC", Settings = new() { SortMode = LegendSortMode.Handmatig }, Entries = new[] { entry, Entry("Leeg") } };
        using var overview = new OverviewDialog(new[] { legend }, _ => null);
        OpenOffscreen(overview);
        var grid = Descendants(overview).OfType<DataGridView>().Single();
        var search = Descendants(overview).OfType<TextBox>().Single();
        search.Text = "PVC";
        Check(grid.Rows.Count == 1, "KLIC-waarde filtert overzicht");
        Check(!Descendants(overview).OfType<Button>().Single(b => b.Text == "Naar boven").Enabled, "verplaatsen bij filter uitgeschakeld");
        search.Clear();
        Descendants(overview).OfType<CheckBox>().Single().Checked = true;
        Check(grid.Rows.Count == 1, "bronverschillen filtert overzicht");
        using var details = new KlicDetailsDialog(entry);
        OpenOffscreen(details);
        var detailTabs = Descendants(details).OfType<TabControl>().Single();
        var values = detailTabs.TabPages[0].Controls.OfType<DataGridView>().Single();
        Check(values.Rows.Count == 2 && values.Rows.Cast<DataGridViewRow>().Count(r => (string?)r.Cells[4].Value == "Ja") == 1,
            "beide bronwaarden en gekozen bron zichtbaar");
        details.Close(); overview.Close();
    }

    private static void CheckOverviewLoading()
    {
        var a = new OverviewLegend { Id = "A", Name = "A", Settings = new(), Entries = Array.Empty<LegendEntry>(), NeedsAnalysis = true };
        var b = new OverviewLegend { Id = "B", Name = "B", Settings = new(), Entries = Array.Empty<LegendEntry>(), NeedsAnalysis = true };
        var calls = new List<string>();
        bool failB = true;
        using var form = new OverviewDialog(new[] { a, b }, _ => null, item =>
        {
            calls.Add(item.Id);
            if (item.Id == "B" && failB) throw new InvalidOperationException("Xref niet beschikbaar");
            return new[] { Entry(item.Name) };
        });
        OpenOffscreen(form);
        var controls = Descendants(form).ToList();
        var legends = controls.OfType<ComboBox>().Single(c => c.Items.OfType<OverviewLegend>().Any());
        var grid = controls.OfType<DataGridView>().Single();
        Check(calls.SequenceEqual(new[] { "A" }), "Overzicht leest bij openen alleen de gekozen legenda");
        Check(grid.ColumnHeadersHeight >= grid.Font.Height + grid.DefaultCellStyle.Padding.Vertical + 2,
            "Kolomkoppen hebben ruimte voor tekst en padding");
        Check(grid.Columns.Cast<DataGridViewColumn>().Where(c => c.HeaderText is "Netbeheerder" or "Samengevoegd" or "Broncontrole").All(c => !c.Visible),
            "Lege informatiekolommen worden verborgen; gekozen KLIC-velden blijven staan");
        legends.SelectedIndex = 1;
        Check(grid.Rows.Count == 0 && b.NeedsAnalysis && controls.OfType<Label>().Any(l => l.Text.Contains("Xref niet beschikbaar")),
            "Mislukte bronlezing toont een melding zonder oude regels");
        Check(!controls.OfType<Button>().Single(c => c.Text == "Exporteer lijst…").Enabled,
            "Mislukte bronlezing kan geen oude lijst exporteren");
        legends.SelectedIndex = 0;
        Check(calls.SequenceEqual(new[] { "A", "B" }) && grid.Rows.Count == 1,
            "Andere legenda blijft bereikbaar zonder herhaalde analyse");
        failB = false;
        legends.SelectedIndex = 1;
        Check(!b.NeedsAnalysis && grid.Rows.Count == 1, "Bronlezing opnieuw proberen na fout");
        var sort = controls.OfType<ComboBox>().Single(c => c.Items.Contains("Handmatig"));
        sort.SelectedItem = "Handmatig";
        controls.OfType<Button>().Single(c => c.Text == "Vernieuwen").PerformClick();
        Check(calls.SequenceEqual(new[] { "A", "B", "B", "B" }) && b.Changed && b.Settings.SortMode == LegendSortMode.Handmatig,
            "Vernieuwen leest opnieuw en bewaart nog niet opgeslagen keuzes");
        form.Close();
    }

    private static void CheckSourceViews()
    {
        var views = new[] {
            new SourceViewOption("A", "Situatie", 1, 500, 100, 100, 160, 120, "Vergrendeld"),
            new SourceViewOption("B", "Details", 1, 100, 100, 100, 160, 120, "Niet vergrendeld"),
            new SourceViewOption("C", "Uit", 1, 500, 100, 100, 160, 120, "Uitgeschakeld", false) };
        using var form = new SourceViewportDialog(views, new[] { "A", "MISSING" });
        OpenOffscreen(form);
        var controls = Descendants(form).ToArray();
        var grid = controls.OfType<DataGridView>().Single();
        var ok = controls.OfType<Button>().Single(b => b.Text == "Bronkeuze gebruiken");
        Check(!ok.Enabled && form.SelectedHandles.SequenceEqual(new[] { "A", "MISSING" }), "ontbrekend bronvenster blijft zichtbaar; geen stilzwijgende keuze");
        grid.Rows[3].Cells[0].Value = false;
        Check(ok.Enabled && grid.Rows[2].Cells[0].ReadOnly && grid.Rows[3].Cells[0].ReadOnly, "uitgeschakelde of ontbrekende bron niet opnieuw selecteerbaar");
        controls.OfType<TextBox>().Single().Text = "*tail*";
        Check(!grid.Rows[0].Visible && grid.Rows[1].Visible && form.SelectedHandles.SequenceEqual(new[] { "A" }), "zoeken op deelnaam behoudt verborgen bronkeuze");
        grid.Rows[1].Cells[0].Value = true;
        Check(form.SelectedHandles.SequenceEqual(new[] { "A", "B" }) && controls.OfType<Label>().Any(l => l.Text.Contains("Verschillende kaartschalen")), "meerdere bladen en verschillende kaartschalen zichtbaar");
        controls.OfType<RadioButton>().Single(r => r.Text.StartsWith("Hele tekening")).Checked = true;
        Check(form.SelectedHandles.Count == 0 && ok.Enabled, "hele tekening wist de bronbeperking expliciet");
        controls.OfType<RadioButton>().Single(r => r.Text.StartsWith("Alleen")).Checked = true;
        Check(form.SelectedHandles.SequenceEqual(new[] { "A", "B" }), "wisselen naar hele tekening behoudt vinkjes tot bevestiging");
        grid.Rows[0].Cells[0].Value = false; grid.Rows[1].Cells[0].Value = false;
        Check(!ok.Enabled, "lege kaartselectie vraagt expliciete keuze hele tekening");
    }

    private static void CheckManagedChoices()
    {
        using var composition = new CompositionDialog(new LegendDefinition { CompositionLocked = true }, new[] { Entry("Nieuw") });
        OpenOffscreen(composition);
        var grid = Descendants(composition).OfType<DataGridView>().Single();
        Check(composition.Locked && composition.Approved.Count == 0, "vaste samenstelling keurt voorstellen niet vanzelf goed");
        grid.Rows[0].Cells[0].Value = true;
        Check(composition.Approved.Single().Description == "Nieuw", "expliciet goedgekeurd voorstel wordt opgeslagen");
        using var comparison = new SheetComparisonDialog(new[] { new SheetDifference("sleutel", "versie", "Leiding", "Andere kleur", false) });
        OpenOffscreen(comparison);
        Descendants(comparison).OfType<DataGridView>().Single().Rows[0].Cells[0].Value = true;
        Check(comparison.Exceptions.Single() == new SheetComparisonException("sleutel", "versie"), "bladuitzondering bewaart de huidige verschillen");
        var own = new ManualEntry { Id = "eigen", Layer = "0", Description = "Maaiveld", ComparisonKey = "maaiveld", Status = NlcsStatus.Bestaand,
            ExampleMode = ExampleMode.Fixed, Link = new() { ObjectHandle = "A", MapViewportHandle = "B" } };
        var definition = new LegendDefinition(); definition.Settings.ManualEntries.Add(own);
        using var linked = new LinkedExampleDialog(definition, new[] { new CivilExampleComponent("Line", "Maaiveld", "C") }, "Profiel", new[] { ("B", "Kaartvenster") });
        OpenOffscreen(linked);
        Check(linked.MapViewportHandle == "" && linked.Follow, "nieuw voorbeeld gebruikt globale laagweergave en volgt de bron");
        var target = Descendants(linked).OfType<ComboBox>().Single(c => c.Items.Count > 0 && c.Items[0]!.ToString() == "Nieuwe eigen regel");
        target.SelectedIndex = 1;
        Check(ReferenceEquals(linked.Existing, own) && linked.Description == "Maaiveld" && linked.ComparisonKey == "maaiveld"
            && linked.MapViewportHandle == "B" && !linked.Follow, "bestaande eigen regel behoudt bronmodus en kaartkeuze");
    }

    private static void CheckOverview()
    {
        var entries = new[] { Entry("A"), Entry("B"), Entry("C") };
        var a = new OverviewLegend { Id = "A", Name = "Legenda A", Settings = new(), Entries = entries };
        var b = new OverviewLegend { Id = "B", Name = "Legenda B", Settings = new(), Entries = entries };
        int saves = 0;
        using var form = new OverviewDialog(new[] { a, b }, changes => { Check(changes.Count == 1 && changes[0].Id == "A", "alleen gewijzigde legenda opslaan"); saves++; return null; });
        OpenOffscreen(form);
        var controls = Descendants(form).ToList();
        var sort = controls.OfType<ComboBox>().Single(c => c.Items.Contains("Handmatig"));
        var grid = controls.OfType<DataGridView>().Single();
        var descriptionColumn = grid.Columns[1];
        descriptionColumn.FillWeight = 400;
        sort.SelectedItem = "Handmatig";
        Check(ReferenceEquals(grid.Columns[1], descriptionColumn) && Math.Abs(descriptionColumn.FillWeight - 400) < 0.01f,
            "Volgorde wijzigen behoudt de ingestelde kolombreedte");
        grid.CurrentCell = grid.Rows[2].Cells[1];
        controls.OfType<Button>().Single(c => c.Text == "Naar begin").PerformClick();
        Check((string?)grid.Rows[0].Cells[1].Value == "C", "regel naar begin verplaatsen");
        var legends = controls.OfType<ComboBox>().Single(c => c.Items.OfType<OverviewLegend>().Any());
        legends.SelectedIndex = 1;
        Check((string?)grid.Rows[0].Cells[1].Value == "A" && !b.Changed, "andere legenda blijft gelijk");
        legends.SelectedIndex = 0;
        Check((string?)grid.Rows[0].Cells[1].Value == "C", "volgorde blijft bij wisselen");
        controls.OfType<Button>().Single(c => c.Text == "Toepassen").PerformClick();
        Check(saves == 1 && !a.Changed, "Toepassen slaat eenmaal op");
        CheckButtons(form);
        form.Close();
        var cancelled = new OverviewLegend { Id = "A", Name = "Annuleren", Settings = new(), Entries = entries };
        using var cancel = new OverviewDialog(new[] { cancelled }, _ => { saves++; return null; });
        OpenOffscreen(cancel);
        Descendants(cancel).OfType<ComboBox>().Single(c => c.Items.Contains("Handmatig")).SelectedItem = "Handmatig";
        cancel.DialogResult = DialogResult.Cancel;
        cancel.Close();
        Check(saves == 1, "Annuleren schrijft niets");
    }
    private static LegendEntry Entry(string name) => new() { Status = NlcsStatus.Nieuw, Discipline = "WE", Hoofdgroep = "KL", Element = name, Description = name };
    private static void CheckButtons(Form form)
    {
        foreach (var button in Descendants(form).OfType<Button>().Where(b => b.Visible))
        {
            for (Control? parent = button.Parent; parent is not null; parent = parent.Parent)
                if (parent is ScrollableControl { AutoScroll: true } scroll) scroll.ScrollControlIntoView(button);
            Application.DoEvents();
            var bounds = form.RectangleToClient(button.RectangleToScreen(button.ClientRectangle));
            Check(form.ClientRectangle.Contains(bounds), form.Text + ": knop bereikbaar: " + button.Text + " " + bounds + " binnen " + form.ClientRectangle);
            Check(button.ClientSize.Width >= TextRenderer.MeasureText(button.Text, button.Font).Width, form.Text + ": knoptekst past: " + button.Text);
        }
    }
    private static void OpenOffscreen(Form form)
    {
        form.StartPosition = FormStartPosition.Manual;
        form.Location = Screen.PrimaryScreen!.WorkingArea.Location;
        form.Opacity = 0;
        form.ShowInTaskbar = false;
        form.Show();
        Application.DoEvents();
    }
    private static void Check(bool ok, string message) { _checks++; if (!ok) Errors.Add(message); }
    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach(var nested in Descendants(child)) yield return nested;
        }
    }
}
