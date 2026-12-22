# Opbouw van NLCS-laagnamen

Voor [het hernoemen van een laag](handleiding.md#een-laag-hernoemen) leest de
plug-in de status, discipline en hoofdgroep uit de laagnaam.
Een laagnaam als `B-WE-VH-KANTOPSLUITING_TROTTOIRBAND-G` volgt dit patroon.

```
F-DD-HH-ELEMENT[_SUB...]-TYPE[-SCHAAL]
```

| Veld | Betekenis | Voorbeeldwaarden |
|------|-----------|------------------|
| `F` | **Fase / status** (1 teken, eventueel met subnummer 01–99) | `N` nieuw, `N03` nieuw met substatus 03, `B` bestaand, `V` vervallen, `T` tijdelijk, `R` revisie, `X` algemeen |
| `DD` | **Discipline** | `WE` weg, `CO` constructie, `BH` beheer, `XX` algemeen |
| `HH` | **Hoofdgroep** | `VH` verharding, `RI` riolering, `GW` grondwerk, `IE` inrichting, `VW` verkeer/markering, `GR` groen, `KW` kunstwerk, `AL` algemeen |
| `ELEMENT` | **Elementomschrijving**, subdelen gescheiden met `_` | `OPENVERHARDING_BETONSTRAATSTEEN`, `KANTOPSLUITING_TROTTOIRBAND_180X200_250` |
| `TYPE` | **Tekentype** (suffix) | `G` geometrie/lijn, `A` arcering/hatch, `V` vlakvulling (hatch), `S` symbool, `T50`/`T25` tekst, `GV` gevuld vlak (contour), `GD` geometrie detail, `O` overig |
| `SCHAAL` | Optionele schaalvariant | `-200` (1:200), `-250`, `-500` |

## Voorbeelden

| Laagnaam | Status | Discipline | Hoofdgroep | Element | Type | Schaal |
|----------|--------|-----------|-----------|---------|------|--------|
| `N-WE-VH-OPENVERHARDING_BETONSTRAATSTEEN-A` | Nieuw | WE | VH | OPENVERHARDING_BETONSTRAATSTEEN | A (arcering) | – |
| `N-WE-VH-OPENVERHARDING_BETONSTRAATSTEEN-A-200` | Nieuw | WE | VH | OPENVERHARDING_BETONSTRAATSTEEN | A (arcering) | 200 |
| `V-WE-RI-HWA_RIOOLLEIDING_PVC_160-G` | Vervallen | WE | RI | HWA_RIOOLLEIDING_PVC_160 | G (lijn) | – |
| `B-WE-VH-KANTOPSLUITING_TROTTOIRBAND-G` | Bestaand | WE | VH | KANTOPSLUITING_TROTTOIRBAND | G (lijn) | – |
| `X-XX-AL-TEKENBLAD_KADER-G` | Algemeen | XX | AL | TEKENBLAD_KADER | G | – |

## Herkenningsregel

De analyse leest de naam na het laatste xref-voorvoegsel (`xref|...`). Status,
discipline, hoofdgroep, element en type moeten aanwezig zijn. Een status kan een
subnummer hebben, zoals `N03`. Discipline en hoofdgroep bevatten letters en cijfers.
Een optionele schaal moet een positief geheel getal zijn. De laagnaameditor
controleert daarnaast de formele status- en elementcodes en hun combinaties.

## Wanneer krijg je aparte regels?

Een lijn (`-G`) en een arcering (`-A`) van hetzelfde element krijgen elk een
eigen regel. Ook een vlakcontour, vlakvulling en symbool blijven aparte typen.
Twee kleuren van dezelfde fietsverharding blijven dus ook apart zichtbaar.

Gebruik [Samenvoegen](handleiding.md#regels-samenvoegen) om binnen een type
bijvoorbeeld diameters of verschillen in symboolgrootte te negeren. De
[handmatige keuze](handleiding.md#zelf-regels-samenvoegen) bepaalt welk
voorbeeld je toont als je bewust verschillende kleuren of vormen combineert.

De standaardvolgorde is Bestaand, Nieuw, Vervallen, Tijdelijk en Revisie.
Stel je [eigen volgorde](handleiding.md#overzicht-en-eigen-volgorde) in
via **Overzicht**. Tekenblad- en kaderlagen (`X-XX-AL`) vallen standaard
buiten de legenda.

## Schaal en maatvoering

De plug-in gaat uit van meters in modelruimte en millimeters op papier.
Bij een schaal van 1:500 geeft 2,5 mm tekst op papier dus 1,25 m in het model.

```
model_eenheid = papier_mm * schaal / 1000
```

De standaardmaten zijn 2,5 mm voor regeltekst en koppen, 5 mm voor de titel,
24 × 5 mm voor het voorbeeldvak en 6,3099 mm tussen opeenvolgende rijen.
De afstand tussen het voorbeeldvak en de tekst is 5,7188 mm. Deze maten zijn instelbaar.
