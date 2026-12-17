global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Threading;
global using static Look;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Microsoft.Win32;
using NAudio.Wave;
using System.Runtime.InteropServices;

partial class MainWindow : Window
{
    const int SetupPage = 6;
    const string Startup = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly Options o;
    readonly Hardware hw = Hardware.Read();
    readonly Forms.NotifyIcon tray = new() { Text = "HandsFree" };
    readonly Engine engine = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(35) };
    readonly StackPanel pages = new(), menu = new();
    readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 16, Margin = new(0, 8, 0, 4) };
    readonly Button clearRecovery;
    readonly TextBox recovery = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 120, Margin = new(0, 10, 0, 4), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
    readonly TextBlock bubble = new() { FontSize = 17, VerticalAlignment = VerticalAlignment.Center };
    readonly Window overlay = new() { WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false, Topmost = true, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, Width = 340, Height = 60 };
    nint handle;
    int page, hotkey;
    bool exiting, busy;
    readonly bool isTest;
    string T(string fr, string en) => o.English ? en : fr;
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern nint FindWindow(string? cls, string title);
    [DllImport("user32")] static extern bool PostMessage(nint hwnd, int message, nint w, nint l);
    static readonly string TitleText = Store.Packaged ? "HandsFree Voice · MCMinelab" : WindowTitle;
    // Store screenshots: the window at 1280 x 720, drawn at 150 % for 1920 x 1080, with the blank test settings.
    void Shot(string file)
    {
        Width = 1280; Height = 720; UpdateLayout();
        var root = (FrameworkElement)Content; var area = new Rect(0, 0, 1280, 720);
        root.Measure(area.Size); root.Arrange(area); root.UpdateLayout();
        var frame = new DrawingVisual();
        using (var dc = frame.RenderOpen()) dc.DrawRectangle(Background, null, area);
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(1920, 1080, 144, 144, PixelFormats.Pbgra32); bitmap.Render(frame); bitmap.Render(root);
        using var png = File.Create(file); new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(bitmap) } }.Save(png);
    }
    public static void Reopen() => PostMessage(FindWindow(null, TitleText), 0x8001, 0, 0);
    // Starts with the icon alone. Showing the window to hide it at once left it on screen, black, until the icon was clicked.
    public readonly bool Discreet;
    public MainWindow(bool hidden, bool test, bool insertion)
    {
        isTest = test;
        o = test ? new Options { Shortcut = Environment.GetEnvironmentVariable("HF_SHOTS") == null ? "Ctrl+Shift+F23" : new Options().Shortcut, Speech = Spoken.Auto } : Options.Load();
        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/HandsFree;component/Buttons.xaml", UriKind.Relative) });
        Discreet = !test && (hidden || o.StartHidden && o.Configured);
        UpdateTray(); tray.Visible = !o.HideTray;
        if (!test && !o.Configured) page = SetupPage;
        engine.Device = o.Device;
        Title = TitleText; Width = 1060; Height = Tall; MinWidth = 880; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = Sans; FontSize = 17; UseLayoutRounding = true;
        dark = DarkTheme; Paint(); BuildFrame();
        status.SetResourceReference(StyleProperty, "Status"); System.Windows.Automation.AutomationProperties.SetLiveSetting(status, System.Windows.Automation.AutomationLiveSetting.Polite);
        cancel.SetResourceReference(StyleProperty, "Quiet");
        cancel.Click += (_, _) => Cancel();
        clearRecovery = ButtonOf(T("Effacer le texte récupéré", "Dismiss recovered text"), DismissRecovery, true);
        clearRecovery.Visibility = Visibility.Collapsed;
        foreach (UIElement item in new UIElement[] { recovery, clearRecovery, status, cancel, stepFoot }) footer.Children.Add(item);
        IsVisibleChanged += (_, _) => Attend(); StateChanged += (_, _) => Attend(); PreviewKeyDown += PracticeKey; PreviewKeyUp += PracticeKey;
        practice.TextChanged += (_, _) => ghost.Visibility = practice.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ConfigureOverlay();
        tray.MouseUp += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Restore(); else if (e.Button == Forms.MouseButtons.Right) OpenTrayMenu(); };
        tray.BalloonTipClicked += (_, _) => Restore();
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)!.AddHook(Hook); Desktop.Frame(handle, dark);
            Bind();
        };
        Closing += (_, e) => { if (!exiting) { e.Cancel = true; Hide(); MeasureLater(); } };
        Closed += (_, _) => { Deafen(); fadeTimer.Stop(); timer.Stop(); recording?.Dispose(); Unmute(); work?.Cancel(); transfer?.Cancel(); leaving.Cancel(); engine.Dispose(); tray.Dispose(); overlay.Close(); };
        timer.Tick += Tick;
        if (Discreet) SourceInitialized += (_, _) => Launch(); else Loaded += (_, _) => Launch();
        async void Launch()
        {
            if (test) Hide();
            timer.Start();
            if (test)
            {
                busy = true;
                try
                {
                    await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
                    using (var self = Process.GetCurrentProcess()) Console.WriteLine($"Startup {(DateTime.Now - self.StartTime).TotalMilliseconds:0} ms · {self.WorkingSet64 >> 20} MiB");
                    Capture.Check(); await CheckDownloads(); await CheckQueue(); Desktop.Check(); await LiveBench.Check(); CheckOverlay(); CheckTheme(); Logo.Check(); Hearing.Check(); CheckTrayMenu(); CheckUpdates(); Store.Check(); CheckShortcut(); Corrections.Check(); Measurement.Check(); Spoken.Check();
                    if (new Desktop.Target(1, 2) == new Desktop.Target(1, 3)) throw new Exception("Field guard");
                    if (hotkey == 0 && Environment.GetEnvironmentVariable("HF_SHOTS") == null) throw new Exception("Hotkey unavailable");
                    foreach (var english in new[] { true, false })
                    {
                        o.English = english; Bind();
                        o.FollowSystem = false; o.Dark = english;
                        o.Live = english; o.Submit = english ? 1 : 0; o.Memory = english ? 4 : 1; o.Position = english ? 0 : HiddenOverlay;
                        for (page = 0; page <= SetupPage; page++) { Draw(); UpdateLayout(); if (Environment.GetEnvironmentVariable("HF_SHOTS") is string shots) Shot(Path.Combine(shots, $"{(english ? "en" : "fr")}-{page}.png")); }
                        page = SetupPage; CheckSetup(); page++;
                    }
                    if (Environment.GetEnvironmentVariable("HF_BENCHMARK_TEST") == "1")
                    {
                        busy = false; page = 0; await Benchmark();
                        if (o.Benchmark == null) throw new Exception(status.Text);
                        Console.WriteLine(o.Benchmark + " · " + o.Adapter);
                    }
                    if (Environment.GetEnvironmentVariable("HF_COMPARE_TEST") == "1")
                    {
                        busy = false; page = 5; await Compare();
                        foreach (var entry in scores) Console.WriteLine($"{entry.Name} {entry.Backend} {entry.Ms} ms WER {entry.Error:P1}");
                        foreach (var error in failures) Console.WriteLine(error);
                        if (scores.Count < 1 || scores.Any(m => m.Error == null) || !scores.Any(m => m.Backend == "CPU" && m.Error < 0.4)) throw new Exception("Comparison");
                    }
                    if (insertion) await CheckInsertion();
                    Console.WriteLine("WPF / hotkey / FR / EN OK");
                    Exit();
                }
                catch (Exception e) { Console.Error.WriteLine(e); exiting = true; Application.Current.Shutdown(1); }
            }
            else
            {
                if (!Store.Packaged) _ = WatchUpdates();
                if (page == SetupPage) return;
                if (o.Benchmark != null && !o.Benchmark.Contains("MiB RAM")) o.Benchmark = null;
                if (o.Configured && o.Benchmark == null && !Discreet && !o.SkippedTest) await Benchmark();
                else Prepare();
            }
        }
        Draw();
    }
    async Task CheckInsertion()
    {
        var field = new TextBox();
        var probe = new Window { Title = "HandsFree · Test", Width = 350, Height = 100, Content = field };
        probe.Show(); probe.Activate(); field.Focus();
        try
        {
            await Task.Delay(750);
            var hwnd = new WindowInteropHelper(probe).Handle;
            for (int i = 0; i < 200 && Desktop.GetForegroundWindow() != hwnd; i++) await Task.Delay(100);
            field.Focus();
            await Task.Delay(150);
            const string sample = "Écrire en français · English";
            var dest = Desktop.Current();
            if (dest.Window != hwnd) throw new InvalidOperationException("Focus");
            string many = string.Concat(Enumerable.Repeat(sample + " 😀 ", 60));
            foreach (var (text, mode, limit) in new[] { (sample, Insertion.Type, 400), (sample, Insertion.Fast, 400), (many, Insertion.Fast, 400), (many, Insertion.Fast, 1500), (many, Insertion.Paste, 400) })
            {
                field.Clear(); var clock = Stopwatch.StartNew(); long done = 0;
                void Watch(object? sender, TextChangedEventArgs e) { if (field.Text == text) done = clock.ElapsedMilliseconds; }
                field.TextChanged += Watch;
                await Desktop.Insert(dest, text, mode, limit, default);
                await Task.Delay(300);
                field.TextChanged -= Watch;
                Console.WriteLine($"Insertion {mode} {text.Length} chars {done} ms, limit {limit} ms");
                if (field.Text != text) throw new InvalidOperationException("Unicode " + mode);
                if (mode == Insertion.Fast && done > limit) throw new InvalidOperationException("Insertion too slow");
            }
            Console.WriteLine("Unicode OK");
        }
        finally { probe.Close(); }
    }
    void Open(string path)
    {
        try { using var _ = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception e) { Error(e); }
    }
    void DismissRecovery() { recovery.Clear(); recovery.Visibility = clearRecovery.Visibility = Visibility.Collapsed; }
    void Restore() { Show(); WindowState = WindowState.Normal; Activate(); }
    void Exit() { exiting = true; Close(); }
    void Save()
    {
        if (isTest) return;
        try { Options.Write(Options.Config, o); } catch (Exception e) { Error(e); }
    }
    void Error(Exception e) { status.Text = "⚠  " + e.Message; }
    void Bind()
    {
        hotkey = Desktop.Bind(handle, o.Shortcut);
        status.Text = hotkey != 0 ? "" : Store.GitHubCopy ? T("La version GitHub de HandsFree utilise sans doute ce raccourci. Désinstalle-la dans Réglages → Application.", "The GitHub version of HandsFree probably uses this shortcut. Uninstall it in Settings → Application.")
            : T("Raccourci indisponible. Modifie-le dans Réglages.", "Shortcut unavailable. Change it in Settings.");
    }
    void StartupCheck() => Check(T("Démarrer avec Windows", "Start with Windows"), Store.Packaged ? Store.Starts : Registry.GetValue(@"HKEY_CURRENT_USER\" + Startup, "HandsFree", null) != null, StartWithWindows);
    void StartWithWindows(bool on)
    {
        if (Store.Packaged)
        {
            if (!Store.Start(on)) status.Text = T("Windows a désactivé le démarrage de HandsFree. Réactive-le dans Paramètres → Applications → Démarrage.", "Windows turned off starting HandsFree. Turn it back on in Settings → Apps → Startup.");
            return;
        }
        using var key = Registry.CurrentUser.CreateSubKey(Startup);
        if (on) key.SetValue("HandsFree", $"\"{Environment.ProcessPath}\" --tray"); else key.DeleteValue("HandsFree", false);
    }
    static string? ShortcutOf(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys modifiers)
    {
        // A global shortcut on a plain key such as Space or Tab would block normal typing everywhere.
        if ((modifiers & ~System.Windows.Input.ModifierKeys.Shift) == 0 && (key < System.Windows.Input.Key.F1 || key > System.Windows.Input.Key.F24)) return null;
        if (key is >= System.Windows.Input.Key.LeftShift and <= System.Windows.Input.Key.RightAlt or System.Windows.Input.Key.LWin or System.Windows.Input.Key.RWin) return null;
        try { return new System.Windows.Input.KeyGestureConverter().ConvertToInvariantString(new System.Windows.Input.KeyGesture(key, modifiers)); }
        catch (Exception e) when (e is NotSupportedException or System.ComponentModel.InvalidEnumArgumentException) { return null; }
    }
    void CheckShortcut()
    {
        bool handled = false; var last = pressed; holding = true; Hook(handle, 0x312, 1, 0, ref handled); holding = false;
        if (!handled || pressed != last) throw new Exception("Shortcut repeated while held");
        var both = System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt;
        if (ShortcutOf(System.Windows.Input.Key.Space, both) != "Ctrl+Alt+Space" || ShortcutOf(System.Windows.Input.Key.A, 0) != null || ShortcutOf(System.Windows.Input.Key.LeftCtrl, both) != null || ShortcutOf(System.Windows.Input.Key.Tab, 0) != null || ShortcutOf(System.Windows.Input.Key.Space, System.Windows.Input.ModifierKeys.Shift) != null || ShortcutOf(System.Windows.Input.Key.F9, 0) != "F9")
            throw new Exception("Shortcut capture");
        static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);
        if (!StopsOnRelease(0, Ms(50)) || StopsOnRelease(1, Ms(5000)) || StopsOnRelease(2, Ms(200)) || !StopsOnRelease(2, Ms(900))
            || HoldsForNothing(1, Ms(300), true) || !HoldsForNothing(1, Ms(900), true) || HoldsForNothing(1, Ms(900), false) || HoldsForNothing(0, Ms(900), true) || HoldsForNothing(2, Ms(900), true)) throw new Exception("Shortcut mode");
    }
    Model Active => o.Model;
    bool DarkTheme => o.FollowSystem ? Registry.GetValue(Personalize, "AppsUseLightTheme", 1) is 0 : o.Dark;
    const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    bool? trayLight;
    void UpdateTray()
    {
        bool light = Registry.GetValue(Personalize, "SystemUsesLightTheme", 1) is not 0;
        if (light == trayLight) return;
        trayLight = light; var old = tray.Icon; tray.Icon = Logo.Tray(light); old?.Dispose();
    }
    Button? current;
    void Draw()
    {
        if (dark != DarkTheme) { dark = !dark; Paint(); }
        DrawTransfer();
        clearRecovery.Content = T("Effacer le texte récupéré", "Dismiss recovered text");
        System.Windows.Automation.AutomationProperties.SetName(recovery, T("Texte récupéré", "Recovered text"));
        System.Windows.Automation.AutomationProperties.SetName(shrink, T("Réduire", "Minimize")); System.Windows.Automation.AutomationProperties.SetName(shut, T("Fermer", "Close")); Fit();
        bool setup = page == SetupPage;
        menu.Children.Clear(); pages.Children.Clear(); menu.Margin = new(14, 14, 14, 0); into = pages; current = null;
        side.Visibility = setup ? Visibility.Collapsed : Visibility.Visible; alone.Visibility = stepFoot.Visibility = setup ? Visibility.Visible : Visibility.Collapsed;
        hero = null; Attend();
        promiseText.Text = T("Tout reste sur ce PC", "Stays on this PC"); promiseLaw.Text = T("RGPD", "GDPR"); promiseText.Foreground = promiseLaw.Foreground = Dim;
        promise.ToolTip = T("Ta voix et tes textes ne quittent pas ce PC. Aucun compte, aucune télémétrie.", "Your voice and texts never leave this PC. No account, no telemetry.");
        // Page numbers are also used elsewhere, so the menu only changes their order.
        foreach (var (n, name, icon) in new[] {
            (0, T("Accueil", "Home"), MicIcon),
            (1, T("Modèles", "Models"), ModelIcon),
            (4, T("Dictionnaire", "Dictionary"), "M4 16V4.500A2 2 0 0 1 6 2.500h10v15H6a1.750 1.750 0 0 1 0 -3.500h10"),
            (3, T("Historique", "History"), "M10 2.500a7.500 7.500 0 1 0 .01 0ZM10 5.500V10l3 2"),
            (2, T("Réglages", "Settings"), SettingsIcon) })
        {
            if (setup) break;
            // The comparison is opened from the models.
            bool on = page == n || (n == 1 && page == 5);
            var item = Styled(new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { IconOf(icon), new TextBlock { Text = name, Margin = new(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } } } }, on ? "NavOn" : "Nav", () => Navigate(n));
            System.Windows.Automation.AutomationProperties.SetName(item, name);
            if (on) { current = item; System.Windows.Automation.AutomationProperties.SetItemStatus(item, T("page affichée", "current page")); }
            menu.Children.Add(item);
        }
        if (page == SetupPage) { Setup(); return; }
        if (page == 0) Dashboard();
        else if (page == 1) ModelsPage();
        else if (page == 2) SettingsPage();
        else if (page == 4) DictionaryPage();
        else if (page == 5) ComparisonPage();
        else HistoryPage();
    }
    void SettingsPage()
    {
        Heading(T("Réglages", "Settings"));
        Group(T("Dictée", "Dictation"), () =>
        {
            LanguageSelectors();
            Select(T("Comportement du raccourci", "Shortcut behavior"), [T("Maintenir", "Hold"), T("Basculer", "Toggle"), T("Auto, court ou long", "Auto, tap or hold")], o.Mode, i => o.Mode = i);
            var shortcut = new TextBox { Text = o.Shortcut, IsReadOnly = true, Width = 170 };
            System.Windows.Automation.AutomationProperties.SetName(shortcut, T("Raccourci, appuie sur les touches", "Shortcut, press the keys"));
            shortcut.PreviewKeyDown += (_, e) =>
            {
                if (ShortcutOf(e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key, System.Windows.Input.Keyboard.Modifiers) is not string keys) return;
                shortcut.Text = keys; e.Handled = true;
            };
            var set = ButtonOf(T("Valider", "Set"), () =>
            {
                int vk = Desktop.Bind(handle, shortcut.Text);
                if (vk == 0) { Bind(); status.Text = T("Combinaison indisponible", "Shortcut unavailable"); return; }
                o.Shortcut = shortcut.Text; Bind(); Save(); status.Text = T("Raccourci enregistré : ", "Shortcut saved: ") + o.Shortcut;
            }, true);
            set.Margin = new(8, 0, 0, 0);
            Option(T("Raccourci", "Shortcut"), T("Clique dans le champ, appuie sur les touches, puis valide. Échap annule toujours une dictée en cours.", "Click the field, press the keys, then confirm. Esc always cancels a running dictation."),
                new StackPanel { Orientation = Orientation.Horizontal, Children = { shortcut, set } });
            MicSelector();
        });
        Group("Transcription", () =>
        {
            if (Active.CpuOnly) Label(T("Ce modèle utilise le processeur.", "This model runs on the processor."));
            else Select(T("Calcul", "Compute"), ["Auto", T("Processeur", "Processor"), T("Carte graphique", "Graphics card")], o.Backend, i => { o.Backend = i; gpuDown = false; Prepare(); });
            int[] unload = [0, 1, 3, 4, 2];
            Select(T("Décharger le modèle", "Unload the model"), [T("Après chaque dictée", "After each dictation"), T("Après 5 minutes", "After 5 minutes"), T("Après 15 minutes", "After 15 minutes"), T("Après 1 heure", "After 1 hour"), T("Jamais", "Never")],
                Array.IndexOf(unload, o.Memory), i => { o.Memory = unload[i]; Prepare(); });
            Check(T("Transcrire pendant que je parle", "Transcribe while I speak"), o.Live, b => { o.Live = b; Dispatcher.InvokeAsync(Draw); },
                T("Réduit l’attente après les dictées de plus de 8 secondes environ. Sollicite davantage le processeur ou la carte graphique.",
                "Shortens the wait after dictations longer than about 8 seconds. Uses more CPU or GPU power."));
        });
        Group(T("Sortie", "Output"), () =>
        {
            Select(T("Écriture du texte", "Text entry"), ["Progressive", T("Collage direct", "Instant paste"), T("Frappe seule", "Typing only")], o.Paste ? 1 : o.TypeOnly ? 2 : 0, i => { o.Paste = i == 1; o.TypeOnly = i == 2; Dispatcher.InvokeAsync(Draw); },
                T("Les deux premiers choix utilisent brièvement le presse-papiers (Ctrl+V), seulement pour les textes longs en mode progressif. Choisis « Frappe seule » pour l’éviter, ou si l’application n’accepte pas Ctrl+V.",
                "The first two briefly use the clipboard (Ctrl+V), only for long text in progressive mode. Choose Typing only to avoid it, or if the app does not accept Ctrl+V."));
            string duration = T("Durée d’écriture maximale", "Maximum writing time");
            if (!o.Paste && !o.TypeOnly)
                Option(duration, T("Le texte entier apparaît dans ce délai. Plus court, il s’affiche d’un coup ; plus long, il défile.", "The whole text appears within this time. Shorter feels instant, longer lets you see it being written."),
                    Slide(duration, o.Duration, Options.Shortest, Options.Longest, 100, ms => (ms / 1000).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo(o.English ? "en" : "fr")) + " s", ms => o.Duration = (int)ms));
            Select(T("Envoi automatique", "Send automatically"), [T("Désactivé", "Off"), T("Entrée", "Enter"), T("Ctrl + Entrée", "Ctrl + Enter")], o.Submit, i => { o.Submit = i; Dispatcher.InvokeAsync(Draw); },
                o.Submit == 0 ? null : T("Le message part dès que le texte est écrit, sans relecture.", "The message is sent as soon as the text is written, without review."));
            Check(T("Ajouter une espace à la fin", "Add a trailing space"), o.TrailingSpace, b => o.TrailingSpace = b);
            Check(T("Garder le texte dans le presse-papiers", "Keep the text in the clipboard"), o.CopyResult, b => o.CopyResult = b);
        });
        Group(T("Capsule et apparence", "Overlay and appearance"), () =>
        {
            Select(T("Capsule", "Overlay"), [T("En bas", "Bottom"), T("En haut", "Top"), T("Au centre", "Center"), T("Masquée", "Hidden")], o.Position, i => { o.Position = i; Dispatcher.InvokeAsync(Draw); });
            if (o.Live && o.Position != HiddenOverlay)
                Check(T("Afficher le texte dans la capsule", "Show the text in the overlay"), o.Preview, b => o.Preview = b,
                    T("La capsule est alors masquée dans les captures et les partages d’écran. Le champ reçoit toujours le texte une seule fois, à la fin.",
                    "The overlay is then hidden from screenshots and screen sharing. The field still receives the text once, at the end."));
            Select(T("Thème", "Theme"), [T("Système", "System"), T("Clair", "Light"), T("Sombre", "Dark")], o.FollowSystem ? 0 : o.Dark ? 2 : 1, i =>
            {
                o.FollowSystem = i == 0; o.Dark = i == 2; Dispatcher.InvokeAsync(Draw);
            });
            Check(T("Sons de début et de fin", "Start and stop sounds"), o.Sounds, b => o.Sounds = b);
            Check(T("Couper le son du PC pendant l’enregistrement", "Mute the PC while recording"), o.MuteOutput, b => o.MuteOutput = b);
        });
        Group("Application", () =>
        {
            UpdateSettings();
            if (Store.GitHubCopy) Option(T("La version GitHub est aussi installée", "The GitHub version is also installed"), T("Les deux versions se disputent le raccourci. Désinstalle « HandsFree » de Nexko dans les paramètres Windows.", "Both versions compete for the shortcut. Uninstall “HandsFree” by Nexko in Windows Settings."),
                ButtonOf(T("Ouvrir", "Open"), () => Open("ms-settings:appsfeatures"), true));
            StartupCheck();
            Check(T("Démarrer masqué", "Start hidden"), o.StartHidden, b => o.StartHidden = b);
            Check(T("Afficher l’icône près de l’horloge", "Show the icon near the clock"), !o.HideTray, b => { o.HideTray = !b; tray.Visible = b; },
                T("Fermer la fenêtre laisse HandsFree actif. Au démarrage de Windows, il reste toujours masqué. Pour rouvrir cette fenêtre, relance HandsFree depuis le menu Démarrer.",
                "Closing the window keeps HandsFree running. It always stays hidden when Windows starts. To reopen this window, launch HandsFree again from the Start menu."));
            Option(T("Arrêter HandsFree", "Stop HandsFree"), null, ButtonOf(T("Quitter", "Quit"), Exit, true));
        });
        Group(T("À propos", "About"), () =>
        {
            Label((Store.Packaged ? $"HandsFree Voice {Current}, MCMinelab, " : $"HandsFree {Current}, Nexko, ") + T("licence MIT", "MIT license"));
            Row(LinkOf(T("Code source sur GitHub", "Source code on GitHub"), () => Open("https://github.com/Nexkoo/HandsFree")),
                LinkOf(T("Ouvrir le dossier des données", "Open the data folder"), () => Open(Model.Root)));
            Put(Hint(T("Merci à Handy (CJ Pais) pour le catalogue de modèles et transcribe.cpp, à whisper.cpp et ggml (Georgi Gerganov), Whisper.net, Silero VAD, Sherpa-ONNX, NAudio, aux polices Literata et Source Sans, et aux auteurs des modèles. HandsFree n’écrit aucun journal.",
                "Thanks to Handy (CJ Pais) for the model catalog and transcribe.cpp, whisper.cpp and ggml (Georgi Gerganov), Whisper.net, Silero VAD, Sherpa-ONNX, NAudio, the Literata and Source Sans typefaces, and the model authors. HandsFree writes no log files.")));
        });
    }
    void HistoryPage()
    {
        Heading(T("Historique", "History"));
        string[] items = [];
        try { if (!isTest) items = History(); } catch (Exception e) { Error(e); }
        Group(T("Conservation", "Storage"), () =>
        {
            Check(T("Conserver les 100 dernières dictées", "Keep the last 100 dictations"), o.History, b => { o.History = b; Dispatcher.InvokeAsync(Draw); }, T("En texte clair, sur ce PC uniquement.", "As plain text, on this PC only."));
            if (items.Length > 0) Option(T("Effacer les dictées conservées", "Clear the stored dictations"), null, ButtonOf(T("Tout effacer", "Clear all"), () =>
            {
                if (MessageBox.Show(T("Tout effacer ?", "Clear all?"), "HandsFree", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    try { File.Delete(Options.Journal); Draw(); } catch (Exception e) { Error(e); }
            }, true));
        });
        if (items.Length == 0) Put(Ruled(LabelOf(o.History ? T("Tes prochaines dictées apparaîtront ici.", "Your next dictations will appear here.")
            : T("Rien n’est enregistré. Active la conservation pour retrouver tes prochaines dictées ici.", "Nothing is stored. Turn storage on to find your next dictations here."), 17, Dim), new(0, 16, 0, 0)));
        foreach (string item in items)
        {
            var text = new TextBox { Text = item, TextWrapping = TextWrapping.Wrap, IsReadOnly = true, Background = Brushes.Transparent, Padding = new(0, 4, 0, 4) };
            System.Windows.Automation.AutomationProperties.SetName(text, T("Dictée conservée", "Stored dictation"));
            Put(Ruled(text, new(0, 2, 0, 2)));
        }
    }
    static string[] History() => File.Exists(Options.Journal) ? JsonSerializer.Deserialize<string[]>(File.ReadAllText(Options.Journal)) ?? [] : [];
    void Choose(Model m)
    {
        engine.Dispose(); gpuDown = false; o.ModelId = m.Id; o.Benchmark = null; Save(); Refresh(); status.Text = Active.ToString();
        Prepare(); if (!IsVisible) MeasureLater();
    }
    // The speed test blocks the window for a while, so it waits until the window is closed to the notification area.
    void MeasureLater()
    {
        if (o.Configured && o.Benchmark == null && !busy && !isTest && Active != Model.All[0]) _ = Benchmark();
    }
}
