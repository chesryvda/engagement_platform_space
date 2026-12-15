using System.Collections;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Media;
#endif

/// <summary>
/// Neemt het beeld van de TrailerDirector op als MP4-video (H.264, zonder geluid).
/// - Alleen in de Unity Editor (gebruikt de ingebouwde video-encoder van de Editor, geen extra package).
/// - De tijd loopt in vaste stappen (Time.captureFramerate): elk beeld duurt precies 1/30 s in de video,
///   ook als de pc trager rendert. De video loopt dus altijd vloeiend, hoe zwaar de scène ook is.
/// - Begint met een korte fade vanuit zwart en eindigt met een fade naar zwart, zodat de video mooi
///   in een lus kan spelen.
/// - Klaar = het schip staat stil bij de maan + 'Tail Seconds'. Daarna stopt Play vanzelf en opent Finder
///   de map met de video (Engagement Platform/Recordings, staat niet in git).
/// Zonder opnemen (menu "Voorbeeld") toont het gewoon het trailerbeeld in de Game view.
/// </summary>
[DefaultExecutionOrder(-999)]
public class TrailerRecorder : MonoBehaviour
{
    public const string RecordKey = "Technopolis.Trailer.Record";

    public TrailerDirector director;
    public int width = 1920;
    public int height = 1080;
    public int frameRate = 30;
    public float fadeInSeconds = 1f;
    public float fadeOutSeconds = 1.5f;
    [Tooltip("Zoveel seconden blijft de opname nog lopen nadat het schip bij de maan stilstaat.")]
    public float tailSeconds = 3f;
    [Tooltip("Veiligheid: na zoveel seconden stopt de opname altijd.")]
    public float maxSeconds = 360f;
    [Tooltip("Bewaar om de zoveel seconden ook een foto (PNG) naast de video, om de shots snel te overlopen. 0 = uit.")]
    public float stillEverySeconds = 0f;

    RenderTexture target;
    bool recording;
    int frames;
    float endTime = -1f;
#if UNITY_EDITOR
    MediaEncoder encoder;
    Texture2D frame;
    string path;
#endif

    void Start()
    {
        if (director == null) director = GetComponent<TrailerDirector>();
        Time.captureFramerate = frameRate;

        target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "TrailerTarget" };
        director.Camera.targetTexture = target;
        director.Camera.aspect = (float)width / height;

#if UNITY_EDITOR
        recording = SessionState.GetBool(RecordKey, false);
        SessionState.SetBool(RecordKey, false);
        if (recording)
        {
            string folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Recordings"));
            System.IO.Directory.CreateDirectory(folder);
            path = System.IO.Path.Combine(folder, "Trailer_" + System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm") + ".mp4");
            var video = new VideoTrackAttributes
            {
                frameRate = new MediaRational(frameRate),
                width = (uint)width,
                height = (uint)height,
                includeAlpha = false,
                bitRateMode = VideoBitrateMode.High
            };
            encoder = new MediaEncoder(path, video);
            frame = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Debug.Log("Trailer: opname gestart -> " + path);
        }
#endif
        StartCoroutine(CaptureLoop());
    }

    IEnumerator CaptureLoop()
    {
        var wait = new WaitForEndOfFrame();
        while (true)
        {
            yield return wait;
            float time = frames / (float)frameRate;

            if (endTime < 0f && (director.RideFinished || time > maxSeconds - tailSeconds))
                endTime = time + tailSeconds;

#if UNITY_EDITOR
            if (recording)
            {
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                RenderTexture.active = previous;

                float fade = 1f;
                if (fadeInSeconds > 0f) fade = Mathf.Min(fade, time / fadeInSeconds);
                if (endTime > 0f && fadeOutSeconds > 0f) fade = Mathf.Min(fade, (endTime - time) / fadeOutSeconds);
                fade = Mathf.Clamp01(fade);
                if (fade < 1f) Darken(frame, fade);
                frame.Apply(false);

                encoder.AddFrame(frame);

                int every = Mathf.RoundToInt(stillEverySeconds * frameRate);
                if (every > 0 && frames % every == 0)
                {
                    string stills = System.IO.Path.ChangeExtension(path, null) + "_stills";
                    System.IO.Directory.CreateDirectory(stills);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(stills, time.ToString("000.0") + "s.jpg"), frame.EncodeToJPG(85));
                }
            }
#endif
            frames++;

            if (endTime > 0f && time >= endTime)
            {
                Finish();
                yield break;
            }
        }
    }

#if UNITY_EDITOR
    static void Darken(Texture2D tex, float k)
    {
        var px = tex.GetPixels32();
        byte f = (byte)Mathf.RoundToInt(k * 255f);
        for (int i = 0; i < px.Length; i++)
        {
            px[i].r = (byte)(px[i].r * f / 255);
            px[i].g = (byte)(px[i].g * f / 255);
            px[i].b = (byte)(px[i].b * f / 255);
        }
        tex.SetPixels32(px);
    }
#endif

    void Finish()
    {
#if UNITY_EDITOR
        if (encoder != null)
        {
            encoder.Dispose();
            encoder = null;
            Debug.Log("Trailer: klaar, " + frames + " beelden (" + (frames / (float)frameRate).ToString("0.0") + " s) -> " + path);
            EditorUtility.RevealInFinder(path);
        }
        if (recording) EditorApplication.isPlaying = false;
#endif
        recording = false;
    }

    void OnGUI()
    {
        if (target == null || Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.blackTexture);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), target, ScaleMode.ScaleToFit, false);
        string status = (recording ? "● OPNAME  " : "VOORBEELD  ") + (frames / (float)frameRate).ToString("0.0") + " s   "
                        + director.Distance.ToString("0") + " / " + director.RouteLength.ToString("0") + " m   " + director.CurrentShotName;
        GUI.Label(new Rect(10, 10, 800, 24), status);
    }

    void OnDestroy()
    {
#if UNITY_EDITOR
        // Play vroeg gestopt: wat al opgenomen is, wordt toch nog een geldige video.
        if (encoder != null)
        {
            encoder.Dispose();
            encoder = null;
            Debug.Log("Trailer: opname onderbroken, deel bewaard -> " + path);
        }
#endif
        if (target != null) target.Release();
        Time.captureFramerate = 0;
    }
}
