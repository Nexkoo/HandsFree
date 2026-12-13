// Turns the captured audio of one dictation into text, during or after the recording.
// There is a single consumer because the worker protocol accepts one request at a time.
sealed class Live(Capture audio, Func<byte[], string, Flow, Task<Result>> run, string language, string engine, bool linear, CancellationToken cancel)
{
    const double Budget = 500;
    static string? paced;
    static double pace;
    readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Task loop = Task.CompletedTask;
    string lang = language;
    bool live, streams;
    int sent;
    // The chosen or recognized language, for corrections that depend on it.
    public string? Heard => lang != Spoken.Auto ? lang : recognized;
    string? recognized;
    public string Text { get; private set; } = "";
    public int Segments { get; private set; }

    // `expected` is the assumed cost in ms until this engine has been measured once.
    public void Start(Action<string, string>? preview, double expected, bool continuous = false)
    {
        if (continuous) { streams = true; loop = Follow(preview); return; }
        if (paced != engine) { paced = engine; pace = expected; }
        live = true; loop = Listen(preview);
    }
    public void Release() => released.TrySetResult();

    // The model keeps its own state and writes as the sound arrives. The whole recording stays in memory in case it fails.
    async Task Follow(Action<string, string>? preview)
    {
        try
        {
            while (!released.Task.IsCompleted)
            {
                if (audio.Since(sent, 8000) is not byte[] part) { await Wait(); continue; }
                var result = await Feed(part, Flow.Feed);
                if (!released.Task.IsCompleted) preview?.Invoke("", result.Text);
            }
        }
        catch (Exception) { streams = false; }
    }
    async Task<Result> Feed(byte[] part, Flow flow)
    {
        var result = await run(part, lang, flow | (sent == 0 ? Flow.First : Flow.None));
        sent += part.Length; Array.Clear(part);
        return result;
    }
    async Task<bool> EndFollow()
    {
        var recorded = audio.Finish();
        if (recorded.Count != 1 || recorded[0].Length < 4800) return false;
        try
        {
            cancel.ThrowIfCancellationRequested();
            var result = await Feed(recorded[0][sent..], Flow.Feed | Flow.Last);
            cancel.ThrowIfCancellationRequested();
            Text = result.Text; recognized = result.Language; Segments = 1;
            return true;
        }
        catch (Exception) when (!cancel.IsCancellationRequested) { return false; }
    }
    async Task Listen(Action<string, string>? preview)
    {
        int shown = 0; long next = 0;
        try
        {
            while (!released.Task.IsCompleted)
            {
                if (audio.Take() is byte[] part)
                {
                    await Commit(part);
                    shown = 0; preview?.Invoke(Text, "");
                }
                else if (preview != null && Environment.TickCount64 >= next && audio.Tail(Math.Max(shown, 16000) + 16000) is byte[] tail)
                {
                    // A preview still running at release delays the final text, so only fast engines get one.
                    if (pace * (linear ? tail.Length / 32000d : 1) > Budget) { Array.Clear(tail); await Wait(); continue; }
                    var result = await run(tail, lang, Flow.None);
                    shown = tail.Length; Array.Clear(tail);
                    Measure(result, shown);
                    next = Environment.TickCount64 + Math.Max(400, result.Ms * 2);
                    if (!released.Task.IsCompleted) preview(Text, result.Text);
                }
                else await Wait();
            }
        }
        // Commit gave the audio back. Finish retries it after the recording.
        catch (Exception) { }
    }
    Task Wait() => Task.WhenAny(Task.Delay(100), released.Task);
    void Measure(Result result, int bytes)
    {
        if (result.Ms > 0) pace = linear ? result.Ms / (bytes / 32000d) : result.Ms;
    }
    async Task Commit(byte[] part)
    {
        Result result;
        try
        {
            cancel.ThrowIfCancellationRequested();
            result = await run(part, lang, Flow.None);
            cancel.ThrowIfCancellationRequested();
        }
        catch { audio.Return(part); throw; }
        Measure(result, part.Length);
        Array.Clear(part); Segments++;
        if (result.Text.Length == 0) return;
        Text = Spoken.Join(Text, result.Text); recognized ??= result.Language;
        // Detection costs a second encoder pass in Whisper. Keep the first answer for this dictation.
        if (lang == "auto" && live && result.Language is { Length: > 0 } found) lang = found;
    }
    // Call once the microphone has stopped.
    public async Task Finish(Action<int, int> progress)
    {
        Release();
        await loop;
        if (streams && await EndFollow()) return;
        int total = audio.Finish().Count;
        for (int i = 1; audio.Take() is byte[] part; i++)
        {
            cancel.ThrowIfCancellationRequested();
            if (part.Length < 4800) continue;
            progress(i, total);
            await Commit(part);
        }
        cancel.ThrowIfCancellationRequested();
    }
}
