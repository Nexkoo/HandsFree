using NAudio.Wave;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Bound inference memory by splitting near pauses. Audio never goes to disk.
sealed class Capture
{
    readonly List<byte[]> chunks = new();
    MemoryStream buffer = new();
    public volatile float Level;
    public void Add(ReadOnlySpan<byte> data)
    {
        int peak = 0;
        foreach (short value in MemoryMarshal.Cast<byte, short>(data)) peak = Math.Max(peak, Math.Abs((int)value));
        Level = Math.Min(1, MathF.Sqrt(peak / 16000f));
        buffer.Write(data);
        if (buffer.Length >= 32000 * 120 && (peak < 400 || buffer.Length >= 32000 * 150)) Flush();
    }
    void Flush()
    {
        if (buffer.Length > 0) chunks.Add(buffer.ToArray());
        Array.Clear(buffer.GetBuffer()); buffer.Dispose(); buffer = new();
    }
    public List<byte[]> Finish()
    {
        Flush();
        if (chunks.Count > 1 && chunks[^1].Length < 16000)
        {
            var previous = chunks[^2]; var tail = chunks[^1];
            chunks[^2] = [.. previous, .. tail]; chunks.RemoveAt(chunks.Count - 1);
            Array.Clear(previous); Array.Clear(tail);
        }
        return chunks;
    }
    public void Clear()
    {
        foreach (var c in chunks) Array.Clear(c);
        chunks.Clear(); Array.Clear(buffer.GetBuffer()); buffer = new(); Level = 0;
    }
    public static void Check()
    {
        var sample = new Capture();
        byte[] sound = new byte[32000]; sound[1] = 100;
        for (int i = 0; i < 120; i++) sample.Add(sound);
        if (sample.Level <= 0) throw new Exception("Meter");
        sample.Add(new byte[32000]); sample.Add(sound);
        var parts = sample.Finish();
        if (parts.Count != 2 || parts.Sum(x => x.Length) != 122 * 32000) throw new Exception("Audio split");
        sample.Clear();
    }
}

partial class MainWindow
{
    readonly Capture audio = new();
    static string[] Microphones() => Enumerable.Range(0, WaveIn.DeviceCount).Select(i => WaveIn.GetCapabilities(i).ProductName).ToArray();
    string[] microphones = [];
    void MicSelector()
    {
        try { microphones = Microphones(); } catch (NAudio.MmException) { microphones = []; }
        if (o.MicName == null && o.Microphone > 0 && o.Microphone <= microphones.Length) o.MicName = microphones[o.Microphone - 1];
        int current = o.MicName == null ? 0 : Array.IndexOf(microphones, o.MicName) + 1;
        string[] labels = [T("Par défaut", "Default"), .. microphones];
        if (current == 0 && o.MicName != null)
        {
            current = labels.Length; labels = [.. labels, T("Déconnecté · ", "Offline · ") + o.MicName];
        }
        Select("Microphone", labels, current, i =>
        {
            if (i <= microphones.Length) { o.Microphone = i; o.MicName = i == 0 ? null : microphones[i - 1]; }
        });
    }
    void RefreshMics()
    {
        try
        {
            if (recording != null && o.MicName != null && !Microphones().Contains(o.MicName))
            {
                interrupted = true; Stop();
            }
            else if (!busy && (page == 2 || page == SetupPage)) Draw();
        }
        catch (NAudio.MmException e) { Error(e); }
    }
    bool interrupted;
    int MicIndex()
    {
        if (o.MicName == null && o.Microphone == 0) return -1;
        var devices = Microphones();
        if (o.MicName == null && o.Microphone <= devices.Length) o.MicName = devices[o.Microphone - 1];
        int index = Array.IndexOf(devices, o.MicName);
        if (index < 0) throw new IOException(T("Microphone déconnecté. Choisis une autre entrée.", "Microphone disconnected. Choose another input."));
        return index;
    }
}
