using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Live reflection in the astronaut's helmet visor.
/// - A small capture camera sits inside the helmet, attached to the head bone, so it moves and turns with the head.
///   It renders the surroundings (the passing ship, the Earth, the stars) into a cubemap.
/// - The visor uses the VisorReflection shader, which shows that cubemap as a mirror. The cubemap is handed to the
///   visor only (MaterialPropertyBlock), so no other object's look changes.
/// - At the start the cubemap is filled once; during the Tesla stop it is kept live by rendering one cube face every
///   "Frames Per Face" frames. The rest of the ride it costs nothing.
/// - Kept cheap, because the visor is a tiny detail: the debris and the belts ("Hide From Reflection") are left out
///   of the capture (thousands of objects that would be a few pixels in the visor), and it draws no shadows.
///   Those objects are put on "Hidden Layer" while playing, a layer only this camera skips; nothing else changes.
/// </summary>
public class HelmetReflection : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Disabled camera inside the helmet that captures the surroundings.")]
    public Camera captureCamera;
    [Tooltip("The astronaut's renderer and the material slot of the visor.")]
    public Renderer astronaut;
    public int visorMaterialIndex = 0;
    public FocusStops focusStops;
    [Tooltip("Name of the stop in FocusStops for the Tesla.")]
    public string stopName = "Tesla";

    [Header("Quality")]
    [Tooltip("Size of each cube face in pixels.")]
    public int resolution = 128;
    [Tooltip("Render one cube face every this many frames (2 = the whole reflection renews every 12 frames).")]
    [Min(1)] public int framesPerFace = 2;
    [Tooltip("Keep the reflection live all the time (for testing).")]
    public bool alwaysOn = false;

    [Header("Left out of the reflection")]
    [Tooltip("Roots whose objects the helmet camera skips (debris, belts, asteroids).")]
    public List<Transform> hideFromReflection = new List<Transform>();
    [Tooltip("Unused layer the hidden objects are moved to while playing. Every other camera and light still sees it.")]
    [Range(8, 31)] public int hiddenLayer = 31;

    [Header("Live (read only)")]
    [SerializeField] private bool active;
    [SerializeField] private int hiddenObjects;

    RenderTexture cube;
    MaterialPropertyBlock block;
    FieldInfo activeStopField;
    int face, frame;
    static readonly int CubeId = Shader.PropertyToID("_Cube");

    void Start()
    {
        activeStopField = typeof(FocusStops).GetField("activeStop", BindingFlags.NonPublic | BindingFlags.Instance);
        if (activeStopField == null)
            Debug.LogWarning("HelmetReflection: can't read the active stop from FocusStops; use 'Always On' instead.");
        if (captureCamera == null || astronaut == null) { enabled = false; return; }

        captureCamera.enabled = false;
        HideObjects();
        var data = captureCamera.GetComponent<UniversalAdditionalCameraData>();
        if (data != null) data.renderShadows = false;

        cube = new RenderTexture(resolution, resolution, 16, RenderTextureFormat.ARGBHalf)
        {
            dimension = UnityEngine.Rendering.TextureDimension.Cube,
            name = "HelmetReflectionCube"
        };
        cube.Create();

        block = new MaterialPropertyBlock();
        astronaut.GetPropertyBlock(block, visorMaterialIndex);
        block.SetTexture(CubeId, cube);
        astronaut.SetPropertyBlock(block, visorMaterialIndex);

        captureCamera.RenderToCubemap(cube, 63); // all six faces once
    }

    // Moves the objects under the roots to the hidden layer and lets only the helmet camera skip that layer.
    void HideObjects()
    {
        hiddenObjects = 0;
        foreach (var root in hideFromReflection)
        {
            if (root == null) continue;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = hiddenLayer;
                hiddenObjects++;
            }
        }
        captureCamera.cullingMask &= ~(1 << hiddenLayer);
    }

    void LateUpdate()
    {
        bool want = alwaysOn;
        if (!want && activeStopField != null && focusStops != null)
            want = (string)activeStopField.GetValue(focusStops) == stopName;
        active = want;
        if (!active) return;

        if (++frame % Mathf.Max(1, framesPerFace) != 0) return;
        captureCamera.RenderToCubemap(cube, 1 << face);
        face = (face + 1) % 6;
    }

    void OnDestroy()
    {
        if (cube != null) { cube.Release(); Destroy(cube); }
    }
}
