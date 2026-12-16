using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.Win32;

// The first five entries run on the engines of HandsFree 1.0 to 1.3. The others come from Catalog.json and run on transcribe.cpp.
record Model
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Repository { get; init; }
    public string Revision { get; init; } = "";
    public long Bytes { get; init; }
    public string Hash { get; init; } = "";
    public string Family { get; init; } = "whisper";
    public string License { get; init; } = "MIT";
    public string[] Languages { get; init; } = [];
    public bool Detects { get; init; } = true;
    public bool Streams { get; init; }
    // Longest audio in seconds the model was made for. 0 means no limit.
    public int Window { get; init; }
    // Published word error rate in percent, and seconds of audio per second on a Ryzen 4750U laptop.
    public Dictionary<string, double> Errors { get; init; } = new();
    public double Cpu { get; init; }
    public double Gpu { get; init; }
    public bool Featured { get; init; }
    public string French { get; init; } = "";
    public string English { get; init; } = "";

    public static readonly string Root = Store.Packaged ? Store.Data : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HandsFree");
    public static readonly string Folder = Path.Combine(Root, "models");
    public static readonly Model[] All = Read();
    static Model[] Read()
    {
        using var file = typeof(Model).Assembly.GetManifestResourceStream("Catalog.json")!;
        var catalog = JsonSerializer.Deserialize<Model[]>(file)!;
        Model Old(string id, string name, string twin, long mib, string hash = "")
        {
            var same = catalog.First(m => m.Name == twin);
            return same with { Id = id, Name = name, Repository = null, Bytes = mib << 20, Hash = hash, Featured = false, Gpu = id == "parakeet-ultra" ? 0 : same.Gpu };
        }
        // Configurations before 1.4.0 store a position in this list, so these five never move.
        return [
            Old("tiny", "Whisper Tiny", "Whisper Tiny", 75, "be07e048e1e599ad46341c8d2a135645097a538221678b7acdd1b1919c6e1b21") with { French = "Fourni avec HandsFree. Très rapide, mais peu précis.", English = "Included with HandsFree. Very fast, but not very accurate." },
            Old("small", "Whisper Small", "Whisper Small", 466, "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b"),
            Old("large-v3", "Whisper Large v3", "Whisper Large v3", 2951, "64d182b440b98d5203c4f9bd541544d84c605196c4f7b845dfa11fb23594d1e2"),
            Old("large-v3-turbo", "Whisper Large v3 Turbo", "Whisper Large v3 Turbo", 1549, "1fc70f774d38eb169993ac391eea357ef47c88757ef72ee5943879b7e8e2bc69"),
            Old("parakeet-ultra", "Parakeet Ultra", "Parakeet Ultra", 640),
            .. catalog];
    }
    // Used by the worker, which only receives a path.
    public static Model? At(string path) => All.FirstOrDefault(m => Path.GetFileName(m.FileName).Equals(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase));
    public bool Old => Repository == null;
    public bool IsParakeet => Id == "parakeet-ultra";
    public bool CpuOnly => IsParakeet;
    // Whisper always encodes 30 s. The cost of the other families follows the length of the audio.
    public bool Linear => Family != "whisper";
    public bool Installed => IsParakeet ? Parakeet.Files.All(f => File.Exists(Path.Combine(FileName, f.Name))) : File.Exists(FileName);
    public void Delete()
    {
        if (!IsParakeet) { File.Delete(FileName); File.Delete(Partial); return; }
        foreach (var file in Parakeet.Files) File.Delete(Path.Combine(FileName, file.Name));
        if (Directory.Exists(FileName) && !Directory.EnumerateFileSystemEntries(FileName).Any()) Directory.Delete(FileName);
    }
    public string FileName => !Old || IsParakeet ? Path.Combine(Folder, Id) : Id == "tiny" ? Path.Combine(AppContext.BaseDirectory, "tiny.bin") : Path.Combine(Folder, "ggml-" + Id + ".bin");
    public string Size => Amount(Bytes);
    public static string Amount(long bytes) => bytes >= 1L << 30 ? $"{bytes / 1073741824d:0.0} GiB" : $"{bytes >> 20} MiB";
    string Partial => FileName + ".part";
    public long PartialBytes => !Old && File.Exists(Partial) ? new FileInfo(Partial).Length : 0;
    public override string ToString() => $"{Name}   ·   {Size}" + (CpuOnly ? "   ·   CPU" : "");
    public string Page => "https://huggingface.co/" + (Repository ?? (IsParakeet ? "leogaudin/sherpa-onnx-nemo-parakeet-ultra-int8" : "ggerganov/whisper.cpp"));
    public async Task Install(string? from, IProgress<(long Done, long Total)> progress, CancellationToken cancel)
    {
        Directory.CreateDirectory(Folder);
        if (IsParakeet) { await Parakeet.Install(FileName, from, progress, cancel); return; }
        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        string url = Old ? $"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-{Id}.bin" : $"https://huggingface.co/{Repository}/resolve/{Revision}/{Id}";
        await Transfer(client, FileName, from, url, Hash, (done, total) => progress.Report((done, total)), cancel);
    }
    static readonly TimeSpan Stall = TimeSpan.FromSeconds(30);
    internal static async Task Transfer(HttpClient client, string destination, string? from, string url, string hash, Action<long, long> report, CancellationToken cancel)
    {
        // A dead connection would otherwise wait forever.
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        stall.CancelAfter(Stall);
        var temp = destination + (from == null ? ".part" : ".import");
        long offset = from == null && File.Exists(temp) ? new FileInfo(temp).Length : 0;

        client.DefaultRequestHeaders.Range = new RangeHeaderValue(offset, null);
        HttpResponseMessage? answer = null;
        try { if (from == null) answer = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stall.Token); }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new IOException("Timeout"); }
        using var response = answer;
        // Every byte is already there. The hash below decides whether they are the right ones.
        bool complete = offset > 0 && response?.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable;
        if (!complete) response?.EnsureSuccessStatusCode();
        if (response?.Content.Headers.ContentRange?.From != offset) offset = 0;
        try
        {
            if (!complete)
            {
                await using var source = from == null ? await response!.Content.ReadAsStreamAsync(cancel) : File.OpenRead(from);
                long length = offset + (response?.Content.Headers.ContentLength ?? (source.CanSeek ? source.Length : 0));
                var drive = new DriveInfo(Path.GetPathRoot(temp)!);
                if (length - offset > drive.AvailableFreeSpace) throw new InvalidOperationException("Disk full / Disque plein");
                await using var target = File.Open(temp, offset == 0 ? FileMode.Create : FileMode.Append, FileAccess.Write, FileShare.None);
                byte[] buffer = new byte[131072];
                int n; long last = 0;
                while ((n = await source.ReadAsync(buffer, stall.Token)) > 0)
                {
                    stall.CancelAfter(Stall);
                    await target.WriteAsync(buffer.AsMemory(0, n), cancel);
                    if (target.Position > 6000000000) throw new InvalidDataException();
                    if (Environment.TickCount64 - last >= 250) { last = Environment.TickCount64; report(target.Position, length); }
                }
                // A connection that closes early must resume, not fail the check below.
                if (target.Position < length) throw new IOException("Incomplete");
                report(length, length);
            }
            string actual;
            await using (var data = File.OpenRead(temp)) actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(data, cancel));
            if (actual != hash) { File.Delete(temp); throw new InvalidDataException("SHA-256 · " + Path.GetFileName(destination)); }
            cancel.ThrowIfCancellationRequested(); File.Move(temp, destination, true);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new IOException("Timeout"); }
        finally { if (from != null) File.Delete(temp); }
    }
}

class Options
{
    public Corrections Corrections { get; set; } = new();
    // Position and language number from versions before 1.4.0, read once by Load.
    public int ModelIndex { get; set; }
    public int Language { get; set; }
    public string? ModelId { get; set; }
    public string? Speech { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public Model Model => Model.All.FirstOrDefault(m => m.Id == ModelId) ?? Model.All[0];
    // Shortcut: 0 hold, 1 toggle, 2 both. Saved by number.
    public int Mode { get; set; } = 1;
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
    // Set when a featured model was too slow here, so that a smaller one is suggested instead.
    public long SizeLimit { get; set; } = long.MaxValue;
    public bool Paste { get; set; }
    public bool TypeOnly { get; set; }
    // Longest time in ms for a text to appear in progressive mode.
    public const int Shortest = 100, Longest = 3000;
    public int Duration { get; set; } = 400;
    public bool CopyResult { get; set; }
    public bool TrailingSpace { get; set; }
    // 0 nothing, 1 Enter, 2 Ctrl+Enter
    public int Submit { get; set; }
    public bool MuteOutput { get; set; }
    public bool StartHidden { get; set; }
    public bool HideTray { get; set; }
    public bool Updates { get; set; } = true;
    // Memory: 0 unload after use, 1 five minutes, 2 keep, 3 fifteen minutes, 4 one hour. Saved by number.
    [System.Text.Json.Serialization.JsonIgnore] public bool Unloads => Memory is 1 or 3 or 4;
    [System.Text.Json.Serialization.JsonIgnore] public int IdleMinutes => Memory switch { 3 => 15, 4 => 60, _ => 5 };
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
        try { return Read(File.ReadAllText(Config)); }
        catch (Exception e) when (e is IOException or JsonException) { return new() { Speech = Spoken.Auto }; }
    }
    internal static Options Read(string json)
    {
        var o = JsonSerializer.Deserialize<Options>(json) ?? new();
        if (!json.Contains("\"Configured\"")) { o.Configured = true; o.FollowSystem = false; o.Benchmark = null; }
        // Holding was the default before 1.8.0.
        if (!json.Contains("\"Mode\"")) o.Mode = 0;
        o.Corrections ??= new();
        if (o.Corrections.Terms == null) o.Corrections.Terms = new();
        o.Corrections.Words = (o.Corrections.Words ?? new()).Where(w => !string.IsNullOrWhiteSpace(w) && w.Length <= 100).ToList();
        foreach (var pair in o.Corrections.Terms.ToArray())
            if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value) || pair.Key.Length > 100 || pair.Value.Length > 100) o.Corrections.Terms.Remove(pair.Key);
        var chosen = o.ModelId == null ? Model.All.ElementAtOrDefault(o.ModelIndex) : Model.All.FirstOrDefault(m => m.Id == o.ModelId);
        if (chosen?.Installed != true) { chosen = Model.All[0]; o.Benchmark = null; }
        o.ModelId = chosen.Id;
        if (o.Memory is < 0 or > 4) o.Memory = 1;
        if (o.Backend is < 0 or > 2) o.Backend = 0;
        if (o.Mode is < 0 or > 2) o.Mode = 1;
        if (o.Position is < 0 or > 3) o.Position = 0;
        if (o.Device is < 0 or > 15) o.Device = 0;
        if (o.Submit is < 0 or > 2) o.Submit = 0;
        if (o.Duration is < Shortest or > Longest) o.Duration = 400;
        // Before 1.4.0 the language was a position: automatic, French, English.
        o.Speech ??= o.Language switch { 1 => "fr", 2 => "en", _ => Spoken.Auto };
        if (o.Speech != Spoken.Auto && !Spoken.All.Contains(o.Speech)) o.Speech = Spoken.Auto;
        if (o.Microphone < 0) o.Microphone = 0;
        if (string.IsNullOrWhiteSpace(o.Shortcut)) o.Shortcut = "Ctrl+Alt+Space";
        return o;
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
    // `limit` keeps the choice below a size in bytes, for a faster download or a PC that was too slow.
    public Model Recommend(bool gpu, string language, long limit = long.MaxValue)
    {
        // Integrated cards share the RAM and are usually not much faster than the reference laptop.
        bool strong = gpu && Vram >= 6;
        double speed = strong ? 2 : 6, room = strong ? Vram * 0.75 : Ram / 6d;
        if (Ram < 8 && !strong) return Model.All[0];
        var fits = Model.All.Where(m => m.Featured && m.Bytes <= limit && Spoken.Match(m, language) != null && m.Bytes / 1073741824d <= room).ToArray();
        double Wrong(Model m) => m.Errors.TryGetValue(language, out double error) ? error : 100;
        return fits.Where(m => (gpu ? m.Gpu : m.Cpu) >= speed).OrderBy(Wrong).FirstOrDefault(m => Wrong(m) < 20)
            ?? fits.OrderBy(Wrong).ThenByDescending(m => m.Cpu).FirstOrDefault() ?? Model.All[0];
    }
}
