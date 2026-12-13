using NAudio.Wave;

partial class MainWindow
{
    readonly MemoryStream audio = new();
    WaveInEvent? recording;
    CancellationTokenSource? work;
    DateTime started, hideAt, unloadAt = DateTime.MaxValue;
    Desktop.Target target;
    bool stopping, discard;
    readonly Button cancel = new() { HorizontalAlignment = HorizontalAlignment.Right, Padding = new(10, 4, 10, 4), Visibility = Visibility.Collapsed };

    void Begin(string message)
    {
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
        hideAt = DateTime.Now.AddSeconds(1.3);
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
            var sample = Engine.Sample();
            async Task<Result> Measure(bool gpu)
            {
                Task<Result> Run() => engine.Run(Active.FileName, gpu, "en", sample, work!.Token);
                await Run();
                var result = await Run();
                if (!result.Text.Contains("country", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Benchmark");
                return result;
            }
            var cpu = await Measure(false);
            Result? gpu = null;
            try { gpu = await Measure(true); } catch (Exception) when (!work!.IsCancellationRequested) { }
            o.Gpu = gpu != null && gpu.Ms < cpu.Ms;
            string Info(Result? r) => r == null ? "—" : $"{r.Ms} ms · {r.Memory >> 20} MiB";
            o.Benchmark = $"{Active.Id}   /   CPU {Info(cpu)}   /   Vulkan {Info(gpu)}   →   " + (o.Gpu ? "GPU" : "CPU");
            Save(); Draw(); status.Text = T("Test terminé", "Test complete");
        }
        catch (Exception e) { Error(e); }
        finally { engine.Dispose(); Finish(); }
    }
    nint Hook(nint hwnd, int message, nint w, nint l, ref bool handled)
    {
        if (message == 0x8001) Restore();
        if (message != 0x312) return 0;
        handled = true;
        if (w == 2) Cancel();
        else if (w == 1)
        {
            if (!busy) Start();
            else if (o.Mode == 1 && recording != null) Stop();
        }
        return 0;
    }
    void Cancel()
    {
        if (recording != null) { discard = true; Stop(); }
        else work?.Cancel();
    }
    void Tick(object? sender, EventArgs args)
    {
        if (recording != null)
        {
            var elapsed = DateTime.Now - started;
            bubble.Text = "●   " + T("Écoute", "Listening") + "    " + elapsed.ToString(@"mm\:ss");
            if ((o.Mode == 0 && !Desktop.Down(hotkey)) || elapsed.TotalMinutes >= 15) Stop();
        }
        else if (!busy)
        {
            if (overlay.IsVisible && DateTime.Now > hideAt) overlay.Hide();
            if (o.Memory == 1 && DateTime.Now > unloadAt) { engine.Dispose(); unloadAt = DateTime.MaxValue; }
        }
    }
    void Start()
    {
        target = Desktop.Current();
        if (target.Window == 0 || target.Window == handle) { status.Text = T("Sélectionne un champ dans une autre application.", "Focus another app first."); return; }
        Begin(T("Écoute…", "Listening…"));

        if (!Desktop.Escape(handle)) status.Text = T("Échap indisponible • bouton Annuler", "Esc unavailable • use Cancel");
        audio.SetLength(0); discard = stopping = false; started = DateTime.Now;
        try
        {
            if (o.Microphone > WaveIn.DeviceCount) throw new IOException(T("Microphone déconnecté", "Microphone disconnected"));
            recording = new WaveInEvent { DeviceNumber = o.Microphone - 1, WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 50 };
            recording.DataAvailable += (_, e) => audio.Write(e.Buffer, 0, e.BytesRecorded);
            recording.RecordingStopped += (_, e) => Dispatcher.InvokeAsync(() => Complete(e.Exception));
            recording.StartRecording();
            var area = SystemParameters.WorkArea;
            overlay.Left = area.Left + (area.Width - overlay.Width) / 2; overlay.Top = area.Bottom - 100;
            bubble.Text = status.Text; overlay.Show();
        }
        catch (Exception e) { recording?.Dispose(); recording = null; Error(e); Finish(); tray.ShowBalloonTip(3000, "HandsFree", status.Text, System.Windows.Forms.ToolTipIcon.Error); }
    }
    void Stop()
    {
        if (stopping) return;
        stopping = true;
        try { recording?.StopRecording(); } catch (Exception e) { _ = Complete(e); }
    }
    async Task Complete(Exception? failure)
    {
        if (recording == null) return;
        recording.Dispose(); recording = null;
        byte[] pcm = audio.ToArray();
        Array.Clear(audio.GetBuffer()); audio.SetLength(0);
        string pending = "";
        try
        {
            if (failure != null) throw failure;
            if (discard || pcm.Length < 4800) throw new OperationCanceledException();
            status.Text = bubble.Text = T("Transcription…", "Transcribing…");
            bool gpu = o.Backend == 2 || (o.Backend == 0 && o.Gpu);
            string lang = new[] { "auto", "fr", "en" }[o.Language];
            Task<Result> Run(bool useGpu) => engine.Run(Active.FileName, useGpu, lang, pcm, work!.Token);
            Result r;
            try { r = await Run(gpu); }
            catch (Exception) when (gpu && !work!.IsCancellationRequested)
            {
                o.Gpu = false; Save(); bubble.Text = T("Nouvel essai sur CPU", "Retrying on CPU"); r = await Run(false);
            }
            work!.Token.ThrowIfCancellationRequested();
            pending = r.Text;
            if (pending.Length == 0) { status.Text = bubble.Text = T("Aucune voix détectée", "No speech detected"); return; }
            await Desktop.Insert(target, pending, o.Paste, work.Token);
            pending = "";
            status.Text = bubble.Text = $"✓   {r.Backend}   ·   {r.Ms} ms";
            if (o.History)
            {
                Options.Write(Options.Journal, new[] { $"{DateTime.Now:g}   {r.Text}" }.Concat(History()).Take(100).ToArray());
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
                    status.Text = T("Insertion impossible. Copie le texte ci-dessus.", "Could not insert. Copy the text above.");
                }
                Restore();
            }
        }
        finally
        {
            Array.Clear(pcm);
            if (o.Memory == 0) engine.Dispose();
            unloadAt = DateTime.Now.AddMinutes(5); Finish();
        }
    }
}
