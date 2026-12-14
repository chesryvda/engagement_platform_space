using UnityEngine;

/// <summary>
/// The cockpit windows slowly fog up from all the breathing. Starts quietly a little after the alarm: a thin haze
/// along the lower edge of the glass that creeps up, uneven like real condensation, and gets thicker and thicker
/// until you can hardly see anything through the windows.
/// It follows TelemetryScreen.Distress, so it fits every pedalling speed.
/// The fog is a thin layer on the inside of the real canopy glass (shader EngagementPlatform/GlassFog), so the
/// dashboard and the screens stay clear. It is switched off until it is needed, so it costs nothing before that.
/// </summary>
public class GlassFog : MonoBehaviour
{
    public TelemetryScreen telemetry;
    [Tooltip("The fog layer: same mesh as the canopy glass, with M_GlassFog.")]
    public Renderer layer;
    [Tooltip("The ship: the fog pattern is fixed to it.")]
    public Transform ship;
    [Tooltip("When the fog starts and when the windows are completely fogged up (0 = the alarm starts, 1 = the eyes have blinked twice).")]
    [Range(0f, 1f)] public float fogFrom = 0.2f, fogFull = 0.85f;

    [Header("Live (read only)")]
    [SerializeField, Range(0f, 1f)] private float amount;

    private MaterialPropertyBlock block;
    private static readonly int AmountId = Shader.PropertyToID("_Amount"), ToShipId = Shader.PropertyToID("_ToShip");

    void Start()
    {
        block = new MaterialPropertyBlock();
        if (layer != null) layer.enabled = false;
    }

    void LateUpdate()
    {
        if (layer == null || telemetry == null) return;
        amount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fogFrom, fogFull, telemetry.Distress));
        layer.enabled = amount > 0f;
        if (amount <= 0f) return;

        block.SetFloat(AmountId, amount);
        block.SetMatrix(ToShipId, ship.worldToLocalMatrix * layer.localToWorldMatrix);
        layer.SetPropertyBlock(block);
    }
}
