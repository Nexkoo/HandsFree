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
    bool editingRule;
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
        form.Children.Add(LabelOf(editing == null ? T("Ajouter un mot", "Add a word") : T("Modifier le mot", "Edit word"), 19));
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
        var to = Entry(T("Mot ou nom attendu", "Expected word or name"), written, 0);
        var from = Entry(T("Entendu comme (facultatif)", "Heard as (optional)"), spoken, 2);
        form.Children.Add(fields);
        var hint = LabelOf(T("Écris seulement le mot, par exemple MC Mindlab. HandsFree le cherche à l’oreille. Si une erreur revient toujours, ajoute-la à droite.", "Just enter the word, such as MC Mindlab. HandsFree finds it by sound. If the same mistake keeps coming back, add it on the right."), 14, Muted);
        AutomationProperties.SetLiveSetting(hint, AutomationLiveSetting.Polite);
        form.Children.Add(hint);
        from.TextChanged += (_, _) => spoken = from.Text;
        to.TextChanged += (_, _) => written = to.Text;
        void Reset()
        {
            spoken = written = ""; editing = null; editingRule = false; Draw();
        }
        void Remove() { if (editing == null) return; if (editingRule) c.Terms.Remove(editing); else c.Words.Remove(editing); }
        void Commit()
        {
            string key = spoken.Trim(), value = written.Trim();
            void Invalid(TextBox box, string message)
            {
                hint.Text = message; hint.Foreground = dark ? ColorOf("#FFB4AB") : ColorOf("#A32C25");
                AutomationProperties.SetHelpText(box, message); box.Focus();
            }
            if (value.Length == 0) { Invalid(to, T("Saisis le mot attendu.", "Enter the expected word.")); return; }
            if (key.Length == 0)
            {
                if (!value.Any(char.IsLetterOrDigit) || c.Words.Any(w => (editingRule || w != editing) && string.Equals(w, value, StringComparison.OrdinalIgnoreCase)))
                {
                    Invalid(to, T("Ce mot existe déjà ou ne contient aucune lettre.", "Already listed, or contains no letter.")); return;
                }
                Remove(); c.Words.Add(value); Save(); Reset(); return;
            }
            if (c.Terms.Keys.Any(k => (!editingRule || k != editing) && string.Equals(k, key, StringComparison.OrdinalIgnoreCase)))
            {
                Invalid(from, T("Cette expression existe déjà. Modifie la règle existante.", "Already listed. Edit the existing rule.")); return;
            }
            Remove();
            c.Terms[key] = value; Save(); Reset();
        }
        foreach (var box in new[] { to, from }) box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Commit(); } };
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
        Label(T("Mes mots", "My words") + $"   ·   {c.Words.Count + c.Terms.Count}", 19);
        foreach (var (key, value, exact) in c.Words.Select(w => (w, w, false)).Concat(c.Terms.Select(t => (t.Key, t.Value, true))).OrderBy(t => t.Item2))
        {
            string label = exact ? key + "   →   " + value : value;
            var line = new DockPanel();
            void ActionButton(string name, Action action)
            {
                var button = ButtonOf(name, action, true);
                AutomationProperties.SetName(button, name + " " + label);
                DockPanel.SetDock(button, Dock.Right); line.Children.Add(button);
            }
            ActionButton(T("Retirer", "Remove"), () =>
            {
                if (MessageBox.Show(this, label + " ?", T("Retirer", "Remove"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                if (exact) c.Terms.Remove(key); else c.Words.Remove(key);
                Save(); if (editing == key && editingRule == exact) Reset(); else Draw();
            });
            ActionButton(T("Modifier", "Edit"), () => { editing = key; editingRule = exact; spoken = exact ? key : ""; written = value; Navigate(4); });
            line.Children.Add(LabelOf(label));
            pages.Children.Add(line);
        }
    }
}
