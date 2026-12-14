using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes the space debris close to the route slowly tumble in place, so the player sees different sides
/// of the pieces while flying past. Pieces only rotate (around their own middle); they never move away.
/// - Picks the pieces under "root" that come within "maxDistanceToRoute" of the route, plus every piece
///   whose name starts with one of "alwaysInclude" (the props, like the teddy bear).
/// - Pieces named in "exclude" (e.g. the Technopolis tower) stay still.
/// - Each piece gets its own random axis and speed, so nothing turns in sync.
/// - Which pieces tumble is worked out in the Editor (right-click this component > Measure Pieces), because
///   checking every piece against the whole route took about 0.1 s at the start of the game. Run it again
///   after moving or adding pieces, or after changing the settings above. Without it, it is worked out at the start.
/// - A piece's turn follows from the time, so pieces that are not on screen only need an update every few frames
///   and are still (almost exactly) in the right pose when they come into view. Pieces that are part of a static
///   batch can't move, so they are skipped.
/// One script for all pieces keeps it cheap.
/// </summary>
public class DebrisTumble : MonoBehaviour
{
    [Header("Which pieces")]
    [Tooltip("The debris field; its direct children are the pieces.")]
    public Transform root;
    public RouteMover routeMover;
    [Tooltip("Pieces whose middle comes this close to the route (in metres) will tumble.")]
    public float maxDistanceToRoute = 20f;
    [Tooltip("Pieces whose name starts with one of these always tumble (the props).")]
    public List<string> alwaysInclude = new List<string> { "DebrisProp" };
    [Tooltip("Pieces with these names never tumble.")]
    public List<string> exclude = new List<string> { "TechnopolisTower" };

    [Header("Rotation")]
    [Tooltip("Slowest rotation, in degrees per second.")]
    public float minSpeed = 3f;
    [Tooltip("Fastest rotation, in degrees per second.")]
    public float maxSpeed = 10f;
    [Tooltip("Same number = same random axes and speeds every time.")]
    public int seed = 7;

    [Header("Measured pieces (filled by 'Measure Pieces')")]
    [Tooltip("The pieces that tumble, worked out in the Editor. Right-click this component > Measure Pieces.")]
    [SerializeField] private List<Transform> measuredPieces = new List<Transform>();
    [SerializeField] private float measuredMaxDistance = -1f;

    [Header("Live (read only)")]
    [SerializeField] private int tumblingPieces;
    [SerializeField] private int movedLastFrame;

    struct Piece
    {
        public Transform transform;
        public Renderer[] renderers;
        public Vector3 middle;
        public Vector3 startPosition;
        public Quaternion startRotation;
        public Vector3 axis;
        public float speed;
    }

    readonly List<Piece> pieces = new List<Piece>();
    float time;
    int frame;
    const int offScreenEvery = 8; // at 72 fps and 10°/s at most: under 1.2° off when a piece comes into view

#if UNITY_EDITOR
    [ContextMenu("Measure Pieces")]
    public void MeasurePieces()
    {
        UnityEditor.Undo.RecordObject(this, "Measure pieces");
        measuredPieces = SelectPieces();
        measuredMaxDistance = maxDistanceToRoute;
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"DebrisTumble ({name}): {measuredPieces.Count} pieces tumble.", this);
    }
#endif

    // The pieces that tumble, in the order of the children under root.
    List<Transform> SelectPieces()
    {
        // Sample the route once to measure how close each piece comes.
        var route = routeMover.route;
        float length = route.CalculateLength();
        var routePoints = new List<Vector3>();
        for (float d = 0f; d <= length; d += 2f)
            routePoints.Add(route.EvaluatePosition(d / length));

        var selected = new List<Transform>();
        foreach (Transform child in root)
        {
            if (exclude.Contains(child.name)) continue;
            var renderers = child.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) continue;

            bool include = false;
            foreach (var prefix in alwaysInclude)
                if (child.name.StartsWith(prefix)) include = true;
            if (!include)
            {
                Vector3 centre = BoundsOf(renderers).center;
                float nearest = float.MaxValue;
                foreach (var p in routePoints)
                    nearest = Mathf.Min(nearest, (p - centre).sqrMagnitude);
                include = Mathf.Sqrt(nearest) <= maxDistanceToRoute;
            }
            if (include) selected.Add(child);
        }
        return selected;
    }

    static Bounds BoundsOf(Renderer[] renderers)
    {
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    void Start()
    {
        var random = new System.Random(seed);
        float Rand(float a, float b) => a + (float)random.NextDouble() * (b - a);

        bool measured = measuredPieces.Count > 0 && Mathf.Approximately(measuredMaxDistance, maxDistanceToRoute)
                        && !measuredPieces.Contains(null);
        if (!measured)
            Debug.LogWarning($"DebrisTumble ({name}): pieces not measured (or settings changed); working them out now. " +
                             "Right-click the component > Measure Pieces to save this time at the start.", this);
        var selected = measured ? measuredPieces : SelectPieces();

        foreach (var child in selected)
        {
            var renderers = child.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) continue;

            Vector3 axis = new Vector3(Rand(-1f, 1f), Rand(-1f, 1f), Rand(-1f, 1f));
            if (axis.sqrMagnitude < 0.01f) axis = Vector3.up;
            float speed = Rand(minSpeed, maxSpeed) * (random.NextDouble() < 0.5 ? -1f : 1f);

            pieces.Add(new Piece
            {
                transform = child, renderers = renderers, middle = BoundsOf(renderers).center,
                startPosition = child.position, startRotation = child.rotation,
                axis = axis.normalized, speed = speed,
            });
        }
        tumblingPieces = pieces.Count;
    }

    void Update()
    {
        time += Time.deltaTime;
        frame++;
        int moved = 0;
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (StuckInBatch(p.renderers)) continue;
            // Off screen: only every few frames, so a piece that comes into view is at most a fraction of a degree off.
            if (!OnScreen(p.renderers) && (i + frame) % offScreenEvery != 0) continue;
            // Same pose as turning a little every frame (always around the same axis), but worked out from the time.
            Quaternion turn = Quaternion.AngleAxis(p.speed * time, p.axis);
            p.transform.SetPositionAndRotation(p.middle + turn * (p.startPosition - p.middle), turn * p.startRotation);
            moved++;
        }
        movedLastFrame = moved;
    }

    // Seen by a camera last frame.
    static bool OnScreen(Renderer[] renderers)
    {
        foreach (var r in renderers)
            if (r.isVisible) return true;
        return false;
    }

    // Every renderer is part of a static batch: moving the transform would not show.
    static bool StuckInBatch(Renderer[] renderers)
    {
        foreach (var r in renderers)
            if (!r.isPartOfStaticBatch) return false;
        return true;
    }
}
