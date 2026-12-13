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
    string T(string fr, string en) => o.English ? en : fr;
    static SolidColorBrush ColorOf(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    static readonly Brush Ink = ColorOf("#172438"), Accent = ColorOf("#306754"), Mint = ColorOf("#B6EBCF");
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern nint FindWindow(string? cls, string title);
    [DllImport("user32")] static extern bool PostMessage(nint hwnd, int message, nint w, nint l);
    public static void Reopen() => PostMessage(FindWindow(null, "HandsFree · Nexko"), 0x8001, 0, 0);
    public MainWindow(bool hidden, bool test, bool insertion)
    {
        o = test ? new Options { Shortcut = "Ctrl+Shift+F23" } : Options.Load();
        Title = "HandsFree · Nexko"; Width = 850; Height = 640; MinWidth = 720; MinHeight = 530;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new("Segoe UI"); FontSize = 15;
        Background = ColorOf("#F4F7F5"); Foreground = Ink;
        var root = new DockPanel();
        Content = root;
        var side = new Border { Width = 205, Background = Ink, Padding = new(16, 26, 16, 12), Child = menu };
        DockPanel.SetDock(side, Dock.Left); root.Children.Add(side);
        cancel.Click += (_, _) => Cancel();
        clearRecovery = ButtonOf(T("Effacer le texte récupéré", "Dismiss recovered text"), DismissRecovery);
        clearRecovery.Visibility = Visibility.Collapsed;
        var bottom = new StackPanel { Background = Brushes.White, Children = { recovery, clearRecovery, status, cancel } };
        DockPanel.SetDock(bottom, Dock.Bottom); root.Children.Add(bottom);
        pages.Margin = new(30, 22, 30, 30);
        root.Children.Add(new ScrollViewer { Content = pages, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        overlay.Content = new Border { CornerRadius = new(26), Background = Ink, Child = bubble };
        tray.DoubleClick += (_, _) => Restore();
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)!.AddHook(Hook);
            Bind();
        };
        Closing += (_, e) => { if (!exiting) { e.Cancel = true; Hide(); } };
        Closed += (_, _) => { timer.Stop(); recording?.Dispose(); work?.Cancel(); engine.Dispose(); tray.Dispose(); overlay.Close(); };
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
                    if (new Desktop.Target(1, 2) == new Desktop.Target(1, 3)) throw new Exception("Field guard");
                    if (hotkey == 0) throw new Exception("Hotkey unavailable");
                    foreach (var english in new[] { true, false })
                    {
                        o.English = english;
                        for (page = 0; page < 4; page++) Draw();
                    }
                    if (insertion) await CheckInsertion();
                    Console.WriteLine("WPF / hotkey / FR / EN OK");
                    Exit();
                }
                catch (Exception e) { Console.Error.WriteLine(e); exiting = true; Application.Current.Shutdown(1); }
            }
            else if (o.Benchmark == null) await Benchmark();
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
            await Desktop.Insert(dest, sample, false, default);
            await Task.Delay(300);
            if (field.Text != sample) throw new InvalidOperationException("Unicode");
            Console.WriteLine("Unicode OK");
        }
        finally { probe.Close(); }
    }
    void DismissRecovery() { recovery.Clear(); recovery.Visibility = clearRecovery.Visibility = Visibility.Collapsed; }
    void Restore() { Show(); WindowState = WindowState.Normal; Activate(); }
    void Exit() { exiting = true; Close(); }
    void Save()
    {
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
        Foreground = color ?? (o.Dark ? Brushes.White : Ink),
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
        var box = new ComboBox { ItemsSource = items, SelectedIndex = Math.Clamp(index, 0, items.Length - 1), Width = 250, Padding = new(8), Margin = new(0, 4, 0, 4) };
        System.Windows.Automation.AutomationProperties.SetName(box, name);
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) { change(box.SelectedIndex); Save(); } };
        var label = LabelOf(name); label.Width = 175;
        Row(label, box);
    }
    void Check(string name, bool value, Action<bool> change)
    {
        var box = new CheckBox { Content = name, IsChecked = value, Foreground = o.Dark ? Brushes.White : Ink, Margin = new(0, 9, 0, 9) };
        box.Click += (_, _) => { try { change(box.IsChecked == true); Save(); } catch (Exception e) { box.IsChecked = value; Error(e); } };
        pages.Children.Add(box);
    }
    Model Active => Model.All[o.ModelIndex];
    void Draw()
    {
        Background = o.Dark ? ColorOf("#101922") : ColorOf("#F4F7F5");
        menu.Children.Clear(); pages.Children.Clear();
        menu.Children.Add(LabelOf("◉  HandsFree", 22, Mint));
        menu.Children.Add(LabelOf($"NEXKO    /    {typeof(MainWindow).Assembly.GetName().Version!.ToString(3)}\n", 12, Brushes.LightGray));
        string[] names = [T("Dictée", "Dictation"), T("Modèles", "Models"), T("Réglages", "Settings"), T("Historique", "History")];
        for (int i = 0; i < names.Length; i++)
        {
            int n = i; menu.Children.Add(ButtonOf(names[n], () => { page = n; Draw(); }, n != page));
        }
        menu.Children.Add(LabelOf("\n" + T("100 % local", "On device"), 14, Mint));
        menu.Children.Add(ButtonOf(T("Quitter", "Quit"), Exit, true));
        tray.ContextMenuStrip?.Dispose();
        tray.ContextMenuStrip = new();
        tray.ContextMenuStrip.Items.Add(T("Ouvrir", "Open"), null, (_, _) => Restore());
        tray.ContextMenuStrip.Items.Add(T("Quitter", "Quit"), null, (_, _) => Exit());
        Label(names[page], 30);
        if (page == 0)
        {
            Label(T("Place le curseur dans ton application, puis utilise le raccourci.", "Place the cursor in your app, then use the shortcut."));
            var hero = new StackPanel();
            hero.Children.Add(LabelOf(o.Shortcut, 28, Mint));
            hero.Children.Add(LabelOf(o.Mode == 0 ? T("Maintenir pour parler • Relâcher pour insérer", "Hold to talk • Release to insert") : T("Un appui pour parler • Un autre pour insérer", "Press to speak • Press again to insert"), 15, Brushes.White));
            pages.Children.Add(new Border { Background = Ink, CornerRadius = new(14), Padding = new(22), Margin = new(0, 10, 0, 15), Child = hero });
            Label(Active.ToString(), 19);
            Label(hw.Name + "   ·   " + hw.Vram + " GiB VRAM   ·   " + hw.Ram + " GiB RAM   ·   " + Environment.ProcessorCount + " CPU");
            Label(o.Benchmark ?? T("Évaluation en cours…", "Testing…"));
            Label(T("Suggestion   ·   ", "Suggested   ·   ") + Model.All[hw.Recommend(o.Gpu)]);
            Row(ButtonOf(T("Tester CPU / GPU", "Test CPU / GPU"), async () => await Benchmark()),
                ButtonOf(T("Choisir un modèle", "Choose a model"), () => { page = 1; Draw(); }));
            Label(T("Fermer réduit dans la zone de notification. Échap annule la dictée.", "Closing hides the window in the tray. Esc cancels dictation."));
        }
        else if (page == 1)
        {
            Label(T("Français et anglais • Téléchargement depuis Hugging Face ou import local.", "French and English • Download from Hugging Face or import locally."));
            string[] profiles = [T("Rapide", "Fast"), T("Équilibré", "Balanced"), "Ultra", "Turbo"];
            foreach (var m in Model.All)
            {
                int i = Array.IndexOf(Model.All, m);
                Label(profiles[i] + "    /    " + m, 18);
                if (File.Exists(m.FileName))
                {
                    if (m == Active) Label(T("✓  Actif", "✓  Active"));
                    else if (i == 0) Row(ButtonOf(T("Activer", "Use"), () => Choose(i)));
                    else Row(ButtonOf(T("Activer", "Use"), () => Choose(i)), ButtonOf(T("Supprimer", "Delete"), () =>
                    {
                        if (MessageBox.Show(m + " ?", T("Supprimer", "Delete"), MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                            try { File.Delete(m.FileName); Draw(); } catch (Exception e) { Error(e); }
                    }, true));
                }
                else Row(ButtonOf(T("Télécharger", "Download"), async () => await Install(i, null)),
                    ButtonOf(T("Importer", "Import"), async () =>
                    {
                        var dialog = new OpenFileDialog { Filter = "Whisper (*.bin)|*.bin" };
                        if (dialog.ShowDialog() == true) await Install(i, dialog.FileName);
                    }, true));
            }
        }
        else if (page == 2)
        {
            Select("Interface", ["Français", "English"], o.English ? 1 : 0, i => { o.English = i == 1; Dispatcher.InvokeAsync(Draw); });
            Select(T("Langue dictée", "Speech"), ["Auto", "Français", "English"], o.Language, i => o.Language = i);
            Select("Mode", [T("Maintenir", "Hold"), T("Basculer", "Toggle")], o.Mode, i => o.Mode = i);
            Select(T("Calcul", "Compute"), ["Auto", "CPU", "GPU · Vulkan"], o.Backend, i => { o.Backend = i; engine.Dispose(); });
            Select(T("Mémoire", "Memory"), [T("Libérer après usage", "Unload after use"), "Auto · 5 min", T("Garder en mémoire", "Keep loaded")], o.Memory, i => o.Memory = i);
            string[] mics = [T("Par défaut", "Default"), .. Enumerable.Range(0, WaveIn.DeviceCount).Select(i => WaveIn.GetCapabilities(i).ProductName)];
            if (o.Microphone >= mics.Length) o.Microphone = 0;
            Select("Microphone", mics, o.Microphone, i => o.Microphone = i);
            var shortcut = new TextBox { Text = o.Shortcut, Width = 175, Padding = new(7) };
            System.Windows.Automation.AutomationProperties.SetName(shortcut, T("Raccourci", "Shortcut"));
            Row(shortcut, ButtonOf(T("Définir le raccourci", "Set shortcut"), () =>
            {
                int vk = Desktop.Bind(handle, shortcut.Text);
                if (vk == 0) { Bind(); status.Text = T("Combinaison indisponible", "Shortcut unavailable"); return; }
                o.Shortcut = shortcut.Text; Bind(); Save();
            }));
            Check(T("Thème sombre", "Dark theme"), o.Dark, b => { o.Dark = b; Dispatcher.InvokeAsync(Draw); });
            Check(T("Collage Ctrl+V via le presse-papiers", "Paste via clipboard (Ctrl+V)"), o.Paste, b => o.Paste = b);
            Check(T("Démarrer avec Windows", "Start with Windows"), Registry.GetValue(@"HKEY_CURRENT_USER\" + Startup, "HandsFree", null) != null, b =>
            {
                using var key = Registry.CurrentUser.CreateSubKey(Startup);
                if (b) key.SetValue("HandsFree", $"\"{Environment.ProcessPath}\" --tray"); else key.DeleteValue("HandsFree", false);
            });
        }
        else
        {
            Check(T("Conserver les 100 dernières dictées sur ce PC (texte en clair)", "Keep the last 100 dictations on this PC (plain text)"), o.History, b => o.History = b);
            Row(ButtonOf(T("Effacer l’historique", "Clear history"), () =>
            {
                if (MessageBox.Show(T("Tout effacer ?", "Clear all?"), "HandsFree", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    try { File.Delete(Options.Journal); Draw(); } catch (Exception e) { Error(e); }
            }));
            try { foreach (string item in History()) pages.Children.Add(new TextBox { Text = item, TextWrapping = TextWrapping.Wrap, IsReadOnly = true, Padding = new(8), Margin = new(0, 5, 0, 0) }); }
            catch (Exception e) { Error(e); }
        }
    }
    static string[] History() => File.Exists(Options.Journal) ? JsonSerializer.Deserialize<string[]>(File.ReadAllText(Options.Journal)) ?? [] : [];
    void Choose(int i)
    {
        engine.Dispose(); o.ModelIndex = i; o.Benchmark = null; Save(); Draw(); status.Text = Active.ToString();
        Dispatcher.InvokeAsync(async () => await Benchmark());
    }
}
