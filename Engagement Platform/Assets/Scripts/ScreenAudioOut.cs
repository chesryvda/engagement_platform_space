#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>
/// Speelt geluid af op één gekozen Windows-geluidsuitgang (bv. het scherm in de zaal), los van Unity.
/// Unity zelf speelt al zijn geluid af op één uitgang (met Quest Link meestal de headset); via deze klasse
/// gaat de trailermuziek naar een andere uitgang, zodat het kind in de headset ze niet hoort.
/// Gebruikt winmm (waveOut), rechtstreeks aangesproken. Niet NAudio/WASAPI: dat loopt via COM en onder Unity (Mono)
/// komt het audioformaat daar verkeerd door, waardoor Windows elk formaat weigert (0x88890008) en alles stil blijft.
/// Windows kort de namen van uitgangen hier in tot 31 tekens; zoeken op een deel van de naam werkt gewoon.
/// </summary>
public sealed class ScreenAudioOut : IDisposable
{
    // Uitgangen met deze woorden in hun naam zijn de headset: daar mag de trailermuziek nooit naartoe.
    private static readonly string[] HeadsetWords = { "oculus", "quest", "rift", "meta", "headset" };

    private const int BufferCount = 8;        // 8 x 40 ms: genoeg marge voor een hapering van een paar frames
    private const float BufferSeconds = 0.04f;
    private const float MaxPendingSeconds = 1f;

    private readonly int deviceId;
    private IntPtr handle = IntPtr.Zero;
    private readonly IntPtr[] headers = new IntPtr[BufferCount];
    private readonly IntPtr[] data = new IntPtr[BufferCount];
    private int chunkBytes;
    private int channels;
    private byte[] pending = new byte[0];   // 16-bit PCM die nog naar Windows moet
    private int pendingCount;
    private short[] pcm = new short[0];

    public string DeviceName { get; private set; }

    private ScreenAudioOut(int deviceId, string name) { this.deviceId = deviceId; DeviceName = name; }

    /// <summary>
    /// Zoekt de uitgang. 'wanted' = (een deel van) de naam. Leeg = de standaarduitgang als dat geen headset is,
    /// anders de eerste uitgang die geen headset is. Geeft null als er geen geschikte uitgang is.
    /// 'all' bevat de namen van alle uitgangen (voor de console).
    /// </summary>
    public static ScreenAudioOut Find(string wanted, out string all)
    {
        int count = (int)waveOutGetNumDevs();
        var names = new string[count];
        var list = new StringBuilder();
        for (int i = 0; i < count; i++)
        {
            var caps = new WAVEOUTCAPS();
            names[i] = waveOutGetDevCaps((UIntPtr)(uint)i, ref caps, (uint)Marshal.SizeOf(typeof(WAVEOUTCAPS))) == 0 ? caps.szPname : "";
            list.Append(list.Length > 0 ? ", " : "").Append('"').Append(names[i]).Append('"');
        }
        all = list.ToString();

        if (!string.IsNullOrWhiteSpace(wanted))
        {
            for (int i = 0; i < count; i++)
                if (names[i].IndexOf(wanted.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                    return new ScreenAudioOut(i, names[i]);
            return null; // gevraagde uitgang niet gevonden: liever stil dan per ongeluk naar de headset
        }

        // De standaarduitgang van Windows opvragen.
        uint preferred, flags;
        if (waveOutMessage(WaveMapper, DRVM_MAPPER_PREFERRED_GET, out preferred, out flags) == 0
            && preferred < count && !IsHeadset(names[preferred]))
            return new ScreenAudioOut((int)preferred, names[preferred]);

        for (int i = 0; i < count; i++)
            if (!IsHeadset(names[i])) return new ScreenAudioOut(i, names[i]);
        return null;
    }

    private static bool IsHeadset(string name)
    {
        foreach (var w in HeadsetWords)
            if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    /// <summary>Start de uitgang. Add() krijgt float-samples; ze gaan als 16-bit PCM naar Windows (werkt overal).</summary>
    public void Start(int sampleRate, int channelCount)
    {
        channels = channelCount;
        var format = new WAVEFORMATEX
        {
            wFormatTag = 1, // PCM
            nChannels = (ushort)channels,
            nSamplesPerSec = (uint)sampleRate,
            wBitsPerSample = 16,
            nBlockAlign = (ushort)(channels * 2),
            nAvgBytesPerSec = (uint)(sampleRate * channels * 2),
            cbSize = 0
        };
        int result = waveOutOpen(out handle, (uint)deviceId, ref format, IntPtr.Zero, IntPtr.Zero, 0);
        if (result != 0)
        {
            handle = IntPtr.Zero;
            throw new InvalidOperationException("waveOutOpen gaf fout " + result);
        }

        chunkBytes = Mathf_RoundToInt(sampleRate * BufferSeconds) * format.nBlockAlign;
        int headerSize = Marshal.SizeOf(typeof(WAVEHDR));
        for (int i = 0; i < BufferCount; i++)
        {
            data[i] = Marshal.AllocHGlobal(chunkBytes);
            headers[i] = Marshal.AllocHGlobal(headerSize);
            var h = new WAVEHDR { lpData = data[i], dwBufferLength = (uint)chunkBytes };
            Marshal.StructureToPtr(h, headers[i], false);
            waveOutPrepareHeader(handle, headers[i], (uint)headerSize);
            SetFlags(i, GetFlags(i) | WHDR_DONE); // klaar om gevuld te worden
        }
        pending = new byte[(int)(format.nAvgBytesPerSec * MaxPendingSeconds) + chunkBytes];
        pendingCount = 0;
    }

    /// <summary>Voegt samples toe (interleaved float, als bytes).</summary>
    public void Add(byte[] bytes, int count)
    {
        if (handle == IntPtr.Zero) return;

        // float -> 16-bit PCM
        int samples = count / 4;
        if (pcm.Length < samples) pcm = new short[samples];
        for (int i = 0; i < samples; i++)
        {
            float f = BitConverter.ToSingle(bytes, i * 4);
            if (f > 1f) f = 1f; else if (f < -1f) f = -1f;
            pcm[i] = (short)(f * 32767f);
        }
        int newBytes = samples * 2;

        // Loopt het te ver achter (bv. lange hapering), dan het oudste weggooien in plaats van steeds later te klinken.
        if (pendingCount + newBytes > pending.Length)
        {
            int drop = pendingCount + newBytes - pending.Length;
            drop += (channels * 2 - drop % (channels * 2)) % (channels * 2);
            if (drop >= pendingCount) pendingCount = 0;
            else { Buffer.BlockCopy(pending, drop, pending, 0, pendingCount - drop); pendingCount -= drop; }
        }
        Buffer.BlockCopy(pcm, 0, pending, pendingCount, Math.Min(newBytes, pending.Length - pendingCount));
        pendingCount = Math.Min(pendingCount + newBytes, pending.Length);

        // Volle stukken naar de vrije buffers van Windows sturen.
        int headerSize = Marshal.SizeOf(typeof(WAVEHDR));
        for (int i = 0; i < BufferCount && pendingCount >= chunkBytes; i++)
        {
            if ((GetFlags(i) & WHDR_DONE) == 0) continue; // speelt nog
            Marshal.Copy(pending, 0, data[i], chunkBytes);
            SetFlags(i, GetFlags(i) & ~WHDR_DONE);
            waveOutWrite(handle, headers[i], (uint)headerSize);
            Buffer.BlockCopy(pending, chunkBytes, pending, 0, pendingCount - chunkBytes);
            pendingCount -= chunkBytes;
        }
    }

    public void Dispose()
    {
        if (handle != IntPtr.Zero)
        {
            waveOutReset(handle); // geeft alle buffers vrij
            int headerSize = Marshal.SizeOf(typeof(WAVEHDR));
            for (int i = 0; i < BufferCount; i++)
                if (headers[i] != IntPtr.Zero) waveOutUnprepareHeader(handle, headers[i], (uint)headerSize);
            waveOutClose(handle);
            handle = IntPtr.Zero;
        }
        for (int i = 0; i < BufferCount; i++)
        {
            if (headers[i] != IntPtr.Zero) { Marshal.FreeHGlobal(headers[i]); headers[i] = IntPtr.Zero; }
            if (data[i] != IntPtr.Zero) { Marshal.FreeHGlobal(data[i]); data[i] = IntPtr.Zero; }
        }
    }

    // ---------- winmm ----------

    private static readonly int FlagsOffset = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwFlags");
    private uint GetFlags(int i) { return (uint)Marshal.ReadInt32(headers[i], FlagsOffset); }
    private void SetFlags(int i, uint value) { Marshal.WriteInt32(headers[i], FlagsOffset, (int)value); }
    private static int Mathf_RoundToInt(float f) { return (int)Math.Round(f); }

    private const uint WHDR_DONE = 0x1;
    private const uint DRVM_MAPPER_PREFERRED_GET = 0x2015;
    private static readonly IntPtr WaveMapper = new IntPtr(0xFFFFFFFFL); // (HWAVEOUT)WAVE_MAPPER

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEHDR
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WAVEOUTCAPS
    {
        public ushort wMid;
        public ushort wPid;
        public uint vDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname;
        public uint dwFormats;
        public ushort wChannels;
        public ushort wReserved1;
        public uint dwSupport;
    }

    [DllImport("winmm.dll")] private static extern uint waveOutGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "waveOutGetDevCapsW")]
    private static extern int waveOutGetDevCaps(UIntPtr uDeviceID, ref WAVEOUTCAPS caps, uint size);
    [DllImport("winmm.dll")] private static extern int waveOutMessage(IntPtr hwo, uint msg, out uint dw1, out uint dw2);
    [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr hwo, uint deviceId, ref WAVEFORMATEX format, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr header, uint size);
    [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr header, uint size);
    [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr hwo, IntPtr header, uint size);
    [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr hwo);
    [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr hwo);
}
#endif
