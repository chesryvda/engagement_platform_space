using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Audio;
using UnityEngine.Experimental.Video;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Trailer op het pc-scherm (het scherm in de zaal), terwijl de headset gewoon de game toont.
/// - Niemand speelt (rit nog niet gestart, of een paar seconden na het einde): de trailer loopt met muziek,
///   telkens vanaf het begin (het logo).
/// - Tijdens de rit: de trailer loopt zonder geluid (de muziek dooft uit), zodat het kind alleen de game hoort.
/// - Toets 4 / F4 (of numpad 4): wisselen tussen de trailer en het live beeld (wat het kind ziet),
///   bv. om te checken of alles goed gaat. Na de rit springt het scherm vanzelf terug naar de trailer.
/// - Het beeld is een Screen Space Overlay-canvas: dat verschijnt alleen op het pc-scherm, nooit in de headset.
///   Panelen die met OnGUI tekenen (bedieningspaneel 1/F1, fps 2/F2) blijven erboven zichtbaar.
/// - Geluid (Windows): de muziek gaat via NAudio (ScreenAudioOut) rechtstreeks naar de geluidsuitgang van het
///   scherm, niet via Unity. Zo blijft het spelgeluid in de headset en hoort het kind de trailermuziek nooit.
///   Wordt die uitgang niet gevonden, dan blijft de trailer stil. Op de Mac (ontwikkelen) speelt Unity ze zelf af.
/// - De video staat in StreamingAssets. Leest RouteMover alleen, verandert niets aan de rit.
/// </summary>
public class ScreenTrailer : MonoBehaviour
{
    public RouteMover routeMover;
    [Tooltip("Videobestand in Assets/StreamingAssets.")]
    public string fileName = "TechnopolisTrailer.mp4";

    [Header("Geluid")]
    [Tooltip("Muziek van de trailer als niemand speelt.")]
    public bool soundWhenIdle = true;
    [Tooltip("Windows: naam (of een deel ervan) van de geluidsuitgang van het scherm, bv. 'LG' of 'NVIDIA'. " +
             "Leeg = automatisch: de standaarduitgang als dat geen headset is, anders de eerste uitgang die geen headset is. " +
             "Bij de start staan alle uitgangen in de console. De muziek gaat nooit naar de headset.")]
    public string screenAudioDevice = "";
    [Range(0f, 1f)] public float volume = 1f;
    [Tooltip("Seconden waarin de muziek uitdooft als de rit start.")]
    public float soundFadeOut = 1f;

    [Header("Wachten")]
    [Tooltip("Zoveel seconden na het einde van de rit (het eindlogo in de headset) geldt het weer als 'niemand speelt'.")]
    public float idleAfterFinish = 8f;
    [Tooltip("In de Editor zonder headset start het live beeld (handig om te testen). In een build start altijd de trailer.")]
    public bool liveInEditorWithoutHeadset = true;

    [Header("Live (alleen kijken)")]
    [SerializeField] private bool showingTrailer;
    [SerializeField] private bool idle;
    [SerializeField] private string usedAudioDevice = "";

    // Onthouden over een herstart van de scène (3 / F5) heen.
    private static bool liveView;
    private static bool choiceMade;

    private VideoPlayer player;
    private RenderTexture target;
    private Canvas canvas;
    private float soundLevel;
    private float finishedTime = -1f;
    private bool wasIdle;
    private GameViewRenderMode previousMirror;
    private bool mirrorStored;

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    private ScreenAudioOut screenAudio;
    private AudioSampleProvider samples;
    private NativeArray<float> sampleBuffer;
    private float[] floats;
    private byte[] bytes;
#endif

    void Start()
    {
        // In de trailer-opname (Space_Trailer bovenop de spelscène) niet nodig.
        if (FindFirstObjectByType<TrailerDirector>() != null) { enabled = false; return; }
        if (routeMover == null) routeMover = FindFirstObjectByType<RouteMover>(FindObjectsInactive.Include);

        if (!choiceMade)
        {
            liveView = Application.isEditor && liveInEditorWithoutHeadset && !XRSettings.isDeviceActive;
            choiceMade = true;
        }

        BuildScreen();

        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.Url;
        player.url = System.IO.Path.Combine(Application.streamingAssetsPath, fileName);
        player.isLooping = true;
        player.skipOnDrop = true;
        // Op de gewone klok, niet op die van het geluid: anders blijft het beeld hangen als de geluidsuitgang
        // stilvalt of wisselt (bv. de headset via Quest Link).
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = target;
        player.controlledAudioTrackCount = 1;
        player.EnableAudioTrack(0, true);
        SetupAudio();
        player.errorReceived += (p, message) => Debug.LogWarning("ScreenTrailer: " + message + " (" + p.url + ")");
        player.Prepare();

        idle = wasIdle = IsIdle();
        soundLevel = 0f;
        Apply();
    }

    void Update()
    {
        if (TogglePressed())
        {
            liveView = !liveView;
            Apply();
        }

        idle = IsIdle();
        if (idle && !wasIdle)
        {
            // De rit is voorbij: terug naar de trailer, vanaf het begin (het logo) en met muziek.
            liveView = false;
            if (player.isPrepared) player.time = 0;
            Apply();
        }
        wasIdle = idle;

        // Muziek: aan als niemand speelt, zacht uitdoven zodra de rit start.
        float wanted = idle && soundWhenIdle ? 1f : 0f;
        soundLevel = Mathf.MoveTowards(soundLevel, wanted, Time.unscaledDeltaTime / Mathf.Max(0.01f, soundFadeOut));
        PlayAudio(soundLevel * volume);
    }

    // ---------- Geluid ----------

    private void SetupAudio()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        // Windows: de samples zelf ophalen en via NAudio naar het scherm sturen.
        try
        {
            screenAudio = ScreenAudioOut.Find(screenAudioDevice, out string all);
            Debug.Log("ScreenTrailer: geluidsuitgangen: " + all);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("ScreenTrailer: geluidsuitgangen niet gevonden (" + e.Message + "). De trailer blijft stil.");
            screenAudio = null;
        }
        if (screenAudio == null)
        {
            usedAudioDevice = "(geen: trailer stil)";
            Debug.LogWarning("ScreenTrailer: geen geluidsuitgang voor het scherm gevonden" +
                (string.IsNullOrWhiteSpace(screenAudioDevice) ? "" : " met '" + screenAudioDevice + "' in de naam") + ". De trailer blijft stil.");
            player.audioOutputMode = VideoAudioOutputMode.None;
            return;
        }
        usedAudioDevice = screenAudio.DeviceName;
        Debug.Log("ScreenTrailer: muziek gaat naar '" + usedAudioDevice + "'.");
        player.audioOutputMode = VideoAudioOutputMode.APIOnly;
        player.prepareCompleted += p =>
        {
            if (samples != null || screenAudio == null) return;
            try
            {
                samples = p.GetAudioSampleProvider(0);
                int channels = samples.channelCount;
                sampleBuffer = new NativeArray<float>((int)samples.maxSampleFrameCount * channels, Allocator.Persistent);
                floats = new float[sampleBuffer.Length];
                bytes = new byte[floats.Length * 4];
                screenAudio.Start((int)samples.sampleRate, channels);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("ScreenTrailer: geluid naar '" + usedAudioDevice + "' lukt niet (" + e.Message + "). De trailer blijft stil.");
                screenAudio.Dispose();
                screenAudio = null;
            }
        };
#else
        // Mac (ontwikkelen): Unity speelt de muziek zelf af.
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.SetDirectAudioVolume(0, 0f);
        usedAudioDevice = "(Unity)";
#endif
    }

    private void PlayAudio(float gain)
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (samples == null) return;
        // Alle nieuwe samples ophalen (anders loopt de buffer van de video vol), met het volume erop.
        int channels = samples.channelCount;
        while (samples.availableSampleFrameCount > 0)
        {
            uint frames = samples.ConsumeSampleFrames(sampleBuffer);
            if (frames == 0) break;
            int n = (int)frames * channels;
            if (screenAudio == null) continue;
            NativeArray<float>.Copy(sampleBuffer, floats, n);
            if (gain < 0.999f) for (int i = 0; i < n; i++) floats[i] *= gain;
            System.Buffer.BlockCopy(floats, 0, bytes, 0, n * 4);
            screenAudio.Add(bytes, n * 4);
        }
#else
        player.SetDirectAudioVolume(0, gain);
#endif
    }

    private bool IsIdle()
    {
        if (routeMover == null) return true;
        if (!routeMover.enabled) return true;                          // rit nog niet gestart
        if (routeMover.Distance < routeMover.RouteLength) { finishedTime = -1f; return false; }
        if (finishedTime < 0f) finishedTime = Time.unscaledTime;       // rit net klaar: eerst het eindlogo
        return Time.unscaledTime - finishedTime > idleAfterFinish;
    }

    private void Apply()
    {
        showingTrailer = !liveView;
        canvas.enabled = showingTrailer;

        // Achter de trailer hoeft het zicht uit de headset niet naar het pc-scherm gekopieerd te worden.
        // Live: weer het zicht uit de headset (standaard het linkeroog). Zonder headset blijft dit ongemoeid.
        if (XRSettings.isDeviceActive)
        {
            if (!mirrorStored)
            {
                previousMirror = XRSettings.gameViewRenderMode;
                if (previousMirror == GameViewRenderMode.None) previousMirror = GameViewRenderMode.LeftEye;
                mirrorStored = true;
            }
            XRSettings.gameViewRenderMode = showingTrailer ? GameViewRenderMode.None : previousMirror;
        }

        // De trailer loopt altijd door (ook tijdens het live beeld): terugwisselen toont hem waar hij nu is.
        if (!player.isPlaying) player.Play();
    }

    private void BuildScreen()
    {
        target = new RenderTexture(1920, 1080, 0) { name = "ScreenTrailer" };

        var go = new GameObject("ScreenTrailerCanvas");
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;

        // Zwarte achtergrond, met daarop de video in 16:9 (zwarte balken als het scherm een andere vorm heeft).
        var black = new GameObject("Black").AddComponent<Image>();
        black.transform.SetParent(go.transform, false);
        black.color = Color.black;
        Stretch(black.rectTransform);

        var video = new GameObject("Video").AddComponent<RawImage>();
        video.transform.SetParent(go.transform, false);
        video.texture = target;
        Stretch(video.rectTransform);
        var fit = video.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 16f / 9f;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    private static bool TogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame || k.f4Key.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4) || Input.GetKeyDown(KeyCode.F4);
#endif
    }

    void OnDestroy()
    {
        if (mirrorStored) XRSettings.gameViewRenderMode = previousMirror;
        if (target != null) target.Release();
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        screenAudio?.Dispose();
        screenAudio = null;
        if (sampleBuffer.IsCreated) sampleBuffer.Dispose();
#endif
    }
}
