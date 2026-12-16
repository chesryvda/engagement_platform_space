using System.Collections.Generic;
using System.Reflection;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// Two asteroids in the belt collide right in front of the ship during the asteroid slowdown:
/// one comes down from above, one comes up from below, they bump into each other on the route a little ahead
/// of the ship, bounce apart (up and down) and the ship glides through the opening between them.
/// - The collision is timed on the slowdown (FocusStops, stop "Asteroïden"): it happens "Impact After Crawl"
///   seconds after the ship has slowed down to its crawl speed, "Distance Ahead" metres in front of the ship.
///   That point is fixed on the route, so it is the same every ride, whatever the player's speed.
/// - At the bump chunks and gravel break off. A vertical bump throws them out sideways (a flat ring), so part
///   of it flies at the ship: a few chunks and some gravel tick against the windscreen and bounce off. A cloud
///   of dust spreads out and fades (lit by the Sun only, no air, so it just expands).
/// - After the bump the two rocks slowly calm down to the gentle drift of the rest of the belt and keep tumbling.
/// Only moves its own objects (the two rocks under "Rocks", and the chips/particles it makes itself). Reads
/// RouteMover and FocusStops (some private fields through reflection, like the other scripts) and never
/// changes them. No physics engine: everything is scripted, so nothing can ever hit the ship by accident.
/// </summary>
[DefaultExecutionOrder(60)]
public class AsteroidCollision : MonoBehaviour
{
    [Header("References")]
    public RouteMover routeMover;
    public FocusStops focusStops;
    [Tooltip("Name of the slowdown stop in FocusStops during which the collision happens.")]
    public string stopName = "Asteroïden";
    [Tooltip("The rock that comes down from above (its pivot is put in the middle of its mesh at runtime).")]
    public Transform topRock;
    [Tooltip("The rock that comes up from below.")]
    public Transform bottomRock;

    [Header("Where and when")]
    [Tooltip("Seconds after the ship reaches its crawl speed that the rocks hit each other.")]
    public float impactAfterCrawl = 2f;
    [Tooltip("How far in front of the ship (metres) the rocks hit each other.")]
    public float distanceAhead = 28f;
    [Tooltip("Height of the bump above the route (metres). The player's eyes are at about 2.2 m; a bit higher keeps the lower rock above the dashboard, so you see both.")]
    public float height = 5.7f;

    [Header("Rocks")]
    [Tooltip("Speed (m/s) of the top rock just before the bump. The lighter bottom rock comes in faster, so the two balance out (like real momentum).")]
    public float approachSpeed = 4.6f;
    [Tooltip("Slow drift (m/s) of the top rock towards the other one long before the bump, like the rest of the belt.")]
    public float driftSpeed = 0.35f;
    [Tooltip("The last seconds before the bump the rocks move at their full approach speed.")]
    public float fullSpeedTime = 3.5f;
    [Tooltip("Seconds over which they smoothly speed up from their drift to their approach speed (before the full-speed part).")]
    public float speedUpTime = 6f;
    [Tooltip("Furthest each rock is from the bump point (metres); further back in time they hardly move.")]
    public float maxGap = 45f;
    [Tooltip("Where the top rock comes from: tilt away from straight up (degrees): x = to the side, y = forward/back. Not 0, so it isn't too neat.")]
    public Vector2 topTilt = new Vector2(-27f, 15f);
    [Tooltip("Same for the bottom rock (tilt away from straight down).")]
    public Vector2 bottomTilt = new Vector2(19f, -11f);
    [Tooltip("The bottom rock speeds up later and more suddenly than the top one (part of the top rock's times).")]
    [Range(0.3f, 1f)] public float bottomTiming = 0.6f;
    [Tooltip("How much speed the rocks keep when they bounce back (0 = stick together, 1 = perfect bounce). Rock rubble bounces little.")]
    [Range(0f, 1f)] public float bounciness = 0.3f;
    [Tooltip("Speed (m/s) the rocks slowly calm down to after the bump, like the rest of the belt.")]
    public float settleSpeed = 0.25f;
    [Tooltip("How quickly they calm down (seconds, bigger = slower).")]
    public float settleTime = 7f;
    [Tooltip("Tumbling speed (degrees per second) before and long after the bump.")]
    public float spin = 4f;
    [Tooltip("Extra tumbling right after the bump (degrees per second); it calms down too.")]
    public float bumpSpin = 14f;

    [Header("Chunks that break off")]
    public List<Mesh> chunkMeshes = new List<Mesh>();
    public Material rockMaterial;
    public int chunkCount = 16;
    [Tooltip("How many of the chunks fly at the windscreen and bounce off it.")]
    public int chunksAtGlass = 3;
    [Tooltip("How many more of the chunks fly past the windscreen and hit the hull out of sight (where the oxygen tank is), with no further effect.")]
    public int chunksAtHull = 1;
    [Tooltip("Where those hit the hull, and the outward direction of the hull there (ship's own space). Default: the front right of the pod, just below the windscreen, hidden behind the dashboard.")]
    public Vector3 hullTarget = new Vector3(0.68f, 1.75f, 1.488f);
    public Vector3 hullNormal = new Vector3(0.82f, 0.41f, 0.41f);
    [Tooltip("Smallest distance (metres) between two cracks on the windscreen, so no two stones hit the same spot.")]
    public float crackSpacing = 0.16f;
    public Vector2 chunkSize = new Vector2(0.2f, 0.9f);
    public Vector2 chunkSpeed = new Vector2(3f, 8f);

    [Header("Gravel and dust")]
    public int gravelCount = 220;
    public Vector2 gravelSize = new Vector2(0.03f, 0.16f);
    public Vector2 gravelSpeed = new Vector2(2f, 9f);
    [Tooltip("Material for the dust cloud (M_AsteroidDust, URP Particles/Unlit).")]
    public Material dustMaterial;
    public int dustCount = 45;
    public Color dustColor = new Color(0.42f, 0.4f, 0.37f, 0.75f);

    [Header("Windscreen")]
    [Tooltip("The cockpit glass (CanopyGlass). Its exact shape is stored by 'Measure Rocks', so chunks hit the real glass.")]
    public MeshFilter canopyGlass;
    [Tooltip("For the gravel only: a point on the outside of the windscreen, in the ship's own space (same as the teddy bear).")]
    public Vector3 glassPoint = new Vector3(0.10f, 2.21f, 1.11f);
    public Vector3 glassNormal = new Vector3(0f, 0.89f, 0.45f);
    [Range(0f, 1f)] public float glassBounce = 0.35f;
    [Tooltip("Size of the chunks that hit the windscreen (metres): small stones, so they crack the glass instead of breaking it.")]
    public Vector2 glassChunkSize = new Vector2(0.07f, 0.16f);
    [Tooltip("Only aim at glass within this distance (metres) left/right of the middle, so the cracks are where you look.")]
    public float aimWidth = 0.4f;

    [Header("Cracks in the windscreen")]
    [Tooltip("Material for the round cracks (M_GlassCrack). Leave empty for no cracks.")]
    public Material crackMaterial;
    [Tooltip("Width of a crack (metres), random between the two.")]
    public Vector2 crackSize = new Vector2(0.17f, 0.27f);
    [Tooltip("From this viewing angle on the glass (degrees from straight on), a crack goes where you see the stone land instead of where it touches: at a grazing angle those are a few centimetres apart.")]
    [Range(30f, 89f)] public float seenFrom = 55f;

    [Header("Sound")]
    [Tooltip("The two rocks hitting each other (played at the bump point).")]
    public AudioClip bumpSound;
    [Range(0f, 1f)] public float bumpVolume = 1f;
    [Tooltip("A stone cracking the windscreen (played where it hits).")]
    public AudioClip crackSound;
    [Range(0f, 1f)] public float crackVolume = 0.8f;
    [Tooltip("Briefly lower the music and ambience around the bump (ExperienceAudio's own ducking), so the sounds are heard.")]
    public bool duckOthers = true;
    public float duckTime = 3f;

    [Header("Measured shapes (filled by 'Measure Rocks')")]
    [Tooltip("Points on each rock, in its own space. Filled in the Editor (right-click this component > Measure Rocks), because the meshes can't be read while playing.")]
    [SerializeField] private Vector3[] topShape;
    [SerializeField] private Vector3[] bottomShape;
    [Tooltip("Triangles of the windscreen in the ship's own space (3 points each), outward side first.")]
    [SerializeField] private Vector3[] glassTriangles;

    enum Phase { Waiting, Coming, Bounced }

    [Header("Live (read only)")]
    [SerializeField] private Phase phase = Phase.Waiting;
    [SerializeField] private float gapTop, gapBottom;
    [SerializeField] private Vector3 bumpPoint;
    [SerializeField] private int glassHits;

    class Rock
    {
        public Transform t;
        public Vector3[] verts;     // mesh points relative to the rock's middle, in its own (unrotated) space
        public Quaternion rotation;
        public Vector3 spinAxis;
        public float spinSpeed;
        public Vector3 velocity;    // after the bump
        public Vector3 position;    // middle of the rock
        public Vector3 dir;         // from the bump point towards where the rock comes from
        public float gap, slow, fast, mass, timing = 1f;
    }

    class Chunk
    {
        public Transform t;
        public Vector3 velocity, spinAxis;
        public float spinSpeed, radius, age;
        public bool atGlass;
        public bool atHull;
        public Vector3 localPos, localVel; // while flying at the windscreen: position and speed in the ship's own space
    }

    /// <summary>How many stones have hit (and cracked) the windscreen so far.</summary>
    public int GlassHits => glassHits;
    /// <summary>Where those stones went through the windscreen (ship's own space).</summary>
    public IReadOnlyList<Vector3> Holes => holes;
    private readonly List<Vector3> holes = new List<Vector3>();

    private Rock top, bottom;
    private readonly List<Chunk> chunks = new List<Chunk>();
    private ParticleSystem gravel, dust;
    private Transform glassPlane;
    private Transform ship;
    private Vector3 up;
    private float length, bumpDistanceOnRoute, crawlStartDistance;
    private FieldInfo activeStopField, stopTimeField, tBrakeField, vcField, rateField;
    private int[] glassCandidates;   // front windscreen triangles that stones may aim at (see RandomGlassPoint)
    private float[] glassWeights;    // their areas
    private float glassWeightTotal;
    private Vector3 lastShipPos, shipVelocity;
    private bool placed;
    private float unduckAt = -1f;
    private Vector3 contactNormal;


    void Start()
    {
        ship = routeMover.ship;
        length = routeMover.route.CalculateLength();
        var bf = BindingFlags.NonPublic | BindingFlags.Instance;
        activeStopField = typeof(FocusStops).GetField("activeStop", bf);
        stopTimeField = typeof(FocusStops).GetField("stopTime", bf);
        tBrakeField = typeof(FocusStops).GetField("tBrake", bf);
        vcField = typeof(FocusStops).GetField("vc", bf);
        rateField = typeof(FocusStops).GetField("rate", bf);
        PrepareGlassCandidates();

        var random = new System.Random(31);
        top = MakeRock(topRock, topShape, random);
        bottom = MakeRock(bottomRock, bottomShape, random);
        MakeChunks(random);
        MakeParticles();
        lastShipPos = ship.position;
    }

    private Rock MakeRock(Transform t, Vector3[] shape, System.Random random)
    {
        // The rock's own transform sits in the middle of its mesh (the mesh is a child, moved to centre it).
        return new Rock
        {
            t = t, rotation = t.rotation, position = t.position, spinSpeed = spin,
            verts = shape != null && shape.Length > 0 ? shape : new[] { Vector3.zero },
            spinAxis = RandomDirection(random),
        };
    }

    /// <summary>Stores the shape of both rocks (points in their own space). Run it after changing a rock.</summary>
    [ContextMenu("Measure Rocks")]
    public void MeasureRocks()
    {
        topShape = Measure(topRock);
        bottomShape = Measure(bottomRock);
        glassTriangles = MeasureGlass();
    }

    // The windscreen's triangles in the ship's own space, each turned so its normal points outwards (away from the eyes).
    private Vector3[] MeasureGlass()
    {
        if (canopyGlass == null || canopyGlass.sharedMesh == null || routeMover == null) return null;
        Transform shipT = routeMover.ship;
        var mesh = canopyGlass.sharedMesh;
        var v = mesh.vertices;
        var tris = mesh.triangles;
        var eye = new Vector3(0f, 2.2f, 0f);
        var list = new List<Vector3>();
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = shipT.InverseTransformPoint(canopyGlass.transform.TransformPoint(v[tris[i]]));
            Vector3 b = shipT.InverseTransformPoint(canopyGlass.transform.TransformPoint(v[tris[i + 1]]));
            Vector3 c = shipT.InverseTransformPoint(canopyGlass.transform.TransformPoint(v[tris[i + 2]]));
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) continue;
            if (Vector3.Dot(n, (a + b + c) / 3f - eye) < 0f) { var t = b; b = c; c = t; }
            list.Add(a); list.Add(b); list.Add(c);
        }
        return list.ToArray();
    }

    private static Vector3[] Measure(Transform rock)
    {
        if (rock == null) return null;
        var mf = rock.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return null;
        var v = mf.sharedMesh.vertices;
        int step = Mathf.Max(1, v.Length / 500);
        var points = new List<Vector3>();
        for (int i = 0; i < v.Length; i += step) points.Add(rock.InverseTransformPoint(mf.transform.TransformPoint(v[i])));
        return points.ToArray();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!Application.isPlaying && (topShape == null || topShape.Length == 0 || bottomShape == null || bottomShape.Length == 0
                                       || glassTriangles == null || glassTriangles.Length == 0))
            MeasureRocks();
    }
#endif

    private void MakeChunks(System.Random random)
    {
        if (chunkMeshes.Count == 0 || rockMaterial == null) return;
        var parent = new GameObject("CollisionChunks").transform;
        parent.SetParent(transform, false);
        for (int i = 0; i < chunkCount; i++)
        {
            var go = new GameObject("Chunk" + i);
            go.transform.SetParent(parent, false);
            var mesh = chunkMeshes[random.Next(chunkMeshes.Count)];
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rockMaterial;
            Vector2 range = i < chunksAtGlass + chunksAtHull ? glassChunkSize : chunkSize;
            float size = Mathf.Lerp(range.x, range.y, (float)random.NextDouble());
            float meshSize = Mathf.Max(0.001f, mesh.bounds.size.magnitude / 1.732f);
            go.transform.localScale = Vector3.one * (size / meshSize);
            go.SetActive(false);
            chunks.Add(new Chunk { t = go.transform, radius = size * 0.5f, spinAxis = RandomDirection(random),
                                   spinSpeed = 60f + 200f * (float)random.NextDouble() });
        }
    }

    private void MakeParticles()
    {
        var fx = new GameObject("CollisionFX").transform;
        fx.SetParent(transform, false);

        // The windscreen as a collision plane for the gravel (Y of this object = outward glass direction).
        glassPlane = new GameObject("GlassPlane").transform;
        glassPlane.SetParent(ship, false);
        glassPlane.localPosition = glassPoint;
        glassPlane.localRotation = Quaternion.FromToRotation(Vector3.up, glassNormal.normalized);

        if (chunkMeshes.Count > 0 && rockMaterial != null)
        {
            gravel = MakeSystem(fx, "Gravel");
            var main = gravel.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 20f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(gravelSpeed.x, gravelSpeed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(gravelSize.x, gravelSize.y);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = gravelCount + 10;
            var emission = gravel.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)gravelCount) });
            var shape = gravel.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.5f;
            shape.radiusThickness = 1f;
            shape.randomDirectionAmount = 0.12f;
            var rot = gravel.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var col = gravel.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.Planes;
            col.SetPlane(0, glassPlane);
            col.bounce = new ParticleSystem.MinMaxCurve(glassBounce);
            col.dampen = new ParticleSystem.MinMaxCurve(0.3f);
            col.lifetimeLoss = new ParticleSystem.MinMaxCurve(0f);
            col.radiusScale = 0.5f;
            var r = gravel.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = chunkMeshes[0];
            r.sharedMaterial = rockMaterial;
            r.alignment = ParticleSystemRenderSpace.World;
        }

        if (dustMaterial != null)
        {
            dust = MakeSystem(fx, "Dust");
            var main = dust.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = dustColor;
            main.maxParticles = dustCount + 10;
            var emission = dust.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)dustCount) });
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.5f;
            shape.randomDirectionAmount = 0.35f;
            var size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 2.6f));
            var color = dust.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.5f, 0.45f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
            var rot = dust.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var r = dust.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = dustMaterial;
            r.sortingFudge = 10f;
        }
    }

    private static ParticleSystem MakeSystem(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f; // no gravity, no air: everything flies straight on
        return ps;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        shipVelocity = (ship.position - lastShipPos) / dt;
        if (shipVelocity.magnitude > 200f) shipVelocity = Vector3.zero; // ignore jumps (e.g. testing)
        lastShipPos = ship.position;

        if (!placed) Place();

        if (unduckAt >= 0f && Time.time >= unduckAt)
        {
            unduckAt = -1f;
            if (ExperienceAudio.Instance != null) ExperienceAudio.Instance.SetLisaSpeaking(false);
        }

        switch (phase)
        {
            case Phase.Waiting:
            case Phase.Coming:
                // Long before the bump the rocks drift slowly towards each other; in the last seconds they smoothly
                // speed up. Where each rock is follows from the predicted time left until the bump (the ship is then
                // "distanceAhead" from the bump point), so the bump always happens at the same moment.
                float left = TimeToImpact();
                MoveGap(top, left, dt);
                MoveGap(bottom, left, dt);
                gapTop = top.gap; gapBottom = bottom.gap;
                if (left < fullSpeedTime + speedUpTime) phase = Phase.Coming;
                if (phase == Phase.Coming && (left <= 0f || (top.gap <= 0.001f && bottom.gap <= 0.001f))) Bump();
                break;

            case Phase.Bounced:
                MoveBounced(top, dt);
                MoveBounced(bottom, dt);
                break;
        }

        Spin(top, dt);
        Spin(bottom, dt);
        if (phase != Phase.Bounced) { PlaceOnGap(top); PlaceOnGap(bottom); }
        top.t.SetPositionAndRotation(top.position, top.rotation);
        bottom.t.SetPositionAndRotation(bottom.position, bottom.rotation);

        UpdateChunks(dt);
    }

    // Long before the bump the rock drifts slowly; in the last seconds it smoothly speeds up (no array per frame).
    private void MoveGap(Rock r, float left, float dt)
    {
        float target = GapAt(r, left);
        float rate = SpeedAt(r, left) * 1.5f + 0.5f; // smooths out small jumps in the prediction
        r.gap = Mathf.MoveTowards(r.gap, target, rate * dt);
    }

    // The bump point: on the route, "distanceAhead" in front of where the ship is at the bump.
    private void Place()
    {
        placed = true;
        up = ship.up; // the ship keeps a fixed heading (ShipHeadingLock), so this is "up" for the player
        crawlStartDistance = CrawlStartDistance();
        bumpDistanceOnRoute = crawlStartDistance + focusStops.crawlSpeed * impactAfterCrawl + distanceAhead;

        // Each rock comes in along its own slightly tilted line, and the lighter one faster (equal momentum).
        Vector3 right = Vector3.Cross(up, ship.forward).normalized;
        top.dir = Quaternion.AngleAxis(topTilt.y, right) * Quaternion.AngleAxis(topTilt.x, ship.forward) * up;
        bottom.dir = Quaternion.AngleAxis(bottomTilt.y, right) * Quaternion.AngleAxis(bottomTilt.x, ship.forward) * -up;
        top.mass = Mass(top); bottom.mass = Mass(bottom);
        float ratio = top.mass / Mathf.Max(0.001f, bottom.mass);
        top.fast = approachSpeed; bottom.fast = approachSpeed * ratio;
        top.slow = driftSpeed; bottom.slow = driftSpeed * ratio;
        top.timing = 1f; bottom.timing = bottomTiming;
        float left = TimeToImpact();
        top.gap = GapAt(top, left); bottom.gap = GapAt(bottom, left);
        gapTop = top.gap; gapBottom = bottom.gap;
        routeMover.route.Evaluate(Mathf.Clamp01(bumpDistanceOnRoute / length), out float3 pos, out _, out _);
        bumpPoint = (Vector3)pos + up * height;
    }

    private float CrawlStartDistance()
    {
        foreach (var stop in focusStops.stops)
            if (stop.name == stopName) return stop.distanceOnRoute - stop.crawlLead;
        return routeMover.Distance;
    }

    // Seconds until the ship is "distanceAhead" from the bump point, following FocusStops' slowdown plan.
    private float TimeToImpact()
    {
        float d = routeMover.Distance;
        float meet = bumpDistanceOnRoute - distanceAhead;
        if (d >= meet) return 0f;
        float speed = Mathf.Max(0.5f, focusStops.shipSpeed.CurrentSpeed);
        if (StopRunning(out float clock, out float tBrake))
        {
            float vc = Mathf.Max(0.5f, (float)vcField.GetValue(focusStops));
            float rate = Mathf.Max(0.01f, (float)rateField.GetValue(focusStops));
            if (clock >= tBrake) return (meet - d) / vc;
            float tb = tBrake - clock;                         // braking time left
            float crawlFrom = d + speed * tb - 0.5f * rate * tb * tb;
            return tb + Mathf.Max(0f, meet - crawlFrom) / vc;
        }
        if (d < crawlStartDistance)
        {
            // Slowdown still to come: cruise to where braking starts, brake, then crawl.
            float vc = focusStops.crawlSpeed, rate = focusStops.brakeRate;
            float v = Mathf.Max(speed, vc);
            float brakeFrom = crawlStartDistance - Mathf.Max(0f, (v * v - vc * vc) / (2f * rate));
            return Mathf.Max(0f, brakeFrom - d) / v + (v - vc) / rate + (meet - crawlStartDistance) / vc;
        }
        return (meet - d) / speed;
    }

    private bool StopRunning(out float clock, out float tBrake)
    {
        clock = 0f; tBrake = 0f;
        if (activeStopField == null || (string)activeStopField.GetValue(focusStops) != stopName) return false;
        clock = (float)stopTimeField.GetValue(focusStops);
        tBrake = (float)tBrakeField.GetValue(focusStops);
        return true;
    }

    // Rock mass from its size (same stone, so mass grows with volume).
    private static float Mass(Rock r)
    {
        float reach = 0f;
        foreach (var v in r.verts) reach = Mathf.Max(reach, v.magnitude);
        return reach * reach * reach;
    }

    // Speed of a rock towards the bump point when there are "t" seconds left: its slow drift far away,
    // smoothly rising to its approach speed for the last "fullSpeedTime" seconds.
    private float SpeedAt(Rock r, float t)
    {
        float full = fullSpeedTime * r.timing, up = speedUpTime * r.timing;
        float w = 1f - Mathf.SmoothStep(0f, 1f, (t - full) / Mathf.Max(0.01f, up));
        return Mathf.Lerp(r.slow, r.fast, w);
    }

    // Distance still to travel (gap to the bump point) with "t" seconds left: the speed added up over that time.
    private float GapAt(Rock r, float t)
    {
        if (t <= 0f) return 0f;
        float end = Mathf.Min(t, (fullSpeedTime + speedUpTime) * r.timing);
        const int steps = 30;
        float g = 0f, h = end / steps;
        for (int i = 0; i < steps; i++) g += SpeedAt(r, (i + 0.5f) * h) * h;
        g += r.slow * Mathf.Max(0f, t - end);
        return maxGap * (float)System.Math.Tanh(g / maxGap); // far back in time they hardly move
    }

    // Put the rock on its line so that its nearest point is "gap" from the bump point.
    private void PlaceOnGap(Rock r)
    {
        float reach = 0f;
        foreach (var v in r.verts) reach = Mathf.Max(reach, Vector3.Dot(r.rotation * v, -r.dir));
        r.position = bumpPoint + r.dir * (reach + r.gap);
    }

    private void Bump()
    {
        phase = Phase.Bounced;
        gapTop = gapBottom = 0f;
        var random = new System.Random(57);

        // A real (off-centre) bump between two masses: they push each other apart along the line between their
        // middles, keep part of their sideways motion (a little rock friction) and start to spin off each other.
        Vector3 v1 = -top.dir * top.fast, v2 = -bottom.dir * bottom.fast;
        Vector3 n = (top.position - bottom.position).normalized;
        Vector3 rel = v1 - v2;
        float vn = Vector3.Dot(rel, n);
        if (vn < 0f)
        {
            float j = -(1f + bounciness) * vn / (1f / top.mass + 1f / bottom.mass);
            v1 += n * (j / top.mass);
            v2 -= n * (j / bottom.mass);
        }
        Vector3 slide = rel - n * vn;
        float total = top.mass + bottom.mass;
        v1 -= slide * (0.3f * bottom.mass / total);
        v2 += slide * (0.3f * top.mass / total);
        top.velocity = v1;
        bottom.velocity = v2;
        Vector3 roll = Vector3.Cross(n, slide);
        if (roll.sqrMagnitude < 1e-4f) roll = Vector3.Cross(up, ship.forward);
        roll.Normalize();
        top.spinAxis = (roll + RandomDirection(random) * 0.3f).normalized;
        bottom.spinAxis = (-roll + RandomDirection(random) * 0.3f).normalized;
        top.spinSpeed = bumpSpin * 0.8f;
        bottom.spinSpeed = bumpSpin * 1.25f; // the lighter one spins faster
        contactNormal = n;

        var aimed = new List<Vector3>(); // windscreen spots already taken
        // Chunks: thrown out sideways (a ring across the bump direction), a few straight at the windscreen.
        Vector3 toShip = Vector3.ProjectOnPlane(ship.position - bumpPoint, n).normalized;
        for (int i = 0; i < chunks.Count; i++)
        {
            var c = chunks[i];
            c.atGlass = i < chunksAtGlass;
            c.atHull = !c.atGlass && i < chunksAtGlass + chunksAtHull;
            float speed = Mathf.Lerp(chunkSpeed.x, chunkSpeed.y, (float)random.NextDouble());
            Vector3 start = bumpPoint + up * Mathf.Lerp(-0.4f, 0.4f, (float)random.NextDouble());
            Vector3 dir;
            if (c.atGlass && SpacedGlassPoint(random, aimed, out Vector3 aimPoint, out Vector3 aimNormal))
            {
                // Flies at the windscreen in a straight line as the player sees it (in the ship's own space), so it
                // arrives where it was aimed however the ship speeds up or slows down meanwhile.
                c.localPos = ship.InverseTransformPoint(start);
                float closing = speed + Mathf.Max(0f, Vector3.Dot(shipVelocity, ship.forward));
                c.localVel = (aimPoint + aimNormal * c.radius - c.localPos).normalized * closing;
                dir = ship.TransformDirection(c.localVel).normalized;
            }
            else if (c.atHull)
            {
                // Flies past the windscreen at the hull, in a straight line as the player sees it, like the ones above.
                c.localPos = ship.InverseTransformPoint(start);
                float closing = speed + Mathf.Max(0f, Vector3.Dot(shipVelocity, ship.forward));
                c.localVel = (hullTarget + hullNormal.normalized * c.radius - c.localPos).normalized * closing;
                dir = ship.TransformDirection(c.localVel).normalized;
            }
            else
            {
                // Anywhere around, but not at the rest of the ship (those would fly through the hull).
                float angle;
                do angle = (float)random.NextDouble() * 360f;
                while (Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 30f);
                dir = Quaternion.AngleAxis(angle, n) * toShip;
                dir = (dir + n * Mathf.Lerp(-0.2f, 0.2f, (float)random.NextDouble())).normalized;
                start += dir * Mathf.Lerp(0.5f, 2.5f, (float)random.NextDouble());
            }
            c.t.position = start;
            c.t.rotation = Quaternion.Euler((float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f, 0f);
            c.velocity = dir * speed;
            c.age = 0f;
            c.t.gameObject.SetActive(true);
        }

        // The sound of the two rocks hitting each other, from the bump point.
        if (bumpSound != null && ExperienceAudio.Instance != null)
        {
            var emitter = new GameObject("BumpSound").transform;
            emitter.SetParent(transform, false);
            emitter.position = bumpPoint;
            ExperienceAudio.Instance.Play3D(bumpSound, AudioCategory.Effects, emitter, Vector3.zero, bumpVolume, 1f, 40f, 400f);
            Destroy(emitter.gameObject, bumpSound.length + 1f); // ExperienceAudio skips voices whose object is gone
            if (duckOthers)
            {
                ExperienceAudio.Instance.SetLisaSpeaking(true);
                unduckAt = Time.time + duckTime;
            }
        }

        // Gravel and dust: a flat ring outwards (the circle lies across the bump direction).
        Quaternion ring = Quaternion.LookRotation(n, toShip); // the circle shape emits in its own XY plane
        foreach (var ps in new[] { gravel, dust })
        {
            if (ps == null) continue;
            ps.transform.SetPositionAndRotation(bumpPoint, ring);
            ps.Play(true);
        }
    }

    // A random spot on the windscreen at least "crackSpacing" away from the spots already taken (or, if there is no
    // room, the spot furthest from them). Adds the spot to the list.
    private bool SpacedGlassPoint(System.Random random, List<Vector3> taken, out Vector3 point, out Vector3 normal)
    {
        point = glassPoint; normal = glassNormal.normalized;
        float best = -1f;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            if (!RandomGlassPoint(random, out Vector3 p, out Vector3 n)) return false;
            float nearest = float.MaxValue;
            foreach (var q in taken) nearest = Mathf.Min(nearest, Vector3.Distance(p, q));
            if (nearest > best) { best = nearest; point = p; normal = n; }
            if (nearest >= crackSpacing) break;
        }
        taken.Add(point);
        return true;
    }

    // Finds the front windscreen triangles once at the start, instead of up to 120 times in the frame of the bump.
    private void PrepareGlassCandidates()
    {
        var candidates = new List<int>();
        var weights = new List<float>();
        glassWeightTotal = 0f;
        if (glassTriangles != null)
            for (int i = 0; i + 2 < glassTriangles.Length; i += 3)
            {
                Vector3 a = glassTriangles[i], b = glassTriangles[i + 1], c = glassTriangles[i + 2];
                Vector3 n = Vector3.Cross(b - a, c - a);
                Vector3 mid = (a + b + c) / 3f;
                if (n.normalized.z < 0.25f || Mathf.Abs(mid.x) > aimWidth || mid.z < 0.3f) continue; // front part only
                candidates.Add(i); weights.Add(n.magnitude * 0.5f); glassWeightTotal += n.magnitude * 0.5f;
            }
        glassCandidates = candidates.ToArray();
        glassWeights = weights.ToArray();
    }

    // A random spot on the front of the windscreen (ship's own space), near the middle so the crack is in view.
    private bool RandomGlassPoint(System.Random random, out Vector3 point, out Vector3 normal)
    {
        point = glassPoint; normal = glassNormal.normalized;
        if (glassCandidates == null || glassCandidates.Length == 0) return false;
        float pick = (float)random.NextDouble() * glassWeightTotal;
        int k = 0;
        while (k < glassCandidates.Length - 1 && pick > glassWeights[k]) { pick -= glassWeights[k]; k++; }
        int t = glassCandidates[k];
        float u = (float)random.NextDouble(), w = (float)random.NextDouble();
        if (u + w > 1f) { u = 1f - u; w = 1f - w; }
        Vector3 p0 = glassTriangles[t], p1 = glassTriangles[t + 1], p2 = glassTriangles[t + 2];
        // stay a little away from the triangle's edges
        u = Mathf.Lerp(0.15f, 0.7f, u); w = Mathf.Lerp(0.15f, 0.7f, w) * (1f - u);
        point = p0 + (p1 - p0) * u + (p2 - p0) * w;
        normal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
        return true;
    }

    private void MoveBounced(Rock r, float dt)
    {
        // No air in space, so this calming down is a small cheat: it lets them fit the slow pace of the belt.
        Vector3 calm = r.velocity.normalized * settleSpeed;
        r.velocity = Vector3.Lerp(calm, r.velocity, Mathf.Exp(-dt / Mathf.Max(0.1f, settleTime)));
        r.position += r.velocity * dt;
        r.spinSpeed = Mathf.Lerp(spin, r.spinSpeed, Mathf.Exp(-dt / Mathf.Max(0.1f, settleTime)));
    }

    private static void Spin(Rock r, float dt)
    {
        r.rotation = Quaternion.AngleAxis(r.spinSpeed * dt, r.spinAxis) * r.rotation;
    }

    private void UpdateChunks(float dt)
    {
        foreach (var c in chunks)
        {
            if (!c.t.gameObject.activeSelf) continue;
            c.age += dt;
            Vector3 before;
            if (c.atGlass || c.atHull)
            {
                before = c.localPos;
                c.localPos += c.localVel * dt;
                c.t.position = ship.TransformPoint(c.localPos);
                c.velocity = shipVelocity + ship.TransformDirection(c.localVel);
                if (c.localPos.z < -2f) c.atGlass = c.atHull = false; // missed: fly on normally
            }
            else
            {
                before = ship.InverseTransformPoint(c.t.position);
                c.t.position += c.velocity * dt;
            }
            c.t.rotation = Quaternion.AngleAxis(c.spinSpeed * dt, c.spinAxis) * c.t.rotation;

            // A stone that reaches the hull just bounces off: nothing to see, it hit somewhere out of sight.
            if (c.atHull)
            {
                Vector3 hn = hullNormal.normalized;
                if (Vector3.Dot(c.localPos - hullTarget, hn) <= c.radius)
                {
                    Vector3 n = ship.TransformDirection(hn);
                    Vector3 rel = ship.TransformDirection(c.localVel);
                    float into = Vector3.Dot(rel, n);
                    if (into < 0f) rel -= (1f + glassBounce) * into * n;
                    c.velocity = shipVelocity + rel;
                    c.spinSpeed *= 1.5f;
                    c.atHull = false;
                }
            }

            // A stone that reaches the windscreen cracks it and bounces off.
            if (c.atGlass && HitGlass(before, c.localPos, c.radius, out Vector3 hit, out Vector3 nLocal))
            {
                Vector3 n = ship.TransformDirection(nLocal);
                Vector3 rel = ship.TransformDirection(c.localVel);
                float into = Vector3.Dot(rel, n);
                if (into < 0f) rel -= (1f + glassBounce) * into * n;
                c.velocity = shipVelocity + rel;
                c.spinSpeed *= 1.5f;
                c.t.position = ship.TransformPoint(hit + nLocal * (c.radius + 0.01f));
                c.atGlass = false; // one crack per stone
                glassHits++;
                // The middle of the rock as you see it (its mesh is not always centred on its pivot).
                var look = c.t.GetComponent<Renderer>();
                Vector3 seenOffset = look != null ? ship.InverseTransformVector(look.bounds.center - c.t.position) : Vector3.zero;
                SeenSpot(ref hit, ref nLocal, c.radius, seenOffset);
                Crack(hit, nLocal, Mathf.Abs(into));
            }

            if (c.age > 40f || (c.t.position - ship.position).sqrMagnitude > 250f * 250f)
                c.t.gameObject.SetActive(false);
        }
    }

    // Did the stone (moving from "from" to "to", ship's own space) touch the outside of the glass? Gives the spot on the glass.
    private bool HitGlass(Vector3 from, Vector3 to, float radius, out Vector3 hit, out Vector3 normal)
    {
        hit = Vector3.zero; normal = Vector3.up;
        if (glassTriangles == null) return false;
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i + 2 < glassTriangles.Length; i += 3)
        {
            Vector3 a = glassTriangles[i], b = glassTriangles[i + 1], c = glassTriangles[i + 2];
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            float d0 = Vector3.Dot(from - a, n) - radius, d1 = Vector3.Dot(to - a, n) - radius;
            if (d0 < 0f || d1 > 0f) continue;              // must cross the (thickened) glass from outside
            float t = d0 / Mathf.Max(1e-6f, d0 - d1);
            Vector3 p = Vector3.Lerp(from, to, t) - n * radius; // the spot on the glass surface
            if (!InTriangle(p, a, b, c, n)) continue;
            if (t < best) { best = t; hit = p; normal = n; found = true; }
        }
        return found;
    }

    // Where you see the stone hit the glass. Looking at the glass at a grazing angle, the stone touches it a few
    // centimetres below where it seems to land (its middle sits above the glass), so the crack would show up under the
    // stone. Then the crack goes where your line of sight to the stone meets the glass. Seen more from the front
    // (below "seenFrom" degrees) nothing changes.
    private void SeenSpot(ref Vector3 hit, ref Vector3 normal, float radius, Vector3 seenOffset)
    {
        Camera cam = Camera.main;
        if (cam == null || glassTriangles == null) return;
        Vector3 eye = ship.InverseTransformPoint(cam.transform.position);
        Vector3 centre = hit + normal * (radius + 0.01f) + seenOffset; // where the rock is drawn after the hit
        Vector3 dir = centre - eye;
        float far = dir.magnitude;
        dir /= far;
        // Angle between your line of sight and the glass's normal: 0 = looking straight at the glass.
        float weight = Mathf.InverseLerp(seenFrom, seenFrom + 10f, Vector3.Angle(dir, normal));
        if (weight <= 0f) return;
        // The outer surface on the line of sight: the last glass before the stone.
        float best = -1f; Vector3 bestNormal = normal;
        for (int i = 0; i + 2 < glassTriangles.Length; i += 3)
        {
            Vector3 a = glassTriangles[i], e1 = glassTriangles[i + 1] - a, e2 = glassTriangles[i + 2] - a;
            Vector3 h = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-9f) continue;
            Vector3 sv = eye - a;
            float u = Vector3.Dot(sv, h) / det;
            if (u < 0f || u > 1f) continue;
            Vector3 q = Vector3.Cross(sv, e1);
            float v = Vector3.Dot(dir, q) / det;
            if (v < 0f || u + v > 1f) continue;
            float t = Vector3.Dot(e2, q) / det;
            if (t > 0f && t < far && t > best) { best = t; bestNormal = Vector3.Cross(e1, e2).normalized; }
        }
        if (best < 0f) return;
        if (Vector3.Dot(bestNormal, normal) < 0f) bestNormal = -bestNormal;
        hit = Vector3.Lerp(hit, eye + dir * best, weight);
        normal = Vector3.Slerp(normal, bestNormal, weight).normalized;
    }

    private static bool InTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
    {
        return Vector3.Dot(Vector3.Cross(b - a, p - a), n) >= -1e-4f
            && Vector3.Dot(Vector3.Cross(c - b, p - b), n) >= -1e-4f
            && Vector3.Dot(Vector3.Cross(a - c, p - c), n) >= -1e-4f;
    }

    // A small round crack on the windscreen at "hit" (ship's own space). It stays there for the rest of the ride.
    private void Crack(Vector3 hit, Vector3 normal, float impactSpeed)
    {
        holes.Add(hit);
        if (crackSound != null && ExperienceAudio.Instance != null)
            ExperienceAudio.Instance.Play3D(crackSound, AudioCategory.Effects, ship, hit,
                                            crackVolume, UnityEngine.Random.Range(0.92f, 1.08f), 2f, 20f);
        if (crackMaterial == null) return;
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "GlassCrack";
        Destroy(q.GetComponent<Collider>());
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = crackMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        q.transform.SetParent(ship, false);
        q.transform.localPosition = hit + normal * 0.004f; // just on the glass
        // The windscreen is seen at a grazing angle, so a round crack would look like a flat stripe. Stretch it
        // along the slope (as seen from the eyes) just enough that it looks round to the player.
        Camera cam = Camera.main;
        Vector3 eye = cam != null ? ship.InverseTransformPoint(cam.transform.position) : new Vector3(0.1f, 2.21f, 0f);
        Vector3 view = (hit - eye).normalized;
        Vector3 slope = Vector3.ProjectOnPlane(view, normal);
        if (slope.sqrMagnitude < 1e-4f) slope = Vector3.ProjectOnPlane(Vector3.up, normal);
        float facing = Mathf.Max(0.3f, Mathf.Abs(Vector3.Dot(view, normal)));
        q.transform.localRotation = Quaternion.LookRotation(-normal, slope.normalized);
        float size = Mathf.Lerp(crackSize.x, crackSize.y, Mathf.Clamp01((impactSpeed - 5f) / 6f) * 0.6f + UnityEngine.Random.value * 0.4f);
        q.transform.localScale = new Vector3(UnityEngine.Random.value < 0.5f ? -size : size, size / facing, 1f);
    }

    private static Vector3 RandomDirection(System.Random random)
    {
        Vector3 v;
        do v = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f);
        while (v.sqrMagnitude > 1f || v.sqrMagnitude < 0.01f);
        return v.normalized;
    }

    void OnDestroy()
    {
        if (glassPlane != null) Destroy(glassPlane.gameObject);
    }
}
