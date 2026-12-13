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
        if (args.Length is 4 or 5 && args[0] == "--bench-live") return LiveBench.Run(args).GetAwaiter().GetResult();
        if (args.Length > 0 && args[0] == "--test")
        {
            using var engine = new Engine();
            var sample = Sample(args.Length > 2 ? args[2] : "jfk.wav");
            var path = Path.Combine(AppContext.BaseDirectory, args.Length > 3 ? args[3] : "tiny.bin");
            bool gpu = args.Contains("gpu");
            Result Test(byte[] data) => engine.Run(path, gpu, "auto", data, default).GetAwaiter().GetResult();
            Console.WriteLine(Hardware.Read());
            Test(sample);
            var result = Test(sample);
            Console.WriteLine(JsonSerializer.Serialize(result));
            return (args.Length > 2 ? result.Text.Length > 5 : result.Text.Contains("country", StringComparison.OrdinalIgnoreCase))
                && Test(new byte[64000]).Text == "" ? 0 : 1;
        }
        var test = args.SequenceEqual(["--test-ui"]) || args.SequenceEqual(["--test-insertion"]);
        using var mutex = new Mutex(true, test ? null : @"Local\Nexko.HandsFree", out bool first);
        if (!first) { MainWindow.Reopen(); return 0; }
        var app = new System.Windows.Application();
        var window = new MainWindow(test || args.Contains("--tray"), test, args.Contains("--test-insertion") && test);
        var code = app.Run(window); GC.KeepAlive(mutex); return code;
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
            using var parakeet = Directory.Exists(path) ? Parakeet.Load(path) : null;
            using var factory = parakeet != null ? null : WhisperFactory.FromPath(path, new WhisperFactoryOptions { UseGpu = gpu, GpuDevice = Math.Max(0, device) });
            long? dedicated = null;
            using var input = new BinaryReader(Console.OpenStandardInput());
            using var output = new BinaryWriter(Console.OpenStandardOutput());
            while (true)
            {
                var lang = input.ReadString();
                var words = input.ReadString();
                var bytes = input.ReadBytes(input.ReadInt32());
                float[] pcm = new float[bytes.Length / 2];
                for (int i = 0; i < pcm.Length; i++) pcm[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
                var clock = Stopwatch.StartNew();
                var text = new StringBuilder(); string? spoken = null;
                var regions = vad.DetectSpeech(pcm).ToArray();
                if (regions.Length > 0)
                {
                    var start = Math.Max(0, (int)(regions[0].Start.TotalSeconds * 16000) - 2400);
                    var end = Math.Min(pcm.Length, (int)(regions[^1].End.TotalSeconds * 16000) + 2400);
                    if (parakeet != null) text.Append(Parakeet.Decode(parakeet, pcm, start, end));
                    else
                    {
                        var builder = factory!.CreateBuilder().WithNoContext().WithLanguage(lang);
                        if (words.Length > 0) builder.WithPrompt(words);
                        using var stt = builder
                            .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 1, 8))
                            .WithSegmentEventHandler(part => { text.Append(part.Text); spoken ??= part.Language; }).Build();
                        stt.Process(pcm[start..end]);
                    }
                    clock.Stop();
                    if (gpu) dedicated ??= DedicatedBytes();
                }
                output.Write(JsonSerializer.Serialize(new Result(text.ToString().Trim(), clock.ElapsedMilliseconds,
                    parakeet != null ? "Parakeet Ultra CPU" : RuntimeOptions.LoadedLibrary.ToString()!, Environment.WorkingSet, dedicated, spoken)));
                output.Flush();
            }
        }
        catch (EndOfStreamException) { return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }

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
                ArgumentList = { "--worker", path, (gpu ? Device : -1).ToString() }
            })!;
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
    public async Task<Result> Run(string path, bool gpu, string lang, byte[] pcm, CancellationToken cancel, string words = "")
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
            writer.Write(lang); writer.Write(words); writer.Write(pcm.Length); writer.Write(pcm); writer.Flush();
            return JsonSerializer.Deserialize<Result>(new BinaryReader(active.StandardOutput.BaseStream).ReadString())!;
        });
        }
        catch
        {
            Dispose();
            cancel.ThrowIfCancellationRequested();
            if (limit.IsCancellationRequested) throw new TimeoutException("Whisper");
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
