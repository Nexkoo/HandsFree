using NAudio.Wave;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Bound inference memory by splitting at pauses. Audio never goes to disk.
// The audio thread calls Add while the UI thread takes finished segments.
sealed class Capture
{
    const int Second = 32000, Pause = Second * 3 / 10, Margin = Second * 15 / 100;
    readonly object gate = new();
    readonly List<byte[]> ready = new();
    MemoryStream buffer = new();
    int min = 120 * Second, max = 150 * Second, quiet, cut, floor = int.MaxValue, loudest;
    public volatile float Level;

    // Whisper works on 30 s windows, so live segments stay just below.
    // Continuous models follow the recording themselves, so it stays in one piece.
    public void Reset(bool live, bool whole = false)
    {
        lock (gate)
        {
            Clear();
            (min, max) = whole ? (int.MaxValue, int.MaxValue) : live ? (8 * Second, 28 * Second) : (120 * Second, 150 * Second);
        }
    }
    public void Add(ReadOnlySpan<byte> data)
    {
        int peak = 0;
        foreach (short value in MemoryMarshal.Cast<byte, short>(data)) peak = Math.Max(peak, Math.Abs((int)value));
        Level = Math.Min(1, MathF.Sqrt(peak / 16000f));
        lock (gate)
        {
            buffer.Write(data);
            if (peak > 0) floor = Math.Min(floor, peak);
            loudest = Math.Max(loudest, peak);
            // Follow the background noise, but never treat speech close to the loudest level as a pause.
            long limit = Math.Min(loudest / 4, Math.Max(400, floor * 2L));
            quiet = peak <= limit ? quiet + data.Length : 0;
            int end = (int)buffer.Length;
            if (end >= min && quiet >= Pause) cut = end - Margin;
            if (end >= max) ready.Add(Split(cut > 0 ? cut : Quietest()));
        }
    }
    // No pause was found. Cut in the quietest 100 ms, most likely between two words.
    int Quietest()
    {
        var samples = MemoryMarshal.Cast<byte, short>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
        int best = samples.Length; double lowest = double.MaxValue;
        for (int pos = min / sizeof(short); pos + 1600 <= samples.Length; pos += 800)
        {
            double energy = 0;
            foreach (short value in samples.Slice(pos, 1600)) energy += (double)value * value;
            if (energy <= lowest) { lowest = energy; best = pos + 800; }
        }
        return best * 2;
    }
    byte[] Split(int length)
    {
        var all = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
        var part = all[..length].ToArray();
        var next = new MemoryStream(); next.Write(all[length..]);
        all.Clear(); buffer.Dispose(); buffer = next;
        cut = quiet = loudest = 0; floor = int.MaxValue;
        return part;
    }
    // While the engine is busy nobody calls this, so the segment grows up to the next pauses.
    public byte[]? Take()
    {
        lock (gate)
        {
            if (ready.Count == 0) return cut > 0 ? Split(cut) : null;
            var part = ready[0]; ready.RemoveAt(0); return part;
        }
    }
    public void Return(byte[] part) { lock (gate) ready.Insert(0, part); }
    public byte[]? Tail(int longerThan) { lock (gate) return buffer.Length > longerThan ? buffer.ToArray() : null; }
    public byte[]? Since(int start, int atLeast) { lock (gate) return buffer.Length - start >= atLeast ? buffer.GetBuffer()[start..(int)buffer.Length] : null; }
    public List<byte[]> Finish()
    {
        lock (gate)
        {
            if (buffer.Length > 0) ready.Add(Split((int)buffer.Length));
            if (ready.Count > 1 && ready[^1].Length < 16000)
            {
                var previous = ready[^2]; var tail = ready[^1];
                ready[^2] = [.. previous, .. tail]; ready.RemoveAt(ready.Count - 1);
                Array.Clear(previous); Array.Clear(tail);
            }
            return ready;
        }
    }
    public void Clear()
    {
        lock (gate)
        {
            foreach (var c in ready) Array.Clear(c);
            ready.Clear(); Split((int)buffer.Length).AsSpan().Clear(); Level = 0;
        }
    }
    public static void Check()
    {
        static byte[] Tone(int ms, short level)
        {
            var samples = new short[ms * 16];
            for (int i = 0; i < samples.Length; i++) samples[i] = i % 2 == 0 ? level : (short)-level;
            return MemoryMarshal.AsBytes(samples.AsSpan()).ToArray();
        }
        static void Feed(Capture capture, int ms, short level)
        {
            for (int i = 0; i < ms; i += 50) capture.Add(Tone(50, level));
        }
        static void Expect(bool ok, string name) { if (!ok) throw new Exception("Capture · " + name); }

        var sample = new Capture();
        Feed(sample, 149000, 9000); Expect(sample.Level > 0, "meter");
        Feed(sample, 2000, 9000);
        var parts = sample.Finish();
        Expect(parts.Count == 2 && parts.Sum(x => x.Length) == 151 * Second, "long split");

        sample.Reset(true);
        Feed(sample, 7000, 9000); Feed(sample, 400, 0); Expect(sample.Take() == null, "too early");
        Feed(sample, 1000, 9000); Feed(sample, 250, 0); Expect(sample.Take() == null, "short gap");
        Feed(sample, 50, 0);
        var part = sample.Take();
        Expect(part?.Length == 8700 * 32 - Margin, "pause"); Expect(sample.Take() == null, "single take");
        Expect(sample.Finish().Sum(x => x.Length) == Margin, "rest");

        // A noisy room still has pauses, and steady speech is cut at its softest point.
        sample.Reset(true);
        Feed(sample, 9000, 9000); Feed(sample, 400, 900); Expect(sample.Take() != null, "noise");
        sample.Reset(true);
        Feed(sample, 20000, 9000); Feed(sample, 100, 3000); Feed(sample, 8000, 9000);
        part = sample.Take();
        Expect(part != null && Math.Abs(part.Length - 20050 * 32) <= 1600, "quietest");
        sample.Return(part!); Expect(sample.Take() == part, "return");
        sample.Clear(); Expect(sample.Finish().Count == 0, "clear");
    }
}

partial class MainWindow
{
    readonly Capture audio = new();
    static string[] Microphones() => Enumerable.Range(0, WaveIn.DeviceCount).Select(i => WaveIn.GetCapabilities(i).ProductName).ToArray();
    string[] microphones = [];
    ComboBox MicChoice(Action? then = null)
    {
        try { microphones = Microphones(); } catch (NAudio.MmException) { microphones = []; }
        if (o.MicName == null && o.Microphone > 0 && o.Microphone <= microphones.Length) o.MicName = microphones[o.Microphone - 1];
        int current = o.MicName == null ? 0 : Array.IndexOf(microphones, o.MicName) + 1;
        string[] labels = [T("Par défaut", "Default"), .. microphones];
        if (current == 0 && o.MicName != null)
        {
            current = labels.Length; labels = [.. labels, T("Déconnecté · ", "Offline · ") + o.MicName];
        }
        return Choice("Microphone", labels, current, i =>
        {
            if (i <= microphones.Length) { o.Microphone = i; o.MicName = i == 0 ? null : microphones[i - 1]; then?.Invoke(); }
        });
    }
    void MicSelector()
    {
        Option("Microphone", null, MicChoice());
        Button test = ButtonOf(T("Tester le micro", "Test the microphone"), () => { }, true);
        test.Margin = new();
        MicTest(Option(T("Vérifier que le micro capte ta voix", "Check that the microphone hears you"), null, test), test);
    }
    // Shows the level and the result under the given words.
    void MicTest(Panel info, Button test)
    {
        var level = new ProgressBar { Width = 200, HorizontalAlignment = HorizontalAlignment.Left, Margin = new(0, 4, 0, 6), Visibility = Visibility.Collapsed };
        System.Windows.Automation.AutomationProperties.SetName(level, T("Niveau du micro", "Microphone level"));
        var heard = Hint(""); heard.Visibility = Visibility.Collapsed;
        System.Windows.Automation.AutomationProperties.SetLiveSetting(heard, System.Windows.Automation.AutomationLiveSetting.Polite);
        var settings = LinkOf(T("Ouvrir les réglages Windows du micro", "Open Windows microphone settings"), () => Open("ms-settings:privacy-microphone"));
        settings.Visibility = Visibility.Collapsed;
        foreach (UIElement item in new UIElement[] { heard, level, settings }) info.Children.Add(item);
        test.Click += async (_, _) =>
        {
            test.IsEnabled = false; settings.Visibility = Visibility.Collapsed; level.Visibility = heard.Visibility = Visibility.Visible;
            heard.Text = T("Parle maintenant…", "Speak now…");
            double loudest = await Listen(value => level.Value = value);
            heard.Text = loudest < 0.001 ? T("Aucun son. Vérifie le micro choisi et l’autorisation de Windows.", "No sound. Check the selected microphone and the Windows permission.")
                : loudest < 0.03 ? T("Son très faible. Rapproche-toi ou choisis un autre micro.", "Very quiet. Move closer or choose another microphone.") : T("Le micro fonctionne.", "The microphone works.");
            settings.Visibility = loudest < 0.001 ? Visibility.Visible : Visibility.Collapsed;
            level.Visibility = Visibility.Collapsed; test.IsEnabled = true;
        };
    }
    // Only the level is kept, never the sound.
    async Task<double> Listen(Action<double> show)
    {
        double loudest = 0;
        try
        {
            using var mic = OpenMic(peak => { loudest = Math.Max(loudest, peak); show(Math.Min(100, peak * 250)); });
            await Task.Delay(3000); mic.StopRecording();
        }
        catch (Exception e) when (e is NAudio.MmException or IOException) { Error(e); }
        return loudest;
    }
    // Gives the loudest sample of every 50 ms, from 0 to 1.
    WaveInEvent OpenMic(Action<double> peak)
    {
        var mic = new WaveInEvent { DeviceNumber = MicIndex(), WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 50 };
        mic.DataAvailable += (_, e) =>
        {
            int top = 0;
            for (int i = 0; i + 1 < e.BytesRecorded; i += 2) top = Math.Max(top, Math.Abs((int)BitConverter.ToInt16(e.Buffer, i)));
            Dispatcher.InvokeAsync(() => peak(top / 32768d));
        };
        try { mic.StartRecording(); return mic; } catch { mic.Dispose(); throw; }
    }
    void RefreshMics()
    {
        try
        {
            if (recording != null && o.MicName != null && !Microphones().Contains(o.MicName))
            {
                interrupted = true; Stop();
            }
            else if (!busy && page is 0 or 2) Draw();
            // The default microphone may have changed: listen again.
            else if (page == SetupPage && step == 0) { Deafen(); Draw(); }
        }
        catch (NAudio.MmException e) { Error(e); }
    }
    bool interrupted;
    NAudio.CoreAudioApi.MMDevice? muted;
    async Task Mute(WaveInEvent session)
    {
        // Let the start sound finish first.
        if (o.Sounds) await Task.Delay(500);
        if (recording != session || stopping) return;
        try
        {
            using var devices = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            var output = devices.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.Role.Multimedia);
            if (output.AudioEndpointVolume.Mute) { output.Dispose(); return; }
            output.AudioEndpointVolume.Mute = true; muted = output;
        }
        catch (COMException) { }
    }
    void Unmute()
    {
        if (muted == null) return;
        try { muted.AudioEndpointVolume.Mute = false; muted.Dispose(); } catch (COMException) { }
        muted = null;
    }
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
