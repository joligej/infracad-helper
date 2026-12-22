# Installeren en bijwerken

[Terug naar het project](../README.md) · [Handleiding](handleiding.md)

Gebruik de [MSI van de laatste release](https://github.com/joligej/infracad-helper/releases/latest)
voor AutoCAD of Civil 3D 2025, 2026 en 2027 op Windows 64-bit. Dezelfde
installer werkt voor alle drie de jaargangen. Heb je de plug-in al?
Kijk dan bij [Vanuit de plug-in](#vanuit-de-plug-in).

> Stap je over vanaf 1.44.0 of eerder? Bewaar een kopie van je werkbestand.
> Zodra je de legendagegevens in de nieuwe indeling opslaat, kan de oude
> versie die niet meer lezen.

## Met de installer

1. Download `NlcsLegenda-X.Y.Z.msi`. In de bestandsnaam staat het versienummer.
2. Sla je werk op en sluit AutoCAD, Civil 3D en eventuele Core Console-sessies.
3. Voer de MSI uit. Deze werkt een eerdere MSI-installatie bij.
4. Start CAD en open het tabblad **NLCS Legenda**. Via **Help** zie je voor
   welke versie de handleiding is geïnstalleerd.

Je installeert voor je eigen Windows-account. Daar zijn geen beheerdersrechten
voor nodig. De plug-in komt in `%APPDATA%\Autodesk\ApplicationPlugins\NlcsLegenda.bundle`.
Persoonlijke instellingen blijven apart in `%APPDATA%\NlcsLegenda`. Verwijderen
kan via **Windows-instellingen → Apps**.

De installer is ondertekend met het zelfondertekende certificaat van `joligej`.
Windows kan daarom een onbekende uitgever melden. Een certificaat vertrouwen is
een aparte keuze en is niet nodig om de installer uit te voeren. Wil je voorkomen
dat AutoCAD bij volgende updates opnieuw om laadtoestemming vraagt, lees dan
[Uitgever eenmalig vertrouwen](#uitgever-eenmalig-vertrouwen).

Je kunt de download controleren door zijn SHA-256 te vergelijken met
`SHA256SUMS.txt` bij dezelfde release. Gebruik daarvoor bijvoorbeeld
`Get-FileHash` in PowerShell. Meer uitleg staat in [Beveiliging](../SECURITY.md).

## Vanuit de plug-in

1. Open op het lint **Beheer en hulp → Updates controleren** of typ
   `NLCSLEGENDAUPDATES`.
2. Lees de wijzigingen en kies **Downloaden en bijwerken**. Tijdens het
   downloaden kun je doorwerken.
3. Sla je werk op. Sluit alle AutoCAD-, Civil 3D- en Core Console-sessies.
   Het updateprogramma wacht totdat de bestanden vrij zijn.
4. Wacht op **Bijwerken voltooid** en start CAD weer. Als Windows eerst
   opnieuw moet worden gestart, krijg je een melding.

![Updatevenster met demonstratiegegevens](updates.png)

De automatische controle kijkt maximaal één keer per dag op GitHub naar
een nieuwe stabiele versie. Na een netwerkfout wacht de plug-in minstens een
uur. Offline kun je gewoon doorwerken.

| Keuze | Gevolg |
| --- | --- |
| **Later** | Stel de melding één dag uit. |
| **Deze versie overslaan** | Je ziet deze versie alleen nog bij een handmatige controle. |
| **Bij opstarten controleren** uit | Schakel de melding uit voor je Windows-account. |
| **Opnieuw controleren** | Vraag direct de laatste versie op. **Annuleren** stopt alleen die aanvraag. |

Gebruik bij een losse ZIP de [handmatige installatie](#handmatig-met-een-zip).
Het updateprogramma werkt met de MSI per gebruiker. Het vraagt geen
beheerdersrechten en installeert geen certificaten. Bij een onvolledig,
gewijzigd of anders ondertekend bestand stopt de installatie.

Persoonlijke JSON-instellingen worden vóór installatie gekopieerd naar
`%LOCALAPPDATA%\NlcsLegenda\Updates\SettingsBackup` en daarna vergeleken.
De installer heeft geen toegang nodig tot je tekeningen. Bij een mislukte
installatie toont het venster de fout en de locatie van het installatielog.
Met **Opnieuw proberen** kun je verder nadat de oorzaak is verholpen.

## Handmatig met een ZIP

Kies `NlcsLegenda-2025-vX.Y.Z.zip`, `2026` of `2027` voor jouw CAD-jaargang.
Pak `NlcsLegenda.bundle` uit in `%APPDATA%\Autodesk\ApplicationPlugins` en herstart
CAD. De drie DLL’s en het updateprogramma horen bij elkaar. Combineer geen bestanden uit verschillende
versies en gebruik niet tegelijk een losse oude bundle en een MSI-installatie.

## Op een andere computer

Bewaar je werkbestand met de juiste bronpaden. Controleer na installatie
op de andere computer ook deze onderdelen.

- De [losse bronbestanden](handleiding.md#losse-dwgs-als-bron). Kies na een verhuizing alle bestanden opnieuw via **Bronbestanden → Vervangen**.
- Een geëxporteerd profiel via **Profielen → Exporteren/Importeren**.
- Je voorbeeldenbibliotheek. Kies het nieuwe pad via **Overzicht → Voorbeeld → Bibliotheek**.
- Het gebruikte projectbestand met omschrijvingen. Kies het nieuwe pad onder **Teksten**.
- Het gebruikte lettertype, bijvoorbeeld `NLCS-ISO.ttf`, via je organisatie.

Gebruikte voorbeelden zijn ingebed in de DWG. Voor nog niet gebruikte voorbeelden
is de bibliotheek nodig. Meerdere passende varianten vereisen een eigen keuze.

## Aanvullende gegevens in Civil 3D

Voor aanvullende KLIC-gegevens, zoals Object Data, is Civil 3D/Map nodig.
Core Console kan niet alle gegevens lezen die in de volledige Civil 3D-versie
beschikbaar zijn. Zie [KLIC-gegevens](klic-bronnen.md) als er velden ontbreken.

De bestanden voor CAD 2025 en 2026 gebruiken .NET 8.
De bestanden voor CAD 2027 gebruiken .NET 10. De benodigde AutoCAD-bibliotheken
worden door AutoCAD zelf geleverd.

Ontbreekt het lint of het commando? Zie [Problemen oplossen](problemen-oplossen.md).

## Uitgever eenmalig vertrouwen

Het certificaat is zelfondertekend en heeft de naam `CN=joligej`. De handtekening
bevestigt dat de bestanden met dezelfde sleutel zijn ondertekend en daarna niet
zijn gewijzigd. Een externe certificaatautoriteit heeft de identiteit van de
uitgever niet gecontroleerd. Vertrouw dit certificaat alleen als je
software van deze uitgever wilt toestaan, of laat je CAD-beheerder dit regelen.

Download `joligej-codesign.cer` uit dezelfde GitHub-release en controleer de SHA-256
van het certificaat. Die moet overeenkomen met de volgende waarde.

```text
E2B9FBE20EB6E4423BA7DC723116CD77584DE3224ADB0DD8E48EF8089ACC826B
```

Voor Windows-handtekeningcontrole heeft dit zelfondertekende certificaat een
vertrouwensanker nodig. Voor AutoCAD moet het daarnaast bij **Vertrouwde uitgevers**
staan. Gebruik alleen de opslag voor de **huidige gebruiker**.

1. Open `certmgr.msc` en importeer het gecontroleerde openbare certificaat in
   **Vertrouwde basiscertificeringsinstanties → Certificaten**.
2. Importeer hetzelfde certificaat in **Vertrouwde uitgevers → Certificaten**.
3. Start Civil 3D opnieuw. De ondertekende plug-in moet nu zonder laadbevestiging
   starten. Bij een afwijkend, ongeldig of verlopen certificaat blijft controle actief.

Dit certificaat heeft uitsluitend het doel **Code Signing** en de sleuteltoepassing
**Digital Signature**. Het vertrouwen geldt binnen jouw Windows-profiel voor alle code
die met deze sleutel is ondertekend. Installer en updater voeren deze
vertrouwenskeuze niet stilzwijgend uit. Ze veranderen `SECURELOAD`, `TRUSTEDPATHS`
en certificaatopslag niet. Op een andere computer is de vertrouwenskeuze opnieuw
nodig. Bij een toekomstig ander certificaat moet je die keuze opnieuw beoordelen.

[Autodesk over ondertekende plug-ins en vertrouwde uitgevers](https://blog.autodesk.io/autocad-2016-trusted-paths-and-autoloader/).
