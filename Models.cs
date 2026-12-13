using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.Win32;

record Model(string Id, string Size, string? Hash)
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HandsFree");
    public static readonly string Folder = Path.Combine(Root, "models");
    public static readonly Model[] All = [
        new("tiny","75 MiB","be07e048e1e599ad46341c8d2a135645097a538221678b7acdd1b1919c6e1b21"),
        new("small","466 MiB","1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b"),
        new("large-v3","2.9 GiB","64d182b440b98d5203c4f9bd541544d84c605196c4f7b845dfa11fb23594d1e2"),
        new("large-v3-turbo","1.5 GiB","1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69"),
        new("parakeet-ultra","640 MiB",null)];
    public bool IsParakeet => Id == "parakeet-ultra";
    public bool Installed => IsParakeet ? Parakeet.Files.All(f => File.Exists(Path.Combine(FileName, f.Name))) : File.Exists(FileName);
    public void Delete()
    {
        if (!IsParakeet) { File.Delete(FileName); return; }
        foreach (var file in Parakeet.Files) File.Delete(Path.Combine(FileName, file.Name));
        if (Directory.Exists(FileName) && !Directory.EnumerateFileSystemEntries(FileName).Any()) Directory.Delete(FileName);
    }
    public string FileName => IsParakeet ? Path.Combine(Folder, Id) : Id == "tiny" ? Path.Combine(AppContext.BaseDirectory, "tiny.bin") : Path.Combine(Folder, "ggml-" + Id + ".bin");
    public override string ToString() => IsParakeet ? $"Moondream · ONNX INT8 · {Size} · CPU" : $"Whisper {Id}   ·   {Size}";
    public async Task Install(string? from, IProgress<int> progress, CancellationToken cancel)
    {
        Directory.CreateDirectory(Folder);
        if (!IsParakeet)
        {
            using var client = new HttpClient();
            await Transfer(client, FileName, from, $"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-{Id}.bin", Hash!, progress.Report, cancel);
            return;
        }
        await Parakeet.Install(FileName, from, progress, cancel);
    }
    internal static async Task Transfer(HttpClient client, string destination, string? from, string url, string hash, Action<int> report, CancellationToken cancel)
    {
        var temp = destination + (from == null ? ".part" : ".import");
        long offset = from == null && File.Exists(temp) ? new FileInfo(temp).Length : 0;

        client.DefaultRequestHeaders.Range = new RangeHeaderValue(offset, null);
        using var response = from == null ? await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel) : null;
        if (response?.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable) File.Delete(temp);
        response?.EnsureSuccessStatusCode();
        if (response?.Content.Headers.ContentRange?.From != offset) offset = 0;
        try
        {
            await using (var source = from == null ? await response!.Content.ReadAsStreamAsync(cancel) : File.OpenRead(from))
            {
                long length = offset + (response?.Content.Headers.ContentLength ?? (source.CanSeek ? source.Length : 0));
                var drive = new DriveInfo(Path.GetPathRoot(temp)!);
                if (length - offset > drive.AvailableFreeSpace) throw new IOException("Disk full / Disque plein");
                await using var target = File.Open(temp, offset == 0 ? FileMode.Create : FileMode.Append, FileAccess.Write, FileShare.None);
                byte[] buffer = new byte[131072];
                int n, last = -1;
                while ((n = await source.ReadAsync(buffer, cancel)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, n), cancel);
                    if (target.Position > 3200000000) throw new InvalidDataException();
                    int percent = length > 0 ? (int)Math.Min(100, target.Position * 100 / length) : 0;
                    if (percent != last) { report(percent); last = percent; }
                }
            }
            string actual;
            await using (var data = File.OpenRead(temp)) actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(data, cancel));
            if (actual != hash) { File.Delete(temp); throw new InvalidDataException("SHA-256 · " + Path.GetFileName(destination)); }
            cancel.ThrowIfCancellationRequested(); File.Move(temp, destination, true); report(100);
        }
        finally { if (from != null) File.Delete(temp); }
    }
}

class Options
{
    public Corrections Corrections { get; set; } = new();
    public int ModelIndex { get; set; }
    public int Language { get; set; }
    public int Mode { get; set; }
    public int Memory { get; set; } = 1;
    public int Backend { get; set; }
    public int Microphone { get; set; }
    public string? MicName { get; set; }
    public bool Sounds { get; set; }
    public bool Live { get; set; }
    public bool Preview { get; set; } = true;
    public int Position { get; set; }
    public bool FollowSystem { get; set; } = true;
    public bool SkippedTest { get; set; }
    public bool Configured { get; set; }
    public int Device { get; set; }
    public string? Adapter { get; set; }
    public bool Paste { get; set; }
    public bool TypeOnly { get; set; }
    public bool Dark { get; set; }
    public bool History { get; set; }
    public bool English { get; set; } = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "fr";
    public string Shortcut { get; set; } = "Ctrl+Alt+Space";
    public bool Gpu { get; set; }
    public string? Benchmark { get; set; }
    public static string Config => Path.Combine(Model.Root, "config.json");
    public static string Journal => Path.Combine(Model.Root, "history.json");
    public static void Write(string file, object data)
    {
        File.WriteAllText(file + ".new", JsonSerializer.Serialize(data));
        File.Move(file + ".new", file, true);
    }
    public static Options Load()
    {
        Directory.CreateDirectory(Model.Root);
        try
        {
            var json = File.ReadAllText(Config);
            var o = JsonSerializer.Deserialize<Options>(json) ?? new();
            if (!json.Contains("\"Configured\"")) { o.Configured = true; o.FollowSystem = false; o.Benchmark = null; }
            o.Corrections ??= new();
            if (o.Corrections.Terms == null) o.Corrections.Terms = new();
            o.Corrections.Words = (o.Corrections.Words ?? new()).Where(w => !string.IsNullOrWhiteSpace(w) && w.Length <= 100).ToList();
            foreach (var pair in o.Corrections.Terms.ToArray())
                if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value) || pair.Key.Length > 100 || pair.Value.Length > 100) o.Corrections.Terms.Remove(pair.Key);
            if (o.ModelIndex < 0 || o.ModelIndex >= Model.All.Length || !Model.All[o.ModelIndex].Installed) { o.ModelIndex = 0; o.Benchmark = null; }
            if (o.Memory is < 0 or > 2) o.Memory = 1;
            if (o.Backend is < 0 or > 2) o.Backend = 0;
            if (o.Mode is < 0 or > 1) o.Mode = 0;
            if (o.Position is < 0 or > 2) o.Position = 0;
            if (o.Device is < 0 or > 15) o.Device = 0;
            if (o.Language is < 0 or > 2) o.Language = 0;
            if (o.Microphone < 0) o.Microphone = 0;
            if (string.IsNullOrWhiteSpace(o.Shortcut)) o.Shortcut = "Ctrl+Alt+Space";
            return o;
        }
        catch (Exception e) when (e is IOException or JsonException) { return new(); }
    }
}

record Hardware(string Name, long Vram, long Ram)
{
    public static Hardware Read()
    {
        long ram = (long)Math.Round(new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory / 1073741824d);
        Hardware best = new("CPU", 0, ram);
        using var cards = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        foreach (var id in cards?.GetSubKeyNames().Where(x => int.TryParse(x, out _)) ?? [])
        {
            using var card = cards!.OpenSubKey(id);
            if (card?.GetValue("DriverDesc") is not string name) continue;
            long memory = (long)Math.Round((card.GetValue("HardwareInformation.qwMemorySize") as long? ?? 0) / 1073741824d);
            if (memory >= best.Vram) best = new(name, memory, ram);
        }
        return best;
    }
    public int Recommend(bool gpu) => gpu && Ram >= 16 && Vram >= 8 ? 2 : gpu && Ram >= 8 && Vram >= 4 ? 3 : Ram >= 8 && Environment.ProcessorCount >= 4 ? 4 : 0;
}
