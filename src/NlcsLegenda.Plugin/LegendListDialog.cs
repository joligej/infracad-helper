using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed class LegendListDialog : LegendDialog
{
    private readonly ContextMenuStrip? _menu;

    protected override void Dispose(bool disposing)
    {
        if (disposing) _menu?.Dispose();
        base.Dispose(disposing);
    }

    private readonly DataGridView _list = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        RowHeadersVisible = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
        BackgroundColor = SystemColors.Window, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
        DefaultCellStyle = { Padding = new Padding(4), WrapMode = DataGridViewTriState.True }
    };

    public LegendDefinition? Selected => _list.CurrentRow?.Tag as LegendDefinition;
    public string Command { get; private set; } = "Zoom";

    public LegendListDialog(IReadOnlyList<LegendDefinition> legends, Func<LegendDefinition, string> sourceLabel, string? action = null)
    {
        bool manage = action is null;
        Text = manage ? "Legenda’s beheren" : "Legenda kiezen – " + action;
        ClientSize = new Size(800, 490);
        MinimumSize = new Size(500, 330);
        Padding = new Padding(10, 10, 10, 0);
        StartPosition = FormStartPosition.CenterParent;
        ShowIcon = ShowInTaskbar = false;

        var search = new TextBox { Dock = DockStyle.Top, AccessibleName = "Legenda zoeken", TabIndex = 0,
            PlaceholderText = "Zoek op naam, bron, schaal of samenstelling" };
        _list.TabIndex = 1;
        _list.Columns.Add("name", "Legenda");
        _list.Columns.Add("source", "Bron");
        _list.Columns.Add("scale", "Schaal");
        _list.Columns.Add("rows", "Regels");
        _list.Columns.Add("state", "Samenstelling");
        _list.Columns[0].FillWeight = 210;
        _list.Columns[1].FillWeight = 130;
        _list.Columns[2].FillWeight = 75;
        _list.Columns[3].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
        _list.Columns[4].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
        var count = new Label { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        var buttons = new ButtonBar(withApply: false) { TabIndex = 2 };
        buttons.Ok.Text = manage ? "Inzoomen" : "Kiezen";
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;
        var single = new List<Button> { buttons.Ok };
        void Choose(string command)
        {
            Command = command;
            DialogResult = DialogResult.OK;
        }
        if (manage)
        {
            foreach (string command in new[] { "Bijwerken", "Instellingen", "Herkomst" })
            {
                var button = buttons.AddExtra(command);
                button.Click += (_, _) => Choose(command);
                single.Add(button);
            }
            var more = buttons.AddExtra("Meer ▾");
            _menu = new ContextMenuStrip();
            var selected = new List<ToolStripItem>();
            void Add(string label, string command) => selected.Add(_menu.Items.Add(label, null, (_, _) => Choose(command)));
            Add("Naam wijzigen", "Naam");
            Add("Dupliceren", "Dupliceren");
            if (legends.Count > 1) Add("Instellingen overnemen", "Overnemen");
            Add("Als globale standaard gebruiken", "Standaardmaken");
            _menu.Items.Add(new ToolStripSeparator());
            Add("Resetten", "Resetten");
            Add("Verwijderen", "Verwijderen");
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add("Alle legenda’s bijwerken", null, (_, _) => Choose("Alles"));
            _menu.Items.Add("Lege registraties opschonen", null, (_, _) => Choose("Opschonen"));
            more.Click += (_, _) =>
            {
                foreach (var item in selected) item.Enabled = Selected is not null;
                _menu.Show(more, new Point(0, more.Height));
            };
        }

        void Filter()
        {
            var previous = Selected;
            _list.Rows.Clear();
            foreach (var legend in legends)
            {
                string scale = legend.Settings.PaperSpace ? "Papier" : $"1:{legend.Settings.Scale:0.##}";
                string state = legend.CompositionLocked ? "Vastgezet" : "Vrij";
                string source = sourceLabel(legend);
                if (!LayerSearch.Matches($"{legend.Name} {source} {scale} {state}", search.Text)) continue;
                var row = _list.Rows[_list.Rows.Add(legend.Name, source, scale, legend.Rows.Count, state)];
                row.Tag = legend;
                if (legend == previous) _list.CurrentCell = row.Cells[0];
            }
            count.Text = _list.RowCount == 0 ? "Geen legenda gevonden" : $"{_list.RowCount} van {legends.Count} zichtbaar";
            foreach (var button in single) button.Enabled = _list.RowCount > 0;
        }
        search.TextChanged += (_, _) => Filter();
        search.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Down || _list.RowCount == 0) return;
            _list.Focus();
            e.SuppressKeyPress = true;
        };
        _list.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) buttons.Ok.PerformClick(); };
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            buttons.Ok.PerformClick();
        };
        Controls.Add(_list);
        Controls.Add(search);
        Controls.Add(count);
        Controls.Add(buttons);
        Filter();
        Shown += (_, _) => search.Focus();
    }
}
