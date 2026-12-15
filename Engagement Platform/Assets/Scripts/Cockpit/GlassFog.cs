using UnityEngine;

/// <summary>
/// The inside of the windscreen fogs up from the astronaut's breath, like breathing on a cold window.
/// - Breath is warm and moist, the glass is cold: every breath out (Co2Alarm.Exhale) puts a patch of condensation on
///   the glass in front of the face. Breathing in, most of that patch dries up again.
/// - A bit stays behind every time, so breath by breath the fog spreads to the sides and the top and gets thicker,
///   until you can hardly see anything through the windows. The total follows TelemetryScreen.Distress, so it fits
///   every pedalling speed.
/// - Around the holes in the glass it stays clear: there the moist air is sucked out into space.
/// The fog is a thin layer on the real canopy glass (shader EngagementPlatform/GlassFog), so the dashboard and the
/// screens stay clear. It is switched off until it is needed, so it costs nothing before that.
/// </summary>
[DefaultExecutionOrder(50)] // after Co2Alarm
public class GlassFog : MonoBehaviour
{
    public TelemetryScreen telemetry;
    public Co2Alarm breathing;
    [Tooltip("The fog layer: same mesh as the canopy glass, with M_GlassFog.")]
    public Renderer layer;
    [Tooltip("The ship: the fog pattern is fixed to it.")]
    public Transform ship;
    [Tooltip("Where the breath comes from (ship's own space).")]
    public Vector3 mouth = new Vector3(0.08f, 2.17f, 0.13f);
    [Tooltip("When the fog starts to stay on the glass and when the windows are completely fogged up (0 = the alarm starts, 1 = the eyes have blinked twice).")]
    [Range(0f, 1f)] public float fogFrom = 0.1f, fogFull = 0.85f;
    [Tooltip("Seconds a fresh patch of breath needs to dry up again.")]
    public float dryTime = 1.8f;

    [Header("Live (read only)")]
    [SerializeField, Range(0f, 1f)] private float amount;
    [SerializeField, Range(0f, 1f)] private float breath;

    private MaterialPropertyBlock block;
    private readonly Vector4[] holes = new Vector4[8];
    private static readonly int AmountId = Shader.PropertyToID("_Amount"), BreathId = Shader.PropertyToID("_Breath"),
        ToShipId = Shader.PropertyToID("_ToShip"), MouthId = Shader.PropertyToID("_Mouth"),
        HolesId = Shader.PropertyToID("_Holes"), HoleCountId = Shader.PropertyToID("_HoleCount");

    void Start()
    {
        block = new MaterialPropertyBlock();
        if (layer != null) layer.enabled = false;
    }

    void LateUpdate()
    {
        if (layer == null || telemetry == null || breathing == null) return;
        float dt = Time.deltaTime;
        float exhale = breathing.Exhale;

        breath = Mathf.MoveTowards(breath, exhale, dt / (exhale > breath ? 0.8f : dryTime));
        // What stays behind only grows while breathing out.
        float total = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fogFrom, fogFull, telemetry.Distress));
        if (exhale > 0f && total > amount) amount = Mathf.Lerp(amount, total, 1f - Mathf.Exp(-dt / 0.35f));

        layer.enabled = amount > 0.001f || breath > 0.001f;
        if (!layer.enabled) return;

        int count = 0;
        if (telemetry.collision != null)
            foreach (var hole in telemetry.collision.Holes)
                if (count < holes.Length) holes[count++] = hole;

        block.SetFloat(AmountId, amount);
        block.SetFloat(BreathId, breath);
        block.SetVector(MouthId, mouth);
        block.SetVectorArray(HolesId, holes);
        block.SetFloat(HoleCountId, count);
        block.SetMatrix(ToShipId, ship.worldToLocalMatrix * layer.localToWorldMatrix);
        layer.SetPropertyBlock(block);
    }
}
