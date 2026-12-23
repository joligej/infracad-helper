# NLCS Legenda

[![CI](https://github.com/joligej/infracad-helper/actions/workflows/ci.yml/badge.svg)](https://github.com/joligej/infracad-helper/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/joligej/infracad-helper?label=release)](https://github.com/joligej/infracad-helper/releases/latest)
[![Licentie](https://img.shields.io/badge/licentie-MIT-blue.svg)](LICENSE)

Maak in AutoCAD of Civil 3D een legenda van de lijnen, arceringen en symbolen
in je ontwerp. Je kiest zelf welke regels op het blad komen. Bij het bijwerken
blijven je eigen omschrijvingen en volgorde behouden.

**[Download de MSI](https://github.com/joligej/infracad-helper/releases/latest)**
· [Installatie](docs/installatie.md) · [Handleiding](docs/handleiding.md)
· [Problemen oplossen](docs/problemen-oplossen.md)

Voor Windows 64-bit met AutoCAD of Civil 3D 2025, 2026 of 2027. De plug-in
gaat uit van modelruimte in meters.

> Stap je over vanaf 1.44.0 of eerder? Bewaar een kopie van je werkbestand.
> Zodra je de legendagegevens in de nieuwe indeling opslaat, kan een oudere
> plug-in ze niet meer lezen.

## Je eerste legenda

1. Sluit AutoCAD en Civil 3D, voer de MSI uit en open je tekening.
2. Kies in modelruimte **NLCS Legenda → Genereren** of typ `NLCSLEGENDA`.
3. Kies **Schaal** en vul voor 1:500 bijvoorbeeld `500` in.
4. Kies **Plaatsen** en wijs een plek aan. Met **Samenstellen** bepaal je
   welke regels blijven staan. In **Overzicht** pas je de volgorde en tekst aan.

![Overzicht van de regels, hoeveelheden en bronlagen in een voorbeeldtekening](docs/overzicht.png)

## Welke tekening gebruik je als bron?

| Je werkt in | Zo ga je verder |
| --- | --- |
| De ontwerptekening zelf | Kies bij **Genereren** de hele tekening of wijs met **Uitkiezen** enkele objecten aan. Na wijzigingen kies je [Bijwerken](docs/handleiding.md#een-gewijzigde-tekening-verwerken). |
| Een kaderbestand met xrefs | Kies de [xrefs en kaartvensters](docs/handleiding.md#werken-in-een-kaderbestand-met-xrefs) die op het blad meetellen. Zo kun je ook de kleuren van de kaart volgen. |
| Een apart bestand voor alle legenda’s | Kies **Genereren → Bestanden** en selecteer [losse DWG’s](docs/handleiding.md#losse-dwgs-als-bron). Met **Gewijzigde DWG’s** werk je alleen de legenda’s bij waarvan de bron is veranderd. |

Voor meerdere bladen kun je vanuit je werkbestand één [publicatie](docs/handleiding.md#publiceren-als-dwg)
maken. Koppel die DWG als xref aan de kaderbestanden. Publiceer na een
wijziging opnieuw onder dezelfde naam en herlaad de xref.

In een [proef met 37 legenda’s](docs/prestaties.md) ging het werkbestand na
opschonen van 34,86 naar 3,80 MB. De publicatie was 0,81 MB.

## Veelgebruikte handelingen

- [Meerdere legenda’s in één tekening beheren](docs/handleiding.md#legendas-beheren)
- [Alleen goedgekeurde regels op het blad houden](docs/handleiding.md#goedgekeurde-samenstelling-vastzetten)
- [Eigen regels en voorbeelden overnemen](docs/handleiding.md#een-getekende-regel-overnemen)
- [Leidingen en symbolen samenvoegen](docs/handleiding.md#regels-samenvoegen)
- [KLIC-gegevens bekijken](docs/klic-bronnen.md) en [hoeveelheden exporteren](docs/handleiding.md#hoeveelheden-en-export)
- [De legenda op een layout plaatsen](docs/handleiding.md#de-legenda-op-een-tekenblad)
- [Instellingen bewaren of delen](docs/handleiding.md#profielen-bewaren-en-delen)

**F1** opent de offline uitleg bij het actieve commando of venster.
Gebruik **Updates controleren** om de plug-in [bij te werken](docs/installatie.md#vanuit-de-plug-in).

## Over dit project

De plug-in verwerkt tekeningen lokaal. Alleen de updatecontrole en de gekozen
downloads gebruiken GitHub. Je tekeningen en projectgegevens blijven op je
computer. Er is geen account nodig. Bedrijfseigen bibliotheken en het lettertype
`NLCS-ISO.ttf` regel je via je organisatie.

We testen de bediening in de versies van 2025 en 2027. Voor 2026 controleren
we alleen of de plug-in compileert. NLCS Legenda is een onafhankelijk project
en wordt niet uitgegeven door Autodesk of InfraCAD.

[Wijzigingen](CHANGELOG.md) · [Bijdragen en testen](CONTRIBUTING.md)
· [Bug melden](https://github.com/joligej/infracad-helper/issues/new?template=bug_report.yml)
· [Beveiliging](SECURITY.md) · [Ontwikkelrichtingen](docs/ontwikkelrichtingen.md)
· [MIT-licentie](LICENSE)
