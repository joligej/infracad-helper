# Problemen oplossen

[Handleiding](handleiding.md) · [Installatie](installatie.md)

Controleer eerst of je de juiste legenda bewerkt. Kies **Lokale instellingen**
voor de huidige legenda en **Globale standaard** voor nieuwe legenda’s.

| Waar loop je tegenaan? | Controleer |
| --- | --- |
| Ik mis een knop of instelling | [Lint of commando](#lint-of-commando-ontbreekt) · [Instellingen zoeken](handleiding.md#instellingen) |
| De inhoud klopt niet | [Lege legenda](#er-zijn-geen-regels-maar-ik-wil-wel-instellingen-aanpassen) · [Ontbrekende regels](#een-regel-ontbreekt-of-hoort-er-niet-bij) · [Te veel regels](#er-staan-te-veel-regels-in-de-legenda) |
| De legenda wijkt af van de kaart | [Kleur en lijnpatroon](#de-kleur-of-het-lijnpatroon-wijkt-af-van-de-kaart) · [Opmaak](#de-opmaak-lijkt-anders-dan-de-voorbeelden) · [Ruimte op het blad](#de-legenda-past-niet-in-het-bestaande-venster) |
| Een bron of publicatie is onvolledig | [Bronkeuze nodig](handleiding.md#ontbrekende-bronnen-of-onduidelijke-koppelingen) · [Publicatie](#de-publicatie-mist-een-aanvulling) · [KLIC](#klic-gegevens-ontbreken) · [Broncontrole](handleiding.md#broncontrole) |
| Een legenda wordt overgeslagen of het bestand blijft groot | [Gewijzigde DWG’s](#gewijzigde-dwgs-slaat-mijn-legenda-over) · [Opschonen](#het-werkbestand-blijft-groot-na-opschonen) |

## De publicatie mist een aanvulling

Controleer in het werkbestand of de tekst of arcering bij de legenda hoort.
Losse objecten gaan niet mee. Neem een losse regel met tekst en voorbeeld
eerst op via **Regel overnemen**. Controleer ook of de laag aanstaat, ontdooid
is en mag worden geplot.

Ontbreekt de hele legenda? Controleer waar de legenda staat. Kies bij
**Publiceren** voor **Model** als je de legenda door een viewport ziet.
Kies **Layout** als de legenda in papierruimte op het huidige blad staat.

## Gewijzigde DWG’s slaat mijn legenda over

**Gewijzigde DWG’s** controleert alleen legenda’s met [losse DWG’s](handleiding.md#losse-dwgs-als-bron)
als bron. Sla de brontekening op. Kies **Bronbestanden** en controleer het
pad op de opdrachtregel. Is het bestand verplaatst? Kies **Vervangen** en
selecteer ook de andere bestanden die bij deze legenda horen.

Gebruik je de tekening als xref in het werkbestand? Herlaad de xref en kies
**Bijwerken**. Via **Legenda’s → Meer → Alle legenda’s bijwerken** werk je
alle legenda’s in de tekening bij.

## Het werkbestand blijft groot na opschonen

Bij **Opslag** zie je hoeveel ruimte de gegevens van de plug-in innemen.
Wil je weten hoeveel kleiner de hele DWG is geworden? Kies **Opslag → Opschonen**
en sla de tekening met `SAVEAS` onder een nieuwe naam op. Vergelijk beide
bestanden in de Verkenner.

Voor de kaderbestanden is [een publicatie](handleiding.md#publiceren-als-dwg)
vaak voldoende. Bewaar ook het bewerkbare bestand.

## Er zijn geen regels, maar ik wil wel instellingen aanpassen

Kies **Genereren → Plaatsen**. Dat kan ook als er geen bronobjecten zijn
gevonden. Kies daarna **Lokale instellingen → Bronnen en inhoud → Xrefs…**,
vink de gewenste xrefs aan en klik op **Toepassen** in de instellingen.

Heb je bij **Genereren** voor **Blanco** gekozen? Dan staat de samenstelling
vast. Keur bronregels goed via **Samenstelling vastzetten** of haal daar het
vinkje weg en kies **Vrijgeven** om de legenda automatisch te laten vullen.

## Een regel ontbreekt of hoort er niet bij

Kun je het bronobject in de tekening aanwijzen? Kies dan **Bronnen → Object controleren**
(`NLCSLEGENDAELEMENT`) en klik op het object.
De melding noemt onder meer status, hoofdgroep, elementsoort, zichtbaarheid,
xref-keuze en handmatige uitsluiting. Controleer dat je de juiste legenda bewerkt.

Kun je het object niet aanwijzen? Open **Bronnen → Broncontrole**. Zoek
op de laagnaam of het type object. Bij losse DWG’s kun je de gekoppelde
bronnen controleren via **Bronbestanden**.

Krijg je veel meer voorstellen dan verwacht? Kijk in **Bronnen → Xrefs**
hoeveel xrefs automatisch meetellen. Wis de zoekopdracht en klik op
**Alleen eigen keuzes** om de automatische vinkjes weg te halen. Dit kan
als er naast de automatische vinkjes ook eigen keuzes zijn.

Zet je een bovenliggende xref uit, dan telt de geneste inhoud ook niet meer
mee. Herlaad gewijzigde xrefs voordat je de legenda bijwerkt.

Met **Xrefs meenemen** in de lokale instellingen zet je alle xrefs tegelijk
aan of uit. Daarmee vervang je eerdere uitzonderingen.

Met **Overzicht → Vernieuwen** lees je de gekozen bron opnieuw. Zoeken in
dit venster filtert alleen de lijst en de lijstexport. In **Samenstellen**
bepaal je welke regels op het blad komen.

Bij een vaste samenstelling vind je nieuwe onderdelen als voorstel onder
**Samenstelling vastzetten**. Werk je met kaartvensters, dan telt alleen
de zichtbare inhoud van die vensters mee.

Staat er **Bronkeuze nodig**? Bij meerdere plaatsingen van dezelfde xref
controleer je **Legenda’s → Herkomst**. Bij een gesplitste of samengevoegde
regel kies je **Overzicht → Bron koppelen…**. Lees [hoe je de juiste bron
kiest](handleiding.md#ontbrekende-bronnen-of-onduidelijke-koppelingen).

## Er staan te veel regels in de legenda

Bekijk in **Overzicht** de bronlaag, status en kolom **Variant**. Controleer
daarna onder **Lokale instellingen → Samenvoegen** welk verschil de regels
gescheiden houdt. Een vinkje betekent dat dit verschil wordt genegeerd.

Wil je bijvoorbeeld riooldiameters combineren, vink dan **Diameters** aan
voor de juiste groep en het juiste voorbeeldtype. Laat **Soorten**
uit om verschillende leidingsoorten te behouden. Verschillen in kleur en
lijnpatroon blijven bij automatisch samenvoegen apart.

Gebruik **Samenstelling vastzetten** als alleen goedgekeurde regels op het blad
mogen staan. Nieuwe bronregels worden dan eerst als voorstel getoond.
Zie [Samenvoegen](handleiding.md#regels-samenvoegen) voor voorbeelden.

## De opmaak lijkt anders dan de voorbeelden

Controleer of je in meters tekent en of de legendaschaal klopt. Past een
groot symbool niet in het vakje? Schakel dan **Opmaak → Symbolen → Passend
maken in het voorbeeldvak** in.

Via **Lokale instellingen → Legenda → Templateopmaak herstellen** zet je de
opmaak terug. Eigen teksten, bronkeuzes en schaal blijven bewaard. Extra
hoeveelheden en de totaalregel gaan uit.

Een samengesteld voorbeeld vraagt soms om de volledige bibliotheekvariant.
Kies die via **Overzicht → Voorbeeld…**. Bij meerdere passende varianten maakt
de plug-in geen willekeurige keuze. Controleer ook of het gebruikte lettertype
beschikbaar is. Een vervangend lettertype kan de tekstbreedte veranderen.

Rechtstreekse wijzigingen aan de getekende legenda kunnen bij een volgende
update verdwijnen. Pas de legenda aan via de instellingen, **Elementtekst**,
**Samenstellen** of **Overzicht**.

## De legenda past niet in het bestaande venster

Bij **Binnen het bestaande legendavenster blijven** houdt de plug-in de
venstergrootte, plotschaal en teksthoogte vast. Past de inhoud niet leesbaar,
dan blijft de vorige legenda staan en volgt een melding.

Controleer lange omschrijvingen, grote symbolen, kolommen en de ruimte voor
opmerkingen en schaalbalk. Pas de inhoud of de beschikbare ruimte aan en werk
de legenda opnieuw bij. Wijzig je de schaal, controleer dan ook de afmetingen
op papier.

## De arcering kan niet worden overgenomen

Controleer of de xref in het vlak van de arcering in beide richtingen met
dezelfde factor is verschaald. Bij verschillende factoren kan de plug-in de
arcering niet met één patroonhoek en schaal tekenen. Het maken of bijwerken
stopt dan met een melding. Een afwijkende schaal loodrecht op het vlak mag wel.

## De kleur of het lijnpatroon wijkt af van de kaart

Lees je een losse DWG uit, controleer dan de laagkleur in die DWG. Een
aanpassing die je alleen in het kaderbestand hebt gedaan, zie je terug als
je met de xref in dat bestand werkt.

Gebruik je al een xref, controleer dan of de legenda de algemene laagweergave
of de weergave van de gekozen kaartvensters volgt. Die kunnen verschillen.

Bekijk daarna de regel in **Overzicht**. Een bewust vastgezet voorbeeld of
een zelf gekozen bibliotheekvoorbeeld kan een eigen weergave hebben. Kies
**Bron volgen** bij een gekoppeld voorbeeld als dat de actuele bron moet volgen.
Zie [Voorbeelden kiezen en koppelen](handleiding.md#voorbeelden-kiezen-en-koppelen).

## Een streeplijn wordt doorgetrokken na AUDIT

Vanaf 1.38.1 maakt de plug-in zelfstandige lijntypen voor xref-voorbeelden, inclusief
bijbehorende tekst- en shapedefinities. Dit geldt ook voor nieuwe kleur- en
stijlvarianten. Werk een bestaande legenda eenmaal bij om de voorbeelden opnieuw
uit de bereikbare bron op te bouwen. De bron-xrefs worden daarbij niet aangepast.
Een bewust bewaard voorbeeld zonder bereikbare bron behoudt zijn opgeslagen vorm.
Een eerder door AUDIT verwijderd patroon kan dan niet uit de bron worden hersteld.

## Er staat `? m²`

Van een arcering kan de plug-in het oppervlak niet betrouwbaar meten.
In **Overzicht** vind je onder **Broncontrole** de laag en het objectnummer
(de handle). Met **Alleen bronmeldingen** vind je deze regels sneller.
Herstel de broncontour en werk de legenda bij. Zolang een deel van het
oppervlak onbekend is, blijft ook het totaal onbekend.

## KLIC-gegevens ontbreken

Kijk bij **KLIC-details** welke gegevens daadwerkelijk aan het object zijn gekoppeld.
Een laagnaam zoals DATA2 bevat geen netbeheerder. Object Data vereist Civil 3D/Map en
werkt ook via xrefs. Controleer of de bron-DWG bereikbaar is. Bij een melding over een
gewijzigde bronversie moet de xref eerst opnieuw geladen worden.
Een aanwezige maar lege voorkeurswaarde wordt niet automatisch door een andere
bron vervangen. Zie [KLIC-gegevens](klic-bronnen.md).

## Lint of commando ontbreekt

1. Kijk onder het pijltje van een lintpaneel. Zo vind je **Object controleren**
   onder **Bronnen** en **Resetten** onder **Beheer en hulp**.
2. Ontbreekt het hele tabblad? Start CAD opnieuw en typ `NLCSLEGENDAHELP`.
3. Is het commando onbekend, controleer dan de gekozen ZIP-jaargang, dubbele
   installaties en eventuele laadmeldingen. Staat [`APPAUTOLOAD`](https://help.autodesk.com/view/ACD/2027/ENU/?guid=GUID-33E75B9A-93AC-4FBF-B941-0F99A6AC3617) op `0`?
   Laat de CAD-beheerder dan de instellingen voor automatisch laden controleren.
   Houd de [applicatiebeveiliging](installatie.md#uitgever-eenmalig-vertrouwen) intact.

## FILEDIA of een ErrorReports-map na afsluiten

Vraagt AutoCAD op de opdrachtregel om een bestandsnaam? Controleer
[`FILEDIA`](https://help.autodesk.com/view/ACD/2027/ENU/?guid=GUID-99736BD7-E60E-4F4A-83F7-436B6F9C67A1).
Met `1` gebruikt AutoCAD buiten scripts weer bestandsvensters. Een script of
ander CAD-proces kan deze waarde veranderen als het hetzelfde profiel gebruikt.
Noteer welke processen en scripts actief waren toen de waarde veranderde.

Een `cer.log` met alleen meldingen over het starten van Autodesk CER vertelt
je niet waardoor AutoCAD is afgesloten. Noteer bij een herhaling het tijdstip
en of je een foutvenster zag of alleen een nieuwe map. Bewaar de volledige
foutmelding en het bijbehorende rapport als die er zijn.

## Fout in het lagenvenster

De GDI+-melding in `LayerManager.MultiTreeView.OnDrawNode` trad in Civil 3D
2027 ook op toen NLCS Legenda niet geladen was. Bij andere meldingen kan de
oorzaak verschillen. De fout `NullReferenceException` in
`AecLayerManagerEx.standardFilter_Update` konden we nog niet reproduceren.

De plug-in schrijft deze laatste fout en GDI+-meldingen naar
`%LOCALAPPDATA%\NlcsLegenda\gdi.log`. De bestandsgrootte is begrensd en
per sessie worden maximaal acht meldingen bewaard. De oorspronkelijke fout
blijft zichtbaar. Noteer bij een herhaling het tijdstip en wat je vlak ervoor
in het lagenvenster deed.

## Een probleem melden

Gebruik het [bugformulier](https://github.com/joligej/infracad-helper/issues/new?template=bug_report.yml).
Vermeld de versie van de plug-in en de CAD-versie inclusief de laatste
geïnstalleerde update. Beschrijf wat je deed, wat er gebeurde en wat je
verwachtte. Vermeld zo nodig de xrefs, de schaal van de legenda en de
schermschaal van Windows.

Een kleine nagemaakte tekening zonder projectgegevens is vaak voldoende.
Gebruik de [diagnostische commando’s](diagnostische-commandos.md) alleen in
testtekeningen. Ze kunnen zelf objecten en xrefs aanmaken.
