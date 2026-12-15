# Textures – achtergrondplaneten

Oppervlaktekaarten voor de vier planeten in de achtergrond (object `Planets` in `Space_VRGame`). Ze worden gebruikt door de shaders `SH_Planet` en `SH_PlanetRing`, via de materialen in `Assets/Materials/Planets/`.

**Alle bestanden in deze map zijn extern.** Ze vallen onder **Creative Commons Attribution 4.0 (CC BY 4.0)**: gebruik mag, ook commercieel, maar **naamsvermelding is verplicht**.

## Overzicht

| Bestand | Origineel | Formaat (origineel) | Gebruikt door | Gebruik |
|---|---|---|---|---|
| `T_JupiterMap.jpg` | `2k_jupiter.jpg` | 2048×1024 JPG | `M_PlanetJupiter` | Oppervlak van Jupiter (wolkenbanden, Grote Rode Vlek). |
| `T_MarsMap.jpg` | `2k_mars.jpg` | 2048×1024 JPG | `M_PlanetMars` | Oppervlak van Mars. |
| `T_VenusAtmosphereMap.jpg` | `2k_venus_atmosphere.jpg` | 2048×1024 JPG | `M_PlanetVenus` | Wolkenlaag van Venus (het oppervlak zie je van buitenaf niet). |
| `T_SaturnMap.jpg` | `2k_saturn.jpg` | 2048×1024 JPG | `M_PlanetSaturn` | Oppervlak van Saturnus. |
| `T_SaturnRingAlpha.png` | `2k_saturn_ring_alpha.png` | 2048×125 PNG met alpha | `M_PlanetSaturnRings` | Ringen van Saturnus als strip: links de binnenrand, rechts de buitenrand, alpha = dichtheid. De strip is bijna grijs; de warme kleur komt van *Colour* op het materiaal. |

Bron: Solar System Scope, https://www.solarsystemscope.com/textures/ (gedownload op 15/12/2026). De kaarten zijn gebaseerd op NASA-beelden.

## Unity-instellingen

- Max Size **1024** (de planeten zijn in de headset maar 6–10 pixels breed, groter heeft geen zin), compressie Normal Quality, mipmaps aan, Trilinear.
- Planeetkaarten: Wrap U = Repeat (naad rond de bol), Wrap V = Clamp, geen alpha.
- Ringstrip: Wrap U en V = Clamp, Alpha Is Transparency aan.
- Samen ongeveer 1,5 MB videogeheugen.

## Naamsvermelding (credits)

Zet dit in de credits van de installatie:

> Planet textures by Solar System Scope – https://www.solarsystemscope.com/textures/ – License: CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). Renamed and resized for this project.

CC BY vraagt om te vermelden dat de bestanden zijn aangepast: ze zijn hernoemd en in Unity verkleind tot 1024 pixels.
