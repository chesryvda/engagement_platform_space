using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hides the space debris (the field you fly through and the belt around the Earth) when the game starts,
/// and fades it in once StartFade() is called. RouteMover calls StartFade() when the ship enters the
/// section after the satellite (set up in the route segment's "On Enter" event).
/// During the fade the renderers use temporary copies of their materials; afterwards the normal materials are
/// put back, so the debris costs nothing extra once it is visible.
/// - Normal opaque URP Lit materials fade with a fine pixel pattern (dither, shader LitDitherFade): they stay
///   opaque while fading in, so they keep their cheap rendering. Making 1600+ objects transparent at once made
///   the frame time about 7x heavier for the whole fade.
/// - The dither copies are prepared in the Editor as material assets (right-click > Prepare Dither Materials),
///   so the shader variants are also in a build. Other materials (glass, special shaders, alpha-clipped ones)
///   still fade with a transparent copy, as before.
/// </summary>
public class DebrisFadeIn : MonoBehaviour
{
    [Tooltip("Objects whose renderers are hidden at the start and faded in (e.g. Space_Debris and Space_Debris_Belt).")]
    public List<Transform> roots = new List<Transform>();

    [Tooltip("How long the fade-in takes, in seconds.")]
    [Min(0.1f)] public float fadeDuration = 4f;

    [Tooltip("Hide the debris when Play starts. Turn off to keep it visible from the start (for testing).")]
    public bool hideOnStart = true;

    [Header("Dither fade (cheap, stays opaque)")]
    [Tooltip("Shader Hidden/EngagementPlatform/LitDitherFade.")]
    public Shader ditherShader;
    [Tooltip("Filled by 'Prepare Dither Materials': the original materials and their dither copies (same order).")]
    [SerializeField] private List<Material> ditherSources = new List<Material>();
    [SerializeField] private List<Material> ditherTwins = new List<Material>();

    // Switching 1600+ renderers on (and their materials over) in one frame cost ~5 ms plus a heavy first GPU
    // frame. They are switched in groups of this size, one group per frame, while the fade is still at ~0.
    const int RenderersPerFrame = 200;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    Renderer[] renderers;
    Material[][] originalMaterials;
    Material[][] fadedMaterials;
    Material[] copies;
    Color[] baseColors;
    bool[] hasBaseColor;
    bool started;

    void Awake()
    {
        var list = new List<Renderer>();
        foreach (var root in roots)
            if (root != null) list.AddRange(root.GetComponentsInChildren<Renderer>(true));
        renderers = list.ToArray();

        originalMaterials = new Material[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++)
        {
            originalMaterials[i] = renderers[i].sharedMaterials;
            if (hideOnStart) renderers[i].enabled = false;
        }
        PrepareCopies();
    }

    // Everything the fade needs is made here, while the scene loads, so the moment the fade starts only has to
    // switch renderers on. (Making the copies when the fade started gave a ~25 ms hitch: material copies,
    // 330 KB of garbage and code that ran for the first time.) The copies are only put on the renderers when
    // the fade starts, so other scripts still see the normal materials in their Start.
    void PrepareCopies()
    {
        // One fade copy per original material, shared by all renderers that use it.
        var copyOf = new Dictionary<Material, Material>();
        var copyList = new List<Material>();
        fadedMaterials = new Material[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++)
        {
            var mats = originalMaterials[i];
            var faded = new Material[mats.Length];
            for (int m = 0; m < mats.Length; m++)
            {
                var src = mats[m];
                if (src == null) continue;
                if (!copyOf.TryGetValue(src, out var copy))
                {
                    int twin = ditherSources.IndexOf(src);
                    copy = twin >= 0 && ditherTwins[twin] != null
                        ? new Material(ditherTwins[twin]) { name = src.name + " (dither fade)" }
                        : MakeTransparent(src);
                    copyOf[src] = copy;
                    copyList.Add(copy);
                }
                faded[m] = copy;
            }
            fadedMaterials[i] = faded;
        }

        copies = copyList.ToArray();
        baseColors = new Color[copies.Length];
        hasBaseColor = new bool[copies.Length];
        for (int c = 0; c < copies.Length; c++)
        {
            hasBaseColor[c] = copies[c].HasProperty(BaseColorId);
            baseColors[c] = hasBaseColor[c] ? copies[c].GetColor(BaseColorId) : Color.white;
        }
        SetAlpha(0f);
    }

    /// <summary>Starts the fade-in. Safe to call more than once.</summary>
    public void StartFade()
    {
        if (started) return;
        started = true;
        StartCoroutine(Fade());
    }

    IEnumerator Fade()
    {
        // Debris that is already visible (hideOnStart off) switches over at once, so it doesn't flicker.
        int perFrame = hideOnStart ? RenderersPerFrame : int.MaxValue;
        int next = 0;
        float t = 0f;
        SetAlpha(0f);
        while (t < fadeDuration)
        {
            // Groups of renderers come on during the first frames. The fade is still at (almost) 0 then:
            // after 10 frames at 90 fps it is at 0.2% of full, so nobody can see which group came first.
            for (int end = Mathf.Min(renderers.Length, next + perFrame); next < end; next++)
            {
                if (renderers[next] == null) continue;
                renderers[next].sharedMaterials = fadedMaterials[next];
                renderers[next].enabled = true;
            }
            yield return null;
            t += Time.deltaTime;
            SetAlpha(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / fadeDuration)));
        }
        // Very short fade, or a frame hitch: make sure all renderers are on.
        for (; next < renderers.Length; next++)
        {
            if (renderers[next] == null) continue;
            renderers[next].sharedMaterials = fadedMaterials[next];
            renderers[next].enabled = true;
        }
        SetAlpha(1f);

        // Back to the normal materials, a group per frame. At full alpha the dither copy looks the same as the
        // normal material, so the switch can't be seen.
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null) renderers[i].sharedMaterials = originalMaterials[i];
            if (hideOnStart && (i + 1) % RenderersPerFrame == 0) yield return null;
        }
        foreach (var copy in copies) Destroy(copy);
    }

    void SetAlpha(float alpha)
    {
        for (int i = 0; i < copies.Length; i++)
        {
            if (!hasBaseColor[i]) continue;
            var c = baseColors[i];
            c.a *= alpha;
            copies[i].SetColor(BaseColorId, c);
        }
    }

    // Only plain opaque URP Lit materials can use the dither fade.
    public static bool CanDither(Material m)
    {
        return m != null && m.shader != null && m.shader.name == "Universal Render Pipeline/Lit"
            && (!m.HasProperty("_Surface") || m.GetFloat("_Surface") < 0.5f)
            && !m.IsKeywordEnabled("_ALPHATEST_ON");
    }

#if UNITY_EDITOR
    /// <summary>Makes (or refreshes) a dither-fade copy of every plain Lit material under the roots, as assets.</summary>
    [ContextMenu("Prepare Dither Materials")]
    public void PrepareDitherMaterials()
    {
        if (ditherShader == null) ditherShader = Shader.Find("Hidden/EngagementPlatform/LitDitherFade");
        const string folder = "Assets/Materials/DitherFade";
        if (!UnityEditor.AssetDatabase.IsValidFolder(folder)) UnityEditor.AssetDatabase.CreateFolder("Assets/Materials", "DitherFade");
        ditherSources.Clear();
        ditherTwins.Clear();
        foreach (var root in roots)
        {
            if (root == null) continue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (!CanDither(m) || ditherSources.Contains(m)) continue;
                    string path = folder + "/" + m.name + "_DitherFade.mat";
                    var twin = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (twin == null) { twin = new Material(m); UnityEditor.AssetDatabase.CreateAsset(twin, path); }
                    else twin.CopyPropertiesFromMaterial(m);
                    twin.shader = ditherShader;
                    twin.renderQueue = m.renderQueue;
                    UnityEditor.EditorUtility.SetDirty(twin);
                    ditherSources.Add(m);
                    ditherTwins.Add(twin);
                }
        }
        UnityEditor.AssetDatabase.SaveAssets();
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    // Turns a URP Lit (or Simple Lit) material copy into an alpha-blended transparent one.
    static Material MakeTransparent(Material src)
    {
        var m = new Material(src) { name = src.name + " (fade)" };
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
        }
        return m;
    }
}
