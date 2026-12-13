using System.Collections.Generic;
using System.Windows.Automation;
using Microsoft.Win32;

partial class MainWindow
{
    string search = "", spokenFilter = "";
    bool others;
    StackPanel? modelList;
    // The language used for advice and published error rates.
    string MainLanguage => o.Speech is { } code && code != Spoken.Auto ? code : System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName is var local && Spoken.All.Contains(local) ? local : "en";

    void ModelsPage()
    {
        pages.Children.Add(LabelOf(T("Téléchargement depuis Hugging Face, puis utilisation hors ligne. Chaque fichier est vérifié.",
            "Downloaded from Hugging Face, then used offline. Every file is verified."), 14, Muted));
        var list = modelList = new StackPanel();
        string caption = T("Rechercher un modèle ou une langue", "Search for a model or a language");
        pages.Children.Add(LabelOf(caption, 14));
        var box = Input(caption, search, 60);
        box.TextChanged += (_, _) => { search = box.Text; RenderModels(list); };
        pages.Children.Add(box);
        string[] codes = ["", .. Spoken.All.OrderBy(c => Spoken.Name(c, o.English), StringComparer.CurrentCulture)];
        Select(T("Langue", "Language"), codes.Select(c => c == "" ? T("Toutes", "All") : Spoken.Name(c, o.English)).ToArray(), Array.IndexOf(codes, spokenFilter), i => { spokenFilter = codes[i]; RenderModels(list); });
        pages.Children.Add(list);
        RenderModels(list);
    }

    // Before the first speed test, a card that answers is assumed to be faster than the processor.
    Model Suggested(string language) => hw.Recommend(o.Gpu || (o.Benchmark == null && cards?.Length > 0), language, o.SizeLimit);
    Model[] Found()
    {
        string wanted = search.Trim();
        bool Matches(Model m) => wanted.Length == 0 || m.Name.Contains(wanted, StringComparison.CurrentCultureIgnoreCase)
            || m.Languages.Any(l => Spoken.Name(Spoken.Short(l), o.English).StartsWith(wanted, StringComparison.CurrentCultureIgnoreCase));
        return Model.All.Where(m => (!m.Old || m.Installed) && (spokenFilter == "" || Spoken.Match(m, spokenFilter) != null) && Matches(m)).ToArray();
    }
    void RenderModels(StackPanel list)
    {
        list.Children.Clear();
        string typed = search.Trim();
        string language = spokenFilter != "" ? spokenFilter : (typed.Length > 2 ? Spoken.All.FirstOrDefault(c => Spoken.Name(c, o.English).StartsWith(typed, StringComparison.CurrentCultureIgnoreCase)) : null) ?? MainLanguage;
        var best = Suggested(language);
        var found = Found();
        double Wrong(Model m) => language == MainLanguage && spokenFilter == "" ? 0 : m.Errors.TryGetValue(language, out double error) ? error : 999;
        void Section(string title, IEnumerable<Model> models)
        {
            var items = models.ToArray();
            if (items.Length == 0) return;
            list.Children.Add(LabelOf($"{title}   ·   {items.Length}", 19));
            foreach (var m in items) list.Children.Add(ModelCard(m, language, m == best));
        }
        Section(T("Sur ce PC", "On this PC"), found.Where(m => m.Installed).OrderByDescending(m => m == Active));
        var available = found.Where(m => !m.Installed).OrderByDescending(m => queue.Any(q => q.Model == m)).ThenByDescending(m => m == best).ThenBy(Wrong).ToArray();
        Section(T("Meilleurs modèles", "Best models"), available.Where(m => m.Featured));
        var rest = available.Where(m => !m.Featured).ToArray();
        if (rest.Length > 0)
        {
            // Someone who searches expects every match, so the extra models are folded only while browsing.
            bool open = others || search.Trim().Length > 0;
            if (open) Section(T("Autres modèles", "Other models"), rest);
            else list.Children.Add(ButtonOf(T("Afficher les autres modèles", "Show other models") + $"   ·   {rest.Length}", () => { others = true; RenderModels(list); }, true));
        }
        if (found.Length == 0) list.Children.Add(LabelOf(T("Aucun modèle trouvé. Essaie un autre nom ou une autre langue.", "No model found. Try another name or language."), 15, Muted));
        else list.Children.Add(LabelOf(T("Taux d’erreur et vitesses publiés par le projet Handy, mesurés sur un portable Ryzen 4750U et ajustés si tu as une carte graphique dédiée. Le bouton de test de l’accueil mesure ton PC.",
            "Error rates and speeds published by the Handy project, measured on a Ryzen 4750U laptop and adjusted for a dedicated graphics card. The test button on the home page measures your PC."), 13, Muted));
    }
    Border ModelCard(Model m, string language, bool best)
    {
        var body = new StackPanel();
        var actions = new WrapPanel { VerticalAlignment = VerticalAlignment.Top };
        var header = new DockPanel();
        DockPanel.SetDock(actions, Dock.Right); header.Children.Add(actions);
        header.Children.Add(LabelOf(m.Name + (best ? T("   ·   Recommandé", "   ·   Suggested") : ""), 17, Highlight));
        body.Children.Add(header);
        void Add(string text, string about, Action run, bool dark = false)
        {
            var button = ButtonOf(text, run, dark);
            AutomationProperties.SetName(button, about + " " + m.Name); actions.Children.Add(button);
        }
        if (m == Active) actions.Children.Add(LabelOf(T("✓  Actif", "✓  Active"), 15, Highlight));
        else if (m.Installed)
        {
            Add(T("Activer", "Use"), T("Activer", "Use"), () => Choose(m));
            if (m != Model.All[0]) Add(T("Supprimer", "Delete"), T("Supprimer", "Delete"), () =>
            {
                if (MessageBox.Show(m + " ?", T("Supprimer", "Delete"), MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    try { m.Delete(); Draw(); } catch (Exception e) { Error(e); }
            }, true);
        }
        else if (queue.FindIndex(q => q.Model == m) is >= 0 and var place)
        {
            actions.Children.Add(LabelOf(place == 0 ? T("Téléchargement…   ", "Downloading…   ") : T("En attente   ", "Waiting   "), 15, Highlight));
            Add(place == 0 ? "Pause" : T("Retirer", "Remove"), place == 0 ? T("Mettre en pause", "Pause") : T("Retirer de la file", "Remove from the queue"), () => Unqueue(m), true);
        }
        else if (m.PartialBytes > 0)
        {
            Add(T("Reprendre", "Resume") + $"   ·   {100 * m.PartialBytes / m.Bytes} %", T("Reprendre", "Resume"), () => Download(m));
            Add(T("Supprimer", "Delete"), T("Supprimer le téléchargement de", "Delete the download of"), () => { try { m.Delete(); } catch (Exception e) { Error(e); } Refresh(); }, true);
        }
        else
        {
            Add(T("Télécharger", "Download"), T("Télécharger", "Download"), () => Download(m));
            Add(T("Importer", "Import"), T("Importer le fichier de", "Import the file of"), async () =>
            {
                var dialog = new OpenFileDialog { Filter = $"{m.Name} (*.gguf)|*.gguf", FileName = m.Id };
                if (dialog.ShowDialog() == true) await Import(m, dialog.FileName);
            }, true);
        }
        string text = T(m.French, m.English);
        if (m.Old && m != Model.All[0]) text += T(" Une version plus rapide est disponible.", " A faster version is available.");
        if (text.Length > 0) body.Children.Add(LabelOf(text, 14));
        string[] known = m.Languages.Select(Spoken.Short).Distinct().ToArray();
        string facts = m.Size + "   ·   " + (known.Length <= 4 ? string.Join(", ", known.Select(c => Spoken.Name(c, o.English))) : known.Length + " " + T("langues", "languages"));
        if (m.Errors.TryGetValue(language, out double error)) facts += "   ·   " + (error / 100).ToString("P1", System.Globalization.CultureInfo.GetCultureInfo(o.English ? "en" : "fr")) + " " + T("d’erreurs en ", "errors in ") + (o.English ? Spoken.Name(language, true) : Spoken.Name(language, false).ToLowerInvariant());
        if (m.Streams) facts += "   ·   " + T("texte en continu", "continuous text");
        if (m.Old && m != Model.All[0]) facts += "   ·   " + T("ancien moteur", "old engine");
        body.Children.Add(LabelOf(facts, 13, Muted));
        // A dedicated card is at least five times faster than the integrated one of the reference laptop.
        string Pace(double speed) => speed >= 10 ? T("rapide", "fast") : speed >= 4 ? T("moyen", "medium") : T("lent", "slow");
        string speeds = (m.Cpu > 0 ? T("Processeur : ", "CPU: ") + Pace(m.Cpu) : "") + (m.Gpu > 0 ? T("   ·   Carte graphique : ", "   ·   Graphics card: ") + Pace(m.Gpu * (hw.Vram >= 6 ? 5 : 1)) : "");
        var details = LabelOf(speeds + (speeds == "" ? "" : "   ·   "), 13, Muted);
        var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(m.License)) { Foreground = Highlight };
        AutomationProperties.SetName(link, T("Licence et page du modèle ", "License and page of ") + m.Name);
        link.Click += (_, _) => Open(m.Page);
        details.Inlines.Add(link);
        body.Children.Add(details);
        return new Border
        {
            Child = body,
            Background = CardColor,
            BorderBrush = m == Active ? Highlight : dark ? ColorOf("#334156") : ColorOf("#DBE5E3"),
            BorderThickness = new(m == Active ? 2 : 1),
            Padding = new(18, 8, 18, 4),
            CornerRadius = new(15),
            Margin = new(0, 5, 0, 6)
        };
    }
}
