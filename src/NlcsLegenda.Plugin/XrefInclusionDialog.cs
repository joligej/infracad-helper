using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed class XrefInclusionDialog : LegendDialog
{
    private readonly CheckedListBox _list = new()
    {
        Dock = DockStyle.Fill,
        IntegralHeight = false,
        HorizontalScrollbar = true,
        CheckOnClick = true,
        AccessibleName = "Xrefs voor de legenda"
    };

    private readonly XrefSelection _selection;
    public Dictionary<string, bool> Result => _selection.Choices();
    public void ApplyTo(LegendSettings settings) => _selection.ApplyTo(settings);

    public XrefInclusionDialog(IReadOnlyList<string> names, LegendSettings settings)
    {
        Text = "NLCS Legenda – xrefs";
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(540, 420);
        MinimumSize = new Size(400, 310);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;
        Padding = new Padding(8, 8, 8, 0);

        _selection = new XrefSelection(names, settings);
        var summary = new Label { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 6) };
        var search = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Zoek een xref", AccessibleName = "Zoek een xref" };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 4, 0, 0) };
        var all = new Button { AutoSize = true };
        var none = new Button { AutoSize = true };
        var own = new Button { Text = "Alleen eigen keuzes", AutoSize = true, Visible = _selection.AutomaticCount > 0 };
        bar.Controls.Add(all);
        bar.Controls.Add(none);
        bar.Controls.Add(own);
        var future = new CheckBox { Text = "Nieuwe xrefs automatisch meenemen", Dock = DockStyle.Bottom,
            AutoSize = true, Padding = new Padding(3, 5, 0, 5) };
        future.Click += (_, _) => _selection.IncludeNew = future.Checked;
        bool filtering = false;

        void UpdateSummary()
        {
            int automatic = _selection.AutomaticCount;
            int count = _selection.IncludedCount;
            summary.Text = $"{count} van {_selection.Names.Count} aan" +
                (automatic > 0 ? $", waarvan {automatic} automatisch" : "");
            own.Enabled = automatic > 0 && count > automatic && search.Text.Trim().Length == 0;
            future.Checked = _selection.IncludeNew;
        }

        void Filter()
        {
            string query = search.Text.Trim();
            filtering = true;
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (var name in _selection.Names.Where(name => LayerSearch.Matches(name, query)))
                    _list.Items.Add(name, _selection.IsIncluded(name));
            }
            finally
            {
                _list.EndUpdate();
                filtering = false;
            }
            all.Text = query.Length == 0 ? "Alles aan" : "Resultaten aan";
            none.Text = query.Length == 0 ? "Alles uit" : "Resultaten uit";
            all.Enabled = none.Enabled = _list.Items.Count != 0;
            UpdateSummary();
        }

        void SetVisible(bool value)
        {
            foreach (string name in _list.Items)
                _selection.SetIncluded(name, value);
            Filter();
        }

        all.Click += (_, _) => SetVisible(true);
        none.Click += (_, _) => SetVisible(false);
        own.Click += (_, _) => { _selection.KeepOwnChoices(); Filter(); };
        _list.ItemCheck += (_, e) =>
        {
            if (filtering) return;
            _selection.SetIncluded((string)_list.Items[e.Index], e.NewValue == CheckState.Checked);
            UpdateSummary();
        };
        search.TextChanged += (_, _) => Filter();
        Filter();

        var buttons = new ButtonBar(withApply: false);
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;
        Controls.Add(_list);
        Controls.Add(search);
        Controls.Add(summary);
        Controls.Add(bar);
        Controls.Add(future);
        Controls.Add(buttons);
    }
}
