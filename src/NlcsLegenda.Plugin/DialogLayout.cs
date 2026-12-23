using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal class LegendDialog : Form
{
    private readonly ResourceScope _resources = new();
    protected Func<string>? HelpTopic { get; set; }
    internal string CurrentHelpTopic => HelpTopic?.Invoke() ?? OfflineHelp.Topic("dialogs", GetType().Name);
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal Action<string> OpenHelp { get; set; }

    protected override void OnHelpRequested(HelpEventArgs hevent)
    {
        OpenHelp(CurrentHelpTopic);
        hevent.Handled = true;
        base.OnHelpRequested(hevent);
    }

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    protected static Button AddButton(Control parent, string text, Action onClick)
    {
        var button = new Button { Text = text, AutoSize = true };
        parent.Controls.Add(button);
        button.Click += (_, _) => onClick();
        return button;
    }

    protected T Own<T>(T resource) where T : IDisposable => _resources.Own(resource);

    protected DialogSaveState TrackSaving(ButtonBar buttons, Func<string> snapshot, Func<string?> save)
    {
        var state = Own(new DialogSaveState(buttons, snapshot));
        bool Save()
        {
            if (!state.HasChanges) return true;
            try
            {
                if (save() is not { } error) { state.Saved(); return true; }
                MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
            { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            return false;
        }
        buttons.Apply!.Click += (_, _) => Save();
        FormClosing += (_, e) => { if (DialogResult == DialogResult.OK && !Save()) e.Cancel = true; };
        return state;
    }

    protected override void Dispose(bool disposing)
    {
        using var resources = disposing ? _resources : null;
        base.Dispose(disposing);
    }

    public LegendDialog()
    {
        OpenHelp = topic => OfflineHelp.Show(this, topic);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
    }

    protected override void OnLoad(EventArgs e)
    {
        if (Descendants(this).OfType<ButtonBar>().FirstOrDefault() is { } buttons)
            buttons.AddHelp(() => OpenHelp(CurrentHelpTopic));
        var area = Screen.FromControl(Owner ?? this).WorkingArea;
        var available = new Size(Math.Max(1, area.Width - 24), Math.Max(1, area.Height - 24));
        MinimumSize = new Size(Math.Min(MinimumSize.Width, available.Width), Math.Min(MinimumSize.Height, available.Height));
        Size = new Size(Math.Min(Width, available.Width), Math.Min(Height, available.Height));
        base.OnLoad(e);
    }
}

internal sealed class DialogSaveState : IDisposable
{
    private readonly ButtonBar _buttons;
    private readonly Func<string> _snapshot;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 100 };
    private string _saved;

    public DialogSaveState(ButtonBar buttons, Func<string> snapshot, bool poll = true)
    {
        _buttons = buttons;
        _snapshot = snapshot;
        _saved = snapshot();
        _timer.Tick += (_, _) => Refresh();
        if (poll) _timer.Start();
        Refresh();
    }

    public static string GridEdit(DataGridView grid) => grid.IsCurrentCellDirty
        ? $"{grid.CurrentCell?.RowIndex}:{grid.CurrentCell?.ColumnIndex}:{grid.CurrentCell?.EditedFormattedValue}"
        : string.Empty;

    public bool HasChanges => _snapshot() != _saved;
    public void Refresh()
    {
        bool changed = HasChanges;
        _buttons.Ok.Enabled = changed;
        if (_buttons.Apply is { } apply) apply.Enabled = changed;
    }
    public void Saved() { _saved = _snapshot(); Refresh(); }
    public void Dispose() => _timer.Dispose();
}

internal sealed class SettingsGroup : GroupBox
{
    internal SettingsGroup()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        if (Controls.Count == 0) return base.GetPreferredSize(proposedSize);
        int width = proposedSize.Width is > 0 and < int.MaxValue ? proposedSize.Width : ClientSize.Width;
        var available = new Size(Math.Max(1, width - Padding.Horizontal), 0);
        int height = Controls[0].GetPreferredSize(available).Height + Padding.Vertical + Font.Height;
        return new Size(width, height);
    }
}

internal sealed class SettingsStack : TableLayoutPanel
{
    public SettingsStack()
    {
        Dock = DockStyle.Top;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ColumnCount = 1;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Margin = Padding.Empty;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        if (proposedSize.Height > 0) proposedSize.Height = 0;
        return base.GetPreferredSize(proposedSize);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        foreach (Control control in Controls)
        {
            int width = Math.Max(1, ClientSize.Width - Padding.Horizontal - control.Margin.Horizontal);
            if (control is Label)
                control.MaximumSize = new Size(width, 0);
            else if (control is CheckBox check && width > Font.Height * 2)
            {
                // ruimte voor meerregelige tekst naast het vinkje
                check.AutoSize = false;
                int textWidth = width - check.LogicalToDeviceUnits(21);
                int textHeight = TextRenderer.MeasureText(check.Text, check.Font, new Size(Math.Max(1, textWidth), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
                check.Height = Math.Max(check.Font.Height, textHeight) + check.LogicalToDeviceUnits(4);
            }
        }
        base.OnLayout(e);
        if (Parent is ScrollableControl { AutoScroll: true } scroll)
        {
            var range = new Size(0, Height + scroll.Padding.Vertical + Margin.Vertical);
            if (scroll.AutoScrollMinSize != range)
            {
                scroll.AutoScrollMinSize = range;
                if (scroll.IsHandleCreated)
                    scroll.BeginInvoke((Action)(() => { if (!scroll.IsDisposed) scroll.PerformLayout(); }));
            }
        }
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        e.Control!.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
    }
}

internal sealed class SettingsRow : Panel
{
    private readonly Label _label;
    private readonly Control _input;

    public SettingsRow(string text, Control input)
    {
        SuspendLayout();
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = new Padding(3, 2, 3, 3);
        _label = new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 2, 6, 2) };
        _input = input;
        _input.AccessibleName ??= text.TrimEnd(':');
        Controls.Add(_label);
        Controls.Add(_input);
        ResumeLayout(true);
    }

    private int Arrange(int width, bool apply)
    {
        bool stacked = width < Font.Height * 27;
        int split = stacked ? width : Math.Min((int)(width * 0.48), Font.Height * 15);
        int labelWidth = Math.Max(1, split - _label.Margin.Horizontal);
        int labelHeight = _label.GetPreferredSize(new Size(labelWidth, 0)).Height;
        int left = stacked ? 0 : split;
        int inputWidth = Math.Max(1, width - left - _input.Margin.Horizontal);
        if (_input is NumericUpDown) inputWidth = Math.Min(inputWidth, Font.Height * 8);
        int inputHeight = _input.GetPreferredSize(new Size(inputWidth, 0)).Height;
        int first = labelHeight + _label.Margin.Vertical;
        int second = inputHeight + _input.Margin.Vertical;
        int height = stacked ? first + second : Math.Max(first, second);
        if (apply)
        {
            _label.SetBounds(_label.Margin.Left, stacked ? _label.Margin.Top : (height - labelHeight) / 2, labelWidth, labelHeight);
            _input.SetBounds(left + _input.Margin.Left, stacked ? first + _input.Margin.Top : (height - inputHeight) / 2, inputWidth, inputHeight);
        }
        return height;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        if (_input is null) return base.GetPreferredSize(proposedSize);
        int width = proposedSize.Width is > 0 and < int.MaxValue ? proposedSize.Width : ClientSize.Width;
        return new Size(width, Arrange(width, false));
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_input is not null) Arrange(ClientSize.Width, true);
    }
}
