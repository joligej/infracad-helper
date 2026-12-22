# Onderhoud en controles

Een wijziging aan **Bijwerken** raakt vaak meer dan één commando. Controleer
dezelfde legenda ook in **Overzicht**, **Samenstellen** en de export. De gekozen
bron en de getoonde regels moeten daar overeenkomen.

## Waar staat de code?

| Onderdeel | Begin hier |
| --- | --- |
| Keuze van legenda en bronnen | `Commands.Targeting.cs` en `LegendManagement.SourceSelection` |
| Objecten en hun weergave | `DrawingAnalyzer.cs` en de bestanden `DrawingAnalyzer.*.cs` |
| Groeperen, uitsluiten en vasthouden van regels | `NlcsLegenda.Core`, onder meer `LegendComposition.cs` en `LegendMatches.cs` |
| Invoegpunt en opnieuw tekenen | `Commands.Legends.cs` en `LegendBuilder.cs` |
| Lagen, symbolen en onderdelen uit andere DWG’s | `LegendBuilder.Layers.cs`, `LegendBuilder.Symbols.cs` en `LegendBuilder.Imports.cs` |
| Lint en instellingen | `RibbonGroup.cs`, `SettingsDialog.Pages.cs` en `SettingsDialog.Navigation.cs` |
| Proeven die AutoCAD nodig hebben | `src/NlcsLegenda.Plugin/CadTests` en `dev/scripts/Run-ReleaseAcceptance.ps1` |

De [bouw- en testinstructies](../CONTRIBUTING.md) vermelden de vereiste software.
De [prestatiemetingen](prestaties.md) beschrijven de gebruikte tekeningen en wat
de metingen precies omvatten.

## Een wijziging in een tekening controleren

1. Werk in een kopie. Maak twee legenda’s met verschillende instellingen.
   Sluit één regel uit, pas een tekst aan en zet de andere legenda vast.
2. Wissel bij de eerste legenda tussen een selectie, een kaartvenster en een
   losse DWG. Kijk of een eerdere selectie de nieuwe bron nog beperkt.
3. Werk de legenda bij en controleer ook de tweede legenda. Vergelijk bij een
   kopie op een layout de positie en afmetingen op papier.
4. Sla op, open opnieuw en werk nogmaals bij. Controleer bij een geïmporteerd
   symbool ook geneste onderdelen en geometrie op laag 0. Vergelijk het
   lijnpatroon voor en na `AUDIT`.
5. Controleer na annuleren en na een fout of de vorige legenda nog intact is.
   Geef een fout bij het opbouwen van een regel door aan de transactie. Zo kan
   AutoCAD de hele bewerking terugdraaien.

## KLIC en Map

De volgorde van tabellen kan bepalen welke veldwaarde de legenda gebruikt.
Test ontbrekende velden, lege waarden en twee verschillende waarden voor
hetzelfde object. Zie [KLIC-bronnen](klic-bronnen.md).

`ProjectModel.ODTables` hoort bij het gedeelde Map-project. Wie die verzameling
vrijgeeft, kan de volgende analyse laten mislukken. Ruim alleen de eigen
tijdelijke objecten op. Controleer na afloop ook de actieve tekening.

De eerdere proef in Civil 3D 2027 vergeleek 76.704 records met 745.963
veldwaarden met de Map-API. Met dezelfde bron ook als geneste xref waren
het 153.408 records. Herhaal de analyse drie keer met de bron op alleen-lezen.
Een gewone build controleert deze koppeling niet.

## Vensters en pictogrammen

Voeg knoppen direct aan het bovenliggende venster toe. Dat venster ruimt de
knoppen bij het sluiten op. Geef zelf aangemaakte lettertypen en afbeeldingen
apart vrij. Test de vensters ook met grotere tekst en een klein werkgebied.
De pictogramproef draait apart om de schermschaal van de vensterproeven
ongemoeid te laten.

In Civil 3D 2027 trad een GDI+-fout in
`LayerManager.MultiTreeView.OnDrawNode` ook op zonder de plug-in. Bij een
nieuwe melding is de aanroepketen belangrijk. Het lokale bestand
`%LOCALAPPDATA%\NlcsLegenda\gdi.log` bevat maximaal acht meldingen per sessie
en blijft onder 256 KiB. Een `cer.log` alleen verklaart geen crash.

## Aanroepen buiten .NET

- `ViewportState` leest DXF-groep 90 om ook op een inactieve layout te zien
  of een kaartvenster aanstaat. Het geeft de resultaatbuffer direct vrij.
- `CommandHelp` koppelt via `acedSetFunHelp` elk commando aan het lokale
  HTML-bestand. Na de registratie wordt de gebeurtenis op Idle losgekoppeld.
- `WindowsInstaller` leest de ondertekening en de eigenschappen van de MSI.
  `WindowsPackage` sluit de database, de query en elk record ook bij een fout.
  Een waarde die niet in de eerste buffer past, wordt opnieuw gelezen.

De interopcode wordt bij het bouwen gegenereerd. Voor de AutoCAD-functies
is de zoekmap beperkt tot de programmamap, voor de Windows-functies tot
System32. Controleer bij wijzigingen ook het [updateprotocol](update-protocol.md).

## CodeQL

De GitHub-workflow controleert de C#-bron met `security-and-quality` zonder
te bouwen. Vergelijk bij onderhoud dezelfde set regels op de oude en de
nieuwe versie. Een aparte scan tijdens het bouwen ziet ook de door .NET
gegenereerde code, waaronder de reguliere expressies en de aanroepen van
Windows en AutoCAD. Controleer bij zo’n melding de aanroep in de broncode,
de herkomst van de bibliotheek en wie het resultaat vrijgeeft.
