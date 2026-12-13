using System.Windows.Media.Animation;
using Microsoft.Win32;

partial class MainWindow
{
    readonly StackPanel footer = new();
    readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly StackPanel wave = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    readonly Button dismiss = new() { Content = "×", FontSize = 21, Background = Ink, Foreground = Brushes.White, Padding = new(9, 0, 9, 2), Focusable = false };
    readonly DispatcherTimer fadeTimer = new() { Interval = TimeSpan.FromSeconds(1.15) };
    bool dark;
    Brush CardColor => dark ? ColorOf("#202E40") : Brushes.White;
    Brush Muted => dark ? ColorOf("#B6C7CF") : ColorOf("#506476");
    Brush Highlight => dark ? Mint : Accent;
    static bool Motion => SystemParameters.ClientAreaAnimation;
    void ConfigureOverlay()
    {
        var panel = new DockPanel { Margin = new(18, 0, 10, 0), Height = 54 };
        DockPanel.SetDock(dismiss, Dock.Right);
        dismiss.Click += (_, _) => Cancel();
        panel.Children.Add(dismiss);
        for (int i = 0; i < 22; i++) wave.Children.Add(new Border { Background = Mint, Width = 3, Height = 3, CornerRadius = new(2), Margin = new(1, 0, 1, 0) });
        panel.Children.Add(wave); panel.Children.Add(bubble);
        caption.Inlines.Add(settled); caption.Inlines.Add(draft);
        overlay.Content = new Border { Background = Ink, CornerRadius = new(27), Child = new StackPanel { Children = { panel, caption } } };
        // Clicking the overlay must not take the focus away from the target field.
        overlay.SourceInitialized += (_, _) => Desktop.NeverActivate(new System.Windows.Interop.WindowInteropHelper(overlay).Handle);
        fadeTimer.Tick += (_, _) =>
        {
            fadeTimer.Stop();
            if (!Motion) { overlay.Hide(); ShowText("", ""); return; }
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(150));
            fade.Completed += (_, _) => { if (!busy) { overlay.Hide(); ShowText("", ""); } };
            overlay.BeginAnimation(OpacityProperty, fade);
        };
    }
    readonly TextBlock caption = new() { FontSize = 16, LineHeight = 22, Height = 66, TextWrapping = TextWrapping.Wrap, Margin = new(24, 0, 24, 0) };
    readonly System.Windows.Documents.Run settled = new() { Foreground = Brushes.White }, draft = new() { Foreground = Mint };
    static string End(string text, int keep)
    {
        if (text.Length <= keep) return text;
        int space = text.IndexOf(' ', text.Length - keep);
        return "… " + (space < 0 ? text[^keep..] : text[(space + 1)..]);
    }
    // Draft text may still change. Keep only the end so the newest words stay visible.
    void ShowText(string text, string tail)
    {
        tail = End(tail, 150); text = End(text, Math.Max(0, 150 - tail.Length));
        settled.Text = text + (text.Length > 0 && tail.Length > 0 ? " " : ""); draft.Text = tail;
    }
    void CheckOverlay()
    {
        ShowText("one two", "three");
        if (settled.Text + draft.Text != "one two three") throw new Exception("Overlay text");
        ShowText(new string('a', 400) + " end", string.Concat(Enumerable.Repeat("word ", 60)));
        if (settled.Text.Length + draft.Text.Length > 160) throw new Exception("Overlay length");
        (bool live, bool preview) = (o.Live, o.Preview);
        o.Live = o.Preview = true;
        ShowOverlay(); overlay.UpdateLayout();
        if (overlay.IsActive || overlay.Height < 100) throw new Exception("Overlay focus or size");
        if (!Desktop.HideFromCapture(new System.Windows.Interop.WindowInteropHelper(overlay).Handle, true)) throw new Exception("Overlay is visible to screen capture");
        overlay.Hide(); (o.Live, o.Preview) = (live, preview); ShowText("", "");
    }
    const int HiddenOverlay = 3;
    void ShowOverlay()
    {
        if (o.Position == HiddenOverlay) return;
        fadeTimer.Stop();
        bool text = o.Live && o.Preview;
        overlay.Width = text ? 560 : 340; overlay.Height = text ? 132 : 54;
        caption.Visibility = text ? Visibility.Visible : Visibility.Collapsed;
        ShowText("", text ? T("Le texte apparaîtra ici.", "Your text will appear here.") : "");
        Desktop.HideFromCapture(new System.Windows.Interop.WindowInteropHelper(overlay).EnsureHandle(), text);
        var area = SystemParameters.WorkArea;
        overlay.Left = area.Left + (area.Width - overlay.Width) / 2;
        overlay.Top = o.Position switch { 1 => area.Top + 32, 2 => area.Top + (area.Height - overlay.Height) / 2, _ => area.Bottom - 46 - overlay.Height };
        dismiss.Visibility = wave.Visibility = Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetName(dismiss, T("Annuler la dictée", "Cancel dictation"));
        foreach (Border bar in wave.Children) bar.Height = 3;
        bubble.Text = status.Text;
        overlay.BeginAnimation(OpacityProperty, null);
        if (Motion) overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(135)));
        overlay.Show();
    }
    void UpdateOverlay(TimeSpan elapsed)
    {
        bubble.Text = "●   " + elapsed.ToString(@"mm\:ss");
        for (int i = 0; i < wave.Children.Count - 1; i++) ((Border)wave.Children[i]).Height = ((Border)wave.Children[i + 1]).Height;
        ((Border)wave.Children[wave.Children.Count - 1]).Height = 3 + audio.Level * 30;
    }
    void EndOverlay()
    {
        dismiss.Visibility = wave.Visibility = Visibility.Collapsed;
        fadeTimer.Start();
    }
    void Navigate(int index)
    {
        if (page == 5 && index != 5) { comparisonFile = null; reference = Measurement.Reference; scores.Clear(); failures.Clear(); }
        page = index; scroll.ScrollToTop(); Draw();
        if (Motion) pages.BeginAnimation(OpacityProperty, new DoubleAnimation(.25, 1, TimeSpan.FromMilliseconds(170)));
    }
    StackPanel Card(bool active = false)
    {
        var body = new StackPanel();
        pages.Children.Add(new Border
        {
            Child = body,
            Background = CardColor,
            BorderBrush = active ? Highlight : dark ? ColorOf("#334156") : ColorOf("#DBE5E3"),
            BorderThickness = new(active ? 2 : 1),
            Padding = new(18, 10, 18, 10),
            CornerRadius = new(15),
            Margin = new(0, 5, 0, 6)
        });
        return body;
    }
    string[]? cards;
    bool guessed;
    void Setup()
    {
        if (!guessed) { guessed = true; o.Speech = MainLanguage; }
        Label(T("Bienvenue dans HandsFree", "Welcome to HandsFree"), 29);
        Label(T("HandsFree est déjà réglé pour ce PC. Vérifie ces points, puis commence. Tout reste modifiable dans Réglages.",
            "HandsFree is already set up for this PC. Check these points, then start. Everything can be changed in Settings."));
        Select("Interface", ["Français", "English"], o.English ? 1 : 0, i => { o.English = i == 1; Dispatcher.InvokeAsync(Draw); });
        var advice = new StackPanel();
        string[] codes = [Spoken.Auto, .. Spoken.All.OrderBy(c => Spoken.Name(c, o.English), StringComparer.CurrentCulture)];
        Select(T("Je parle surtout", "I mostly speak"), codes.Select(c => c == Spoken.Auto ? T("Plusieurs langues", "Several languages") : Spoken.Name(c, o.English)).ToArray(), Array.IndexOf(codes, o.Speech), i => { o.Speech = codes[i]; Advise(advice); });
        MicSelector();
        Label(T("Raccourci : ", "Shortcut: ") + o.Shortcut + T(". Maintiens pour parler, relâche pour écrire.", ". Hold to speak, release to write."));
        StartupCheck();
        pages.Children.Add(advice);
        Advise(advice);
        if (cards == null && !isTest) _ = Probe();
    }
    Task? probing;
    Task Probe() => probing ??= Find();
    async Task Find()
    {
        try { cards = await Engine.Adapters(default); }
        catch (Exception) { cards = []; }
        if (page == SetupPage) Draw();
    }
    void Advise(StackPanel advice)
    {
        advice.Children.Clear();
        advice.Children.Add(LabelOf(T("Ton modèle de dictée", "Your dictation model"), 19));
        if (cards == null) { advice.Children.Add(LabelOf(T("Analyse du PC…", "Checking this PC…"), 15, Muted)); return; }
        var best = Suggested(MainLanguage);
        var light = hw.Recommend(cards.Length > 0, MainLanguage, 800L << 20);
        var body = new StackPanel();
        body.Children.Add(LabelOf(T("CONSEILLÉ POUR CE PC", "BEST FOR THIS PC") + $"    /    {(cards.Length > 0 ? cards[0] : T("processeur", "CPU"))}    /    {hw.Ram} GiB RAM", 12, Highlight));
        body.Children.Add(LabelOf(best.Name, 20));
        body.Children.Add(LabelOf(T(best.French, best.English), 14));
        var buttons = new WrapPanel();
        void Begin(Model m)
        {
            o.Configured = o.SkippedTest = true; Save(); Navigate(0); Bind();
            // The speed test that follows Choose also finds the right graphics card for later.
            if (m.Installed) Choose(m); else { Prepare(); Download(m); }
        }
        buttons.Children.Add(ButtonOf(best.Installed ? T("Commencer", "Start") : T("Installer et commencer", "Install and start") + $"   ·   {best.Size}", () => Begin(best)));
        if (light != best && light != Model.All[0]) buttons.Children.Add(ButtonOf(T("Plus léger : ", "Lighter: ") + light.Name + (light.Installed ? "" : $"   ·   {light.Size}"), () => Begin(light), true));
        if (best != Model.All[0]) buttons.Children.Add(ButtonOf(T("Sans téléchargement", "No download"), () => Begin(Model.All[0]), true));
        body.Children.Add(buttons);
        advice.Children.Add(new Border { Child = body, Background = CardColor, BorderBrush = Highlight, BorderThickness = new(2), Padding = new(18, 10, 18, 10), CornerRadius = new(15), Margin = new(0, 5, 0, 6) });
        if (!best.Installed) advice.Children.Add(LabelOf(T("Pendant le téléchargement, tu peux dicter avec Whisper Tiny, déjà installé mais moins précis. Le nouveau modèle prendra le relais tout seul.",
            "During the download, you can dictate with Whisper Tiny, already installed but less accurate. The new model then takes over by itself."), 14, Muted));
    }
    void LanguageSelectors()
    {
        Select("Interface", ["Français", "English"], o.English ? 1 : 0, i => { o.English = i == 1; Dispatcher.InvokeAsync(Draw); });
        string[] known = Active.Languages.Select(Spoken.Short).Distinct().OrderBy(c => Spoken.Name(c, o.English), StringComparer.CurrentCulture).ToArray();
        if (known.Length == 1) Label(T("Ce modèle dicte uniquement en : ", "This model only dictates in: ") + Spoken.Name(known[0], o.English));
        else if (Active.CpuOnly) Label(T("Ce modèle détecte automatiquement la langue.", "This model detects the language automatically."));
        else
        {
            string[] codes = [Spoken.Auto, .. known];
            Select(T("Langue dictée", "Speech"), codes.Select(c => Spoken.Name(c, o.English)).ToArray(), Array.IndexOf(codes, Speech), i => { o.Speech = codes[i]; Dispatcher.InvokeAsync(Draw); });
            if (o.Speech != Speech) pages.Children.Add(LabelOf(T("Le modèle actif ne connaît pas cette langue : ", "The active model does not know this language: ") + Spoken.Name(o.Speech!, o.English), 14, Muted));
        }
    }
    void Dashboard()
    {
        var hero = new StackPanel();
        hero.Children.Add(LabelOf(T("RACCOURCI GLOBAL", "GLOBAL SHORTCUT"), 12, Mint));
        var keys = new WrapPanel();
        foreach (var key in o.Shortcut.Split('+'))
        {
            keys.Children.Add(new Border
            {
                Background = ColorOf("#30465C"),
                CornerRadius = new(8),
                Padding = new(14, 0, 14, 0),
                Margin = new(0, 4, 8, 6),
                Child = LabelOf(key.Trim(), 20, Brushes.White)
            });
        }
        hero.Children.Add(keys);
        hero.Children.Add(LabelOf(o.Mode == 0 ? T("Maintiens pour parler, puis relâche pour insérer le texte.", "Hold to speak, then release to insert text.") : o.Mode == 1 ? T("Un appui pour parler, un autre pour insérer.", "Press to speak, then press again to insert.")
            : T("Maintiens pour parler, ou appuie brièvement pour commencer puis pour terminer.", "Hold to speak, or tap once to start and again to finish."), 15, Brushes.White));
        pages.Children.Add(new Border { Background = Ink, CornerRadius = new(16), Padding = new(22, 12, 22, 12), Child = hero, Margin = new(0, 4, 0, 10) });
        var model = Card();
        model.Children.Add(LabelOf(T("MODÈLE ACTIF", "ACTIVE MODEL") + "    /    " + (UseGpu ? "VULKAN" : "CPU"), 12, Highlight));
        model.Children.Add(LabelOf(Active.ToString(), 20));
        var choice = Suggested(MainLanguage);
        if (Active.Bytes > o.SizeLimit) model.Children.Add(LabelOf(T("Ce modèle est lent sur ce PC. Un modèle plus léger répondra plus vite.", "This model is slow on this PC. A lighter one will answer faster."), 14, Muted));
        // A download left unfinished comes before a new suggestion.
        var paused = Model.All.FirstOrDefault(m => m.PartialBytes > 0 && !m.Installed);
        if (queue.Count == 0 && (paused ?? (choice != Active ? choice : null)) is { } next)
        {
            model.Children.Add(LabelOf((next == paused ? T("Téléchargement en pause   ·   ", "Paused download   ·   ") : next.Name == Active.Name ? T("Version plus rapide   ·   ", "Faster version   ·   ") : T("Conseillé pour ce PC   ·   ", "Best for this PC   ·   ")) + next, 14, Muted));
            var go = ButtonOf(next == paused ? T("Reprendre", "Resume") + $"   ·   {100 * next.PartialBytes / next.Bytes} %" : next.Installed ? T("Activer", "Use") : T("Installer", "Install"), () => { if (next.Installed) Choose(next); else Download(next); });
            go.HorizontalAlignment = HorizontalAlignment.Left; System.Windows.Automation.AutomationProperties.SetName(go, go.Content + " " + next.Name); model.Children.Add(go);
        }
        var stats = Card();
        stats.Children.Add(LabelOf(o.Adapter ?? hw.Name, 19));
        stats.Children.Add(LabelOf($"{hw.Vram} GiB VRAM    /    {hw.Ram} GiB RAM    /    {Environment.ProcessorCount} " + T("processeurs logiques", "logical processors"), 14, Muted));
        stats.Children.Add(LabelOf(o.Benchmark ?? T("Test disponible hors ligne", "Offline test available"), 14));
        Row(ButtonOf(T("Choisir un modèle", "Choose a model"), () => Navigate(1)), ButtonOf(Active.CpuOnly ? T("Tester le CPU", "Test CPU") : T("Tester CPU et GPU", "Test CPU and GPU"), async () => await Benchmark(), true));
        pages.Children.Add(LabelOf(T("Échap annule la dictée. Fermer réduit dans la zone de notification.", "Esc cancels dictation. Close to minimize to the tray."), 13, Muted));
    }
}
