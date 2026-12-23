using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed class RowChoiceDialog : LegendDialog
{
    private readonly TextBox _description = new() { Dock = DockStyle.Top };
    private readonly ComboBox _scope = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox _exclude = new() { Text = "Uit de legenda houden", AutoSize = true, Dock = DockStyle.Top };
    private readonly ComboBox _exampleMode = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _comparison = new() { Dock = DockStyle.Top };
    public string ComparisonKey => _comparison.Text.Trim();
    public ExampleMode ExampleMode => (ExampleMode)_exampleMode.SelectedIndex;
    public string Description => _description.Text.Trim();
    public bool Excluded => _exclude.Checked;
    public ChoiceScope Scope => (ChoiceScope)_scope.SelectedIndex;
    public RowChoiceDialog(LegendEntry entry)
    {
        Text = "Legendaregel aanpassen"; ClientSize = new Size(650, 420); MinimumSize = new Size(440, 310);
        StartPosition = FormStartPosition.CenterParent; ShowIcon = false; ShowInTaskbar = false;
        var details = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Top, Height = 135, ScrollBars = ScrollBars.Vertical, TabStop = false,
            Text = LegendUpdatePlan.Describe(entry) + Environment.NewLine + entry.VariantDetails + Environment.NewLine + Environment.NewLine + VariantExplanation(entry) };
        _description.Text = entry.Description; _comparison.Text = entry.ComparisonKey;
        _exampleMode.Items.AddRange(new object[] { "Bron volgen (actuele weergave)", "Voorbeeld vastzetten (afwijkingen melden)" });
        _exampleMode.SelectedIndex = (int)entry.ExampleMode;
        _exampleMode.Enabled = entry.CanFollowSource && (entry.CapturedSampleBlock.Length > 0 || entry.SampleBlock.Length > 0);
        _scope.Items.AddRange(new object[] { "Deze variant", "Deze bronlaag en objectsoort", "Dit bronsymbool op deze laag" });
        _scope.SelectedIndex = 0;
        _scope.Enabled = !entry.IsManual && !entry.Retained;
        _exclude.Checked = entry.SourceExcluded == true;
        var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10), ColumnCount = 1 };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.Controls.Add(new Label { Text = "Eigen omschrijving", AutoSize = true }); top.Controls.Add(_description);
        top.Controls.Add(new Label { Text = "Toepassen op", AutoSize = true }); top.Controls.Add(_scope); top.Controls.Add(_exclude);
        top.Controls.Add(new Label { Text = entry.CanFollowSource ? "Voorbeeld" : "Voorbeeld (koppel eerst een bron om deze te volgen)", AutoSize = true });
        top.Controls.Add(_exampleMode);
        top.Controls.Add(new Label { Text = "Onderdeelnaam voor vergelijking tussen bladen (optioneel)", AutoSize = true }); top.Controls.Add(_comparison);
        var buttons = new ButtonBar(withApply: false); AcceptButton = buttons.Ok; CancelButton = buttons.Cancel;
        var content = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        content.Controls.Add(details); content.Controls.Add(top);
        Controls.Add(content); Controls.Add(buttons);
        ActiveControl = _description;
    }

    internal static string VariantExplanation(LegendEntry entry)
    {
        string symbols = string.Join(", ", entry.Sources.Select(s => s.Symbol).Where(s => s.Length > 0).Distinct());
        return (symbols.Length > 0 ? "Bronblok: " + symbols + Environment.NewLine : "")
            + "Verschillen in kleur, lijnpatroon, lijndikte en transparantie blijven afzonderlijk. "
            + (entry.SymbolLayer is not null ? "Voor symbolen staan grootte, draairichting en attribuuttekst apart in Instellingen > Samenvoegen. Een grootteklasse of puttype in de bloknaam blijft apart; kies Overzicht > Samenvoegen om zulke klassen met een hoofdvoorbeeld te combineren. " : "")
            + "Soort, specificatie, uitvoering, nummer, beheerder, diameter en materiaal zijn daar per voorbeeldtype instelbaar. "
            + "Een aangevinkte samenvoegoptie negeert dat verschil."
            + (entry.Sources.Select(s => s.Status).Distinct().Count() > 1 ? " Deze regel combineert meerdere statussen." : "");
    }
}

internal sealed class SourceMatchDialog : LegendDialog
{
    private readonly DataGridView _list = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false, RowHeadersVisible = false,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        BackgroundColor = SystemColors.Window, GridColor = SystemColors.ControlLight,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells, DefaultCellStyle = { WrapMode = DataGridViewTriState.True }
    };
    private readonly CheckBox _keep = new() { Text = "Bestaand voorbeeld vastzetten", AutoSize = true };
    public LegendEntry? Selected => _list.SelectedRows.Count == 1 ? _list.SelectedRows[0].Tag as LegendEntry : null;
    public bool KeepExample => _keep.Checked;
    public SourceMatchDialog(LegendEntry previous, IEnumerable<LegendEntry> candidates, Action<Form, LegendEntry>? preview = null,
        Func<IReadOnlyList<LegendEntry>>? more = null, bool selection = false)
    {
        Text = "Bron koppelen – " + previous.Description; ClientSize = new Size(900, 480); MinimumSize = new Size(500, 320);
        StartPosition = FormStartPosition.CenterParent; ShowIcon = false; ShowInTaskbar = false;
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6) };
        var search = new TextBox { Width = 260, PlaceholderText = "Zoek op laag, symbool of omschrijving" };
        var related = new CheckBox { Text = "Alleen eerdere bronobjecten", AutoSize = true };
        var count = new Label { AutoSize = true, Padding = new Padding(0, 5, 0, 0) };
        top.Controls.Add(search);
        top.Controls.Add(related);
        top.Controls.Add(count);
        foreach (var name in new[] { "Omschrijving", "Status", "Soort", "Weergave", "Bronlaag" })
            _list.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = name, SortMode = DataGridViewColumnSortMode.NotSortable, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 85, FillWeight = name is "Bronlaag" or "Omschrijving" ? 160 : 90
            });
        bool own = previous.IsManual && !previous.Retained;
        _keep.Enabled = previous.SampleBlock.Length > 0 || previous.CapturedSampleBlock.Length > 0;
        _keep.Checked = _keep.Enabled && previous.ExampleMode == ExampleMode.Fixed;
        var buttons = new ButtonBar(withApply: false); buttons.Ok.Text = "Koppelen"; AcceptButton = buttons.Ok; CancelButton = buttons.Cancel;
        FormClosing += (_, e) => { if (DialogResult == DialogResult.OK && Selected is null) { e.Cancel = true; DialogResult = DialogResult.None; } };
        var previews = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(8) };
        void Show(LegendEntry? entry)
        {
            if (entry is null || preview is null) return;
            try { preview(this, entry); }
            catch (Exception ex) when (!ExceptionSafety.IsFatal(ex)) { MessageBox.Show(this, ex.Message, "Voorbeeld", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
        var oldSample = new Button { Text = "Vorig voorbeeld", AutoSize = true, Enabled = preview is not null && _keep.Enabled };
        var candidate = new Button { Text = "Bron bekijken", AutoSize = true };
        oldSample.Click += (_, _) => Show(previous); candidate.Click += (_, _) => Show(Selected);
        previews.Controls.Add(oldSample);
        previews.Controls.Add(candidate);
        previews.Controls.Add(_keep);
        var rows = new List<(LegendEntry Entry, bool Related, string[] Values)>();
        void SelectRow()
        {
            buttons.Ok.Enabled = Selected is not null;
            candidate.Enabled = buttons.Ok.Enabled && preview is not null;
        }
        void Fill()
        {
            var selected = Selected;
            _list.Rows.Clear();
            int index = -1;
            string query = search.Text;
            foreach (var row in rows.Where(r => (!related.Checked || r.Related)
                && LayerSearch.Matches(string.Join(" ", r.Values), query)))
            {
                int i = _list.Rows.Add(row.Values);
                _list.Rows[i].Tag = row.Entry;
                if (row.Entry == selected) index = i;
            }
            _list.CurrentCell = index < 0 ? null : _list.Rows[index].Cells[0];
            if (index < 0) _list.ClearSelection();
            count.Text = rows.Count == 0 ? "Geen geschikte bron gevonden"
                : _list.Rows.Count == 0 ? "Geen zoekresultaten" : $"{_list.Rows.Count} van {rows.Count}";
            SelectRow();
        }
        void LoadSources(IEnumerable<LegendEntry> entries, bool initial)
        {
            var available = entries.Where(e => e != previous && !e.IsManual && !e.IsBlank && !e.Retained
                && e.Sources.Count > 0 && (own || e.Status == previous.Status)).Distinct().ToList();
            var old = new SavedLegendRow { Sources = previous.Sources.ToList() };
            var matches = new LegendMatches(new[] { old }, available).For(old).ToHashSet();
            rows.Clear();
            foreach (var entry in available.OrderByDescending(matches.Contains).ThenBy(e => e.DisplayDescription))
            {
                var symbols = entry.Sources.Select(s => s.Symbol).Append(entry.AppearanceLabel).Where(s => s.Length > 0).Distinct();
                rows.Add((entry, matches.Contains(entry), new[] { entry.DisplayDescription, entry.StatusGroupId,
                    string.Join(", ", entry.Sources.Select(s => s.Type).Distinct()), string.Join(", ", symbols),
                    string.Join(", ", entry.Sources.Select(s => s.Layer).Distinct()) }));
            }
            related.Enabled = matches.Count > 0 && matches.Count < rows.Count;
            related.Checked = initial && previous.Retained && related.Enabled;
            Fill();
        }
        if (more is not null)
        {
            var expand = new Button { Text = "Andere bronnen zoeken", AutoSize = true };
            expand.Click += (_, _) =>
            {
                UseWaitCursor = true;
                try { LoadSources(more(), false); expand.Enabled = false; }
                catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
                { MessageBox.Show(this, ex.Message, "Bronnen", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                finally { UseWaitCursor = false; }
            };
            top.Controls.Add(expand);
        }
        else if (selection)
            top.Controls.Add(new Label { AutoSize = true, Text = "Voor een ander object wijzig je eerst de selectie via Legenda’s > Herkomst." });
        LoadSources(candidates, true);
        search.TextChanged += (_, _) => Fill();
        related.CheckedChanged += (_, _) => Fill();
        _list.SelectionChanged += (_, _) => SelectRow();
        _list.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && Selected is not null) DialogResult = DialogResult.OK; };
        Controls.Add(_list); Controls.Add(top); Controls.Add(previews); Controls.Add(buttons);
        Shown += (_, _) => { _list.ClearSelection(); search.Focus(); };
    }
}
