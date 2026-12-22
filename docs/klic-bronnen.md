# KLIC-gegevens en groepering

[Handleiding](handleiding.md#klic-gegevens-bekijken) · [Samenvoegen](handleiding.md#regels-samenvoegen) · [Problemen oplossen](problemen-oplossen.md#klic-gegevens-ontbreken)

Zoek je bijvoorbeeld de netbeheerder of diameter van een leiding?
Selecteer de regel in **Overzicht** en kies **KLIC-details**. Controleer
welke gegevens bij de bronobjecten staan. Bij een samengevoegde regel
kunnen dat verschillende waarden zijn.

## Gegevens lezen

InfraCAD Map kan dezelfde objectgegevens bewaren in ingebedde XML-tabellen,
Property Sets en Object Data. De legenda leest deze opslagvormen
afzonderlijk en koppelt ze aan het objectnummer, de handle, in de juiste
brontekening. Dat werkt ook bij geneste xrefs.
De bronbestanden worden niet gewijzigd.

In **Overzicht → KLIC-details** staan de waarden met bron, tabel en het aantal bronobjecten.
**Gebruikt** laat zien welke bron de legenda gebruikt. Onder **Bronobjecten** staan tekening,
xref en handle. Bij **Bijlagen** kun je een gekoppelde PDF of afbeelding openen. Ontbreekt
het bestand, dan krijg je een melding. De plug-in downloadt geen ontbrekende bijlagen.
Voorzorgsmaatregelen, toelichtingen en contactverwijzingen staan bij de veldwaarden.

Voor Property Sets is AEC-ondersteuning nodig. Object Data wordt via de Map-API gelezen.
Deze ondersteuning is in Civil 3D/Map beschikbaar en kan in gewone AutoCAD ontbreken.
Object Data wordt ook uit directe en geneste xrefs gelezen. De waarden komen van de
geladen bronobjecten. Voor de veldnamen opent de plug-in bij de eerste analyse een
tijdelijke, alleen-lezen kopie van de bron-DWG. Die wordt meteen gesloten en verwijderd.
De gelezen veldindeling blijft beschikbaar zolang de geladen xref ongewijzigd is.
De hoofdtekening blijft actief en de plug-in herlaadt geen xrefs. Een gewijzigde bronversie
wordt gemeld, zodat waarden niet aan een verkeerde veldindeling worden gekoppeld.
De eerste analyse kan daardoor langer duren dan opnieuw bijwerken.
In Core Console wordt Object Data niet gelezen.
Overzicht vermeldt wanneer een aanwezige opslagvorm niet kon worden gecontroleerd.
Die melding betekent niet dat de overige bronnen ook onleesbaar zijn.

## Kolommen en bronkeuze

Kies **Overzicht → KLIC-instellingen** of **Lokale instellingen → Samenvoegen →
Extra KLIC-velden**. Beide openen hetzelfde venster.

| Tabblad | Wanneer gebruik je het? |
| --- | --- |
| Overzicht en export | Om bijvoorbeeld thema, diameter, druk of aanvraagdatum als kolom in het overzicht en de export op te nemen. |
| Legenda-omschrijving | Om een veld achter de omschrijving op het blad te zetten. |
| Afzonderlijke regels | Om per veldwaarde een aparte regel te maken, ook als je andere kenmerken samenvoegt. |
| Gegevensbron | Om te kiezen welke waarde voorgaat als hetzelfde veld in meerdere bronnen staat. |

**Exporteer lijst** gebruikt de zichtbare regels in het overzicht.
[Hoeveelheden en export](handleiding.md#hoeveelheden-en-export) beschrijft de kolommen van CSV en JSON.

Standaard krijgt de ingebedde InfraCAD-bron voorrang. Met **Gegevensbron** kies je desgewenst
Property Sets of Object Data, bijvoorbeeld na een handmatige wijziging. Per tabel en veld
wordt de voorkeursbron gebruikt wanneer het veld daar bestaat, ook als de waarde leeg is.
Ontbreekt het veld, dan geldt de eerste beschikbare bron in de volgorde InfraCAD, Property
Sets, Object Data. Conflicten binnen dezelfde tabel blijven zichtbaar. Gelijknamige velden
in verschillende tabellen zijn op zichzelf geen bronconflict.

Een groep met verschillende waarden toont alle varianten. Bevat een samengevoegde
leidingregel bijvoorbeeld objecten met materiaal PE én objecten zonder
materiaalgegevens, dan zie je zowel **PE** als **Niet opgegeven**. Dat geldt voor
Overzicht, de export en de gekozen legenda-omschrijving. De waarde PE wordt dus
niet aan de hele groep toegeschreven. Ontbreken de gegevens bij alle objecten, dan blijven
de extra velden leeg. DiameterM wordt van meter naar millimeter omgezet.
Nul of een negatieve waarde bij diameter, diepte, druk en spanning wordt als niet opgegeven
getoond. **Standaarddiepte (niet gemeten)** blijft onderscheiden van **Opgegeven diepte**.
De plug-in controleert daarmee niet de werkelijke ligging in het terrein.

## Regels samenvoegen of uitsplitsen

Onder **Lokale instellingen → Samenvoegen** betekent een vinkje dat het
verschil in die eigenschap mag worden genegeerd. Laat **Soorten** uit om
gas en water afzonderlijk te houden. In de kolom **KLIC** staan spanning of
druk, uitvoering, volgnummer, diameter, materiaal en netbeheerder standaard
aan. De kolom **Overige lagen** heeft eigen keuzes. Netbeheerders kun je
alleen voor KLIC samenvoegen.

Soort, spanning/druk, uitvoering en volgnummer komen uit de NLCS-laagnaam.
Diameter en materiaal worden uit de laagnaam of objectgegevens gelezen.
De netbeheerder komt uit de objectgegevens. Een naam zoals DATA2 vertelt dus
niet wie de netbeheerder is. Een rioollaag onder hoofdgroep RI wordt als KLIC
behandeld als zij KLIC-objectgegevens heeft of uit een bron met KLIC in de naam komt.

Per voorbeeldtype kun je afwijken van de standaard. Je kunt bijvoorbeeld
diameters bij lijnen samenvoegen en bij symbolen apart houden. De afzonderlijke
diameters blijven terug te vinden in KLIC-details en de bronlagen. Er gaan geen
bronobjecten verloren. Hoeveelheden worden opgeteld. Verschillen in kleur en
voorbeeldvorm blijven bij automatisch samenvoegen onderscheiden.

Stel **Diameters** en **Materialen** in onder **Samenvoegen**. Die instellingen
gelden voor laagnamen en objectgegevens. Bij **Afzonderlijke regels** vind je
alleen de overige velden.

**Samengevoegde waarden tonen** zet de varianten tussen haakjes, bijvoorbeeld
**Vrijvervalriool (200, 300)**. Zet dit uit voor alleen **Vrijvervalriool**.
De gegevens blijven beschikbaar in **Overzicht** en **KLIC-details**.

Wil je zelf het voorbeeld kiezen of de regels verplaatsen? Zie
[Zelf regels samenvoegen](handleiding.md#zelf-regels-samenvoegen) en
[Eigen volgorde](handleiding.md#overzicht-en-eigen-volgorde).

## Symbolen en attributen

Een gevuld attribuut `OMSCHRIJVING` blijft de bron voor de beschrijving van een KLIC-symbool.
Per symboollaag wordt de meest voorkomende niet-lege omschrijving gebruikt. `TYPE` herhaalt
meestal het onderdeel uit de laagnaam. `LABEL` is doorgaans een objectnummer. Zijn deze attributen
leeg, dan kan de generieke tekst `TYPE \ LABEL \ OMSCHRIJVING` worden weggelaten via
**Samenvoegen → Lege KLIC-teksten weglaten**. Werkelijke objectgegevens blijven beschikbaar in KLIC-details.

## Controle in Civil 3D/Map

Deze controle is bedoeld voor onderzoek naar een probleem. Gebruik voor het
dagelijks bekijken van gegevens **Overzicht → KLIC-details**.

Open een kopie van een KLIC-brontekening of een hoofdtekening met KLIC-xrefs en voer
`NLCSLEGENDAMAPDATATEST` uit. De proef analyseert drie keer, waarvan eenmaal met
materiaal en diameter als groepering. Object Data, hoeveelheden en de gedeelde
Map-tabellen moeten daarna nog gelijk en leesbaar zijn. Ook de actieve tekening en het
aantal geopende documenten worden gecontroleerd. De proef wijzigt de bron
niet. Core Console kan deze controle niet uitvoeren.
