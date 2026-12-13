using System.Collections.Generic;

// Deterministic checks with a fake engine, and a real-time replay of a WAV for before/after measurements.
static class LiveBench
{
    static void Expect(bool ok, string name) { if (!ok) throw new Exception("Live · " + name); }
    static byte[] Frame(short level) => Enumerable.Range(0, 800).SelectMany(i => BitConverter.GetBytes(i % 2 == 0 ? level : (short)-level)).ToArray();
    static void Feed(Capture capture, int ms, short level)
    {
        var frame = Frame(level);
        for (int i = 0; i < ms; i += 50) capture.Add(frame);
    }
    static async Task Until(Func<bool> condition)
    {
        for (int i = 0; i < 300 && !condition(); i++) await Task.Delay(10);
        Expect(condition(), "timeout");
    }

    public static async Task Check()
    {
        // Every sample reaches the engine once and in order, one request at a time, even when the engine is slow.
        var audio = new Capture(); audio.Reset(true);
        var heard = new List<byte>(); int active = 0, calls = 0; var languages = new List<string>(); var gate = new TaskCompletionSource();
        async Task<Result> Slow(byte[] pcm, string lang)
        {
            Expect(++active == 1, "concurrent calls");
            if (++calls == 1) await gate.Task;
            await Task.Delay(5);
            heard.AddRange(pcm); languages.Add(lang); active--;
            return new("part" + calls, 2000, "", 0, null, "fr");
        }
        var live = new Live(audio, Slow, "auto", "check-slow", false, default);
        live.Start(null, 0);
        Feed(audio, 9000, 9000); Feed(audio, 400, 0);
        await Until(() => calls == 1);
        for (int i = 0; i < 5; i++) { Feed(audio, 9000, (short)(5000 + i)); Feed(audio, 400, 0); }
        gate.SetResult();
        await Until(() => live.Segments >= 2);
        Feed(audio, 1000, 8000);
        await live.Finish((_, _) => { });
        Expect(heard.Count == 32 * (6 * 9400 + 1000), "audio lost or repeated");
        for (int i = 0; i < 5; i++) Expect(heard[32 * (9400 * (i + 1) + 100)] == (byte)(5000 + i), "order");
        Expect(calls < 6, "backlog"); Expect(languages[0] == "auto" && languages.Skip(1).All(l => l == "fr"), "language");
        Expect(live.Text == string.Join(" ", Enumerable.Range(1, calls).Select(i => "part" + i)), "text");

        // A failure during the recording keeps the audio and falls back to transcription at the end.
        audio.Reset(true); int attempts = 0, bytes = 0;
        live = new Live(audio, (pcm, _) =>
        {
            if (++attempts == 1) throw new IOException("engine");
            bytes += pcm.Length; return Task.FromResult(new Result("ok", 1, "", 0, null));
        }, "fr", "check-failure", false, default);
        live.Start(null, 0);
        Feed(audio, 9000, 9000); Feed(audio, 400, 0);
        await Until(() => attempts == 1);
        Feed(audio, 2000, 9000);
        await live.Finish((_, _) => { });
        Expect(bytes == 32 * 11400 && live.Text == "ok ok", "failure recovery");

        // Previews never become final text, and stop when the engine is too slow.
        audio.Reset(true); var drafts = new List<string>(); int count = 0, cost = 10;
        live = new Live(audio, (pcm, _) => Task.FromResult(new Result("draft" + ++count, cost, "", 0, null)), "fr", "check-preview", false, default);
        live.Start((text, tail) => { Expect(text == "", "draft promoted"); drafts.Add(tail); cost = 900; }, 0);
        Feed(audio, 2000, 9000); await Until(() => drafts.Count == 1);
        Feed(audio, 1000, 9000); await Until(() => drafts.Count == 2);
        Feed(audio, 1000, 9000); await Task.Delay(600);
        Expect(count == 2, "slow preview");
        await live.Finish((_, _) => { });
        Expect(live.Text == "draft3" && live.Segments == 1, "single final");

        // Cancelling ignores an answer that arrives late.
        audio.Reset(true); var late = new TaskCompletionSource<Result>(); bool asked = false;
        using var cancel = new CancellationTokenSource();
        live = new Live(audio, (_, _) => { asked = true; return late.Task; }, "fr", "check-cancel", false, cancel.Token);
        live.Start(null, 0);
        Feed(audio, 9000, 9000); Feed(audio, 400, 0); await Until(() => asked);
        cancel.Cancel(); late.SetResult(new("late", 1, "", 0, null));
        bool cancelled = false;
        try { await live.Finish((_, _) => { }); } catch (OperationCanceledException) { cancelled = true; }
        Expect(cancelled && live.Text == "", "late answer");
        audio.Clear();
    }

    // --bench-live <model> <cpu|gpu> <wav> [reference.txt]
    public static async Task<int> Run(string[] args)
    {
        bool gpu = args[2] == "gpu", linear = Directory.Exists(args[1]);
        var pcm = Engine.Sample(Path.GetFullPath(args[3]), 32000 * 3600);
        var reference = args.Length > 4 ? File.ReadAllText(args[4]) : "";
        using var engine = new Engine();
        await engine.Run(args[1], gpu, "auto", Engine.Sample(), default);
        foreach (var (name, on, preview) in new[] { ("after release", false, false), ("live", true, false), ("live + text", true, true) })
        {
            var audio = new Capture(); audio.Reset(on);
            long memory = 0, first = -1; int requests = 0;
            var clock = Stopwatch.StartNew();
            var live = new Live(audio, async (data, lang) =>
            {
                requests++;
                var result = await engine.Run(args[1], gpu, lang, data, default);
                memory = Math.Max(memory, result.Memory); return result;
            }, "auto", args[1] + gpu, linear, default);
            if (on) { engine.Yield(true); live.Start(preview ? (_, _) => { if (first < 0) first = clock.ElapsedMilliseconds; } : null, 0); }
            for (int i = 0; i < pcm.Length; i += 1600)
            {
                // The classic mode ignores the recording time, so there is no need to wait for it.
                if (on) while (clock.ElapsedMilliseconds < i / 32) await Task.Delay(5);
                audio.Add(pcm.AsSpan(i, Math.Min(1600, pcm.Length - i)));
            }
            engine.Yield(false);
            var wait = Stopwatch.StartNew();
            await live.Finish((_, _) => { });
            Console.WriteLine($"{name,-14} {pcm.Length / 32000d:0} s   wait {wait.ElapsedMilliseconds} ms   first text {first} ms   requests {requests}   segments {live.Segments}   RAM {memory >> 20} MiB   WER {Measurement.WordError(reference, live.Text):P1}");
            if (Environment.GetEnvironmentVariable("HF_BENCH_TEXT") == "1") Console.WriteLine(live.Text);
        }
        return 0;
    }
}
