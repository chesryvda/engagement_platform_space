using UnityEngine;

/// <summary>
/// The sound of bad air in the cabin (too little oxygen, too much CO2), the reason the astronaut passes out at the end.
/// - Right after the first stone has hit the windscreen (TelemetryScreen.AlarmActive) a double beep sounds every
///   second, together with the blinking gauge, and you start to hear the astronaut breathe: first quiet and a bit
///   faster and faster (stress), then louder and slower, gasping for air (too little oxygen).
/// - When the ship speeds up again between the asteroids, the heart starts pounding, faster and faster.
/// - While the eyes fall shut (FallAsleepOutro) everything sounds duller and further away, like losing consciousness.
///   The heart slows down and is the last thing you hear; once everything is black it is silent.
/// - If FallAsleepOutro has a yawn, the breathing pauses for it.
/// Only reads TelemetryScreen and FallAsleepOutro; plays through ExperienceAudio, like every other sound.
/// </summary>
public class Co2Alarm : MonoBehaviour
{
    [Header("References")]
    public TelemetryScreen telemetry;
    public FallAsleepOutro outro;

    [Header("Alarm")]
    [Tooltip("Double beep, a loop of exactly as long as one blink on the screen.")]
    public AudioClip alarmLoop;
    [Range(0f, 1f)] public float alarmVolume = 0.4f;
    [Tooltip("From the alarm on, the music and ambience step back (ExperienceAudio's ducking), so you hear the alarm, breathing and heart clearly.")]
    public bool quietMusic = true;

    [Header("Breathing")]
    public AudioClip breathingLoop;
    [Range(0f, 1f)] public float breathingVolume = 0.6f;
    [Tooltip("Part of the time until the second blink in which the breathing is still quiet and speeds up. After that it gets louder and slower.")]
    [Range(0.1f, 0.9f)] public float breathingQuietPart = 0.45f;
    [Tooltip("How loud the breathing is at the start, and at the end of that quiet part (parts of its full volume).")]
    [Range(0f, 1f)] public float breathingStart = 0.05f, breathingQuiet = 0.3f;
    [Tooltip("Speed of the breathing (1 = as recorded): at the start, at the end of the quiet part, and when gasping for air.")]
    public float breathingCalm = 0.95f, breathingFast = 1.25f, breathingGasping = 0.78f;

    [Header("Heartbeat")]
    [Tooltip("One heartbeat (lub-dub) as a loop.")]
    public AudioClip heartLoop;
    [Range(0f, 1f)] public float heartVolume = 0.6f;
    [Tooltip("Seconds the heart takes to fade in, from the moment the ship speeds up again.")]
    public float heartFadeIn = 1f;
    [Tooltip("Speed of the heart (1 = as recorded, 80 beats per minute): at the start, during the alarm, and just before you are gone.")]
    public float heartCalm = 1f, heartPounding = 1.4f, heartFading = 0.75f;

    [Header("Passing out")]
    [Tooltip("How dull the sound gets just before it is gone (Hz). Lower = duller.")]
    public float dullestCutoff = 350f;

    private ExperienceAudio.Voice alarm, breathing, heart;
    private AudioLowPassFilter alarmFilter, breathingFilter;
    private float heartSince;
    private bool done;

    // When the astronaut breathes out in A_S6HeavyBreathLoop (seconds in the clip: from, to).
    private static readonly Vector2[] Exhales = { new Vector2(0.95f, 1.95f), new Vector2(3.02f, 3.99f), new Vector2(5.14f, 6.19f) };
    private float effort;

    /// <summary>How hard the astronaut breathes out right now: 0 = not (breathing in), 1 = gasping. GlassFog follows it.</summary>
    public float Exhale
    {
        get
        {
            if (breathing == null || !breathing.IsAlive) return 0f;
            float t = breathing.Source.time;
            foreach (var e in Exhales) if (t >= e.x && t <= e.y) return Mathf.Lerp(0.5f, 1f, effort);
            return 0f;
        }
    }

    void LateUpdate()
    {
        var audioSystem = ExperienceAudio.Instance;
        if (done || audioSystem == null || telemetry == null) return;

        float asleep = outro != null ? outro.AsleepAmount : 0f;
        if (asleep >= 1f)
        {
            done = true;
            if (alarm != null) alarm.Stop(0.1f);
            if (quietMusic) audioSystem.SetLisaSpeaking(false);
            if (breathing != null) breathing.Stop(0.1f);
            if (heart != null) heart.Stop(0.1f);
            return;
        }

        bool speedingUp = telemetry.AlarmActive && (telemetry.focusStops == null || !telemetry.focusStops.SlowingOrGliding);
        if (breathing == null && breathingLoop != null && telemetry.AlarmActive)
        {
            breathing = Begin(audioSystem, breathingLoop, 0f, out breathingFilter);
        }
        if (heart == null && heartLoop != null && speedingUp)
        {
            heartSince = Time.time;
            heart = audioSystem.Loop(heartLoop, AudioCategory.Effects, 0f, null, false, 5f, 100f, heartCalm);
        }
        if (alarm == null && alarmLoop != null && telemetry.AlarmActive)
            alarm = Begin(audioSystem, alarmLoop, alarmVolume, out alarmFilter);

        // Further and further away: first mostly duller, then also softer.
        float cutoff = 22000f * Mathf.Pow(dullestCutoff / 22000f, Mathf.Sqrt(asleep));
        float volume = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, asleep));

        if (alarm != null && alarm.IsAlive)
        {
            alarm.FadeTo(alarmVolume * volume, 0.1f);
            if (quietMusic) audioSystem.SetLisaSpeaking(true);
            alarmFilter.cutoffFrequency = cutoff;
        }
        if (heart != null && heart.IsAlive)
        {
            // Stays longer than the rest: it only fades in the last part.
            float last = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, asleep));
            float fadeIn = Mathf.SmoothStep(0f, 1f, (Time.time - heartSince) / Mathf.Max(0.01f, heartFadeIn));
            heart.FadeTo(heartVolume * fadeIn * last, 0.2f);
            heart.Source.pitch = Mathf.MoveTowards(heart.Source.pitch, Mathf.Lerp(heartPounding, heartFading, asleep), 0.2f * Time.deltaTime);
        }
        if (breathing != null && breathing.IsAlive)
        {
            float gone = telemetry.Distress;
            float quiet = Mathf.SmoothStep(0f, 1f, gone / breathingQuietPart);
            float gasp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(breathingQuietPart, 0.9f, gone));
            float loud = Mathf.Lerp(Mathf.Lerp(breathingStart, breathingQuiet, quiet), 1f, gasp);
            effort = loud;
            breathing.Source.pitch = Mathf.Lerp(Mathf.Lerp(breathingCalm, breathingFast, quiet), breathingGasping, gasp);
            bool yawning = outro != null && outro.SleepSoundPlaying;
            breathing.FadeTo(yawning ? 0f : breathingVolume * loud * volume, 0.4f);
            breathingFilter.cutoffFrequency = cutoff;
        }
    }

    private static ExperienceAudio.Voice Begin(ExperienceAudio audioSystem, AudioClip clip, float level, out AudioLowPassFilter filter)
    {
        var voice = audioSystem.Loop(clip, AudioCategory.Effects, level);
        filter = voice.Source.gameObject.AddComponent<AudioLowPassFilter>();
        filter.cutoffFrequency = 22000f;
        return voice;
    }
}
