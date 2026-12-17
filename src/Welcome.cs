using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media.Animation;
using NAudio.Wave;

// The first launch: the microphone, the model, a first real dictation, then two choices.
partial class MainWindow
{
    const int Steps = 4;
    int step;
    Logo? stage;
    Scene scene = new("", "");
    readonly Grid stepFoot = new() { Margin = new(0, 8, 0, 4) };
    string[]? cards;
    bool guessed, starts = true;
    Model? chosen, wanted;

    void Setup()
    {
        if (!guessed) { guessed = true; o.Speech = MainLanguage; if (!isTest) _ = Probe(); }
        if (stage == null || stagePaper != Bg) { stage = new Logo(Fg, stagePaper = Bg, true) { Aim = 0, Tint = ear == null ? null : Listening }; FitStage(false); }
        Put(hero = stage); Center();
        if (step == 0) MicStep(); else if (step == 1) ModelStep(); else if (step == 2) PracticeStep(); else LastStep();
        Put(scene);
        stepFoot.Children.Clear();
        var count = LabelOf(T($"{step + 1} sur {Steps}", $"{step + 1} of {Steps}"), 16, Dim); count.HorizontalAlignment = HorizontalAlignment.Right;
        stepFoot.Children.Add(step == 0 ? LinkOf(T("English", "Français"), () => { o.English = !o.English; Save(); Draw(); }) : LinkOf(T("Retour", "Back"), () => Go(step - 1)));
        stepFoot.Children.Add(count);
    }
    Brush? stagePaper;
    // The drawing gives way to what has to be read, and to a short window.
    void FitStage(bool moving)
    {
        if (stage == null) return;
        double height = Math.Max(120, Math.Min(step < 2 ? 452 : 340, (ActualHeight > 0 ? ActualHeight : Height) - 36 - (step < 2 ? 388 + (docked ? DockHeight : 0) : 488)));
        if (moving && Motion && stage.ActualHeight > 0) { stage.Height = stage.ActualHeight; stage.BeginAnimation(HeightProperty, Glide(height, 500)); }
        else { stage.BeginAnimation(HeightProperty, null); stage.Height = height; }
    }
    void Go(int next)
    {
        if (recording != null) Cancel();
        step = next; status.Text = ""; Draw(); FitStage(true);
        if (stage != null && step != 0) { stage.Tint = null; stage.Aim = step == 2 ? .1 : 1; }
        scene.Appear(); scroll.ScrollToTop();
        // The model included with HandsFree gets ready before the first dictation.
        if (step == 2) { Prepare(); Dispatcher.InvokeAsync(() => practice.Focus(), DispatcherPriority.Input); }
    }

    // Step 1. Only the level is used. The sound itself is neither kept nor written anywhere.
    WaveInEvent? ear;
    Hearing hearing = new();
    void MicStep()
    {
        scene = new("", "");
        var box = MicChoice(() => { Deafen(); Attend(); ShowHearing(); }); box.HorizontalAlignment = HorizontalAlignment.Left; box.Width = 300;
        scene.Add(box, 24); ShowHearing();
    }
    void ShowHearing()
    {
        var (title, text) = hearing.State switch
        {
            Hearing.Voice => (T("On t’entend bien.", "We hear you."), T("Ton micro est prêt.", "Your microphone is ready.")),
            Hearing.Nothing => (T("On n’entend rien.", "We can’t hear anything."), T("Choisis un autre micro, ou vérifie que Windows autorise les applications à l’utiliser.", "Choose another microphone, or check that Windows lets apps use it.")),
            Hearing.Faint => (T("On t’entend à peine.", "We can barely hear you."), T("Parle un peu plus fort, ou choisis un autre micro.", "Speak a little louder, or choose another microphone.")),
            _ => (T("Dis quelque chose.", "Say something."), T("Le trait bouge dès que ton micro t’entend. Rien n’est enregistré.", "The line moves as soon as your microphone hears you. Nothing is recorded."))
        };
        var next = BigButton(T("Continuer", "Continue"), () => Go(1));
        scene.Say(title, text, hearing.State == Hearing.Nothing ? [next, LinkOf(T("Réglages Windows du micro", "Windows microphone settings"), () => Open("ms-settings:privacy-microphone"))] : [next]);
    }
    // Opens the microphone while its step is on screen, and at no other time.
    void Attend()
    {
        bool wanted = page == SetupPage && step == 0 && IsVisible && WindowState != WindowState.Minimized && !isTest && !exiting;
        if (!wanted) { Deafen(); return; }
        if (ear != null) return;
        hearing = new(); if (scene.Parent != null) ShowHearing();
        try
        {
            WaveInEvent? mine = null;
            mine = ear = OpenMic(peak =>
            {
                if (ear != mine) return;
                string before = hearing.State; hearing.Add(peak);
                if (stage != null) stage.Aim = Math.Min(1, Math.Sqrt(peak * 2));
                if (hearing.State != before) ShowHearing();
            });
            if (stage != null) stage.Tint = Listening;
        }
        catch (Exception e) when (e is NAudio.MmException or IOException) { hearing.Fail(); ShowHearing(); }
    }
    void Deafen()
    {
        if (ear == null) return;
        var old = ear; ear = null; old.Dispose();
        if (stage != null) { stage.Tint = null; stage.Aim = 0; }
    }
    // Tells a voice from silence and from a steady noise, with the loudest sample of every 50 ms.
    internal sealed class Hearing
    {
        public const string Waiting = "", Voice = "voice", Faint = "faint", Nothing = "nothing";
        int heard, total; double floor = 1, loudest;
        public string State { get; private set; } = Waiting;
        public void Fail() => State = Nothing;
        public void Add(double peak)
        {
            total++; loudest = Math.Max(loudest, peak); if (peak > 0) floor = Math.Min(floor, peak);
            if (peak > .03 && peak > floor * 3) heard++;
            State = heard >= 8 ? Voice : total < 140 ? State : loudest < .001 ? Nothing : Faint;
        }
        public static void Check()
        {
            static string After(params (int Count, double Peak)[] parts)
            {
                var hearing = new Hearing();
                foreach (var (count, peak) in parts) for (int i = 0; i < count; i++) hearing.Add(peak);
                return hearing.State;
            }
            if (After((20, .002), (7, .2)) != Waiting || After((20, .002), (8, .2)) != Voice || After((200, .05)) != Faint || After((140, 0)) != Nothing || After((140, .0005)) != Nothing || After((140, 0), (5, .001), (8, .3)) != Voice)
                throw new Exception("Microphone step");
        }
    }

    // Step 2.
    void ModelStep()
    {
        if (cards == null) { scene = new(T("On regarde ton PC.", "Looking at your PC."), T("Quelques secondes pour trouver le modèle qui lui va.", "A few seconds to find the model that suits it.")); return; }
        var next = BigButton(T("Continuer", "Continue"), () => Go(2));
        if (queue.Count > 0)
        {
            scene = new(T("C’est en route.", "On its way."), queue[0].Model.Name + T(" se télécharge pendant que tu continues.", " downloads while you go on."), next);
            return;
        }
        void Take(Model m)
        {
            wanted = m;
            if (m.Installed) Adopt(m);
            // Without enough room on the disk, the reason is shown and the step stays.
            else { Download(m); if (queue.Count == 0) return; }
            Go(2);
        }
        var best = Suggested(MainLanguage); var light = hw.Recommend(cards.Length > 0, MainLanguage, 800L << 20); var included = Model.All[0];
        string language = Spoken.Name(MainLanguage, o.English); if (!o.English) language = language.ToLowerInvariant();
        string text = best == included ? T("Whisper Tiny, déjà installé, est celui qui convient à ce PC.", "Whisper Tiny, already installed, is the one that suits this PC.")
            : best.Name + (o.Speech == Spoken.Auto ? T(", le modèle conseillé pour ce PC.", ", the model we suggest for this PC.") : T($", le modèle le plus précis en {language} pour ce PC.", $", the most accurate model in {language} for this PC."))
                + (best.Installed ? T(" Il est déjà installé.", " It is already installed.") : Units(T($" {best.Size}, à télécharger une seule fois.", $" {best.Size}, downloaded once.")));
        var actions = new System.Collections.Generic.List<Button> { best.Installed ? BigButton(T("Continuer", "Continue"), () => Take(best)) : BigButton(T("Télécharger", "Download"), () => Take(best)) };
        if (light != best && light != included) actions.Add(LinkOf(T("Plus léger", "Lighter") + (light.Installed ? "" : $", {Units(light.Size)}"), () => Take(light)));
        if (best != included) actions.Add(LinkOf(T("Sans téléchargement", "No download"), () => Take(included)));
        scene = new(T("On a choisi pour toi.", "We picked one for you."), text, [.. actions]);
        string[] codes = [Spoken.Auto, .. Spoken.All.OrderBy(c => Spoken.Name(c, o.English), StringComparer.CurrentCulture)];
        var name = LabelOf(T("Je parle surtout", "I mostly speak")); name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new(0, 0, 14, 0);
        var box = Choice(name.Text, codes.Select(c => c == Spoken.Auto ? T("Plusieurs langues", "Several languages") : Spoken.Name(c, o.English)).ToArray(), Array.IndexOf(codes, o.Speech), i => { o.Speech = codes[i]; Dispatcher.InvokeAsync(Draw); });
        scene.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { name, box } }, 22);
    }
    Task? probing;
    Task Probe() => probing ??= Find();
    async Task Find()
    {
        try { cards = await Engine.Adapters(default); }
        catch (Exception) { cards = []; }
        if (page == SetupPage && step == 1) { Draw(); scene.Appear(); }
    }

    // Step 3. An ordinary dictation: same shortcut, same recording, same engine, written in this field like in any application.
    readonly TextBox practice = new() { Style = new Style(typeof(TextBox)), FocusVisualStyle = null, Background = Brushes.Transparent, Padding = new(0), BorderThickness = new(0), FontFamily = Serif, FontWeight = FontWeights.Medium, FontSize = 27, TextWrapping = TextWrapping.Wrap, MaxHeight = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly TextBlock ghost = new() { FontFamily = Serif, FontWeight = FontWeights.Medium, FontSize = 27, TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false, Margin = new(3, 4, 0, 0) };
    Border[] caps = [];
    string? said;
    bool Practicing => page == SetupPage && step == 2;
    // Like Handy, the first dictation waits for the chosen model: Whisper Tiny would undersell HandsFree.
    bool Waiting => wanted != null && !wanted.Installed && queue.Any(q => q.Model == wanted);
    void Adopt(Model m)
    {
        chosen = m;
        if (m == Active) return;
        engine.Dispose(); o.ModelId = m.Id;
        // Before the speed test, a graphics card is trusted as the suggestion did.
        if (o.Benchmark == null) o.Gpu = cards?.Length > 0;
        Save();
        if (Practicing) { Prepare(); ShowPractice(); SayTrial(); }
    }
    void PracticeStep()
    {
        practice.Foreground = practice.CaretBrush = Fg; practice.SelectionBrush = Tone("Focus");
        if (practice.Parent is Grid old) old.Children.Clear();
        ghost.Foreground = Dim; ghost.Text = T("Bonjour, ceci est ma première dictée.", "Hello, this is my first dictation.");
        AutomationProperties.SetName(practice, T("Ta première dictée", "Your first dictation"));
        scene = new("", ""); ShowPractice();
        if (trial.Parent is Border holder) holder.Child = null;
        scene.Add(Ruled(new Grid { MinHeight = 50, Children = { ghost, practice } }, new(0, 16, 0, 0)), 22);
        scene.Add(trial, 6); SayTrial();
    }
    // The first dictation must not be mistaken for the best HandsFree can do.
    readonly TextBlock trial = new() { FontSize = 16, TextWrapping = TextWrapping.Wrap };
    void SayTrial()
    {
        trial.Visibility = Active == Model.All[0] && !Waiting ? Visibility.Visible : Visibility.Collapsed; trial.Foreground = Dim; trial.Inlines.Clear();
        trial.Inlines.Add(new System.Windows.Documents.Run(T("Essai avec Whisper Tiny", "Trial with Whisper Tiny")) { FontWeight = FontWeights.SemiBold, Foreground = Fg });
        trial.Inlines.Add(T(", le petit modèle fourni. ", ", the small included model. ")
            + (wanted == null || wanted == Model.All[0] || !wanted.Installed && queue.All(q => q.Model != wanted) ? T("Des modèles plus précis t’attendent dans la page Modèles.", "More accurate models are waiting on the Models page.")
            : wanted.Installed ? wanted.Name + T(", bien plus précis, est prêt et prendra le relais à la fin.", ", much more accurate, is ready and takes over at the end.")
            : wanted.Name + T(", bien plus précis, prendra le relais une fois téléchargé.", ", much more accurate, takes over once downloaded.")));
    }
    void ShowPractice()
    {
        var next = BigButton(T("Continuer", "Continue"), () => Go(3)); next.IsDefault = said is { Length: > 0 };
        var skip = LinkOf(T("Passer", "Skip"), () => Go(3));
        if (Waiting) { scene.Say(T("On prépare ", "Getting ") + wanted!.Name + T(".", " ready."), T("Ton premier essai se fera avec lui. Le téléchargement avance en bas de la fenêtre.", "Your first dictation will use it. The download is shown at the bottom of the window."), skip); return; }
        if (hotkey == 0) { scene.Say(T("À toi.", "Your turn."), T("Une autre application utilise déjà ce raccourci. Tu pourras le changer dans Réglages.", "Another app already uses this shortcut. You can change it in Settings."), next); return; }
        if (said is { Length: > 0 }) { scene.Say(T("C’est tout.", "That’s it."), T("Ça marche pareil dans toutes tes applications, là où se trouve ton curseur.", "It works the same in every app, wherever your cursor is."), next); return; }
        var keys = Keys(); caps = keys.Children.OfType<Border>().ToArray();
        foreach (var cap in caps) { cap.Padding = new(20, 11, 20, 12); cap.CornerRadius = new(11); cap.BorderThickness = new(0, 0, 0, 3); ((TextBlock)cap.Child).FontSize = 21; }
        bool hold = o.Mode == 0;
        if (recording != null) scene.Say(T("On t’écoute.", "Listening."), hold ? T("Lis la phrase, puis relâche.", "Read the sentence, then release.")
            : gripped ? T("Pas besoin de maintenir. Lis la phrase, puis appuie une fois pour finir.", "No need to hold. Read the sentence, then press once to end.") : T("Lis la phrase, puis appuie à nouveau.", "Read the sentence, then press again."), skip);
        else scene.Say(T("À toi.", "Your turn."), (said == null ? "" : T("On n’a rien entendu. ", "We heard nothing. "))
            + (hold ? T("Maintiens ces touches, lis la phrase, relâche.", "Hold these keys, read the sentence, release.") : T("Appuie une fois sur ces touches, lis la phrase, puis appuie à nouveau.", "Press these keys once, read the sentence, then press again.")), skip);
        ((Panel)skip.Parent).Children.Insert(0, keys); keys.Margin = new(0, 0, 28, 0);
        ShowKeys();
    }
    void ShowKeys()
    {
        for (int i = 0; i < caps.Length; i++)
        {
            string key = o.Shortcut.Split('+')[i].Trim();
            bool down = hotkey != 0 && Desktop.Down(hotkey) && recording != null || (key switch { "Ctrl" => Keyboard.Modifiers.HasFlag(ModifierKeys.Control), "Alt" => Keyboard.Modifiers.HasFlag(ModifierKeys.Alt), "Shift" => Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), "Windows" => Keyboard.Modifiers.HasFlag(ModifierKeys.Windows), _ => false });
            caps[i].Background = down ? Fg : Soft; caps[i].BorderBrush = down ? Fg : Rule; ((TextBlock)caps[i].Child).Foreground = down ? Bg : Fg;
        }
    }
    // Releasing Alt would open the window menu, and the text would go there.
    void PracticeKey(object sender, KeyEventArgs e)
    {
        if (!Practicing) return;
        ShowKeys();
        if (e.Key == Key.System && e.SystemKey is Key.LeftAlt or Key.RightAlt) e.Handled = true;
    }
    void StartPractice()
    {
        if (Waiting) return;
        practice.Clear(); practice.Focus(); status.Text = "";
        Start();
        // Without a microphone, the reason is already shown below.
        if (recording != null && stage != null) stage.Tint = Listening;
        ShowPractice();
    }
    // `left` is a text that could not be typed, for example because the window lost the focus.
    void EndPractice(string? text, string left)
    {
        if (left.Length > 0) { practice.Text = left; status.Text = ""; }
        // Typed while another window had just been in front.
        else if (text != null) Dispatcher.InvokeAsync(() => { if (practice.Text.Length == 0) practice.Text = text; }, DispatcherPriority.Background);
        said = text ?? left;
        if (stage != null) { stage.Tint = null; stage.Aim = .1; }
        ShowPractice();
    }

    // Step 4.
    void LastStep()
    {
        scene = new(T("HandsFree est prêt.", "HandsFree is ready."), T("Il reste près de l’horloge, même fenêtre fermée. Ton raccourci marche partout.", "It stays near the clock, even with the window closed. Your shortcut works everywhere."), BigButton(T("Terminer", "Finish"), EndSetup));
        var choices = new StackPanel { MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left, Width = 640 };
        (into, var before) = (choices, into);
        Check(T("Démarrer avec Windows", "Start with Windows"), starts, b => starts = b);
        if (!Store.Packaged) Check(T("Mettre à jour automatiquement", "Update automatically"), o.Updates, b => o.Updates = b);
        into = before;
        scene.Add(Ruled(choices, new(0, 12, 0, 0)), 18);
    }
    void EndSetup()
    {
        try { StartWithWindows(starts); } catch (Exception e) { Error(e); }
        // Until the speed test, a graphics card is trusted as the suggestion did.
        if (o.Benchmark == null) o.Gpu = cards?.Length > 0;
        o.Configured = o.SkippedTest = true; Save(); Navigate(0); Bind();
        if (chosen != null && chosen != Active) Choose(chosen); else Prepare();
    }
    void CheckSetup()
    {
        (int before, var known, string language) = (step, cards, o.Speech!);
        for (step = 0; step < Steps; step++)
        {
            cards = step == 1 ? [] : null; Draw(); UpdateLayout();
            if (Environment.GetEnvironmentVariable("HF_SHOTS") is string shots) Shot(Path.Combine(shots, $"{(o.English ? "en" : "fr")}-setup-{step + 1}.png"));
            if (side.Visibility == Visibility.Visible || ear != null || scene.Parent != pages || scroll.ExtentHeight > scroll.ViewportHeight + 1) throw new Exception($"First launch, step {step + 1}: {scroll.ExtentHeight} for {scroll.ViewportHeight}");
        }
        step = 2; said = null; Draw(); EndPractice(null, "Bonjour"); if (practice.Text != "Bonjour" || said != "Bonjour" || ghost.IsVisible) throw new Exception("First dictation kept");
        practice.Clear(); EndPractice(null, ""); if (said != "" || ghost.Visibility != Visibility.Visible) throw new Exception("First dictation empty");
        string Trial() { SayTrial(); return string.Concat(trial.Inlines.OfType<System.Windows.Documents.Run>().Select(r => r.Text)); }
        var other = Model.All.First(m => !m.Installed); wanted = null; string none = Trial(); wanted = other; if (Trial() != none) throw new Exception("Trial, cancelled download");
        queue.Add((other, Active.Id)); if (!Trial().Contains(other.Name)) throw new Exception("Trial, download");
        if (!Waiting || trial.Visibility == Visibility.Visible) throw new Exception("First dictation waits for the chosen model");
        StartPractice(); if (recording != null) throw new Exception("First dictation started before the model");
        queue.Clear(); wanted = null; if (Waiting) throw new Exception("Waiting without a download");
        said = null; (step, cards, o.Speech) = (before, known, language);
    }
}
