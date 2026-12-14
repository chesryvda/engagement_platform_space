using UnityEngine;

/// <summary>
/// A lamp in the cockpit that lights up while the ship is in a slowdown zone, so you also SEE that the ship
/// slows down (or, with "On Outside Zones", the opposite: it burns while the ship is not in a slowdown zone). It switches on when a slowdown starts (FocusStops.InStop) and off when the ship has sped up
/// again and the zone is over. It fades in and out smoothly, like a bulb warming up and cooling down.
/// - The lamp's own material glows (emission); an optional small point light casts the glow on the dashboard.
/// Reads FocusStops (its public InStop) and never changes it.
/// </summary>
public class SlowdownLight : MonoBehaviour
{
    public FocusStops focusStops;
    [Tooltip("The lamp itself (its material gets an emission glow).")]
    public Renderer lamp;
    [Tooltip("Optional small light that shines on the dashboard around the lamp.")]
    public Light glow;
    [Tooltip("Off: the lamp burns during a slowdown zone. On: the opposite, it burns while the ship is NOT in a slowdown zone (e.g. a white 'cruising' lamp).")]
    public bool onOutsideZones;

    [Header("Look")]
    [ColorUsage(false, true)] public Color glowColor = new Color(1f, 0.5f, 0.08f);
    [Tooltip("How bright the lamp glows when on.")]
    public float brightness = 4f;
    [Tooltip("Intensity of the point light when on.")]
    public float lightIntensity = 0.6f;
    [Tooltip("Seconds it takes to fade in or out.")]
    public float fadeTime = 0.6f;

    [Header("Live (read only)")]
    [SerializeField, Range(0f, 1f)] private float on;

    private Material material;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    void Start()
    {
        if (lamp != null)
        {
            material = lamp.material; // own copy, so only this lamp changes
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        Apply(0f);
    }

    void Update()
    {
        bool slowing = focusStops != null && focusStops.InStop;
        bool burn = onOutsideZones ? !slowing : slowing;
        on = Mathf.MoveTowards(on, burn ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
        Apply(Mathf.SmoothStep(0f, 1f, on)); // eased: a soft start and a soft end, like a bulb
    }

    private void Apply(float level)
    {
        if (material != null) material.SetColor(EmissionId, glowColor * (brightness * level));
        if (glow != null)
        {
            glow.intensity = lightIntensity * level;
            glow.enabled = level > 0.001f;
        }
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
