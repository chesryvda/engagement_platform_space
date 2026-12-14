using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Left cockpit screen: the air in the cabin. Two rings, oxygen and CO2, no words, so it works in every language.
/// - During the ride both follow how far the ship is along the route: oxygen slowly drops from 90 % and CO2 slowly
///   climbs to 3 % at the asteroids.
/// - When the first stone of the asteroid collision hits the windscreen, oxygen drops by 2 % every second: the
///   astronaut gets hypoxia (too little oxygen), the reason the eyes fall shut at the end. The alarm goes off.
/// - The astronaut starts to pant, so CO2 climbs fast at first and then slower and slower (exponentially) to 8.2 %,
///   which it reaches when the eyes have blinked twice, whatever the speed of the player.
/// - The CO2 ring is cyan at first, orange from 5 %, red with a warning sign from 7 %, and blinks during the alarm.
/// The blinking starts together with the alarm sound (Co2Alarm reads AlarmActive and Co2Percent), and is calm on
/// purpose: once per second, well below the 3 flashes per second that can be a problem for sensitive people.
/// </summary>
public class TelemetryScreen : MonoBehaviour
{
    [System.Serializable]
    public class Gauge
    {
        [Tooltip("Bright part of the ring (Image, Filled, Radial 360, from the top, clockwise).")]
        public Image fill;
        [Tooltip("Soft glow behind the ring.")]
        public Image glow;
        [Tooltip("The dim ring underneath, and its two thin edge lines.")]
        public Image empty, outline;
        public TMP_Text value;
        public Image label, labelGlow;
    }

    [System.Serializable]
    public struct Look
    {
        public Color fill, text, empty, outline, glow;
    }

    [Header("Source")]
    public RouteMover routeMover;
    [Tooltip("Tells when the first stone hits the windscreen.")]
    public AsteroidCollision collision;
    [Tooltip("Tells how long the asteroid stop still takes (and Co2Alarm when the ship speeds up again).")]
    public FocusStops focusStops;
    [Tooltip("Tells when the eyes have blinked.")]
    public FallAsleepOutro outro;

    [Header("Oxygen")]
    public Gauge oxygenGauge = new Gauge();
    [Tooltip("Oxygen at the start of the ride, and what it would be at the end without the collision (%).")]
    public float oxygenStart = 90f, oxygenEnd = 87f;
    [Tooltip("How much oxygen is lost every second after a stone has hit the windscreen (%).")]
    public float oxygenLossPerSecond = 2f;
    [Tooltip("Oxygen never drops below this (%).")]
    public float oxygenLowest = 40f;

    [Header("CO2")]
    public Gauge co2Gauge = new Gauge();
    [Tooltip("The whole CO2 gauge, so it can blink as one.")]
    public CanvasGroup co2Group;
    [Tooltip("Warning sign (with its glow), shown while CO2 is red.")]
    public CanvasGroup warningSign;
    [Tooltip("CO2 (%) at the start of the ride, and when the ship arrives at the asteroids.")]
    public float co2Start = 0.5f, co2AtAsteroids = 3f;
    [Tooltip("CO2 (%) it climbs to once the astronaut is panting.")]
    public float co2End = 8.2f;
    [Tooltip("Shape of that climb: higher = faster at first and flatter at the end, close to 0 = a straight line.")]
    [Range(0.1f, 6f)] public float co2Curve = 3f;
    [Tooltip("CO2 reaches its end value when the eyes are open again after this many blinks.")]
    [Min(0)] public int fullAfterBlinks = 2;
    [Tooltip("From these values (%) the gauge turns orange and red.")]
    public float orangeFrom = 5f, redFrom = 7f;
    [Tooltip("Seconds between the first stone hitting the windscreen and the alarm, so you hear the hit first.")]
    public float alarmDelay = 0.5f;

    [Header("Where on the route (metres)")]
    [Tooltip("Here the ship arrives at the asteroids (same as the segment in RouteMover).")]
    public float asteroidDistance = 2333f;
    [Tooltip("The alarm goes off here anyway, in case the collision was skipped.")]
    public float latestAlarmDistance = 2450f;
    [Tooltip("The end values are reached this many metres before the end of the route, so you still see them before your eyes close.")]
    public float endValuesBeforeEnd = 100f;

    [Header("Colours")]
    public Look normal = new Look
    {
        fill = new Color32(208, 252, 251, 255), text = new Color32(222, 250, 250, 255), empty = new Color32(28, 61, 93, 255),
        outline = new Color32(60, 105, 145, 255), glow = new Color32(60, 190, 220, 110)
    };
    public Look orange = new Look
    {
        fill = new Color32(255, 150, 40, 255), text = new Color32(255, 214, 165, 255), empty = new Color32(70, 42, 24, 255),
        outline = new Color32(255, 150, 60, 255), glow = new Color32(255, 130, 30, 110)
    };
    public Look red = new Look
    {
        fill = new Color32(254, 74, 78, 255), text = new Color32(255, 178, 182, 255), empty = new Color32(69, 26, 43, 255),
        outline = new Color32(254, 84, 88, 255), glow = new Color32(255, 40, 50, 130)
    };
    [Tooltip("Seconds it takes to change from one colour to the next.")]
    public float colourFade = 0.8f;

    [Header("Blinking")]
    [Tooltip("Seconds per blink. Same length as the alarm loop, so light and sound stay together.")]
    public float blinkPeriod = 1f;
    [Tooltip("How bright the gauge stays between two blinks.")]
    [Range(0f, 1f)] public float blinkLow = 0.15f;

    [Header("Live (read only)")]
    [SerializeField] private float oxygen;
    [SerializeField] private float co2;
    [SerializeField] private bool alarmActive;

    /// <summary>CO2 in the cabin right now (%).</summary>
    public float Co2Percent => co2;
    /// <summary>True from just after the first stone has hit the windscreen.</summary>
    public bool AlarmActive => alarmActive;
    /// <summary>How far the astronaut is gone, evenly in time: 0 = the alarm starts, 1 = the eyes have blinked twice.
    /// The breathing (Co2Alarm) and the fogging windows (GlassFog) follow this, so they fit every pedalling speed.</summary>
    public float Distress => climb;

    private Look shown, from, target;
    private float colourTime = 1f, alarmStart, hitTime = -1f, oxygenAtHit, climb;
    private int level = -1;
    private string lastOxygen, lastCo2;

    void Start()
    {
        shown = from = target = normal;
        Paint(oxygenGauge, normal);
        Paint(co2Gauge, normal);
        if (warningSign != null) warningSign.alpha = 0f;
    }

    void Update()
    {
        // The route only knows its length once it has started; until then: the values of the start.
        float length = routeMover != null ? routeMover.RouteLength : 0f;
        float distance = length > 0f ? routeMover.Distance : 0f;
        float endAt = length > 0f ? Mathf.Max(2f, length - endValuesBeforeEnd) : latestAlarmDistance;
        bool skipped = distance > latestAlarmDistance;
        if (hitTime < 0f && (skipped || (collision != null && collision.GlassHits > 0)))
        {
            hitTime = Time.time;
            oxygenAtHit = oxygen;
        }

        if (hitTime < 0f)
        {
            oxygen = Mathf.Lerp(oxygenStart, oxygenEnd, distance / endAt);
            co2 = Mathf.Lerp(co2Start, co2AtAsteroids, distance / Mathf.Max(1f, asteroidDistance));
        }
        else
        {
            oxygen = Mathf.Max(Mathf.Min(oxygenLowest, oxygenAtHit), oxygenAtHit - (Time.time - hitTime) * oxygenLossPerSecond);
            // From the panting on. How far along the climb is follows from the time that is left; that estimate
            // corrects itself every frame, so it also fits when the player pedals faster or slower meanwhile.
            if (alarmActive) climb = Mathf.Min(1f, climb + (1f - climb) / Mathf.Max(0.02f, SecondsUntilFull(distance)) * Time.deltaTime);
            float curved = (1f - Mathf.Exp(-co2Curve * climb)) / (1f - Mathf.Exp(-co2Curve));
            co2 = Mathf.Lerp(co2AtAsteroids, co2End, curved);
        }

        Show(oxygenGauge, oxygen, "0", ref lastOxygen);
        Show(co2Gauge, co2, "0.0", ref lastCo2);

        // Compare what you read on the screen, so "5.0%" is never still blue.
        float read = Mathf.Round(co2 * 10f) / 10f;
        SetLevel(read >= redFrom ? 2 : read >= orangeFrom ? 1 : 0);
        FadeColour();

        if (warningSign != null)
            warningSign.alpha = Mathf.MoveTowards(warningSign.alpha, level == 2 ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, colourFade));

        bool alarm = hitTime >= 0f && Time.time - hitTime >= alarmDelay;
        if (alarm && !alarmActive) alarmStart = Time.time;
        alarmActive = alarm;
        if (co2Group != null) co2Group.alpha = alarm ? Blink((Time.time - alarmStart) / Mathf.Max(0.35f, blinkPeriod)) : 1f;
    }

    // Seconds until the eyes have blinked "Full After Blinks" times: what is left of the stop, the ride to where the
    // eyes get heavy, and the blinks themselves.
    private float SecondsUntilFull(float distance)
    {
        if (outro == null) return 6f;
        float blinks = outro.SecondsForBlinks(fullAfterBlinks);
        if (outro.SecondsAsleep >= 0f) return blinks - outro.SecondsAsleep;

        float stop = 0f, metres = outro.StartDistance - distance, speed = 30f;
        if (focusStops != null && focusStops.shipSpeed != null)
        {
            speed = Mathf.Max(5f, focusStops.shipSpeed.TargetSpeed);
            stop = focusStops.StopTimeLeft;
            if (stop > 0f) // part of the way is already covered while speeding up
            {
                float now = focusStops.shipSpeed.CurrentSpeed;
                float speedUp = Mathf.Min(stop, Mathf.Max(0f, speed - now) / Mathf.Max(0.1f, focusStops.brakeRate));
                metres -= (stop - speedUp) * now + speedUp * (now + speed) * 0.5f;
            }
        }
        return stop + Mathf.Max(0f, metres) / speed + blinks;
    }

    // On during the beeps, then softly down until the next ones.
    private float Blink(float periods)
    {
        float t = Mathf.Repeat(periods, 1f);
        float on = periods < 1f && t < 0.5f ? 1f : Mathf.SmoothStep(0f, 1f, t / 0.1f);
        float off = Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.2f);
        return Mathf.Lerp(blinkLow, 1f, on * (1f - off));
    }

    private void SetLevel(int now)
    {
        if (now == level) return;
        from = shown;
        target = now == 2 ? red : now == 1 ? orange : normal;
        colourTime = level < 0 ? 1f : 0f;
        level = now;
        if (colourTime >= 1f) { shown = target; Paint(co2Gauge, shown); }
    }

    private void FadeColour()
    {
        if (colourTime >= 1f) return;
        colourTime = Mathf.Min(1f, colourTime + Time.deltaTime / Mathf.Max(0.01f, colourFade));
        float k = Mathf.SmoothStep(0f, 1f, colourTime);
        shown.fill = Color.Lerp(from.fill, target.fill, k);
        shown.text = Color.Lerp(from.text, target.text, k);
        shown.empty = Color.Lerp(from.empty, target.empty, k);
        shown.outline = Color.Lerp(from.outline, target.outline, k);
        shown.glow = Color.Lerp(from.glow, target.glow, k);
        Paint(co2Gauge, shown);
    }

    private static void Paint(Gauge gauge, Look look)
    {
        Tint(gauge.fill, look.fill);
        Tint(gauge.glow, look.glow);
        Tint(gauge.empty, look.empty);
        Tint(gauge.outline, look.outline);
        Tint(gauge.value, look.text);
        if (gauge.value != null && Application.isPlaying) // the soft glow around the numbers
            gauge.value.fontMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, look.glow);
        Tint(gauge.label, look.text);
        Tint(gauge.labelGlow, look.glow);
    }

    private static void Tint(Graphic graphic, Color colour)
    {
        if (graphic != null) graphic.color = colour;
    }

    private static void Show(Gauge gauge, float percent, string format, ref string last)
    {
        if (gauge.fill != null) gauge.fill.fillAmount = percent / 100f;
        string text = percent.ToString(format, CultureInfo.InvariantCulture) + "%";
        if (gauge.value == null || text == last) return;
        gauge.value.text = text;
        last = text;
    }
}
