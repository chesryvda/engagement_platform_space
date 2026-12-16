#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System;
using System.Text;
using NAudio.CoreAudioApi;
using NAudio.Wave;

/// <summary>
/// Speelt geluid af op één gekozen Windows-geluidsuitgang (bv. het scherm in de zaal), los van Unity.
/// Unity zelf speelt al zijn geluid af op één uitgang (met Quest Link meestal de headset); via deze klasse
/// gaat de trailermuziek naar een andere uitgang, zodat het kind in de headset ze niet hoort.
/// Gebruikt NAudio (Assets/Plugins/NAudio, alleen Windows).
/// </summary>
public sealed class ScreenAudioOut : IDisposable
{
    // Uitgangen met deze woorden in hun naam zijn de headset: daar mag de trailermuziek nooit naartoe.
    private static readonly string[] HeadsetWords = { "oculus", "quest", "rift", "meta", "headset" };

    private readonly MMDevice device;
    private WasapiOut output;
    private BufferedWaveProvider buffer;

    public string DeviceName => device.FriendlyName;

    private ScreenAudioOut(MMDevice device) { this.device = device; }

    /// <summary>
    /// Zoekt de uitgang. 'wanted' = (een deel van) de naam. Leeg = de standaarduitgang als dat geen headset is,
    /// anders de eerste uitgang die geen headset is. Geeft null als er geen geschikte uitgang is.
    /// 'all' bevat de namen van alle actieve uitgangen (voor de console).
    /// </summary>
    public static ScreenAudioOut Find(string wanted, out string all)
    {
        var enumerator = new MMDeviceEnumerator();
        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
        var names = new StringBuilder();
        foreach (var d in devices) names.Append(names.Length > 0 ? ", " : "").Append('"').Append(d.FriendlyName).Append('"');
        all = names.ToString();

        if (!string.IsNullOrWhiteSpace(wanted))
        {
            foreach (var d in devices)
                if (d.FriendlyName.IndexOf(wanted.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                    return new ScreenAudioOut(d);
            return null; // gevraagde uitgang niet gevonden: liever stil dan per ongeluk naar de headset
        }

        if (enumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia))
        {
            var standard = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (!IsHeadset(standard.FriendlyName)) return new ScreenAudioOut(standard);
        }
        foreach (var d in devices)
            if (!IsHeadset(d.FriendlyName)) return new ScreenAudioOut(d);
        return null;
    }

    private static bool IsHeadset(string name)
    {
        foreach (var w in HeadsetWords)
            if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    /// <summary>Start de uitgang voor float-samples met dit formaat.</summary>
    public void Start(int sampleRate, int channels)
    {
        buffer = new BufferedWaveProvider(WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels))
        {
            BufferDuration = TimeSpan.FromSeconds(2),
            DiscardOnBufferOverflow = true
        };
        output = new WasapiOut(device, AudioClientShareMode.Shared, true, 150);
        output.Init(buffer);
        output.Play();
    }

    /// <summary>Voegt samples toe (interleaved float, als bytes).</summary>
    public void Add(byte[] bytes, int count)
    {
        buffer?.AddSamples(bytes, 0, count);
    }

    public void Dispose()
    {
        try { output?.Stop(); } catch { }
        output?.Dispose();
        output = null;
        device.Dispose();
    }
}
#endif
