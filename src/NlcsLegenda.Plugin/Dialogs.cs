using System.ComponentModel;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed class ButtonBar : TableLayoutPanel
{
    private readonly FlowLayoutPanel _extras = new() { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private readonly FlowLayoutPanel _actions;
    public Button Ok { get; }
    public Button Cancel { get; }
    public Button? Apply { get; }

    public ButtonBar(bool withApply)
    {
        Dock = DockStyle.Bottom;
        ColumnCount = 1;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        _actions = actions;
        Controls.Add(_extras, 0, 0);
        Controls.Add(actions, 0, 1);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(8, 6, 8, 8);

        Ok = MakeButton("Opslaan", DialogResult.OK);
        Cancel = MakeButton("Annuleren", DialogResult.Cancel);
        actions.Controls.Add(Ok);
        actions.Controls.Add(Cancel);
        if (withApply)
        {
            Apply = MakeButton("Toepassen", DialogResult.None);
            actions.Controls.Add(Apply);
        }
    }

    public void AddHelp(Action open)
    {
        if (_actions.Controls.Cast<Control>().Concat(_extras.Controls.Cast<Control>()).Any(c => c.Name == "HelpButton")) return;
        var button = MakeButton("Hulp", DialogResult.None);
        button.MinimumSize = Size.Empty;
        button.Padding = new Padding(4, 2, 4, 2);
        button.AccessibleDescription = "Uitleg bij dit venster, ook met F1";
        (_extras.Controls.Count > 0 ? _extras : _actions).Controls.Add(button);
        button.Name = "HelpButton";
        button.Click += (_, _) => open();
    }

    public Button AddExtra(string text)
    {
        var button = MakeButton(text, DialogResult.None);
        _extras.Controls.Add(button);
        return button;
    }

    private static Button MakeButton(string text, DialogResult result) => new()
    {
        Text = text,
        DialogResult = result,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        MinimumSize = new Size(92, 28),
        Padding = new Padding(10, 2, 10, 2),
        Margin = new Padding(6, 3, 0, 0),
        UseVisualStyleBackColor = true
    };
}

internal sealed class CustomStatusDialog : LegendDialog
{
    private readonly List<CustomStatus> _statuses;
    private readonly IReadOnlyList<(string Key, string Label)> _available;
    private readonly ListBox _statusList = new() { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
    private readonly CheckedListBox _members = new() { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, CheckOnClick = true };
    private bool _loading;

    public CustomStatusDialog(IReadOnlyList<CustomStatus> initial, IReadOnlyList<(string Key, string Label)> available)
    {
        _statuses = initial.Select(c => c.Clone()).ToList();
        _available = available;

        Text = "NLCS Legenda \u2013 eigen statussen";
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(640, 440);
        MinimumSize = new Size(520, 320);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;

        var split = new SplitContainer { Dock = DockStyle.Fill, Size = ClientSize, SplitterDistance = 220 };

        var leftButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
        AddButton(leftButtons, "Nieuw", () =>
        {
            var n = Prompt("Naam van de status:");
            if (string.IsNullOrWhiteSpace(n)) return;
            if (NameExists(n.Trim(), -1)) { WarnDuplicate(n.Trim()); return; }
            _statuses.Add(new CustomStatus { Name = n.Trim() });
            ReloadStatuses(_statuses.Count - 1);
        });
        AddButton(leftButtons, "Hernoemen", () =>
        {
            int i = _statusList.SelectedIndex;
            if (i < 0) return;
            var n = Prompt("Nieuwe naam:", _statuses[i].Name);
            if (string.IsNullOrWhiteSpace(n)) return;
            if (NameExists(n.Trim(), i)) { WarnDuplicate(n.Trim()); return; }
            _statuses[i].Name = n.Trim();
            ReloadStatuses(i);
        });
        AddButton(leftButtons, "Verwijderen", () =>
        {
            int i = _statusList.SelectedIndex;
            if (i < 0) return;
            _statuses.RemoveAt(i);
            ReloadStatuses(Math.Min(i, _statuses.Count - 1));
        });
        split.Panel1.Controls.Add(_statusList);
        split.Panel1.Controls.Add(leftButtons);

        var memberLabel = new Label { Dock = DockStyle.Top, Text = "Toegewezen regels:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft };
        split.Panel2.Controls.Add(_members);
        split.Panel2.Controls.Add(memberLabel);

        _statusList.SelectedIndexChanged += (_, _) => { if (!_loading) LoadMembers(); };
        _members.ItemCheck += OnMemberCheck;

        var buttons = new ButtonBar(withApply: false);
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;

        Controls.Add(split);
        Controls.Add(buttons);

        ReloadStatuses(_statuses.Count > 0 ? 0 : -1);
    }

    public List<CustomStatus> Result => _statuses;

    private bool NameExists(string name, int excludeIndex)
    {
        for (int i = 0; i < _statuses.Count; i++)
            if (i != excludeIndex && string.Equals(_statuses[i].Name, name, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private void WarnDuplicate(string name) =>
        MessageBox.Show(this, $"Er bestaat al een status met de naam \u201c{name}\u201d.", "NLCS Legenda",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private void ReloadStatuses(int select)
    {
        _statusList.BeginUpdate();
        _statusList.Items.Clear();
        foreach (var s in _statuses)
            _statusList.Items.Add($"{s.Name} ({s.Members.Count})");
        _statusList.EndUpdate();
        if (select >= 0 && select < _statusList.Items.Count)
            _statusList.SelectedIndex = select;
        else
            LoadMembers();
    }

    private void LoadMembers()
    {
        _loading = true;
        _members.BeginUpdate();
        _members.Items.Clear();
        int sel = _statusList.SelectedIndex;
        var members = sel >= 0 ? _statuses[sel].Members : null;
        foreach (var (key, label) in _available)
            _members.Items.Add(label, members is not null && members.Contains(key, StringComparer.OrdinalIgnoreCase));
        _members.EndUpdate();
        _members.Enabled = sel >= 0;
        _loading = false;
    }

    private void OnMemberCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_loading) return;
        int sel = _statusList.SelectedIndex;
        if (sel < 0) return;
        var key = _available[e.Index].Key;
        var members = _statuses[sel].Members;
        if (e.NewValue == CheckState.Checked)
        {
            CustomStatus.Assign(_statuses, _statuses[sel], key);
        }
        else
        {
            members.RemoveAll(m => string.Equals(m, key, StringComparison.OrdinalIgnoreCase));
        }
        _loading = true;
        for (int i = 0; i < _statuses.Count; i++)
            _statusList.Items[i] = $"{_statuses[i].Name} ({_statuses[i].Members.Count})";
        _loading = false;
    }

    private string? Prompt(string label, string initial = "")
    {
        using var dlg = new LegendDialog
        {
            Text = label,
            Font = SystemFonts.MessageBoxFont,
            ClientSize = new Size(320, 110),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false,
            ShowIcon = false,
            MinimizeBox = false,
            MaximizeBox = false
        };
        var tb = new TextBox { Text = initial, Dock = DockStyle.Top, Margin = new Padding(8) };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom };
        dlg.AcceptButton = ok;
        dlg.Controls.Add(tb);
        dlg.Controls.Add(ok);
        return dlg.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
    }
}

internal sealed class RemarksEditDialog : LegendDialog
{
    private readonly TextBox _title;
    private readonly TextBox _body;

    public RemarksEditDialog(string title, string body)
    {
        Text = "NLCS Legenda \u2013 opmerkingen";
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(560, 420);
        MinimumSize = new Size(420, 320);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(8, 6, 8, 6)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label { Text = "Kop", AutoSize = true, Margin = new Padding(0, 2, 0, 2) }, 0, 0);
        _title = new TextBox { Dock = DockStyle.Fill, Text = title };
        layout.Controls.Add(_title, 0, 1);
        layout.Controls.Add(new Label
        {
            Text = "Tekst (Enter = nieuwe regel, \u2022 voor opsommingen)",
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 2)
        }, 0, 2);
        _body = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            AcceptsReturn = true,
            WordWrap = true,
            ScrollBars = ScrollBars.Vertical,
            Text = body
        };
        layout.Controls.Add(_body, 0, 3);

        var buttons = new ButtonBar(withApply: false);
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;
        var presets = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 4, 8, 4) };
        var choice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
        choice.Items.AddRange(new object[] { "Tekeningnotities (TAUW)", "KLIC-waarschuwing (TAUW)", "Tekeningnotities + KLIC", "Eigen tekst" });
        choice.SelectedIndex = 0;
        var use = new Button { Text = "Tekst overnemen", AutoSize = true };
        use.Click += (_, _) =>
        {
            _body.Text = (choice.SelectedIndex switch {
                0 => StandardTexts.DrawingRemarks,
                1 => StandardTexts.KlicDisclaimer,
                2 => StandardTexts.DrawingRemarks + "\n\n" + StandardTexts.KlicDisclaimer,
                _ => ""
            }).Replace("\n", Environment.NewLine);
            _body.Focus();
        };
        presets.Controls.Add(choice); presets.Controls.Add(use);
        Controls.Add(presets);
        // enter voor een nieuwe regel, niet voor opslaan
        buttons.Ok.Click += (_, _) => DialogResult = DialogResult.OK;

        Controls.Add(layout);
        Controls.SetChildIndex(layout, 0);
        Controls.Add(buttons);
    }

    public string RemarksTitle => _title.Text.Trim();

    // lege regels en inspringing behouden
    public string RemarksText => _body.Text.Replace("\r\n", "\n");
}

public sealed class DescriptionRow
{
    public string Sleutel { get; set; } = string.Empty;

    public string Algemeen { get; set; } = string.Empty;

    public string Specifiek { get; set; } = string.Empty;
}

internal sealed class DescriptionsDialog : LegendDialog
{
    private readonly DataGridView _grid;
    private BindingList<DescriptionRow> _rows = new();

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<string?>? SaveChanges { get; set; }

    public DescriptionsDialog(DescriptionCatalog initial)
    {
        Text = "NLCS Legenda \u2013 omschrijvingen";
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(760, 620);
        MinimumSize = new Size(560, 420);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            AllowUserToResizeRows = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(DescriptionRow.Sleutel),
            HeaderText = "Element (hoofdgroep|element)",
            FillWeight = 38
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(DescriptionRow.Algemeen),
            HeaderText = "Algemeen",
            FillWeight = 24,
            DefaultCellStyle = { WrapMode = DataGridViewTriState.True }
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(DescriptionRow.Specifiek),
            HeaderText = "Specifiek",
            FillWeight = 38,
            DefaultCellStyle = { WrapMode = DataGridViewTriState.True }
        });
        _grid.EditingControlShowing += OnEditingControlShowing;

        var buttons = new ButtonBar(withApply: true);
        var reset = buttons.AddExtra("Standaardwaarden");
        reset.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "Alle omschrijvingen terugzetten naar de standaard?",
                    "NLCS Legenda", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                SetRows(DescriptionCatalog.Default());
        };
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;

        Controls.Add(_grid);
        Controls.Add(buttons);

        SetRows(initial);
        var state = TrackSaving(buttons, () => System.Text.Json.JsonSerializer.Serialize(new {
            rows = _rows.ToArray(), edit = DialogSaveState.GridEdit(_grid) }), () => { _grid.EndEdit(); return SaveChanges?.Invoke(); });
        _grid.CellValueChanged += (_, _) => state.Refresh();
        _grid.CurrentCellDirtyStateChanged += (_, _) => state.Refresh();
    }

    private void SetRows(DescriptionCatalog catalog)
    {
        _rows = new BindingList<DescriptionRow>(
            catalog.Elementen
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kv => new DescriptionRow
                {
                    Sleutel = kv.Key,
                    Algemeen = kv.Value.Algemeen ?? string.Empty,
                    Specifiek = kv.Value.Specifiek
                })
                .ToList());
        _grid.DataSource = _rows;
    }

    private static void OnEditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
    {
        if (e.Control is not TextBox tb)
            return;
        tb.Multiline = true;
        tb.AcceptsReturn = false;
        tb.WordWrap = true;
        tb.KeyDown -= MultilineKeyDown;
        tb.KeyDown += MultilineKeyDown;
    }

    private static void MultilineKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && e.Shift && sender is TextBox tb)
        {
            int pos = tb.SelectionStart;
            tb.Text = tb.Text.Insert(pos, Environment.NewLine);
            tb.SelectionStart = pos + Environment.NewLine.Length;
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    public DescriptionCatalog ToCatalog()
    {
        _grid.EndEdit();
        var catalog = new DescriptionCatalog();
        foreach (var row in _rows)
        {
            var key = row.Sleutel?.Trim();
            if (string.IsNullOrEmpty(key))
                continue;
            catalog.Elementen[key] = new DescriptionEntry
            {
                Algemeen = string.IsNullOrWhiteSpace(row.Algemeen) ? null : row.Algemeen.Trim(),
                Specifiek = (row.Specifiek ?? string.Empty).Trim()
            };
        }
        return catalog;
    }
}

internal sealed class TextEditDialog : LegendDialog
{
    private readonly TextBox _algemeen;
    private readonly TextBox _specifiek;
    private readonly DescriptionEntry _default;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<string?>? SaveChanges { get; set; }

    public TextEditDialog(string elementKey, DescriptionEntry current, DescriptionEntry defaults)
    {
        _default = defaults;

        Text = "NLCS Legenda \u2013 elementtekst";
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(460, 360);
        MinimumSize = new Size(400, 320);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(8, 6, 8, 6)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label { Text = $"Element: {elementKey}", AutoSize = true, Margin = new Padding(0, 2, 0, 6) }, 0, 0);
        layout.Controls.Add(new Label { Text = "Algemeen", AutoSize = true, Margin = new Padding(0, 2, 0, 2) }, 0, 1);
        _algemeen = MakeTextBox();
        layout.Controls.Add(_algemeen, 0, 2);
        layout.Controls.Add(new Label
        {
            Text = "Specifiek (Shift+Enter voor een nieuwe regel)",
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 2)
        }, 0, 3);
        _specifiek = MakeTextBox();
        layout.Controls.Add(_specifiek, 0, 4);

        var buttons = new ButtonBar(withApply: true);
        var reset = buttons.AddExtra("Standaard");
        reset.Click += (_, _) =>
        {
            _algemeen.Text = _default.Algemeen ?? string.Empty;
            _specifiek.Text = _default.Specifiek;
        };
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;

        Controls.Add(layout);
        Controls.Add(buttons);

        _algemeen.Text = current.Algemeen ?? string.Empty;
        _specifiek.Text = current.Specifiek;
        var state = TrackSaving(buttons, () => System.Text.Json.JsonSerializer.Serialize(new { Algemeen, Specifiek }), () => SaveChanges?.Invoke());
        _algemeen.TextChanged += (_, _) => state.Refresh();
        _specifiek.TextChanged += (_, _) => state.Refresh();
    }

    public string Algemeen => _algemeen.Text.Trim();

    public string Specifiek => _specifiek.Text.Trim();

    private static TextBox MakeTextBox() => new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        AcceptsReturn = true,
        WordWrap = true,
        ScrollBars = ScrollBars.Vertical
    };
}

internal sealed class BlankEntryDialog : LegendDialog
{
    private readonly List<BlankEntry> _items;
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };

    public BlankEntryDialog(IReadOnlyList<BlankEntry> initial)
    {
        _items = initial.Select(b => b.Clone()).ToList();

        Text = "NLCS Legenda \u2013 blanco regels";
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(520, 360);
        MinimumSize = new Size(420, 280);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;

        var hint = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Text = "Een blanco regel is een lege regel die je zelf later invult. "
                 + "Standaardtekst: \u201c[blanco]\u201d.",
            Padding = new Padding(4, 2, 4, 2)
        };

        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
        AddButton(bar, "Toevoegen", () =>
        {
            _items.Add(new BlankEntry());
            Reload(_items.Count - 1);
        });
        AddButton(bar, "Bewerken…", EditSelected);
        AddButton(bar, "Dupliceren", () =>
        {
            int index = _list.SelectedIndex;
            if (index < 0) return;
            _items.Insert(index + 1, _items[index].CloneWithNewId());
            Reload(index + 1);
        });
        AddButton(bar, "Verwijderen", () =>
        {
            int index = _list.SelectedIndex;
            if (index < 0) return;
            _items.RemoveAt(index);
            Reload(Math.Min(index, _items.Count - 1));
        });

        var buttons = new ButtonBar(withApply: false);
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;

        void EditSelected()
        {
            int index = _list.SelectedIndex;
            if (index >= 0 && EditItem(_items[index])) Reload(index);
        }
        _list.DoubleClick += (_, _) => EditSelected();

        Controls.Add(_list);
        Controls.Add(bar);
        Controls.Add(hint);
        Controls.Add(buttons);
        Reload(_items.Count > 0 ? 0 : -1);
    }

    public List<BlankEntry> Result => _items;

    private void Reload(int select)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var b in _items)
            _list.Items.Add($"[blanco]  \u2013  \u201c{b.EffectiveText}\u201d ({b.Status.DisplayName()})");
        _list.EndUpdate();
        if (select >= 0 && select < _list.Items.Count)
            _list.SelectedIndex = select;
    }

    private bool EditItem(BlankEntry item)
    {
        using var dlg = new LegendDialog
        {
            Text = "Blanco regel",
            Font = SystemFonts.MessageBoxFont,
            ClientSize = new Size(360, 150),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false, ShowIcon = false, MinimizeBox = false, MaximizeBox = false
        };
        var text = new TextBox { Text = item.Text, Width = 220 };
        var status = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
        status.Items.AddRange(Enum.GetNames<NlcsStatus>());
        status.SelectedItem = item.Status.ToString();

        var flow = new SettingsStack { Padding = new Padding(8) };
        Panel Row(string label, Control c) => SettingsDialog.LabeledRow(label, c);

        flow.Controls.Add(Row("Tekst:", text));
        flow.Controls.Add(Row("Status:", status));
        flow.Controls.Add(new Label { Text = "Leeg laten = \u201c[blanco]\u201d.", AutoSize = true, ForeColor = SystemColors.GrayText });

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Width = 90 };
        var cancel = new Button { Text = "Annuleren", DialogResult = DialogResult.Cancel, Width = 90 };
        var barBtn = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        barBtn.Controls.Add(cancel); barBtn.Controls.Add(ok);
        dlg.AcceptButton = ok; dlg.CancelButton = cancel;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(flow);
        dlg.Controls.Add(scroll); dlg.Controls.Add(barBtn);

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return false;
        item.Text = text.Text;
        item.Status = Enum.Parse<NlcsStatus>((string)status.SelectedItem!);
        return true;
    }
}

internal sealed class CustomLayerDialog : LegendDialog
{
    private readonly List<CustomLayerRule> _rules;
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };

    private readonly IReadOnlyList<ManualEntry> _choices;

    public CustomLayerDialog(IReadOnlyList<CustomLayerRule> initial, IReadOnlyList<ManualEntry>? choices = null)
    {
        _choices = choices ?? Array.Empty<ManualEntry>();
        _rules = initial.Select(r => r.Clone()).ToList();

        Text = "NLCS Legenda \u2013 eigen lagen";
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(560, 420);
        MinimumSize = new Size(460, 320);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;

        var hint = new Label
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Text = "Koppel een eigen (niet-NLCS) laag als bron. Dit is iets anders dan een handmatige "
                 + "regel: een eigen laag telt alleen mee als er objecten op die laag staan.",
            Padding = new Padding(4, 2, 4, 2)
        };

        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
        AddButton(bar, "Toevoegen…", () =>
        {
            if (EditRule(new CustomLayerRule()) is not { } rule) return;
            _rules.Add(rule);
            Reload(_rules.Count - 1);
        });
        AddButton(bar, "Bewerken…", () =>
        {
            int index = _list.SelectedIndex;
            if (index < 0 || EditRule(_rules[index].Clone(), index) is not { } rule) return;
            _rules[index] = rule;
            Reload(index);
        });
        AddButton(bar, "Verwijderen", () =>
        {
            int index = _list.SelectedIndex;
            if (index < 0) return;
            _rules.RemoveAt(index);
            Reload(Math.Min(index, _rules.Count - 1));
        });

        var buttons = new ButtonBar(withApply: false);
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;

        Controls.Add(_list);
        Controls.Add(bar);
        Controls.Add(hint);
        Controls.Add(buttons);
        Reload(_rules.Count > 0 ? 0 : -1);
    }

    public List<CustomLayerRule> Result => _rules;

    private void Reload(int select)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var r in _rules)
            _list.Items.Add($"{r.Layer}  \u2192  {r.Element} ({r.Type}, {r.QuantityMode})");
        _list.EndUpdate();
        if (select >= 0 && select < _list.Items.Count)
            _list.SelectedIndex = select;
    }

    private CustomLayerRule? EditRule(CustomLayerRule rule, int editingIndex = -1)
    {
        using var dlg = new LegendDialog
        {
            Text = "Eigen laag",
            Font = SystemFonts.MessageBoxFont,
            ClientSize = new Size(420, 420),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false, ShowIcon = false, MinimizeBox = false, MaximizeBox = false
        };
        var layer = new TextBox { Text = rule.Layer, Width = 240 };
        var element = new TextBox { Text = rule.Element, Width = 240 };
        var desc = new TextBox { Text = rule.Description, Width = 240 };
        var type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
        type.Items.AddRange(new object[] { NlcsDrawType.Geometrie, NlcsDrawType.Vlak, NlcsDrawType.Arcering, NlcsDrawType.Vlakvulling, NlcsDrawType.Symbool });
        type.SelectedItem = rule.Type;
        var status = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
        status.Items.AddRange(Enum.GetNames<NlcsStatus>());
        status.SelectedItem = rule.Status.ToString();
        var qmode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        var qmodeValues = new[] { CustomQuantityMode.Auto, CustomQuantityMode.Geen, CustomQuantityMode.Aantal, CustomQuantityMode.Lengte, CustomQuantityMode.Oppervlak };
        var qmodeLabels = new[] { "Automatisch", "Geen", "Aantal", "Lengte", "Oppervlak" };
        qmode.Items.AddRange(qmodeLabels);
        qmode.SelectedIndex = Math.Max(0, Array.IndexOf(qmodeValues, rule.QuantityMode));
        var scope = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        var scopeValues = new[] { CustomSourceScope.Local, CustomSourceScope.AnySource, CustomSourceScope.SpecificXref };
        var scopeLabels = new[] { "Lokaal (hoofdtekening)", "Elke bron", "Specifieke xref" };
        scope.Items.AddRange(scopeLabels);
        scope.SelectedIndex = Math.Max(0, Array.IndexOf(scopeValues, rule.Scope));
        var xref = new TextBox { Text = rule.XrefName, Width = 160 };
        var block = new TextBox { Text = rule.BlockName ?? string.Empty, Width = 160 };

        var flow = new SettingsStack { Padding = new Padding(8) };
        Panel Row(string label, Control c) => SettingsDialog.LabeledRow(label, c);

        var choose = new Button { Text = "Laag kiezen…", AutoSize = true, Enabled = _choices.Count > 0 };
        choose.Click += (_, _) =>
        {
            using var picker = new LayerChoiceDialog(_choices);
            if (picker.ShowDialog(dlg) != DialogResult.OK || picker.Selected is not { } selected) return;
            layer.Text = LayerNaming.LocalName(selected.Layer);
            xref.Text = LayerNaming.SourceName(selected.Layer);
            scope.SelectedIndex = xref.Text.Length > 0 ? 2 : 0;
            element.Text = selected.Description;
            desc.Text = selected.Description;
            if (type.Items.Contains(selected.Type)) type.SelectedItem = selected.Type;
            status.SelectedItem = selected.Status.ToString();
            block.Text = LayerNaming.LocalName(selected.SymbolBlock);
        };
        flow.Controls.Add(choose);
        flow.Controls.Add(Row("Laagnaam:", layer));
        flow.Controls.Add(Row("Logisch element:", element));
        flow.Controls.Add(Row("Omschrijving:", desc));
        flow.Controls.Add(Row("Type:", type));
        flow.Controls.Add(Row("Status:", status));
        flow.Controls.Add(Row("Hoeveelheid:", qmode));
        flow.Controls.Add(Row("Bron:", scope));
        flow.Controls.Add(Row("Xref-naam (bij xref):", xref));
        flow.Controls.Add(Row("Alleen blok (symbool):", block));

        var ok = new Button { Text = "OK", DialogResult = DialogResult.None, Width = 90 };
        var cancel = new Button { Text = "Annuleren", DialogResult = DialogResult.Cancel, Width = 90 };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        bar.Controls.Add(cancel); bar.Controls.Add(ok);
        dlg.AcceptButton = ok; dlg.CancelButton = cancel;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(flow);
        dlg.Controls.Add(scroll); dlg.Controls.Add(bar);

        ok.Click += (_, _) =>
        {
            var reference = layer.Text.Trim();
            rule.Layer = LayerNaming.LocalName(reference);
            if (reference.Contains('|'))
            {
                xref.Text = LayerNaming.SourceName(reference);
                scope.SelectedIndex = 2;
            }
            rule.Element = element.Text.Trim();
            rule.Description = desc.Text.Trim();
            rule.Type = (NlcsDrawType)type.SelectedItem!;
            rule.Status = Enum.Parse<NlcsStatus>((string)status.SelectedItem!);
            rule.QuantityMode = qmodeValues[Math.Max(0, qmode.SelectedIndex)];
            rule.Scope = scopeValues[Math.Max(0, scope.SelectedIndex)];
            rule.XrefName = xref.Text.Trim();
            rule.BlockName = string.IsNullOrWhiteSpace(block.Text) ? null : block.Text.Trim();
            if (!LayerNaming.IsValid(rule.Layer) || string.IsNullOrWhiteSpace(rule.Layer))
            { Warn("Geef een geldige laagnaam op."); return; }
            if (string.IsNullOrWhiteSpace(rule.Element))
            { Warn("Geef een logisch element op."); return; }
            if (_rules.Where((_, index) => index != editingIndex).Any(o => SameMapping(o, rule)))
            { Warn("Er bestaat al een koppeling voor deze laag en bron."); return; }
            dlg.DialogResult = DialogResult.OK;
        };

        return dlg.ShowDialog(this) == DialogResult.OK ? rule : null;
    }

    private static bool SameMapping(CustomLayerRule a, CustomLayerRule b) =>
        string.Equals(a.Layer, b.Layer, StringComparison.OrdinalIgnoreCase)
        && a.Scope == b.Scope
        && string.Equals(a.XrefName, b.XrefName, StringComparison.OrdinalIgnoreCase)
        && a.Type == b.Type;

    private void Warn(string message) =>
        MessageBox.Show(this, message, "NLCS Legenda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
