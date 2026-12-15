using UnityEngine;

/// <summary>
/// The ship's engine, driven by how fast the ship really goes (ShipSpeed.CurrentSpeed), so it also gets
/// quiet during the slow zones and winds down at the moon.
/// - Before the first pedal: an idle engine that sputters (an invitation to start pedaling).
/// - First pedal (the ride starts): the startup sound, then the engine layers fade in.
/// - Speed: low and high loops crossfade, pitch and sub rumble rise with speed. At top speed a soft
///   limiter tone joins.
/// - Throttle: pedaling harder revs the engine (higher pitch, more high layer and rumble); easing off makes
///   it drop lower and quieter. So you hear right away that your pedaling does something.
/// - Slow zones: the ship brakes and glides, so the engine winds down (spool-down sound, engine almost
///   silent, pitch drops). When the ship starts to speed up again the engine starts up (startup sound)
///   and comes back. That is how you hear a slow zone begin and end.
/// - Arrival at the moon: the spool-down sound and the engine fades out. RouteAudio can start this a few
///   seconds early by calling SpoolDown.
/// The engine sits behind the seat (in the ship's axes), so you hear it behind you.
/// Needs an ExperienceAudio in the scene.
/// </summary>
[DefaultExecutionOrder(50)]
public class EngineAudio : MonoBehaviour
{
    [Header("References")]
    public RouteMover routeMover;
    public ShipSpeed shipSpeed;
    [Tooltip("Tells when the ship brakes and glides for an object.")]
    public FocusStops focusStops;
    [Tooltip("The ship. The engine sound is placed in this object's axes.")]
    public Transform ship;

    [Header("Clips")]
    public AudioClip idleLoop;
    public AudioClip lowLoop;
    public AudioClip highLoop;
    public AudioClip subRumbleLoop;
    public AudioClip limiterLoop;
    public AudioClip startup;
    public AudioClip spooldown;

    [Header("Feel")]
    [Tooltip("Where the engine sits, relative to the ship (x = right, y = up, z = ahead). Negative z = behind you.")]
    public Vector3 engineOffset = new Vector3(0f, 0.3f, -2.5f);
    [Tooltip("Engine pitch at the slowest and at the fastest speed.")]
    public Vector2 pitchRange = new Vector2(0.8f, 1.3f);
    [Tooltip("How loud the engine is while crawling at an object (full speed = 1).")]
    [Range(0f, 1f)] public float crawlLevel = 0.35f;
    [Tooltip("How loud the limiter tone is at top speed.")]
    [Range(0f, 1f)] public float limiterMaxLevel = 0.5f;
    [Tooltip("Speed that counts as full speed, in m/s. 0 = the fastest speed in the route.")]
    public float fullSpeed = 0f;
    [Tooltip("Seconds the engine layers take to fade in after the startup sound.")]
    [Min(0.1f)] public float startupFade = 2.5f;

    [Header("Slow zones")]
    [Tooltip("How loud the engine is while the ship glides at an object (0 = silent).")]
    [Range(0f, 1f)] public float zoneEngineLevel = 0.08f;
    [Tooltip("Engine pitch while it is wound down, as a fraction of normal.")]
    [Range(0.3f, 1f)] public float zonePitch = 0.7f;
    [Tooltip("Seconds the engine takes to wind down when the zone starts.")]
    [Min(0.1f)] public float windDownTime = 2.5f;
    [Tooltip("Seconds the engine takes to come back when the ship speeds up again.")]
    [Min(0.1f)] public float windUpTime = 1.5f;
    [Tooltip("Loudness of the slow-down sound when you enter a slow zone slowly (x) and at full speed (y). " +
             "More speed to lose = a bigger slow-down sound.")]
    public Vector2 spooldownLevelRange = new Vector2(0.45f, 1f);
    [Tooltip("Start the slow-down sound at the pitch the engine has at that moment, so it follows on from the engine " +
             "(also when it is revving) instead of jumping to its own pitch.")]
    public bool spooldownFollowsEnginePitch = true;
    [Tooltip("Lowest and highest pitch the slow-down sound may get when it follows the engine.")]
    public Vector2 spooldownPitchLimits = new Vector2(0.8f, 1.35f);

    [Header("Throttle (speeding up / slowing down)")]
    [Tooltip("Acceleration (m/s per second) that counts as 'full throttle'. 0 = ShipSpeed's acceleration.")]
    public float referenceAcceleration = 0f;
    [Tooltip("Extra pitch while speeding up at full throttle (0.12 = 12% higher), like revving.")]
    [Range(0f, 0.4f)] public float throttlePitchBoost = 0.12f;
    [Tooltip("Extra loudness while speeding up (only audible below full speed, the engine is already at max there).")]
    [Range(0f, 0.5f)] public float throttleLoudnessBoost = 0.25f;
    [Tooltip("How far the low/high mix shifts towards the high layer while speeding up.")]
    [Range(0f, 0.5f)] public float throttleHighShift = 0.25f;
    [Tooltip("Extra sub rumble while speeding up.")]
    [Range(0f, 1f)] public float throttleRumbleBoost = 0.4f;
    [Tooltip("Lower pitch while slowing down at full rate (0.08 = 8% lower).")]
    [Range(0f, 0.3f)] public float coastPitchDrop = 0.08f;
    [Tooltip("Quieter while slowing down at full rate (0.2 = 20% quieter).")]
    [Range(0f, 0.5f)] public float coastLoudnessDrop = 0.2f;
    [Tooltip("Seconds the throttle sound takes to come in when you pedal harder.")]
    [Min(0.01f)] public float throttleAttack = 0.2f;
    [Tooltip("Seconds the throttle sound takes to fade when the speed settles.")]
    [Min(0.01f)] public float throttleRelease = 0.7f;

    [Header("Live (read only)")]
    [Tooltip("-1 = slowing down at full rate, 0 = steady speed, 1 = full throttle.")]
    [SerializeField, Range(-1f, 1f)] private float throttle;
    [SerializeField] private float speedNorm;
    [SerializeField] private string state = "idle";
    [Tooltip("How the last slow-down sound was played.")]
    [SerializeField] private string lastSpooldown = "";

    private ExperienceAudio audioSystem;
    private ExperienceAudio.Voice idle, low, high, sub, limiter;
    private bool started, arrived, wasSlow;
    private float ramp;     // 0 = engine layers silent, 1 = fully in
    private float zoneRamp = 1f; // 1 = engine running, 0 = wound down for a slow zone
    private float smoothed; // speed 0-1, smoothed a little more
    private float lastSpeed = -1f;
    private float lastEnginePitch = -1f;
    private float slowestRideSpeed;   // slowest pedaling speed in the route (m/s)

    void Start()
    {
        audioSystem = ExperienceAudio.Instance;
        if (audioSystem == null)
        {
            Debug.LogError("EngineAudio: there is no ExperienceAudio in the scene.");
            enabled = false;
            return;
        }

        if (fullSpeed <= 0f && routeMover != null)
            foreach (var segment in routeMover.segments)
                fullSpeed = Mathf.Max(fullSpeed, segment.maxSpeed);
        if (fullSpeed <= 0f) fullSpeed = 60f;

        slowestRideSpeed = fullSpeed;
        if (routeMover != null)
            foreach (var segment in routeMover.segments)
                slowestRideSpeed = Mathf.Min(slowestRideSpeed, segment.minSpeed);
        if (slowestRideSpeed >= fullSpeed) slowestRideSpeed = 0f;

        idle = EngineLoop(idleLoop, 1f);
        low = EngineLoop(lowLoop, 0f);
        high = EngineLoop(highLoop, 0f);
        sub = EngineLoop(subRumbleLoop, 0f);
        limiter = EngineLoop(limiterLoop, 0f);
    }

    private ExperienceAudio.Voice EngineLoop(AudioClip clip, float level)
    {
        if (clip == null) return null;
        var voice = audioSystem.Loop(clip, AudioCategory.Engine, level, ship, true, 3f, 40f);
        if (voice != null && ship != null) voice.Source.transform.localPosition = engineOffset;
        return voice;
    }

    private void PlayOnce(AudioClip clip, float level, float pitch = 1f)
    {
        if (clip == null) return;
        audioSystem.Play3D(clip, AudioCategory.Engine, ship, engineOffset, level, pitch, 3f, 40f);
    }

    void Update()
    {
        bool rideOn = routeMover != null && routeMover.enabled;
        bool atEnd = routeMover != null && routeMover.RouteLength > 0f && routeMover.Distance >= routeMover.RouteLength - 0.5f;

        // First pedal: startup sound, idle fades away, engine layers fade in.
        if (rideOn && !started)
        {
            started = true;
            PlayOnce(startup, 1f);
            if (idle != null) idle.Stop(2f);
        }

        // Arrived: spool down (RouteAudio may already have asked for it a few seconds earlier).
        if (atEnd) SpoolDown();

        // Slow zone: the ship brakes and glides, so the engine winds down; when it speeds up again it starts up.
        bool slow = started && !arrived && focusStops != null && focusStops.SlowingOrGliding;
        if (slow && !wasSlow)
        {
            // How fast were you going when the slow-down started? Faster = louder (and higher) slow-down sound.
            // Measured over the route's own speed band (slowest pedaling .. full speed), so the difference is audible.
            float entrySpeed = shipSpeed != null ? Mathf.InverseLerp(slowestRideSpeed, fullSpeed, shipSpeed.CurrentSpeed) : 1f;
            float spoolLevel = Mathf.Lerp(spooldownLevelRange.x, spooldownLevelRange.y, entrySpeed);
            float spoolPitch = spooldownFollowsEnginePitch && lastEnginePitch > 0f
                ? Mathf.Clamp(lastEnginePitch, spooldownPitchLimits.x, spooldownPitchLimits.y) : 1f;
            PlayOnce(spooldown, spoolLevel, spoolPitch);
            lastSpooldown = string.Format("speed {0:0}% -> level {1:0.00}, pitch {2:0.00}", entrySpeed * 100f, spoolLevel, spoolPitch);
        }
        else if (!slow && wasSlow && !arrived) PlayOnce(startup, 0.9f);
        wasSlow = slow;
        zoneRamp = Mathf.MoveTowards(zoneRamp, slow ? 0f : 1f, Time.deltaTime / (slow ? windDownTime : windUpTime));
        float zoneLevel = Mathf.Lerp(zoneEngineLevel, 1f, zoneRamp);
        float zonePitchMix = Mathf.Lerp(zonePitch, 1f, zoneRamp);

        float rampTarget = started && !arrived ? 1f : 0f;
        float rampSeconds = arrived && spooldown != null ? spooldown.length : startupFade;
        ramp = Mathf.MoveTowards(ramp, rampTarget, Time.deltaTime / rampSeconds);

        float speed = shipSpeed != null ? shipSpeed.CurrentSpeed : 0f;
        speedNorm = Mathf.Clamp01(speed / fullSpeed);
        smoothed = Mathf.Lerp(smoothed, speedNorm, 4f * Time.deltaTime);

        // Throttle: is the ship speeding up or slowing down? -1..1, smoothed. Only while riding normally
        // (in a slow zone FocusStops drives the speed and the engine has its own wind-down).
        float dt = Time.deltaTime;
        float throttleTarget = 0f;
        if (started && !arrived && !slow && lastSpeed >= 0f && dt > 0f)
        {
            float reference = referenceAcceleration > 0f ? referenceAcceleration
                            : shipSpeed != null ? Mathf.Max(0.1f, shipSpeed.acceleration) : 8f;
            throttleTarget = Mathf.Clamp((speed - lastSpeed) / dt / reference, -1f, 1f);
        }
        lastSpeed = speed;
        float throttleTime = Mathf.Abs(throttleTarget) > Mathf.Abs(throttle) ? throttleAttack : throttleRelease;
        throttle = Mathf.Lerp(throttle, throttleTarget, 1f - Mathf.Exp(-dt / throttleTime));
        float up = Mathf.Max(throttle, 0f);
        float down = Mathf.Max(-throttle, 0f);

        // Low and high crossfade (equal power), pitch and sub rumble follow the speed.
        // Speeding up: higher pitch, more high layer, more rumble. Slowing down: lower and quieter.
        float blend = Mathf.Clamp01(Mathf.InverseLerp(0.25f, 0.85f, smoothed) + throttleHighShift * up);
        float lowMix = Mathf.Cos(blend * Mathf.PI * 0.5f);
        float highMix = Mathf.Sin(blend * Mathf.PI * 0.5f);
        float throttleLevel = (1f + throttleLoudnessBoost * up) * (1f - coastLoudnessDrop * down);
        float loudness = Mathf.Lerp(crawlLevel, 1f, smoothed) * ramp * zoneLevel * throttleLevel;
        float pitch = Mathf.Lerp(pitchRange.x, pitchRange.y, smoothed) * zonePitchMix
                    * (1f + throttlePitchBoost * up - coastPitchDrop * down);

        lastEnginePitch = pitch;
        SetLayer(low, lowMix * loudness, pitch);
        SetLayer(high, highMix * loudness, pitch);
        SetLayer(sub, Mathf.Lerp(0.25f, 1f, smoothed) * (1f + throttleRumbleBoost * up) * (1f - coastLoudnessDrop * down)
                      * ramp * zoneLevel, pitch);
        SetLayer(limiter, Mathf.InverseLerp(0.9f, 1f, smoothed) * limiterMaxLevel * ramp * zoneLevel, 1f);

        state = arrived ? "spooled down" : slow ? "wound down (slow zone)" : started ? "running" : "idle";
    }

    /// <summary>The engine winds down for good (the ship is arriving at the moon). Safe to call more than once.</summary>
    public void SpoolDown()
    {
        if (!started || arrived) return;
        arrived = true;
        PlayOnce(spooldown, 1f);
    }

    private static void SetLayer(ExperienceAudio.Voice voice, float level, float pitch)
    {
        if (voice == null || !voice.IsAlive) return;
        voice.Set(level);
        voice.Source.pitch = pitch;
    }
}
