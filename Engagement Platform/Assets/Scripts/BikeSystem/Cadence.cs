using System.Collections.Generic;
using UnityEngine;

// SCRIPT 2 — Cadence
// Taak: van "pulsen / duwen" naar "hoe snel trapt iemand" (RPM = omwentelingen per minuut).
// Werkwijze: kijk naar de TIJD TUSSEN de tikken.
//   Fiets: elke PULS is een tik (bv. 12 pulsen = 1 omwenteling). Zo weten we het tempo al na
//          een klein stukje draaien, in plaats van pas na 2 volle omwentelingen.
//   SPATIE: elke duw is een tik (keyboardPressesPerRevolution duwen = 1 omwenteling).
// Stopt iemand, dan wordt de tijd sinds de laatste tik langer -> RPM zakt vanzelf naar 0.
public class Cadence : MonoBehaviour
{
    public BikeInput bikeInput;

    [Header("Fiets")]
    [Tooltip("Fiets: naar hoeveel seconden terug we kijken. We meten op losse pulsen, dus dit mag kort zijn. Korter = sneller reageren op een ander tempo.")]
    [Min(0.1f)] public float bikeWindowSeconds = 1f;

    [Header("SPATIE")]
    [Tooltip("SPATIE: naar hoeveel seconden terug we kijken. Wat ouder is, telt niet meer.")]
    public float windowSeconds = 3f;
    [Tooltip("SPATIE: zoveel duwen telt als 1 omwenteling. 3 = 4x per seconde duwen is volle snelheid. De fiets zelf verandert niet.")]
    [Min(1f)] public float keyboardPressesPerRevolution = 3f;

    [Header("Afvlakken")]
    [Tooltip("Hoe snel het RPM-getal ZAKT als je trager trapt of stopt. Groter = sneller stoppen, kleiner = rustiger uitbollen.")]
    public float smoothing = 4f;
    [Tooltip("Hoe snel het RPM-getal STIJGT als je begint of sneller trapt. Groter = de benen beginnen sneller te trappen.")]
    public float riseSmoothing = 15f;

    [Header("Live (alleen kijken)")]
    [SerializeField] private float rawRpm;
    [SerializeField] private float rpm;

    // Dit getal lezen ShipSpeed en PedalTestInput.
    public float RPM => rpm;

    private readonly TickRate bikeTicks = new TickRate();
    private readonly TickRate keyboardTicks = new TickRate();

    void Start()
    {
        bikeTicks.Reset(bikeInput.TotalPulses);
        keyboardTicks.Reset(bikeInput.TotalKeyboardPresses);
    }

    void Update()
    {
        float now = Time.time;

        // 1. Tempo van de fiets
        float bikeRpm;
        if (bikeInput.UsesExternalRpm)
        {
            // De software stuurt zelf al de RPM: die rechtstreeks gebruiken.
            bikeRpm = bikeInput.ExternalRpm;
        }
        else
        {
            bikeRpm = bikeTicks.Rpm(bikeInput.TotalPulses, now, bikeWindowSeconds,
                                    Mathf.Max(1, bikeInput.pulsesPerRevolution));
        }

        // 2. Tempo van SPATIE (werkt altijd, ook naast de fiets)
        float keyboardRpm = keyboardTicks.Rpm(bikeInput.TotalKeyboardPresses, now, windowSeconds,
                                              keyboardPressesPerRevolution);

        rawRpm = Mathf.Max(bikeRpm, keyboardRpm);

        // 3. Afvlakken, zodat het getal niet springt. Stijgen mag snel (benen starten meteen),
        //    zakken iets trager (de benen bollen even uit, zoals een echte trapas).
        float speed = rawRpm > rpm ? riseSmoothing : smoothing;
        rpm = Mathf.Lerp(rpm, rawRpm, speed * Time.deltaTime);
    }

    // Houdt bij wanneer er tikken binnenkwamen en rekent daaruit het tempo.
    // Per frame 1 regel (tijdstip + aantal tikken), zodat een pakje pulsen dat in 1 keer
    // binnenkomt het tempo niet vertekent.
    private class TickRate
    {
        private struct Entry { public float time; public int ticks; }

        private readonly Queue<Entry> entries = new Queue<Entry>();
        private int ticksInWindow;
        private float lastTime;
        private int lastCount;

        public void Reset(int count)
        {
            entries.Clear();
            ticksInWindow = 0;
            lastCount = count;
        }

        public float Rpm(int count, float now, float window, float ticksPerRevolution)
        {
            // Nieuwe tikken noteren
            int added = count - lastCount;
            lastCount = count;
            if (added > 0)
            {
                entries.Enqueue(new Entry { time = now, ticks = added });
                ticksInWindow += added;
                lastTime = now;
            }

            // Te oude tikken weggooien
            while (entries.Count > 0 && now - entries.Peek().time > window)
                ticksInWindow -= entries.Dequeue().ticks;

            // Minstens 2 momenten nodig om een tijd ertussen te meten
            if (entries.Count < 2) return 0f;

            Entry oldest = entries.Peek();
            float span = lastTime - oldest.time;
            int ticksAfterOldest = ticksInWindow - oldest.ticks;
            if (span <= 0.0001f || ticksAfterOldest <= 0) return 0f;

            float averageGap = span / ticksAfterOldest;

            // Duurt het al langer dan normaal sinds de laatste tik? Dan vertraagt iemand.
            float sinceLast = now - lastTime;
            float gap = Mathf.Max(averageGap, sinceLast);

            return 60f / (gap * ticksPerRevolution);
        }
    }
}
