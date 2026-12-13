using System.Collections.Generic;
using System.Windows.Automation;
using Microsoft.Win32;

partial class MainWindow
{
    string search = "", spokenFilter = "";
    bool others;
    StackPanel? modelList;
    readonly HashSet<string> unfolded = new();
    // The language used for advice and published error rates.
    string MainLanguage => o.Speech is { } code && code != Spoken.Auto ? code : System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName is var local && Spoken.All.Contains(local) ? local : "en";

    void ModelsPage()
    {
        Heading(T("Modèles", "Models"));
        var list = modelList = new StackPanel { Margin = new(0, 10, 0, 0) };
        var tools = Columns(Fill, new(10), GridLength.Auto);
        var box = At(tools, 0, Input(T("Nom du modèle ou langue", "Model name or language"), search, 60));
        box.Tag = AutomationProperties.GetName(box);
        box.TextChanged += (_, _) => { search = box.Text; RenderModels(list); };
        string[] codes = ["", .. Spoken.All.OrderBy(c => Spoken.Name(c, o.English), StringComparer.CurrentCulture)];
        At(tools, 2, Choice(T("Langue", "Language"), codes.Select(c => c == "" ? T("Toutes les langues", "All languages") : Spoken.Name(c, o.English)).ToArray(), Array.IndexOf(codes, spokenFilter), i => { spokenFilter = codes[i]; RenderModels(list); }, 210));
        Put(tools); Put(list);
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
            var heading = LabelOf(title, 21); heading.Margin = new(0, 22, 0, 8); list.Children.Add(heading);
            foreach (var m in items) list.Children.Add(ModelRow(m, language));
        }
        // The advice comes first, once. The active model is already in use.
        bool lead = best != Active && found.Contains(best);
        if (lead) list.Children.Add(ModelRow(best, language, true));
        if (lead) found = found.Where(m => m != best).ToArray();
        Section(T("Sur ce PC", "On this PC"), found.Where(m => m.Installed).OrderByDescending(m => m == Active));
        var available = found.Where(m => !m.Installed).OrderByDescending(m => queue.Any(q => q.Model == m)).ThenBy(Wrong).ToArray();
        Section(T("Meilleurs modèles", "Best models"), available.Where(m => m.Featured));
        var rest = available.Where(m => !m.Featured).ToArray();
        if (rest.Length > 0)
        {
            // Someone who searches expects every match, so the extra models are folded only while browsing.
            bool open = others || search.Trim().Length > 0;
            if (open) Section(T("Autres modèles", "Other models"), rest);
            else { var more = LinkOf(T("Voir les autres modèles", "Show the other models") + $" ({rest.Length})", () => { others = true; RenderModels(list); }); more.Margin = new(-4, 14, 0, 0); list.Children.Add(more); }
        }
        if (found.Length == 0 && !lead) list.Children.Add(LabelOf(T("Aucun modèle trouvé. Essaie un autre nom ou une autre langue.", "No model found. Try another name or language."), 17, Dim));
        else
        {
            var compare = LinkOf(T("Comparer les modèles installés", "Compare the installed models"), () => Navigate(5)); compare.Margin = new(-4, 6, 0, 10); list.Children.Add(compare);
            list.Children.Add(Hint(T("Téléchargement depuis Hugging Face, puis utilisation hors ligne. Chaque fichier est vérifié. Taux d’erreur et vitesses publiés par le projet Handy, mesurés sur un portable Ryzen 4750U et ajustés si tu as une carte graphique dédiée. « Mesurer », sur l’accueil, teste ton PC.",
                "Downloaded from Hugging Face, then used offline. Every file is verified. Error rates and speeds published by the Handy project, measured on a Ryzen 4750U laptop and adjusted for a dedicated graphics card. Measure, on the home page, tests your PC.")));
        }
    }
    WrapPanel ModelActions(Model m, bool lead)
    {
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        void Add(Button button, string about)
        {
            button.Margin = new(8, 0, 0, 0); button.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(button, about + " " + m.Name); actions.Children.Add(button);
        }
        void Note(string text) { var note = LabelOf(text, 16, Dim); note.VerticalAlignment = VerticalAlignment.Center; actions.Children.Add(note); }
        void Delete(string about, bool ask) => Add(LinkOf(T("Supprimer", "Delete"), () =>
        {
            if (ask && MessageBox.Show(m.Name + " ?", T("Supprimer", "Delete"), MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            try { m.Delete(); } catch (Exception e) { Error(e); }
            Refresh();
        }), about);
        if (m == Active) Note(T("Utilisé", "In use"));
        else if (m.Installed)
        {
            if (m != Model.All[0]) Delete(T("Supprimer", "Delete"), true);
            Add(ButtonOf(T("Activer", "Use"), () => Choose(m), !lead), T("Activer", "Use"));
        }
        else if (queue.FindIndex(q => q.Model == m) is >= 0 and var place)
        {
            if (place > 0) { Note(T("En attente", "Waiting")); Add(ButtonOf(T("Retirer", "Remove"), () => { queue.RemoveAll(q => q.Model == m); DrawTransfer(); Refresh(); }, true), T("Retirer de la file", "Remove from the queue")); }
            else { Note(paused ? T("En pause", "Paused") : T("En cours", "Downloading")); Add(ButtonOf(paused ? T("Reprendre", "Resume") : "Pause", TogglePause, true), paused ? T("Reprendre", "Resume") : T("Mettre en pause", "Pause")); }
        }
        else if (m.PartialBytes > 0)
        {
            Delete(T("Supprimer le téléchargement de", "Delete the download of"), false);
            Add(ButtonOf(T("Reprendre", "Resume") + $" ({100 * m.PartialBytes / m.Bytes} %)", () => Download(m), !lead), T("Reprendre", "Resume"));
        }
        else Add(ButtonOf(T("Installer", "Install"), () => Download(m), !lead), T("Installer", "Install"));
        return actions;
    }
    Border ModelRow(Model m, string language, bool lead = false)
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo(o.English ? "en" : "fr");
        string wrong = m.Errors.TryGetValue(language, out double error) ? (error / 100).ToString("P1", culture) + " " + T("d’erreurs", "errors") : "";
        string about = T(m.French, m.English);
        if (m.Old && m != Model.All[0]) about += T(" Une version plus rapide est disponible.", " A faster version is available.");
        var grid = Columns(Fill, lead ? new(0) : new(126), lead ? new(0) : new(88), GridLength.Auto, new(42)); grid.ColumnDefinitions[3].MinWidth = lead ? 0 : 190;
        var words = At(grid, 0, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 16, 0) });
        var name = LabelOf(m.Name, lead ? 27 : 17); if (!lead) { name.FontWeight = FontWeights.SemiBold; name.Margin = new(0, 1, 0, 0); }
        words.Children.Add(name);
        if (lead) about = T("Conseillé pour ce PC. ", "Best for this PC. ") + about + " " + Units(m.Size) + (wrong == "" ? "" : ", " + wrong) + ".";
        if (about.Length > 0) { var text = LabelOf(about, lead ? 17 : 16, Dim); text.Margin = new(0, 0, 0, 2); words.Children.Add(text); }
        if (!lead)
        {
            At(grid, 1, LabelOf(wrong, 16, Dim)).VerticalAlignment = VerticalAlignment.Center;
            At(grid, 2, LabelOf(Units(m.Size), 16, Dim)).VerticalAlignment = VerticalAlignment.Center;
        }
        At(grid, 3, ModelActions(m, lead));
        if (!lead)
        {
            // In a small window the figures go under the name, which needs the room.
            var figures = LabelOf((wrong == "" ? "" : wrong + ", ") + Units(m.Size), 16, Dim); figures.Margin = new(0, 0, 0, 2); figures.Visibility = Visibility.Collapsed; words.Children.Add(figures);
            grid.SizeChanged += (_, e) =>
            {
                bool narrow = e.NewSize.Width < 680;
                if (narrow == (figures.Visibility == Visibility.Visible)) return;
                figures.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
                foreach (UIElement cell in grid.Children) if (Grid.GetColumn(cell) is 1 or 2) cell.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
                grid.ColumnDefinitions[1].Width = new(narrow ? 0 : 126); grid.ColumnDefinitions[2].Width = new(narrow ? 0 : 88); grid.ColumnDefinitions[3].MinWidth = narrow ? 0 : 190;
            };
        }

        var details = new StackPanel { Margin = new(0, 6, 0, 4) }; var fold = new Border { Child = details };
        string[] known = m.Languages.Select(Spoken.Short).Distinct().Select(c => Spoken.Name(c, o.English)).ToArray();
        details.Children.Add(LabelOf((known.Length == 1 ? T("Langue : ", "Language: ") : $"{known.Length} " + T("langues : ", "languages: ")) + string.Join(", ", known.Take(30)) + (known.Length > 30 ? "…" : ""), 15, Dim));
        // A dedicated card is at least five times faster than the integrated one of the reference laptop.
        string Pace(double speed) => speed >= 10 ? T("rapide", "fast") : speed >= 4 ? T("moyen", "medium") : T("lent", "slow");
        var facts = new List<string>();
        if (m.Cpu > 0) facts.Add(T("processeur : ", "processor: ") + Pace(m.Cpu));
        if (m.Gpu > 0) facts.Add(T("carte graphique : ", "graphics card: ") + Pace(m.Gpu * (hw.Vram >= 6 ? 5 : 1)));
        if (m.Streams) facts.Add(T("texte en continu", "continuous text"));
        if (m.Old && m != Model.All[0]) facts.Add(T("ancien moteur", "old engine"));
        if (wrong != "") facts.Add(T("erreurs mesurées en ", "errors measured in ") + (o.English ? Spoken.Name(language, true) : Spoken.Name(language, false).ToLowerInvariant()));
        if (facts.Count > 0) { string line = string.Join(", ", facts); details.Children.Add(LabelOf(char.ToUpper(line[0], culture) + line[1..], 15, Dim)); }
        var links = new WrapPanel { Margin = new(0, 2, 0, 0) };
        var license = LinkOf(T("Licence ", "License ") + m.License, () => Open(m.Page));
        AutomationProperties.SetName(license, T("Licence et page du modèle ", "License and page of ") + m.Name); links.Children.Add(license);
        if (!m.Installed && m.PartialBytes == 0 && !queue.Any(q => q.Model == m))
        {
            var import = LinkOf(T("Importer un fichier déjà téléchargé", "Import a file you already have"), async () =>
            {
                var dialog = new OpenFileDialog { Filter = $"{m.Name} (*.gguf)|*.gguf", FileName = m.Id };
                if (dialog.ShowDialog() == true) await Import(m, dialog.FileName);
            });
            AutomationProperties.SetName(import, T("Importer le fichier de ", "Import the file of ") + m.Name); links.Children.Add(import);
        }
        details.Children.Add(links);
        var arrow = IconOf(Arrow, 20, 1.8); arrow.RenderTransformOrigin = new(.5, .5); var turn = new RotateTransform(); arrow.RenderTransform = turn;
        Button unfold = null!;
        void Show(bool open, bool moving)
        {
            Fold(fold, open, moving);
            if (moving && Motion) turn.BeginAnimation(RotateTransform.AngleProperty, Glide(open ? 180 : 0, 220)); else turn.Angle = open ? 180 : 0;
            AutomationProperties.SetName(unfold, (open ? T("Masquer les détails de ", "Hide details of ") : T("Détails de ", "Details of ")) + m.Name);
        }
        unfold = Styled(new Button { Content = arrow, Width = 36, MinHeight = 36, Height = 36, Padding = new(0), Margin = new(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }, "Icon", () =>
        {
            if (!unfolded.Remove(m.Id)) unfolded.Add(m.Id);
            Show(unfolded.Contains(m.Id), true);
        });
        Show(unfolded.Contains(m.Id), false); At(grid, 4, unfold);
        var row = Ruled(new StackPanel { Children = { grid, fold } }, lead ? new(0, 10, 0, 14) : new(0, 8, 0, 8));
        if (lead) row.BorderThickness = new(0);
        return row;
    }
}
