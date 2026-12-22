# Maatvoering

Kies **Lokale instellingen → Maten** voor de afmetingen op papier. De
plug-in rekent bij een model in meters met `papier-mm × schaal / 1000`.
Een voorbeeldvak van 24 mm wordt bij 1:500 dus 12 m breed in modelruimte.

Met **Lokale instellingen → Legenda → Templateopmaak herstellen** zet je
maten, lagen, kolommen, koppen en voorbeelden terug. De extra hoeveelheden
en de totaalregel gaan uit. Eigen teksten, schaal, handmatige volgorde en
bronkeuzes blijven staan.

## Afmetingen op papier

De maten zijn in oktober 2026 gemeten in de voorbeelden op 1:200, 1:500 en 1:1000.

| Onderdeel | Papiermaat of eigenschap |
| --- | --- |
| Lijn, vlak en arceringsvoorbeeld | 24 × 5 mm, met lijnen over de volle breedte |
| Afstand tussen opeenvolgende regelmiddens | 6,3099 mm |
| Tekstkolom vanaf de linker voorbeeldrand | 29,7188 mm |
| Ruimte tussen voorbeeld en tekst | 5,7188 mm |
| Titel | 5 mm, onderstreept, laag T50, ACI 130 |
| Statuskop en omschrijving | 2,5 mm, laag T25, ACI 7 |
| Titelbasislijn tot eerste statusbasislijn | 6,9257 mm |
| Basislijn van de omschrijving onder voorbeeldmidden | 0,7097243 mm |
| Kolombreedte | 143 mm |
| Lettertype | NLCS-ISO.ttf, breedtefactor 1 |
| Meerregelige omschrijvingen | MText-regelafstandfactor 0,624 (minimaal) |
| Hulpkaders | Aparte niet-plotbare laag, ACI 40, lijndikte 0,18 mm |
| Opmerkingenkop | 5 mm, onderstreept, dezelfde tekststijl en laagkleur als de titel, ACI 130 (ByLayer) |
| Opmerkingentekst | 2,5 mm, tekstbreedte 128,8894 mm |
| Schaalbalk | 40 × 2 mm, vier segmenten met elk twee halve stroken |
| Schaalbalklabels | 1,8 mm, boven de balk, laatste label met eenheid |
| Schaaltekst | 1,8 mm, links onder de balk |

De voorbeelden gebruiken DBText. De plug-in tekent de legenda met MText en
corrigeert de linker zijruimte van het NLCS-lettertype met 0,1 keer de
teksthoogte. Voor tekst met meerdere regels geldt de gemeten factor 0,624.
De hoogte van de tekst bepaalt hoeveel ruimte de volgende regel krijgt.
Opmerkingen behouden hun eigen alineaopmaak.

De plug-in gebruikt de standaardstijl voor NLCS-ISO, ook als in de tekening al
een afwijkende stijl met die naam bestaat. Kies je zelf een andere stijl,
dan krijgt die voorrang. Ontbreekt de gekozen stijl, dan krijg je een
melding en blijft de vorige legenda staan.

## Schaal en stand van symbolen

Een symbool behoudt standaard zijn modelmaat en spiegeling. De legenda toont
de oorspronkelijke stand uit het blok. Doorsnedesymbolen behouden de stand
van de doorsnede. Zie [Symbolen en voorbeeldvakken](handleiding.md#symbolen-en-voorbeeldvakken)
voor de uitzonderingen en de keuze **Passend maken in het voorbeeldvak**.

Bij een expliciete NLCS-schaalvariant rekent de plug-in de maat eenmaal om
met `gekozen schaal / bronschaal`. Dit geldt ook voor een overgenomen
arceerpatroon. Bij een grote symboolmaat wordt de voorbeeldkolom breder en
blijft de tekstruimte gelijk. Ongelijk geschaalde symbolen kunnen als lokaal
blok worden bewaard.

De hoeveelhedenkolom (18 mm), afstand tussen kolommen (10 mm) en kadermarge
(5 mm) zijn instelbare aanvullingen. Ze zijn geen maten uit de template.
Het buitenkader staat standaard uit.

## Maten controleren

`NLCSLEGENDATEMPLATECONTRACTTEST` vergelijkt de geproduceerde geometrie met
afzonderlijk vastgelegde meetpunten op drie schalen, met een tolerantie van
0,002 mm op papier voor de afgeronde maten. `NLCSLEGENDAPAPERSCALETEST` controleert
ook 1:100. De schaalvariant- en grote-symbolenproeven controleren xrefs, de echte
bronmaat, samenvoeging, vrije tekstruimte en ongewijzigde bronbestanden. Deze
objectmetingen vullen de visuele controle van de geplotte uitvoer aan.

`NLCSLEGENDATEMPLATEFILETEST` leest daarnaast de originele DWT via de
omgevingsvariabele `NLCS_TEMPLATE_REFERENCE`. Deze proef vergelijkt de geproduceerde
teksthoogtes, stijl, posities en de hoogte van een meerregelige omschrijving
rechtstreeks met de bron en controleert de bronhash. De bron is niet opgenomen in
de repository. Gebruik met het acceptatiescript `-Cases templatefile` en
`-ReferenceTemplatePath <pad-naar-DWT>`.

## Scheidingsbanden

Elk van de drie scheidingsbanden heeft twee doorlopende kantlijnen (ACI 210,
0,35 mm) en twee binnenlijnen met de stijl van de bronlaag.
De lijnrichting volgt de template. De afstanden zijn op 16 oktober 2026 uit de
1:200-voorbeelden gemeten en worden als papiermaten met de legendaschaal omgerekend.

| NLCS-element | Tussen kantlijnen | Tussen binnenlijnen |
| --- | --- | --- |
| KANTOPSLUITING_SCHEIDINGSBAND_100X300 | 1,50 mm | 0,50 mm |
| KANTOPSLUITING_SCHEIDINGSBAND_115X345 | 1,75 mm | 0,60 mm |
| KANTOPSLUITING_SCHEIDINGSBAND_220X440 | 2,20 mm | 1,10 mm |

De getekende breedte van het 115/345-voorbeeld is 350 mm op modelschaal.
Die breedte volgt de getekende voorbeeldlijnen. De naam en omschrijving
worden niet aangepast. De samengestelde weergave geldt alleen voor deze drie
NLCS-elementen met lijngeometrie. Handmatige regels en andere elementen behouden
hun bestaande weergave. Extra voorbeeldlijnen tellen niet mee in hoeveelheden.

De native proef `NLCSLEGENDABANDTEST` vergelijkt de lijnmaten en stijlen
rechtstreeks met de originele DWT op 1:200, 1:500 en 1:1000, lokaal, gecombineerd
en uitsluitend via een xref. Met `-Cases band` voert het acceptatiescript ook
heropenen en vijftig keer bijwerken uit. De referentie blijft buiten git.

## Voorbeeldcontrole

Op 20 oktober 2026 zijn alle 266 voorbeelden uit de lokale referentie naast hun
geplotte uitvoer gezet. De lokale bibliotheek is gecorrigeerd voor ontbrekende
annotaties en de tekenvolgorde van afdekvlakken. De dertien afdrukbare kaders
bij de opbreekvoorbeelden blijven behouden. Niet-afdrukbare hulpkaders worden
weggelaten. Ook drie bijschriften net buiten hun voorbeeldvak zijn meegenomen,
waaronder diameter en materiaal bij de HWA-rioolstreng. De geometrie wordt
rechtstreeks uit de bron overgenomen, met behoud van geneste blokken en
tekenvolgorde. Tekst wordt omgezet naar MText. Deze bedrijfseigen DWG blijft
buiten de openbare repository en installer.

Een samengesteld templatevoorbeeld is via **Overzicht → Voorbeeld** als één geheel
te kiezen. Bij automatische bronanalyse blijven verschillende NLCS-elementen en
weergavevarianten afzonderlijke regels. Losse maatvoering en annotaties worden
niet vanzelf legendaregels. Daarvoor is een gekozen voorbeeld of eigen regel nodig.
Een expliciete schaalvariant in de bron wordt omgerekend, ook wanneer een
templateblad zelf voorbeelden met verschillende schaalsuffixen bevat.

De proeven `NLCSLEGENDAEXAMPLEAPPEARANCETEST` en
`NLCSLEGENDAEXAMPLEREVISIONTEST` controleren bronvorm, achtergrondkleur,
bibliotheekupdates, gelijknamige blokken en behoud van andere legenda's.
De tweede proef heeft ook een controle na opslaan en heropenen.

De controle omvat elf bronoverzichten, vijftien vergelijkingsbladen met alle
266 voorbeelden en negen complete legenda's. De vergelijkingsbladen zetten
bron, automatische analyse en expliciet gekozen voorbeeld naast elkaar op
gelijke schaal. De complete legenda's zijn op hun eigen modelschaal geplot.
Extra blokschaling zou ook lijnpatronen beïnvloeden. Een bronblad met meerdere
schaalvarianten is daarom geen pixelreferentie voor iedere schaal tegelijk.
Grote symbolen en lange teksten krijgen zo nodig meer ruimte. Projectgebonden
toelichtingen en soortenlijsten worden niet als objectbeschrijving geraden.
