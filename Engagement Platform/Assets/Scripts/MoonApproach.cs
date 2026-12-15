using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes the Moon grow on the sky gradually during the whole ride, so you feel you are getting closer and closer.
///
/// Why: with real distances the Moon hardly grows for most of the ride (6.8 degrees at the start, only 12.8 halfway)
/// and only balloons in the last few hundred metres. This script scales the Moon (and its glow) around its centre so
/// its size on the sky grows by the same percentage for every metre you fly:
/// - One even curve over the whole route: no pauses, no switches, no sudden jumps.
/// - It follows the distance flown, not time: pedal harder and the Moon grows faster. In a slow zone you fly slowly,
///   so it hardly grows there, by itself and gradually.
/// - You choose how big it is at the start and how big it is when the asteroids begin; after that it keeps
///   growing at the same pace until the end.
/// - In VR, for things further than a few hundred metres, your eyes give no depth information any more: the brain
///   judges distance from size and how fast it grows. That is why scaling looks the same as really coming closer.
/// Only runs in Play mode; the scene itself is not changed.
/// </summary>
[DefaultExecutionOrder(100)] // after RouteMover has moved the ship this frame
public class MoonApproach : MonoBehaviour
{
    [Header("References")]
    public RouteMover routeMover;
    [Tooltip("Where you look from. Empty = the ship of the RouteMover.")]
    public Transform viewpoint;
    [Tooltip("The Moon ball. Its centre and size are measured from this renderer.")]
    public Renderer moon;
    [Tooltip("Other objects that grow along with the Moon (e.g. MoonGlow).")]
    public List<Transform> alsoScale = new List<Transform>();

    [Header("Growth")]
    [Tooltip("0 = real sizes (no effect), 1 = the growth below. In between = a mix.")]
    [Range(0f, 1f)] public float strength = 1f;
    [Tooltip("Size of the Moon on the sky at the start, in degrees. Its real size there is 6.8.")]
    [Min(0.5f)] public float startAngle = 5.4f;
    [Tooltip("Name of the route part where the Moon should already look close (the asteroids).")]
    public string closeAtSegment = "Asteroïden";
    [Tooltip("Size of the Moon on the sky (degrees) when that route part starts. Its real size there is about 29. " +
             "Bigger = it grows faster during the whole ride.")]
    [Min(0.5f)] public float closeAngle = 50f;

    [Header("Live (read only)")]
    [SerializeField, Range(0f, 1f)] private float progress;
    [SerializeField] private float angleOnSky;
    [SerializeField] private float realAngleOnSky;
    [SerializeField] private float scaleFactor = 1f;
    [Tooltip("How much bigger the Moon gets per 100 m flown, in percent.")]
    [SerializeField] private float growthPer100m;

    private struct Original { public Transform t; public Vector3 offset; public Vector3 scale; }
    private readonly List<Original> originals = new List<Original>();
    private Vector3 centre;
    private float radius;
    private float logStart;   // ln of the angle at the start
    private float logPerMetre; // how much ln(angle) grows per metre
    private bool ready;

    void Start()
    {
        if (routeMover == null) routeMover = FindFirstObjectByType<RouteMover>();
        if (viewpoint == null && routeMover != null) viewpoint = routeMover.ship;
        if (routeMover == null || routeMover.route == null || viewpoint == null || moon == null)
        {
            Debug.LogWarning("MoonApproach: assign the RouteMover and the Moon renderer.", this);
            enabled = false;
            return;
        }

        Bounds b = moon.bounds;
        centre = b.center;
        radius = (b.extents.x + b.extents.y + b.extents.z) / 3f;

        Remember(moon.transform);
        foreach (var t in alsoScale) if (t != null && t != moon.transform) Remember(t);

        // Where should it look close? At the start of the named route part (else at 80% of the route).
        float length = routeMover.route.CalculateLength();
        float closeAt = length * 0.8f;
        foreach (var segment in routeMover.segments)
            if (segment.name == closeAtSegment) { closeAt = segment.startDistance; break; }

        // Even growth: the same percentage per metre, from Start Angle to Close Angle at that point.
        logStart = Mathf.Log(startAngle);
        logPerMetre = (Mathf.Log(closeAngle) - logStart) / Mathf.Max(1f, closeAt);
        growthPer100m = (Mathf.Exp(logPerMetre * 100f) - 1f) * 100f;
        ready = true;
    }

    private void Remember(Transform t)
    {
        originals.Add(new Original { t = t, offset = t.position - centre, scale = t.localScale });
    }

    void LateUpdate()
    {
        if (!ready) return;

        float length = routeMover.RouteLength > 0f ? routeMover.RouteLength : routeMover.route.CalculateLength();
        float distance = Mathf.Clamp(routeMover.Distance, 0f, length);
        progress = distance / length;

        float viewDistance = Vector3.Distance(viewpoint.position, centre);
        realAngleOnSky = 2f * Mathf.Atan(radius / Mathf.Max(radius * 1.01f, viewDistance)) * Mathf.Rad2Deg;

        // The size it should have on the sky here, and how big the ball must be at its real distance to look that big.
        // (Kept below 170 degrees: a ball cannot look bigger than half the sky from outside.)
        float wanted = Mathf.Min(170f, Mathf.Exp(logStart + logPerMetre * distance));
        float wantedRadius = viewDistance * Mathf.Tan(wanted * 0.5f * Mathf.Deg2Rad);
        float k = Mathf.Lerp(1f, wantedRadius / radius, strength);
        // Never so big that the viewer would end up inside the ball (the real size is always allowed).
        k = Mathf.Clamp(k, 0.05f, Mathf.Max(1f, viewDistance * 0.9f / radius));
        scaleFactor = k;
        angleOnSky = 2f * Mathf.Atan(k * radius / Mathf.Max(1f, viewDistance)) * Mathf.Rad2Deg;

        foreach (var o in originals)
        {
            if (o.t == null) continue;
            o.t.position = centre + o.offset * k;
            o.t.localScale = o.scale * k;
        }
    }

    void OnDisable()
    {
        // Back to the real size when switched off.
        foreach (var o in originals)
        {
            if (o.t == null) continue;
            o.t.position = centre + o.offset;
            o.t.localScale = o.scale;
        }
    }
}
