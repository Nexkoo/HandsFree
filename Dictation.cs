using NAudio.Wave;

partial class MainWindow
{
    bool gpuDown;
    Live? live;
    // A failed GPU stays off until the app restarts, the compute setting changes or a new test runs.
    bool UseGpu => !gpuDown && !Active.IsParakeet && (o.Backend == 2 || (o.Backend == 0 && o.Gpu));
    WaveInEvent? recording;
    CancellationTokenSource? work;
    DateTime started, unloadAt = DateTime.MaxValue;
    Desktop.Target target;
    bool stopping;
    readonly Button cancel = new() { HorizontalAlignment = HorizontalAlignment.Right, Padding = new(10, 4, 10, 4), Visibility = Visibility.Collapsed };

    void Begin(string message)
    {
        timer.Interval = TimeSpan.FromMilliseconds(35);
        busy = true; pages.IsEnabled = menu.IsEnabled = false;
        work = new();
        status.Text = message;
        cancel.Content = T("Annuler", "Cancel");
        cancel.Visibility = Visibility.Visible;
    }
    void Finish()
    {
        Desktop.UnregisterHotKey(handle, 2);
        work?.Dispose(); work = null;
        busy = false; pages.IsEnabled = menu.IsEnabled = true;
        cancel.Visibility = Visibility.Collapsed;

        if (overlay.IsVisible) EndOverlay();
        if (hotkey == 0) status.Text = T("Raccourci indisponible • Réglages", "Shortcut unavailable • Settings");
    }
    async Task Install(int index, string? path)
    {
        if (busy) return;
        Begin("…");
        try
        {
            var m = Model.All[index];
            await m.Install(path, new Progress<int>(p => status.Text = m.Id + "   ·   " + p + " %"), work!.Token);
            Choose(index);
        }
        catch (Exception e) { Error(e); }
        finally { Finish(); }
    }
    async Task Benchmark()
    {
        if (busy) return;
        Begin(T("Test local sur un extrait anglais…", "Testing with a local English sample…"));
        try
        {
            gpuDown = false;
            var token = work!.Token;
            var sample = Engine.Sample();
            async Task<Result> Measure(bool gpu)
            {
                Task<Result> Run() => engine.Run(Active.FileName, gpu, "en", sample, token);
                await Run();
                var result = await Run();
                if (!result.Text.Contains("country", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Benchmark");
                return result;
            }
            status.Text = "CPU · " + Active.Id;
            var cpu = await Measure(false);
            Result? gpu = null;
            string[] cards = Active.IsParakeet ? [] : await Engine.Adapters(token);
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
            // Parakeet runs on CPU only. Keep what is known about the graphics card for Whisper.
            if (!Active.IsParakeet)
            {
                o.Device = best; o.Adapter = gpu == null ? null : cards[best];
                o.Gpu = gpu != null && gpu.Ms < cpu.Ms;
            }
            string Info(Result? r) => r == null ? "—" : $"{r.Ms} ms · {r.Memory >> 20} MiB RAM" + (r.Dedicated is long v ? $" · {v >> 20} MiB VRAM" : "");
            o.Benchmark = $"CPU   {Info(cpu)}" + (Active.IsParakeet ? "" : $"\nVulkan   {Info(gpu)}");
            Save(); Draw(); status.Text = T("Test terminé", "Test complete");
        }
        catch (Exception e) { Error(e); }
        finally { Finish(); Prepare(); }
    }
    void Prepare()
    {
        engine.Device = o.Device;
        if (o.Memory == 0 || exiting) { engine.Dispose(); return; }
        try { engine.Prepare(Active.FileName, UseGpu); unloadAt = DateTime.Now.AddMinutes(5); }
        catch (Exception e) { Error(e); }
    }
    nint Hook(nint hwnd, int message, nint w, nint l, ref bool handled)
    {
        if (message == 0x219 && w == 7) Dispatcher.InvokeAsync(RefreshMics);
        if (message == 0x1a && o.FollowSystem && !busy) Dispatcher.InvokeAsync(Draw);
        if (message == 0x8001) Restore();
        if (message != 0x312) return 0;
        handled = true;
        if (w == 2) Cancel();
        else if (w == 1)
        {
            if (!busy) { if (page == SetupPage) Restore(); else Start(); }
            else if (o.Mode == 1 && recording != null) Stop();
        }
        return 0;
    }
    void Cancel()
    {
        // Complete still waits for the running request, so it cannot leak into the next dictation.
        if (recording != null) Stop();
        work?.Cancel();
    }
    void Tick(object? sender, EventArgs args)
    {
        if (recording != null)
        {
            var elapsed = DateTime.Now - started;
            UpdateOverlay(elapsed);
            if ((o.Mode == 0 && !Desktop.Down(hotkey)) || elapsed.TotalMinutes >= 60) Stop();
        }
        else if (!busy)
        {
            if (!overlay.IsVisible) timer.Interval = TimeSpan.FromSeconds(2);
            if (o.Memory == 1 && DateTime.Now > unloadAt) { engine.Dispose(); unloadAt = DateTime.MaxValue; }
        }
    }
    void Start()
    {
        target = Desktop.Current();
        if (target.Window == 0 || target.Window == handle) { status.Text = T("Sélectionne un champ dans une autre application.", "Focus another app first."); return; }
        Begin(T("Écoute…", "Listening…"));

        if (!Desktop.Escape(handle)) status.Text = T("Échap indisponible • bouton Annuler", "Esc unavailable • use Cancel");
        audio.Reset(o.Live); interrupted = stopping = false; started = DateTime.Now;
        try
        {
            recording = new WaveInEvent { DeviceNumber = MicIndex(), WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 50 };
            recording.DataAvailable += (_, e) => audio.Add(e.Buffer.AsSpan(0, e.BytesRecorded));
            recording.RecordingStopped += (_, e) => Dispatcher.InvokeAsync(() => Complete(e.Exception));
            recording.StartRecording();
            ShowOverlay();
            if (o.Sounds) System.Media.SystemSounds.Asterisk.Play();
            Prepare();
            live = new(audio, Recognize, new[] { "auto", "fr", "en" }[o.Language], $"{Active.Id}|{UseGpu}|{o.Device}", Active.IsParakeet, work!.Token);
            if (!o.Live) return;
            engine.Yield(true);
            live.Start(o.Preview ? ShowText : null, UseGpu || Active.IsParakeet || o.ModelIndex == 0 ? 0 : double.MaxValue);
        }
        catch (Exception e) { recording?.Dispose(); recording = null; Error(e); Finish(); tray.ShowBalloonTip(3000, "HandsFree", status.Text, System.Windows.Forms.ToolTipIcon.Error); }
    }
    void Stop()
    {
        if (stopping) return;
        stopping = true;
        live?.Release(); engine.Yield(false);
        try { recording?.StopRecording(); } catch (Exception e) { _ = Complete(e); }
    }
    async Task<Result> Recognize(byte[] pcm, string lang)
    {
        var token = work!.Token;
        try { return await engine.Run(Active.FileName, UseGpu, lang, pcm, token, o.Corrections.Hint()); }
        catch (Exception) when (UseGpu && !token.IsCancellationRequested)
        {
            gpuDown = true;
            if (recording == null) bubble.Text = T("Nouvel essai sur CPU", "Retrying on CPU");
            return await engine.Run(Active.FileName, false, lang, pcm, token, o.Corrections.Hint());
        }
    }
    async Task Complete(Exception? failure)
    {
        if (recording == null) return;
        recording.Dispose(); recording = null;
        wave.Visibility = Visibility.Collapsed;
        if (o.Sounds) System.Media.SystemSounds.Beep.Play();
        string pending = "";
        try
        {
            var sw = Stopwatch.StartNew();
            status.Text = bubble.Text = T("Transcription…", "Transcribing…");
            try
            {
                await live!.Finish((index, total) =>
                {
                    if (total > 1) status.Text = bubble.Text = T("Transcription", "Transcribing") + $"  {index}/{total}";
                });
            }
            finally { pending = live!.Text; }
            if (live.Segments == 0) throw failure ?? new OperationCanceledException();
            pending = o.Corrections.Apply(pending);
            if (failure != null || interrupted) throw new IOException(T("Microphone interrompu", "Microphone interrupted"), failure);
            var transcription = pending;
            long ms = sw.ElapsedMilliseconds;
            if (pending.Length == 0) { status.Text = bubble.Text = T("Aucune voix détectée", "No speech detected"); return; }
            await Desktop.Insert(target, pending, o.Paste ? Insertion.Paste : o.TypeOnly ? Insertion.Type : Insertion.Fast, work!.Token);
            pending = "";
            status.Text = bubble.Text = $"✓   {(UseGpu ? "Vulkan" : "CPU")}   ·   {ms} ms";
            if (o.History)
            {
                Options.Write(Options.Journal, new[] { $"{DateTime.Now:g}   {transcription}" }.Concat(History()).Take(100).ToArray());
                if (page == 3) Draw();
            }
        }
        catch (Exception e)
        {
            if (work?.IsCancellationRequested == true || e is OperationCanceledException) status.Text = bubble.Text = T("Annulé", "Cancelled");
            else
            {
                Error(e); bubble.Text = T("Vérifie HandsFree", "Check HandsFree");
                if (pending.Length > 0)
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
            unloadAt = DateTime.Now.AddMinutes(5); Finish();
        }
    }
}
