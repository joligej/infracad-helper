# Prestatiemetingen

## Een werkbestand met 37 legenda’s

Op 22 december 2026 hebben we in AutoCAD Core Console 2027 een kopie van een
bestaande projecttekening opgeschoond. De tekening bevatte 37 vastgezette
legenda’s met 434 regels en 26 xrefs. We hebben de xrefs in het werkbestand
laten staan.

| Bestand | Grootte |
| --- | ---: |
| Oorspronkelijke DWG, uitgelezen met 1.44.0 | 34,86 MB |
| Werkbestand na **Opschonen** en volledig opslaan | 3,80 MB |
| [Publicatie voor de kaderbestanden](handleiding.md#publiceren-als-dwg) | 0,81 MB |

Van de 396.825 verwijzingen bij de automatische regels en keuzes waren er 47.693 uniek.
Tellen we de koppelingen van eigen regels mee, dan zijn het 405.683
verwijzingen naar 47.710 unieke vermeldingen. De plug-in bewaart elke
vermelding één keer voor de hele tekening.

De tekst met alle legendagegevens besloeg 167.209.877 bytes vóór compressie door AutoCAD.
De nieuwe, gecomprimeerde gegevens beslaan 868.978 bytes. Bij het opschonen
verdwenen ook 1.180 ongebruikte blokdefinities. Alle 467 opgeslagen
voorbeeldblokken waren na het heropenen nog beschikbaar.

### Lezen en bijwerken

De tijden in deze tabel gelden voor het laden en wegschrijven van de
legendagegevens in een geopende tekening. Het openen en opslaan van de
hele DWG valt erbuiten. Voor 1.44.0 zijn twee sessies gemeten en voor 1.45.0 drie.

| Handeling | 1.44.0 | 1.45.0 |
| --- | ---: | ---: |
| Eerste keer lezen | 1.961–2.042 ms | 301–483 ms |
| Opnieuw lezen | 1.526–1.769 ms | 185–340 ms |
| Wegschrijven | 3.102–3.464 ms | 196–308 ms |

Alle 37 legenda’s bijwerken duurde in vier proeven 14,4 tot 24,7 seconden.
De twee middelste metingen lagen rond 15 seconden.
De 434 goedgekeurde regels hielden hun volgorde en omschrijving.
Bij een vastgezette legenda kan de plug-in de bestaande geometrie laten staan
als de voorbeelden en teksten gelijk blijven.

### Vijf losse bronbestanden

In twee aanvullende proeven hebben we vijf DWG’s met in totaal 48.844 objecten
rechtstreeks uitgelezen. Elke DWG kreeg een eigen legenda. In een zesde
legenda stonden alle bronnen samen, goed voor 1.046 regels.

- De eerste controle na het heropenen duurde 0,23 tot 0,28 seconde. Alle zes de
  legenda’s konden blijven staan.
- Na een kleurwijziging in de rioleringstekening duurde het bijwerken
  10,2 tot 11,0 seconden. Alleen de rioleringslegenda en de gecombineerde legenda
  veranderden. Voor de vier andere bronnen kon de plug-in de eerdere
  analyse op deze computer gebruiken.
- De volgende controle duurde 0,15 tot 0,16 seconde. Toen we de rioleringstekening
  tijdelijk weghaalden, bleven beide legenda’s behouden.

Bij het opnieuw maken van de gecombineerde legenda vergeleek de eerste
proefversie iedere oude regel met alle nieuwe regels. Die stap gebruikt nu
een index op de bronobjecten. De volledige tweede opbouw duurde in die
vergelijking 6,1 seconden, tegenover 41,2 seconden in de eerste proefversie.
Beide leverden dezelfde 1.046 regels en dezelfde getekende objecten op.

De tijden zijn gemeten met lokale kopieën. Bij [Gewijzigde DWG’s](handleiding.md#gewijzigde-bronbestanden)
leest de plug-in de inhoud van de bestanden om te controleren of ze zijn
veranderd. Bij een netwerkmap of een map die nog moet synchroniseren kan
alleen die controle al langer duren.

### Controle van het tekenwerk

Van alle 37 legenda’s zijn met dezelfde uitsnede en plotinstellingen pdf’s
gemaakt, voor en na het opschonen en opnieuw na het bijwerken. Bij vergelijking
op 2.050 pixels langs de lange zijde waren alle beelden gelijk. Ook de
publicatie kwam op alle 37 plekken overeen met de zichtbare legendageometrie.
Op twee plekken lagen losse arceringen over de oorspronkelijke legenda.
Die bleven in het werkbestand en vielen buiten de publicatie.

Na het heropenen vond `AUDIT` in beide bestanden geen fouten. De proef meet
de verwerking in AutoCAD. De tijd die een gebruiker nodig heeft om keuzes
in een venster te controleren is buiten beschouwing gelaten.

## Eerdere metingen

### Broncontrole en exports in 1.35.3

De vervolgmeting op 23 oktober 2026 laat een gerichte versnelling zien bij
KLIC-broncontrole en exports. Dit is geen versnelling van de gehele legenda-opbouw.
Dezelfde 178 legendaregels met 38.593 objecten en 230.112 bronrecords zijn gebruikt.
Beide versies draaiden afwisselend in één .NET 10-proces, met drie opwarmrondes en
tien metingen per versie. De tabel toont de medianen. Invoer laden en
uitvoer vergelijken vallen buiten de tijd.

| Handeling | 1.35.2 | 1.35.3 | Tijdwinst |
| --- | ---: | ---: | ---: |
| Alle KLIC-bronmeldingen bepalen | 449 ms | 208 ms | 54% |
| CSV met beheerder, diameter en materiaal | 718 ms | 459 ms | 36% |
| JSON met dezelfde velden | 715 ms | 463 ms | 35% |

Bronmeldingen en complete exports zijn exact gelijk. De spreiding was 439–513 ms
tegen 200–227 ms voor broncontrole, 685–800 tegen 434–519 ms voor CSV en 671–782
tegen 426–527 ms voor JSON. De broncontrole maakt ongeveer 117 MiB aan tijdelijke
objecten aan in plaats van 914 MiB. Dit is cumulatieve toewijzing, geen piek-RAM.

De controle vergelijkt waarden nog steeds binnen dezelfde tabel, ongeacht
hoofdletters in de tabelnaam. Verschillen tussen bronnen, lege waarden en de
bestaande normalisatie van getallen blijven behouden. Identieke ruwe waarden
hoeven niet opnieuw te worden omgezet. Er wordt niets tussen analyses bewaard.
De [CoreChecks-meettool](../dev/benchmarks/README.md#broncontrole-en-exports-vergelijken)
kan de vergelijking herhalen met eigen meetgegevens.

Twee andere proeven zijn verwijderd: extra voorbereide Map-veldlezers en een
andere XML-leeslus gaven geen overtuigende versnelling van de volledige handeling.
In de nieuwe Civil 3D-controle lag zowel de bestaande versie als de Map-proef
rond 3,4 seconden voor een herhaalde lokale KLIC-opbouw. Dit laat ook zien waarom
metingen van verschillende momenten niet zomaar met elkaar vergeleken mogen worden.

Bij de KLIC-xref kostte het openen van de symbolenbron in deze ronde circa twee
seconden per opbouw, plus enkele tienden voor kopiëren en opruimen. Die werkwijze
is behouden. Autodesk vereist volledig inlezen wanneer andere toepassingen de
bron mogen blijven beschrijven. Gedeeltelijk lezen zonder bescherming kan
inconsistente gegevens opleveren ([FileOpenMode](https://help.autodesk.com/cloudhelp/2019/ENU/OARX-ManagedRefGuide/files/OREFNET-Autodesk_AutoCAD_DatabaseServices_FileOpenMode.html)).
Er is geen langdurige cache van CAD-objecten of brongegevens toegevoegd.

De kandidaat is gecontroleerd met 662 kerntests en acht native CAD-runs, inclusief
heropenen, KLIC, xref-keuzes en het templatecontract. De volledige Civil 3D-proef
maakte en vernieuwde de echte KLIC-xref-legenda viermaal. Bronrecords en getekende
uitvoer waren gelijk aan 1.35.2. De drie aanvullende Map-analyses slaagden. De
sessie sloot normaal af, bronnen bleven gelijk en 35 profielwaarden zijn hersteld.

### Eerdere vergelijking 1.35.1–1.35.2

Op 23 oktober 2026 zijn versie 1.35.1 en de kandidaat voor 1.35.2 vergeleken in
Civil 3D 2027, op dezelfde computer. De duidelijkste verbetering is minder
tijdelijke .NET-toewijzing: circa 34–35% bij de grote KLIC-tekening en 8–10% bij
de ontwerp-xref. Een algemene versnelling is met deze metingen niet aangetoond.
Sommige handelingen waren sneller, andere iets langzamer. De computer voerde ook
achtergrondtaken uit. De tijdsverschillen zijn daarom geen snelheidsbelofte.

#### Uitkomsten

| Proef | 1.35.1 | 1.35.2 | Tijdelijke toewijzing |
| --- | ---: | ---: | ---: |
| KLIC lokaal — opbouwen | 4.44 s | 4.65 s | 1487 → 959 MB |
| KLIC lokaal — bijwerken | 5.68 s | 5.51 s | 1503 → 974 MB |
| KLIC via xref — opbouwen | 7.89 s | 7.57 s | 1573 → 1031 MB |
| KLIC via xref — bijwerken | 7.66 s | 8.00 s | 1588 → 1048 MB |
| Ontwerp via xref — opbouwen | 1.19 s | 1.15 s | 85 → 77 MB |
| Ontwerp via xref — bijwerken | 1.10 s | 1.27 s | 94 → 87 MB |

Dit zijn medianen van drie herhaalde opbouwen en vier updates per proef.
De eerste opbouw is apart gehouden vanwege het laden van API's en bronkopieën.
Toewijzing telt alle tijdens de handeling aangemaakte .NET-objecten op. Dit is
geen piekgeheugen of blijvend geheugengebruik. Het werkelijke effect op een andere
computer, waaronder een werklaptop, is hiermee niet gemeten.

De KLIC-proef bevatte 38.593 meegetelde objecten, 230.112 bronrecords en 178 regels.
De ontwerpproef telde 1.368 objecten en 242 regels. Beide versies gebruikten schaal
1:500, hoeveelheden, dezelfde bronbestanden en dezelfde voorbeeldbibliotheek.
Inhoud, bronrecords, hoeveelheden en de geometrie- en tekstvingerafdrukken waren
gelijk. De oorspronkelijke tekeningen zijn ongewijzigd gebleven.

#### Waar de tijd naartoe gaat

Bij de lokale KLIC-tekening kostte de afzonderlijke nulmeting ongeveer 0,86 s
voor ingesloten XML en 2,85 s voor Object Data en Property Sets. Bij xrefs kost
ook het overnemen van echte symbolen en stijlen tijd. De Map-API en het lezen
van bronkopieën blijven nodig om actuele waarden en de bronweergave te bewaren.

In 1.35.2 worden XML-records zonder tijdelijke XML-boom gelezen. De Map- en
Property Set-toegang wordt voorbereid en hergebruikt. Waarden worden opnieuw
gelezen. Laagstijlen en ontlede laagnamen worden alleen tijdens één analyse
bewaard. Lijnbreedtes hebben geen tijdelijke lijst per vertex meer nodig.
Lijnpatronen uit dezelfde xref kunnen binnen één bouwactie dezelfde bronkopie
gebruiken. Na afloop geeft de plug-in de kopie vrij.

#### Herhalen en grenzen

De [losse meettool](../dev/benchmarks/README.md) is beschikbaar voor een eigen
vergelijking. Opstarten, bestandsopslag en het schrijven van controlebestanden
vallen buiten de gemeten tijd. Bijwerken omvat ook de beeldregeneratie. Privébronnen
en hun inhoud zijn niet in deze repository opgenomen.

Twee vroege proefruns sloten niet tijdig af, waaronder één met ongewijzigd
1.35.1. De meetopstelling stuurt QUIT inmiddels pas nadat de opdrachten zijn
afgerond en CAD weer vrij is. De drie uiteindelijke kandidaatproeven sloten
normaal af en herstelden alle 35 vastgelegde profielwaarden. De oorzaak van
de eerdere GDI+-melding was bij deze metingen nog onbekend.

### Vensters in 1.35.4

Vergelijking met 1.35.3 op dezelfde uit Civil 3D uitgelezen gegevens: 181 regels
in Overzicht en 5.164 bronobjecten bij de grootste regel in KLIC-details. Twee
opwarmrondes, daarna zeven afwisselende metingen per versie in één Windows-proces.
De proef meet het aanmaken en vullen van de echte forms, zonder nieuwe CAD-analyse
of schermweergave. Alle kolomkoppen, zichtbaarheid, celwaarden en samenvattingen
waren bij iedere vergelijking gelijk.

| Venster | 1.35.3, mediaan | 1.35.4, mediaan | Verschil |
| --- | ---: | ---: | ---: |
| KLIC-details | 842 ms | 240 ms | 72% korter |
| Overzicht | 657 ms | 440 ms | 33% korter |

De spreiding was 794–1.061 versus 201–322 ms voor KLIC-details en 646–735
versus 410–526 ms voor Overzicht. Cumulatieve tijdelijke toewijzingen daalden van
469 naar 188 MiB en van 339 naar 223 MiB. Dit is geen piekgeheugenmeting.

KLIC-details bepaalt de objectidentiteit eenmaal per bronobject en hergebruikt
de voorkeursbron per veld tijdens het vullen. Overzicht gebruikt dezelfde
bronmelding voor de kolomzichtbaarheid en de regel. Deze gegevens worden niet
buiten het venster of over een nieuwe analyse heen bewaard. Vernieuwen en een
andere bronvoorkeur blijven actuele waarden opleveren.

De winst geldt voor het vullen van deze vensters, niet voor het maken of bijwerken
van de getekende legenda. De tekenlogica, TAUW-opmaak, Map-uitlezing en
xref-bestandstoegang zijn niet gewijzigd. De [meetprocedure](../dev/benchmarks/README.md#klic-vensters-vergelijken)
is beschikbaar. De gebruikte brongegevens blijven lokaal.
