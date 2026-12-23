using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed class CompositionDialog : LegendDialog
{
    private readonly CheckBox _locked = new() { Text = "Samenstelling vastzetten", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(3, 5, 0, 4) };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, RowHeadersVisible = false, BackgroundColor = SystemColors.Window, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells, DefaultCellStyle = { WrapMode = DataGridViewTriState.True, Padding = new Padding(3) } };
    public bool Locked => _locked.Checked;
    public IReadOnlyList<LegendEntry> Approved => Locked ? _grid.Rows.Cast<DataGridViewRow>()
        .Where(r => !r.Cells[0].ReadOnly && Equals(r.Cells[0].Value, true)).Select(r => (LegendEntry)r.Tag!).ToArray() : [];
    public CompositionDialog(LegendDefinition definition, IReadOnlyList<LegendEntry> proposals, Func<LegendEntry, string>? approvalProblem = null)
    {
        Text = "Samenstelling – " + definition.Name; ClientSize = new Size(880, 530); MinimumSize = new Size(520, 350);
        StartPosition = FormStartPosition.CenterParent; ShowIcon = false; ShowInTaskbar = false;
        Padding = new Padding(9, 4, 9, 0);
        _locked.Checked = definition.CompositionLocked;
        _grid.CurrentCellDirtyStateChanged += (_, _) => { if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Goedkeuren", AutoSizeMode = DataGridViewAutoSizeColumnMode.ColumnHeader });
        _grid.Columns.Add("description", "Voorstel"); _grid.Columns.Add("source", "Bron en status");
        _grid.Columns[1].ReadOnly = _grid.Columns[2].ReadOnly = true; _grid.Columns[2].FillWeight = 220;
        foreach (var entry in proposals)
        {
            string problem = approvalProblem?.Invoke(entry) ?? "";
            var row = _grid.Rows[_grid.Rows.Add(false, entry.DisplayDescription, problem.Length > 0 ? problem : LegendUpdatePlan.Describe(entry))];
            row.Tag = entry; row.Cells[0].ReadOnly = problem.Length > 0;
            if (problem.Length > 0) row.Cells[0].Style.BackColor = SystemColors.Control;
        }
        var help = new Label { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(3, 0, 3, 8) };
        void SizeHelp() => help.MaximumSize = new Size(Math.Max(100, ClientSize.Width - Padding.Horizontal), 0);
        ClientSizeChanged += (_, _) => SizeHelp();
        SizeHelp();
        var search = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Zoek op voorstel, bronlaag of status", AccessibleName = "Zoek een voorstel" };
        var count = new Label { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        var buttons = new ButtonBar(withApply: false);
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;
        void ShowCount()
        {
            int visible = _grid.Rows.GetRowCount(DataGridViewElementStates.Visible);
            count.Text = proposals.Count == 0 ? "Geen nieuwe voorstellen" :
                $"{visible} van {proposals.Count} zichtbaar · {Approved.Count} aangevinkt in totaal";
        }
        void ShowMode()
        {
            help.Text = Locked
                ? proposals.Count == 0 ? "De bestaande regels blijven staan. Nieuwe regels verschijnen eerst als voorstel."
                    : "Vink de voorstellen aan die je wilt toevoegen. De bestaande regels blijven staan."
                : "Bij het bijwerken komen nieuwe regels er automatisch bij. Je uitsluitingen blijven gelden.";
            buttons.Ok.Text = !Locked && definition.CompositionLocked ? "Vrijgeven" : "Opslaan";
            search.Visible = Locked && proposals.Count > 0;
            _grid.Visible = Locked && proposals.Count > 0;
            count.Visible = Locked;
            ShowCount();
        }
        _locked.CheckedChanged += (_, _) => ShowMode();
        _grid.CellValueChanged += (_, _) => ShowCount();
        search.TextChanged += (_, _) =>
        {
            _grid.EndEdit();
            _grid.CurrentCell = null;
            foreach (DataGridViewRow row in _grid.Rows)
                row.Visible = LayerSearch.Matches($"{row.Cells[1].Value} {row.Cells[2].Value}", search.Text);
            ShowCount();
        };
        Controls.Add(_grid);
        Controls.Add(search);
        Controls.Add(help);
        Controls.Add(_locked);
        Controls.Add(count);
        Controls.Add(buttons);
        if (proposals.Count == 0)
        {
            MinimumSize = new Size(460, 220);
            ClientSize = new Size(540, 190);
        }
        ShowMode();
    }
}

internal sealed class SheetComparisonDialog : LegendDialog
{
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        RowHeadersVisible = false, BackgroundColor = SystemColors.Window, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, DefaultCellStyle = { WrapMode = DataGridViewTriState.True } };
    public IReadOnlyList<SheetComparisonException> Exceptions => _grid.Rows.Cast<DataGridViewRow>()
        .Where(r => Equals(r.Cells[0].Value, true)).Select(r => (SheetDifference)r.Tag!).Select(d => new SheetComparisonException(d.Key, d.Fingerprint)).ToArray();
    public SheetComparisonDialog(IReadOnlyList<SheetDifference> differences)
    {
        Text = "Legenda's tussen bladen vergelijken"; ClientSize = new Size(1000, 600); MinimumSize = new Size(540, 350);
        StartPosition = FormStartPosition.CenterParent; ShowIcon = false; ShowInTaskbar = false;
        _grid.CurrentCellDirtyStateChanged += (_, _) => { if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Uitzondering", AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells });
        _grid.Columns.Add("description", "Onderdeel"); _grid.Columns.Add("details", "Verschillen");
        _grid.Columns[1].ReadOnly = _grid.Columns[2].ReadOnly = true; _grid.Columns[2].FillWeight = 250;
        foreach (var d in differences) _grid.Rows[_grid.Rows.Add(d.Accepted, d.Description, d.Details)].Tag = d;
        var help = new Label { Text = differences.Count == 0 ? "Geen verschillen tussen de opgeslagen legendaregels gevonden."
            : "Een uitzondering geldt alleen voor deze teksten en weergaven. Een latere wijziging wordt opnieuw gemeld. Andere tekeningen blijven ongewijzigd.", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8), MaximumSize = new Size(940, 0) };
        SizeChanged += (_, _) => help.MaximumSize = new Size(Math.Max(100, ClientSize.Width - 20), 0);
        var buttons = new ButtonBar(withApply: false); buttons.Ok.Text = "Keuzes opslaan"; AcceptButton = buttons.Ok; CancelButton = buttons.Cancel;
        buttons.Ok.Click += (_, _) => _grid.EndEdit();
        Controls.Add(_grid); Controls.Add(help); Controls.Add(buttons);
    }
}
