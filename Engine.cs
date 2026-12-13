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

record Result(string Text, long Ms, string Backend, long Memory);

sealed class Engine : IDisposable
{
    // A native driver crash must leave the parent and its recording intact.
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "--worker") return Worker(args[1], args[2] == "gpu");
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

    public static int Worker(string path, bool gpu)
    {
        try
        {
            RuntimeOptions.RuntimeLibraryOrder = gpu ? [RuntimeLibrary.Vulkan] : [RuntimeLibrary.Cpu, RuntimeLibrary.CpuNoAvx];
            using var vadFactory = WhisperVadFactory.FromPath(Path.Combine(AppContext.BaseDirectory, "vad.bin"), new WhisperFactoryOptions { UseGpu = false });
            using var vad = vadFactory.CreateBuilder().WithUseGpu(false).WithSpeechPadding(TimeSpan.FromMilliseconds(180)).Build();
            using var factory = WhisperFactory.FromPath(path, new WhisperFactoryOptions { UseGpu = gpu });
            using var input = new BinaryReader(Console.OpenStandardInput());
            using var output = new BinaryWriter(Console.OpenStandardOutput());
            while (true)
            {
                var lang = input.ReadString();
                var bytes = input.ReadBytes(input.ReadInt32());
                float[] pcm = new float[bytes.Length / 2];
                for (int i = 0; i < pcm.Length; i++) pcm[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
                var clock = Stopwatch.StartNew();
                var text = new StringBuilder();
                var regions = vad.DetectSpeech(pcm).ToArray();
                if (regions.Length > 0)
                {
                    var start = Math.Max(0, (int)(regions[0].Start.TotalSeconds * 16000) - 2400);
                    var end = Math.Min(pcm.Length, (int)(regions[^1].End.TotalSeconds * 16000) + 2400);
                    using var stt = factory.CreateBuilder().WithNoContext().WithLanguage(lang)
                        .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 1, 8))
                        .WithSegmentEventHandler(part => text.Append(part.Text)).Build();
                    stt.Process(pcm[start..end]);
                }
                output.Write(JsonSerializer.Serialize(new Result(text.ToString().Trim(), clock.ElapsedMilliseconds,
                    RuntimeOptions.LoadedLibrary.ToString()!, Process.GetCurrentProcess().PeakWorkingSet64)));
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
    public async Task<Result> Run(string path, bool gpu, string lang, byte[] pcm, CancellationToken cancel)
    {
        if (key != path + gpu || child is null || child.HasExited)
        {
            Dispose();
            child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                ArgumentList = { "--worker", path, gpu ? "gpu" : "cpu" }
            })!;
            key = path + gpu;
        }
        var active = child;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(Math.Max(300, pcm.Length / 32000d * 4)));
        using var stop = limit.Token.Register(() => { if (!active.HasExited) active.Kill(); });
        try
        {
            return await Task.Run(() =>
        {
            var writer = new BinaryWriter(active.StandardInput.BaseStream);
            writer.Write(lang); writer.Write(pcm.Length); writer.Write(pcm); writer.Flush();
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
    public static byte[] Sample(string name = "jfk.wav")
    {
        using var wav = new WaveFileReader(Path.Combine(AppContext.BaseDirectory, name));
        if (wav.WaveFormat.SampleRate != 16000 || wav.WaveFormat.Channels != 1 || wav.WaveFormat.BitsPerSample != 16) throw new InvalidDataException();
        using var data = new MemoryStream(); wav.CopyTo(data); return data.ToArray();
    }
}
