using UnityEngine;

/// <summary>
/// The sound of too much CO2 in the cabin, the reason the astronaut passes out at the end.
/// - From "Heart From" % you hear the heart pounding, louder and faster towards the alarm.
/// - Once the ship has left the asteroids (the slow zone is over and it is back at full speed), the astronaut
///   starts to breathe heavily in the helmet.
/// - From 8 % (TelemetryScreen.AlarmActive) a double beep sounds every second, together with the blinking gauge.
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
    [Range(0f, 1f)] public float breathingVolume = 0.85f;
    [Tooltip("Seconds the breathing takes to fade in, from the moment the ship has sped up again after the asteroids.")]
    public float breathingFadeIn = 0.8f;

    [Header("Heartbeat")]
    [Tooltip("One heartbeat (lub-dub) as a loop.")]
    public AudioClip heartLoop;
    [Range(0f, 1f)] public float heartVolume = 0.6f;
    [Tooltip("CO2 (%) from which you start to hear the heart. It is at full volume when the alarm starts.")]
    [UnityEngine.Serialization.FormerlySerializedAs("breathingFrom")]
    public float heartFrom = 7.7f;
    [Tooltip("Speed of the heart (1 = as recorded, 80 beats per minute): at the start, during the alarm, and just before you are gone.")]
    public float heartCalm = 1f, heartPounding = 1.4f, heartFading = 0.75f;

    [Header("Passing out")]
    [Tooltip("How dull the sound gets just before it is gone (Hz). Lower = duller.")]
    public float dullestCutoff = 350f;

    private ExperienceAudio.Voice alarm, breathing, heart;
    private AudioLowPassFilter alarmFilter, breathingFilter;
    private float breathingSince;
    private bool done;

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

        bool leftAsteroids = telemetry.AlarmActive && (telemetry.focusStops == null || !telemetry.focusStops.InStop);
        if (breathing == null && breathingLoop != null && leftAsteroids)
        {
            breathingSince = Time.time;
            breathing = Begin(audioSystem, breathingLoop, 0f, out breathingFilter);
        }
        if (heart == null && heartLoop != null && telemetry.Co2Percent >= heartFrom)
            heart = audioSystem.Loop(heartLoop, AudioCategory.Effects, 0f);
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
        float effort = Mathf.InverseLerp(heartFrom, telemetry.alarmFrom, telemetry.Co2Percent);
        if (heart != null && heart.IsAlive)
        {
            // Stays longer than the rest: it only fades in the last part.
            float last = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, asleep));
            heart.FadeTo(heartVolume * Mathf.Lerp(0.3f, 1f, effort) * last, 0.4f);
            float speed = Mathf.Lerp(Mathf.Lerp(heartCalm, heartPounding, effort), heartFading, asleep);
            heart.Source.pitch = Mathf.MoveTowards(heart.Source.pitch, speed, 0.25f * Time.deltaTime);
        }
        if (breathing != null && breathing.IsAlive)
        {
            float fadeIn = Mathf.SmoothStep(0f, 1f, (Time.time - breathingSince) / Mathf.Max(0.01f, breathingFadeIn));
            bool yawning = outro != null && outro.SleepSoundPlaying;
            breathing.FadeTo(yawning ? 0f : breathingVolume * fadeIn * volume, 0.2f);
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
