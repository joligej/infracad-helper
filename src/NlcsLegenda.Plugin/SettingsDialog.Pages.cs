using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed partial class SettingsDialog
{
    private TabPage BuildAlgemeenTab()
    {
        var page = new TabPage("Legenda") { Padding = new Padding(10), AutoScroll = true };
        var root = new SettingsStack();

        var scale = new NumericUpDown { Minimum = 1, Maximum = 1_000_000, Value = (decimal)Math.Clamp(_settings.Scale, 1, 1_000_000), Width = 100 };
        scale.ValueChanged += (_, _) => { _settings.Scale = (double)scale.Value; _saveState?.Refresh(); };
        _resync.Add(() => scale.Value = (decimal)Math.Clamp(_settings.Scale, 1, 1_000_000));
        var title = new TextBox { Text = _settings.Title, Width = 260 };
        title.TextChanged += (_, _) => { _settings.Title = title.Text; _saveState?.Refresh(); };
        _resync.Add(() => title.Text = _settings.Title);
        var margin = new NumericUpDown { Minimum = 0, Maximum = 100, DecimalPlaces = 1, Increment = 0.5M, Value = (decimal)Math.Clamp(_settings.ViewportMarginMm, 0, 100), Width = 80 };
        margin.ValueChanged += (_, _) => { _settings.ViewportMarginMm = (double)margin.Value; _saveState?.Refresh(); };
        _resync.Add(() => margin.Value = (decimal)Math.Clamp(_settings.ViewportMarginMm, 0, 100));

        root.Controls.Add(Group("Schaal en titel",
            LabeledRow("Schaal 1:", scale),
            LabeledRow("Titel:", title),
            BoundCheck("Titel tonen", () => _settings.IncludeTitle, v => _settings.IncludeTitle = v)));
        root.Controls.Add(Group("Viewport",
            BoundCheck("Viewport zelf tekenen", () => _settings.ViewportManual, v => _settings.ViewportManual = v),
            ComboRow("Plaatsingspunt:", () => _settings.ViewportAnchor, v => _settings.ViewportAnchor = v),
            TextRow("Viewportlaag:", () => _settings.ViewportLayer, v => _settings.ViewportLayer = v),
            BoundCheck("Viewportkader plotten", () => _settings.PlotViewportFrame, v => _settings.PlotViewportFrame = v),
            LabeledRow("Marge (mm):", margin)));
        var reset = Buttons();
        AddButton(reset, "Templateopmaak herstellen", () => { _settings.ResetFormattingToTemplate(); SyncAll(); });
        AddButton(reset, "Alle instellingen herstellen", () => { ResetToDefaults(_settings); SyncAll(); });
        root.Controls.Add(Group("Herstellen", reset));
        page.Controls.Add(root);
        return page;
    }

    private static FlowLayoutPanel Buttons() => new()
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Top
    };

    private Control DetailLevel()
    {
        var detail = Buttons();
        foreach (bool compact in new[] { true, false })
        {
            string label = compact ? "Compacte lijnregels" : "Gedetailleerde lijnregels";
            AddButton(detail, label, () => { _settings.SetDetailLevel(compact); SyncAll(); });
        }
        var group = Group("Detailniveau", detail);
        group.Controls[0].Controls.Add(new Label
        {
            Text = "Compact negeert materiaal, diameter en volgnummer bij lijnen. Gedetailleerd houdt ze apart.",
            AutoSize = true
        });
        return group;
    }

    private TabPage BuildInhoudTab()
    {
        var page = new TabPage("Bronnen en inhoud") { Padding = new Padding(10), AutoScroll = true };
        var root = new SettingsStack();

        var sources = Group("Lagen en xrefs");
        var layers = sources.Controls[0];
        var sourceSummary = new Label { AutoSize = true, UseMnemonic = false };
        layers.Controls.Add(sourceSummary);
        var all = XrefChoice();
        layers.Controls.Add(all);
        var choices = Buttons();
        var xrefs = AddButton(choices, "Xrefs…", EditXrefInclusion);
        layers.Controls.Add(choices);
        layers.Controls.Add(BoundCheck("Uitgeschakelde en bevroren lagen meenemen", () => _settings.IncludeInvisibleLayers, v => _settings.IncludeInvisibleLayers = v));
        root.Controls.Add(sources);

        var area = Group("Kaartgebied");
        root.Controls.Add(area);
        var fields = area.Controls[0];
        var viewsBar = Buttons();
        fields.Controls.Add(viewsBar);
        AddButton(viewsBar, "Kaartvensters kiezen…", () => { _sourcePicker?.Invoke(this, _settings); SyncAll(); });
        var clearViews = AddButton(viewsBar, "Kaartgebied wissen", () => { _settings.SourceViewportHandles.Clear(); SyncAll(); });
        var appearance = BoundCheck("Laagweergave uit de gekozen kaartvensters", () => _settings.UseViewportAppearance, v => _settings.UseViewportAppearance = v);
        fields.Controls.Add(appearance);
        var sourceHint = new Label { AutoSize = true };
        fields.Controls.Add(sourceHint);
        void RefreshSources()
        {
            int files = _settings.SourceFiles.Count;
            int views = _settings.SourceViewportHandles.Count;
            bool local = files == 0;
            sourceSummary.Text = files switch
            {
                1 => $"Bronbestand: {System.IO.Path.GetFileName(_settings.SourceFiles[0])}",
                > 1 => $"Deze legenda gebruikt {files} losse DWG’s.",
                _ => views switch
                {
                    0 => "Bron: deze tekening of de opgeslagen selectie.",
                    1 => "Bron: één kaartvenster in deze tekening.",
                    _ => $"Bron: {views} kaartvensters in deze tekening."
                }
            };
            sourceHint.Text = !local
                ? "Kies op het lint Bronbestanden → Tekening om xrefs of kaartvensters te gebruiken."
                : _sourcePicker is null
                    ? "Kies de kaartvensters per legenda bij Lokale instellingen."
                    : views == 0 ? "Zonder kaartvensters geldt de algemene laagweergave." : "";
            sourceHint.Visible = sourceHint.Text.Length > 0;
            all.Visible = local;
            choices.Visible = local;
            xrefs.Enabled = local && _xrefNames.Count > 0;
            appearance.Enabled = local && (views > 0 || _sourcePicker is null);
            viewsBar.Visible = local && _sourcePicker is not null;
            clearViews.Enabled = views > 0;
        }
        _resync.Add(RefreshSources);
        RefreshSources();

        root.Controls.Add(RuleButtons());
        root.Controls.Add(Group("Bijwerken",
            BoundCheck("Binnen het bestaande legendavenster blijven", () => _settings.FitExistingWindow, v => _settings.FitExistingWindow = v),
            BoundCheck("Vorige regels bewaren als een bron ontbreekt of uitstaat", () => _settings.RetainMissingRows, v => _settings.RetainMissingRows = v)));
        root.Controls.Add(Group("Elementsoorten",
            BoundCheck("Lijnen", () => _settings.ToonGeometrie, v => _settings.ToonGeometrie = v),
            BoundCheck("Vlakken", () => _settings.ToonVlakken, v => _settings.ToonVlakken = v),
            BoundCheck("Arceringen", () => _settings.ToonArceringen, v => _settings.ToonArceringen = v),
            BoundCheck("Vlakvullingen", () => _settings.ToonVlakvullingen, v => _settings.ToonVlakvullingen = v),
            BoundCheck("Symbolen", () => _settings.ToonSymbolen, v => _settings.ToonSymbolen = v)));
        root.Controls.Add(Group("Statussen",
            BoundCheck("Nieuw", () => _settings.ToonNieuw, v => _settings.ToonNieuw = v),
            BoundCheck("Bestaand", () => _settings.ToonBestaand, v => _settings.ToonBestaand = v),
            BoundCheck("Vervallen", () => _settings.ToonVervallen, v => _settings.ToonVervallen = v),
            BoundCheck("Tijdelijk", () => _settings.ToonTijdelijk, v => _settings.ToonTijdelijk = v),
            BoundCheck("Revisie", () => _settings.ToonRevisie, v => _settings.ToonRevisie = v)));
        page.Controls.Add(root);
        return page;
    }

    private GroupBox RuleButtons()
    {
        var actions = Buttons();
        if (_composition is not null || _compositionSource is not null)
            AddButton(actions, "Samenstellen…", EditComposition);
        AddButton(actions, "Eigen statussen…", EditStatusMembers);
        AddButton(actions, "Eigen lagen…", EditCustomLayers);
        AddButton(actions, "Blanco regels…", EditBlankEntries);
        return Group("Regels", actions,
            BoundCheck("Putten zonder afzonderlijke putnummers", () => _settings.GenericManholes, v => _settings.GenericManholes = v));
    }

    private TabPage BuildSamenvoegenTab()
    {
        var page = new TabPage("Samenvoegen") { Padding = new Padding(10), AutoScroll = true };
        var root = new SettingsStack();
        root.Controls.Add(new Label { Text = "Vink aan wat mag verschillen binnen één regel. Kleur en patroon blijven bepalend.", AutoSize = true });
        NlcsDrawType? selectedType = null;
        var types = new NlcsDrawType?[] { null, NlcsDrawType.Geometrie, NlcsDrawType.Vlak, NlcsDrawType.Arcering, NlcsDrawType.Vlakvulling, NlcsDrawType.Symbool };
        var typeChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210, AccessibleName = "Samenvoegen: voorbeeldtype" };
        typeChoice.Items.AddRange(new object[] { "Alle typen (standaard)", "Lijnen", "Vlakken", "Arceringen", "Vlakvullingen", "Symbolen" });
        typeChoice.SelectedIndex = 0;
        typeChoice.SelectedIndexChanged += (_, _) => { selectedType = types[typeChoice.SelectedIndex]; SyncAll(); };
        root.Controls.Add(LabeledRow("Voorbeeldtype:", typeChoice));
        var scope = new Label { AutoSize = true, Margin = new Padding(3, 6, 3, 6) };
        void RefreshScope()
        {
            bool Own(bool klic) => selectedType is not null && _settings.MergeRules.Any(r => r.Klic == klic && r.Type == selectedType);
            scope.Text = selectedType is null ? "Geldt voor alle typen zonder eigen keuzes."
                : $"KLIC: {(Own(true) ? "eigen keuzes" : "standaardkeuzes")} · Overige lagen: {(Own(false) ? "eigen keuzes" : "standaardkeuzes")}. Een wijziging geldt alleen voor dit type.";
        }
        _resync.Add(RefreshScope);
        RefreshScope();
        root.Controls.Add(scope);
        var choices = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Top, Padding = new Padding(6) };
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26));
        choices.Controls.Add(new Label { Text = "Kenmerk", AutoSize = true }, 0, 0);
        choices.Controls.Add(new Label { Text = "KLIC", AutoSize = true }, 1, 0);
        choices.Controls.Add(new Label { Text = "Overige lagen", AutoSize = true }, 2, 0);
        int row = 1;
        foreach (var (dimension, label) in new[] {
            (GroupDimension.Soort, "Soorten"), (GroupDimension.Specificatie, "Spanning/druk of specificatie"),
            (GroupDimension.Uitvoering, "Uitvoeringen"), (GroupDimension.Nummer, "Volgnummers"),
            (GroupDimension.Diameter, "Diameters"), (GroupDimension.Materiaal, "Materialen"), (GroupDimension.Netbeheerder, "Netbeheerders") })
        {
            choices.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            choices.Controls.Add(new Label { Text = label, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 5, 0, 5) }, 0, row);
            CheckBox Choice(bool klic, string category)
            {
                var check = BoundCheck("", () => _settings.MergeDimensionsFor(klic, selectedType).Contains(dimension),
                    value => _settings.SetMergeDimension(klic, selectedType, dimension, value));
                check.AccessibleName = category + ": " + label + " samenvoegen";
                check.MinimumSize = new Size(32, 24);
                check.Anchor = AnchorStyles.Left;
                return check;
            }
            choices.Controls.Add(Choice(true, "KLIC"), 1, row);
            if (dimension != GroupDimension.Netbeheerder) choices.Controls.Add(Choice(false, "Overige lagen"), 2, row);
            else choices.Controls.Add(new Label { Text = "—", AutoSize = true }, 2, row);
            row++;
        }
        var comparisons = new GroupBox { Text = "Kenmerken samenvoegen", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6) };
        comparisons.Controls.Add(choices);
        root.Controls.Add(comparisons);
        var defaults = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top };
        foreach (bool klic in new[] { true, false })
        {
            var reset = new Button { Text = (klic ? "KLIC" : "Overige lagen") + ": standaardkeuzes", AutoSize = true, Enabled = false };
            reset.Click += (_, _) => {
                if (selectedType is { } type) _settings.ResetMergeDimensions(klic, type);
                SyncAll();
            };
            _resync.Add(() => reset.Enabled = selectedType is not null && _settings.MergeRules.Any(r => r.Klic == klic && r.Type == selectedType));
            defaults.Controls.Add(reset);
        }
        defaults.Visible = false;
        _resync.Add(() => defaults.Visible = selectedType is not null);
        root.Controls.Add(defaults);
        var detail = DetailLevel();
        root.Controls.Add(detail);
        var lines = Group("Lijnen en vlakcontouren",
            BoundCheck("Verschillende lijnschalen samenvoegen", () => _settings.MergeLineScales, v => _settings.MergeLineScales = v));
        lines.Controls[0].Controls.Add(new Label { Text = "Lijndikte en lijnbreedte moeten gelijk zijn.", AutoSize = true });
        var hatches = Group("Arceringen",
            BoundCheck("Verschillende arceerschalen samenvoegen", () => _settings.MergeHatchScales, v => _settings.MergeHatchScales = v),
            BoundCheck("Verschillende arceerhoeken samenvoegen", () => _settings.MergeHatchAngles, v => _settings.MergeHatchAngles = v));
        hatches.Controls[0].Controls.Add(new Label { Text = "Eén voorbeeld bepaalt de schaal en hoek.", AutoSize = true });
        var symbols = Group("Symbolen",
            BoundCheck("Verschillende groottes samenvoegen", () => _settings.MergeSymbolSizes, v => _settings.MergeSymbolSizes = v),
            BoundCheck("Verschillende draairichtingen samenvoegen", () => _settings.MergeSymbolRotations, v => _settings.MergeSymbolRotations = v),
            BoundCheck("Verschillende attribuutteksten samenvoegen", () => _settings.MergeSymbolAttributes, v => _settings.MergeSymbolAttributes = v));
        symbols.Controls[0].Controls.Add(new Label { Text = "Vorm en spiegeling blijven bepalend. Pas de grootte van het voorbeeld aan bij Opmaak.", AutoSize = true });
        root.Controls.AddRange(new Control[] { lines, hatches, symbols });
        _resync.Add(() => {
            detail.Visible = selectedType is null or NlcsDrawType.Geometrie;
            lines.Visible = selectedType is null or NlcsDrawType.Geometrie or NlcsDrawType.Vlak;
            hatches.Visible = selectedType is null or NlcsDrawType.Arcering;
            symbols.Visible = selectedType is null or NlcsDrawType.Symbool;
        });
        var statuses = Group("Statussen (alle typen)",
            BoundCheck("Gelijke statussen samenvoegen", () => _settings.MergeIdenticalStatuses, v => _settings.MergeIdenticalStatuses = v));
        statuses.Controls[0].Controls.Add(new Label { Text = "Alleen als alle oorspronkelijke voorbeelden hetzelfde uiterlijk hebben.", AutoSize = true });
        root.Controls.Add(statuses);
        var textOptions = Group("Tekst (alle typen)", BoundCheck("Samengevoegde waarden tonen", () => _settings.ShowMergedValues, v => _settings.ShowMergedValues = v));
        textOptions.Controls[0].Controls.Add(new Label { Text = "Bijvoorbeeld Leiding (200, 300) of alleen Leiding.", AutoSize = true });
        textOptions.Controls[0].Controls.Add(BoundCheck("Lege KLIC-teksten weglaten", () => _settings.SuppressKlicPlaceholders, v => _settings.SuppressKlicPlaceholders = v));
        root.Controls.Add(textOptions);

        var data = new Button { Text = "Extra KLIC-velden…", AutoSize = true };
        data.Click += (_, _) =>
        {
            using var dialog = new KlicOptionsDialog(_settings.Klic);
            if (dialog.ShowDialog(this) == DialogResult.OK) { _settings.Klic = dialog.Result; SyncAll(); }
        };
        root.Controls.Add(data);
        page.Controls.Add(root);
        return page;
    }

    internal static Panel LabeledRow(string label, Control control) => new SettingsRow(label, control);

    private TabPage BuildOpmaakTab()
    {
        var page = new TabPage("Opmaak") { Padding = new Padding(10), AutoScroll = true };
        var root = new SettingsStack();

        root.Controls.Add(Group("Weergave",
            BoundCheck("Kader rond legenda", () => _settings.DrawBorder, v => _settings.DrawBorder = v),
            BoundCheck("Lichte voorbeelden omranden bij plotten", () => _settings.OutlineLightSamples, v => _settings.OutlineLightSamples = v),
            BoundCheck("Kader per voorbeeldvak", () => _settings.DrawSwatchFrame, v => _settings.DrawSwatchFrame = v),
            BoundCheck("Exploderen bij plaatsen", () => _settings.ExplodeOnPlace, v => _settings.ExplodeOnPlace = v),
            NumRow("Factor arceerschaal:", () => _settings.HatchScaleFactor, v => _settings.HatchScaleFactor = v, 0.01M, 100M, 2, 0.1M)));
        root.Controls.Add(Group("Symbolen",
            BoundCheck("Symboolblokken invoegen", () => _settings.InsertSymbolBlocks, v => _settings.InsertSymbolBlocks = v),
            BoundCheck("Passend maken in het voorbeeldvak", () => _settings.NormalizeSymbols, v => _settings.NormalizeSymbols = v)));
        root.Controls.Add(Group("Volgorde en koppen",
            ComboRow("Sortering:", () => _settings.SortMode, v => _settings.SortMode = v),
            BoundCheck("Statuskoppen tonen", () => _settings.IncludeGroupHeaders, v => _settings.IncludeGroupHeaders = v),
            BoundCheck("Subkoppen per hoofdgroep tonen", () => _settings.IncludeHoofdgroepHeaders, v => _settings.IncludeHoofdgroepHeaders = v)));
        root.Controls.Add(Group("Kolommen",
            IntRow("Vast aantal (0 = auto):", () => _settings.Columns, v => _settings.Columns = v, 0, 20),
            IntRow("Max. regels per kolom:", () => _settings.MaxRowsPerColumn, v => _settings.MaxRowsPerColumn = v, 1, 1000, 80),
            BoundCheck("Kolommen balanceren", () => _settings.BalanceColumns, v => _settings.BalanceColumns = v),
            BoundCheck("Statusgroep bijeenhouden als die in één kolom past", () => _settings.KeepStatusGroupsTogether, v => _settings.KeepStatusGroupsTogether = v),
            NumRow("Max. hoogte (mm, 0 = uit):", () => _settings.MaxLegendHeightMm, v => _settings.MaxLegendHeightMm = v, 0, 10000, 1, 5)));
        root.Controls.Add(Group("Stijl en lagen",
            TextRow("Tekststijl (leeg = NLCS-ISO):", () => _settings.TextStyle, v => _settings.TextStyle = v, 180),
            TextRow("Kaderlaag:", () => _settings.FrameLayer, v => _settings.FrameLayer = v, 180),
            TextRow("Hulpkaders (niet plotten):", () => _settings.SwatchFrameLayer, v => _settings.SwatchFrameLayer = v, 180),
            TextRow("Tekstlaag omschrijvingen:", () => _settings.TextLayer, v => _settings.TextLayer = v, 180),
            TextRow("Tekstlaag koppen/titel:", () => _settings.HeaderTextLayer, v => _settings.HeaderTextLayer = v, 180)));
        page.Controls.Add(root);
        return page;
    }

    private TabPage BuildTekstenTab()
    {
        var page = new TabPage("Teksten") { Padding = new Padding(10), AutoScroll = true };
        var root = new SettingsStack();

        var descriptions = Buttons();
        AddButton(descriptions, "Omschrijvingen…", EditDescriptions);
        root.Controls.Add(Group("Omschrijvingen",
            BoundCheck("Omschrijvingen tonen", () => _settings.IncludeText, v => _settings.IncludeText = v),
            BoundCheck("Algemeen deel tonen", () => _settings.IncludeGeneralDescription, v => _settings.IncludeGeneralDescription = v),
            TextRow("Scheidingsteken:", () => _settings.GeneralSeparator, v => _settings.GeneralSeparator = v),
            descriptions));

        var remarks = Buttons();
        AddButton(remarks, "Opmerkingen…", EditRemarks);
        root.Controls.Add(Group("Opmerkingen",
            BoundCheck("Opmerkingen tonen", () => _settings.IncludeRemarks, v => _settings.IncludeRemarks = v),
            remarks));
        root.Controls.Add(Group("Netbeheerders",
            BoundCheck("Beheerdernamen in de legenda tonen", () => _settings.ShowProviderNames, v => _settings.ShowProviderNames = v),
            BoundCheck("Leesbare beheerdernamen (broncode blijft bewaard)", () => _settings.ReadableProviderNames, v => _settings.ReadableProviderNames = v)));
        var project = Buttons();
        AddButton(project, "Projectbestand kiezen…", () =>
        {
            using var dialog = new OpenFileDialog { Filter = "Projectomschrijvingen (*.json)|*.json", CheckFileExists = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try { ProjectDescriptions.Load(dialog.FileName); _settings.ProjectDescriptionsPath = dialog.FileName; SyncAll(); }
            catch (Exception ex) when (!ExceptionSafety.IsFatal(ex)) { MessageBox.Show(this, ex.Message, "Projectomschrijvingen"); }
        });
        AddButton(project, "Projectbestand opslaan…", () =>
        {
            using var dialog = new SaveFileDialog { Filter = "Projectomschrijvingen (*.json)|*.json", DefaultExt = "json", FileName = "projectomschrijvingen.json" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var profile = _settings.ProjectDescriptionsPath.Length > 0 ? ProjectDescriptions.Load(_settings.ProjectDescriptionsPath) : new ProjectDescriptions();
                profile.Descriptions.MergeFrom(_settings.DescriptionOverrides); profile.Save(dialog.FileName);
                _settings.ProjectDescriptionsPath = dialog.FileName; SyncAll();
            }
            catch (Exception ex) when (!ExceptionSafety.IsFatal(ex)) { MessageBox.Show(this, ex.Message, "Projectomschrijvingen"); }
        });
        root.Controls.Add(Group("Projectomschrijvingen",
            TextRow("Projectbestand (.json):", () => _settings.ProjectDescriptionsPath, v => _settings.ProjectDescriptionsPath = v),
            project));
        root.Controls.Add(Group("Statuslabels",
            TextRow("Nieuw:", () => _settings.LabelNieuw, v => _settings.LabelNieuw = v, 160),
            TextRow("Bestaand:", () => _settings.LabelBestaand, v => _settings.LabelBestaand = v, 160),
            TextRow("Vervallen:", () => _settings.LabelVervallen, v => _settings.LabelVervallen = v, 160),
            TextRow("Tijdelijk:", () => _settings.LabelTijdelijk, v => _settings.LabelTijdelijk = v, 160),
            TextRow("Revisie:", () => _settings.LabelRevisie, v => _settings.LabelRevisie = v, 160)));
        root.Controls.Add(Group("Voet- en datumregel",
            BoundCheck("Voetregel tonen", () => _settings.IncludeFooter, v => _settings.IncludeFooter = v),
            BoundCheck("Datum tonen", () => _settings.IncludeDate, v => _settings.IncludeDate = v),
            TextRow("Schaalnotatie:", () => _settings.ScaleFormat, v => _settings.ScaleFormat = v),
            TextRow("Datumnotatie:", () => _settings.DateFormat, v => _settings.DateFormat = v)));
        page.Controls.Add(root);
        return page;
    }

    private TabPage BuildHoeveelhedenTab()
    {
        var page = new TabPage("Hoeveelheden") { Padding = new Padding(10), AutoScroll = true };
        var root = new SettingsStack();

        root.Controls.Add(Group("Hoeveelheden",
            BoundCheck("Hoeveelheden tonen", () => _settings.IncludeQuantities, v => _settings.IncludeQuantities = v),
            IntRow("Decimalen:", () => _settings.QuantityDecimals, v => _settings.QuantityDecimals = v, 0, 6),
            NumRow("Kolombreedte hoeveelheden (mm):", () => _settings.QuantityColumnWidthMm, v => _settings.QuantityColumnWidthMm = v, 1, 200, 1, 0.5M)));
        root.Controls.Add(Group("Eenheden",
            TextRow("Aantal:", () => _settings.UnitCount, v => _settings.UnitCount = v, 100),
            TextRow("Lengte:", () => _settings.UnitLength, v => _settings.UnitLength = v, 100),
            TextRow("Oppervlak:", () => _settings.UnitArea, v => _settings.UnitArea = v, 100)));
        root.Controls.Add(Group("Totaalregel",
            BoundCheck("Totaalregel tonen", () => _settings.IncludeTotalsRow, v => _settings.IncludeTotalsRow = v),
            TextRow("Voorvoegsel:", () => _settings.TotalsPrefix, v => _settings.TotalsPrefix = v, 160)));
        page.Controls.Add(root);
        return page;
    }

    private TabPage BuildSchaalbalkTab()
    {
        var page = new TabPage("Schaalbalk") { Padding = new Padding(10), AutoScroll = true };
        var root = new SettingsStack();

        root.Controls.Add(Group("Schaalbalk",
            BoundCheck("Schaalbalk tonen", () => _settings.IncludeScaleBar, v => _settings.IncludeScaleBar = v),
            IntRow("Aantal segmenten:", () => _settings.ScaleBarSegments, v => _settings.ScaleBarSegments = v, 1, 50),
            NumRow("Meters per segment (0 = auto):", () => _settings.ScaleBarSegmentMeters, v => _settings.ScaleBarSegmentMeters = v, 0, 10000, 2, 1),
            NumRow("Hoogte (mm):", () => _settings.ScaleBarHeightMm, v => _settings.ScaleBarHeightMm = v, 0.5M, 50, 1, 0.5M)));
        page.Controls.Add(root);
        return page;
    }

    private TabPage BuildMatenTab()
    {
        var page = new TabPage("Maten") { Padding = new Padding(10), AutoScroll = true };
        var root = new SettingsStack();
        root.Controls.Add(new Label { Text = "Maten in millimeters op papier.", AutoSize = true });
        root.Controls.Add(Group("Voorbeeld en tekst",
            NumRow("Breedte voorbeeldvak:", () => _settings.SwatchWidthMm, v => _settings.SwatchWidthMm = v, 1, 200, 1, 0.5M),
            NumRow("Hoogte voorbeeldvak:", () => _settings.SwatchHeightMm, v => _settings.SwatchHeightMm = v, 1, 200, 1, 0.5M),
            NumRow("Regelafstand:", () => _settings.RowPitchMm, v => _settings.RowPitchMm = v, 1, 100, 4, 0.1M),
            NumRow("Factor regelhoogte:", () => _settings.LineSpacingFactor, v => _settings.LineSpacingFactor = v, 0.25M, 4, 3, 0.01M),
            NumRow("Breedte opmerkingen:", () => _settings.RemarksWidthMm, v => _settings.RemarksWidthMm = v, 1, 500, 4, 1),
            NumRow("Afstand voorbeeld tot tekst:", () => _settings.TextGapMm, v => _settings.TextGapMm = v, 0, 50, 4, 0.5M),
            NumRow("Teksthoogte omschrijving:", () => _settings.TextHeightMm, v => _settings.TextHeightMm = v, 0.5M, 50, 2, 0.1M),
            NumRow("Teksthoogte kopregel:", () => _settings.HeaderTextHeightMm, v => _settings.HeaderTextHeightMm = v, 0.5M, 50, 2, 0.1M),
            NumRow("Teksthoogte titel:", () => _settings.TitleTextHeightMm, v => _settings.TitleTextHeightMm = v, 0.5M, 50, 2, 0.1M),
            NumRow("Afstand titel tot kop:", () => _settings.HeaderSpacingMm, v => _settings.HeaderSpacingMm = v, 0, 50, 4, 0.5M)));
        root.Controls.Add(Group("Kolommen en kader",
            NumRow("Kolombreedte:", () => _settings.ColumnWidthMm, v => _settings.ColumnWidthMm = v, 1, 500, 1, 1),
            NumRow("Afstand tussen kolommen:", () => _settings.ColumnGapMm, v => _settings.ColumnGapMm = v, 0, 100, 1, 0.5M),
            NumRow("Breedte hoeveelheden:", () => _settings.QuantityColumnWidthMm, v => _settings.QuantityColumnWidthMm = v, 1, 200, 1, 0.5M),
            NumRow("Kadermarge:", () => _settings.BorderMarginMm, v => _settings.BorderMarginMm = v, 0, 50, 1, 0.5M)));
        page.Controls.Add(root);
        return page;
    }
}
