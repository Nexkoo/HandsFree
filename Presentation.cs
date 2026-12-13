using System.Windows.Media.Animation;
using Microsoft.Win32;

partial class MainWindow
{
    readonly StackPanel footer = new();
    readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly TextBlock promiseText = new() { FontSize = 15 }, promiseLaw = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
    readonly StackPanel promise = new() { Margin = new(29, 8, 14, 16), HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent };
    readonly DispatcherTimer fadeTimer = new() { Interval = TimeSpan.FromSeconds(1.15) };

    // The capsule stays dark in both themes, over any application.
    readonly System.Windows.Shapes.Polyline wave = new() { StrokeThickness = 2.5, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    readonly Canvas waveBox = new() { Height = 46, Margin = new(12, 0, 12, 0), ClipToBounds = true };
    readonly Button dismiss = new() { Width = 32, Height = 32, Margin = new(8, 0, -8, 0) };
    readonly System.Windows.Shapes.Path tick = IconOf(CheckMark, 20, 2);
    readonly float[] levels = new float[24];
    int beats;
    void ConfigureOverlay()
    {
        var panel = new DockPanel { Margin = new(16, 0, 20, 0), Height = 58 };
        var mark = Logo.Icon(38, Logo.Mark); mark.Width = 28;
        dismiss.Content = IconOf("M0 0 9 9M9 0 0 9", 9, 1.6);
        Styled(dismiss, "Caption", Cancel);
        tick.Margin = new(8, 0, 0, 0);
        foreach (var (item, dock) in new (UIElement, Dock)[] { (mark, Dock.Left), (dismiss, Dock.Right), (tick, Dock.Right), (bubble, Dock.Right) }) { DockPanel.SetDock(item, dock); panel.Children.Add(item); }
        waveBox.Children.Add(wave); panel.Children.Add(waveBox);
        caption.Inlines.Add(settled); caption.Inlines.Add(draft);
        overlay.FontFamily = Sans; overlay.Foreground = Brushes.White;
        overlay.Resources["Fg"] = Brushes.White; overlay.Resources["Rule"] = ColorOf("#383B3D");
        overlay.Content = new Border { Background = Night, BorderBrush = ColorOf("#383B3D"), BorderThickness = new(1), CornerRadius = new(30), Child = new StackPanel { Children = { panel, caption } } };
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
    readonly TextBlock caption = new() { FontSize = 17, LineHeight = 23, Height = 69, TextWrapping = TextWrapping.Wrap, Margin = new(24, 0, 24, 0) };
    readonly System.Windows.Documents.Run settled = new() { Foreground = Brushes.White }, draft = new() { Foreground = ColorOf("#ADB2B4") };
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
        overlay.Width = text ? 560 : 340; overlay.Height = text ? 140 : 60;
        caption.Visibility = text ? Visibility.Visible : Visibility.Collapsed;
        ShowText("", text ? T("Le texte apparaîtra ici.", "Your text will appear here.") : "");
        Desktop.HideFromCapture(new System.Windows.Interop.WindowInteropHelper(overlay).EnsureHandle(), text);
        var area = SystemParameters.WorkArea;
        overlay.Left = area.Left + (area.Width - overlay.Width) / 2;
        overlay.Top = o.Position switch { 1 => area.Top + 32, 2 => area.Top + (area.Height - overlay.Height) / 2, _ => area.Bottom - 46 - overlay.Height };
        dismiss.Visibility = waveBox.Visibility = Visibility.Visible; tick.Visibility = Visibility.Collapsed;
        System.Windows.Automation.AutomationProperties.SetName(dismiss, T("Annuler la dictée", "Cancel dictation"));
        Array.Clear(levels); wave.Points.Clear(); wave.Stroke = Listening;
        Say(status.Text);
        overlay.BeginAnimation(OpacityProperty, null);
        if (Motion) overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(135)));
        overlay.Show();
    }
    // Words use the title face. The clock keeps figures of equal width, so it does not shake.
    void Say(string text, bool clock = false)
    {
        bubble.Text = text;
        bubble.FontFamily = clock ? Sans : Serif; bubble.FontWeight = clock ? FontWeights.SemiBold : FontWeights.Medium;
        DockPanel.SetDock(bubble, waveBox.Visibility == Visibility.Visible ? Dock.Right : Dock.Left);
        bubble.Margin = new(waveBox.Visibility == Visibility.Visible ? 0 : 14, 0, 0, 1);
    }
    void UpdateOverlay(TimeSpan elapsed)
    {
        Say(elapsed.ToString(@"mm\:ss"), true);
        Array.Copy(levels, 1, levels, 0, levels.Length - 1); levels[^1] = audio.Level; beats++;
        Trace((n, x) => ((n + beats) % 2 == 0 ? 1 : -1) * levels[n] * 21, levels.Length);
    }
    // The line calms down while the text is being prepared.
    void CalmOverlay()
    {
        wave.Stroke = Brushes.White;
        double time = Motion ? Environment.TickCount64 / 200d : 0, width = Math.Max(1, waveBox.ActualWidth);
        Trace((_, x) => Math.Sin(x * .12 - time) * 3.5 * Math.Sin(Math.PI * x / width), 60);
    }
    void Trace(Func<int, double, double> height, int count)
    {
        double width = waveBox.ActualWidth, middle = waveBox.Height / 2;
        var points = new PointCollection(count + 2) { new(1.5, middle) };
        for (int n = 0; n < count; n++) { double x = 1.5 + (width - 3) * (n + 1) / (count + 1); points.Add(new(x, middle + height(n, x))); }
        points.Add(new(Math.Max(1.5, width - 1.5), middle));
        wave.Points = points;
    }
    void EndOverlay()
    {
        dismiss.Visibility = waveBox.Visibility = Visibility.Collapsed;
        Say(bubble.Text);
        fadeTimer.Start();
    }
    void Navigate(int index)
    {
        if (page == 5 && index != 5) { comparisonFile = null; reference = Measurement.Reference; scores.Clear(); failures.Clear(); }
        bool fromMenu = menu.IsKeyboardFocusWithin, moved = page != index;
        page = index; scroll.ScrollToTop(); Draw();
        if (fromMenu) current?.Focus();
        if (!Motion || !moved) return;
        var rise = new TranslateTransform(); pages.RenderTransform = rise;
        var ease = new CubicEase(); var time = TimeSpan.FromMilliseconds(180);
        pages.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = ease }); rise.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, time) { EasingFunction = ease });
    }
    string[]? cards;
    bool guessed;
    void Setup()
    {
        if (!guessed) { guessed = true; o.Speech = MainLanguage; }
        var welcome = LabelOf(T("Bienvenue dans HandsFree", "Welcome to HandsFree"), 35);
        welcome.Margin = new(38, 12, 30, 4); menu.Children.Add(new Logo(Fg, Soft) { Height = 300 }); menu.Children.Add(welcome);
        var how = LabelOf(T("Maintiens le raccourci, parle, relâche. Le texte s’écrit là où se trouve ton curseur.", "Hold the shortcut, speak, release. The text appears where your cursor is."), 18, Dim);
        how.Margin = new(38, 4, 30, 14); menu.Children.Add(how);
        var keys = Keys(); keys.Margin = new(38, 0, 30, 20); menu.Children.Add(keys);

        Label(T("Déjà réglé pour ce PC", "Already set up for this PC"), 24);
        Put(Hint(T("Vérifie ces points, puis commence. Tout reste modifiable dans Réglages.", "Check these points, then start. Everything can be changed in Settings.")));
        Select("Interface", ["Français", "English"], o.English ? 1 : 0, i => { o.English = i == 1; Dispatcher.InvokeAsync(Draw); });
        var advice = new StackPanel();
        string[] codes = [Spoken.Auto, .. Spoken.All.OrderBy(c => Spoken.Name(c, o.English), StringComparer.CurrentCulture)];
        Select(T("Je parle surtout", "I mostly speak"), codes.Select(c => c == Spoken.Auto ? T("Plusieurs langues", "Several languages") : Spoken.Name(c, o.English)).ToArray(), Array.IndexOf(codes, o.Speech), i => { o.Speech = codes[i]; Advise(advice); });
        MicSelector();
        StartupCheck();
        Put(Ruled(advice, new(0, 14, 0, 0)));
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
        if (cards == null) { advice.Children.Add(LabelOf(T("Analyse du PC…", "Checking this PC…"), 17, Dim)); return; }
        var best = Suggested(MainLanguage);
        var light = hw.Recommend(cards.Length > 0, MainLanguage, 800L << 20);
        advice.Children.Add(LabelOf(T("Conseillé pour ce PC : ", "Best for this PC: ") + (cards.Length > 0 ? cards[0] : T("processeur", "processor")) + $", {Units($"{hw.Ram} GiB")} RAM", 16, Dim));
        advice.Children.Add(LabelOf(best.Name, 29));
        advice.Children.Add(LabelOf(T(best.French, best.English)));
        void Begin(Model m)
        {
            o.Configured = o.SkippedTest = true; Save(); Navigate(0); Bind();
            // The speed test that follows Choose also finds the right graphics card for later.
            if (m.Installed) Choose(m); else { Prepare(); Download(m); }
        }
        var go = ButtonOf((best.Installed ? T("Commencer", "Start") : T("Installer et commencer", "Install and start")) + $", {Units(best.Size)}", () => Begin(best));
        go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new(0, 12, 0, 8); advice.Children.Add(go);
        var others = new WrapPanel();
        if (light != best && light != Model.All[0]) others.Children.Add(LinkOf(T("Plus léger : ", "Lighter: ") + light.Name + (light.Installed ? "" : $", {Units(light.Size)}"), () => Begin(light)));
        if (best != Model.All[0]) others.Children.Add(LinkOf(T("Sans téléchargement", "No download"), () => Begin(Model.All[0])));
        advice.Children.Add(others);
        if (!best.Installed) advice.Children.Add(Hint(T("Pendant le téléchargement, tu peux dicter avec Whisper Tiny, déjà installé mais moins précis. Le nouveau modèle prendra le relais tout seul.",
            "During the download, you can dictate with Whisper Tiny, already installed but less accurate. The new model then takes over by itself.")));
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
            if (o.Speech != Speech) Put(Hint(T("Le modèle actif ne connaît pas cette langue : ", "The active model does not know this language: ") + Spoken.Name(o.Speech!, o.English)));
        }
    }
    // One line of the home page: what it is, its value, and what can be done about it.
    StackPanel Fact(string name, string value, string detail, Button? action)
    {
        var grid = Columns(new(150), Fill, GridLength.Auto);
        At(grid, 0, LabelOf(name, 17, Dim));
        var words = At(grid, 1, new StackPanel { VerticalAlignment = VerticalAlignment.Center });
        var text = LabelOf("");
        text.Inlines.Add(new System.Windows.Documents.Run(value) { FontWeight = FontWeights.SemiBold });
        if (detail != "") text.Inlines.Add(new System.Windows.Documents.Run("  " + detail) { Foreground = Dim });
        words.Children.Add(text);
        if (action != null)
        {
            System.Windows.Automation.AutomationProperties.SetName(action, ((action.Content as TextBlock)?.Text ?? action.Content) + " · " + name);
            action.Margin = new(16, 0, -4, 0); action.VerticalAlignment = VerticalAlignment.Top; At(grid, 2, action);
        }
        Put(Ruled(grid, new(0, 8, 0, 8))); return words;
    }
    void Dashboard()
    {
        Put(hero = new Logo(Fg, Bg) { Height = 264 }); Center();
        var say = Columns(Fill, GridLength.Auto); say.Margin = new(0, 0, 0, 16);
        var words = At(say, 0, new StackPanel());
        words.Children.Add(LabelOf(o.Mode == 0 ? T("Maintiens, parle, relâche.", "Hold, speak, release.") : o.Mode == 1 ? T("Appuie, parle, appuie.", "Press, speak, press.") : T("Maintiens ou appuie, puis parle.", "Hold or tap, then speak."), 35));
        words.Children.Add(LabelOf(T("Le texte s’écrit là où se trouve ton curseur. Échap annule.", "The text appears where your cursor is. Esc cancels."), 18, Dim));
        At(say, 1, Keys()).VerticalAlignment = VerticalAlignment.Center;
        Put(say);

        if (ready) Fact(T("Mise à jour", "Update"), $"HandsFree {update!.Number}", T("HandsFree se ferme, puis se rouvre.", "HandsFree closes, then opens again."), LinkOf(T("Installer", "Install"), async () => await Install()));
        var model = Fact(T("Modèle", "Model"), Active.Name, UseGpu ? T("sur la carte graphique", "on the graphics card") : T("sur le processeur", "on the processor"), LinkOf(T("Changer", "Change"), () => Navigate(1)));
        if (Active.Bytes > o.SizeLimit) model.Children.Add(Hint(T("Ce modèle est lent sur ce PC. Un modèle plus léger répondra plus vite.", "This model is slow on this PC. A lighter one will answer faster.")));
        var choice = Suggested(MainLanguage);
        // A download left unfinished comes before a new suggestion.
        var paused = Model.All.FirstOrDefault(m => m.PartialBytes > 0 && !m.Installed);
        if (queue.Count == 0 && (paused ?? (choice != Active ? choice : null)) is { } next)
            Fact(next == paused ? T("En pause", "Paused") : next.Name == Active.Name ? T("Plus rapide", "Faster") : T("Conseillé", "Suggested"), next.Name, Units(next.Size),
                LinkOf(next == paused ? T("Reprendre", "Resume") + $" ({100 * next.PartialBytes / next.Bytes} %)" : next.Installed ? T("Activer", "Use") : T("Installer", "Install"), () => { if (next.Installed) Choose(next); else Download(next); }));
        Fact(T("Langue", "Language"), Active.CpuOnly ? T("Automatique", "Automatic") : Spoken.Name(Speech, o.English), "", LinkOf(T("Changer", "Change"), () => Navigate(2)));
        Button test = LinkOf(T("Tester", "Test"), () => { });
        MicTest(Fact("Microphone", o.MicName ?? T("Par défaut", "Default"), "", test), test);
        var speed = Fact(T("Vitesse", "Speed"), o.Adapter ?? hw.Name, Units($"{hw.Vram} GiB VRAM, {hw.Ram} GiB RAM"), LinkOf(T("Mesurer", "Measure"), async () => await Benchmark()));
        speed.Children.Add(Hint(Units(o.Benchmark ?? T("Mesure possible hors ligne, sur un extrait de 11 secondes.", "Measured offline, on an 11-second clip."))));
    }
}
