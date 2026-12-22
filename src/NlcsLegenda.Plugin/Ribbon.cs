using System.Windows.Input;
using Autodesk.Windows;
using NlcsLegenda.Core;
using AcWindows = Autodesk.AutoCAD.ApplicationServices.Application;

namespace NlcsLegenda.Plugin;

internal static class RibbonBuilder
{
    private const string TabId = "NLCSLEGENDA_TAB";
    private static bool _idleHooked;
    private static bool _sysvarHooked;
    private static string? _lastError;

    public static void Initialize()
    {
        if (HostEnvironment.IsCoreConsole)
            return;
        // lint herstellen na werkruimtewissel of herladen
        if (!_sysvarHooked)
        {
            AcWindows.SystemVariableChanged += OnSystemVariableChanged;
            _sysvarHooked = true;
        }
        if (TryBuild())
            return;
        AcWindows.Idle += OnIdle;
        _idleHooked = true;
    }

    public static void Shutdown()
    {
        if (_idleHooked)
        {
            AcWindows.Idle -= OnIdle;
            _idleHooked = false;
        }
        if (_sysvarHooked)
        {
            AcWindows.SystemVariableChanged -= OnSystemVariableChanged;
            _sysvarHooked = false;
        }
    }

    private static void OnSystemVariableChanged(object? sender,
        Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e)
    {
        if (!string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase))
            return;
        try
        {
            if (!TryBuild() && !_idleHooked)
            {
                AcWindows.Idle += OnIdle;
                _idleHooked = true;
            }
        }
        catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException
            or ArgumentException or System.Runtime.InteropServices.ExternalException or System.IO.IOException or NotSupportedException)
        {
            _lastError = ex.Message;
        }
    }

    public static (bool Tab, int Panels, int Buttons, string Note) Describe()
    {
        if (HostEnvironment.IsCoreConsole)
            return (false, 0, 0, "core console: geen ribbon");
        var ribbon = ComponentManager.Ribbon;
        if (ribbon is null)
            return (false, 0, 0, "ribbon nog niet beschikbaar");
        var tab = ribbon.FindTab(TabId);
        if (tab is null)
            return (false, 0, 0, _lastError ?? "tab niet gevonden");
        int buttons = tab.Panels.Sum(p => p.Source?.Items.OfType<RibbonRowPanel>().Sum(row => row.Items.OfType<RibbonButton>().Count()) ?? 0);
        return (true, tab.Panels.Count, buttons, "ok");
    }

    private static void OnIdle(object? sender, EventArgs e)
    {
        try
        {
            if (TryBuild())
            {
                AcWindows.Idle -= OnIdle;
                _idleHooked = false;
            }
        }
        catch (System.Exception ex) when (ex is Autodesk.AutoCAD.Runtime.Exception or InvalidOperationException
            or ArgumentException or System.Runtime.InteropServices.ExternalException or System.IO.IOException or NotSupportedException)
        {
            _lastError = ex.Message;
            AcWindows.Idle -= OnIdle;
            _idleHooked = false;
        }
    }

    private static bool TryBuild()
    {
        var ribbon = ComponentManager.Ribbon;
        if (ribbon is null)
            return false;
        if (ribbon.FindTab(TabId) is null)
            Build(ribbon);
        return true;
    }

    private static void Build(RibbonControl ribbon)
    {
        var tab = new RibbonTab { Title = "NLCS Legenda", Id = TabId };
        foreach (var group in RibbonGroup.All)
        {
            var source = new RibbonPanelSource { Title = group.Title };
            AddColumn(source, group.Actions.Take(RibbonGroup.VisibleRows));
            if (group.Actions.Length > RibbonGroup.VisibleRows)
            {
                source.Items.Add(new RibbonPanelBreak());
                AddColumn(source, group.Actions.Skip(RibbonGroup.VisibleRows));
            }
            tab.Panels.Add(new RibbonPanel { Source = source });
        }
        ribbon.Tabs.Add(tab);
    }

    private static void AddColumn(RibbonPanelSource source, IEnumerable<RibbonAction> actions)
    {
        var column = new RibbonRowPanel();
        foreach (var (text, command, tip) in actions)
        {
            if (column.Items.Count > 0) column.Items.Add(new RibbonRowBreak());
            var help = OfflineHelp.Find(command);
            column.Items.Add(new RibbonButton
            {
                Text = text,
                ShowText = true,
                ShowImage = true,
                Size = RibbonItemSize.Standard,
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                Image = RibbonIcons.Get(command, 16),
                LargeImage = RibbonIcons.Get(command, 32),
                CommandParameter = command,
                CommandHandler = CommandRunner.Instance,
                IsToolTipEnabled = true,
                ToolTip = new RibbonToolTip
                {
                    Title = text, Content = tip, Command = command,
                    IsHelpEnabled = help is not null, HelpSource = help, HelpTopic = ""
                }
            });
        }
        source.Items.Add(column);
    }
}

internal sealed class CommandRunner : ICommand
{
    public static readonly CommandRunner Instance = new();

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter)
    {
        var command = parameter switch
        {
            RibbonButton button => button.CommandParameter as string,
            string text => text,
            _ => null
        };
        if (string.IsNullOrEmpty(command))
            return;
        AcWindows.DocumentManager.MdiActiveDocument?.SendStringToExecute(command + " ", true, false, true);
    }
}
