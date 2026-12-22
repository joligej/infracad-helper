# Problemen oplossen

[Handleiding](handleiding.md) · [Installatie](installatie.md)

Controleer eerst of je de juiste legenda bewerkt. Kies **Lokale instellingen**
voor de huidige legenda en **Globale standaard** voor nieuwe legenda’s.

| Waar loop je tegenaan? | Controleer |
| --- | --- |
| Ik mis een knop of instelling | [Lint of commando](#lint-of-commando-ontbreekt) · [Instellingen zoeken](handleiding.md#instellingen) |
| De inhoud klopt niet | [Lege legenda](#er-zijn-geen-regels-maar-ik-wil-wel-instellingen-aanpassen) · [Ontbrekende regels](#een-regel-ontbreekt-of-hoort-er-niet-bij) · [Te veel regels](#er-staan-te-veel-regels-in-de-legenda) |
| De legenda wijkt af van de kaart | [Kleur en lijnpatroon](#de-kleur-of-het-lijnpatroon-wijkt-af-van-de-kaart) · [Opmaak](#de-opmaak-lijkt-anders-dan-de-voorbeelden) · [Ruimte op het blad](#de-legenda-past-niet-in-het-bestaande-venster) |
| Een bron of publicatie is onvolledig | [Publicatie](#de-publicatie-mist-een-aanvulling) · [KLIC](#klic-gegevens-ontbreken) · [Broncontrole](handleiding.md#broncontrole) |

## De publicatie mist een aanvulling

Controleer in het werkbestand of de tekst of arcering bij de legenda hoort.
Losse objecten gaan niet mee. Neem een losse regel met tekst en voorbeeld
eerst op via **Regel overnemen**. Controleer ook of de laag aanstaat, ontdooid
is en mag worden geplot.

Ontbreekt de hele legenda? Zie je die op het blad door een viewport, kies
dan bij **Publiceren** voor **Model**. Kies **Layout** als de legenda in
papierruimte op het huidige blad staat.

## Gewijzigde DWG’s slaat mijn legenda over

**Gewijzigde DWG’s** controleert legenda's die losse DWG's gebruiken. Sla de
brontekening op en controleer via **Bronbestanden** het pad op de opdrachtregel.
Is het bestand verplaatst, kies dan **Vervangen**. Selecteer ook de andere
bestanden die bij deze legenda horen.

Gebruik je de tekening als xref in het werkbestand? Herlaad de xref en kies
**Bijwerken**. Wil je alle legenda's opnieuw opbouwen, kies dan **Legenda's → Alles**.

## Het werkbestand blijft groot na opschonen

De getoonde grootte betreft alleen de gegevens van de plug-in. Kies
**Opslag → Opschonen** en sla de tekening met `SAVEAS` onder een nieuwe naam op.
Vergelijk beide DWG's in de Verkenner.
Voor de kaderbestanden is [een publicatie](handleiding.md#publiceren-als-dwg)
vaak voldoende. Bewaar ook het bewerkbare bestand.

## Er zijn geen regels, maar ik wil wel instellingen aanpassen

Plaats de lege legenda met **Genereren**. Dat kan ook als er geen brongegevens
zijn gevonden. Kies daarna xrefs via **Lokale instellingen → Bronnen en inhoud**
en klik op **Toepassen**.

Heb je bij Genereren bewust **Blanco** gekozen, dan staat de samenstelling vast.
Keur bronregels goed via **Samenstelling vastzetten** of zet het vastzetten uit
als je de legenda automatisch wilt laten vullen.

## Een regel ontbreekt of hoort er niet bij

Kun je het bronobject in de tekening aanwijzen? Kies dan **Bronnen → Object controleren**
(`NLCSLEGENDAELEMENT`) en klik op het object.
De melding noemt onder meer status, hoofdgroep, elementsoort, zichtbaarheid,
xref-keuze en handmatige uitsluiting. Controleer dat je de juiste legenda bewerkt.

Kun je het object niet aanwijzen? Open **Bronnen → Broncontrole**. Zoek
op de laagnaam of het type object. Bij losse DWG’s kun je de gekoppelde
bronnen controleren via **Bronbestanden**.

Met **Xrefs meenemen** zet je alles tegelijk aan of uit en vervang je eerdere
uitzonderingen. Open **Bronnen → Xrefs** voor afzonderlijke koppelingen. Een uitgeschakelde bovenliggende xref sluit ook
de geneste inhoud uit. Herlaad gewijzigde xrefs voordat je de legenda bijwerkt.

**Overzicht → Vernieuwen** leest de gekozen bron opnieuw. Het zoekfilter in dat
venster bepaalt alleen de lijst en de lijstexport. Het verandert de legenda niet.
**Samenstellen** bepaalt welke regels werkelijk worden opgenomen.

Bij een vaste samenstelling blijven nieuwe onderdelen eerst voorstellen.
Bekijk die via **Samenstelling vastzetten**. Bij gekozen kaartvensters telt
alleen de zichtbare inhoud van die kaarten mee.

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

Controleer de eenheid (meters), legendaschaal en eventuele schaalvariant van het
bronsymbool. Een groot bronsymbool wordt niet automatisch verkleind tot het vakje. Schakel daarvoor
**Opmaak → Symbolen → Passend maken in het voorbeeldvak** in.
**Lokale instellingen → Legenda → Templateopmaak herstellen** herstelt de vaste
templateopmaak. Eigen teksten, bronkeuzes en schaal blijven bewaard.
Extra hoeveelheden en de totaalregel worden daarbij uitgezet.

Een samengesteld voorbeeld vraagt soms om de volledige bibliotheekvariant.
Kies die via **Overzicht → Voorbeeld…**. Bij meerdere passende varianten maakt
de plug-in geen willekeurige keuze. Controleer ook of het gebruikte lettertype
beschikbaar is. Een vervangend lettertype kan de tekstbreedte veranderen.

Rechtstreekse wijzigingen aan de getekende legenda verdwijnen bij bijwerken.
Gebruik de instellingen, **Elementtekst**, **Samenstellen** en **Overzicht**.

## De legenda past niet in het bestaande venster

Bij **Binnen het bestaande legendavenster blijven** houdt de plug-in de
venstergrootte, plotschaal en teksthoogte vast. Past de inhoud niet leesbaar,
dan blijft de vorige legenda staan en volgt een melding.

Controleer lange omschrijvingen, grote symbolen, kolommen en de ruimte voor
opmerkingen en schaalbalk. Pas de inhoud of beschikbare ruimte aan en werk
de legenda opnieuw bij. Verander de schaal niet alleen om tekst passend te
maken zonder ook de papiermaten te controleren.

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

Een bronarcering heeft geen betrouwbaar meetbaar oppervlak. **Overzicht** toont
onder **Broncontrole** de laag en het objectnummer (de handle).
Met **Alleen bronmeldingen** beperk je de lijst tot regels die aandacht vragen.
Herstel de broncontour en werk de legenda bij. Een totaal met een onbekend deel
wordt ook als onbekend getoond, zodat een gedeeltelijk totaal niet volledig lijkt.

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
Met `1` gebruikt AutoCAD buiten scripts weer bestandsvensters. Een script of ander CAD-proces
kan dit in een gedeeld profiel veranderen. Noteer welke processen en scripts actief
waren wanneer de waarde omslaat. Alleen de aanwezigheid van de plug-in zegt
niet welk programma de waarde heeft gewijzigd.

Een `cer.log` met alleen informatieregels over de start van Autodesk CER bevat
geen crashoorzaak. Bewaar bij een herhaling het tijdstip, de volledige melding en
het bijbehorende rapport. Meld ook of er een foutvenster was of alleen een map
werd aangemaakt. Met alleen de mapnaam of dit log is de oorzaak niet vast te stellen.

## Fout in het lagenvenster

Een GDI+-melding in `LayerManager.MultiTreeView.OnDrawNode` is in Civil 3D 2027
ook gereproduceerd zonder dat NLCS Legenda was geladen. Deze melding kan dus
onafhankelijk van de plug-in ontstaan. Dat bewijst niet de oorzaak van iedere
GDI+-melding of afsluitfout.

De melding `NullReferenceException` in `AecLayerManagerEx.standardFilter_Update`
is nog niet gereproduceerd. De plug-in registreert deze specifieke Autodesk-melding en
GDI+-meldingen in `%LOCALAPPDATA%\NlcsLegenda\gdi.log`, met een begrensde
bestandsgrootte en maximaal acht meldingen per sessie. De oorspronkelijke fout
wordt niet onderdrukt. Vermeld bij een herhaling het tijdstip en welke handeling
in het lagenvenster eraan voorafging.

## Een probleem melden

Gebruik het [bugformulier](https://github.com/joligej/infracad-helper/issues/new?template=bug_report.yml).
Vermeld de versie van de plug-in, de exacte CAD-versie en update, de handeling, het verwachte resultaat en
zo nodig xrefs, schaal en schermschaal. Een kleine nagemaakte tekening zonder
projectgegevens is vaak voldoende. De [diagnostische commando’s](diagnostische-commandos.md)
zijn uitsluitend voor testtekeningen. Ze kunnen zelf objecten en xrefs aanmaken.
