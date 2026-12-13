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
        o = test ? new Options { Shortcut = "Ctrl+Shift+F23" } : Options.Load();
        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/HandsFree;component/Buttons.xaml", UriKind.Relative) });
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
        clearRecovery = ButtonOf(T("Effacer le texte récupéré", "Dismiss recovered text"), DismissRecovery);
        clearRecovery.Visibility = Visibility.Collapsed;
        foreach (UIElement item in new UIElement[] { recovery, clearRecovery, status, cancel }) footer.Children.Add(item);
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
        Closed += (_, _) => { fadeTimer.Stop(); timer.Stop(); recording?.Dispose(); work?.Cancel(); engine.Dispose(); tray.Dispose(); overlay.Close(); };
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
                    Capture.Check(); await LiveBench.Check(); CheckOverlay(); Corrections.Check(); Measurement.Check();
                    if (new Desktop.Target(1, 2) == new Desktop.Target(1, 3)) throw new Exception("Field guard");
                    if (hotkey == 0) throw new Exception("Hotkey unavailable");
                    foreach (var english in new[] { true, false })
                    {
                        o.English = english; Bind();
                        o.FollowSystem = false; o.Dark = english;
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
    Model Active => Model.All[o.ModelIndex];
    void Draw()
    {
        dark = o.FollowSystem ? Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0 : o.Dark;

        footer.Background = CardColor; status.Foreground = dark ? Mint : Accent;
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
        else if (page == 1)
        {
            Label(T("Français et anglais • Téléchargement depuis Hugging Face ou import local.", "French and English • Download from Hugging Face or import locally."));
            string[] profiles = [T("Rapide", "Fast"), T("Équilibré", "Balanced"), "Ultra", "Turbo", "Parakeet Ultra"];
            foreach (var m in Model.All)
            {
                int i = Array.IndexOf(Model.All, m);
                var card = Card(m == Active);
                var actions = new WrapPanel();
                var header = new DockPanel();
                DockPanel.SetDock(actions, Dock.Right);
                header.Children.Add(actions);
                header.Children.Add(LabelOf(profiles[i] + (i == hw.Recommend(o.Gpu) ? T("   ·   Recommandé", "   ·   Suggested") : ""), 19, Highlight));
                card.Children.Add(header);
                card.Children.Add(LabelOf(m.ToString(), 14, Muted));
                void Buttons(params Button[] items) { foreach (var button in items) actions.Children.Add(button); }
                if (m.Installed)
                {
                    if (m == Active) actions.Children.Add(LabelOf(T("✓  Actif", "✓  Active"), 15, Highlight));
                    else if (i == 0) Buttons(ButtonOf(T("Activer", "Use"), () => Choose(i)));
                    else Buttons(ButtonOf(T("Activer", "Use"), () => Choose(i)), ButtonOf(T("Supprimer", "Delete"), () =>
                    {
                        if (MessageBox.Show(m + " ?", T("Supprimer", "Delete"), MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                            try { m.Delete(); Draw(); } catch (Exception e) { Error(e); }
                    }, true));
                }
                else Buttons(ButtonOf(T("Télécharger", "Download"), async () => await Install(i, null)),
                    ButtonOf(T("Importer", "Import"), async () =>
                    {
                        if (m.IsParakeet)
                        {
                            var folder = new OpenFolderDialog { Title = T("Dossier Parakeet Ultra ONNX INT8", "Parakeet Ultra ONNX INT8 folder") };
                            if (folder.ShowDialog() == true) await Install(i, folder.FolderName);
                            return;
                        }
                        var dialog = new OpenFileDialog { Filter = "Whisper (*.bin)|*.bin" };
                        if (dialog.ShowDialog() == true) await Install(i, dialog.FileName);
                    }, true));
            }
        }
        else if (page == 2)
        {
            LanguageSelectors();
            Select("Mode", [T("Maintenir", "Hold"), T("Basculer", "Toggle")], o.Mode, i => o.Mode = i);
            if (Active.IsParakeet) Label(T("Parakeet Ultra utilise le CPU.", "Parakeet Ultra runs on CPU."));
            else Select(T("Calcul", "Compute"), ["Auto", "CPU", "GPU · Vulkan"], o.Backend, i => { o.Backend = i; gpuDown = false; Prepare(); });
            Select(T("Mémoire", "Memory"), [T("Libérer après usage", "Unload after use"), "Auto · 5 min", T("Garder en mémoire", "Keep loaded")], o.Memory, i => { o.Memory = i; Prepare(); });
            MicSelector();
            var shortcut = new TextBox { Text = o.Shortcut, Background = CardColor, Foreground = dark ? Brushes.White : Ink, Width = 175, Padding = new(7) };
            System.Windows.Automation.AutomationProperties.SetName(shortcut, T("Raccourci", "Shortcut"));
            Row(shortcut, ButtonOf(T("Définir le raccourci", "Set shortcut"), () =>
            {
                int vk = Desktop.Bind(handle, shortcut.Text);
                if (vk == 0) { Bind(); status.Text = T("Combinaison indisponible", "Shortcut unavailable"); return; }
                o.Shortcut = shortcut.Text; Bind(); Save();
            }));
            Label(T("Temps réel", "Real time"), 19);
            Check(T("Transcrire pendant que je parle", "Transcribe while I speak"), o.Live, b => { o.Live = b; Dispatcher.InvokeAsync(Draw); });
            pages.Children.Add(LabelOf(T("Réduit l’attente après les dictées de plus de 8 secondes environ. Sollicite davantage le processeur ou la carte graphique.",
                "Shortens the wait after dictations longer than about 8 seconds. Uses more CPU or GPU power."), 14, Muted));
            if (o.Live)
            {
                Check(T("Afficher le texte dans la capsule", "Show the text in the overlay"), o.Preview, b => o.Preview = b);
                pages.Children.Add(LabelOf(T("La capsule est alors masquée dans les captures et les partages d’écran. Le champ reçoit toujours le texte une seule fois, à la fin.",
                    "The overlay is then hidden from screenshots and screen sharing. The field still receives the text once, at the end."), 14, Muted));
            }
            Label(T("Apparence et sons", "Appearance and sounds"), 19);
            Select(T("Thème", "Theme"), [T("Système", "System"), T("Clair", "Light"), T("Sombre", "Dark")], o.FollowSystem ? 0 : o.Dark ? 2 : 1, i =>
            {
                o.FollowSystem = i == 0; o.Dark = i == 2; Dispatcher.InvokeAsync(Draw);
            });
            Select(T("Position de la capsule", "Overlay position"), [T("Bas", "Bottom"), T("Haut", "Top"), T("Centre", "Center")], o.Position, i => o.Position = i);
            Check(T("Sons de début et de fin", "Start and stop sounds"), o.Sounds, b => o.Sounds = b);
            Select(T("Écriture du texte", "Text entry"), [T("Progressive · 0,4 s max", "Progressive · 0.4 s max"), T("Collage direct", "Instant paste"), T("Frappe seule", "Typing only")], o.Paste ? 1 : o.TypeOnly ? 2 : 0, i => { o.Paste = i == 1; o.TypeOnly = i == 2; });
            pages.Children.Add(LabelOf(T("Les deux premiers choix utilisent brièvement le presse-papiers (Ctrl+V), seulement pour les textes longs en mode progressif. Choisis « Frappe seule » pour l’éviter, ou si l’application n’accepte pas Ctrl+V.",
                "The first two briefly use the clipboard (Ctrl+V), only for long text in progressive mode. Choose Typing only to avoid it, or if the app does not accept Ctrl+V."), 14, Muted));
            Check(T("Démarrer avec Windows", "Start with Windows"), Registry.GetValue(@"HKEY_CURRENT_USER\" + Startup, "HandsFree", null) != null, b =>
            {
                using var key = Registry.CurrentUser.CreateSubKey(Startup);
                if (b) key.SetValue("HandsFree", $"\"{Environment.ProcessPath}\" --tray"); else key.DeleteValue("HandsFree", false);
            });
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
    void Choose(int i)
    {
        engine.Dispose(); gpuDown = false; o.ModelIndex = i; o.Benchmark = null; Save(); Draw(); status.Text = Active.ToString();
        Dispatcher.InvokeAsync(async () => await Benchmark());
    }
}
