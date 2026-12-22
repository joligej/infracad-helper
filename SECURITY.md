# Beveiliging

Alleen de [nieuwste versie](https://github.com/joligej/infracad-helper/releases/latest)
krijgt updates.

## Een probleem melden

Kies op [Security](https://github.com/joligej/infracad-helper/security) voor
**Report a vulnerability**. Is die optie niet beschikbaar, vraag dan in een
issue om een privécontact. Laat gevoelige details en projectbestanden weg.
Vermeld in de privémelding de CAD-versie, de versie van NLCS Legenda en de
stappen waarmee het probleem optreedt.

## Gegevens van een tekening

De plug-in verwerkt de tekening, xrefs en gekozen bronbestanden lokaal.
De legenda en de bijbehorende keuzes staan in de werk-DWG. De algemene
instellingen staan in `%APPDATA%\NlcsLegenda\`. Bij publiceren en exporteren
kies je zelf waar de DWG, CSV of JSON terechtkomt. Een export kan laagnamen
en brongegevens bevatten.

## Updates en ondertekening

De optionele updatecontrole vraagt de openbare releasegegevens op bij GitHub.
De plug-in stuurt daarbij geen tekeningen, projectpaden of gebruiksstatistieken
mee. Na je keuze downloadt de updater de MSI. Hij controleert de inhoud,
de controlesom, de uitgever en de productgegevens. De installatie wacht tot
je CAD zelf sluit.

De DLL’s, updater en MSI zijn ondertekend met het zelfondertekende certificaat
`CN=joligej`. Hiermee kun je controleren of de bestanden sinds het ondertekenen
ongewijzigd zijn en van dezelfde sleutel afkomstig zijn. De identiteit van de
uitgever is niet door een externe certificaatautoriteit vastgesteld.

De installer en de updater voegen geen certificaten toe. Als je de uitgever
zelf vertrouwt, geldt die keuze in je Windows-profiel voor alle code die met
deze sleutel is ondertekend. Lees [Uitgever eenmalig vertrouwen](docs/installatie.md#uitgever-eenmalig-vertrouwen)
en het [updateprotocol](docs/update-protocol.md) voordat je die keuze maakt.
