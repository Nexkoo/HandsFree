using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

// Models download one after the other in the background, so dictation stays available.
partial class MainWindow
{
    // The first entry is being downloaded. Each one remembers which model was active when it was requested.
    readonly List<(Model Model, string Active)> queue = new();
    CancellationTokenSource? transfer;
    readonly ProgressBar transferBar = new() { Height = 6, Margin = new(22, 0, 22, 4), Foreground = Accent, BorderThickness = new(0) };
    readonly TextBlock transferText = new() { TextWrapping = TextWrapping.Wrap, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel transferPanel = new() { Visibility = Visibility.Collapsed };
    readonly Button pause;
    Button TransferStrip()
    {
        var button = ButtonOf("", () => transfer?.Cancel(), true);
        var line = new DockPanel { Margin = new(22, 6, 14, 2) };
        DockPanel.SetDock(button, Dock.Right); line.Children.Add(button); line.Children.Add(transferText);
        transferPanel.Children.Add(line); transferPanel.Children.Add(transferBar);
        return button;
    }
    void Download(Model m)
    {
        if (m.Installed || queue.Any(q => q.Model == m)) return;
        long missing = m.Bytes - m.PartialBytes - new DriveInfo(Path.GetPathRoot(Model.Folder)!).AvailableFreeSpace;
        if (missing > 0) { status.Text = T($"Espace disque insuffisant. Libère encore {Model.Amount(missing)}.", $"Not enough disk space. Free another {Model.Amount(missing)}."); return; }
        queue.Add((m, Active.Id));
        if (queue.Count == 1) _ = RunQueue();
        Refresh();
    }
    void Unqueue(Model m)
    {
        if (queue.Count > 0 && queue[0].Model == m) transfer?.Cancel();
        else { queue.RemoveAll(q => q.Model == m); Refresh(); }
    }
    // Pages with typed text are left alone.
    void Refresh()
    {
        if (page == 1 && modelList != null) RenderModels(modelList);
        else if (page is 0 or 2) Draw();
    }
    async Task RunQueue()
    {
        while (queue.Count > 0 && !exiting)
        {
            var (m, before) = queue[0];
            using var session = transfer = new();
            transferPanel.Visibility = Visibility.Visible; transferBar.Value = 0; transferText.Text = m.Name;
            bool done = false;
            try
            {
                var meter = new Meter();
                var progress = new Progress<(long Done, long Total)>(p =>
                {
                    if (session != transfer) return;
                    meter.Add(p.Done, Environment.TickCount64);
                    transferBar.Value = p.Total > 0 ? 100d * p.Done / p.Total : 0;
                    transferText.Text = m.Name + "   ·   " + (p.Done >= p.Total ? T("Vérification du fichier…", "Checking the file…")
                        : $"{Model.Amount(p.Done)} / {Model.Amount(p.Total)}" + (meter.Speed > 0 ? $"   ·   {meter.Speed / 1048576:0.0} MiB/s   ·   {Remaining((p.Total - p.Done) / meter.Speed)}" : ""));
                });
                await Task.Run(() => Persist(() => m.Install(null, progress, session.Token), () => m.PartialBytes,
                    () => Dispatcher.InvokeAsync(() => transferText.Text = m.Name + "   ·   " + T("Connexion perdue. Nouvel essai…", "Connection lost. Trying again…")),
                    n => Task.Delay(TimeSpan.FromSeconds(Math.Min(30, 1 << n)), session.Token), session.Token));
                done = true;
            }
            catch (Exception e)
            {
                if (session.IsCancellationRequested) status.Text = T("Téléchargement en pause   ·   ", "Download paused   ·   ") + m.Name;
                else Error(e is IOException or HttpRequestException ? new IOException(T("Téléchargement interrompu. Vérifie la connexion, puis reprends-le.", "Download interrupted. Check the connection, then resume it.")) : e);
            }
            transfer = null; transferPanel.Visibility = Visibility.Collapsed;
            if (exiting) return;
            queue.RemoveAt(0);
            if (!done) { Refresh(); continue; }
            if (!IsVisible && !o.HideTray) tray.ShowBalloonTip(3000, "HandsFree", m.Name + T(" est prêt.", " is ready."), System.Windows.Forms.ToolTipIcon.Info);
            // A dictation or a test in progress keeps its engine.
            while (busy && !exiting) await Task.Delay(200);
            if (exiting) return;
            // Another choice made in the meantime wins.
            if (Active.Id == before) Choose(m);
            else { Refresh(); status.Text = m.Name + T(" est téléchargé.", " is downloaded."); }
        }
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
