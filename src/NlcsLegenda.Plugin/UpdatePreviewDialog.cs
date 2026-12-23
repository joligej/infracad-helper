using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed class UpdatePreviewDialog : LegendDialog
{
    public UpdatePreviewDialog(string name, IReadOnlyList<LegendChange> changes, bool inspectionOnly = false, bool storage = false, bool changedOnly = false)
    {
        Text = storage ? name : (inspectionOnly ? "Broncontrole – " : "Bijwerken – ") + name;
        if (storage) HelpTopic = () => OfflineHelp.Topic("commands", "NLCSLEGENDAOPSLAG");
        else if (changedOnly) HelpTopic = () => OfflineHelp.Topic("commands", "NLCSLEGENDAGEWIJZIGD");
        else if (inspectionOnly) HelpTopic = () => OfflineHelp.Topic("commands", "NLCSLEGENDABRONCONTROLE");

        StartPosition = FormStartPosition.CenterParent;
        ShowIcon = false;
        ShowInTaskbar = false;
        var buttons = new ButtonBar(withApply: false);
        buttons.Ok.Text = inspectionOnly ? "Sluiten" : "Bijwerken";
        buttons.Cancel.Visible = !inspectionOnly;
        AcceptButton = buttons.Ok;
        CancelButton = inspectionOnly ? buttons.Ok : buttons.Cancel;

        if (changes.Count == 0)
        {
            ClientSize = new Size(460, 148);
            MinimumSize = Size;
            Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 8, 16, 8),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = storage ? "Deze tekening bevat geen opgeslagen legenda’s."
                    : inspectionOnly ? "Geen bijzonderheden gevonden bij de broncontrole."
                    : "Geen wijzigingen gevonden."
            });
            Controls.Add(buttons);
            return;
        }

        ClientSize = new Size(950, 580);
        MinimumSize = new Size(540, 330);
        Padding = new Padding(9, 6, 9, 0);
        var grid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            BackgroundColor = SystemColors.Window, BorderStyle = BorderStyle.None, GridColor = SystemColors.ControlLight,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
            DefaultCellStyle = { WrapMode = DataGridViewTriState.True, Padding = new Padding(3) } };
        grid.Columns.Add("change", "Wijziging"); grid.Columns.Add("description", "Regel"); grid.Columns.Add("details", "Bron / voorbeeld / status");
        if (storage)
        {
            grid.Columns[0].HeaderText = "Onderdeel";
            grid.Columns[1].HeaderText = "Naam";
            grid.Columns[2].HeaderText = "Opslag en laatste meting";
        }
        else if (inspectionOnly) grid.Columns[0].HeaderText = "Bevinding";
        grid.Columns[1].FillWeight = 145;
        grid.Columns[2].FillWeight = 260;
        grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Value is not string value) return;
            int width = grid.Columns[e.ColumnIndex].Width - grid.DefaultCellStyle.Padding.Horizontal - 8;
            e.Value = WrapLabel(value, grid.Font, width);
            e.FormattingApplied = true;
        };
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells;
        var filters = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(0, 0, 0, 5) };
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 39));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 61));
        var category = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Toon in lijst" };
        var search = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Zoek in de lijst",
            PlaceholderText = storage ? "Zoek een legenda, bronbestand of laag" : "Zoek op regel, bron of reden" };
        filters.Controls.Add(category, 0, 0);
        filters.Controls.Add(search, 1, 0);

        var groups = changes.GroupBy(c => c.Change).OrderBy(g => g.Key).ToArray();
        category.Items.Add($"Alles ({changes.Count})");
        foreach (var group in groups) category.Items.Add($"{group.Key} ({group.Count()})");
        category.SelectedIndex = 0;
        var summary = new Label { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        void Filter()
        {
            string query = search.Text.Trim();
            IEnumerable<LegendChange> items = category.SelectedIndex > 0 ? groups[category.SelectedIndex - 1] : changes;
            if (query.Length > 0) items = items.Where(c => LayerSearch.Matches($"{c.Change} {c.Description} {c.Details}", query));
            grid.Rows.Clear();
            var rows = items.Select(c =>
            {
                var row = new DataGridViewRow();
                row.CreateCells(grid, c.Change, c.Description, c.Details);
                return row;
            }).ToArray();
            if (rows.Length > 0) grid.Rows.AddRange(rows);
            summary.Text = rows.Length == 0 ? "Geen resultaten" : $"{rows.Length} van {changes.Count} zichtbaar";
            if (!inspectionOnly && rows.Length < changes.Count) summary.Text += ". Het filter geldt alleen voor deze lijst.";
        }
        category.SelectedIndexChanged += (_, _) => Filter();
        search.TextChanged += (_, _) => Filter();
        Controls.Add(grid);
        Controls.Add(filters);
        Controls.Add(summary);
        Controls.Add(buttons);
        Filter();
    }

    // lange laagnamen en paden alleen voor weergave afbreken
    internal static string WrapLabel(string text, Font font, int width)
    {
        if (width < font.Height || text.Length < 4) return text;
        int Measure(string s) => TextRenderer.MeasureText(s, font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
        if (Measure(text) <= width) return text;
        return System.Text.RegularExpressions.Regex.Replace(text, @"\S{4,}", match =>
        {
            string word = match.Value;
            if (Measure(word) <= width) return word;
            var parts = new List<string>();
            while (Measure(word) > width)
            {
                int lo = 1, hi = word.Length;
                while (lo + 1 < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (Measure(word[..mid]) <= width) lo = mid;
                    else hi = mid;
                }
                int split = word.LastIndexOfAny(['\\', '/', '|', '-', '_'], lo - 1) + 1;
                if (split < lo / 2 || split == 0) split = lo;
                if (split < word.Length && char.IsLowSurrogate(word[split])) split++;
                parts.Add(word[..split]);
                word = word[split..];
            }
            parts.Add(word);
            return string.Join("\n", parts);
        });
    }
}
