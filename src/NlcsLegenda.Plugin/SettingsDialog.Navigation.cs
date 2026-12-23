using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed class SettingsNavigation : TableLayoutPanel
{
    private readonly TextBox _search = new() { Dock = DockStyle.Top, AccessibleName = "Zoek instelling" };
    private readonly ListBox _topics = new()
    {
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None,
        IntegralHeight = false,
        DrawMode = DrawMode.OwnerDrawFixed,
        AccessibleName = "Onderdeel"
    };
    private readonly TabControl _pages;
    private readonly Label _empty = new() { Text = "Geen instellingen gevonden.", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };

    public SettingsNavigation(TabControl pages)
    {
        _pages = pages;
        Dock = DockStyle.Fill;
        Padding = new Padding(6);
        ColumnCount = 2;
        RowCount = 3;
        var menuWidth = new ColumnStyle(SizeType.Absolute, 160);
        ColumnStyles.Add(menuWidth);
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(new Label { Text = "Zoek instelling", AutoSize = true, Margin = new Padding(3, 5, 3, 2) }, 0, 0);
        _search.PlaceholderText = "Ctrl+F";
        _search.Margin = new Padding(3, 3, 3, 10);
        Controls.Add(_search, 0, 1);
        Controls.Add(_topics, 0, 2);
        var body = new Panel { Dock = DockStyle.Fill };
        body.Controls.Add(pages);
        body.Controls.Add(_empty);
        Controls.Add(body, 1, 0);
        SetRowSpan(body, 3);
        HandleCreated += (_, _) => menuWidth.Width = MenuWidth();
        FontChanged += (_, _) => menuWidth.Width = MenuWidth();
        DpiChangedAfterParent += (_, _) => menuWidth.Width = MenuWidth();
        _topics.DrawItem += DrawTopic;
        _topics.SelectedIndexChanged += (_, _) => SelectPage();
        _pages.SelectedIndexChanged += (_, _) => _topics.SelectedItem = _pages.SelectedTab?.Text;
        _search.TextChanged += (_, _) => Filter();
        _search.KeyDown += (_, e) =>
        {
            if (e.KeyCode is not (Keys.Enter or Keys.Down)) return;
            e.SuppressKeyPress = true;
            if (_topics.Enabled) _topics.Focus();
        };
        Filter();
    }

    public void FocusSearch()
    {
        _search.Focus();
        _search.SelectAll();
    }

    public bool ClearSearch()
    {
        if (_search.TextLength == 0) return false;
        _search.Clear();
        return true;
    }

    private int MenuWidth()
    {
        _topics.ItemHeight = Math.Max(30, Font.Height + 14);
        int width = _pages.TabPages.Cast<TabPage>().Max(page => TextRenderer.MeasureText(page.Text, Font).Width);
        return width + 24 + _topics.Margin.Horizontal + SystemInformation.VerticalScrollBarWidth;
    }

    private void DrawTopic(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _topics.Items.Count) return;
        e.DrawBackground();
        TextRenderer.DrawText(e.Graphics, _topics.Items[e.Index].ToString(), e.Font,
            Rectangle.Inflate(e.Bounds, -9, 0), e.ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        e.DrawFocusRectangle();
    }

    private void Filter()
    {
        string query = _search.Text.Trim();
        string? active = _pages.SelectedTab?.Text;
        _topics.BeginUpdate();
        try
        {
            _topics.Items.Clear();
            foreach (TabPage page in _pages.TabPages)
                if (query.Length == 0 || FindSetting(page, query) is not null)
                    _topics.Items.Add(page.Text);

            bool found = _topics.Items.Count > 0;
            _empty.Visible = !found;
            _topics.Enabled = found;
            _pages.Visible = found;
            if (found)
                _topics.SelectedIndex = active is not null && _topics.Items.Contains(active) ? _topics.Items.IndexOf(active) : 0;
        }
        finally { _topics.EndUpdate(); }
    }

    private void SelectPage()
    {
        if (_topics.SelectedItem is not string title) return;
        var page = _pages.TabPages.Cast<TabPage>().Single(p => p.Text == title);
        _pages.SelectedTab = page;
        string query = _search.Text.Trim();
        if (query.Length > 0 && FindSetting(page, query) is { } field && field != page && field.Visible)
            page.ScrollControlIntoView(field.Parent is SettingsRow row ? row : field);
        else page.AutoScrollPosition = Point.Empty;
    }

    private static Control? FindSetting(Control control, string query, string section = "")
    {
        if (control is TabPage or GroupBox)
        {
            section = $"{section} {control.Text}";
            if (LayerSearch.Matches(section, query)) return control;
        }
        else if (control is CheckBox or Button or Label &&
                 LayerSearch.Matches($"{section} {control.AccessibleName ?? control.Text}", query))
            return control;
        foreach (Control child in control.Controls)
            if (FindSetting(child, query, section) is { } hit) return hit;
        return null;
    }
}
