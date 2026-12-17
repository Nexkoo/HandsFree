using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media.Animation;

// Models download one after the other in the background, so dictation stays available.
partial class MainWindow
{
    // The first entry is being downloaded. Each one remembers which model was active when it was requested.
    readonly List<(Model Model, string Active)> queue = new();
    CancellationTokenSource? transfer;
    bool paused, abandoned, running, docked, held;
    long received;
    double left;
    string? notice;
    Func<Model, IProgress<(long Done, long Total)>, CancellationToken, Task> install = (m, progress, cancel) => m.Install(null, progress, cancel);
    // A strip at the bottom of the window. Its top edge is the progress line.
    const int DockHeight = 56;
    readonly ProgressBar transferBar = new() { Height = 2.5, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent, Margin = new(0, -1, 0, 0) };
    readonly TextBlock transferText = new() { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    readonly DockPanel transferLine = new();
    readonly Border transferDock = new() { Height = DockHeight, VerticalAlignment = VerticalAlignment.Bottom, BorderThickness = new(0, 1, 0, 0), Visibility = Visibility.Collapsed };
    readonly TranslateTransform transferShift = new(0, DockHeight);
    void DrawTransfer()
    {
        if (Practicing) { ShowPractice(); SayTrial(); }
        if (queue.Count > 0)
        {
            string name = queue[0].Model.Name; bool focused = transferLine.IsKeyboardFocusWithin;
            var hold = LinkOf(paused ? T("Reprendre", "Resume") : "Pause", TogglePause); var drop = LinkOf(T("Annuler", "Cancel"), Abandon);
            transferLine.Children.Clear();
            foreach (var (link, about) in new[] { (drop, T("Annuler le téléchargement de ", "Cancel the download of ")), (hold, paused ? T("Reprendre ", "Resume ") : T("Mettre en pause ", "Pause ")) })
            {
                link.Margin = new(16, 0, -4, 0); link.VerticalAlignment = VerticalAlignment.Center;
                AutomationProperties.SetName(link, about + name); DockPanel.SetDock(link, Dock.Right); transferLine.Children.Add(link);
            }
            transferLine.Children.Add(transferText);
            if (focused) hold.Focus();
            transferBar.SetResourceReference(ForegroundProperty, paused ? "Off" : "Fg"); AutomationProperties.SetName(transferBar, T("Progression du téléchargement", "Download progress"));
            if (transfer == null) { received = queue[0].Model.PartialBytes; Advance(false); }
            SayTransfer();
        }
        ShowTransfer(queue.Count > 0);
    }
    void SayTransfer()
    {
        if (queue.Count == 0) return;
        var m = queue[0].Model; int waiting = queue.Count - 1;
        string text = !paused && notice != null ? notice : (paused ? T("En pause, ", "Paused, ") : "") + Units($"{Model.Amount(received)} {T("sur", "of")} {Model.Amount(m.Bytes)}") + (paused || left <= 0 ? "" : ", " + Remaining(left));
        transferText.Inlines.Clear();
        transferText.Inlines.Add(new Run(m.Name) { FontWeight = FontWeights.SemiBold });
        transferText.Inlines.Add(scroll.ActualWidth < 760 ? new LineBreak() : new Run("   "));
        transferText.Inlines.Add(new Run(text + (waiting > 0 ? $", {waiting} " + T("en attente", "waiting") : "")) { FontSize = 16, Foreground = Dim });
    }
    void Advance(bool moving)
    {
        double value = 100d * received / Math.Max(1, queue[0].Model.Bytes);
        if (moving && Motion) transferBar.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(value, TimeSpan.FromMilliseconds(250)));
        else { transferBar.BeginAnimation(RangeBase.ValueProperty, null); transferBar.Value = value; }
    }
    // Slides over the page. The room is taken once it has arrived and given back before it leaves, so the page never jumps.
    void ShowTransfer(bool show)
    {
        if (show == docked) return;
        docked = show; transferDock.Visibility = Visibility.Visible;
        if (!show) { held = false; Center(); }
        void End()
        {
            if (docked != show) return;
            if (show) { held = true; Center(); } else transferDock.Visibility = Visibility.Collapsed;
        }
        double to = show ? 0 : DockHeight;
        if (Motion) transferShift.BeginAnimation(TranslateTransform.YProperty, Glide(to, show ? 300 : 200, End));
        else { transferShift.BeginAnimation(TranslateTransform.YProperty, null); transferShift.Y = to; End(); }
    }
    void Download(Model m)
    {
        if (m.Installed || queue.Any(q => q.Model == m)) return;
        long missing = m.Bytes - m.PartialBytes - new DriveInfo(Path.GetPathRoot(Model.Folder)!).AvailableFreeSpace;
        if (missing > 0) { status.Text = Units(T($"Espace disque insuffisant. Libère encore {Model.Amount(missing)}.", $"Not enough disk space. Free another {Model.Amount(missing)}.")); return; }
        queue.Add((m, Active.Id));
        DrawTransfer(); _ = RunQueue();
        Refresh();
    }
    // A pause keeps the received part and the place in the queue.
    void TogglePause()
    {
        paused = !paused;
        if (paused) transfer?.Cancel(); else _ = RunQueue();
        DrawTransfer(); Refresh();
    }
    // Deletes the received part, then goes on with the next model.
    void Abandon()
    {
        if (queue.Count == 0) return;
        paused = false;
        if (transfer != null) { abandoned = true; transfer.Cancel(); return; }
        Discard(queue[0].Model); queue.RemoveAt(0); DrawTransfer(); _ = RunQueue(); Refresh();
    }
    void Discard(Model m) { try { if (m.Installed || m.PartialBytes > 0) m.Delete(); } catch (Exception e) { Error(e); } }
    // Pages with typed text are left alone.
    void Refresh()
    {
        if (page == 1 && modelList != null) RenderModels(modelList);
        else if (page is 0 or 2 || page == SetupPage && step == 1) Draw();
    }
    async Task RunQueue()
    {
        if (running) return;
        running = true;
        try { while (queue.Count > 0 && !paused && !exiting) await RunFirst(); } finally { running = false; }
    }
    async Task RunFirst()
    {
        var (m, before) = queue[0];
        using var session = transfer = new();
        received = m.PartialBytes; left = 0; notice = null; Advance(false); DrawTransfer();
        bool done = false, lost = false;
        try
        {
            var meter = new Meter();
            var progress = new Progress<(long Done, long Total)>(p =>
            {
                if (session != transfer || paused) return;
                meter.Add(p.Done, Environment.TickCount64);
                received = p.Done; left = meter.Speed > 0 ? (p.Total - p.Done) / meter.Speed : 0;
                notice = p.Done >= p.Total ? T("Vérification du fichier…", "Checking the file…") : null;
                Advance(true); SayTransfer();
            });
            await Task.Run(() => Persist(() => install(m, progress, session.Token), () => m.PartialBytes,
                () => Dispatcher.InvokeAsync(() => { notice = T("Connexion perdue. Nouvel essai…", "Connection lost. Trying again…"); SayTransfer(); }),
                n => Task.Delay(TimeSpan.FromSeconds(Math.Min(30, 1 << n)), session.Token), session.Token));
            done = true;
        }
        catch (Exception) when (session.IsCancellationRequested) { }
        catch (Exception e)
        {
            lost = e is IOException or HttpRequestException { StatusCode: null or >= HttpStatusCode.InternalServerError };
            Error(e is IOException or HttpRequestException ? new IOException(T("Téléchargement interrompu. Vérifie la connexion, puis reprends-le.", "Download interrupted. Check the connection, then resume it.")) : e);
        }
        transfer = null;
        if (exiting) return;
        if (abandoned) { abandoned = done = false; Discard(m); }
        else if (!done && (lost || session.IsCancellationRequested))
        {
            // Still first in the queue, waiting for Resume.
            paused |= lost; DrawTransfer(); Refresh(); return;
        }
        queue.RemoveAt(0); if (queue.Count == 0) paused = false;
        DrawTransfer();
        if (!done) { Refresh(); return; }
        if (!IsVisible && !o.HideTray) tray.ShowBalloonTip(3000, "HandsFree", m.Name + T(" est prêt.", " is ready."), System.Windows.Forms.ToolTipIcon.Info);
        // The first dictation was waiting for this model.
        if (page == SetupPage && m == wanted && Active.Id == before) { Adopt(m); return; }
        // A dictation or a test in progress keeps its engine, and so does the first launch.
        while ((busy || page == SetupPage) && !exiting) await Task.Delay(200);
        if (exiting) return;
        // Another choice made in the meantime wins.
        if (Active.Id == before) Choose(m);
        else { Refresh(); status.Text = m.Name + T(" est téléchargé.", " is downloaded."); }
    }
    string Remaining(double seconds) => seconds < 60 ? T("moins d’une minute", "less than a minute") : seconds < 3600 ? $"{Math.Ceiling(seconds / 60):0} min" : $"{(int)seconds / 3600} h {(int)seconds % 3600 / 60:00}";

    // Average speed over the last few seconds.
    sealed class Meter
    {
        long bytes = -1, time;
        public double Speed { get; private set; }
        public void Add(long done, long now)
        {
            if (bytes >= 0 && done >= bytes)
            {
                if (now - time < 500) return;
                double current = (done - bytes) * 1000d / (now - time);
                Speed = Speed == 0 ? current : Speed * 0.8 + current * 0.2;
            }
            bytes = done; time = now;
        }
    }
    // A lost connection resumes by itself, unless several tries in a row bring nothing.
    static async Task Persist(Func<Task> attempt, Func<long> got, Action lost, Func<int, Task> wait, CancellationToken cancel)
    {
        for (int failures = 0; ;)
        {
            long before = got();
            try { await attempt(); return; }
            catch (Exception e) when (!cancel.IsCancellationRequested && e is IOException or HttpRequestException { StatusCode: null or >= HttpStatusCode.InternalServerError })
            {
                if (got() > before) failures = 0;
                if (++failures > 5) throw;
                lost(); await wait(failures);
            }
        }
    }

    // The queue with a download that never ends, so no file and no network are involved.
    async Task CheckQueue()
    {
        void Expect(bool ok, string name) { if (!ok) throw new InvalidOperationException("Queue · " + name); }
        async Task Until(Func<bool> ready, string name) { for (int i = 0; i < 100 && !ready(); i++) await Task.Delay(20); Expect(ready(), name); }
        var real = install; int started = 0; var models = Model.All.Where(m => !m.Old && !m.Installed && m.PartialBytes == 0).Take(2).ToArray();
        if (models.Length < 2) return;
        install = (m, progress, cancel) => { Interlocked.Increment(ref started); progress.Report((m.Bytes / 2, m.Bytes)); return Task.Delay(Timeout.Infinite, cancel); };
        try
        {
            foreach (var m in models) queue.Add((m, Active.Id));
            _ = RunQueue(); _ = RunQueue();
            await Until(() => started == 1 && received == models[0].Bytes / 2, "start"); Expect(docked && transferDock.Visibility == Visibility.Visible, "strip");
            TogglePause(); await Until(() => transfer == null && !running, "pause"); Expect(queue.Count == 2 && docked && paused, "paused model keeps its place");
            TogglePause(); await Until(() => started == 2, "resume"); Expect(queue[0].Model == models[0], "same model");
            TogglePause(); TogglePause(); await Until(() => started == 3 && transfer is { IsCancellationRequested: false }, "quick change of mind"); Expect(queue.Count == 2, "nothing lost");
            Abandon(); await Until(() => started == 4, "next model"); Expect(queue.Count == 1 && queue[0].Model == models[1] && docked, "first one removed");
            TogglePause(); await Until(() => !running, "pause again"); Abandon(); Expect(queue.Count == 0 && !paused && !docked, "empty");
            await Until(() => transferDock.Visibility == Visibility.Collapsed && !held, "strip gone"); Expect(started == 4 && !abandoned, "idle");
        }
        finally { paused = true; transfer?.Cancel(); queue.Clear(); install = real; paused = false; }
    }

    sealed class Flaky(byte[] file) : HttpMessageHandler
    {
        public int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            long from = request.Headers.Range!.Ranges.Single().From ?? 0;
            if (from >= file.Length) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable));
            // The first answer stops halfway, like a dropped connection.
            var content = new StreamContent(++Requests == 1 ? new Broken(file[..(file.Length / 2)]) : new MemoryStream(file[(int)from..]));
            content.Headers.ContentLength = file.Length - from; content.Headers.ContentRange = new(from, file.Length - 1, file.Length);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = content });
        }
        sealed class Broken(byte[] data) : MemoryStream(data)
        {
            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancel = default) =>
                Position == Length ? throw new IOException("Dropped") : base.ReadAsync(buffer, cancel);
        }
    }
    static async Task CheckDownloads()
    {
        static void Expect(bool ok, string name) { if (!ok) throw new InvalidOperationException("Download · " + name); }
        var folder = Directory.CreateTempSubdirectory("HandsFree-");
        try
        {
            var file = new byte[400000]; Random.Shared.NextBytes(file);
            string path = Path.Combine(folder.FullName, "m.gguf"), hash = Convert.ToHexStringLower(SHA256.HashData(file));
            long Got() => File.Exists(path + ".part") ? new FileInfo(path + ".part").Length : 0;
            var server = new Flaky(file); using var client = new HttpClient(server); int lost = 0;
            Task Get(string expected) => Model.Transfer(client, path, null, "http://test/m", expected, (_, _) => { }, default);
            await Persist(() => Get(hash), Got, () => { lost++; Expect(Got() == 200000, "partial file"); }, _ => Task.CompletedTask, default);
            Expect(server.Requests == 2 && lost == 1 && File.ReadAllBytes(path).AsSpan().SequenceEqual(file) && Got() == 0, "resume");
            // Paused during the check: the whole file is already there.
            File.Move(path, path + ".part"); await Get(hash);
            Expect(server.Requests == 2 && File.Exists(path), "complete file");
            File.Delete(path);
            bool refused = false;
            try { await Get(new string('0', 64)); } catch (InvalidDataException) { refused = true; }
            Expect(refused && !File.Exists(path) && Got() == 0, "wrong file");
            async Task<int> Tries(HttpRequestException error)
            {
                int tries = 0;
                try { await Persist(() => { tries++; throw error; }, () => 0, () => { }, _ => Task.CompletedTask, default); } catch (HttpRequestException) { }
                return tries;
            }
            Expect(await Tries(new()) == 6, "gives up");
            Expect(await Tries(new(null, null, HttpStatusCode.NotFound)) == 1, "missing file");
            var meter = new Meter(); for (int i = 0; i <= 10; i++) meter.Add(i * 1000000, i * 1000);
            Expect(Math.Abs(meter.Speed - 1000000) < 1, "speed");
        }
        finally { folder.Delete(true); }
    }
}
