using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

// Finds, downloads and installs new versions. Nothing is installed without a click.
partial class MainWindow
{
    const string Releases = "https://api.github.com/repos/Nexkoo/HandsFree/releases/latest", ReleasePage = "https://github.com/Nexkoo/HandsFree/releases/latest";
    static readonly Version Current = Short(typeof(MainWindow).Assembly.GetName().Version!);
    static readonly string UpdateFolder = Path.Combine(Model.Root, "updates");
    // A copy that was not installed, such as a development build, has nothing to replace.
    static readonly bool installed = File.Exists(Path.Combine(AppContext.BaseDirectory, "Uninstall.exe"));
    readonly CancellationTokenSource leaving = new();
    record Update(Version Number, string Url, string Hash)
    {
        public string FileName => Path.Combine(UpdateFolder, $"HandsFree-{Number}-x64-setup.exe");
    }
    Update? update;
    bool searching, ready;
    int updatePercent;
    DateTime searched;
    string updateNote = "";
    TextBlock? updateText;

    static Version Short(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));
    // Null when the published version is not newer. The hash comes from GitHub, so a damaged or replaced file is refused.
    static Update? Newest(string json, Version current)
    {
        using var file = JsonDocument.Parse(json); var release = file.RootElement;
        if (!Version.TryParse(release.GetProperty("tag_name").GetString()!.TrimStart('v'), out var tag)) throw new InvalidDataException("Version");
        var number = Short(tag);
        if (number <= current || release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean()) return null;
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != $"HandsFree-{number}-x64-setup.exe") continue;
            string url = asset.GetProperty("browser_download_url").GetString()!, hash = asset.GetProperty("digest").GetString() ?? "";
            if (url.StartsWith("https://github.com/") && hash.StartsWith("sha256:") && hash.Length == 71) return new(number, url, hash[7..].ToLowerInvariant());
        }
        throw new InvalidDataException("Installer");
    }
    async Task WatchUpdates()
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(15), leaving.Token);
            while (true)
            {
                if (o.Updates && o.Configured && !ready && DateTime.Now - searched > TimeSpan.FromDays(1)) await Search(false);
                await Task.Delay(TimeSpan.FromHours(1), leaving.Token);
            }
        }
        catch (OperationCanceledException) { }
    }
    async Task Search(bool asked)
    {
        if (searching) return;
        searching = true; ready = false; updatePercent = 0; SayUpdate(T("Recherche en cours…", "Checking…"));
        string note;
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("HandsFree");
            update = Newest(await client.GetStringAsync(Releases, leaving.Token), Current);
            if (Directory.Exists(UpdateFolder))
                foreach (string old in Directory.GetFiles(UpdateFolder)) if (update == null || !old.StartsWith(update.FileName)) File.Delete(old);
            if (update != null && installed) { await Fetch(update); ready = true; }
            searched = DateTime.Now;
            note = update == null ? T("HandsFree est à jour.", "HandsFree is up to date.") : ready ? T($"HandsFree {update.Number} est prête à installer.", $"HandsFree {update.Number} is ready to install.") : T($"HandsFree {update.Number} est disponible.", $"HandsFree {update.Number} is available.");
        }
        catch (Exception) when (leaving.IsCancellationRequested) { return; }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound) { searched = DateTime.Now; note = T("Aucune version n’est publiée pour l’instant.", "No version is published yet."); }
        catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException) { note = T("Recherche impossible. Vérifie la connexion.", "Could not check. Check the connection."); }
        catch (Exception e) { note = T("Mise à jour refusée : ", "Update refused: ") + e.Message; }
        finally { searching = false; }
        SayUpdate(note); Refresh();
        // Automatic checks only speak when there is something to do.
        if ((asked || ready) && !IsVisible && !o.HideTray) tray.ShowBalloonTip(3000, "HandsFree", note, System.Windows.Forms.ToolTipIcon.Info);
    }
    async Task Fetch(Update next)
    {
        Directory.CreateDirectory(UpdateFolder);
        if (File.Exists(next.FileName) && await Intact(next)) return;
        var progress = new Progress<(long Done, long Total)>(p =>
        {
            if (!searching) return;
            updatePercent = (int)(100 * p.Done / Math.Max(1, p.Total)); SayUpdate(T($"Téléchargement de HandsFree {next.Number}, {updatePercent} %", $"Downloading HandsFree {next.Number}, {updatePercent}%"));
        });
        string part = next.FileName + ".part"; var cancel = leaving.Token;
        await Task.Run(() => Persist(async () =>
        {
            using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("HandsFree");
            await Model.Transfer(client, next.FileName, null, next.Url, next.Hash, (done, total) => ((IProgress<(long, long)>)progress).Report((done, total)), cancel);
        }, () => File.Exists(part) ? new FileInfo(part).Length : 0, () => { }, n => Task.Delay(TimeSpan.FromSeconds(Math.Min(30, 1 << n)), cancel), cancel));
    }
    static Task<bool> Intact(Update next) => Task.Run(async () =>
    {
        await using var file = File.OpenRead(next.FileName);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(file)) == next.Hash;
    });
    void SayUpdate(string note) { updateNote = note; if (updateText != null) updateText.Text = note; }
    // The installer closes this window, replaces the files and opens HandsFree again.
    async Task Install()
    {
        if (update == null || busy) return;
        if (!ready) { Open(ReleasePage); return; }
        try
        {
            if (!File.Exists(update.FileName) || !await Intact(update)) { File.Delete(update.FileName); await Search(true); return; }
            if (busy) return;
            SayUpdate(T("Installation… HandsFree va se rouvrir.", "Installing… HandsFree will open again."));
            // NSIS wants the folder last, without quotes.
            using var setup = Process.Start(new ProcessStartInfo(update.FileName, $"/S /UPDATE={(IsVisible ? "window" : "tray")} /D={AppContext.BaseDirectory.TrimEnd('\\')}") { WorkingDirectory = UpdateFolder });
            await setup!.WaitForExitAsync(leaving.Token);
            SayUpdate(T("L’installation n’a pas abouti. Réessaie.", "The installation did not finish. Try again."));
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { SayUpdate(e.Message); }
    }
    void UpdateSettings()
    {
        if (Store.Packaged) { Label($"HandsFree {Current}"); Put(Hint(T("Le Microsoft Store installe les nouvelles versions.", "The Microsoft Store installs new versions."))); return; }
        var action = ButtonOf(update == null ? T("Rechercher", "Check now") : ready ? T("Installer", "Install") : T("Voir", "View"), async () => { if (update == null) await Search(true); else if (!searching) await Install(); }, true);
        updateText = Hint(updateNote == "" ? T("Version installée.", "Installed version.") : updateNote);
        System.Windows.Automation.AutomationProperties.SetLiveSetting(updateText, System.Windows.Automation.AutomationLiveSetting.Polite);
        Option($"HandsFree {Current}", null, action).Children.Add(updateText);
        Check(T("Mettre à jour automatiquement", "Update automatically"), o.Updates, b => o.Updates = b,
            T("Cherche une nouvelle version sur GitHub au démarrage, puis chaque jour, et la télécharge. L’installation attend ton accord.", "Looks for a new version on GitHub at startup, then every day, and downloads it. Installing waits for your go-ahead."));
    }
    static void CheckUpdates()
    {
        static void Expect(bool ok, string name) { if (!ok) throw new InvalidOperationException("Update · " + name); }
        string hash = new('A', 64);
        string Page(string tag, string file, string url = "https://github.com/x/setup.exe", string digest = "sha256:", string pre = "false") =>
            $$"""{"tag_name":"{{tag}}","draft":false,"prerelease":{{pre}},"assets":[{"name":"SHA256SUMS.txt","browser_download_url":"https://github.com/x","digest":null},{"name":"{{file}}","browser_download_url":"{{url}}","digest":"{{digest + hash}}"}]}""";
        bool Refused(string json) { try { Newest(json, new(1, 7, 0)); return false; } catch (InvalidDataException) { return true; } }
        const string setup = "HandsFree-1.10.0-x64-setup.exe";
        Expect(Newest(Page("v1.10.0", setup), new(1, 9, 9)) is { } next && next.Number == new Version(1, 10, 0) && next.Hash == hash.ToLowerInvariant(), "newer");
        Expect(Newest(Page("v1.10.0", setup), new(1, 10, 0)) == null && Newest(Page("v1.10.0", setup), new(2, 0, 0)) == null && Newest(Page("v1.10.0", setup, pre: "true"), new(1, 0, 0)) == null, "not newer");
        Expect(Refused(Page("v1.10.0", "other.exe")) && Refused(Page("v1.10.0", setup, "http://github.com/x")) && Refused(Page("v1.10.0", setup, "https://example.com/x")) && Refused(Page("v1.10.0", setup, digest: "md5:")) && Refused(Page("latest", setup)), "unsafe release");
    }
}
