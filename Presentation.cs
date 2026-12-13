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
    void Setup()
    {
        status.Text = T("Configuration locale", "Local setup");
        Label(T("Bienvenue dans HandsFree", "Welcome to HandsFree"), 29);
        Label(T("La dictée reste sur cet ordinateur. Le premier test utilise un extrait fourni, sans activer ton micro.",
            "Dictation stays on this PC. The first test uses a bundled recording without opening your microphone."));
        Label(T("1   Langue et microphone", "1   Language and microphone"), 19);
        LanguageSelectors();
        MicSelector();
        Label(T("2   Ton raccourci", "2   Your shortcut"), 19);
        Label(o.Shortcut + T("    ·    Maintiens pour parler. Échap pour annuler.", "    ·    Hold to speak. Esc to cancel."));
        Label(T("3   Choix du modèle", "3   Choose a model"), 19);
        Label(T("Tiny est déjà installé. Le test va comparer le processeur et les cartes graphiques disponibles.",
            "Tiny is installed. The test will compare your CPU and available graphics cards."));
        Row(ButtonOf(T("Tester et commencer", "Test and start"), async () =>
        {
            o.Configured = true; Save(); Navigate(0); await Benchmark();
        }), ButtonOf(T("Commencer sans test", "Skip test"), () =>
        {
            o.Configured = true; o.SkippedTest = true; Save(); Navigate(0); Bind(); Prepare();
        }, true));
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
        var choice = hw.Recommend(o.Gpu, MainLanguage);
        if (choice.Name != Active.Name) model.Children.Add(LabelOf(T("Suggestion   ·   ", "Suggested   ·   ") + choice, 14, Muted));
        var stats = Card();
        stats.Children.Add(LabelOf(o.Adapter ?? hw.Name, 19));
        stats.Children.Add(LabelOf($"{hw.Vram} GiB VRAM    /    {hw.Ram} GiB RAM    /    {Environment.ProcessorCount} " + T("processeurs logiques", "logical processors"), 14, Muted));
        stats.Children.Add(LabelOf(o.Benchmark ?? T("Test disponible hors ligne", "Offline test available"), 14));
        Row(ButtonOf(T("Choisir un modèle", "Choose a model"), () => Navigate(1)), ButtonOf(Active.CpuOnly ? T("Tester le CPU", "Test CPU") : T("Tester CPU et GPU", "Test CPU and GPU"), async () => await Benchmark(), true));
        pages.Children.Add(LabelOf(T("Échap annule la dictée. Fermer réduit dans la zone de notification.", "Esc cancels dictation. Close to minimize to the tray."), 13, Muted));
    }
}
