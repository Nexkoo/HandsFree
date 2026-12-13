using System.Net.Http;
using System.Security.Cryptography;
using SherpaOnnx;

static class Parakeet
{
    const string Source = "https://huggingface.co/leogaudin/sherpa-onnx-nemo-parakeet-ultra-int8/resolve/f7bc472677ff70be95cdb0ef9df509fee6f5ec0b/";
    public static readonly (string Name, long Size, string Hash)[] Files = [
        ("encoder.int8.onnx",652282340,"8bd3b8dc07056def6dfd19910e9f90c9e1a4e7e20901f58bdfe2a570a8081a2a"),
        ("decoder.int8.onnx",11845275,"94373c6405c8149d1c9d1e9862514e0e3e88dab1c7de18fac9d5df9c6ba5efdd"),
        ("joiner.int8.onnx",6355277,"8a71aaccfdba3d451775507a889afd2257d2e754463fd81095a8c8f290f924c2"),
        ("tokens.txt",93939,"d58544679ea4bc6ac563d1f545eb7d474bd6cfa467f0a6e2c1dc1c7d37e3c35d")
    ];
    public static async Task Install(string folder, string? source, IProgress<int> progress, CancellationToken cancel)
    {
        if (source != null) foreach (var file in Files)
            {
                var input = new FileInfo(Path.Combine(source, file.Name));
                if (!input.Exists || input.Length != file.Size) throw new InvalidDataException("Parakeet Ultra INT8 · " + file.Name);
            }
        Directory.CreateDirectory(folder);
        using var client = new HttpClient();
        long done = 0, total = Files.Sum(x => x.Size);
        foreach (var file in Files)
        {
            var dest = Path.Combine(folder, file.Name);
            bool verified = false;
            if (File.Exists(dest))
            {
                await using var saved = File.OpenRead(dest);
                verified = Convert.ToHexStringLower(await SHA256.HashDataAsync(saved, cancel)) == file.Hash;
            }
            if (!verified) await Model.Transfer(client, dest, source == null ? null : Path.Combine(source, file.Name), Source + file.Name, file.Hash,
                p => progress.Report((int)((100 * done + file.Size * p) / total)), cancel);
            done += file.Size;
        }
        progress.Report(100);
    }

    public static async Task Check(string source)
    {
        var temp = Directory.CreateTempSubdirectory("HandsFree-");
        try
        {
            var progress = new Progress<int>();
            try
            {
                await Install(temp.FullName, temp.FullName, progress, default);
                throw new Exception("Incomplete import accepted");
            }
            catch (InvalidDataException) { }
            await Install(temp.FullName, source, progress, default);
            using var engine = new Engine();
            var sample = Engine.Sample();
            async Task<string> Test(byte[] data) => (await engine.Run(temp.FullName, false, "auto", data, default)).Text;
            if (!((await Test(sample)).Contains("country", StringComparison.OrdinalIgnoreCase)) || await Test(new byte[64000]) != "")
                throw new Exception("Parakeet speech or silence");
            var repeated = await Test([.. sample, .. sample, .. sample, .. sample]);
            if (repeated.ToLowerInvariant().Split("country").Length < 7) throw new Exception("Parakeet long audio");
            Console.WriteLine("Parakeet import, CPU, silence and multiple windows OK");
        }
        finally
        {
            foreach (var file in Files) File.Delete(Path.Combine(temp.FullName, file.Name));
            temp.Delete();
        }
    }

    public static OfflineRecognizer Load(string folder)
    {
        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = 16000;
        config.FeatConfig.FeatureDim = 128;
        config.ModelConfig.Transducer.Encoder = Path.Combine(folder, Files[0].Name);
        config.ModelConfig.Transducer.Decoder = Path.Combine(folder, Files[1].Name);
        config.ModelConfig.Transducer.Joiner = Path.Combine(folder, Files[2].Name);
        config.ModelConfig.Tokens = Path.Combine(folder, Files[3].Name);
        config.ModelConfig.ModelType = "nemo_transducer";
        config.ModelConfig.Provider = "cpu";
        config.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 6);
        return new OfflineRecognizer(config);
    }

    public static string Decode(OfflineRecognizer recognizer, float[] samples, int start, int end)
    {
        var words = new System.Collections.Generic.List<string>();
        foreach (var (from, to) in Pieces(samples, start, end))
        {
            using var stream = recognizer.CreateStream();
            stream.AcceptWaveform(16000, samples[from..to]);
            recognizer.Decode(stream);
            string text = stream.Result.Text.Trim();
            if (text.Length > 0) words.Add(text);
        }
        return string.Join(" ", words);
    }
    public static System.Collections.Generic.IEnumerable<(int From, int To)> Pieces(float[] samples, int start, int end)
    {
        while (start < end)
        {
            int stop = Math.Min(end, start + 30 * 16000);
            if (stop < end)
            {
                // Prefer a quiet 100 ms interval before the attention window fills.
                double best = double.MaxValue;
                for (int pos = start + 20 * 16000; pos + 1600 <= start + 30 * 16000; pos += 1600)
                {
                    double energy = 0;
                    for (int i = pos; i < pos + 1600; i++) energy += samples[i] * samples[i];
                    if (energy <= best) { stop = pos + 800; best = energy; }
                }
            }
            yield return (start, stop);
            start = stop;
        }
    }
}
