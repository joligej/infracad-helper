namespace NlcsLegenda.Plugin;

internal sealed record RibbonAction(string Text, string Command, string Tip);

internal sealed record RibbonGroup(string Title, params RibbonAction[] Actions)
{
    internal const int VisibleRows = 3;

    internal static readonly RibbonGroup[] All =
    [
        new("Legenda",
            new("Genereren", "NLCSLEGENDA", "Maak een legenda van objecten, de huidige tekening of losse DWG’s."),
            new("Bijwerken", "NLCSLEGENDAUPDATE", "Bekijk de wijzigingen en werk de gekozen legenda bij."),
            new("Overzicht", "NLCSLEGENDAINFO", "Bekijk de regels en pas de volgorde of voorbeelden aan.")),
        new("Bronnen",
            new("Bronbestanden", "NLCSLEGENDABRONBESTANDEN", "Kies losse DWG’s of gebruik de huidige tekening."),
            new("Xrefs", "NLCSLEGENDAXREFS", "Kies welke xrefs meetellen."),
            new("Kaartvensters", "NLCSLEGENDABRONVENSTER", "Neem de inhoud en eventueel de laagweergave van kaartvensters over."),
            new("Gewijzigde DWG’s", "NLCSLEGENDAGEWIJZIGD", "Controleer de bronbestanden en werk alleen de betrokken legenda’s bij."),
            new("Broncontrole", "NLCSLEGENDABRONCONTROLE", "Bekijk welke bronnen meetellen en waarom regels ontbreken."),
            new("Object controleren", "NLCSLEGENDAELEMENT", "Klik op een object om te zien of het in de legenda komt.")),
        new("Regels",
            new("Samenstellen", "NLCSLEGENDASAMENSTELLEN", "Kies de regels voor de legenda of voeg een eigen regel toe."),
            new("Samenstelling vastzetten", "NLCSLEGENDAVASTZETTEN", "Bewaar goedgekeurde regels en beoordeel nieuwe voorstellen."),
            new("Uitvinken", "NLCSLEGENDAUITVINKEN", "Klik op objecten in de tekening om hun regels uit te sluiten."),
            new("Regel overnemen", "NLCSLEGENDAOVERNEMEN", "Neem een getekende regel met tekst en voorbeeld over."),
            new("Gekoppeld voorbeeld", "NLCSLEGENDAVOORBEELDKOPPELEN", "Koppel een voorbeeld aan een bronobject of een Civil 3D-profielonderdeel."),
            new("Statussen", "NLCSLEGENDASTATUS", "Maak eigen statussen en wijs er regels aan toe.")),
        new("Instellingen",
            new("Lokale instellingen", "NLCSLEGENDAOPTIES", "Wijzig de instellingen van één legenda."),
            new("Globale standaard", "NLCSLEGENDASTANDAARD", "Kies de instellingen voor nieuwe legenda’s."),
            new("Profielen", "NLCSLEGENDAPRESET", "Bewaar instellingen voor later gebruik.")),
        new("Tekst en lagen",
            new("Elementtekst", "NLCSLEGENDATEKST", "Klik op een element om de omschrijving aan te passen."),
            new("Omschrijvingen", "NLCSLEGENDAOMSCHRIJVINGEN", "Bewerk de omschrijvingen per element."),
            new("Laagnaam", "NLCSLEGENDALAAGNAAM", "Pas een NLCS-laagnaam aan.")),
        new("Uitvoer",
            new("Viewport", "NLCSLEGENDAVIEWPORT", "Plaats een viewport rond de legenda."),
            new("Naar model of layout", "NLCSLEGENDAVERPLAATSEN", "Verplaats de legenda met behoud van de afmetingen op papier."),
            new("Publiceren", "NLCSLEGENDAPUBLICEREN", "Maak een losse DWG met de zichtbare legenda’s voor gebruik als xref."),
            new("Bladen vergelijken", "NLCSLEGENDAVERGELIJKEN", "Vergelijk teksten en voorbeelden en bewaar bewuste uitzonderingen."),
            new("Exporteren", "NLCSLEGENDAEXPORT", "Bewaar regels als CSV en JSON."),
            new("Batch", "NLCSLEGENDABATCH", "Maak één uittrekstaat van alle tekeningen in een map.")),
        new("Beheer en hulp",
            new("Legenda’s", "NLCSLEGENDABEHEER", "Zoek een legenda, zoom erop in of werk meerdere legenda’s bij."),
            new("Opslag", "NLCSLEGENDAOPSLAG", "Bekijk de opslag per legenda en bron of ruim ongebruikte voorbeelden op."),
            new("Help", "NLCSLEGENDAHELP", "Open de handleiding."),
            new("Resetten", "NLCSLEGENDARESET", "Begin opnieuw met de globale standaard. Bron, naam en positie blijven behouden."),
            new("Instellingenbestanden", "NLCSLEGENDACONFIG", "Bekijk waar de instellingen en omschrijvingen zijn opgeslagen."),
            new("Updates controleren", "NLCSLEGENDAUPDATES", "Zoek naar een nieuwe versie en installeer die na het afsluiten."))
    ];
}
