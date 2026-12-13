using NAudio.Wave;

partial class MainWindow
{
    bool gpuDown;
    Live? live;
    // A failed GPU stays off until the app restarts, the compute setting changes or a new test runs.
    bool UseGpu => !gpuDown && !Active.CpuOnly && (o.Backend == 2 || (o.Backend == 0 && o.Gpu));
    // Automatic also covers a language the active model does not know.
    string Speech => Active.CpuOnly || Spoken.Match(Active, o.Speech ?? Spoken.Auto) == null ? Spoken.Auto : o.Speech!;
    WaveInEvent? recording;
    CancellationTokenSource? work;
    DateTime started, unloadAt = DateTime.MaxValue;
    Desktop.Target target;
    bool stopping, released, testing, interruptTest;
    readonly Button cancel = new() { HorizontalAlignment = HorizontalAlignment.Left, Margin = new(0, 2, 0, 8), Visibility = Visibility.Collapsed };

    void Begin(string message)
    {
        timer.Interval = TimeSpan.FromMilliseconds(35);
        busy = true; pages.IsEnabled = menu.IsEnabled = Practicing;
        work = new();
        status.Text = message;
        cancel.Content = T("Annuler", "Cancel");
        cancel.Visibility = Practicing ? Visibility.Collapsed : Visibility.Visible;
    }
    void Finish()
    {
        Desktop.UnregisterHotKey(handle, 2);
        work?.Dispose(); work = null;
        busy = false; pages.IsEnabled = menu.IsEnabled = true;
        cancel.Visibility = Visibility.Collapsed;

        if (overlay.IsVisible) EndOverlay();
        if (hotkey == 0) status.Text = T("Raccourci indisponible. Modifie-le dans Réglages.", "Shortcut unavailable. Change it in Settings.");
    }
    async Task Import(Model m, string path)
    {
        if (busy) return;
        Begin("…");
        try
        {
            await m.Install(path, new Progress<(long Done, long Total)>(p => status.Text = m.Name + "   ·   " + (p.Total > 0 ? 100 * p.Done / p.Total : 0) + " %"), work!.Token);
            Choose(m);
        }
        catch (Exception e) { Error(e); }
        finally { Finish(); }
    }
    async Task Benchmark()
    {
        if (busy) return;
        Begin(T("Test local sur un extrait anglais…", "Testing with a local English sample…"));
        testing = true; bool dictate = false;
        bool english = Spoken.Match(Active, "en") != null;
        try
        {
            gpuDown = false;
            var token = work!.Token;
            var sample = Engine.Sample();
            async Task<Result> Measure(bool gpu)
            {
                Task<Result> Run() => engine.Run(Active.FileName, gpu, english ? "en" : Spoken.Auto, sample, token, flow: Flow.Measure);
                var result = await Run();
                // The first run includes one-time preparation, which no longer matters on a very slow engine.
                if (result.Ms < 15000) result = await Run();
                // A model made for other languages is only timed on this clip.
                if (english && !result.Text.Contains("country", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Benchmark");
                return result;
            }
            status.Text = "CPU · " + Active.Name;
            var cpu = await Measure(false);
            Result? gpu = null;
            string[] cards = Active.CpuOnly ? [] : await Engine.Adapters(token);
            int best = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                status.Text = $"Vulkan  {i + 1}/{cards.Length}   ·   {cards[i]}";
                engine.Device = i;
                try
                {
                    var measured = await Measure(true);
                    if (gpu == null || measured.Ms < gpu.Ms) { gpu = measured; best = i; }
                }
                catch (Exception) when (!token.IsCancellationRequested) { engine.Dispose(); }
            }
            token.ThrowIfCancellationRequested();
            o.SkippedTest = false;
            // This model runs on CPU only. Keep what is known about the graphics card for the others.
            if (!Active.CpuOnly)
            {
                o.Device = best; o.Adapter = gpu == null ? null : cards[best];
                o.Gpu = gpu != null && gpu.Ms < cpu.Ms;
            }
            // The clip lasts eleven seconds. Waiting longer than this after each dictation is unpleasant.
            bool slow = Math.Min(cpu.Ms, gpu?.Ms ?? long.MaxValue) > 3000;
            if (slow && Active.Featured) o.SizeLimit = Active.Bytes - 1;
            else if (!slow && Active.Bytes > o.SizeLimit) o.SizeLimit = long.MaxValue;
            string Info(Result? r) => r == null ? "—" : $"{r.Ms} ms · {r.Memory >> 20} MiB RAM" + (r.Dedicated is long v ? $" · {v >> 20} MiB VRAM" : "");
            o.Benchmark = $"CPU   {Info(cpu)}" + (Active.CpuOnly ? "" : $"\nVulkan   {Info(gpu)}");
            Save(); Refresh(); status.Text = T("Test terminé", "Test complete");
        }
        catch (Exception e) { dictate = interruptTest; if (!dictate) Error(e); }
        finally { testing = interruptTest = false; Finish(); Prepare(); }
        if (dictate) Start();
    }
    void Prepare()
    {
        engine.Device = o.Device;
        if (o.Memory == 0 || exiting) { engine.Dispose(); return; }
        try { engine.Prepare(Active.FileName, UseGpu); unloadAt = DateTime.Now.AddMinutes(o.IdleMinutes); }
        catch (Exception e) { Error(e); }
    }
    nint Hook(nint hwnd, int message, nint w, nint l, ref bool handled)
    {
        if (message == 0x219 && w == 7) Dispatcher.InvokeAsync(RefreshMics);
        if (message == 0x1a && o.FollowSystem && !busy) Dispatcher.InvokeAsync(Draw);
        if (message == 0x8001) Restore();
        // The installer asks before an update. A dictation in progress is never cut.
        if (message == 0x8002 && !busy) Dispatcher.InvokeAsync(Exit);
        if (message == 0x1a) UpdateTray();
        if (Snap(message, w, l) is { } answer) { handled = true; return answer; }
        if (message != 0x312) return 0;
        handled = true;
        if (w == 2) Cancel();
        else if (w == 1)
        {
            // Windows forgets that the keys are down each time Esc is registered or released, and sends the shortcut again.
            if (holding) return 0;
            holding = true; pressed = DateTime.Now; timer.Interval = TimeSpan.FromMilliseconds(35);
            if (!busy) { if (page != SetupPage) Start(); else if (Practicing && IsActive) StartPractice(); else Restore(); }
            // Dictating matters more than a speed test, which can run again later.
            else if (testing) { interruptTest = true; work?.Cancel(); }
            else if (recording != null && (o.Mode == 1 || (o.Mode == 2 && released))) Stop();
        }
        return 0;
    }
    void Cancel()
    {
        // Complete still waits for the running request, so it cannot leak into the next dictation.
        if (recording != null) Stop();
        work?.Cancel();
    }
    // Someone who holds the keys while one press is enough would start and stop in turn without knowing why.
    DateTime pressed;
    bool gripped, holding;
    static bool HoldsForNothing(int mode, TimeSpan since, bool down) => mode == 1 && down && since.TotalMilliseconds >= 700;
    static bool StopsOnRelease(int mode, TimeSpan held) => mode == 0 || (mode == 2 && held.TotalMilliseconds >= 400);
    void Tick(object? sender, EventArgs args)
    {
        if (holding && !Desktop.Down(hotkey)) holding = false;
        if (recording != null)
        {
            var elapsed = DateTime.Now - started;
            UpdateOverlay(elapsed);
            if (!gripped && !stopping && HoldsForNothing(o.Mode, DateTime.Now - pressed, Desktop.Down(hotkey))) { gripped = true; ShowHint(T("Un appui suffit. Réappuie pour finir.", "One press is enough. Press again to end.")); if (Practicing) ShowPractice(); }
            if (Practicing && stage != null) stage.Aim = audio.Level;
            if (Practicing) ShowKeys();
            bool up = !released && !Desktop.Down(hotkey);
            released |= up;
            // In automatic mode a long press ends on release, a short one waits for the next press.
            if ((up && StopsOnRelease(o.Mode, elapsed)) || elapsed.TotalMinutes >= 60) Stop();
        }
        else if (busy)
        {
            if (waveBox.IsVisible) CalmOverlay();
            // The text waits for the keys, see Desktop.Insert.
            bool holds = HoldsForNothing(o.Mode, DateTime.Now - pressed, Desktop.Down(hotkey));
            if (holds != gripped) { gripped = holds; Say(holds ? T("Relâche les touches", "Release the keys") : status.Text); }
        }
        else
        {
            if (!overlay.IsVisible && !holding) timer.Interval = TimeSpan.FromSeconds(2);
            if (o.Unloads && DateTime.Now > unloadAt) { engine.Dispose(); unloadAt = DateTime.MaxValue; }
        }
    }
    void Start()
    {
        target = Desktop.Current();
        if (target.Window == 0 || target.Window == handle && !Practicing) { status.Text = T("Sélectionne un champ dans une autre application.", "Focus another app first."); return; }
        Begin(T("Écoute…", "Listening…"));

        if (!Desktop.Escape(handle)) status.Text = T("Échap indisponible, utilise Annuler.", "Esc unavailable, use Cancel.");
        audio.Reset(o.Live, o.Live && Active.Streams); interrupted = stopping = released = gripped = false; started = DateTime.Now;
        try
        {
            recording = new WaveInEvent { DeviceNumber = MicIndex(), WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 50 };
            recording.DataAvailable += (_, e) => audio.Add(e.Buffer.AsSpan(0, e.BytesRecorded));
            recording.RecordingStopped += (_, e) => Dispatcher.InvokeAsync(() => Complete(e.Exception));
            recording.StartRecording();
            ShowOverlay();
            if (o.Sounds) System.Media.SystemSounds.Asterisk.Play();
            if (o.MuteOutput) _ = Mute(recording);
            Prepare();
            live = new(audio, Recognize, Speech, $"{Active.Id}|{UseGpu}|{o.Device}", Active.Linear, work!.Token);
            if (!o.Live) return;
            engine.Yield(true);
            live.Start(o.Preview && o.Position != HiddenOverlay ? ShowText : null,
                UseGpu || Active == Model.All[0] ? 0 : Active.Linear && Active.Cpu > 0 ? 1000 / Active.Cpu : double.MaxValue, Active.Streams);
        }
        catch (Exception e) { recording?.Dispose(); recording = null; Unmute(); Error(e); Finish(); tray.ShowBalloonTip(3000, "HandsFree", status.Text, System.Windows.Forms.ToolTipIcon.Error); if (o.HideTray) Restore(); }
    }
    void Stop()
    {
        if (stopping) return;
        stopping = true;
        if (gripped) { gripped = false; ShowHint(null); }
        live?.Release(); engine.Yield(false);
        try { recording?.StopRecording(); } catch (Exception e) { _ = Complete(e); }
    }
    async Task<Result> Recognize(byte[] pcm, string lang, Flow flow)
    {
        var token = work!.Token;
        try { return await engine.Run(Active.FileName, UseGpu, lang, pcm, token, o.Corrections.Hint(), flow); }
        catch (Exception) when (UseGpu && !token.IsCancellationRequested)
        {
            gpuDown = true;
            // The text so far is lost with the engine. Live sends the whole recording again.
            if (flow != Flow.None) throw;
            if (recording == null) Say(T("Nouvel essai sur CPU", "Retrying on CPU"));
            return await engine.Run(Active.FileName, false, lang, pcm, token, o.Corrections.Hint());
        }
    }
    async Task Complete(Exception? failure)
    {
        if (recording == null) return;
        recording.Dispose(); recording = null; Unmute();
        if (o.Sounds) System.Media.SystemSounds.Beep.Play();
        string pending = ""; string? written = null;
        try
        {
            var sw = Stopwatch.StartNew();
            Say(status.Text = T("Transcription", "Transcribing"));
            try
            {
                await live!.Finish((index, total) =>
                {
                    if (total > 1) Say(status.Text = T("Transcription", "Transcribing") + $" {index}/{total}");
                });
            }
            finally { pending = live!.Text; }
            if (live.Segments == 0) throw failure ?? new OperationCanceledException();
            pending = o.Corrections.Apply(pending, live.Heard);
            if (failure != null || interrupted) throw new IOException(T("Microphone interrompu", "Microphone interrupted"), failure);
            var transcription = pending;
            long ms = sw.ElapsedMilliseconds;
            if (pending.Length == 0) { Say(status.Text = T("Aucune voix détectée", "No speech detected")); return; }
            await Desktop.Insert(target, o.TrailingSpace && o.Submit == 0 ? pending + " " : pending, o.Paste ? Insertion.Paste : o.TypeOnly ? Insertion.Type : Insertion.Fast, o.Duration, work!.Token);
            pending = ""; lastText = written = transcription;
            // The text is already in the field. Nothing below may report the dictation as failed.
            bool extras = (o.Submit == 0 || Desktop.Submit(target, o.Submit == 2)) & (!o.CopyResult || Desktop.Copy(transcription));
            Say(T("Texte écrit", "Text entered")); tick.Visibility = Visibility.Visible;
            status.Text = T("Texte écrit en ", "Text entered in ") + $"{ms} ms, " + (UseGpu ? T("carte graphique", "graphics card") : T("processeur", "processor"));
            if (!extras) status.Text += ", " + T("envoi ou copie impossible", "could not send or copy");
            if (o.History)
            {
                Options.Write(Options.Journal, new[] { $"{DateTime.Now:g}   {transcription}" }.Concat(History()).Take(100).ToArray());
                if (page == 3) Draw();
            }
        }
        catch (Exception e)
        {
            if (work?.IsCancellationRequested == true || e is OperationCanceledException) Say(status.Text = T("Annulé", "Cancelled"));
            else
            {
                Error(e); Say(T("Vérifie HandsFree", "Check HandsFree"));
                if (pending.Length > 0 && !Practicing)
                {
                    recovery.Text = pending + (recovery.Text.Length == 0 ? "" : Environment.NewLine + recovery.Text); recovery.Visibility = clearRecovery.Visibility = Visibility.Visible;
                    status.Text = T("Dictée interrompue. Vérifie le texte récupéré.", "Interrupted. Review the recovered text.");
                }
                Restore();
            }
        }
        finally
        {
            audio.Clear(); live = null;
            if (o.Memory == 0) engine.Dispose();
            unloadAt = DateTime.Now.AddMinutes(o.IdleMinutes); Finish();
            if (Practicing) EndPractice(written, pending);
        }
    }
}
