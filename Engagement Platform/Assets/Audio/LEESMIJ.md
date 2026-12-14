# Audio – Reis naar de maan (VR)

Alle geluiden in deze map zijn zelf gegenereerd met audiosynthese (geen opnames van derden). Ze zijn dus **volledig rechtenvrij** en mogen gebruikt worden in de publieke installatie bij Technopolis.

**Uitzondering:** `Scene3_SpaceDebris/A_S3TeddyWindowThump.wav` is een opname van derden (zie *Externe geluiden* onderaan). Die valt onder een licentie met naamsvermelding en **geen commercieel gebruik**.

Formaat: WAV, 48 kHz, 16-bit PCM. Unity importeert ze automatisch.

## Unity-instellingen (aanbevolen)

- **Mono-bestanden** zijn bedoeld voor objecten in de wereld (satelliet, afval, asteroïden, Tesla, rompgeluiden): AudioSource → *Spatial Blend = 1 (3D)*. Voor flybys: *Doppler Level* ±1.
- **Stereo-bestanden** (muziek, ambience, UI, Lisa, overgangen): *Spatial Blend = 0 (2D)*.
- Bestanden met `_loop` in de naam: zet *Loop* aan op de AudioSource. Ze zijn naadloos gemaakt.
- Import Settings: muziek en lange loops (>10s) → *Load Type: Streaming*, *Vorbis* kwaliteit 70. Korte effecten → *Decompress On Load*.
- Motor: speel `A_EngineLoopLow`, `A_EngineLoopHigh` en `A_EngineRumbleSubLoop` tegelijk. Koppel trapsnelheid (0–1) aan pitch (0.8 → 1.3) en meng low → high. Bij max snelheid: `A_EngineLimiterLoop` zachtjes erbij.
- Herhaalde geluiden (tikjes, afval, asteroïden): kies willekeurig een variant en randomiseer pitch (0.9–1.1) en volume (0.8–1.0).
- Maak in een Audio Mixer groepen *Lisa*, *Muziek*, *SFX*, *Ambience*, *UI*. Laat Muziek en Ambience 6–10 dB zakken wanneer Lisa praat (ducking).

## Overzicht per map

### 00_General/Cockpit

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_CockpitLifesupportLoop.wav` | 20.0s | stereo | ja | Luchtcirculatie/ventilatie, basislaag cockpit. Loop. |
| `A_CockpitDashboardHumLoop.wav` | 10.0s | stereo | ja | Elektrisch zoemen van dashboard en schermen. Loop. |
| `A_CockpitDetailTick01.wav` | 0.8s | mono |  | Klein tikje in een leiding. Willekeurig afspelen met random pitch. |
| `A_CockpitDetailTick02.wav` | 0.8s | mono |  | Klein tikje in een leiding. Willekeurig afspelen met random pitch. |
| `A_CockpitDetailTick03.wav` | 0.8s | mono |  | Klein tikje in een leiding. Willekeurig afspelen met random pitch. |
| `A_CockpitRelayClick01.wav` | 0.6s | mono |  | Relais dat klikt. |
| `A_CockpitRelayClick02.wav` | 0.6s | mono |  | Relais dat klikt. |
| `A_CockpitHullCreak01.wav` | 2.3s | mono |  | Metalen kraakje van de romp. |
| `A_CockpitHullCreak02.wav` | 2.7s | mono |  | Metalen kraakje van de romp. |

### 00_General/Engine

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_EngineLoopLow.wav` | 6.0s | mono | ja | Motor laag toerental. Pitch 0.8-1.3 en volume koppelen aan trapsnelheid. Crossfaden met A_EngineLoopHigh. |
| `A_EngineLoopHigh.wav` | 6.0s | mono | ja | Motor hoog toerental (met turbine-gierende toon). Inmengen bij hogere snelheid. |
| `A_EngineRumbleSubLoop.wav` | 6.0s | mono | ja | Sub-bas gerommel. Volume omhoog bij hoge snelheid (voelbaar op de fiets). |
| `A_EngineLimiterLoop.wav` | 6.0s | mono | ja | Stabiele zoemtoon bij maximumsnelheid (begrenzer). |
| `A_EngineStartup.wav` | 3.9s | mono |  | Motor start op wanneer de bezoeker begint te trappen. |
| `A_EngineSpooldown.wav` | 3.0s | mono |  | Motor bolt uit (bij het begin van elke vertraagzone en bij aankomst op de Maan). Duidelijk dalende toon (~140 → 45 Hz) en luider, zodat je ook op een koptelefoon hoort dat het schip vertraagt; de eerste versie zat bijna volledig in de subbas (54 → 30 Hz). |

### 00_General/Space

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_SpaceDroneLoop.wav` | 30.0s | stereo | ja | Diepe ruimte-drone, de 'stilte' van de ruimte. Loopt de hele ervaring. |

### 00_General/UI

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_UIDashboardBoot.wav` | 5.0s | stereo |  | Opstartsequentie van het dashboard (scene 1). |
| `A_UILisaWavesAppear.wav` | 2.4s | stereo |  | Digitale 'bloei' wanneer Lisa's audiogolven verschijnen. |
| `A_UIZoneEnter.wav` | 2.5s | stereo |  | Interactiezone start: snelheid wordt overgenomen. |
| `A_UIZoneExit.wav` | 2.5s | stereo |  | Controle terug naar de bezoeker: jij mag weer trappen. |
| `A_UISpeedTick.wav` | 0.0s | mono |  | Tik bij oplopende snelheidsmeter. |
| `A_UIRadarPing.wav` | 3.8s | stereo |  | Radarping: object gedetecteerd (satelliet, Tesla, asteroiden). |
| `A_LisaRadioOn.wav` | 0.2s | mono |  | Klikje + ruis voor Lisa begint te praten. |
| `A_LisaRadioOff.wav` | 0.3s | mono |  | Afsluitklik na Lisa's zin. |

### 00_General/Transitions

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_TransitionWhoosh01.wav` | 2.0s | stereo |  | Whoosh bij scenewissel. |
| `A_TransitionWhoosh02.wav` | 2.5s | stereo |  | Whoosh bij scenewissel. |
| `A_TransitionSwell.wav` | 3.5s | stereo |  | Opzwellende overgang (omgekeerde galm) naar een nieuwe scene. |

### Scene1_AboveEarth

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_S1WakeupChime.wav` | 4.5s | stereo |  | Zacht wekgeluid: Lisa maakt de bezoeker wakker. |
| `A_S1SystemWake.wav` | 3.5s | stereo |  | Het schip 'ontwaakt': systemen schakelen aan, lucht begint te stromen. |
| `A_S1MusicCalmLoop.wav` | 32.0s | stereo | ja | Rustige, warme ambient muziek boven de aarde. Loop (32s). |
| `A_S1MissionControlRadioLoop.wav` | 12.0s | stereo | ja | Zwak, onverstaanbaar radioverkeer/ruis 'van de aarde'. Heel stil onder de mix leggen. Loop. |
| `A_S1EngineIdleLoop.wav` | 4.0s | mono | ja | Stationair pruttelende motor wanneer de bezoeker stilstaat (aanmoediging om te trappen). Loop. |

| `A_S1AstronautYawn.wav` | 2.8s | mono |  | Geeuw van de astronaut in twee stukjes (een grote geeuw en daarna een kleiner 'ahhh'), bij het wakker worden (begin van de rit). Speelt in de game: plat (2D), 0,2 s na de eerste trap (WakeUpIntro). **Extern, CC-BY 3.0, naamsvermelding verplicht**, zie *Externe geluiden*. |

### Scene2_Satellite

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_S2SatelliteBeepLoop.wav` | 4.0s | mono | ja | Het klassieke 'bliep... bliep' (knipoog naar Spoetnik). Niet meer gebruikt: klonk te veel als een hartmonitor. |
| `A_S2SatelliteBeepLoop_V2.wav` | 4.0s | mono | ja | **V2.** Het oude bliep-geluid met één aanpassing: de 2de en 4de biep liggen een kwart lager ('bliep-bloep', zoals Spoetnik), zodat het niet meer als een hartmonitor klinkt. Timing en klank verder gelijk. Speelt in de game: 3D op de ISS (RouteAudio). Loop. |
| `A_S2SatelliteHumLoop.wav` | 5.0s | mono | ja | Elektrisch gezoem van de satelliet als je dichtbij bent. Mono, 3D. Loop. |
| `A_S2DataCrackleLoop.wav` | 6.0s | mono | ja | Digitaal datageknetter van de satelliet. Mono, 3D. Loop. |
| `A_S2MusicWonderLoop.wav` | 32.0s | stereo | ja | Rustige, nieuwsgierige muziek bij de satelliet. Loop (32s). |

### Scene3_SpaceDebris

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_S3WarningAlarm.wav` | 3.6s | stereo |  | Waarschuwing bij het binnenvliegen van de afvalwolk. Niet meer gebruikt: bewust weggehaald bij het binnenvliegen van het ruimteafval. |
| `A_S3DebrisTick01.wav` | 1.2s | mono |  | Schroefje/klein stukje afval tikt tegen de romp. Randomiseer variant, pitch (0.9-1.1) en volume. |
| `A_S3DebrisTick02.wav` | 1.2s | mono |  | Schroefje/klein stukje afval tikt tegen de romp. Randomiseer variant, pitch (0.9-1.1) en volume. |
| `A_S3DebrisTick03.wav` | 1.2s | mono |  | Schroefje/klein stukje afval tikt tegen de romp. Randomiseer variant, pitch (0.9-1.1) en volume. |
| `A_S3DebrisTick04.wav` | 1.2s | mono |  | Schroefje/klein stukje afval tikt tegen de romp. Randomiseer variant, pitch (0.9-1.1) en volume. |
| `A_S3DebrisTick05.wav` | 1.2s | mono |  | Schroefje/klein stukje afval tikt tegen de romp. Randomiseer variant, pitch (0.9-1.1) en volume. |
| `A_S3DebrisTick06.wav` | 1.2s | mono |  | Schroefje/klein stukje afval tikt tegen de romp. Randomiseer variant, pitch (0.9-1.1) en volume. |
| `A_S3DebrisClankHeavy01.wav` | 4.3s | mono |  | Zwaarder paneel botst tegen het schip: schrikmoment (1-2 keer gebruiken). |
| `A_S3DebrisClankHeavy02.wav` | 4.3s | mono |  | Zwaarder paneel botst tegen het schip: schrikmoment (1-2 keer gebruiken). |
| `A_S3DebrisWhoosh01.wav` | 1.0s | mono |  | Brokstuk zweeft vlak langs je hoofd. Mono, 3D op het brokstuk. |
| `A_S3DebrisWhoosh02.wav` | 0.9s | mono |  | Brokstuk zweeft vlak langs je hoofd. Mono, 3D op het brokstuk. |
| `A_S3DebrisWhoosh03.wav` | 1.2s | mono |  | Brokstuk zweeft vlak langs je hoofd. Mono, 3D op het brokstuk. |
| `A_S3PanelCreakLoop.wav` | 6.0s | mono | ja | Metalen kraakgeluid van een rondtollend paneel. Mono, 3D. Loop. |
| `A_S3TeddyWindowThump.wav` | 0.5s | stereo (in Unity mono) |  | Doffe bons van de teddybeer tegen de cockpitruit (origineel). **Extern, CC BY-NC 4.0**, zie *Externe geluiden*. |
| `A_S3TeddyWindowThump_Loud.wav` | 0.5s | stereo (in Unity mono) |  | Luidere versie van de bons, deze speelt in de game: 3D op de ruit (TeddyWindshieldBump). **Extern, CC BY-NC 4.0**, zie *Externe geluiden*. |
| `A_S3MusicTenseLoop.wav` | 16.0s | stereo | ja | Gespannen muziek met pulserende bas en tikkend ritme (120 BPM). Loop (16s). |

### Scene4_Tesla

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_S4RadioTuneIn.wav` | 3.0s | mono |  | Radio wordt 'afgestemd' bij het naderen van de Tesla; gaat over in A_S4CarRadioMusicLoop. |
| `A_S4CarRadioMusicLoop.wav` | 16.0s | mono | ja | Eigen retro-synthwave nummer door een autoradio-filter, alsof het uit de Tesla komt. Mono: op de Tesla zetten (3D). Rechtenvrij. Loop (16s). |
| `A_S4RetroMusicCleanLoop.wav` | 16.0s | stereo | ja | Hetzelfde nummer zonder radiofilter (als je het als gewone soundtrack wil gebruiken). Loop. |
| `A_S4RotationWhooshLoop.wav` | 8.0s | mono | ja | Trage zwiep die bij het ronddraaien van de auto hoort. Mono, 3D. Loop. |
| `A_S4HornRadio.wav` | 1.3s | mono |  | Komische, gedempte claxon ('toet-toeet') als knipoog. |

### Scene5_Asteroids

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_S5AsteroidFlybyLarge01.wav` | 4.5s | mono |  | Grote asteroide raast voorbij: laag, traag, rommelend. Mono, 3D (Doppler aan op de AudioSource). |
| `A_S5AsteroidFlybyLarge02.wav` | 4.5s | mono |  | Grote asteroide raast voorbij: laag, traag, rommelend. Mono, 3D (Doppler aan op de AudioSource). |
| `A_S5AsteroidFlybySmall01.wav` | 1.1s | mono |  | Kleine asteroide vliegt snel voorbij: hoger en sneller. Mono, 3D. |
| `A_S5AsteroidFlybySmall02.wav` | 1.3s | mono |  | Kleine asteroide vliegt snel voorbij: hoger en sneller. Mono, 3D. |
| `A_S5AsteroidFlybySmall03.wav` | 1.0s | mono |  | Kleine asteroide vliegt snel voorbij: hoger en sneller. Mono, 3D. |
| `A_S5HullGroan01.wav` | 4.2s | mono |  | Romp kreunt onder de spanning. |
| `A_S5HullGroan02.wav` | 4.2s | mono |  | Romp kreunt onder de spanning. |
| `A_S5RadarPingFastLoop.wav` | 2.0s | stereo | ja | Snelle radarpings = gevaar. Loop (pitch iets omhoog voor nog meer spanning). |
| `A_S5RockScrape.wav` | 2.6s | mono |  | Klein steentje schraapt langs het schip ('crunch'). |
| `A_S5AsteroidCollision.wav` | 2.7s | mono |  | Twee asteroïden botsen. Speelt in de game: 3D op het botspunt (AsteroidCollision). **Extern (Pixabay)**, zie *Externe geluiden*. |
| `A_S5GlassCrack.wav` | 0.9s | mono |  | Doffe, vrij lage 'boenk' van een steen tegen de cockpitruit met een klein kraakje (de ruit breekt niet). Speelt in de game: 3D op de plek van de barst (AsteroidCollision). Gemaakt uit twee CC0-opnames plus een klein kraakje, zie *Externe geluiden*. |
| `A_S5MusicClimaxLoop.wav` | 16.0s | stereo | ja | Opbouwende, spannende muziek met tromgeroffel (toms) en strijkersachtige synths. Loop (16s). |

### Scene6_MoonArrival

| Bestand | Duur | Kanalen | Loop | Gebruik |
|---|---|---|---|---|
| `A_S6Riser.wav` | 8.0s | stereo |  | Stijgende 'riser' terwijl het schip versnelt naar de maan (8s, eindigt abrupt op de piek: start A_S6MoonBoom op het einde). Niet meer gebruikt (zelfde reden als het sonic logo). |
| `A_S6SpeedometerAccel.wav` | 6.7s | mono |  | Snelheidsmeter-tikjes die steeds sneller gaan (6s). |
| `A_S6MoonBoom.wav` | 10.2s | stereo |  | Diepe, warme 'boem' + akkoord wanneer de maan het beeld vult. Niet meer gebruikt (zelfde reden als het sonic logo). |
| `A_S6WhiteoutShimmer.wav` | 7.0s | stereo |  | Heldere, luchtige shimmer die met de fade naar wit oplost. Niet meer gebruikt (zelfde reden als het sonic logo). |
| `A_S6SonicLogo.wav` | 5.0s | stereo |  | Rustig 'sonic logo' bij het verschijnen van het Technopolis-logo. Niet meer gebruikt: het einde is nu flauwvallen door te veel CO₂. |
| `A_S6MusicFinale.wav` | 21.5s | stereo |  | Episch einde: muziek bouwt op en lost op in een groot C-akkoord (~21s, geen loop). Starten rond 1:43. Niet meer gebruikt (zelfde reden). |
| `A_S6Co2AlarmLoop.wav` | 1.0s | mono | ja | Alarm bij te weinig O₂ en te veel CO₂, vlak na de inslag van het eerste steentje op de ruit: dubbele piep, precies 1 s lang zodat hij gelijk loopt met het pinken van de CO₂-meter. Wordt doffer en zachter terwijl de ogen dichtvallen (Co2Alarm). |
| `A_S6HeavyBreathLoop.wav` | 6.4s | mono | ja | Zware ademhaling van de astronaut in de helm, vanaf de inslag van het eerste steentje op de ruit. Eerst zacht en steeds iets sneller, daarna luider en trager (happen naar adem), tot de ogen dicht zijn (Co2Alarm). |
| `A_S6HeartbeatLoop.wav` | 0.8s | mono | ja | Bonkende hartslag (één slag, 80 per minuut), vanaf het versnellen in de asteroïden. Gaat eerst sneller en dan trager bij het flauwvallen (Co2Alarm). |

## Wat ontbreekt / later te vervangen

- **Lisa's stem**: neem die zelf op (of laat inspreken). Zet er een licht radiofilter op (bandpass 300–3500 Hz) en gebruik `A_LisaRadioOn` / `A_LisaRadioOff` ervoor en erna.
- Wil je echte opnames in plaats van gesynthetiseerde geluiden? Goede, (meestal) vrij bruikbare bronnen (controleer per bestand de licentie):
  - NASA – ruimtegeluiden en sonificaties: https://www.nasa.gov/audio-and-ringtones/ en https://soundcloud.com/nasa
  - Sonniss GDC Game Audio Bundle (gratis, royalty-free): https://sonniss.com/gameaudiogdc
  - Freesound (filter op CC0): https://freesound.org
  - Kenney (CC0 sci-fi/UI geluiden): https://kenney.nl/assets/category:Audio

## Externe geluiden (niet zelf gemaakt)

| Bestand | Origineel | Maker | Licentie | Bron |
|---|---|---|---|---|
| `Scene3_SpaceDebris/A_S3TeddyWindowThump.wav` | `window_thump.wav` (Freesound #46136) | BristolStories | Creative Commons Attribution-NonCommercial 4.0 (CC BY-NC 4.0) | https://freesound.org/people/bristolstories/sounds/46136/ |
| `Scene3_SpaceDebris/A_S3TeddyWindowThump_Loud.wav` | bewerkte versie van `window_thump.wav` (luider: compressie en zachte saturatie, ca. +9 dB gemiddeld) | BristolStories (bewerkt) | CC BY-NC 4.0 | idem |
| `Scene5_Asteroids/A_S5AsteroidCollision.wav` | eerste inslag (0:00–0:03) uit `asteroids-hitting-ship` (Pixabay #63554, geüpload door freesound_community), mono, uitgefade | freesound_community (bewerkt) | Pixabay Content License (controleer op de Pixabay-pagina) | https://pixabay.com/ (zoek "asteroids hitting ship") |
| `Scene5_Asteroids/A_S5GlassCrack.wav` | mix van `bfh1_hit_02.ogg` (lage bons) en `bfh1_glass_hit_01.ogg` (zacht, glas) uit het pakket "75 CC0 breaking / falling / hit sfx", plus een klein zelfgemaakt kraakje, zachte laagdoorlaat | rubberduck (bewerkt) | CC0 (publiek domein) | https://opengameart.org/content/75-cc0-breaking-falling-hit-sfx |
| `Scene1_AboveEarth/A_S1AstronautYawn.wav` | `Yawn.wav` ("A simple yawn.", OpenGameArt), mono, stilte vooraan weggeknipt, luider gemaakt (zachte compressie/saturatie, ca. +8 dB gemiddeld, piek −1 dB), zacht uitgefade; daarna een kort, zachter tweede stukje ('ahhh') uit het midden van dezelfde opname | spookymodem (bewerkt) | Creative Commons Attribution 3.0 (CC-BY 3.0) | https://opengameart.org/node/29193 |

- **Naamsvermelding verplicht** voor de geeuw, bv. in de credits: "Yawn by spookymodem – https://opengameart.org/node/29193 – License: CC-BY 3.0".
- `A_S5GlassCrack.wav` (CC0, rubberduck) mag je vrij gebruiken, ook commercieel; naamsvermelding is niet nodig.
- `A_S5AsteroidCollision.wav` komt van Pixabay (freesound_community). De Pixabay-licentie laat gebruik in projecten toe zonder naamsvermelding; controleer de voorwaarden op de pagina van het geluid.
- **Naamsvermelding verplicht** voor de teddybeer-bons, bv. in de credits: "window_thump.wav by BristolStories – https://freesound.org/s/46136/ – License: Attribution NonCommercial 4.0".
- **Geen commercieel gebruik.** Ga na of de installatie bij Technopolis als commercieel geldt (bv. betalende toegang). Zo ja: vervang dit geluid door een CC0-geluid of vraag de maker om toestemming.
- `A_S3TeddyWindowThump.wav` is ongewijzigd overgenomen. In de game wordt `A_S3TeddyWindowThump_Loud.wav` gebruikt: dezelfde opname, luider gemaakt zodat hij boven het alarm en de muziek uitkomt. Bij bewerkingen vraagt CC BY-NC om te vermelden dat het origineel is aangepast. Unity zet beide bij import om naar mono voor 3D-geluid.
