using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Left cockpit screen: the air in the cabin. Two rings, oxygen and CO2, no words, so it works in every language.
/// Both values follow how far the ship is along the route (not the clock), so every ride tells the same story:
/// - Oxygen slowly drops from 90 to 87 %.
/// - CO2 climbs from 0.5 % to 8 %, reached at the moment the ship speeds up again between the asteroids (the end of
///   that slow zone, whatever the speed of the player), and then on to 8.2 %.
/// - The CO2 ring is cyan at first, orange from 5 %, red with a warning sign from 7 %, and blinks from 8 %.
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
    [Tooltip("Tells when the ship speeds up again after the asteroids: that starts the alarm.")]
    public FocusStops focusStops;

    [Header("Oxygen")]
    public Gauge oxygenGauge = new Gauge();
    [Tooltip("Oxygen at the start and at the end of the ride (%).")]
    public float oxygenStart = 90f, oxygenEnd = 87f;

    [Header("CO2")]
    public Gauge co2Gauge = new Gauge();
    [Tooltip("The whole CO2 gauge, so it can blink as one.")]
    public CanvasGroup co2Group;
    [Tooltip("Warning sign (with its glow), shown while CO2 is red.")]
    public CanvasGroup warningSign;
    [Tooltip("CO2 at the start and at the end of the ride (%).")]
    public float co2Start = 0.5f, co2End = 8.2f;
    [Tooltip("From these values (%) the gauge turns orange, turns red, and starts to blink (with the alarm).")]
    public float orangeFrom = 5f, redFrom = 7f, alarmFrom = 8f;

    [Header("Where on the route (metres)")]
    [Tooltip("About where the ship speeds up again between the asteroids. The exact moment comes from FocusStops; CO2 waits just below 'Alarm From' until then.")]
    public float alarmDistance = 2409f;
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
    /// <summary>True from the moment CO2 reaches 'Alarm From'.</summary>
    public bool AlarmActive => alarmActive;

    private Look shown, from, target;
    private float colourTime = 1f, alarmStart, alarmAt = -1f;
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
        float endAt = length > 0f ? Mathf.Max(2f, length - endValuesBeforeEnd) : alarmDistance + 1f;
        oxygen = Mathf.Lerp(oxygenStart, oxygenEnd, distance / endAt);
        UpdateAlarmPoint(distance);
        co2 = alarmAt < 0f
            ? Mathf.Min(Mathf.Lerp(co2Start, alarmFrom, distance / Mathf.Max(1f, alarmDistance)), alarmFrom - 0.1f)
            : Mathf.Lerp(alarmFrom, co2End, Mathf.InverseLerp(alarmAt, endAt, distance));

        Show(oxygenGauge, oxygen, "0", ref lastOxygen);
        Show(co2Gauge, co2, "0.0", ref lastCo2);

        // Compare what you read on the screen, so "5.0%" is never still blue.
        float read = Mathf.Round(co2 * 10f) / 10f;
        SetLevel(read >= redFrom ? 2 : read >= orangeFrom ? 1 : 0);
        FadeColour();

        if (warningSign != null)
            warningSign.alpha = Mathf.MoveTowards(warningSign.alpha, level == 2 ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, colourFade));

        bool alarm = read >= alarmFrom;
        if (alarm && !alarmActive) alarmStart = Time.time;
        alarmActive = alarm;
        if (co2Group != null) co2Group.alpha = alarm ? Blink((Time.time - alarmStart) / Mathf.Max(0.35f, blinkPeriod)) : 1f;
    }

    // The alarm goes off when the ship speeds up again after the asteroids. Without that stop (or after a jump
    // past it) it goes off a little further on the route anyway.
    private void UpdateAlarmPoint(float distance)
    {
        if (distance < alarmDistance - 120f) { alarmAt = -1f; return; } // not there yet, or jumped back
        if (alarmAt >= 0f) return;
        bool speedingUp = focusStops != null && focusStops.InStop && !focusStops.SlowingOrGliding;
        if (speedingUp || distance > alarmDistance + 40f) alarmAt = distance;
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
