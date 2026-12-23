# Handleiding NLCS Legenda

[Installeren](installatie.md) · [Problemen oplossen](problemen-oplossen.md) · [Alle commando’s](#commandos)

## Eerste legenda

1. Open de tekening waarin de legenda moet komen. Ga naar modelruimte.
2. Kies op het lint **NLCS Legenda → Genereren** of typ `NLCSLEGENDA`.
3. Kies **Schaal** op de opdrachtregel. Voor 1:500 vul je `500` in.
4. Gebruik de hele tekening, wijs met **Uitkiezen** een selectie aan of kies
   met **Bestanden** een of meer losse DWG’s.
5. Kies **Plaatsen** en klik waar de legenda moet komen.
6. Controleer de regels in **Overzicht**. Met **Samenstellen** voeg je regels
   toe of vink je ze uit.

De legenda staat standaard als één blok in modelruimte. **Exploderen bij plaatsen**
maakt er losse objecten van. Pas in beide gevallen de teksten en voorbeelden
via de plug-in aan. Losse bewerkingen in de tekening kunnen bij de volgende
update verdwijnen.

| Wat wil je doen? | Ga naar |
| --- | --- |
| De regels afstemmen op een kaderblad | [Xrefs en kaartvensters](#werken-in-een-kaderbestand-met-xrefs) |
| Meerdere legenda’s in één tekening beheren | [Legenda’s beheren](#legendas-beheren) · [Losse DWG’s](#losse-dwgs-als-bron) · [Publiceren](#publiceren-als-dwg) · [Opschonen](#opslag-en-opschonen) |
| Een regel aanpassen | [Tekst](#een-omschrijving-aanpassen) · [Volgorde](#overzicht-en-eigen-volgorde) · [Voorbeeld](#een-bronobject-als-voorbeeld-gebruiken) |
| Minder regels op het blad | [Samenvoegen](#regels-samenvoegen) · [Uitsluiten](#objecten-aanklikken-om-regels-uit-te-sluiten) |
| De schaal en de ruimte op het blad regelen | [Opmaak](#schaal-en-opmaak) · [Viewport](#een-viewport-rond-de-legenda) |
| Het ontwerp is gewijzigd | [Bijwerken](#een-gewijzigde-tekening-verwerken) · [Goedkeuring behouden](#goedgekeurde-samenstelling-vastzetten) |
| Gegevens controleren | [Ontbrekende regels](#nagaan-waarom-iets-ontbreekt) · [KLIC](#klic-gegevens-bekijken) · [Hoeveelheden](#hoeveelheden-en-export) |

### Leeg beginnen

Zijn er nog geen bronobjecten gevonden? Kies toch **Plaatsen**. Je kunt daarna
[xrefs kiezen](#xrefs) en de legenda laten vullen.

Kies **Blanco** als je zelf wilt bepalen welke regels erin komen. De samenstelling
staat dan vast. Voeg eigen regels toe met **Samenstellen**. Bronregels verschijnen
als voorstel onder **Samenstelling vastzetten**. Daar kun je ze goedkeuren of de
samenstelling weer vrijgeven.

Heb je alle onderdelen uitgezet? Klik dan op **Lege legenda** om de legenda
te selecteren. Deze tekst wordt niet geplot.

### Werken in een kaderbestand met xrefs

1. Plaats de legenda in het kaderbestand.
2. Kies bij **Bronnen → Xrefs** welke tekeningen meetellen.
3. Kies **Kaartvensters** als je alleen de objecten binnen bepaalde kaarten
   op dit blad wilt opnemen. Laat de overzichtskaart buiten de selectie.
4. Vink in **Samenstellen** de gewenste regels aan. Zet ze in **Overzicht**
   in de juiste volgorde en controleer de omschrijvingen.
5. Kies **Samenstelling vastzetten** zodra de inhoud is goedgekeurd.
6. Plaats de legenda op het blad met **Viewport** of **Naar model of layout**.

Een *kaartvenster* geeft het ontwerp weer en bepaalt welke objecten meetellen.
Een *legendavenster* laat de legenda zelf zien.

## Hulp tijdens het werken

Druk op **F1** tijdens een commando of kies **Hulp** in het venster waarin je werkt.
Je krijgt uitleg bij dat onderdeel. Met **Help** op het lint of `NLCSLEGENDAHELP`
open je de hele handleiding. De tekst en afbeeldingen staan op je computer.

In de offline handleiding kun je zoeken op een woord of een commando,
bijvoorbeeld `schaalbalk` of `NLCSLEGENDAUPDATE`. Met Enter ga je naar de
eerste treffer.

Staat een knop niet in beeld? Klik op het pijltje onder de naam van het
lintpaneel. Zo vind je bijvoorbeeld **Broncontrole** onder **Bronnen**.

| Paneel | Direct zichtbaar | Onder het pijltje |
| --- | --- | --- |
| Legenda | Genereren, Bijwerken, Overzicht | |
| Bronnen | Bronbestanden, Xrefs, Kaartvensters | Gewijzigde DWG’s, Broncontrole, Object controleren |
| Regels | Samenstellen, Samenstelling vastzetten, Uitvinken | Regel overnemen, Gekoppeld voorbeeld, Statussen |
| Instellingen | Lokale instellingen, Globale standaard, Profielen | |
| Tekst en lagen | Elementtekst, Omschrijvingen, Laagnaam | |
| Uitvoer | Viewport, Naar model of layout, Publiceren | Bladen vergelijken, Exporteren, Batch |
| Beheer en hulp | Legenda’s, Opslag, Help | Resetten, Instellingenbestanden, Updates controleren |

## Instellingen

| Wat wil je aanpassen? | Kies op het lint |
| --- | --- |
| Eén bestaande legenda | **Lokale instellingen**. Bij meerdere legenda’s wijs je de juiste aan of kies je die uit een lijst. |
| De opzet voor volgende legenda’s | **Globale standaard**. Dit kan ook in een lege tekening. Bestaande legenda’s blijven zoals ze zijn. |
| Een opzet bewaren of delen | [Profielen](#profielen-bewaren-en-delen) |

Druk op Ctrl+F of klik in **Zoek instelling**. Typ bijvoorbeeld `diameter`.
Links zie je de onderdelen met een treffer. Kies er een om naar de instelling
te gaan. Je kunt ook een groep en een veld combineren, bijvoorbeeld
`viewport marge`. Met Esc wis je de zoekopdracht.

Met **Toepassen** sla je de wijzigingen op en blijft het venster open. Bij
**Lokale instellingen** zie je het resultaat meteen in de legenda. Met
**Opslaan** sluit je ook het venster.

Na **Toepassen** kun je pas weer opslaan als je iets wijzigt. **Annuleren**
laat eerder toegepaste wijzigingen staan. Lukt het bijwerken niet, dan blijft
de vorige legenda staan en kun je de instellingen meteen aanpassen.

![Lokale instellingen met de onderdelen links in het venster](instellingen.png)

## Bronnen kiezen

De *bron* bepaalt welke objecten meetellen. Het *voorbeeld* is de lijn,
arcering of het symbool naast de omschrijving.

| Wat wil je laten zien? | Kies |
| --- | --- |
| Ontwerpbestanden die je niet als xref wilt laden | [Losse DWG’s](#losse-dwgs-als-bron) |
| De tekening met de daarin geladen ondergronden | [Xrefs](#xrefs) |
| Een deel van de kaart, met de laagkleuren die je op het blad ziet | [Kaartvensters](#kaartvensters-kiezen) |

### Losse DWG's als bron

Je kunt alle legenda’s van een project in één werkbestand bijhouden. Kies
bijvoorbeeld voor de eerste legenda alleen `Riolering.dwg` en voor de tweede
ook `Verharding.dwg`.

1. Open het werkbestand in modelruimte. Kies **Genereren** en stel de schaal in.
2. Kies **Bestanden** op de opdrachtregel. Selecteer met Ctrl meerdere DWG’s
   uit dezelfde map. Met **Tekening** keer je terug naar het werkbestand.
3. Kies **Plaatsen**, wijs de plek aan en controleer de regels in **Overzicht**.

De plug-in leest de laatst opgeslagen modelruimte van elke gekozen DWG.
Is `Verharding.dwg` een xref in `Riolering.dwg`? Selecteer dan beide bestanden
als je ook de verharding in de legenda wilt zien.

De bestandsnaam komt voor de laagnaam te staan, bijvoorbeeld
`Riolering|B-WE-RI-PUT-S`. Gebruik per legenda verschillende bestandsnamen,
ook als de bestanden in andere mappen staan.

**Bij een bestaande legenda** kies je **Bronnen → Bronbestanden**. De eerste
keer selecteer je de bestanden. Daarna zie je op de opdrachtregel een
genummerde lijst met paden.

| Optie | Werking |
| --- | --- |
| **Toevoegen** | Kies extra bestanden, bijvoorbeeld uit een andere map. |
| **Vervangen** | Kies alle bestanden opnieuw. Gebruik dit als je een bron hebt verplaatst. |
| **Weghalen** | Geef het nummer op van de te verwijderen koppeling. De DWG blijft staan. |
| **Tekening** | Ga terug naar de bronnen in het werkbestand. |

Zolang je losse DWG’s gebruikt, tellen de objectselectie, xrefs en kaartvensters
van het werkbestand niet mee voor deze legenda. Werk met xrefs als dezelfde
tekening meerdere keren in het kader is ingevoegd of als je de kleuren in
het kaderbestand hebt aangepast.

Wil je een eigen regel koppelen? Selecteer de regel in **Overzicht** en kies
**Bron koppelen…**. Kies een voorbeeld uit de lijst en geef aan of het de
bron moet volgen.

### Gewijzigde bronbestanden

Sla de brontekeningen op. Kies **Bronnen → Gewijzigde DWG’s** in het werkbestand.
Controleer de voorgestelde wijzigingen en kies **Bijwerken**. Verander je in
het voorbeeld hierboven alleen de verharding, dan wordt alleen de tweede
legenda bijgewerkt.

Deze controle werkt voor legenda’s met losse DWG’s. Ook wijzigingen in het
projectbestand met omschrijvingen of in de voorbeeldbibliotheek tellen mee.
Toon je de datum, dan telt een nieuwe dag ook mee. Bij een onleesbare bron
blijft de vorige legenda staan. Lees de melding op de opdrachtregel.

Heb je een xref herladen of in het werkbestand getekend? Kies **Bijwerken**
voor één legenda. Met **Legenda’s → Meer → Alle legenda’s bijwerken** werk je
ook de andere legenda’s in de tekening bij, inclusief die met losse DWG’s.

### Opslag en opschonen

**Beheer en hulp → Opslag → Overzicht** toont het ruimtegebruik en de laatste
verwerkingstijden.

| Regel | Wat zie je? |
| --- | --- |
| Tekening | Alle opgeslagen legendagegevens. Getekende objecten en blokken vallen buiten deze meting. |
| Lokaal | De ruimte voor eerdere bronanalyses op deze computer. |
| Legenda | Aantal regels, geschatte opslag en tijd voor de analyse en het tekenen in deze sessie. |
| Bron | Aantal verwijzingen en unieke vermeldingen. Bij losse DWG’s ook de leestijd en het pad. |

Tel de schattingen niet bij elkaar op. Verwijzen zes legenda’s naar dezelfde
put, dan hoeft de tekening de gegevens van die put maar één keer op te slaan.

**Werkbestand kleiner maken**

1. Bewaar een kopie. Versie 1.44.0 en ouder kunnen de nieuwe opslagvorm niet lezen.
2. Kies **Opslag → Opschonen**. De plug-in comprimeert de gegevens en verwijdert
   ongebruikte legenda- en voorbeeldblokken. Je ziet het verschil op de opdrachtregel.
3. Sla de tekening met `SAVEAS` onder een nieuwe naam op. AutoCAD schrijft dan
   de hele DWG opnieuw. Bij gewoon opslaan kan vrijgekomen ruimte achterblijven.

**Eerder gelezen bronnen**

Bij **Hergebruikt** had de plug-in de bron al gelezen. Bij **Lokaal hergebruikt**
kwam de analyse van je computer, bijvoorbeeld na het opnieuw openen van de DWG.
De plug-in controleert eerst het bestand en de instellingen voor de laagselectie.

Deze analyses staan versleuteld voor je Windows-account in
`%LOCALAPPDATA%\NlcsLegenda\Bronnen` en nemen samen maximaal 128 MiB in.
**Opslag → Cachelegen** wist de lokale analyses van al je projecten. De
tekeningen blijven staan. Kies daarna **Bijwerken** om een analyse opnieuw te doen.

### Publiceren als DWG

Gebruik een aparte publicatie als xref in de kaderbestanden. Bewaar het
werkbestand voor de volgende wijziging. Alleen daar staan de bronkoppelingen
en instellingen.

1. Werk de legenda’s bij en sla het werkbestand op. Publiceren neemt de
   legenda’s over zoals ze nu getekend zijn.
2. Kies **Uitvoer → Publiceren**. Vanuit modelruimte publiceer je alle legenda’s
   in modelruimte. Op een layout kies je **Model** voor legenda’s die je door
   een viewport ziet, of **Layout** voor legenda’s die op dit blad zelf staan.
3. Kies een aparte naam, bijvoorbeeld `Legenda-publicatie.dwg`. De legenda’s
   komen in de modelruimte van die DWG te staan.
4. Koppel de publicatie als xref aan je kaderbestanden en controleer de schaal
   en positie. Publiceer voortaan onder dezelfde naam en herlaad de xref.

Alleen zichtbare legendaobjecten op plottende lagen gaan mee. Losse teksten en
arceringen die over de legenda heen liggen, blijven in het werkbestand. Neem
zo’n aanvulling eerst op via [Regel overnemen](#een-getekende-regel-overnemen).
Vervang gekoppelde afbeeldingen, onderleggers of puntenwolken in een voorbeeld
door losse geometrie voordat je publiceert.

### Xrefs

Kies **Bronnen → Xrefs** of open **Lokale instellingen → Bronnen en inhoud → Xrefs…**.
Zoek op een deel van de naam. **Resultaten aan** en **Resultaten uit** werken
op de gevonden xrefs. Maak het zoekveld leeg om de hele lijst te zien.

In het voorbeeld hieronder staat *3 van 4 aan, waarvan 2 automatisch*.
Eén xref heb je dus zelf aangevinkt. Wil je alleen die xref gebruiken?
Wis de zoekopdracht en klik op **Alleen eigen keuzes**. De twee automatische
vinkjes verdwijnen.

Zodra je zelf een selectie maakt, staan nieuwe xrefs standaard uit. Vink
**Nieuwe xrefs automatisch meenemen** aan als een later gekoppelde ondergrond
meteen moet meetellen. De huidige vinkjes blijven dan staan.

![Xrefs kiezen voor de huidige legenda](xrefs.png)

Zet je een bovenliggende xref uit, dan vallen de geneste xrefs ook weg.
Met **Xrefs meenemen** wijzig je alle xrefs tegelijk en vervang je eerdere
uitzonderingen.

Herlaad een gewijzigde xref voordat je de legenda bijwerkt. Verschillen de
geladen versie en de versie op schijf, dan krijg je een melding en blijft de
vorige legenda staan. Voorbeelden uit alleen-lezen xrefs komen op lokale
legendalagen. De bronbestanden blijven ongewijzigd.

### Kaartvensters kiezen

Wil je alleen de objecten binnen de kaarten op je blad opnemen?

1. Kies **Bronnen → Kaartvensters → Lijst** of ga naar **Bronnen en inhoud →
   Kaartvensters kiezen…** in de lokale instellingen.
2. Zoek op bladnaam. Controleer de schaal, het formaat en de getoonde positie.
3. Vink de gewenste kaarten aan en bevestig de keuze. Je kunt verschillende
   layouts combineren. Een zoekfilter laat eerdere vinkjes staan.

Met **Toevoegen** wijs je vensters op het huidige blad aan. **HeleTekening**
wist de beperking tot kaartvensters. De keuze blijft in deze DWG bewaard.

Gebruik orthogonale aanzichten. Uitgezette vensters en perspectiefvensters
zijn ongeschikt. Gekoppelde legendavensters staan al buiten de lijst. Een
ontbrekend venster blijft herkenbaar totdat je de selectie herstelt.

Overlappen kaarten elkaar, dan telt een object met dezelfde weergave één
keer mee. Bij verschillende kaartschalen krijg je een melding. De schaal van
de legenda blijft gelijk.

![Kaartvensters op verschillende tekenbladen kiezen](kaartvensters.png)

### Kleuren en stijlen van de kaart volgen

| Waar heb je de kleur aangepast? | Hoe neem je die over? |
| --- | --- |
| In de ontwerptekening zelf | Lees de opgeslagen DWG uit of herlaad de xref. |
| Op een xref-laag in het kaderbestand | Werk met de xref in het kaderbestand. Gebruik de algemene laagweergave. |
| Alleen in een viewport op de layout | Kies dat kaartvenster en laat **Laagweergave uit de gekozen kaartvensters** aanstaan. |

Zonder kaartvensters gelden de algemene laaginstellingen van het kaderbestand.
Na het kiezen van vensters volgt de legenda standaard hun kleur, lijntype,
lijndikte en transparantie. Dat geldt ook voor zichtbare delen van symbolen.

Zet de optie uit om de algemene weergave te gebruiken. De kaartbegrenzing
en bevroren lagen blijven bepalen welke objecten meetellen. Controleer bij
een afwijkend voorbeeld ook of het [vaststaat](#een-bronobject-als-voorbeeld-gebruiken).

### Nagaan waarom iets ontbreekt

Kies **Bronnen → Object controleren** en klik op een bronobject in de
tekening. De melding geeft aan waarom het object wel of niet meetelt.
Controleer bijvoorbeeld de xref, status, hoofdgroep, objectsoort of een
eerdere uitsluiting. Je kunt ook `NLCSLEGENDAWAAROM` typen.

### Broncontrole

Kies **Bronnen → Broncontrole** voor een lijst met wijzigingen en meldingen
bij de gekozen legenda. Zoek op omschrijving, bronlaag, objectsoort of reden.
Dit werkt ook voor losse DWG’s waarvan je de objecten hier niet kunt aanklikken.

- **Niet opgenomen** kan wijzen op een uitgeschakelde objectsoort, een
  niet-plottende laag of een object buiten het kaartvenster.
- **Niet gekoppeld** betekent dat de plug-in voor deze objecten geen regel
  heeft gevonden. Controleer de laag en kies zo nodig [Eigen lagen](#eigen-regels-en-eigen-lagen).
- Wijkt een voorbeeld af van de kaart, controleer dan de [laagweergave](#kleuren-en-stijlen-van-de-kaart-volgen).

De controle verandert de tekening niet. Sluit de lijst en kies **Bijwerken**
om wijzigingen door te voeren.

## De inhoud samenstellen

### Regels kiezen en zoeken

Open **Samenstellen**. Onder **Tekening** staan de gevonden regels. Onder
**Eigen regels** staan je aanvullingen. Vink aan wat er in deze legenda hoort.

| Zoekopdracht | Resultaat |
| --- | --- |
| `asfalt` | Asfalt ergens in de omschrijving of laagnaam, ook in de xref-naam. |
| `fiets asfalt` | Beide woorden in willekeurige volgorde. |
| `*asfalt*fiets*` | Asfalt vóór fiets. |

Met **Resultaten opnemen** en **Resultaten uitsluiten** pas je alle zichtbare
zoekresultaten tegelijk aan. Kleurvarianten kun je afzonderlijk kiezen.

![Samenstellen met een zoekfilter](samenstellen.png)

Onder **Bronnen en inhoud → Elementsoorten** zet je lijnen, vlakcontouren,
arceringen, vlakvullingen en symbolen afzonderlijk aan of uit. Standaard staan
alle vijf aan.

### Objecten aanklikken om regels uit te sluiten

1. Kies **Regels → Uitvinken** of **Samenstellen → In tekening uitsluiten…**.
2. Klik de ongewenste objecten aan. Dit werkt ook binnen xrefs.
3. Druk op Enter om alle keuzes tegelijk toe te passen. Met Esc annuleer je de hele selectie.

Je sluit de volledige legendaregel uit. De aangeklikte objecten blijven in de
tekening staan. Vink de regel in **Samenstellen** weer aan om hem terug te zetten.

### Overzicht en eigen volgorde

In **Overzicht** zie je de omschrijvingen, hoeveelheden, bronlagen en
beschikbare KLIC-gegevens. Klik op **Vernieuwen** om de bron opnieuw te
lezen. De getekende legenda verandert pas bij **Toepassen** of **Opslaan**.

1. Maak het zoekveld leeg en zet **Volgorde** op **Handmatig**.
2. Selecteer een regel en verplaats die met de knoppen of met Alt+↑ en Alt+↓.
3. Kies **Toepassen** of **Opslaan**.

Tijdelijk uitgezette regels onthouden hun plaats. Nieuwe regels komen achteraan.

![Overzicht met regels, hoeveelheden en bronlagen](overzicht.png)

### Eigen regels en eigen lagen

**Wil je zelf een voorbeeld toevoegen?** Kies **Samenstellen → Laag toevoegen**.
Zoek op bron, laagnaam, blok of arceerpatroon. Je kunt meerdere voorbeelden op
dezelfde laag kiezen. Pas het type en de omschrijving aan. Zo’n eigen regel
heeft geen gemeten hoeveelheid.

Met `NLCSLEGENDATOEVOEGEN` kun je ook een object aanklikken, **Lijst** kiezen
of met **Typen** een laagnaam invoeren. Gebruik voor xref-lagen de lijst.

**Wil je objecten op een afwijkende laag laten meetellen?** Kies **Lokale
instellingen → Bronnen en inhoud → Eigen lagen**. Kies de laag en het type
en geef aan of je lengte, aantal of oppervlakte wilt meten. De regel verschijnt
zodra de plug-in passende objecten vindt.

Kies als bron de hoofdtekening, één xref of elke ingeschakelde bron. Met
**Laag kiezen** neem je bron, type en blok over. Je kunt ook een naam als
`ONDERGROND|laag` plakken. Zo blijven gelijknamige lagen van verschillende
bronnen uit elkaar.

### Een getekende regel overnemen

Neem een handmatig getekende regel over met **Regels → Regel overnemen**.
Dat werkt ook voor een hoogtevoorbeeld of controlesymbool.

1. Kies de legenda of gebruik **NieuweLegenda**.
2. Wijs de omschrijving aan.
3. Selecteer alleen de objecten van het voorbeeld en kies de status.

De plug-in bewaart een lokale kopie van het voorbeeld. Na het opbouwen van
de legenda vervangt de plug-in de oude tekst en het voorbeeld. De regel blijft
in dezelfde modelruimte of layout. Pas hem later aan via **Samenstellen**.

### Blanco regels

Kies **Bronnen en inhoud → Blanco regels** om ruimte te reserveren. Elke
regel begint met een leeg voorbeeldvak en de tekst `[blanco]`. Je kunt de
tekst en status aanpassen. Blanco regels blijven bij het bijwerken staan en
hebben geen bronhoeveelheid. Wil je later getekende geometrie behouden? Gebruik
[Regel overnemen](#een-getekende-regel-overnemen).

## Teksten en statussen

### Een omschrijving aanpassen

Kies **Elementtekst** en wijs het bronobject of de legendaregel aan. Je kunt
ook **Overzicht → Regel aanpassen** gebruiken. Bij oudere legenda’s moet je
soms eerst **Bijwerken** kiezen om de tekstkoppeling te herstellen.

| Bereik van een omschrijving of uitsluiting | Geldt voor |
| --- | --- |
| Deze variant | Alleen deze bronobjecten, ook na een kleur- of stijlwijziging. |
| Deze bronlaag en objectsoort | Ook toekomstige objecten van die soort op dezelfde bronlaag. |
| Dit bronsymbool op deze laag | Ook nieuwe exemplaren van het bronblok op die laag. |

De keuze voor één variant gaat vóór een keuze voor de hele laag. Uitsluitingen
gelden per status. Sluit je een bestaande kabel uit, dan blijft een nieuwe
kabel op die laag beschikbaar. Vink een regel in **Samenstellen** weer aan om
een uitzondering te maken. Filters voor xrefs en statussen blijven gelden.

![Regel aanpassen met een eigen omschrijving en toepassingsbereik](regel-aanpassen.png)

### Omschrijvingen bewerken

Met **Tekst en lagen → Omschrijvingen** wijzig je meerdere teksten in een tabel.
Dat geldt alleen voor de gekozen legenda. Gebruik **Globale standaard → Teksten →
Omschrijvingen** voor nieuwe legenda’s. Voor meerdere bladen kun je ook
[projectomschrijvingen delen](#projectomschrijvingen-delen).

Je eigen omschrijving heeft voorrang. Anders kijkt de plug-in naar het KLIC-attribuut
`OMSCHRIJVING`, een bruikbare laagbeschrijving, een herkende BGT-bloknaam en
de ingebouwde catalogus. Als die geen tekst opleveren, maakt de plug-in de
laagnaam leesbaar en laat technische labels als `NLCS-basis` weg.

### Een laag hernoemen

**Laagnaam** wijzigt de [NLCS-laagnaam](NLCS-conventies.md) in de tekening
zelf. Wil je alleen de tekst in de legenda aanpassen, kies dan **Elementtekst**.

1. Kies **Tekst en lagen → Laagnaam** en selecteer de lokale NLCS-laag.
2. Pas de onderdelen van de naam aan. Controleer hoeveel objecten op de laag staan.
3. Bestaat de nieuwe naam al? Bevestig het samenvoegen alleen als de objecten
   naar die bestaande laag mogen en de oude laag mag verdwijnen.

Xref-afhankelijke lagen kun je hier niet hernoemen. Met `U` draai je de laatste
bewerking terug.

### Statussen

Onder **Bronnen en inhoud** kies je welke statussen meetellen. Voor Nieuw,
Bestaand, Vervallen, Tijdelijk en Revisie kun je de kopteksten zelf aanpassen.

Met **Regels → Statussen** maak je eigen statussen. Wijs voor automatische
regels de bronobjecten aan. Kies handmatige regels uit de lijst. De toegewezen
regels verschijnen onder de eigen status, ook als de oorspronkelijke status uitstaat.

Laat **Gelijke statussen samenvoegen** uit als nieuwe en bestaande onderdelen
afzonderlijk moeten blijven.

## Regels samenvoegen

### Wat betekent een vinkje?

Vink onder **Lokale instellingen → Samenvoegen** aan welke verschillen je wilt
negeren. Met een vinkje bij **Diameters** kunnen leidingen van 200 en 300
één regel vormen als de andere eigenschappen overeenkomen.

Laat **Soorten** uit als gas en water elk een eigen regel moeten
houden. Verschillende kleuren, disciplines, hoofdgroepen en voorbeeldtypen
blijven bij automatisch samenvoegen apart.

| Verschil | KLIC, standaard | Overige lagen, standaard |
| --- | --- | --- |
| Soort | Uit | Uit |
| Spanning of druk, uitvoering en volgnummer | Aan | Uit |
| Diameter en materiaal | Aan | Uit |
| Netbeheerder | Aan | Niet van toepassing |

Elke legenda bewaart haar eigen keuzes. Een rioollaag uit hoofdgroep RI valt
onder KLIC als het object KLIC-gegevens bevat of als de bronnaam KLIC bevat.

![Samenvoegkeuzes voor KLIC en overige lagen](samenvoegen.png)

### Keuzes per voorbeeldtype

Kies bij **Voorbeeldtype** de standaard voor alle typen of kies bijvoorbeeld
**Lijnen**. Zo kun je diameters bij lijnen samenvoegen en bij symbolen apart
houden. Met **KLIC: standaardkeuzes** of **Overige lagen: standaardkeuzes**
volgt het gekozen type weer de standaard van die groep.

Met **Samenvoegen → Detailniveau** stel je in één keer de lijnen en
vlakcontouren in voor KLIC en de overige lagen.

- **Compacte lijnregels** combineert diameter, materiaal en volgnummer en zet
  **Samengevoegde waarden tonen** uit.
- **Gedetailleerde lijnregels** houdt de drie eigenschappen apart en zet het
  tonen van waarden weer aan.

Beide houden soorten en statussen apart. De keuze om waarden te tonen geldt
voor alle typen, ook als je alleen de lijnregels hebt aangepast.

De opties voor het uiterlijk gelden voor KLIC én overige lagen en staan
standaard uit.

| Instelling | Wat mag verschillen? | Wat blijft apart? |
| --- | --- | --- |
| Lijnschaal | Herhalingsafstand van hetzelfde lijnpatroon | Kleur, lijndikte, lijnbreedte |
| Arceerschaal of -hoek | Schaal of hoek van hetzelfde patroon, lijnafstand van een gebruikersarcering | Patroon, kleur, achtergrondkleur, transparantie |
| Grootte | Gelijkmatig vergrote of verkleinde symboolvorm | Andere vorm, spiegeling, vervorming |
| Draairichting | Rotatie in het tekeningvlak | Andere vorm, spiegeling |
| Attribuuttekst | Wisselende blokattributen zoals nummers | Symboolvorm en overige weergaveverschillen |

### Diameters, materialen en netbeheerders

De plug-in leest diameters en materialen uit de laagnaam en de KLIC-gegevens.
Geef onder **Samenvoegen** aan welke verschillen je wilt negeren.

- **Diameter** herkent onder meer `VRIJVERVAL_200`, `DN200`, `DN_200`,
  `Ø200` en maten in mm, cm of m. Een los getal telt alleen bij bekende
  leidingsoorten mee. De 2 in `DATA2` is dus geen diameter.
- **Materiaal** herkent onder meer PVC, PE, beton en staal. Hield je materialen
  in een eerdere versie apart? Je vindt die keuze nu onder **Samenvoegen**.
- **Netbeheerder** komt uit KLIC-gegevens. Daarmee herkent de plug-in ook
  een beheerder achter in een laagnaam, ondanks afwijkende punten of spaties.
  Alleen een volgnummer of laagnaam is onvoldoende.

### De samengevoegde waarden in de tekst

Met **Samengevoegde waarden tonen** bepaal je hoe de regel op het blad staat.

| Afzonderlijke regels | Aan, standaard | Uit |
| --- | --- | --- |
| Leiding 200 en Leiding 300 | Leiding (200, 300) | Leiding |
| Leiding Dorp en Leiding Stad | Leiding (Dorp, Stad) | Leiding |

Ook materiaal, lijnschalen en arceerverschillen kunnen erbij staan, bijvoorbeeld
**Leiding (lijnschaal 1 / 2)**. Bronobjecten, hoeveelheden en detailgegevens
blijven in beide gevallen beschikbaar.

### Zelf regels samenvoegen

Wil je twee verschillende boomsymbolen als één regel tonen?

1. Selecteer in **Overzicht** meerdere regels met Ctrl of Shift.
2. Kies **Samenvoegen…**.
3. Kies het **hoofdobject** voor de kleur, lijn of het symbool.
4. Controleer de omschrijving en pas de wijziging toe.

Het voorstel bevat het gemeenschappelijke deel van de omschrijvingen. Als dat
ontbreekt, blijft de titel van het hoofdobject staan. Je kunt verschillende
kleuren combineren. De plug-in telt hoeveelheden met dezelfde eenheid op.
Blanco regels en regels met verschillende eenheden kun je niet samenvoegen.

Gebruik **Samenvoeging opheffen** voordat je een andere groep maakt. Verdwijnt
het hoofdobject, dan verschijnen de overige regels weer afzonderlijk. Eigen
en blanco regels vallen buiten automatisch samenvoegen.

### Bomen, putten en statussen

De kolom **Variant** in **Overzicht** laat zien waarom symbolen apart staan.
Kijk naar het bronblok, de grootte, de draairichting en het uiterlijk.

- **Bomen** krijgen bij `SGR-BOOM_2E GROOTTE` de tekst *Boom 2e grootte*.
  Een volgnummer als `_01` is geen grootteklasse.
- **Putten zonder afzonderlijke putnummers** staat standaard aan bij **Bronnen
  en inhoud → Regels**. Nummers uit `PUTNUMMER`, `PUTNR` en `PUT_ID`
  verdwijnen uit het voorbeeld en leveren geen aparte regels op. Puttypen en
  statussen blijven behouden. Is het nummer als geometrie getekend, gebruik
  dan een eigen voorbeeld zonder nummer.
- **Perceelnummers** met het blok `SKG-PERCEELNUMMER-SO` krijgen het voorbeeld
  *nr.*. Het perceelnummer en de sectie leveren geen aparte regels op.
  Een afwijkende kleur of tekststijl blijft herkenbaar.
- **Gelijke statussen samenvoegen** staat standaard uit. Zet je dit aan, dan
  kunnen gelijke regels voor bestaande en nieuwe kabels één regel worden.
  Alle oorspronkelijke voorbeelden moeten daarvoor hetzelfde uiterlijk hebben.

## Schaal en opmaak

### Papiermaten en modelruimte

Vul onder **Lokale instellingen → Legenda** dezelfde schaal in als in het
legendavenster. Een gekoppeld venster volgt schaalwijzigingen automatisch.

De papiermaten volgen de TAUW-template. Bij 1:500 is een tekst van 2,5 mm
op papier 1,25 m hoog in modelruimte. Omschrijvingen en statuskoppen zijn
standaard 2,5 mm hoog, de titel 5 mm. Onder **Maten** pas je de papiermaten
aan. Zie [Maatvoering](template-maatvoering.md) voor de overige afmetingen.

De legenda gebruikt MText met de stijl `NLCS-ISO`. Ontbreekt `NLCS-ISO.ttf`,
vraag dan je organisatie naar het lettertype of kies een beschikbare tekststijl.

| Wat wil je herstellen? | Kies |
| --- | --- |
| Alleen de opmaak | **Lokale instellingen → Legenda → Templateopmaak herstellen**. Extra hoeveelheden en de totaalregel gaan uit. Eigen teksten, schaal, volgorde en bronnen blijven staan. |
| Ook de samenstelling en lokale instellingen | [Resetten](#opnieuw-beginnen-met-resetten). Hiermee vervallen ook je eigen keuzes. |

### Symbolen en voorbeeldvakken

Een gedraaid symbool op de situatietekening staat in de legenda zoals het in
de blokdefinitie is getekend. Dat geldt ook binnen gedraaide xrefs. Grootte
en spiegeling blijven behouden, ook bij verschillende schalen voor X en Y.

Doorsnedesymbolen houden hun stand uit de bron. De plug-in herkent laagcode
`SD` en de blokopties `D`, `SOD`, `DMM` en `SODMM`. Ook gekantelde 3D-symbolen,
Civil 3D-profielvoorbeelden en vastgezette of overgenomen voorbeelden houden
hun eigen stand.

**Verschillende draairichtingen samenvoegen** bepaalt of gedraaide objecten
één regel vormen. Het vinkje verandert de stand van het voorbeeld niet.

Standaard behouden symbolen hun modelmaat. Bij een NLCS-schaalvariant rekent
de plug-in het symbool om naar de legendaschaal. Grote symbolen krijgen meer
ruimte. Kies **Opmaak → Symbolen → Passend maken in het voorbeeldvak** om
symbolen evenredig te verkleinen of vergroten. Een zelf gekozen templatevoorbeeld
houdt zijn eigen opmaak.

Gelijkvormige blokken kun je samenvoegen, ook als de bloknamen verschillen.
Is alleen de buitencontour groter, gebruik dan [handmatig samenvoegen](#zelf-regels-samenvoegen).

De hulpkaders zie je alleen in modelruimte. Een buitenkader staat standaard uit.
Met **Lichte voorbeelden omranden bij plotten** krijgen bijna witte voorbeelden
een dunne plotbare rand op een eigen laag.

### Kolommen en beschikbare ruimte

De maximale hoogte onder **Opmaak → Kolommen** geldt voor de hele legenda.
Ook koppen, lange teksten, grote symbolen, opmerkingen, schaalbalk en kader
tellen mee. Past één regel al niet, verhoog dan de limiet of vul `0` in.
Het maximumaantal regels per kolom blijft gelden.

**Kolommen balanceren** verdeelt de regels op basis van hun hoogte. Kies
**Statusgroep bijeenhouden als die in één kolom past** om zo nodig een
nieuwe kolom te beginnen. Bij grotere groepen herhaalt de kop zich. Een kop
blijft bij de eerste regel.

**Binnen het bestaande legendavenster blijven** staat standaard aan. De plug-in
behoudt positie, afmetingen, plotschaal en teksthoogte. Past de inhoud niet
leesbaar in het gekoppelde venster, dan blijft de vorige legenda staan.
Maak meer ruimte op het blad of [pas de inhoud aan](#de-inhoud-samenstellen).

### Opmerkingen en schaalbalk

Open **Teksten → Opmerkingen** en kies de tekeningnotities, de KLIC-waarschuwing,
beide of eigen tekst. Kies **Tekst overnemen** en pas de tekst aan je project aan.
De standaardteksten komen uit de TAUW-template.

De kop *Opmerkingen* volgt de kleur van laag `X-XX-AL-LEGENDA-T50`, standaard
ACI 130. Een andere laagkleur in de Layer Manager blijft bij bijwerken behouden.

Onder **Schaalbalk** kies je het aantal segmenten, de meters per segment
(`0` voor automatisch) en de hoogte in mm. De standaardbalk is 40 mm breed
op papier en heeft vier segmenten van 10 mm met afwisselende halve vullingen.

## Voorbeelden kiezen en koppelen

### Een bronobject als voorbeeld gebruiken

Met **Gekoppeld voorbeeld** wijs je een bronobject aan, ook binnen een xref.
Je maakt daarmee een nieuwe eigen regel of koppelt een bestaande eigen regel.
Geef de gewenste omschrijving en kies hoe het voorbeeld moet worden bijgewerkt.

| Keuze | Wat gebeurt er bij Bijwerken? |
| --- | --- |
| **Bron volgen** | Het voorbeeld wordt opnieuw uit de bron opgebouwd, met de actuele kleur, het lijntype, de lijndikte en transparantie. |
| **Voorbeeld vastzetten** | De huidige weergave blijft staan. Overzicht meldt verschillen met de gekoppelde bron, maar past het voorbeeld niet aan. |

Met **Laagweergave** kies je welke laaginstellingen het voorbeeld gebruikt.
Standaard is dat de algemene laagweergave van het kaderbestand. Je kunt een
kaartvenster kiezen om zijn laagafwijkingen te gebruiken. Die keuze geldt voor
het voorbeeld en verandert niet het brongebied van de hele legenda.

![Een bronvoorbeeld koppelen en een eigen omschrijving invullen](gekoppeld-voorbeeld.png)

Je kunt deze keuzes later wijzigen via **Overzicht → Regel aanpassen…**.
Bij een eigen regel zonder koppeling blijft het eigen voorbeeld staan.
Koppel de bron eenmalig als je wilt dat het voorbeeld die bron volgt.

### Voorbeelden uit Civil 3D-profielen

Bij een profielonderdeel kies je het profielvenster en de zichtbare stijlcomponent,
zoals een maaiveldlijn, rioolhartlijn, wand, put of putarcering. Een afwijkende
stijl in het profielvenster gaat vóór de basisstijl.

De plug-in tekent lijnen en wanden schematisch in de stijl van het profiel.
De vorm van een put komt uit het profielonderdeel. De plug-in bepaalt het
riooltype nooit alleen op basis van de kleur. Neem een eigen markering, zoals
een rode overlap bij een rioolkruising, als afzonderlijk bronobject op.
De koppeling bewaart het gekozen onderdeel.

### Voorbeelden uit een bibliotheek

Kies in **Overzicht** een regel en open **Voorbeeld…**. Via **Bibliotheek…** kies
je de bijbehorende voorbeeldenbibliotheek in DWG-formaat.

- **Uit tekening** gebruikt de brongeometrie.
- **Automatisch** kiest een passend voorbeeld als er één duidelijke keuze is
  en de bronkleuren behouden blijven. Bij symbolen uit de tekening blijft de
  oorspronkelijke vorm behouden.
- Een zelf gekozen bibliotheekvoorbeeld gebruikt zijn eigen weergave.
- **Als nieuwe regel** voegt het voorbeeld toe als eigen regel zonder bronhoeveelheid.

Samengestelde voorbeelden bewaren hun lijnen, arceringen, symbolen en codes
met de onderlinge afstanden en schaal. Gebruikte voorbeelden worden in de DWG
bewaard en zijn na heropenen ook zonder de bibliotheek beschikbaar. Voor een
nieuw voorbeeld heb je het bibliotheekbestand wel nodig.

Is de bibliotheek gewijzigd? Met **Toepassen** of **Bijwerken** neem je de
nieuwe versie van het gekozen voorbeeld over. Andere legenda’s veranderen
pas als je die zelf bijwerkt. Blokken en stijlen van het voorbeeld blijven
gescheiden van gelijknamige onderdelen in de tekening.

Bedrijfseigen bibliotheken zitten niet in het openbare installatiepakket.
Neem de bibliotheek mee naar een andere computer en kies daar het nieuwe pad.
Je kunt alleen een DWG met een voorbeeldencatalogus als bibliotheek gebruiken.

## Bijwerken en keuzes bewaren

### Een gewijzigde tekening verwerken

Kies **Bijwerken** om de legenda opnieuw op dezelfde plaats te tekenen. Je
instellingen, uitsluitingen, eigen teksten en handmatige volgorde blijven
voor bestaande bronobjecten bewaard, ook na een kleur- of stijlwijziging.
Heb je zelf objecten geselecteerd? Dan blijft die selectie gelden.

Je ziet vooraf welke regels erbij komen, verdwijnen, splitsen of samengaan.
Ook gewijzigde voorbeelden en meldingen over de bron staan in dit overzicht.
Met **Annuleren** laat je de legenda zoals die is. Deze controle verschijnt
ook bij **Legenda’s → Meer → Alle legenda’s bijwerken**.

Kies linksboven wat je wilt bekijken, bijvoorbeeld **Bronkeuze nodig** of
**Voorstel**. Zoek daarnaast op een laagnaam of een deel van de omschrijving.
Het filter geldt alleen voor de lijst. Met **Bijwerken** verwerk je ook de
wijzigingen die buiten het filter vallen.

Staat er *Geen wijzigingen gevonden*? Kies **Annuleren** om terug te gaan
of **Bijwerken** om de legenda toch opnieuw te tekenen.

![Wijzigingen bekijken voordat de legenda wordt bijgewerkt](bijwerken.png)

Normaal komen nieuwe bronregels die aan je filters voldoen vanzelf in de
legenda. Bij een vaste samenstelling krijg je ze eerst als voorstel te zien.
Ook een lege legenda kun je later weer aanvullen.

### Goedgekeurde samenstelling vastzetten

Is de legenda op het blad goedgekeurd? Kies **Samenstelling vastzetten**
om de regels, koppen, omschrijvingen en volgorde te bewaren. Nieuwe regels
komen pas op het blad als je ze goedkeurt.

Open **Samenstelling vastzetten** om de voorstellen te bekijken. Zoek op
omschrijving, bronlaag of status en vink de gewenste regels aan. Je keuzes
blijven staan als je verder zoekt. Onderaan zie je hoeveel voorstellen je
in totaal hebt aangevinkt.

![Een vaste samenstelling met nieuwe voorstellen](vaste-samenstelling.png)

De samenstelling en het uiterlijk van een voorbeeld kun je apart vastzetten.
Controleer in **Overzicht** per regel welke keuze geldt.

- Met **Bron volgen** verandert het voorbeeld bij het bijwerken mee met de bron.
- Met **Voorbeeld vastzetten** blijft het uiterlijk van dat voorbeeld behouden.

Bewuste uitsluitingen en verborgen of niet-plottende lagen houden voorrang.
Wil je nieuwe regels weer automatisch laten toevoegen? Haal het vinkje bij
**Samenstelling vastzetten** weg en kies **Vrijgeven**.

### Ontbrekende bronnen of onduidelijke koppelingen

Bij een overgenomen, vastgezette legenda is soms alleen per regel bekend
welke objecten bij het voorbeeld horen. In **Legenda’s** staat dan
*gekoppelde regels*. De plug-in zoekt die objecten terug in de ingeschakelde
xrefs. Bij meerdere plaatsingen krijgt de oorspronkelijke plaatsing voorrang.

Staat er **Bronkeuze nodig** bij de naam van een xref? Controleer de melding.
Is onduidelijk welke plaatsing bij de legenda hoort, kies dan **Legenda’s →
Herkomst → Vervangen**. Wijs alle objecten en xrefs aan die moeten meetellen.
Deze selectie vervangt ook een eerder gekozen kaartgebied. Is de oorspronkelijke
plaatsing wel herkend, controleer dan de overige regels in **Overzicht**.

Ontbreekt een gekoppelde losse DWG, dan blijft de hele legenda staan. Herstel
het pad via **Bronbestanden → Vervangen**.

Ontbreekt een object of is een xref ontladen? Onder **Bronnen en inhoud →
Bijwerken** staat **Vorige regels bewaren als een bron ontbreekt of uitstaat**
standaard aan.

- Bij een automatische samenstelling staat **(bron ontbreekt of uitgeschakeld)**
  bij de regel.
- Bij een vaste samenstelling blijft de goedgekeurde tekst staan. Je vindt de
  melding in **Overzicht**.

Een bewaard voorbeeld zonder actuele bron krijgt geen nieuwe hoeveelheid.
Zet de optie uit als je deze regels niet wilt behouden. Bewuste uitsluitingen
en verborgen of niet-plottende bronlagen blijven voorgaan.

Staat **Bronkeuze nodig** bij een gesplitste of samengevoegde regel?
Het vorige voorbeeld blijft staan totdat duidelijk is welke bron erbij hoort.

1. Selecteer de regel in **Overzicht** en klik op **Bron koppelen…**.
2. Bij een splitsing zie je eerst de bronobjecten die bij de regel hoorden.
   Zet **Alleen eerdere bronobjecten** uit om ook andere regels met dezelfde
   status te zien. Je kunt zoeken op omschrijving, laag, symbool of status.
3. Kies een regel en vergelijk **Bron bekijken** met **Vorig voorbeeld**.
   Vink **Bestaand voorbeeld vastzetten** aan om het oude voorbeeld te
   behouden. Laat het vakje leeg als het voorbeeld de bron moet volgen.
4. Klik op **Koppelen** en sla de wijzigingen in **Overzicht** op.

Bij eigen regels en overgenomen legenda’s zonder objectselectie kun je met
**Andere bronnen zoeken** verder zoeken in de ingeschakelde bronnen.
Valt het object buiten je eigen selectie? Pas die dan eerst aan via
**Legenda’s → Herkomst → Vervangen**.

De keuze blijft in de DWG bewaard. Als de gekozen bron later ontbreekt,
neemt de legenda geen andere regel met hetzelfde uiterlijk over.
Keur bij een splitsing pas na het koppelen eventuele extra regels goed.

### Opnieuw beginnen met Resetten

Kies **Resetten** als je opnieuw wilt beginnen met de globale standaard.
Na bevestiging vervallen de lokale instellingen en de samenstelling, ook
als je die had vastgezet.

De legenda houdt haar naam en plaats. Ook de geselecteerde objecten,
kaartvensters en losse bronbestanden blijven gekoppeld. Controleer na het
resetten welke xrefs meetellen. Andere legenda’s veranderen niet.

Is alleen het ontwerp gewijzigd? Kies dan **Bijwerken**. Met
**Templateopmaak herstellen** zet je alleen de opmaak terug.

## De legenda op een tekenblad

### Een viewport rond de legenda

Laat de legenda in modelruimte staan en ga naar de gewenste layout. Kies
**Viewport** om een gekoppeld legendavenster te maken op de ingestelde schaal.
Je kunt het venster plaatsen, zelf een kader tekenen of met **Bestaand** een
bestaand legendavenster koppelen.

Standaard wijs je de **linkerbovenhoek** aan. Onder **Lokale instellingen →
Legenda → Viewport** kun je het **middelpunt** kiezen. Dat gekozen punt blijft
op zijn plaats als een automatisch kader groter wordt.

Het gekoppelde legendavenster blijft vergrendeld en volgt een schaalwijziging
van de legenda. Een handmatig getekend kader houdt zijn papierafmetingen.
De marge kan worden verkleind om de inhoud te laten passen. Een te klein
kader geeft een melding zonder de schaal te veranderen. Bij bijwerken geldt
ook de keuze **Binnen het bestaande legendavenster blijven**.

Zowel getekende als automatisch geplaatste kaders komen standaard op
**VIEWPORT-NOPLOT**. Plotten staat op deze laag uit. Je kunt de laagnaam en
plotinstelling aanpassen. De plotinstelling geldt voor alle objecten op die
laag. Andere viewports blijven op hun eigen laag staan.

### Verplaatsen tussen modelruimte en papierruimte

Met **Naar model of layout** verplaats je de beheerde legenda zelf.

1. Ga naar de modelruimte of layout waar de legenda moet komen.
2. Werk je nog binnen een kaartvenster, ga dan met `PSPACE` naar papierruimte.
3. Kies **Naar model of layout**, kies de legenda en wijs het nieuwe linkerbovenpunt aan.

Papiermaten, inhoud, volgorde en instellingen blijven behouden. Gaat de legenda
rechtstreeks naar papierruimte, dan wordt het gekoppelde legendavenster
verwijderd. De kaartvensters blijven staan. De legenda kan daarna normaal
worden bijgewerkt.

In papierruimte staat bij de legenda **Voorbeelden schematisch**. De schaal
voor kaart en schaalbalk blijft afzonderlijk bewaard.

## Meerdere legenda's en tekenbladen

### Legenda's beheren

Klik op **Legenda’s** op het lint. Zoek op naam, bron, schaal of samenstelling.
Je kunt zoekwoorden combineren. Typ bijvoorbeeld `500 vastgezet` om te zoeken
naar vastgezette legenda’s op schaal 1:500. Bij een legenda in papierruimte
staat **Papier** in de kolom **Schaal**.

![Legenda’s zoeken en beheren](legendas.png)

Dubbelklik op de naam of kies **Inzoomen** om de legenda te vinden in de
tekening. Voor de geselecteerde legenda kun je ook **Bijwerken**,
**Instellingen** of **Herkomst** kiezen. Onder **Meer** vind je onder andere
**Naam wijzigen**, **Dupliceren** en **Verwijderen**.

**Meer → Alle legenda’s bijwerken** geldt voor de hele tekening, ook als je
de lijst hebt gefilterd.

Bij andere opdrachten kun je de legenda in de tekening aanwijzen. Druk op
Enter als je liever in de lijst zoekt. Staat er maar één legenda in de
tekening, dan is die al gekozen.

Via **Legenda’s → Herkomst → Vervangen** kies je de objecten die bij de
legenda horen. Deze selectie vervangt ook een eerder gekozen kaartgebied.
Bij een bestaande objectselectie kun je **Toevoegen** en **Weghalen** gebruiken.
Wil je weer alle zichtbare objecten meenemen? Kies **Bronnen → Kaartvensters
→ HeleTekening**.

Wil je instellingen van een andere legenda gebruiken? Selecteer eerst de
legenda die je wilt aanpassen. Kies **Meer → Instellingen overnemen**, wijs
de andere legenda aan en bevestig je keuze. De eerste legenda wordt meteen
bijgewerkt en houdt haar eigen kaartvensters en losse bronbestanden.

Met **Meer → Als globale standaard gebruiken** bewaar je de instellingen van
de geselecteerde legenda voor nieuwe legenda’s.

Gewiste legenda’s verdwijnen uit de lijst. Met `UNDO` kun je ze terughalen.
Via **Legenda’s → Meer → Lege registraties opschonen** verwijder je de
achtergebleven registraties van gewiste legenda’s.
Een legenda met bewaarde regels, eigen inhoud of een gekoppeld venster blijft
staan. Wil je het werkbestand kleiner maken, kies dan
[**Opslag → Opschonen**](#opslag-en-opschonen).

### Bladen vergelijken

**Bladen vergelijken** leest legenda’s in andere gekozen DWG’s zonder die
bestanden te wijzigen. De vergelijking gebruikt bronlaag, objectsoort,
symboolsoort en status. Verschillende statussen blijven afzonderlijk.

Voor eigen regels of verschillend benoemde bronnen vul je een gedeelde
**Onderdeelnaam voor vergelijking tussen bladen** in. Dat kan via Regel
aanpassen of Gekoppeld voorbeeld. Gebruik op de betrokken bladen dezelfde naam.

De lijst toont afwijkende omschrijvingen en weergaven. Vink een bewuste
uitzondering aan en sla die op. De keuze blijft in de huidige DWG bewaard.
Verandert de betrokken tekst of weergave later, dan wordt de afwijking opnieuw
gemeld. Regels zonder bruikbare bronkoppeling of gedeelde onderdeelnaam worden
als niet vergeleken aangegeven.

### Profielen bewaren en delen

Met **Profielen** bewaar je een opzet voor later. Bij Opslaan en Laden kies je
**Legenda** voor de gekozen legenda of **Standaard** voor nieuwe legenda’s.
Standaard werkt ook zonder geplaatste legenda.

Exporteer een profiel naar een JSON-bestand om instellingen met een collega
te delen. De lijst met losse bronbestanden en de getekende voorbeelden gaan
niet mee met het profiel. Bewaar de DWG als je de voorbeelden en koppelingen
wilt hergebruiken.

### Projectomschrijvingen delen

Onder **Teksten** kies je een bestand met **Projectbestand kiezen…** of maak
je er een met **Projectbestand opslaan…**. Selecteer hetzelfde bestand bij
andere legenda’s om projectomschrijvingen te delen. Bronlagen en bloknamen
blijven gelijk.

Een eigen omschrijving per variant of in de lokale omschrijvingen gaat vóór
het projectbestand. Kies het bestand alleen in de globale standaard als het
ook voor nieuwe legenda’s moet gelden.

Het projectbestand moet bereikbaar blijven. Bij een ontbrekend of ongeldig
bestand wordt de oorzaak gemeld en blijft de vorige legenda staan. Neem het
bestand mee naar een andere computer en kies daar het nieuwe pad.
Het [voorbeeldbestand](../deploy/projectomschrijvingen.sample.json) bevat
omschrijvingen en optionele alternatieve namen voor beheerders.

**Leesbare beheerdernamen** verkort bekende namen in de zichtbare tekst.
De volledige bronnaam blijft in de gegevens beschikbaar. Met **Beheerdernamen
in de legenda tonen** zet je de toevoeging aan of uit, ook bij gekozen KLIC-tekstvelden.

## KLIC-gegevens bekijken

De plug-in leest beschikbare KLIC-gegevens uit de hoofdtekening en uit xrefs,
ook als die genest zijn. InfraCAD Map kan deze gegevens opslaan in ingebedde
tabellen, Property Sets of Object Data. Voor Object Data is Civil 3D/Map nodig.
In gewone AutoCAD kunnen aanvullende gegevens ontbreken.

Open **Overzicht → KLIC-details** of dubbelklik op een regel om de gelezen
waarden te bekijken. Je ziet per bron en tabel de gegevens, objectnummers
(handles), voorzorgsmaatregelen en eventuele bijlagen.

Kies **Overzicht → KLIC-instellingen** of **Samenvoegen → Extra KLIC-velden**.

| Onderdeel | Wat stel je in? |
| --- | --- |
| Overzicht en export | Welke velden als kolommen en in de lijstexport verschijnen. |
| Legenda-omschrijving | Welke eigenschappen achter de omschrijving in de legenda komen. |
| Afzonderlijke regels | Welke extra eigenschappen een eigen legendaregel opleveren. |

Het zoekfilter in Overzicht verandert alleen de lijst en de lijstexport.
Diameter en materiaal stel je centraal in onder **Samenvoegen**. Daarvoor hoef
je geen extra veld onder Afzonderlijke regels te kiezen.

Met **Gegevensbron** bepaal je welke opslagvorm voorrang krijgt. Ontbreekt een
veld daar, dan wordt een andere beschikbare bron gelezen. Een bestaande maar
lege waarde wordt niet vervangen door een waarde uit een andere bron.
Verschillende gevonden waarden blijven zichtbaar.

Een nulwaarde is geen gemeten diepte. Een standaarddiepte wordt apart benoemd.
De plug-in stelt niet vast waar kabels en leidingen werkelijk in het terrein
liggen. De eerste analyse van Object Data in xrefs kan langer duren doordat
de veldindeling uit een tijdelijke bronkopie wordt gelezen. Je hoeft de
bron-DWG daarvoor niet zelf te openen.

De tekst `TYPE \ LABEL \ OMSCHRIJVING` bij lege KLIC-attributen wordt standaard
weggelaten. Werkelijke objectgegevens blijven beschikbaar. Meer uitleg over
bronkeuze en gegevens staat bij [KLIC-gegevens](klic-bronnen.md).

## Hoeveelheden en export

**Overzicht** toont aantallen, lengtes en oppervlakken van de gekozen regels.
Bij **Hoeveelheden** stel je in wat op de legenda komt.

Staat er `? m²`, dan kan AutoCAD van een bronarcering geen betrouwbaar oppervlak
bepalen. Ook een totaal met een onbekend deel wordt als onbekend getoond.
Onder **Overzicht → Broncontrole** vind je de laag en het object. Herstel de
broncontour en werk de legenda bij.

| Functie | Uitvoer |
| --- | --- |
| **Exporteren** | De gekozen legenda als CSV en JSON naast de DWG. Zonder legenda wordt de hele tekening met de globale standaard gebruikt. |
| **Exporteer lijst** in Overzicht | Alleen de zichtbare regels naar een bestand dat je zelf kiest. |
| **Batch** | Eén uittrekstaat van de DWG’s direct in een gekozen map, met de globale standaard en een kolom Tekening. |

De CSV is opgeslagen als UTF-8. De kolommen zijn gescheiden door puntkomma’s.
In de meetkolommen is een punt het decimaalteken. De kolom **Hoeveelheid**
volgt de Nederlandse getalnotatie. Houd hier rekening mee bij het importeren
in een spreadsheet.

**Omschrijving** bevat de oorspronkelijke tekst. Achter de eventuele
KLIC-kolommen vind je nog twee kolommen.

- **Legenda-omschrijving** toont de tekst uit de legenda, inclusief de gekozen
  KLIC-eigenschappen en netbeheerders.
- **Bronlagen** vermeldt de oorspronkelijke laagnamen met xref-voorvoegsels.

JSON bevat dezelfde gegevens en een lijst `bronlagen`. Een onbekend oppervlak
blijft leeg in de numerieke CSV-kolom en is `null` in JSON. De bronmelding legt
uit waarom. Eigen regels hebben geen gemeten bronhoeveelheid.

### Een uittrekstaat van meerdere tekeningen

Kies **Uitvoer → Batch** en selecteer de map met DWG’s. De plug-in leest de
tekeningen in die map met de globale standaard. Submappen blijven buiten de
selectie. Je vindt de gecombineerde CSV en JSON in dezelfde map onder
`NLCS-uittrekstaat_` met datum en tijd. De kolom **Tekening** vermeldt de bron.

Controleer op de opdrachtregel welke tekeningen geen regels opleverden en
welke bestanden de plug-in niet kon lezen. De bronbestanden blijven ongewijzigd.

## Plug-in bijwerken

Met **Bijwerken** vernieuw je een legenda. Wil je de plug-in zelf bijwerken?
Kies **Beheer en hulp → Updates controleren**. Je ziet welke versie je
gebruikt, wat de nieuwste stabiele versie is en wat er is veranderd.

Je kiest zelf of je de update downloadt, uitstelt of overslaat. Hier kun je
ook **Bij opstarten controleren** uitzetten. Die voorkeur geldt voor jouw
Windows-gebruiker en staat los van de legenda-instellingen.

Na downloaden vraagt een apart venster om je werk op te slaan en alle CAD-sessies
te sluiten. Pas daarna kan de installatie doorgaan. Start Civil 3D vervolgens
opnieuw. Zie [Installeren en bijwerken](installatie.md#vanuit-de-plug-in) voor de stappen.

## Commando's

Klik op een commando voor uitleg. In AutoCAD kun je het commando typen en
tijdens de opdracht op F1 drukken.

| Commando | Functie |
| --- | --- |
| [`NLCSLEGENDA`](#eerste-legenda) | Een legenda maken van de tekening, een selectie of losse DWG’s. Je kunt ook blanco beginnen. |
| [`NLCSLEGENDAUPDATE`](#een-gewijzigde-tekening-verwerken) | De gekozen legenda bijwerken met behoud van keuzes. |
| [`NLCSLEGENDARESET`](#opnieuw-beginnen-met-resetten) | Na bevestiging opnieuw beginnen met de globale standaard. |
| [`NLCSLEGENDABEHEER`](#legendas-beheren) | Legenda’s beheren, dupliceren en hun bron of instellingen wijzigen. |
| [`NLCSLEGENDAINFO`](#overzicht-en-eigen-volgorde) | Overzicht openen, hoeveelheden bekijken en regels ordenen. |
| [`NLCSLEGENDASAMENSTELLEN`](#regels-kiezen-en-zoeken) | Regels kiezen en eigen regels toevoegen. |
| [`NLCSLEGENDAUITVINKEN`](#objecten-aanklikken-om-regels-uit-te-sluiten) | Bronobjecten aanklikken om hun legendaregel uit te sluiten. |
| [`NLCSLEGENDATOEVOEGEN`](#eigen-regels-en-eigen-lagen) | Een eigen regel toevoegen met een gekozen type, laag en omschrijving. |
| [`NLCSLEGENDAOVERNEMEN`](#een-getekende-regel-overnemen) | Een getekende tekst en voorbeeld als blijvende regel overnemen. |
| [`NLCSLEGENDAVASTZETTEN`](#goedgekeurde-samenstelling-vastzetten) | De samenstelling vastzetten en nieuwe voorstellen beoordelen. |
| [`NLCSLEGENDAVOORBEELDKOPPELEN`](#een-bronobject-als-voorbeeld-gebruiken) | Een bronobject of Civil 3D-profielonderdeel koppelen. |
| [`NLCSLEGENDAELEMENT`](#nagaan-waarom-iets-ontbreekt) | Voor één object bekijken waarom het wel of niet meetelt. |
| [`NLCSLEGENDAWAAROM`](#nagaan-waarom-iets-ontbreekt) | Hetzelfde als `NLCSLEGENDAELEMENT`. |
| [`NLCSLEGENDABRONCONTROLE`](#broncontrole) | Bronmeldingen en redenen voor ontbrekende regels bekijken. |
| [`NLCSLEGENDABRONBESTANDEN`](#losse-dwgs-als-bron) | Losse DWG’s kiezen of terugkeren naar de bronnen in deze tekening. |
| [`NLCSLEGENDAGEWIJZIGD`](#gewijzigde-bronbestanden) | Losse bronbestanden controleren en de betrokken legenda’s bijwerken. |
| [`NLCSLEGENDAOPSLAG`](#opslag-en-opschonen) | Ruimtegebruik en verwerkingstijden bekijken of ongebruikte voorbeelden opruimen. |
| [`NLCSLEGENDAPUBLICEREN`](#publiceren-als-dwg) | Een lichte DWG met de zichtbare legenda’s maken voor gebruik als xref. |
| [`NLCSLEGENDABRONVENSTER`](#kaartvensters-kiezen) | Kaartvensters als brongebied kiezen. |
| [`NLCSLEGENDAXREFS`](#xrefs) | Per xref kiezen of die meetelt. |
| [`NLCSLEGENDAOPTIES`](#instellingen) | Lokale instellingen van een bestaande legenda aanpassen. |
| [`NLCSLEGENDASTANDAARD`](#instellingen) | De standaard voor nieuwe legenda’s aanpassen. |
| [`NLCSLEGENDAOMSCHRIJVINGEN`](#omschrijvingen-bewerken) | Omschrijvingen in een tabel bewerken. |
| [`NLCSLEGENDATEKST`](#een-omschrijving-aanpassen) | De tekst van een aangeklikt element aanpassen. |
| [`NLCSLEGENDASTATUS`](#statussen) | Eigen statussen maken en regels toewijzen. |
| [`NLCSLEGENDALAAGNAAM`](#een-laag-hernoemen) | Een NLCS-laagnaam per onderdeel bewerken en de laag hernoemen. |
| [`NLCSLEGENDAVIEWPORT`](#een-viewport-rond-de-legenda) | Een legendavenster op de layout maken of koppelen. |
| [`NLCSLEGENDAVERPLAATSEN`](#verplaatsen-tussen-modelruimte-en-papierruimte) | Een legenda tussen modelruimte en papierruimte verplaatsen. |
| [`NLCSLEGENDAVERGELIJKEN`](#bladen-vergelijken) | Teksten en voorbeelden tussen tekenbladen vergelijken. |
| [`NLCSLEGENDAPRESET`](#profielen-bewaren-en-delen) | Instellingen als profiel bewaren, laden, exporteren of importeren. |
| [`NLCSLEGENDAEXPORT`](#hoeveelheden-en-export) | Een legenda naar CSV en JSON exporteren. |
| [`NLCSLEGENDABATCH`](#een-uittrekstaat-van-meerdere-tekeningen) | Een uittrekstaat maken van DWG’s in een map. |
| [`NLCSLEGENDACONFIG`](#instellingenbestanden) | De globale instellingenbestanden aanmaken en hun paden tonen. |
| [`NLCSLEGENDAUPDATES`](installatie.md#vanuit-de-plug-in) | Op een nieuwe plug-inversie controleren. |
| [`NLCSLEGENDAHELP`](#hulp-tijdens-het-werken) | De ingebouwde uitleg en geladen versie bekijken. |

## Aanvullende informatie

### Instellingenbestanden

De globale bestanden staan in `%APPDATA%\NlcsLegenda\settings.json` en
`omschrijvingen.json`. Kies **Beheer en hulp → Instellingenbestanden** om de
paden te zien en ontbrekende bestanden aan te maken. Pas de instellingen
bij voorkeur via de vensters aan. Voorbeelden vind je bij
[instellingen](../deploy/settings.sample.json) en
[omschrijvingen](../deploy/omschrijvingen.sample.json).

### Werken zonder venster

Voor automatische verwerking in AutoCAD Core Console gebruik je onder meer
`NLCSLEGENDAINFO`, `NLCSLEGENDAEXPORT` en `NLCSLEGENDAUPDATE`. Functies die een venster
nodig hebben, worden daar niet uitgevoerd. Kies bij meerdere legenda’s voor
UPDATE en EXPORT vooraf de omgevingsvariabele `NLCSLEGENDA_TARGET`. De waarde
is een legenda-id of unieke naam. Zonder die keuze wordt niet willekeurig
een legenda gebruikt.

Core Console heeft niet alle objectondersteuning van Civil 3D/Map. Controleer
KLIC-proxyobjecten en Object Data daarom in Civil 3D/Map zelf.
De [diagnostische commando’s](diagnostische-commandos.md) zijn bedoeld voor
testtekeningen, niet voor dagelijks ontwerpwerk.
