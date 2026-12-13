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
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            AcceptsReturn = multiline,
            MaxHeight = 120,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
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
        Heading(T("Dictionnaire", "Dictionary"));
        var intro = LabelOf(T("Écris seulement le mot, par exemple MC Mindlab. HandsFree le cherche à l’oreille. Si une erreur revient toujours, ajoute-la à droite.", "Just enter the word, such as MC Mindlab. HandsFree finds it by sound. If the same mistake keeps coming back, add it on the right."), 17, Dim);
        intro.MaxWidth = 620; intro.HorizontalAlignment = HorizontalAlignment.Left; Put(intro);
        var preview = LabelOf("");
        string Example() => example ?? T("Euh, next co utilise git hub et type script !", "Um, next co uses git hub and type script!");
        void Refresh() => preview.Text = c.Apply(Example());
        var fields = Columns(Fill, new(12), Fill, new(12), GridLength.Auto); fields.Margin = new(0, 10, 0, 2);
        TextBox Entry(string caption, string value, int column)
        {
            var box = Input(caption, value, 100);
            var col = new StackPanel { Children = { LabelOf(caption, 15, Dim), box } };
            Grid.SetColumn(col, column); fields.Children.Add(col); return box;
        }
        var to = Entry(T("Mot ou nom attendu", "Expected word or name"), written, 0);
        var from = Entry(T("Entendu comme (facultatif)", "Heard as (optional)"), spoken, 2);
        Put(fields);
        var hint = LabelOf("", 16, Alert); hint.SetResourceReference(StyleProperty, "Status");
        AutomationProperties.SetLiveSetting(hint, AutomationLiveSetting.Polite);
        Put(hint);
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
                hint.Text = message;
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
        var actions = At(fields, 4, new WrapPanel { VerticalAlignment = VerticalAlignment.Bottom, Children = { ButtonOf(editing == null ? T("Ajouter", "Add") : T("Enregistrer", "Save"), Commit) } });
        if (editing != null) actions.Children.Add(ButtonOf(T("Annuler", "Cancel"), Reset, true));
        foreach (Button button in actions.Children) button.Margin = new(0, 0, 4, 0);
        Put(new Border { Height = 16 });
        foreach (var (key, value, exact) in c.Words.Select(w => (w, w, false)).Concat(c.Terms.Select(t => (t.Key, t.Value, true))).OrderBy(t => t.Item2))
        {
            string label = exact ? value + T(", entendu ", ", heard as ") + key : value;
            var line = new DockPanel();
            void ActionButton(string name, Action action)
            {
                var button = LinkOf(name, action); button.Margin = new(6, 0, -4, 0);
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
            var word = LabelOf("");
            word.Inlines.Add(new System.Windows.Documents.Run(value) { FontWeight = FontWeights.SemiBold });
            word.Inlines.Add(new System.Windows.Documents.Run(exact ? T("  entendu « ", "  heard as “") + key + T(" »", "”") : T("  à l’oreille", "  by sound")) { Foreground = Dim });
            line.Children.Add(word);
            Put(Ruled(line, new(0, 6, 0, 6)));
        }
        Group("Corrections", () =>
        {
            Check(T("Vocabulaire technique", "Technical terms"), c.Technical, b => { c.Technical = b; Refresh(); }, "GitHub, TypeScript, C#…");
            Check(T("Retirer les hésitations", "Remove fillers"), c.Fillers, b => { c.Fillers = b; Refresh(); }, T("euh, hum, um…", "uh, um, hmm…"));
            Check(T("Espaces insécables avant la ponctuation française", "French spacing before punctuation"), c.French, b => { c.French = b; Refresh(); });
        });
        Group(T("Essai", "Try it"), () =>
        {
            var sample = Input(T("Essayer une phrase", "Try a sentence"), Example(), 500, true);
            sample.TextChanged += (_, _) => { example = sample.Text; Refresh(); };
            Put(sample); preview.Margin = new(18, 10, 0, 4); Put(preview); Refresh();
            Put(Hint(T("Les corrections s’appliquent après la transcription, avant l’insertion et l’historique.", "Corrections run after transcription, before insertion and history.")));
        });
    }
}
