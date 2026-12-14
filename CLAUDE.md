# Engagement Platform — VR-fietsgame Technopolis

- Unity 6000.3.24f1, scène `Assets/Scenes/Space_VRGame.unity`.
- Draait via Quest Link op een pc. Doel-pc: RTX 2060 (6 GB videogeheugen). Mik op ruime marge onder het frame-budget.
- Fiets: 24 pulsen per omwenteling via COM-poort (`BikeInput`). Zonder fiets: SPATIE.
- Repo gedeeld met Chesry: commit alleen de bestanden van je eigen wijziging. `.mat`-wijzigingen die Unity zelf maakt niet meenemen.
- Scènewaarden nooit aanpassen in Play mode.

## Na het verplaatsen of toevoegen van debris en rotsen
Deze scripts bewaren metingen in de scène. Opnieuw uitvoeren via rechtsklik op de component:
- `DebrisTumble` → **Measure Pieces**. Vergeten: waarschuwing in de console en ~0,13 s hapering bij de start.
- `AsteroidDrift` → **Measure Rocks**, `NearRouteAsteroids` → **Measure Travel Limits**, `AsteroidCollision` → **Measure Rocks**.
- `HelmetReflection` → de lijst **Hide From Reflection** moet de debris- en gordel-roots bevatten. Anders kost de helmreflectie weer ~4 ms per frame tijdens de Tesla-stop.

## Performance meten
- Laptop op netstroom: op batterij is alles 2–3 ms per frame trager.
- Meetcijfers van 14/12: zie de issue over de resterende haperingen.
