# Bijdragen

Werk op een aparte branch en houd de wijziging gericht. Beschrijf in de pull
request wat de tekenaar merkt en hoe je dat hebt gecontroleerd. Gebruik bij een
bugmelding liefst een kleine voorbeeldtekening zonder projectgegevens. Vermeld
de CAD-versie, de handelingen en het verwachte resultaat.

## Bouwen en testen

Gebruik Windows, PowerShell 7.4 of nieuwer en de .NET SDK. AutoCAD 2025 en
2026 gebruiken .NET 8, AutoCAD 2027 gebruikt .NET 10. De build haalt de
AutoCAD-referenties standaard uit NuGet.

```powershell
dotnet build NlcsLegenda.slnx -c Release
dotnet test tests/NlcsLegenda.Core.Tests -c Release
dotnet test tests/NlcsLegenda.Update.Tests -c Release
dotnet run --project tests/NlcsLegenda.Ui.Tests -c Release
dotnet run --project tests/NlcsLegenda.Ui.Tests -c Release -- --icons
pwsh -File dev/scripts/Test-CoreConsoleState.ps1
pwsh -File dev/scripts/Test-Help.ps1
```

Voeg bij een fout een test toe die het probleem laat zien. De vensterproeven
draaien apart op 100%, 125%, 150% en 200%. Zie [Onderhoud en controles](docs/codekwaliteit.md)
voor de indeling van de code en de controles in een tekening.

## Controleren in AutoCAD of Civil 3D

Bouw eerst voor het juiste jaartal. Sluit andere CAD-sessies voor een proef met
het gewone profiel. Gebruik een nieuwe uitvoermap per proef.

```powershell
dotnet build src/NlcsLegenda.Plugin -c Release -p:AcadVersion=2027
./dev/scripts/Run-ReleaseAcceptance.ps1 -AcadVersion 2027 -Cases files,sourceview,linetypes
```

Laat `-Cases` weg voor de volledige ronde. Geef met `-ReferenceTemplatePath` het
pad naar de DWT op om ook de scheidingsbanden, arceringen, afdekvlakken en
maatvoering te vergelijken. Met `-PluginPath` test je de geïnstalleerde DLL.

Met `-Isolated` vraagt iedere proef om een eigen CAD-profiel. Als AutoCAD dat
profiel niet kan maken, stopt de proef. Controleer bij een melding over
`TempDirectory` of het actieve profiel een tijdelijke map heeft. Probeer de
gewone proef pas wanneer de andere CAD-sessies gesloten zijn.

Controleer de normale opstart, het lint, de bediening en het afsluiten ook
zelf in Civil 3D. De automatische proeven laden de DLL rechtstreeks.

## Tekst en afbeeldingen

Pas de uitleg aan in [de handleiding](docs/handleiding.md) en de bijbehorende
pagina’s. In `docs/help-topics.json` staat bij welk onderwerp F1 opent. De
installer en de ZIP’s gebruiken dezelfde teksten als GitHub.

```powershell
./dev/scripts/Build-Help.ps1 -OutputDirectory ./artifacts/Help
dotnet run --project tests/NlcsLegenda.Ui.Tests -c Release -- --docs docs
```

Controleer de afbeeldingen en probeer F1, de hulpknoppen en de zoekfunctie
zonder netwerk. Gebruik voor afbeeldingen de voorbeeldgegevens van de tests.
Houd interne handleidingen, projecttekeningen en schermafbeeldingen daarvan
buiten de repository.

## Stijl

Volg `.editorconfig`. Kies herkenbare namen en gebruik `var` waar het type
duidelijk is. Houd de namen van opgeslagen instellingen en openbare commando’s
stabiel. Schrijf korte Nederlandse opmerkingen in kleine letters als de reden
voor een keuze anders onduidelijk blijft.

## Een versie uitbrengen

1. Geef `VersionPrefix` in `Directory.Build.props`, `AppVersion` in
   `deploy/NlcsLegenda.bundle/PackageContents.xml` en de kop in `CHANGELOG.md`
   hetzelfde versienummer.
2. Controleer na het samenvoegen of de vereiste controles zijn geslaagd en of
   de lokale `main` gelijk is aan `origin/main`. Controleer in PowerShell na
   iedere Git- en GitHub-opdracht `$LASTEXITCODE`.
3. Maak een nieuwe tag `vX.Y.Z`. Overschrijf nooit een bestaande tag.
   De workflow controleert het versienummer, bouwt de drie bundels en
   ondertekent de updater, DLL’s en MSI. De ZIP’s en de MSI bevatten dezelfde
   ondertekende bestanden.
4. Download de openbare bestanden, controleer de controlesommen en voer
   `Test-ReleaseSignatures.ps1 -ContentsDirectory <Contents>` per bundel uit.
   Installeer de openbare MSI en vergelijk de negen DLL’s en de updater
   met de ZIP’s. Herhaal de CAD-proeven met de geïnstalleerde DLL.

Wijzig je de updater, bouw die dan met `dev/scripts/Build-Updater.ps1`.
Draai ook `Test-InstallerRollback.ps1` met WiX 5 en
`Test-UpdatePackage.ps1 -SignedMsi <MSI>`. Test een update met CAD open.
Controleer na normaal afsluiten de installatie, de instellingen en de volgende
start. Laat `SECURELOAD` en de vertrouwde mappen van de gebruiker ongemoeid.
Meer over de uitgever en certificaatwisseling staat in het
[updateprotocol](docs/update-protocol.md).
