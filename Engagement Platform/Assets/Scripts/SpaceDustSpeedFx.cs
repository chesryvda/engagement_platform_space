using UnityEngine;

// Laat het ruimtestof meegroeien met de snelheid van het schip.
// - In een scene (traag): stipjes, rustig.
// - In een tussenstuk (snel): meer stof, helderder en de stipjes rekken uit tot korte streepjes.
// - Ertussen groeit alles geleidelijk mee, zoals de snelheid zelf.
// - Tijdens een stop (FocusStops) wordt het stof wat zachter (stopVisibility) en drijft het traag voorbij,
//   zoals stilstaand stof dat je langzaam passeert. stopVisibility = 0 geeft het oude gedrag: het stof verdwijnt.
// - Optrekken (harder trappen): streepjes worden langer, feller en er komt meer stof bij.
//   Vertragen: kortere, doffere streepjes. Zo zie je meteen dat je trappen iets doet.
// Leest alleen ShipSpeed.CurrentSpeed en FocusStops.InStop; de bestaande scripts worden niet aangepast.
[RequireComponent(typeof(ParticleSystem))]
public class SpaceDustSpeedFx : MonoBehaviour
{
    [Header("Bron")]
    [Tooltip("Laat leeg: wordt automatisch gevonden.")]
    public ShipSpeed shipSpeed;
    [Tooltip("Laat leeg: wordt automatisch gevonden. Tijdens een stop wordt het stof zachter (zie stopVisibility).")]
    public FocusStops focusStops;

    [Header("Stops")]
    [Tooltip("Hoe lang het stof erover doet om te verdwijnen bij het afremmen (seconden).")]
    [Min(0.05f)] public float stopFadeTime = 1.5f;
    [Tooltip("Hoe lang het stof erover doet om terug te komen zodra het schip weer optrekt (seconden).")]
    [Min(0.05f)] public float returnFadeTime = 0.5f;
    [Tooltip("Hoe zichtbaar het stof blijft tijdens een stop. 0 = verdwijnt helemaal (oude gedrag), 1 = blijft even helder. " +
             "Het stof hangt stil in de ruimte, dus bij een stop zie je het traag voorbij drijven.")]
    [Range(0f, 1f)] public float stopVisibility = 0.6f;
    [Tooltip("Tijdens een stop komt er zoveel stof bij alsof het schip aan deze snelheid (m/s) vliegt, zodat de wolk niet uitsterft. 0 = geen nieuw stof.")]
    [Min(0f)] public float stopDriftSpeed = 12f;

    [Header("Wanneer begint het effect (m/s)")]
    [Tooltip("Op of onder deze snelheid: geen effect (de langzame scenes).")]
    public float slowSpeed = 16f;
    [Tooltip("Op of boven deze snelheid: volledig effect (de snelle tussenstukken).")]
    public float fastSpeed = 32f;
    [Tooltip("Hoe snel het effect meebeweegt. Groter = sneller, kleiner = rustiger.")]
    public float smoothing = 6f;

    [Header("Uitrekken")]
    [Tooltip("Hoeveel de stipjes uitrekken. 0 = nooit, hoger = langere streepjes.")]
    [Range(0f, 0.2f)] public float maxStretch = 0.1f;

    [Header("Hoeveelheid en helderheid")]
    [Tooltip("Extra hoeveelheid stof bij volledige snelheid (1 = niets extra).")]
    [Range(1f, 3f)] public float fastDensityMultiplier = 1.5f;
    [Tooltip("Helderheid (doorzichtigheid) in een scene.")]
    [Range(0f, 1f)] public float slowBrightness = 0.9f;
    [Tooltip("Helderheid bij volledige snelheid.")]
    [Range(0f, 1f)] public float fastBrightness = 1f;

    [Header("Optrekken en vertragen")]
    [Tooltip("Versnelling (m/s per seconde) die telt als 'volop optrekken'. 0 = de Acceleration van ShipSpeed.")]
    public float referenceAcceleration = 0f;
    [Tooltip("Hoeveel langer de streepjes worden tijdens volop optrekken (0.8 = 80% langer).")]
    [Range(0f, 2f)] public float accelStretchBoost = 0.8f;
    [Tooltip("Hoeveel extra stof er bijkomt tijdens volop optrekken (0.4 = 40% meer).")]
    [Range(0f, 1f)] public float accelDensityBoost = 0.4f;
    [Tooltip("Hoeveel feller het stof oplicht tijdens volop optrekken.")]
    [Range(0f, 1f)] public float accelGlow = 0.35f;
    [Tooltip("Hoeveel korter de streepjes worden tijdens volop vertragen (0.5 = de helft).")]
    [Range(0f, 1f)] public float decelStretchCut = 0.5f;
    [Tooltip("Hoeveel doffer het stof wordt tijdens volop vertragen.")]
    [Range(0f, 1f)] public float decelDim = 0.35f;
    [Tooltip("Hoe snel het effect opkomt als je harder trapt (seconden).")]
    [Min(0.01f)] public float accelAttack = 0.25f;
    [Tooltip("Hoe snel het effect wegebt als de snelheid stabiel wordt (seconden).")]
    [Min(0.01f)] public float accelRelease = 0.6f;

    [Header("Live (alleen kijken)")]
    [SerializeField, Range(0f, 1f)] private float intensity;
    [SerializeField, Range(0f, 1f)] private float visible = 1f;
    [Tooltip("-1 = volop vertragen, 0 = constante snelheid, 1 = volop optrekken.")]
    [SerializeField, Range(-1f, 1f)] private float accel;

    private float lastSpeed = -1f;

    private ParticleSystemRenderer rend;
    private ParticleSystem ps;
    private SpaceDustSettings settings;
    private MaterialPropertyBlock block;
    private Color baseColor = Color.white;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    void Awake()
    {
        rend = GetComponent<ParticleSystemRenderer>();
        ps = GetComponent<ParticleSystem>();
        settings = GetComponent<SpaceDustSettings>();
        block = new MaterialPropertyBlock();
        if (rend.sharedMaterial != null && rend.sharedMaterial.HasProperty(BaseColorId))
            baseColor = rend.sharedMaterial.GetColor(BaseColorId);
        rend.velocityScale = 0f;
        rend.lengthScale = 1f;
    }

    void Start()
    {
        if (shipSpeed == null) shipSpeed = FindFirstObjectByType<ShipSpeed>();
        if (focusStops == null) focusStops = FindFirstObjectByType<FocusStops>();
    }

    void Update()
    {
        if (shipSpeed == null) return;

        float target = Mathf.InverseLerp(slowSpeed, Mathf.Max(slowSpeed + 0.01f, fastSpeed), shipSpeed.CurrentSpeed);
        intensity = Mathf.Lerp(intensity, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));

        // Afremmen of glijden bij een stop? Dan zacht laten verdwijnen. Zodra het schip weer optrekt, snel terug.
        bool inStop = focusStops != null && focusStops.isActiveAndEnabled && focusStops.SlowingOrGliding;
        float visibleTarget = inStop ? stopVisibility : 1f;
        visible = Mathf.MoveTowards(visible, visibleTarget, Time.deltaTime / (visible > visibleTarget ? stopFadeTime : returnFadeTime));

        // 0. Optrekken of vertragen? Verandering van de snelheid, -1..1, rustig afgevlakt.
        //    Tijdens een stop telt het niet (daar regelt FocusStops de snelheid, niet de trapper).
        float speed = shipSpeed.CurrentSpeed;
        float dt = Time.deltaTime;
        float accelTarget = 0f;
        if (lastSpeed >= 0f && dt > 0f && !inStop)
        {
            float reference = referenceAcceleration > 0f ? referenceAcceleration : Mathf.Max(0.1f, shipSpeed.acceleration);
            accelTarget = Mathf.Clamp((speed - lastSpeed) / dt / reference, -1f, 1f);
        }
        lastSpeed = speed;
        float accelTime = Mathf.Abs(accelTarget) > Mathf.Abs(accel) ? accelAttack : accelRelease;
        accel = Mathf.Lerp(accel, accelTarget, 1f - Mathf.Exp(-dt / accelTime));
        float speedingUp = Mathf.Max(accel, 0f);
        float slowingDown = Mathf.Max(-accel, 0f);

        // 1. Uitrekken: gewone stip in een scene, uitgerekt streepje bij snelheid (langer bij optrekken, korter bij vertragen)
        if (intensity > 0.02f)
        {
            if (rend.renderMode != ParticleSystemRenderMode.Stretch) rend.renderMode = ParticleSystemRenderMode.Stretch;
            float stretchMul = 1f + accelStretchBoost * speedingUp - decelStretchCut * slowingDown;
            rend.cameraVelocityScale = intensity * maxStretch * stretchMul;
        }
        else if (rend.renderMode != ParticleSystemRenderMode.Billboard)
        {
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.cameraVelocityScale = 0f;
        }

        // 2. Hoeveelheid. Tijdens een stop alleen als het stof zichtbaar blijft (stopVisibility > 0).
        var emission = ps.emission;
        bool keepDust = !inStop || stopVisibility > 0f;
        if (settings != null) settings.SetSpeedFactor(Mathf.Lerp(1f, fastDensityMultiplier, intensity)
                                                      * (1f + accelDensityBoost * speedingUp) * (keepDust ? 1f : 0f));

        // 2b. Bij een stop vliegt het schip zo traag dat er per meter te weinig stof bijkomt en de wolk uitsterft.
        //     Dan wat stof per seconde bijmaken, alsof het schip aan stopDriftSpeed vliegt.
        float topUp = 0f;
        if (inStop && keepDust && stopDriftSpeed > speed)
            topUp = emission.rateOverDistance.constant * (stopDriftSpeed - speed);
        if (!Mathf.Approximately(emission.rateOverTime.constant, topUp)) emission.rateOverTime = topUp;

        // 3. Helderheid (feller bij optrekken, doffer bij vertragen)
        rend.GetPropertyBlock(block);
        var c = baseColor;
        float glow = 1f + accelGlow * speedingUp;
        c.r *= glow; c.g *= glow; c.b *= glow;
        c.a = baseColor.a * Mathf.Lerp(slowBrightness, fastBrightness, intensity) * (1f - decelDim * slowingDown) * visible;
        block.SetColor(BaseColorId, c);
        rend.SetPropertyBlock(block);
    }
}
