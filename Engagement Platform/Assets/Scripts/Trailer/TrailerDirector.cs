using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Trailer voor het scherm bij de wachtrij: de rit van buitenaf gefilmd, met meerdere camerastandpunten.
/// - Staat alleen in de scène Space_Trailer. Die wordt bovenop Space_VRGame geladen
///   (menu Technopolis > Trailer). De spelscène zelf wordt nooit aangepast; alles hieronder gebeurt
///   alleen tijdens Play en verdwijnt weer na Play.
/// - Het schip rijdt de echte rit: dit script "trapt" zelf aan een vast tempo (zoals de spatiebalk),
///   dus RouteMover, FocusStops, ISS, teddybeer, botsende asteroïden ... werken precies zoals in het spel.
/// - De illusies die je enkel vanuit de cockpit niet ziet, worden voor de video weggewerkt:
///   ogen-effect (wakker worden / in slaap vallen), het ruimteafval dat pas later invloeit,
///   het ruimtestof rond het schip, en het hoofd van de astronaut (tijdelijke helm).
/// - Shots wisselen op afstand langs de route (meter), dus ze vallen altijd op hetzelfde moment van de rit.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class TrailerDirector : MonoBehaviour
{
    public enum ShotKind
    {
        Follow,   // camera vliegt mee met het schip, schuift van 'Offset Start' naar 'Offset End'
        Orbit,    // camera draait rond het schip
        Fixed,    // camera blijft stil hangen waar het shot begint, het schip vliegt erlangs
        FlyBy     // camera hangt stil verder op de route, het schip komt eraan en vliegt voorbij
    }

    [System.Serializable]
    public class Shot
    {
        public string name = "Shot";
        [Tooltip("Het shot begint als het schip zo ver op de route is (meter). Het vorige shot stopt dan.")]
        public float startDistance;
        public ShotKind kind = ShotKind.Follow;
        [Tooltip("Camera t.o.v. het schip, in meter: x = rechts, y = boven, z = vooruit (negatief = achter).")]
        public Vector3 offsetStart = new Vector3(3f, 1.5f, -7f);
        [Tooltip("Follow: waar de camera op het einde van 'Move Seconds' staat.")]
        public Vector3 offsetEnd = new Vector3(2f, 1.5f, -5f);
        [Tooltip("Orbit: hoeveel graden de camera rond het schip draait tijdens 'Move Seconds' (negatief = andere kant).")]
        public float orbitDegrees = 90f;
        [Tooltip("FlyBy: hoeveel meter verder op de route de camera wacht.")]
        public float flyByAhead = 60f;
        [Tooltip("Hoe lang (s) de camerabeweging duurt. Daarna blijft ze op haar eindpunt.")]
        public float moveSeconds = 10f;
        [Tooltip("Naar welk object (naam/pad in de spelscène) de camera mee kijkt. Leeg = enkel het schip.")]
        public string lookAt = "";
        [Tooltip("0 = recht naar het schip kijken, 1 = recht naar het object.")]
        [Range(0f, 1f)] public float lookAtWeight = 0.4f;
        [Range(10f, 90f)] public float fov = 45f;
    }

    [Header("Shots (op volgorde van startafstand)")]
    public List<Shot> shots = new List<Shot>();

    [Header("Trappen")]
    [Tooltip("Aan welk tempo de 'fietser' trapt (omwentelingen per minuut).")]
    public float pedalRpm = 65f;
    [Tooltip("Zoveel seconden staat het schip stil voor het vertrekt (voor het openingsshot).")]
    public float pedalStartDelay = 2f;

    [Header("Illusies wegwerken")]
    public bool hideEyesEffect = true;
    public bool showDebrisFromStart = true;
    public bool hideSpaceDust = true;
    [Tooltip("De astronaut in de cockpit heeft geen hoofd (dat is de VR-camera). Dit zet er een tijdelijke helm op.")]
    public bool placeholderHelmet = true;

    [Header("Camera")]
    [Tooltip("Hoe zacht de camera draait (groter = strakker).")]
    public float rotationSharpness = 6f;

    public Camera Camera => cam;
    public float Distance => routeMover != null ? routeMover.Distance : 0f;
    public float RouteLength => routeMover != null ? routeMover.RouteLength : 1f;
    public string CurrentShotName => current >= 0 && current < shots.Count ? shots[current].name : "";
    /// <summary>True zodra het schip op het einde van de rit stilstaat.</summary>
    public bool RideFinished { get; private set; }

    Camera cam;
    Transform ship;
    Vector3 shipCenterLocal;
    RouteMover routeMover;
    ShipSpeed shipSpeed;
    BikeInput bikeInput;
    Cadence cadence;
    FieldInfo fKeyboardRevolutions, fKeyboardPresses;
    float pressAccumulator;
    float slowAtEndTime;

    int current = -1;
    float shotTime;
    Vector3 fixedPosition;
    readonly Dictionary<string, Renderer[]> lookTargets = new Dictionary<string, Renderer[]>();
    readonly List<Camera> playerCameras = new List<Camera>();
    RenderTexture dummyTarget;

    void Awake()
    {
        if (hideEyesEffect)
        {
            // Uitzetten voor hun Start: dan begint het wakker worden / in slaap vallen nooit.
            foreach (var c in FindObjectsByType<WakeUpIntro>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.enabled = false;
            foreach (var c in FindObjectsByType<FallAsleepOutro>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.enabled = false;
            foreach (var c in FindObjectsByType<EndFade>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.enabled = false;
            EyesEffect.Active = false;
        }

        routeMover = FindFirstObjectByType<RouteMover>(FindObjectsInactive.Include);
        shipSpeed = FindFirstObjectByType<ShipSpeed>(FindObjectsInactive.Include);
        bikeInput = FindFirstObjectByType<BikeInput>(FindObjectsInactive.Include);
        cadence = FindFirstObjectByType<Cadence>(FindObjectsInactive.Include);
        ship = routeMover != null ? routeMover.ship : null;

        const BindingFlags bf = BindingFlags.NonPublic | BindingFlags.Instance;
        fKeyboardRevolutions = typeof(BikeInput).GetField("keyboardRevolutions", bf);
        fKeyboardPresses = typeof(BikeInput).GetField("totalKeyboardPresses", bf);

        var go = new GameObject("TrailerCamera");
        go.transform.SetParent(transform, false);
        cam = go.AddComponent<Camera>();
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 20000f;
        cam.depth = 100;
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        data.renderShadows = true;
    }

    void Start()
    {
        if (ship == null)
        {
            Debug.LogError("Trailer: geen RouteMover/schip gevonden. Is Space_VRGame geladen?");
            enabled = false;
            return;
        }

        // Midden van de cockpit (daar richt de camera op), in de ruimte van het schip.
        var cockpit = ship.Find("CockpitAstronaut");
        var bounds = new Bounds(ship.position, Vector3.zero);
        if (cockpit != null)
            foreach (var r in cockpit.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
        shipCenterLocal = ship.InverseTransformPoint(bounds.center);

        if (showDebrisFromStart) ShowAllDebris();
        if (hideSpaceDust)
        {
            var dust = ship.Find("SpaceDust");
            if (dust != null) foreach (var r in dust.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }
        if (placeholderHelmet) AddPlaceholderHelmet();

        // De spelerscamera's blijven bestaan (andere scripts gebruiken Camera.main als "het hoofd"),
        // maar tekenen alleen nog een piepklein, leeg beeld: dat kost bijna niets.
        dummyTarget = new RenderTexture(16, 16, 16);
        foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c != cam && c.GetComponentInParent<HelmetReflection>() == null && c.transform.IsChildOf(ship))
                playerCameras.Add(c);

        shots.Sort((a, b) => a.startDistance.CompareTo(b.startDistance));
    }

    void Update()
    {
        Pedal();
    }

    void LateUpdate()
    {
        if (hideEyesEffect) EyesEffect.Active = false;
        foreach (var c in playerCameras)
        {
            if (c == null || !c.enabled) continue;
            c.targetTexture = dummyTarget;
            c.cullingMask = 0;
        }

        UpdateFinished();
        UpdateCamera();
    }

    // ---------- Trappen (zoals de spatiebalk in BikeInput) ----------

    void Pedal()
    {
        if (bikeInput == null || cadence == null || fKeyboardPresses == null || fKeyboardRevolutions == null) return;
        if (Time.timeSinceLevelLoad < pedalStartDelay || RideFinished) return;

        pressAccumulator += pedalRpm / 60f * cadence.keyboardPressesPerRevolution * Time.deltaTime;
        while (pressAccumulator >= 1f)
        {
            pressAccumulator -= 1f;
            fKeyboardPresses.SetValue(bikeInput, (int)fKeyboardPresses.GetValue(bikeInput) + 1);
            fKeyboardRevolutions.SetValue(bikeInput, (int)fKeyboardRevolutions.GetValue(bikeInput) + 1);
        }
    }

    void UpdateFinished()
    {
        if (RideFinished || routeMover == null || !routeMover.enabled && Distance <= 0f) return;
        bool nearEnd = Distance > RouteLength - 400f;
        bool stopped = shipSpeed != null && shipSpeed.CurrentSpeed < 0.05f;
        if (nearEnd && stopped) slowAtEndTime += Time.deltaTime; else slowAtEndTime = 0f;
        if (Distance >= RouteLength - 0.01f || slowAtEndTime > 1f) RideFinished = true;
    }

    // ---------- Camera ----------

    void UpdateCamera()
    {
        if (shots.Count == 0) return;

        int index = 0;
        for (int i = 0; i < shots.Count; i++)
            if (Distance >= shots[i].startDistance) index = i;

        bool cut = index != current;
        if (cut)
        {
            current = index;
            shotTime = 0f;
            StartShot(shots[current]);
        }
        else shotTime += Time.deltaTime;

        var shot = shots[current];
        Vector3 center = ship.TransformPoint(shipCenterLocal);
        float t = shot.moveSeconds > 0f ? Mathf.Clamp01(shotTime / shot.moveSeconds) : 1f;
        float e = Mathf.SmoothStep(0f, 1f, t);

        Vector3 position;
        switch (shot.kind)
        {
            case ShotKind.Orbit:
                position = center + ship.rotation * (Quaternion.AngleAxis(shot.orbitDegrees * e, Vector3.up) * shot.offsetStart);
                break;
            case ShotKind.Fixed:
            case ShotKind.FlyBy:
                position = fixedPosition;
                break;
            default:
                position = center + ship.rotation * Vector3.Lerp(shot.offsetStart, shot.offsetEnd, e);
                break;
        }

        Vector3 target = center;
        if (!string.IsNullOrEmpty(shot.lookAt) && TryGetCenter(shot.lookAt, out Vector3 other))
            target = Vector3.Lerp(center, other, shot.lookAtWeight);

        Vector3 dir = target - position;
        Quaternion wanted = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir, ship.up) : cam.transform.rotation;
        cam.transform.position = position;
        cam.transform.rotation = cut ? wanted
            : Quaternion.Slerp(cam.transform.rotation, wanted, 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime));
        cam.fieldOfView = shot.fov;
    }

    void StartShot(Shot shot)
    {
        Vector3 center = ship.TransformPoint(shipCenterLocal);
        if (shot.kind == ShotKind.Fixed)
            fixedPosition = center + ship.rotation * shot.offsetStart;
        else if (shot.kind == ShotKind.FlyBy)
        {
            float d = Mathf.Min(Distance + shot.flyByAhead, RouteLength);
            routeMover.route.Evaluate(d / RouteLength, out var p, out var tangent, out var up);
            var rot = Quaternion.LookRotation((Vector3)tangent, (Vector3)up);
            fixedPosition = (Vector3)p + (center - ship.position) + rot * shot.offsetStart;
        }
    }

    bool TryGetCenter(string path, out Vector3 center)
    {
        if (!lookTargets.TryGetValue(path, out var renderers))
        {
            var go = GameObject.Find(path);
            renderers = go != null ? go.GetComponentsInChildren<Renderer>() : new Renderer[0];
            lookTargets[path] = renderers;
            if (go == null) Debug.LogWarning("Trailer: object '" + path + "' niet gevonden (shot kijkt dan naar het schip).");
        }

        center = Vector3.zero;
        int n = 0;
        Bounds b = default;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            if (n == 0) b = r.bounds; else b.Encapsulate(r.bounds);
            n++;
        }
        if (n == 0) return false;
        center = b.center;
        return true;
    }

    // ---------- Illusies ----------

    void ShowAllDebris()
    {
        const BindingFlags bf = BindingFlags.NonPublic | BindingFlags.Instance;
        var fRenderers = typeof(DebrisFadeIn).GetField("renderers", bf);
        var fStarted = typeof(DebrisFadeIn).GetField("started", bf);
        if (fRenderers == null || fStarted == null) return;
        foreach (var fade in FindObjectsByType<DebrisFadeIn>(FindObjectsSortMode.None))
        {
            // 'started' op true: een latere StartFade() (vanuit de route) doet dan niets meer.
            fStarted.SetValue(fade, true);
            if (fRenderers.GetValue(fade) is Renderer[] list)
                foreach (var r in list) if (r != null) r.enabled = true;
        }
    }

    void AddPlaceholderHelmet()
    {
        Transform head = null;
        foreach (var t in ship.GetComponentsInChildren<Transform>())
            if (t.name == "head.42") { head = t; break; }
        if (head == null) return;

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var white = new Material(lit) { name = "TrailerHelmet" };
        white.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.9f));
        white.SetFloat("_Smoothness", 0.55f);
        var visor = new Material(lit) { name = "TrailerVisor" };
        visor.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f));
        visor.SetFloat("_Metallic", 1f);
        visor.SetFloat("_Smoothness", 0.95f);

        Vector3 forward = ship.forward;
        var helmet = Primitive(PrimitiveType.Sphere, "TrailerPlaceholderHelmet", white);
        helmet.position = head.position + ship.up * 0.13f;
        helmet.rotation = ship.rotation;
        helmet.localScale = Vector3.one * 0.34f;
        helmet.SetParent(head, true);

        var v = Primitive(PrimitiveType.Sphere, "TrailerPlaceholderVisor", visor);
        v.SetParent(helmet, false);
        v.localPosition = new Vector3(0f, 0.02f, 0.2f);
        v.localScale = new Vector3(0.78f, 0.6f, 0.7f);
    }

    static Transform Primitive(PrimitiveType type, string name, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
    }

    void OnDestroy()
    {
        if (dummyTarget != null) dummyTarget.Release();
    }

    // ---------- Standaard shots ----------

    [ContextMenu("Standaard shots invullen")]
    void Reset()
    {
        shots = new List<Shot>
        {
            new Shot { name = "Opening: aarde", startDistance = 0f, kind = ShotKind.Follow,
                       offsetStart = new Vector3(-7f, 2.5f, 16f), offsetEnd = new Vector3(-4.5f, 1.2f, 8f),
                       moveSeconds = 12f, fov = 40f },
            new Shot { name = "Achtervolging", startDistance = 150f, kind = ShotKind.Follow,
                       offsetStart = new Vector3(3.5f, 1.2f, -8f), offsetEnd = new Vector3(2f, 1.8f, -5.5f),
                       moveSeconds = 8f, fov = 45f },
            new Shot { name = "Rondje rond het schip", startDistance = 330f, kind = ShotKind.Orbit,
                       offsetStart = new Vector3(0f, 1.6f, -6.5f), orbitDegrees = 150f, moveSeconds = 10f, fov = 45f },
            new Shot { name = "ISS komt eraan", startDistance = 520f, kind = ShotKind.Follow,
                       offsetStart = new Vector3(-4f, 0.6f, -7f), offsetEnd = new Vector3(-3f, 1.2f, -5f),
                       moveSeconds = 10f, lookAt = "BlockoutSpaceV001/ISS", lookAtWeight = 0.35f, fov = 55f },
            new Shot { name = "Onder het ISS", startDistance = 600f, kind = ShotKind.Follow,
                       offsetStart = new Vector3(4f, -2f, 5f), offsetEnd = new Vector3(5f, -2.5f, -1f),
                       moveSeconds = 12f, lookAt = "BlockoutSpaceV001/ISS", lookAtWeight = 0.12f, fov = 55f },
            new Shot { name = "Weg van het ISS", startDistance = 700f, kind = ShotKind.Follow,
                       offsetStart = new Vector3(0f, 6f, -12f), offsetEnd = new Vector3(0f, 2.5f, -7f),
                       moveSeconds = 8f, fov = 45f },
            new Shot { name = "Ruimteafval: flyby", startDistance = 1080f, kind = ShotKind.FlyBy,
                       offsetStart = new Vector3(9f, 1.5f, 0f), flyByAhead = 90f, fov = 40f },
            new Shot { name = "Ruimteafval: tussen de stukken", startDistance = 1170f, kind = ShotKind.Orbit,
                       offsetStart = new Vector3(-5f, 1.2f, 3f), orbitDegrees = -120f, moveSeconds = 14f,
                       lookAt = "BlockoutSpaceV001/SpaceDebris/TechnopolisTower", lookAtWeight = 0.2f, fov = 50f },
            new Shot { name = "Op weg naar de Tesla", startDistance = 1300f, kind = ShotKind.Follow,
                       offsetStart = new Vector3(2.5f, -1f, -9f), offsetEnd = new Vector3(1.5f, 0.5f, -6f),
                       moveSeconds = 10f, fov = 45f },
            new Shot { name = "Tesla", startDistance = 1740f, kind = ShotKind.Follow,
                       offsetStart = new Vector3(-6f, 2.5f, -4f), offsetEnd = new Vector3(-4f, 1.5f, 3f),
                       moveSeconds = 16f, lookAt = "BlockoutSpaceV001/TeslaRoadster", lookAtWeight = 0.45f, fov = 50f },
            new Shot { name = "Naar de asteroïden", startDistance = 1850f, kind = ShotKind.Orbit,
                       offsetStart = new Vector3(4f, 2f, -6f), orbitDegrees = 120f, moveSeconds = 12f, fov = 45f },
            new Shot { name = "Asteroïden", startDistance = 2380f, kind = ShotKind.Follow,
                       offsetStart = new Vector3(1.5f, 2.5f, -9f), offsetEnd = new Vector3(1f, 2f, -7f),
                       moveSeconds = 12f, lookAt = "BlockoutSpaceV001/Asteroids", lookAtWeight = 0.1f, fov = 55f },
            new Shot { name = "Aankomst bij de maan", startDistance = 2520f, kind = ShotKind.Follow,
                       offsetStart = new Vector3(-3f, 1.5f, -6f), offsetEnd = new Vector3(-6f, 3.5f, -16f),
                       moveSeconds = 18f, lookAt = "BlockoutSpaceV001/Moon", lookAtWeight = 0.05f, fov = 45f },
        };
    }
}
