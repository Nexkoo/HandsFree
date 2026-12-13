using System.Windows.Automation;
using System.Windows.Input;

partial class MainWindow
{
    TextBox Input(string caption, string value, int limit, bool multiline = false)
    {
        var box = new TextBox
        {
            Text = value,
            MaxLength = limit,
            Padding = new(10, 8, 10, 8),
            Background = CardColor,
            Foreground = dark ? Brushes.White : Ink,
            BorderBrush = ColorOf("#778B9A"),
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            AcceptsReturn = multiline,
            MaxHeight = 110,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(box, caption);
        return box;
    }

    string spoken = "", written = "";
    string? example;
    string? editing;
    void DictionaryPage()
    {
        var c = o.Corrections;
        pages.Children.Add(LabelOf(T("Les corrections s’appliquent après la transcription, avant l’insertion et l’historique.",
            "Corrections run after transcription, before insertion and history."), 14, Muted));
        var preview = LabelOf("", 16);
        string Example() => example ?? T("Euh, next co utilise git hub et type script !", "Um, next co uses git hub and type script!");
        void Refresh() => preview.Text = c.Apply(Example());
        Check(T("Vocabulaire technique   ·   GitHub, TypeScript, C#…", "Technical terms   ·   GitHub, TypeScript, C#…"), c.Technical, b => { c.Technical = b; Refresh(); });
        Check(T("Retirer les hésitations   ·   euh, hum, um…", "Remove fillers   ·   uh, um, hmm…"), c.Fillers, b => { c.Fillers = b; Refresh(); });
        Check(T("Espaces insécables avant la ponctuation française", "French spacing before punctuation"), c.French, b => { c.French = b; Refresh(); });
        var form = Card();
        form.Children.Add(LabelOf(editing == null ? T("Ajouter une correction", "Add a correction") : T("Modifier la correction", "Edit correction"), 19));
        var fields = new Grid();
        fields.ColumnDefinitions.Add(new());
        fields.ColumnDefinitions.Add(new() { Width = new GridLength(16) });
        fields.ColumnDefinitions.Add(new());
        TextBox Entry(string caption, string value, int column)
        {
            var box = Input(caption, value, 100);
            var col = new StackPanel { Children = { LabelOf(caption, 14, Muted), box } };
            Grid.SetColumn(col, column); fields.Children.Add(col); return box;
        }
        var from = Entry(T("Texte reconnu", "Recognized text"), spoken, 0);
        var to = Entry(T("Remplacer par", "Replace with"), written, 2);
        form.Children.Add(fields);
        var hint = LabelOf(T("Exemple   next co → Nexko", "Example   next co → Nexko"), 14, Muted);
        AutomationProperties.SetLiveSetting(hint, AutomationLiveSetting.Polite);
        form.Children.Add(hint);
        from.TextChanged += (_, _) => spoken = from.Text;
        to.TextChanged += (_, _) => written = to.Text;
        void Reset()
        {
            spoken = written = ""; editing = null; Draw();
        }
        void Commit()
        {
            string key = spoken.Trim(), value = written.Trim();
            void Invalid(TextBox box, string message)
            {
                hint.Text = message; hint.Foreground = dark ? ColorOf("#FFB4AB") : ColorOf("#A32C25");
                AutomationProperties.SetHelpText(box, message); box.Focus();
            }
            if (key.Length == 0) { Invalid(from, T("Saisis le texte reconnu.", "Enter the recognized text.")); return; }
            if (value.Length == 0) { Invalid(to, T("Saisis le remplacement.", "Enter a replacement.")); return; }
            if (c.Terms.Keys.Any(k => k != editing && string.Equals(k, key, StringComparison.OrdinalIgnoreCase)))
            {
                Invalid(from, T("Cette expression existe déjà. Modifie la règle existante.", "Already listed. Edit the existing rule.")); return;
            }
            if (editing != null) c.Terms.Remove(editing);
            c.Terms[key] = value; Save(); Reset();
        }
        to.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Commit(); } };
        var actions = new WrapPanel { Children = { ButtonOf(editing == null ? T("Ajouter", "Add") : T("Enregistrer", "Save"), Commit) } };
        if (editing != null) actions.Children.Add(ButtonOf(T("Annuler", "Cancel"), Reset, true));
        form.Children.Add(actions);
        var test = Card();
        test.Children.Add(LabelOf(T("Aperçu local", "Local preview"), 19));
        var caption = T("Essayer une phrase", "Try a sentence");
        var sample = Input(caption, Example(), 500, true);
        sample.TextChanged += (_, _) => { example = sample.Text; Refresh(); };
        test.Children.Add(sample);
        test.Children.Add(LabelOf(T("Résultat", "Result"), 13, Muted));
        test.Children.Add(preview); Refresh();
        Label(T("Mes corrections", "My corrections") + $"   ·   {c.Terms.Count}", 19);
        foreach (var pair in c.Terms.OrderBy(t => t.Key))
        {
            var line = new DockPanel();
            void ActionButton(string name, Action action)
            {
                var button = ButtonOf(name, action, true);
                AutomationProperties.SetName(button, name + " " + pair.Key);
                DockPanel.SetDock(button, Dock.Right); line.Children.Add(button);
            }
            ActionButton(T("Retirer", "Remove"), () =>
            {
                if (MessageBox.Show(this, pair.Key + " → " + pair.Value + " ?", T("Retirer", "Remove"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                c.Terms.Remove(pair.Key); Save(); if (editing == pair.Key) Reset(); else Draw();
            });
            ActionButton(T("Modifier", "Edit"), () => { editing = spoken = pair.Key; written = pair.Value; Navigate(4); });
            line.Children.Add(LabelOf(pair.Key + "   →   " + pair.Value));
            pages.Children.Add(line);
        }
    }
}
