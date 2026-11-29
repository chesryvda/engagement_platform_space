using System.Reflection;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// Lets a teddy bear from the space debris float straight at the player during the debris slowdown zone,
/// bump against the cockpit windscreen and bounce away tumbling.
/// - At the start of the ride the bear is moved to a fixed spot among the debris (inside the zone where the ship
///   glides slowly), exactly where the windscreen in front of the player's face will pass. It hangs there,
///   bobbing gently, so it is already in place when you arrive.
/// - Once the slowdown stop is running and the ship is close, the bear drifts the last bit towards the windscreen.
/// - On contact it bounces off the glass (upwards and to the side) and keeps floating away, spinning.
/// Only the bear is moved. It reads RouteMover and FocusStops (the private "activeStop" field, through
/// reflection, like the other scripts do) and never changes them. Runs in LateUpdate, so it overrides the
/// slow tumble DebrisTumble gives the bear.
/// </summary>
public class TeddyWindshieldBump : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The teddy bear (leave empty to use this object).")]
    public Transform teddy;
    public RouteMover routeMover;
    public FocusStops focusStops;
    [Tooltip("The ship that carries the cockpit (RouteMover's ship).")]
    public Transform ship;
    [Tooltip("Name of the slowdown stop in FocusStops during which the bear comes in.")]
    public string stopName = "Ruimteafval";

    [Header("Where the bear waits")]
    [Tooltip("Place on the route (in metres) where the bear waits, straight ahead of the ship.")]
    public float waitDistanceOnRoute = 1162f;
    [Tooltip("Where the bear flies, in the ship's own space: x = sideways, y = height (eyes are at about 2.2 m).")]
    public Vector2 lane = new Vector2(0.10f, 2.45f);
    [Tooltip("Gentle up-and-down bobbing while it waits (metres).")]
    public float bobHeight = 0.15f;

    [Header("Coming in")]
    [Tooltip("When the ship is this close (metres ahead of the ship), the bear starts drifting towards it.")]
    public float approachStartDistance = 14f;
    [Tooltip("How fast the bear itself drifts towards the ship (m/s), on top of the ship's own speed.")]
    public float driftSpeed = 1.2f;

    [Header("Windscreen (in the ship's own space)")]
    [Tooltip("A point on the outside of the windscreen, straight in front of the player's eyes.")]
    public Vector3 glassPoint = new Vector3(0.10f, 2.21f, 1.11f);
    [Tooltip("Outward direction of the windscreen at that point.")]
    public Vector3 glassNormal = new Vector3(0f, 0.89f, 0.45f);
    [Tooltip("Distance from the bear's middle to its belly, used to detect contact with the glass.")]
    public float teddyRadius = 0.5f;

    [Header("Bounce (speeds relative to the ship, for a normal bump of about 4 m/s)")]
    [Tooltip("How fast it bounces back forward, away from the player (m/s). Keeps it in view.")]
    public float bounceForward = 1.6f;
    [Tooltip("How fast it rises after the bump (m/s).")]
    public float bounceUp = 0.9f;
    [Tooltip("How fast it drifts sideways after the bump (m/s), so it clears the ship's path.")]
    public float pushSideways = 0.7f;
    [Tooltip("Spin right after the bump (degrees per second); it slowly calms down.")]
    public float bumpSpin = 140f;

    [Header("Sound")]
    [Tooltip("Played on the windscreen when the bear bumps into it (A_S3TeddyWindowThump, CC BY-NC 4.0, BristolStories).")]
    public AudioClip bumpSound;
    [Range(0f, 1f)] public float bumpVolume = 1f;
    [Tooltip("Briefly lower the music and ambience during the bump (ExperienceAudio's own ducking), so the short thump isn't drowned out by the alarm and the music of the debris zone.")]
    public bool duckOthers = true;
    [Tooltip("How long the music and ambience stay lower (seconds).")]
    public float duckTime = 1f;

    private float unduckAt = -1f;
    enum Phase { Waiting, Approaching, Bounced }

    [Header("Live (read only)")]
    [SerializeField] private Phase phase = Phase.Waiting;

    private FieldInfo activeStopField;
    private Vector3 centerLocal;       // the bear's visual middle, in its own space
    private Vector3 center;            // the bear's middle in the world
    private Quaternion rotation;
    private Vector3 velocity;          // world velocity of the bear
    private Vector3 spinAxis;
    private float spinSpeed;
    private Vector3 waitPoint, waitRoutePos;
    private bool waitPlaced;
    private Vector3 eyeLocal, sightLocal;  // line of sight to the bear while it comes in (ship's own space)
    private float sightDistance;
    private Vector3 lastShipPos;
    private float approachSpeed;
    private Vector3 shipVelocity;
    private float bobTime;

    void Start()
    {
        if (teddy == null) teddy = transform;
        if (ship == null && routeMover != null) ship = routeMover.ship;
        activeStopField = typeof(FocusStops).GetField("activeStop", BindingFlags.NonPublic | BindingFlags.Instance);

        var renderers = teddy.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        centerLocal = teddy.InverseTransformPoint(b.center);
        rotation = teddy.rotation;

        // Wait straight ahead on the route, in the lane in front of the windscreen.
        var route = routeMover.route;
        float length = route.CalculateLength();
        route.Evaluate(Mathf.Clamp01(waitDistanceOnRoute / length), out float3 pos, out float3 tangent, out float3 up);
        Quaternion frame = Quaternion.LookRotation((Vector3)tangent, (Vector3)up);
        waitRoutePos = (Vector3)pos;
        waitPoint = waitRoutePos + frame * new Vector3(lane.x, lane.y, 0f); // refined on the first frame (ship heading)
        center = waitPoint;

        var random = new System.Random(11);
        spinAxis = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized;
        spinSpeed = 8f;
        lastShipPos = ship.position;
        Apply();
    }

    void LateUpdate()
    {
        // Bring the music and ambience back up after the bump.
        if (unduckAt >= 0f && Time.time >= unduckAt)
        {
            unduckAt = -1f;
            if (ExperienceAudio.Instance != null) ExperienceAudio.Instance.SetLisaSpeaking(false);
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        shipVelocity = (ship.position - lastShipPos) / dt;
        if (shipVelocity.magnitude > 200f) shipVelocity = Vector3.zero; // ignore jumps (e.g. testing)
        lastShipPos = ship.position;

        Vector3 n = ship.TransformDirection(glassNormal.normalized);
        Vector3 local = ship.InverseTransformPoint(center);

        switch (phase)
        {
            case Phase.Waiting:
                bobTime += dt;
                // The bear hangs still among the debris (fixed in the world, only bobbing gently), at the spot the
                // ship's windscreen will pass through. So it is already in place before you arrive and doesn't
                // slide past the debris around it.
                if (!waitPlaced)
                {
                    // On the line the ship flies along, through the spot just in front of the player's face. A still
                    // object on your own flight line stays on one spot in your view, so the bear never drifts sideways
                    // (the ship keeps a fixed heading, so that spot is the route point + that heading).
                    waitPlaced = true;
                    waitPoint = waitRoutePos + ship.rotation * new Vector3(lane.x, lane.y, glassPoint.z + teddyRadius);
                }
                center = waitPoint + ship.up * (Mathf.Sin(bobTime * 0.8f) * bobHeight);
                velocity = Vector3.zero;
                float ahead = ship.InverseTransformPoint(center).z;
                if (ahead <= approachStartDistance && (InStop() || ahead <= approachStartDistance * 0.5f))
                {
                    // From here on it comes straight down the player's line of sight (in the ship's own space).
                    Camera cam = Camera.main;
                    eyeLocal = cam != null ? ship.InverseTransformPoint(cam.transform.position) : new Vector3(lane.x, 2.2f, 0f);
                    Vector3 toBear = ship.InverseTransformPoint(center) - eyeLocal;
                    sightDistance = toBear.magnitude;
                    sightLocal = toBear / Mathf.Max(0.001f, sightDistance);
                    phase = Phase.Approaching;
                    spinSpeed = 15f;
                }
                break;

            case Phase.Approaching:
                // Comes straight at the player's eyes along the line of sight it had when it started coming in, at
                // the ship's own forward speed plus its drift. So in your view it only grows, never moves sideways.
                approachSpeed = Mathf.MoveTowards(approachSpeed, driftSpeed, 2f * dt);
                Vector3 sightWorld = ship.TransformDirection(sightLocal);
                float closing = Mathf.Max(0f, -Vector3.Dot(shipVelocity, -sightWorld)) + approachSpeed;
                Vector3 before = center;
                sightDistance -= closing * dt;
                center = ship.TransformPoint(eyeLocal + sightLocal * sightDistance);
                velocity = (center - before) / dt;

                // Contact with the windscreen: the bear's belly reaches the glass.
                float gap = Vector3.Dot(center - ship.TransformPoint(glassPoint), n);
                if (gap <= teddyRadius && ship.InverseTransformPoint(center).z < glassPoint.z + 1.5f)
                {
                    center += n * (teddyRadius - gap); // no sinking into the glass
                    Bounce(n);
                }
                break;

            case Phase.Bounced:
                center += velocity * dt;
                spinSpeed = Mathf.MoveTowards(spinSpeed, 35f, 30f * dt);
                // Never let the ship catch up with it again: keep it out of the glass.
                float again = Vector3.Dot(center - ship.TransformPoint(glassPoint), n);
                Vector3 l = ship.InverseTransformPoint(center);
                if (again < teddyRadius && Mathf.Abs(l.x) < 2f && l.z > -3f && l.z < glassPoint.z + 1.5f)
                {
                    center += n * (teddyRadius - again);
                    Vector3 rel = velocity - shipVelocity;
                    if (Vector3.Dot(rel, n) < 0f) velocity -= Vector3.Dot(rel, n) * n;
                }
                break;
        }

        rotation = Quaternion.AngleAxis(spinSpeed * dt, spinAxis) * rotation;
        Apply();
    }

    // Bounce off the glass. A true mirror bounce off the sloped windscreen would throw the bear backwards over
    // the player's head and out of sight, so it bounces forward (away from the player), up and to the side,
    // harder when it hit harder. Speeds are relative to the ship, so the ship never runs into it again.
    private void Bounce(Vector3 n)
    {
        float impact = Mathf.Max(0f, -Vector3.Dot(velocity - shipVelocity, n.normalized) / 0.45f); // ~ closing speed
        float strength = Mathf.Clamp(impact / 4f, 0.6f, 1.8f);
        Vector3 rel = ship.forward * bounceForward * strength
                    + ship.up * bounceUp * strength
                    + ship.right * pushSideways;
        velocity = shipVelocity + rel;

        // Thump on the glass, from the spot in front of the player's face (Effects volume).
        if (bumpSound != null && ExperienceAudio.Instance != null)
        {
            ExperienceAudio.Instance.Play3D(bumpSound, AudioCategory.Effects, ship, glassPoint, bumpVolume, 1f, 1f, 15f);
            if (duckOthers)
            {
                ExperienceAudio.Instance.SetLisaSpeaking(true); // music + ambience duck (ExperienceAudio's Lisa ducking)
                unduckAt = Time.time + duckTime;
            }
        }

        spinAxis = Vector3.Cross(n, rel).normalized;
        if (spinAxis.sqrMagnitude < 0.01f) spinAxis = ship.right;
        spinSpeed = bumpSpin;
        phase = Phase.Bounced;
    }

    private bool InStop()
    {
        if (focusStops == null || activeStopField == null) return false;
        return (string)activeStopField.GetValue(focusStops) == stopName;
    }

    // Put the bear so that its visual middle sits at "center".
    private void Apply()
    {
        teddy.rotation = rotation;
        Vector3 offset = teddy.TransformPoint(centerLocal) - teddy.position;
        teddy.position = center - offset;
    }
}
