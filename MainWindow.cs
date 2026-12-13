global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Threading;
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
    readonly Forms.NotifyIcon tray = new() { Icon = System.Drawing.SystemIcons.Application, Text = "HandsFree", Visible = true };
    readonly Engine engine = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(35) };
    readonly StackPanel pages = new(), menu = new();
    readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 14, Margin = new(22, 12, 22, 12) };
    readonly Button clearRecovery;
    readonly TextBox recovery = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 100, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
    readonly TextBlock bubble = new() { Foreground = Brushes.White, FontSize = 16, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    readonly Window overlay = new() { WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false, Topmost = true, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, Width = 340, Height = 54 };
    nint handle;
    int page, hotkey;
    bool exiting, busy;
    readonly bool isTest;
    string T(string fr, string en) => o.English ? en : fr;
    static SolidColorBrush ColorOf(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    static readonly Brush Ink = ColorOf("#172438"), Accent = ColorOf("#306754"), Mint = ColorOf("#B6EBCF");
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern nint FindWindow(string? cls, string title);
    [DllImport("user32")] static extern bool PostMessage(nint hwnd, int message, nint w, nint l);
    public static void Reopen() => PostMessage(FindWindow(null, "HandsFree · Nexko"), 0x8001, 0, 0);
    public MainWindow(bool hidden, bool test, bool insertion)
    {
        isTest = test;
        o = test ? new Options { Shortcut = "Ctrl+Shift+F23", Speech = Spoken.Auto } : Options.Load();
        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/HandsFree;component/Buttons.xaml", UriKind.Relative) });
        hidden |= o.StartHidden && o.Configured;
        tray.Visible = !o.HideTray;
        if (!test && !o.Configured && !hidden) page = SetupPage;
        engine.Device = o.Device;
        Title = "HandsFree · Nexko"; Width = 930; Height = 745; MinWidth = 720; MinHeight = 530;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new("Segoe UI"); FontSize = 15;
        Background = ColorOf("#F4F7F5"); Foreground = Ink;
        var root = new DockPanel();
        Content = root;
        var side = new Border { Width = 205, Background = Ink, Padding = new(16, 26, 16, 12), Child = menu };
        var nav = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Background = Ink };
        DockPanel.SetDock(nav, Dock.Left); root.Children.Add(nav);
        cancel.Click += (_, _) => Cancel();
        pause = TransferStrip();
        clearRecovery = ButtonOf(T("Effacer le texte récupéré", "Dismiss recovered text"), DismissRecovery);
        clearRecovery.Visibility = Visibility.Collapsed;
        foreach (UIElement item in new UIElement[] { transferPanel, recovery, clearRecovery, status, cancel }) footer.Children.Add(item);
        DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        pages.Margin = new(30, 22, 30, 30);
        scroll.Content = pages; root.Children.Add(scroll);
        ConfigureOverlay();
        tray.DoubleClick += (_, _) => Restore();
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)!.AddHook(Hook);
            Bind();
        };
        Closing += (_, e) => { if (!exiting) { e.Cancel = true; Hide(); } };
        Closed += (_, _) => { fadeTimer.Stop(); timer.Stop(); recording?.Dispose(); Unmute(); work?.Cancel(); transfer?.Cancel(); engine.Dispose(); tray.Dispose(); overlay.Close(); };
        timer.Tick += Tick;
        Loaded += async (_, _) =>
        {
            if (hidden) Hide();
            timer.Start();
            if (test)
            {
                busy = true;
                try
                {
                    await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
                    using (var self = Process.GetCurrentProcess()) Console.WriteLine($"Startup {(DateTime.Now - self.StartTime).TotalMilliseconds:0} ms · {self.WorkingSet64 >> 20} MiB");
                    Capture.Check(); await CheckDownloads(); await LiveBench.Check(); CheckOverlay(); CheckShortcut(); Corrections.Check(); Measurement.Check(); Spoken.Check();
                    if (new Desktop.Target(1, 2) == new Desktop.Target(1, 3)) throw new Exception("Field guard");
                    if (hotkey == 0) throw new Exception("Hotkey unavailable");
                    foreach (var english in new[] { true, false })
                    {
                        o.English = english; Bind();
                        o.FollowSystem = false; o.Dark = english;
                        o.Live = english; o.Submit = english ? 1 : 0; o.Memory = english ? 4 : 1; o.Position = english ? 0 : HiddenOverlay;
                        for (page = 0; page <= SetupPage; page++) { Draw(); UpdateLayout(); }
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
            else if (page != SetupPage)
            {
                if (o.Benchmark != null && !o.Benchmark.Contains("MiB RAM")) o.Benchmark = null;
                if (o.Configured && o.Benchmark == null && !hidden && !o.SkippedTest) await Benchmark();
                else Prepare();
            }
        };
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
            foreach (var (text, mode) in new[] { (sample, Insertion.Type), (sample, Insertion.Fast), (many, Insertion.Fast), (many, Insertion.Paste) })
            {
                field.Clear(); var clock = Stopwatch.StartNew(); long done = 0;
                void Watch(object? sender, TextChangedEventArgs e) { if (field.Text == text) done = clock.ElapsedMilliseconds; }
                field.TextChanged += Watch;
                await Desktop.Insert(dest, text, mode, default);
                await Task.Delay(300);
                field.TextChanged -= Watch;
                Console.WriteLine($"Insertion {mode} {text.Length} chars {done} ms");
                if (field.Text != text) throw new InvalidOperationException("Unicode " + mode);
                if (mode == Insertion.Fast && done > 400) throw new InvalidOperationException("Insertion too slow");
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
        status.Text = hotkey == 0 ? T("Raccourci indisponible. Modifie-le dans Réglages.", "Shortcut unavailable. Change it in Settings.") : T("Prêt   ·   ", "Ready   ·   ") + o.Shortcut;
    }
    static Button ButtonOf(string text, Action action, bool dark = false)
    {
        var b = new Button
        {
            Content = text,
            Padding = new(14, 9, 14, 9),
            Margin = new(0, 4, 8, 4),
            BorderThickness = new(0),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = dark ? Ink : Accent,
            Foreground = Brushes.White,
            Cursor = System.Windows.Input.Cursors.Hand
        };
        b.Click += (_, _) => action(); return b;
    }
    TextBlock LabelOf(string text, double size = 15, Brush? color = null) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = color ?? (dark ? Brushes.White : Ink),
        TextWrapping = TextWrapping.Wrap,
        FontWeight = size >= 19 ? FontWeights.SemiBold : FontWeights.Normal,
        Margin = new(0, 6, 0, 9)
    };
    void Label(string s, double size = 15) => pages.Children.Add(LabelOf(s, size));
    void Row(params UIElement[] items)
    {
        var row = new WrapPanel();
        foreach (var item in items) row.Children.Add(item);
        pages.Children.Add(row);
    }
    void Select(string name, string[] items, int index, Action<int> change)
    {
        var box = new ComboBox { Background = CardColor, Foreground = dark ? Brushes.White : Ink, ItemsSource = items, SelectedIndex = Math.Clamp(index, 0, items.Length - 1), Width = 250, Padding = new(8), Margin = new(0, 4, 0, 4) };
        System.Windows.Automation.AutomationProperties.SetName(box, name);
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) { change(box.SelectedIndex); Save(); } };
        var label = LabelOf(name); label.Width = 175;
        Row(label, box);
    }
    void Check(string name, bool value, Action<bool> change)
    {
        var box = new CheckBox { Content = name, IsChecked = value, Foreground = dark ? Brushes.White : Ink, Margin = new(0, 9, 0, 9) };
        box.Click += (_, _) => { try { change(box.IsChecked == true); Save(); } catch (Exception e) { box.IsChecked = value; Error(e); } };
        pages.Children.Add(box);
    }
    void StartupCheck() => Check(T("Démarrer avec Windows", "Start with Windows"), Registry.GetValue(@"HKEY_CURRENT_USER\" + Startup, "HandsFree", null) != null, b =>
    {
        using var key = Registry.CurrentUser.CreateSubKey(Startup);
        if (b) key.SetValue("HandsFree", $"\"{Environment.ProcessPath}\" --tray"); else key.DeleteValue("HandsFree", false);
    });
    static string? ShortcutOf(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys modifiers)
    {
        // A global shortcut on a plain key such as Space or Tab would block normal typing everywhere.
        if ((modifiers & ~System.Windows.Input.ModifierKeys.Shift) == 0 && (key < System.Windows.Input.Key.F1 || key > System.Windows.Input.Key.F24)) return null;
        if (key is >= System.Windows.Input.Key.LeftShift and <= System.Windows.Input.Key.RightAlt or System.Windows.Input.Key.LWin or System.Windows.Input.Key.RWin) return null;
        try { return new System.Windows.Input.KeyGestureConverter().ConvertToInvariantString(new System.Windows.Input.KeyGesture(key, modifiers)); }
        catch (Exception e) when (e is NotSupportedException or System.ComponentModel.InvalidEnumArgumentException) { return null; }
    }
    static void CheckShortcut()
    {
        var both = System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt;
        if (ShortcutOf(System.Windows.Input.Key.Space, both) != "Ctrl+Alt+Space" || ShortcutOf(System.Windows.Input.Key.A, 0) != null || ShortcutOf(System.Windows.Input.Key.LeftCtrl, both) != null || ShortcutOf(System.Windows.Input.Key.Tab, 0) != null || ShortcutOf(System.Windows.Input.Key.Space, System.Windows.Input.ModifierKeys.Shift) != null || ShortcutOf(System.Windows.Input.Key.F9, 0) != "F9")
            throw new Exception("Shortcut capture");
        static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);
        if (!StopsOnRelease(0, Ms(50)) || StopsOnRelease(1, Ms(5000)) || StopsOnRelease(2, Ms(200)) || !StopsOnRelease(2, Ms(900))) throw new Exception("Shortcut mode");
    }
    Model Active => o.Model;
    void Draw()
    {
        dark = o.FollowSystem ? Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0 : o.Dark;

        footer.Background = CardColor; status.Foreground = dark ? Mint : Accent;
        transferText.Foreground = dark ? Brushes.White : Ink; pause.Content = "Pause"; System.Windows.Automation.AutomationProperties.SetName(transferBar, T("Progression du téléchargement", "Download progress"));
        clearRecovery.Content = T("Effacer le texte récupéré", "Dismiss recovered text");
        ((DockPanel)Content).Background = Background = dark ? ColorOf("#101922") : ColorOf("#F4F7F5");
        menu.Children.Clear(); pages.Children.Clear();
        menu.Children.Add(LabelOf("◉  HandsFree", 22, Mint));
        menu.Children.Add(LabelOf($"NEXKO    /    {typeof(MainWindow).Assembly.GetName().Version!.ToString(3)}\n", 12, Brushes.LightGray));
        string[] names = [T("Dictée", "Dictation"), T("Modèles", "Models"), T("Réglages", "Settings"), T("Historique", "History"), T("Dictionnaire", "Dictionary"), T("Comparer", "Compare")];
        for (int i = 0; page != SetupPage && i < names.Length; i++)
        {
            int n = i;
            var item = ButtonOf(names[n], () => Navigate(n), n != page);
            string[] glyphs = ["\uE720", "\uE7B8", "\uE713", "\uE81C", "\uE82D", "\uE9D2"];
            item.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children ={
                new TextBlock{Text=glyphs[n],FontFamily=new("Segoe Fluent Icons"),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,12,0)},
                new TextBlock{Text=names[n]}}
            };
            System.Windows.Automation.AutomationProperties.SetName(item, names[n]);
            menu.Children.Add(item);
        }
        menu.Children.Add(LabelOf("\n" + T("100 % local", "On device"), 14, Mint));
        menu.Children.Add(ButtonOf(T("Quitter", "Quit"), Exit, true));
        tray.ContextMenuStrip?.Dispose();
        tray.ContextMenuStrip = new();
        tray.ContextMenuStrip.Items.Add(T("Ouvrir", "Open"), null, (_, _) => Restore());
        tray.ContextMenuStrip.Items.Add(T("Quitter", "Quit"), null, (_, _) => Exit());
        if (page == SetupPage) { Setup(); return; }
        Label(names[page], 30);
        if (page == 0) Dashboard();
        else if (page == 1) ModelsPage();
        else if (page == 2)
        {
            void Hint(string fr, string en) => pages.Children.Add(LabelOf(T(fr, en), 14, Muted));
            Label(T("Dictée", "Dictation"), 19);
            LanguageSelectors();
            Select(T("Comportement du raccourci", "Shortcut behavior"), [T("Maintenir", "Hold"), T("Basculer", "Toggle"), T("Auto · court ou long", "Auto · tap or hold")], o.Mode, i => o.Mode = i);
            MicSelector();
            var shortcut = new TextBox { Text = o.Shortcut, IsReadOnly = true, Background = CardColor, Foreground = dark ? Brushes.White : Ink, Width = 175, Padding = new(7) };
            System.Windows.Automation.AutomationProperties.SetName(shortcut, T("Raccourci, appuie sur les touches", "Shortcut, press the keys"));
            shortcut.PreviewKeyDown += (_, e) =>
            {
                if (ShortcutOf(e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key, System.Windows.Input.Keyboard.Modifiers) is not string keys) return;
                shortcut.Text = keys; e.Handled = true;
            };
            Row(shortcut, ButtonOf(T("Définir le raccourci", "Set shortcut"), () =>
            {
                int vk = Desktop.Bind(handle, shortcut.Text);
                if (vk == 0) { Bind(); status.Text = T("Combinaison indisponible", "Shortcut unavailable"); return; }
                o.Shortcut = shortcut.Text; Bind(); Save();
            }));
            Hint("Clique dans le champ, appuie sur les touches, puis valide. Échap annule toujours une dictée en cours.", "Click the field, press the keys, then confirm. Esc always cancels a running dictation.");

            Label(T("Transcription", "Transcription"), 19);
            if (Active.CpuOnly) Label(T("Ce modèle utilise le CPU.", "This model runs on CPU."));
            else Select(T("Calcul", "Compute"), ["Auto", "CPU", "GPU · Vulkan"], o.Backend, i => { o.Backend = i; gpuDown = false; Prepare(); });
            int[] unload = [0, 1, 3, 4, 2];
            Select(T("Décharger le modèle", "Unload the model"), [T("Après chaque dictée", "After each dictation"), T("Après 5 minutes", "After 5 minutes"), T("Après 15 minutes", "After 15 minutes"), T("Après 1 heure", "After 1 hour"), T("Jamais", "Never")],
                Array.IndexOf(unload, o.Memory), i => { o.Memory = unload[i]; Prepare(); });
            Check(T("Transcrire pendant que je parle", "Transcribe while I speak"), o.Live, b => { o.Live = b; Dispatcher.InvokeAsync(Draw); });
            Hint("Réduit l’attente après les dictées de plus de 8 secondes environ. Sollicite davantage le processeur ou la carte graphique.",
                "Shortens the wait after dictations longer than about 8 seconds. Uses more CPU or GPU power.");
            Check(T("Retirer les hésitations   ·   euh, hum, um…", "Remove fillers   ·   uh, um, hmm…"), o.Corrections.Fillers, b => o.Corrections.Fillers = b);
            Row(ButtonOf(T("Mes mots personnalisés", "My custom words") + $"   ·   {o.Corrections.Words.Count + o.Corrections.Terms.Count}", () => Navigate(4), true));

            Label(T("Sortie", "Output"), 19);
            Select(T("Écriture du texte", "Text entry"), [T("Progressive · 0,4 s max", "Progressive · 0.4 s max"), T("Collage direct", "Instant paste"), T("Frappe seule", "Typing only")], o.Paste ? 1 : o.TypeOnly ? 2 : 0, i => { o.Paste = i == 1; o.TypeOnly = i == 2; });
            Hint("Les deux premiers choix utilisent brièvement le presse-papiers (Ctrl+V), seulement pour les textes longs en mode progressif. Choisis « Frappe seule » pour l’éviter, ou si l’application n’accepte pas Ctrl+V.",
                "The first two briefly use the clipboard (Ctrl+V), only for long text in progressive mode. Choose Typing only to avoid it, or if the app does not accept Ctrl+V.");
            Select(T("Envoi automatique", "Send automatically"), [T("Désactivé", "Off"), T("Entrée", "Enter"), T("Ctrl + Entrée", "Ctrl + Enter")], o.Submit, i => { o.Submit = i; Dispatcher.InvokeAsync(Draw); });
            if (o.Submit != 0) Hint("Le message part dès que le texte est écrit, sans relecture.", "The message is sent as soon as the text is written, without review.");
            Check(T("Ajouter une espace à la fin", "Add a trailing space"), o.TrailingSpace, b => o.TrailingSpace = b);
            Check(T("Garder le texte dans le presse-papiers", "Keep the text in the clipboard"), o.CopyResult, b => o.CopyResult = b);

            Label(T("Capsule et apparence", "Overlay and appearance"), 19);
            Select(T("Capsule", "Overlay"), [T("En bas", "Bottom"), T("En haut", "Top"), T("Au centre", "Center"), T("Masquée", "Hidden")], o.Position, i => { o.Position = i; Dispatcher.InvokeAsync(Draw); });
            if (o.Live && o.Position != HiddenOverlay)
            {
                Check(T("Afficher le texte dans la capsule", "Show the text in the overlay"), o.Preview, b => o.Preview = b);
                Hint("La capsule est alors masquée dans les captures et les partages d’écran. Le champ reçoit toujours le texte une seule fois, à la fin.",
                    "The overlay is then hidden from screenshots and screen sharing. The field still receives the text once, at the end.");
            }
            Select(T("Thème", "Theme"), [T("Système", "System"), T("Clair", "Light"), T("Sombre", "Dark")], o.FollowSystem ? 0 : o.Dark ? 2 : 1, i =>
            {
                o.FollowSystem = i == 0; o.Dark = i == 2; Dispatcher.InvokeAsync(Draw);
            });
            Check(T("Sons de début et de fin", "Start and stop sounds"), o.Sounds, b => o.Sounds = b);
            Check(T("Couper le son du PC pendant l’enregistrement", "Mute the PC while recording"), o.MuteOutput, b => o.MuteOutput = b);

            Label("Application", 19);
            StartupCheck();
            Check(T("Démarrer masqué", "Start hidden"), o.StartHidden, b => o.StartHidden = b);
            Check(T("Afficher l’icône près de l’horloge", "Show the icon near the clock"), !o.HideTray, b => { o.HideTray = !b; tray.Visible = b; });
            Hint("Au démarrage de Windows, HandsFree reste toujours masqué. Pour rouvrir cette fenêtre, relance HandsFree depuis le menu Démarrer.",
                "HandsFree always stays hidden when Windows starts. To reopen this window, launch HandsFree again from the Start menu.");

            Label(T("À propos", "About"), 19);
            Label($"HandsFree {typeof(MainWindow).Assembly.GetName().Version!.ToString(3)}   ·   Nexko   ·   MIT");
            Row(ButtonOf(T("Code source sur GitHub", "Source code on GitHub"), () => Open("https://github.com/Nexkoo/HandsFree"), true),
                ButtonOf(T("Ouvrir le dossier des données", "Open the data folder"), () => Open(Model.Root), true));
            Hint("Merci à Handy (CJ Pais) pour le catalogue de modèles et transcribe.cpp, à whisper.cpp et ggml (Georgi Gerganov), Whisper.net, Silero VAD, Sherpa-ONNX, NAudio et aux auteurs des modèles. HandsFree n’écrit aucun journal.",
                "Thanks to Handy (CJ Pais) for the model catalog and transcribe.cpp, whisper.cpp and ggml (Georgi Gerganov), Whisper.net, Silero VAD, Sherpa-ONNX, NAudio and the model authors. HandsFree writes no log files.");
        }
        else if (page == 4) DictionaryPage();
        else if (page == 5) ComparisonPage();
        else
        {
            Check(T("Conserver les 100 dernières dictées sur ce PC (texte en clair)", "Keep the last 100 dictations on this PC (plain text)"), o.History, b => o.History = b);
            Row(ButtonOf(T("Effacer l’historique", "Clear history"), () =>
            {
                if (MessageBox.Show(T("Tout effacer ?", "Clear all?"), "HandsFree", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    try { File.Delete(Options.Journal); Draw(); } catch (Exception e) { Error(e); }
            }));
            try { if (!isTest) foreach (string item in History()) pages.Children.Add(new TextBox { Text = item, TextWrapping = TextWrapping.Wrap, IsReadOnly = true, Padding = new(8), Margin = new(0, 5, 0, 0) }); }
            catch (Exception e) { Error(e); }
        }
    }
    static string[] History() => File.Exists(Options.Journal) ? JsonSerializer.Deserialize<string[]>(File.ReadAllText(Options.Journal)) ?? [] : [];
    void Choose(Model m)
    {
        engine.Dispose(); gpuDown = false; o.ModelId = m.Id; o.Benchmark = null; Save(); Refresh(); status.Text = Active.ToString();
        Dispatcher.InvokeAsync(async () => await Benchmark());
    }
}
