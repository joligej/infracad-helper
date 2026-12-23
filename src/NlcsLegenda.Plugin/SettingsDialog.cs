using System.ComponentModel;
using NlcsLegenda.Core;

namespace NlcsLegenda.Plugin;

internal sealed partial class SettingsDialog : LegendDialog
{
    private readonly List<Action> _resync = new();
    private readonly SettingsNavigation _navigation;
    private readonly LegendSettings _settings;
    private readonly IReadOnlyList<EntryCheckItem>? _composition;
    private readonly IReadOnlyList<string> _xrefNames;
    private readonly Func<LegendSettings, IReadOnlyList<EntryCheckItem>>? _compositionSource;
    private bool _syncing;
    private readonly DialogSaveState? _saveState;
    private readonly IReadOnlyList<ManualEntry> _layerChoices;
    private readonly Action<Form, LegendSettings>? _sourcePicker;

    public event EventHandler? ApplyRequested;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<string?>? SaveChanges { get; set; }

    public SettingsDialog(LegendSettings settings, string contextLabel,
        IReadOnlyList<EntryCheckItem>? composition = null, IReadOnlyList<string>? xrefNames = null,
        Func<LegendSettings, IReadOnlyList<EntryCheckItem>>? compositionSource = null,
        IReadOnlyList<ManualEntry>? layerChoices = null, Action<Form, LegendSettings>? sourcePicker = null)
    {
        _composition = composition;
        _sourcePicker = sourcePicker;
        _layerChoices = layerChoices ?? Array.Empty<ManualEntry>();
        _compositionSource = compositionSource;
        _xrefNames = xrefNames ?? Array.Empty<string>();
        _settings = settings;

        Text = "NLCS Legenda – instellingen";
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(860, 630);
        MinimumSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ShowInTaskbar = false;
        ShowIcon = false;
        MinimizeBox = false;

        var header = new Label
        {
            Dock = DockStyle.Top,
            Text = contextLabel,
            AutoSize = false,
            UseMnemonic = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 8, 10, 6),
            AutoEllipsis = true,
            Font = Own(new Font(SystemFonts.MessageBoxFont!, FontStyle.Bold))
        };
        header.Height = header.Font.Height + header.Padding.Vertical;

        var tabs = new TabControl { Dock = DockStyle.Fill, Appearance = TabAppearance.FlatButtons,
            SizeMode = TabSizeMode.Fixed, ItemSize = new Size(0, 1), TabStop = false };
        HelpTopic = () => OfflineHelp.Topic("settings", tabs.SelectedTab?.Text ?? "Legenda");
        tabs.TabPages.Add(BuildAlgemeenTab());
        tabs.TabPages.Add(BuildInhoudTab());
        tabs.TabPages.Add(BuildSamenvoegenTab());
        tabs.TabPages.Add(BuildOpmaakTab());
        tabs.TabPages.Add(BuildTekstenTab());
        tabs.TabPages.Add(BuildHoeveelhedenTab());
        tabs.TabPages.Add(BuildSchaalbalkTab());
        tabs.TabPages.Add(BuildMatenTab());
        _navigation = new SettingsNavigation(tabs);

        var buttons = new ButtonBar(withApply: true);
        buttons.Apply!.Click += (_, _) =>
        {
            if (ValidateSettings() && Save())
                ApplyRequested?.Invoke(this, EventArgs.Empty);
        };
        AcceptButton = buttons.Ok;
        CancelButton = buttons.Cancel;

        FormClosing += OnFormClosing;

        Controls.Add(_navigation);
        Controls.Add(buttons);
        Controls.Add(header);
        _saveState = Own(new DialogSaveState(buttons, () => _settings.ToJson(), poll: false));
    }

    public LegendSettings Settings => _settings;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F))
        {
            _navigation.FocusSearch();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override bool ProcessDialogKey(Keys keyData)
    {
        if (keyData == Keys.Escape && _navigation.ClearSearch())
            return true;
        return base.ProcessDialogKey(keyData);
    }

    private void SyncAll()
    {
        if (_syncing) return;
        _syncing = true;
        try { foreach (var s in _resync) s(); }
        finally { _syncing = false; }
        _saveState?.Refresh();
    }

    private Panel NumRow(string label, Func<double> get, Action<double> set,
        decimal min, decimal max, int decimals = 1, decimal increment = 0.5M, int width = 90)
    {
        decimal start = ClampDecimal((decimal)get(), min, max);
        if (start != (decimal)get()) set((double)start);
        var n = new NumericUpDown
        {
            Minimum = min, Maximum = max, DecimalPlaces = decimals, Increment = increment,
            Width = width, Value = start
        };
        n.ValueChanged += (_, _) => { if (!_syncing) { set((double)n.Value); SyncAll(); } };
        _resync.Add(() => n.Value = ClampDecimal((decimal)get(), min, max));
        return LabeledRow(label, n);
    }

    private Panel IntRow(string label, Func<int> get, Action<int> set, int min, int max, int width = 70)
    {
        int start = Math.Clamp(get(), min, max);
        if (start != get()) set(start);
        var n = new NumericUpDown
        {
            Minimum = min, Maximum = max, DecimalPlaces = 0, Increment = 1,
            Width = width, Value = start
        };
        n.ValueChanged += (_, _) => { if (!_syncing) { set((int)n.Value); SyncAll(); } };
        _resync.Add(() => n.Value = Math.Clamp(get(), min, max));
        return LabeledRow(label, n);
    }

    private Panel TextRow(string label, Func<string> get, Action<string> set, int width = 220)
    {
        var t = new TextBox { Text = get(), Width = width };
        t.TextChanged += (_, _) => { if (!_syncing) { set(t.Text); SyncAll(); } };
        _resync.Add(() => { if (t.Text != get()) t.Text = get(); });
        return LabeledRow(label, t);
    }

    private Panel ComboRow<TEnum>(string label, Func<TEnum> get, Action<TEnum> set) where TEnum : struct, Enum
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
        combo.Items.AddRange(Enum.GetNames<TEnum>());
        combo.SelectedItem = get().ToString();
        combo.SelectedIndexChanged += (_, _) =>
        {
            if (!_syncing && combo.SelectedItem is string s && Enum.TryParse<TEnum>(s, out var v))
            { set(v); SyncAll(); }
        };
        _resync.Add(() => combo.SelectedItem = get().ToString());
        return LabeledRow(label, combo);
    }

    private static decimal ClampDecimal(decimal value, decimal min, decimal max)
        => value < min ? min : value > max ? max : value;

    private CheckBox BoundCheck(string text, Func<bool> get, Action<bool> set)
    {
        var cb = new CheckBox { Text = text, Checked = get(), AutoSize = true, Margin = new Padding(3, 3, 12, 3) };
        cb.CheckedChanged += (_, _) => { if (_syncing) return; set(cb.Checked); SyncAll(); };
        _resync.Add(() => cb.Checked = get());
        return cb;
    }

    private CheckBox XrefChoice()
    {
        var control = new CheckBox { Text = "Xrefs meenemen", AutoSize = true, ThreeState = true, AutoCheck = false };
        void Refresh()
        {
            control.Enabled = _settings.SourceFiles.Count == 0;
            if (!control.Enabled)
            {
                control.CheckState = CheckState.Unchecked;
                control.Text = "Xrefs meenemen";
                return;
            }
            int total = _xrefNames.Count;
            int selected = _xrefNames.Count(_settings.IsXrefIncluded);
            control.Text = total > 0 ? $"Xrefs meenemen ({selected} van {total})" : "Xrefs meenemen";
            if (total == 0)
            {
                total = _settings.XrefInclusion.Count + 1;
                selected = _settings.XrefInclusion.Values.Count(v => v) + (_settings.IncludeXrefLayers ? 1 : 0);
            }
            control.CheckState = selected == total ? CheckState.Checked
                : selected == 0 ? CheckState.Unchecked : CheckState.Indeterminate;
        }
        control.Click += (_, _) => { _settings.SetAllXrefs(control.CheckState != CheckState.Checked); SyncAll(); };
        _resync.Add(Refresh);
        Refresh();
        return control;
    }

    private static GroupBox Group(string title, params Control[] controls)
    {
        var flow = new SettingsStack { Padding = new Padding(5) };
        flow.Controls.AddRange(controls);
        var box = new SettingsGroup { Text = title, Padding = new Padding(5) };
        box.Controls.Add(flow);
        return box;
    }

    private void EditStatusMembers()
    {
        var available = new List<(string Key, string Label)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var composition = CompositionItems();
        if (composition is null) return;
        if (_composition is not null || _compositionSource is not null)
            foreach (var item in composition.Where(item => seen.Add(item.Key)))
                available.Add((item.Key, item.Label));
        foreach (var manual in _settings.ManualEntries.Where(manual => manual.IsValid))
        {
            var key = LegendSettings.EntryKey(manual.ToLegendEntry());
            if (seen.Add(key))
                available.Add((key, $"[eigen] {manual.Description}"));
        }

        using var dlg = new CustomStatusDialog(_settings.CustomStatuses, available);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _settings.CustomStatuses = dlg.Result;
            SyncAll();
        }
    }

    private void EditXrefInclusion()
    {
        if (_xrefNames.Count == 0)
        {
            MessageBox.Show(this, "Deze tekening heeft geen gekoppelde xrefs.", "NLCS Legenda",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dlg = new XrefInclusionDialog(_xrefNames, _settings);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            dlg.ApplyTo(_settings);
            SyncAll();
        }
    }

    private void EditDescriptions()
    {
        var effective = DescriptionCatalog.Default();
        effective.MergeFrom(_settings.DescriptionOverrides);
        using var dlg = new DescriptionsDialog(effective);
        void Apply()
        {
            _settings.DescriptionOverrides = dlg.ToCatalog().Diff(DescriptionCatalog.Default());
            SyncAll();
        }
        dlg.SaveChanges = () => { Apply(); return null; };
        dlg.ShowDialog(this);
    }

    private void EditCustomLayers()
    {
        using var dlg = new CustomLayerDialog(_settings.CustomLayerRules, _layerChoices);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _settings.CustomLayerRules = dlg.Result;
            SyncAll();
        }
    }

    private void EditBlankEntries()
    {
        using var dlg = new BlankEntryDialog(_settings.BlankEntries);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _settings.BlankEntries = dlg.Result;
            SyncAll();
        }
    }

    private void EditRemarks()
    {
        using var dlg = new RemarksEditDialog(_settings.RemarksTitle, _settings.RemarksText);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _settings.RemarksTitle = dlg.RemarksTitle;
            _settings.RemarksText = dlg.RemarksText;
            SyncAll();
        }
    }

    private IReadOnlyList<EntryCheckItem>? CompositionItems()
    {
        try { return _compositionSource?.Invoke(_settings) ?? _composition ?? Array.Empty<EntryCheckItem>(); }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            MessageBox.Show(this, "De bronregels konden niet worden gelezen.\n\n" + ex.Message,
                "NLCS Legenda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
    }

    private void EditComposition()
    {
        if (_composition is null && _compositionSource is null) return;
        var composition = CompositionItems();
        if (composition is null) return;
        using var dlg = new LegendManageDialog(composition, _settings, _layerChoices);
        void Apply()
        {
            dlg.ApplyTo(_settings);
            SyncAll();
        }
        dlg.ApplyRequested += (_, _) => Apply();
        if (dlg.ShowDialog(this) == DialogResult.OK) Apply();
    }

    private bool ValidateSettings()
    {
        string? error = !double.IsFinite(_settings.Scale) || _settings.Scale <= 0
            ? "De schaal moet groter dan 0 zijn (bijvoorbeeld 200 voor 1:200)."
            : !LayerNaming.IsValid(_settings.ViewportLayer) || _settings.ViewportLayer.Length > 255
                ? "Kies een geldige lokale laag voor het viewportkader, zonder xref-naam."
                : null;
        if (error is null) return true;
        MessageBox.Show(this, error, "NLCS Legenda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private bool Save()
    {
        try
        {
            if (_saveState?.HasChanges == false) return true;
            if (SaveChanges?.Invoke() is not { } error) { _saveState?.Saved(); return true; }
            MessageBox.Show(this, error, "NLCS Legenda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex) when (!ExceptionSafety.IsFatal(ex))
        {
            MessageBox.Show(this, ex.Message, "NLCS Legenda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        return false;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK && (!ValidateSettings() || !Save()))
            e.Cancel = true;
    }

    private static void ResetToDefaults(LegendSettings target)
    {
        var defaults = new LegendSettings();
        foreach (PropertyDescriptor property in TypeDescriptor.GetProperties(target))
        {
            if (property.IsReadOnly || !property.IsBrowsable)
                continue;
            property.SetValue(target, property.GetValue(defaults));
        }
        target.MergedDimensions = LegendSettings.DefaultKlicMergeDimensions();
        target.NonKlicMergedDimensions.Clear();
        target.MergeRules.Clear();
    }
}
