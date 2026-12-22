# Updates en installatie

De opstartcontrole vraagt alleen de nieuwste stabiele release van
`joligej/infracad-helper` op. Geen tekening, projectpad, computer-id of accounttoken
wordt verstuurd. GitHub ontvangt een normale HTTPS-aanvraag en de vaste user-agent
`NlcsLegenda-Updates/1`. De controle draait buiten de CAD-thread en wordt bij
sluiten geannuleerd. In Core Console wordt hij niet gestart.

## Van controle naar installatie

1. Vergelijk de drie versienummers. Sla concepten, testversies en oudere of
   gelijke versies over. GitHub ETags en een dagelijkse cache beperken aanvragen.
   De time-out is tien seconden. Rate limits worden ook handmatig gerespecteerd.
2. Accepteer uitsluitend complete release-assets met een SHA-256-digest en het
   verwachte adres onder dezelfde repository en tag. `update.json` vermeldt
   CAD-jaargangen en de minimale updater. Zonder passend manifest blijft alleen
   de handmatige route beschikbaar.
3. Na akkoord start de download naar een tijdelijk bestand. De limiet is
   64 MiB en de download mag vijf minuten duren. Controleer grootte en SHA-256 voordat het bestand wordt klaargezet.
   Alleen HTTPS-downloads via GitHub en de twee gebruikte assetdomeinen zijn geldig.
4. Controleer de daadwerkelijke bestandshandtekening via Windows
   `MsiGetFileSignatureInformationW` met `MSI_INVALID_HASH_IS_FATAL`. Vergelijk de
   SHA-256-vingerafdruk van het uitgeverscertificaat met de ingebouwde waarde.
   Controleer ook de geldigheid en het doel van het certificaat. Een certificaat alleen uitlezen bewijst
   niet dat het bestand ongewijzigd is. Er wordt geen certificaat geïmporteerd.
5. Controleer in de ondertekende MSI de productnaam, UpgradeCode, versie,
   installatie per gebruiker, `NLCSACADYEARS` en `NLCSUPDATEPROTOCOL`. Losse metadata
   kan daardoor geen ongeschikte installer geschikt verklaren.
6. Kopieer de ondertekende helper buiten de installatiebundel. Controleer de kopie
   opnieuw en geef een kleine, gevalideerde opdracht mee. Een exclusief bestandsslot
   voorkomt twee installaties tegelijk. Een ander slot voorkomt dubbele meldingen.
7. Wacht op twee opeenvolgende controles zonder `acad` of `accoreconsole`.
   Na twee uur stopt het wachten met een melding. Sluit of beëindig nooit een
   CAD-proces. Controleer vlak voor installeren opnieuw de versie, het bestand
   en de actieve processen. Vergrendel de MSI tijdens de installatie tegen
   schrijven en verwijderen.
8. Start Windows Installer zonder herstart en met Restart Manager uitgeschakeld.
   Windows Installer schrijft eerst de nieuwe bestanden. Daarna verwijdert het
   de oude versie, nog binnen dezelfde transactie (`MajorUpgrade` na
   `InstallExecute`). Bij een schrijffout blijft de oude registratie zo
   beschikbaar. Controleer na afloop de registratie, DLL-versies en persoonlijke
   instellingen. Vanaf 1.42.1 worden ook de
   geïnstalleerde DLL-handtekeningen gecontroleerd. Exitcode 3010 wordt als noodzakelijke
   Windows-herstart getoond, zonder die uit te voeren. Bij 3010 volgt de controle
   van uitgestelde bestandsvervanging pas bij een CAD-start na de Windows-herstart.
   De bestandscontrole gebruikt de CAD-jaargangen uit de ondertekende MSI.
9. Meld na de volgende normale CAD-start eenmaal welke update werkelijk is geladen.

Een handmatige controle neemt een nog lopende opstartcontrole in dezelfde CAD-sessie
over. De oude aanvraag wordt geannuleerd en afgerond voordat de nieuwe begint.
Mislukt een hercontrole, dan vervallen de eerdere download- en overslaankeuzes totdat
een nieuwe controle slaagt. Annuleren stopt de aanvraag zonder uitstel te bewaren.
**Later** bij een aangeboden update en het succesvol starten van de updater bewaren
een dag uitstel, zodat een klaargezette installatie niet opnieuw wordt aangeboden.
Een gesloten venster verwerkt geen nieuwe meldingen meer.

## Bewaarde gegevens

`%LOCALAPPDATA%\NlcsLegenda\Updates` bevat de updatevoorkeuren, releasecache,
installatielog, uitslag, downloads en tijdelijke helperkopieën. Deze gegevens
staan los van `%APPDATA%\NlcsLegenda` en van legenda-instellingen in DWG’s.
De persoonlijke JSON-bestanden worden vóór installatie gekopieerd en achteraf
met SHA-256 vergeleken. Bij verschillen volgt een melding. De bestanden blijven staan.

Voltooide downloads tot en met de geladen versie worden opgeruimd. Helperkopieën
komen na twee dagen voor opruimen in aanmerking, uitsluitend wanneer geen
installatie loopt. Onbekende bestanden, submappen en reparse-points worden
niet gevolgd of verwijderd. Instellingenback-ups blijven beschikbaar.

## Grenzen en onderhoud

Automatische installatie vereist de per-user MSI-installatie op de verwachte
locatie. ZIP’s, ontwikkelbuilds, versieverschillen tussen geladen en geregistreerde
software en onbekende hosts krijgen een handmatige route. Een gebruiker moet
altijd zelf kiezen om te installeren.

Het certificaat is zelfondertekend. De identiteit van de uitgever is niet door
een externe partij vastgesteld. De updater weigert een ander of verlopen
certificaat. Bereid een wisseling voor in een aparte release of installeer de
nieuwe versie handmatig. Een download kan de vertrouwde uitgever niet wijzigen.
Het huidige certificaat verloopt op 22 september 2031.

De helper gebruikt .NET Windows Desktop 8 of een nieuwere hoofdversie, zoals .NET
10 bij Civil 3D 2027. Hij draait buiten AutoCAD en vervangt nooit geladen DLL’s.
Een programma dat na de laatste controle alsnog CAD opent, kan Windows Installer
nog een bestandsvergrendeling laten melden. De updater geeft geen toestemming om
dat programma te beëindigen. Laat CAD daarom gesloten totdat de update klaar is.

## Verificatie

De tests controleren versie- en bronbeleid, hashfouten, redirects, limieten,
annuleren, offlinegebruik, caching, voorkeuren en exclusieve toegang. De vensters
worden op vier schermschalen gecontroleerd. `Test-UpdatePackage.ps1` wijzigt een
ondertekende MSI-tabel en controleert dat validatie die wijziging weigert.
`Test-InstallerRollback.ps1` gebruikt een afzonderlijk testproduct, veroorzaakt
een fout na het schrijven van nieuwe bestanden en controleert de oude DLL,
het hulpbestand en de productregistratie. Daarna moeten de gewone upgrade en
de verwijdering slagen.

Houd bij wijzigingen de vaste componentcodes per bestand of bestandsgroep
aan. De gekozen volgorde van [RemoveExistingProducts](https://learn.microsoft.com/en-us/windows/win32/msi/removeexistingproducts-action)
gebruikt de [componentregels van WiX](https://docs.firegiant.com/wix/schema/wxs/majorupgrade/).
Controleer ook of een verouderd hulpbestand verdwijnt.

Een echte update wordt daarnaast met de publieke, ondertekende bestanden getest,
inclusief wachten op CAD, instellingenbehoud en opnieuw laden na herstart.


Vanaf 1.42.1 ondertekent de releasebouw alle DLL’s met hetzelfde certificaat als
de updater. Iedere bundel wordt eenmaal gebouwd en ondertekend. ZIP en MSI nemen
die bestanden ongewijzigd over, inclusief de tijdstempels. De certificaatopslag
blijft een expliciete gebruikers- of beheerderskeuze; automatisch updaten wijzigt
het vertrouwen niet. Zie [Uitgever vertrouwen](installatie.md#uitgever-eenmalig-vertrouwen).
