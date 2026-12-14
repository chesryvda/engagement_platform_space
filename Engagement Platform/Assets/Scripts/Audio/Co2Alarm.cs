using UnityEngine;

/// <summary>
/// The sound of too much CO2 in the cabin, the reason the astronaut passes out at the end.
/// - From "Breathing From" % the astronaut starts to breathe heavily in the helmet, louder towards the alarm.
/// - From 8 % (TelemetryScreen.AlarmActive) a double beep sounds every second, together with the blinking gauge.
/// - While the eyes fall shut (FallAsleepOutro) both sound duller and further away, like losing consciousness,
///   and they are silent once everything is black.
/// - The breathing holds its breath during the yawn, so the astronaut never does both at once.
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

    [Header("Breathing")]
    public AudioClip breathingLoop;
    [Range(0f, 1f)] public float breathingVolume = 0.6f;
    [Tooltip("CO2 (%) from which you start to hear the breathing. It is at full volume when the alarm starts.")]
    public float breathingFrom = 7.7f;

    [Header("Passing out")]
    [Tooltip("How dull the sound gets just before it is gone (Hz). Lower = duller.")]
    public float dullestCutoff = 350f;

    private ExperienceAudio.Voice alarm, breathing;
    private AudioLowPassFilter alarmFilter, breathingFilter;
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
            if (breathing != null) breathing.Stop(0.1f);
            return;
        }

        if (breathing == null && breathingLoop != null && telemetry.Co2Percent >= breathingFrom)
            breathing = Begin(audioSystem, breathingLoop, 0f, out breathingFilter);
        if (alarm == null && alarmLoop != null && telemetry.AlarmActive)
            alarm = Begin(audioSystem, alarmLoop, alarmVolume, out alarmFilter);

        // Further and further away: first mostly duller, then also softer.
        float cutoff = 22000f * Mathf.Pow(dullestCutoff / 22000f, Mathf.Sqrt(asleep));
        float volume = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, asleep));

        if (alarm != null && alarm.IsAlive)
        {
            alarm.FadeTo(alarmVolume * volume, 0.1f);
            alarmFilter.cutoffFrequency = cutoff;
        }
        if (breathing != null && breathing.IsAlive)
        {
            float effort = Mathf.InverseLerp(breathingFrom, telemetry.alarmFrom, telemetry.Co2Percent);
            bool yawning = outro != null && outro.SleepSoundPlaying;
            breathing.FadeTo(yawning ? 0f : breathingVolume * Mathf.Lerp(0.25f, 1f, effort) * volume, 0.4f);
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
