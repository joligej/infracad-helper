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

    private readonly Dictionary<string, bool> _included;
    public Dictionary<string, bool> Result => new(_included, StringComparer.OrdinalIgnoreCase);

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

        // ook de keuzes voor tijdelijk ontbrekende xrefs
        _included = new(settings.XrefInclusion, StringComparer.OrdinalIgnoreCase);
        var available = names.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var name in available)
            _included[name] = settings.IsXrefIncluded(name);

        var search = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Zoek een xref", AccessibleName = "Zoek een xref" };
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 4, 0, 0) };
        var all = AddButton(bar, "Alles aan", () => SetVisible(true));
        var none = AddButton(bar, "Alles uit", () => SetVisible(false));

        void Filter()
        {
            string query = search.Text.Trim();
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (var name in available.Where(name => LayerSearch.Matches(name, query)))
                    _list.Items.Add(name, _included[name]);
            }
            finally { _list.EndUpdate(); }
            all.Text = query.Length == 0 ? "Alles aan" : "Resultaten aan";
            none.Text = query.Length == 0 ? "Alles uit" : "Resultaten uit";
            all.Enabled = none.Enabled = _list.Items.Count != 0;
        }

        _list.ItemCheck += (_, e) => _included[(string)_list.Items[e.Index]] = e.NewValue == CheckState.Checked;
        search.TextChanged += (_, _) => Filter();
        Filter();

        var buttons = new ButtonBar(withApply: false);
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;
        Controls.Add(_list);
        Controls.Add(search);
        Controls.Add(bar);
        Controls.Add(buttons);
    }

    private void SetVisible(bool value)
    {
        for (int i = 0; i < _list.Items.Count; i++)
            _list.SetItemChecked(i, value);
    }
}
