using Microsoft.Win32;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Automation;

record Measurement(string Name, string Backend, long Ms, long Ram, long? Vram, double? Error, string Transcript)
{
    public const string Reference = "And so my fellow Americans ask not what your country can do for you ask what you can do for your country";
    public static double? WordError(string reference, string actual)
    {
        static string[] Words(string value) => Regex.Matches(value.Normalize().ToLowerInvariant(), @"[\p{L}\d]+").Select(m => m.Value).ToArray();
        var expected = Words(reference);
        if (expected.Length == 0) return null;
        var observed = Words(actual);
        int[] row = Enumerable.Range(0, observed.Length + 1).ToArray();
        for (int i = 1; i <= expected.Length; i++)
        {
            int diagonal = row[0]; row[0] = i;
            for (int j = 1; j <= observed.Length; j++)
            {
                int old = row[j];
                row[j] = expected[i - 1] == observed[j - 1] ? diagonal : 1 + Math.Min(diagonal, Math.Min(old, row[j - 1]));
                diagonal = old;
            }
        }
        return (double)row[^1] / expected.Length;
    }
    public static void Check()
    {
        if (WordError("L'été, ici !", "L’été ici") != 0 || WordError("one two", "one") != .5 ||
           WordError("a", "b") != 1 || WordError("a", "a b") != 1 || WordError("", "test") != null)
            throw new InvalidDataException("WER");
    }
}

partial class MainWindow
{
    string? comparisonFile;
    string reference = Measurement.Reference;
    readonly List<Measurement> scores = new();
    readonly List<string> failures = new();
    bool sortErrors;
    // The bundled clip is in English.
    Model[] Compared() => Model.All.Where(m => m.Installed && (comparisonFile != null || Spoken.Match(m, "en") != null)).ToArray();
    void ComparisonPage()
    {
        var available = Compared().Length;
        pages.Children.Add(LabelOf(T("Même extrait pour chaque modèle installé. Trois passages après préchauffage, sans correction du texte.",
            "One clip for every installed model. Three timed runs after warm-up, without text corrections."), 14, Muted));
        var input = Card();
        input.Children.Add(LabelOf(comparisonFile == null ? T("Extrait anglais fourni   ·   11 s", "Bundled English clip   ·   11 s") : Path.GetFileName(comparisonFile), 19));
        var controls = new WrapPanel();
        controls.Children.Add(ButtonOf(T("Choisir un WAV", "Choose WAV"), () =>
        {
            var picker = new OpenFileDialog { Filter = "WAV (*.wav)|*.wav" };
            if (picker.ShowDialog(this) != true) return;
            try { Engine.Sample(picker.FileName); }
            catch (Exception) { status.Text = T("WAV PCM mono 16 bits, 16 kHz, de 1 à 30 secondes requis.", "Use 1–30 seconds of mono 16-bit PCM WAV at 16 kHz."); return; }
            comparisonFile = picker.FileName; reference = ""; scores.Clear(); failures.Clear(); Draw();
        }, true));
        if (comparisonFile != null) controls.Children.Add(ButtonOf(T("Extrait fourni", "Bundled clip"), () =>
        {
            comparisonFile = null; reference = Measurement.Reference; scores.Clear(); failures.Clear(); Draw();
        }, true));
        input.Children.Add(controls);
        var caption = T("Transcription de référence pour le taux d’erreur (facultatif)", "Reference transcript for word error rate (optional)");
        input.Children.Add(LabelOf(caption, 14, Muted));
        var box = Input(caption, reference, 2500, true);
        input.Children.Add(box);
        var results = new StackPanel();
        box.TextChanged += (_, _) =>
        {
            reference = box.Text;
            for (int i = 0; i < scores.Count; i++) scores[i] = scores[i] with { Error = Measurement.WordError(reference, scores[i].Transcript) };
            RenderScores(results);
        };
        Row(ButtonOf(T("Comparer", "Compare") + $"   ·   {available} " + (available == 1 ? T("modèle", "model") : T("modèles", "models")), async () => await Compare()),
            ButtonOf(sortErrors ? T("Trier par temps", "Sort by time") : T("Trier par erreur", "Sort by errors"), () => { sortErrors = !sortErrors; Draw(); }, true));
        pages.Children.Add(results); RenderScores(results);
        if (scores.Count == 0) pages.Children.Add(LabelOf(T("Le test utilise le CPU et la carte graphique Vulkan quand le modèle le permet. Le fichier et le texte restent en mémoire.",
            "Tests the CPU, and the Vulkan graphics card when the model allows it. Audio and text stay in memory."), 14, Muted));
    }
    void RenderScores(StackPanel panel)
    {
        panel.Children.Clear();
        if (scores.Count > 0)
        {
            panel.Children.Add(LabelOf(T("Temps médian   ·   plus court = plus rapide", "Median time   ·   shorter is faster"), 19));
            panel.Children.Add(LabelOf(T("Le taux d’erreur compare les mots de cet extrait en ignorant la casse et la ponctuation. Un score faible est préférable.",
                "Word error rate ignores case and punctuation on this clip. Lower is better."), 14, Muted));
            var max = Math.Max(1, scores.Max(m => m.Ms));
            foreach (var m in scores.OrderBy(m => sortErrors ? m.Error ?? double.MaxValue : m.Ms).ThenBy(m => m.Ms))
            {
                var line = new DockPanel();
                string value = $"{m.Ms:N0} ms   ·   " + (m.Error.HasValue ? $"{m.Error:P1} " + T("d’erreur", "WER") : "—");
                var label = LabelOf(value, 14, Highlight); DockPanel.SetDock(label, Dock.Right); line.Children.Add(label);
                line.Children.Add(LabelOf(m.Name + "   /   " + m.Backend, 15));
                panel.Children.Add(line);
                var bar = new ProgressBar { Maximum = max, Value = m.Ms, Height = 7, Foreground = Highlight, Background = dark ? Ink : ColorOf("#D7E5E3"), BorderThickness = new(0) };
                AutomationProperties.SetName(bar, m.Name + " " + m.Backend + " " + value); panel.Children.Add(bar);
                string memory = $"{m.Ram >> 20} MiB RAM" + (m.Vram is long v ? $"   ·   {v >> 20} MiB VRAM" : "");
                panel.Children.Add(new Expander
                {
                    Foreground = Muted,
                    Header = memory + "   ·   " + T("Voir le texte", "Show transcript"),
                    Content = LabelOf(m.Transcript, 14),
                    Margin = new(0, 5, 0, 9),
                    FontSize = 13
                });
            }
        }
        foreach (string error in failures) panel.Children.Add(LabelOf(error, 14));
    }

    async Task Compare()
    {
        if (busy) return;
        Begin(T("Préparation du test…", "Preparing tests…"));
        var token = work!.Token;
        scores.Clear(); failures.Clear();
        engine.Dispose();
        try
        {
            var sample = Engine.Sample(comparisonFile ?? "jfk.wav");
            var cards = await Engine.Adapters(token);
            engine.Device = o.Device < cards.Length ? o.Device : 0;
            foreach (var model in Compared())
            {
                foreach (bool gpu in new[] { false, true })
                {
                    if (gpu && (cards.Length == 0 || model.CpuOnly)) continue;
                    string backend = gpu ? "Vulkan" : "CPU";
                    string name = model.Name + (model.Old && model != Model.All[0] ? T(" (ancien moteur)", " (old engine)") : "");
                    try
                    {
                        var trials = new List<Result>();
                        for (int i = 0; i <= 3; i++)
                        {
                            token.ThrowIfCancellationRequested();
                            status.Text = $"{name}   ·   {backend}   ·   " + (i == 0 ? T("Préchauffage", "Warm-up") : $"{i}/3");
                            var result = await engine.Run(model.FileName, gpu, comparisonFile == null ? "en" : Spoken.Match(model, o.Speech!) == null ? Spoken.Auto : o.Speech!, sample, token, flow: Flow.Measure);
                            if (i > 0) trials.Add(result);
                        }
                        var median = trials.OrderBy(t => t.Ms).ElementAt(1);
                        scores.Add(new(name, backend, median.Ms, median.Memory, median.Dedicated, Measurement.WordError(reference, median.Text), median.Text));
                    }
                    catch (Exception e) when (!token.IsCancellationRequested) { failures.Add(name + " · " + backend + " — " + e.Message); }
                    finally { engine.Dispose(); }
                }
            }
            status.Text = T("Comparaison terminée", "Comparison complete");
        }
        catch (OperationCanceledException) { status.Text = T("Test annulé", "Test cancelled"); }
        catch (Exception e) { Error(e); }
        finally { Finish(); Prepare(); if (!exiting) Draw(); }
    }

}
