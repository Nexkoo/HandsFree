global using System;
global using System.IO;
global using System.Linq;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Diagnostics;
global using System.Text.Json;
using Whisper.net;
using Whisper.net.LibraryLoader;
using NAudio.Wave;
using System.Text;
using System.Runtime.InteropServices;

record Result(string Text, long Ms, string Backend, long Memory, long? Dedicated, string? Language = null);
// Parts of a request for models that write continuously. None runs a complete transcription.
// Measure adds the graphics memory, which takes Windows almost a second to count.
[Flags] enum Flow { None, Feed = 1, First = 2, Last = 4, Measure = 8 }

sealed class Engine : IDisposable
{
    // A native driver crash must leave the parent and its recording intact.
    [STAThread]
    static int Main(string[] args)
    {
        if (args.SequenceEqual(["--adapters"])) return Worker("", 0);
        if (args.Length == 3 && args[0] == "--worker") return Worker(args[1], int.Parse(args[2]));
        if (args.Length == 2 && args[0] == "--test-parakeet")
        {
            Parakeet.Check(args[1]).GetAwaiter().GetResult();
            return 0;
        }
        if (args.Length > 4 && args[0] == "--try-model") return LiveBench.Try(args).GetAwaiter().GetResult();
        if (args.Length is 4 or 5 && args[0] == "--bench-live") return LiveBench.Run(args).GetAwaiter().GetResult();
        if (args.Length > 0 && args[0] == "--test")
        {
            using var engine = new Engine();
            var sample = Sample(args.Length > 2 ? args[2] : "jfk.wav");
            var path = Path.Combine(AppContext.BaseDirectory, args.Length > 3 ? args[3] : "tiny.bin");
            bool gpu = args.Contains("gpu");
            Result Test(byte[] data) => engine.Run(path, gpu, "auto", data, default, flow: Flow.Measure).GetAwaiter().GetResult();
            Console.WriteLine(Hardware.Read());
            Test(sample);
            var result = Test(sample);
            Console.WriteLine(JsonSerializer.Serialize(result));
            return (args.Length > 2 ? result.Text.Length > 5 : result.Text.Contains("country", StringComparison.OrdinalIgnoreCase))
                && Test(new byte[64000]).Text == "" ? 0 : 1;
        }
        var test = args.SequenceEqual(["--test-ui"]) || args.SequenceEqual(["--test-insertion"]);
        using var mutex = new Mutex(true, test ? null : Store.Packaged ? @"Local\MCMinelab.HandsFreeVoice" : @"Local\Nexko.HandsFree", out bool first);
        if (!first) { MainWindow.Reopen(); return 0; }
        var app = new System.Windows.Application();
        var window = new MainWindow(test || args.Contains("--tray") || Store.StartedWithWindows, test, args.Contains("--test-insertion") && test);
        // The installer asks for its own place on screen, so one window follows the other.
        if (args.FirstOrDefault(a => a.StartsWith("--at="))?[5..].Split(',') is [var left, var top] && int.TryParse(left, out int x) && int.TryParse(top, out int y))
            (window.WindowStartupLocation, window.Left, window.Top) = (WindowStartupLocation.Manual, x, y);
        if (window.Discreet) new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();
        var code = window.Discreet ? app.Run() : app.Run(window); GC.KeepAlive(mutex); return code;
    }

    [DllImport("ggml-vulkan-whisper", EntryPoint = "ggml_backend_vk_get_device_count")]
    static extern int Count();
    [DllImport("ggml-vulkan-whisper", EntryPoint = "ggml_backend_vk_get_device_description")]
    static extern void Description(int device, byte[] buffer, nuint length);

    public static async Task<string[]> Adapters(CancellationToken token)
    {
        using var probe = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--adapters")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        })!;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var json = await probe.StandardOutput.ReadToEndAsync(limit.Token);
            await probe.WaitForExitAsync(limit.Token);
            return probe.ExitCode == 0 ? JsonSerializer.Deserialize<string[]>(json) ?? [] : [];
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return []; }
        finally { if (!probe.HasExited) probe.Kill(); }
    }

    static long? DedicatedBytes()
    {
        try
        {
            var category = new PerformanceCounterCategory("GPU Process Memory");
            var instances = category.GetInstanceNames().Where(n => n.StartsWith($"pid_{Environment.ProcessId}_")).ToArray();
            if (instances.Length == 0) return null;
            return instances.Sum(name =>
            {
                using var counter = new PerformanceCounter(category.CategoryName, "Dedicated Usage", name, true);
                return counter.RawValue;
            });
        }
        catch (Exception e) when (e is InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { return null; }
    }
    public static int Worker(string path, int device)
    {
        try
        {
            Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });
            bool gpu = device >= 0;
            RuntimeOptions.RuntimeLibraryOrder = gpu ? [RuntimeLibrary.Vulkan] : [RuntimeLibrary.Cpu, RuntimeLibrary.CpuNoAvx];
            using var vadFactory = WhisperVadFactory.FromPath(Path.Combine(AppContext.BaseDirectory, "vad.bin"), new WhisperFactoryOptions { UseGpu = false });
            using var vad = vadFactory.CreateBuilder().WithUseGpu(false).WithSpeechPadding(TimeSpan.FromMilliseconds(180)).Build();
            if (path == "")
            {
                var cards = Enumerable.Range(0, Count()).Select(i =>
                {
                    var buffer = new byte[512]; Description(i, buffer, (nuint)buffer.Length);
                    return Encoding.UTF8.GetString(buffer).TrimEnd('\0');
                }).ToArray();
                Console.WriteLine(JsonSerializer.Serialize(cards)); return 0;
            }
            var model = Model.At(path);
            using var modern = path.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase) ? new Transcriber(path, device, model?.Family == "whisper") : null;
            using var parakeet = modern == null && Directory.Exists(path) ? Parakeet.Load(path) : null;
            // Tiny listens first when the chosen model cannot recognize the language by itself.
            using var guide = modern != null && model is { Detects: false, Languages.Length: > 1 } ? WhisperFactory.FromPath(Model.All[0].FileName, new WhisperFactoryOptions { UseGpu = false }) : null;
            using var factory = modern != null || parakeet != null ? null : WhisperFactory.FromPath(path, new WhisperFactoryOptions { UseGpu = gpu, GpuDevice = Math.Max(0, device) });
            long? dedicated = null;
            using var input = new BinaryReader(Console.OpenStandardInput());
            using var output = new BinaryWriter(Console.OpenStandardOutput());
            while (true)
            {
                var flow = (Flow)input.ReadInt32();
                bool measure = gpu && flow.HasFlag(Flow.Measure); flow &= ~Flow.Measure;
                var lang = input.ReadString();
                var words = input.ReadString();
                var bytes = input.ReadBytes(input.ReadInt32());
                float[] pcm = new float[bytes.Length / 2];
                for (int i = 0; i < pcm.Length; i++) pcm[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
                var clock = Stopwatch.StartNew();
                var text = new StringBuilder(); string? spoken = null;
                string? Code(string language) => model == null ? language == Spoken.Auto ? null : language : Spoken.Match(model, language);
                if (flow != Flow.None)
                {
                    text.Append(modern!.Stream(pcm, Code(lang), flow.HasFlag(Flow.First), flow.HasFlag(Flow.Last)));
                    spoken = modern.Language; clock.Stop();
                }
                var regions = flow != Flow.None ? [] : vad.DetectSpeech(pcm).ToArray();
                if (regions.Length > 0)
                {
                    var start = Math.Max(0, (int)(regions[0].Start.TotalSeconds * 16000) - 2400);
                    var end = Math.Min(pcm.Length, (int)(regions[^1].End.TotalSeconds * 16000) + 2400);
                    if (modern != null)
                    {
                        string? code = Code(lang);
                        if (guide != null && code == null)
                        {
                            using var listen = guide.CreateBuilder().WithLanguageDetection().WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 1, 8)).Build();
                            spoken = listen.DetectLanguage(pcm[start..Math.Min(end, start + 30 * 16000)]);
                            code = Code(spoken ?? "en") ?? Code("en") ?? model!.Languages[0];
                            spoken = Spoken.Short(code);
                        }
                        // Models with a fixed window lose text beyond it, so they get shorter pieces.
                        foreach (var (from, to) in model is { Window: > 0 } ? Parakeet.Pieces(pcm, start, end) : [(start, end)])
                        {
                            string part = modern.Run(pcm[from..to], code, words.Split('\n', StringSplitOptions.RemoveEmptyEntries));
                            string known = text.ToString(); text.Clear().Append(Spoken.Join(known, part));
                        }
                        spoken ??= modern.Language;
                    }
                    else if (parakeet != null) text.Append(Parakeet.Decode(parakeet, pcm, start, end));
                    else
                    {
                        var builder = factory!.CreateBuilder().WithNoContext().WithLanguage(lang);
                        if (words.Length > 0) builder.WithPrompt(Corrections.Prompt(words));
                        using var stt = builder
                            .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 1, 8))
                            .WithSegmentEventHandler(part => { text.Append(part.Text); spoken ??= part.Language; }).Build();
                        stt.Process(pcm[start..end]);
                    }
                    clock.Stop();
                    if (measure) dedicated ??= DedicatedBytes();
                }
                output.Write(JsonSerializer.Serialize(new Result(text.ToString().Trim(), clock.ElapsedMilliseconds,
                    modern != null ? gpu ? "Vulkan" : "Cpu" : parakeet != null ? "Parakeet Ultra CPU" : RuntimeOptions.LoadedLibrary.ToString()!, Environment.WorkingSet, dedicated, spoken)));
                output.Flush();
            }
        }
        catch (EndOfStreamException) { return 0; }
        catch (Exception ex) { Console.Error.WriteLine(Reason + ex.Message); return 1; }
    }

    // The worker explains a failure on its error stream, which otherwise only carries library messages.
    const string Reason = "HandsFree: ";
    string? reason;
    Process? child;
    string? key;
    public void Dispose()
    {
        if (child is null) return;
        if (!child.HasExited) child.Kill();
        child.Dispose();
        child = null;
    }
    public int Device { get; set; }
    public void Prepare(string path, bool gpu)
    {
        if (key != path + "|" + (gpu ? Device : -1) || child is null || child.HasExited)
        {
            Dispose();
            child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardErrorEncoding = Encoding.UTF8,
                ArgumentList = { "--worker", path, (gpu ? Device : -1).ToString() }
            })!;
            reason = null; var started = child;
            started.ErrorDataReceived += (_, e) => { if (e.Data?.StartsWith(Reason) == true && child == started) reason = e.Data[Reason.Length..]; };
            started.BeginErrorReadLine();
            key = path + "|" + (gpu ? Device : -1);
            Yield(yielding);
        }
    }
    bool yielding;
    // Keep the PC responsive while the user is still speaking.
    public void Yield(bool on)
    {
        yielding = on;
        try { if (child != null) child.PriorityClass = on ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Normal; }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }
    public async Task<Result> Run(string path, bool gpu, string lang, byte[] pcm, CancellationToken cancel, string words = "", Flow flow = Flow.None)
    {
        cancel.ThrowIfCancellationRequested();
        Prepare(path, gpu);
        var active = child!;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(Math.Max(300, pcm.Length / 32000d * 4)));
        using var stop = limit.Token.Register(() => { if (!active.HasExited) active.Kill(); });
        try
        {
            return await Task.Run(() =>
        {
            var writer = new BinaryWriter(active.StandardInput.BaseStream);
            writer.Write((int)flow); writer.Write(lang); writer.Write(words); writer.Write(pcm.Length); writer.Write(pcm); writer.Flush();
            return JsonSerializer.Deserialize<Result>(new BinaryReader(active.StandardOutput.BaseStream).ReadString())!;
        });
        }
        catch
        {
            // Give the last message time to arrive.
            if (!limit.IsCancellationRequested) await Task.WhenAny(active.WaitForExitAsync(), Task.Delay(2000, CancellationToken.None));
            string? cause = reason;
            if (child == active) Dispose();
            cancel.ThrowIfCancellationRequested();
            if (limit.IsCancellationRequested) throw new TimeoutException("HandsFree");
            if (cause != null) throw new IOException(cause);
            throw;
        }
    }
    public static byte[] Sample(string name = "jfk.wav", long limit = 960000)
    {
        using var wav = new WaveFileReader(Path.Combine(AppContext.BaseDirectory, name));
        if (wav.Length < 32000 || wav.Length > limit || wav.WaveFormat.Encoding != WaveFormatEncoding.Pcm) throw new InvalidDataException("WAV PCM · 1–30 s");
        if (wav.WaveFormat.SampleRate != 16000 || wav.WaveFormat.Channels != 1 || wav.WaveFormat.BitsPerSample != 16) throw new InvalidDataException();
        using var data = new MemoryStream(); wav.CopyTo(data); return data.ToArray();
    }
}
