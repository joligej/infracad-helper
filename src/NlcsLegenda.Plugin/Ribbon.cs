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
        AddPanel(tab, "Legenda",
            ("Genereren", "NLCSLEGENDA", "Maak een legenda van de tekening of selectie."),
            ("Bijwerken", "NLCSLEGENDAUPDATE", "Werk de bronnen bij met behoud van je instellingen en samenstelling."),
            ("Resetten", "NLCSLEGENDARESET", "Begin opnieuw met de globale standaard; bron, naam en positie blijven behouden."),
            ("Overzicht", "NLCSLEGENDAINFO", "Bekijk alle regels en pas de volgorde aan."));
        AddPanel(tab, "Inhoud",
            ("Samenstelling vastzetten", "NLCSLEGENDAVASTZETTEN", "Bewaar goedgekeurde regels; nieuwe regels alleen als voorstel."),
            ("Gekoppeld voorbeeld", "NLCSLEGENDAVOORBEELDKOPPELEN", "Neem een bronobject of Civil 3D-profielcomponent als beheerd voorbeeld op."),
            ("Bladen vergelijken", "NLCSLEGENDAVERGELIJKEN", "Vergelijk teksten en voorbeelden; bewaar bewuste uitzonderingen."),
            ("Regel overnemen", "NLCSLEGENDAOVERNEMEN", "Neem een getekende omschrijving en voorbeeld blijvend over."),
            ("Samenstellen", "NLCSLEGENDASAMENSTELLEN", "Regels uitvinken en eigen regels toevoegen."),
            ("Omschrijvingen", "NLCSLEGENDAOMSCHRIJVINGEN", "De tekst per element bewerken."),
            ("Elementtekst", "NLCSLEGENDATEKST", "Eén aangeklikte regel aanpassen."),
            ("Statussen", "NLCSLEGENDASTATUS", "Eigen statussen maken en regels toewijzen."),
            ("Broncontrole", "NLCSLEGENDABRONCONTROLE", "Bekijk waarom regels ontbreken en welke bronnen meetellen."),
            ("Kaartvensters", "NLCSLEGENDABRONVENSTER", "Kies de kaartvensters waarvan inhoud en uiterlijk worden overgenomen."),
            ("Xrefs", "NLCSLEGENDAXREFS", "Kiezen welke xrefs meetellen."),
            ("Laagnaam", "NLCSLEGENDALAAGNAAM", "Een NLCS-laagnaam bewerken."));
        AddPanel(tab, "DWG-bestanden",
            ("Bronbestanden", "NLCSLEGENDABRONBESTANDEN", "Kies losse DWG’s of ga terug naar de bronnen in deze tekening."),
            ("Gewijzigde DWG’s", "NLCSLEGENDAGEWIJZIGD", "Controleer losse DWG’s en werk de legenda’s bij als de bron, datum, omschrijvingen of voorbeelden zijn gewijzigd."),
            ("Opslag", "NLCSLEGENDAOPSLAG", "Bekijk de ruimte per legenda en bron of ruim ongebruikte voorbeelden op."),
            ("Publiceren", "NLCSLEGENDAPUBLICEREN", "Maak een aparte DWG met de zichtbare legenda’s voor gebruik als xref."));
        AddPanel(tab, "Uitvoer",
            ("Naar model of layout", "NLCSLEGENDAVERPLAATSEN", "Verplaats de legenda met behoud van papiermaten en keuzes."),
            ("Viewport", "NLCSLEGENDAVIEWPORT", "Maak een viewport rond de legenda."),
            ("Exporteren", "NLCSLEGENDAEXPORT", "Schrijf de regels weg als CSV en JSON."),
            ("Batch", "NLCSLEGENDABATCH", "Alle tekeningen in een map in één uittrekstaat."));
        AddPanel(tab, "Instellingen",
            ("Lokale instellingen", "NLCSLEGENDAOPTIES", "Schaal, opmaak en inhoud van een legenda."),
            ("Globale standaard", "NLCSLEGENDASTANDAARD", "Instellingen voor nieuwe legenda's."),
            ("Profielen", "NLCSLEGENDAPRESET", "Instellingen bewaren en opnieuw gebruiken."));
        AddPanel(tab, "Beheer en hulp",
            ("Legenda's", "NLCSLEGENDABEHEER", "Legenda's hernoemen, opzoeken en verwijderen."),
            ("Controleren", "NLCSLEGENDAELEMENT", "Zie of een aangeklikt object in de legenda komt."),
            ("Bestanden", "NLCSLEGENDACONFIG", "De instellingenbestanden en hun paden tonen."),
            ("Updates controleren", "NLCSLEGENDAUPDATES", "Controleer op een nieuwe versie en werk bij na het sluiten van CAD."),
            ("Help", "NLCSLEGENDAHELP", "Uitleg over de functies."));
        ribbon.Tabs.Add(tab);
    }

    private static void AddPanel(RibbonTab tab, string title, params (string Text, string Command, string Tip)[] buttons)
    {
        var source = new RibbonPanelSource { Title = title };
        tab.Panels.Add(new RibbonPanel { Source = source });
        for (int start = 0; start < buttons.Length; start += 3)
        {
            var column = new RibbonRowPanel();
            for (int i = start; i < Math.Min(start + 3, buttons.Length); i++)
            {
                if (i > start) column.Items.Add(new RibbonRowBreak());
                var (text, command, tip) = buttons[i];
                var help = OfflineHelp.Find(command);
                column.Items.Add(new RibbonButton
                {
                    Text = text, ShowText = true, ShowImage = true, Size = RibbonItemSize.Standard,
                    Orientation = System.Windows.Controls.Orientation.Horizontal,
                    IsToolTipEnabled = true, Image = RibbonIcons.Get(command, 16), LargeImage = RibbonIcons.Get(command, 32),
                    CommandParameter = command, CommandHandler = CommandRunner.Instance,
                    ToolTip = new RibbonToolTip { Title = text, Content = tip, Command = command, IsHelpEnabled = help is not null, HelpSource = help, HelpTopic = "" }
                });
            }
            source.Items.Add(column);
        }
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
