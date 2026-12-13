using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

// Finds expected words in recognized text by sound, without knowing how the model misheard them.
static class Vocabulary
{
    const double Tolerance = 0.2;
    const string Vowels = "aeiou";
    // Letter names written as they sound, A to Z.
    static readonly string[] French = "a bé cé dé e èf jé ache i ji ka elle aime haine o pé cu erre esse té u vé doublevé ixe igrec zède".Split(' ');
    static readonly string[] English = "é bi si di i èf dji étche aï djé ké elle aime haine o pi kiou are esse ti iou vi deubeliou exe ouaï zi".Split(' ');
    record Entry(string Text, string[] Sounds, int Tokens);
    record Token(int Start, int End, string Text);

    // A rough French and English pronunciation of one word. Both sides of a comparison use the same rules.
    static string Sound(string word)
    {
        // "C'est" is a common French mishearing of the letter C.
        if (word.Length == 5 && (word[1] is '\'' or '’')) return "se";
        var plain = new StringBuilder();
        foreach (char c in word.ToLowerInvariant().Replace("œ", "e").Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c)) plain.Append(c);
        string s = plain.ToString();
        if (s.Length > 3) s = Regex.Replace(s, "(?:es|e)$", "");
        foreach (var (from, to) in Rules) s = Regex.Replace(s, from, to);
        return Regex.Replace(s, @"(\D)\1+", "$1");
    }
    static readonly (string, string)[] Rules = [
        ("ph", "f"), ("[sc]?ch|sh", "C"), ("c(?=[eiy])", "s"), ("ck|qu?|c", "k"), ("g(?=[eiy])", "j"), ("x", "ks"), ("z", "s"),
        ("w", "v"), ("h", ""), ("eau|au", "o"), ("ou|oo", "u"), ("ai|ei|ay|ey|ee(?=.)", "e"), ("y", "i")];

    static string Join(IEnumerable<string> words) => Regex.Replace(string.Concat(words.Select(Sound)), @"(\D)\1+", "$1");
    static List<Token> Split(string text) => Regex.Matches(text, @"\b[cs]['’]est\b|[\p{L}\p{M}\d]+", RegexOptions.IgnoreCase).Select(m => new Token(m.Index, m.Index + m.Length, m.Value)).ToList();

    static Entry Prepare(string term)
    {
        var words = Split(term).Select(t => t.Text).ToArray();
        static bool Acronym(string w) => w.Length <= 5 && w.All(char.IsUpper);
        string Spell(string[] names) => Join(words.SelectMany(w => Acronym(w) ? w.Select(c => c is >= 'A' and <= 'Z' ? names[c - 'A'] : c.ToString()) : [w]));
        return new(term, new[] { Join(words), Spell(French), Spell(English) }.Distinct().ToArray(), words.Sum(w => Acronym(w) ? w.Length : 2));
    }

    static bool Close(char a, char b) => (Vowels.Contains(a) && Vowels.Contains(b)) || (a, b) is
        ('b', 'p') or ('p', 'b') or ('d', 't') or ('t', 'd') or ('g', 'k') or ('k', 'g') or ('v', 'f') or ('f', 'v') or ('j', 'C') or ('C', 'j') or ('s', 'C') or ('C', 's');
    static double Distance(string a, string b)
    {
        double Skip(string s, int i) => i > 0 && i < s.Length - 1 && Vowels.Contains(s[i]) ? 0.5 : 1;
        var row = new double[b.Length + 1];
        for (int j = 0; j < b.Length; j++) row[j + 1] = row[j] + Skip(b, j);
        for (int i = 0; i < a.Length; i++)
        {
            double diagonal = row[0]; row[0] += Skip(a, i);
            for (int j = 0; j < b.Length; j++)
            {
                double old = row[j + 1], swap = a[i] == b[j] ? 0 : Close(a[i], b[j]) ? 0.5 : 1;
                row[j + 1] = Math.Min(diagonal + swap, Math.Min(old + Skip(a, i), row[j] + Skip(b, j)));
                diagonal = old;
            }
        }
        return row[^1];
    }

    public static string Apply(string text, IReadOnlyCollection<string> terms)
    {
        if (terms.Count == 0 || text.Length == 0) return text;
        var entries = terms.Select(Prepare).Where(e => e.Tokens > 0).ToArray();
        if (entries.Length == 0) return text;
        var tokens = Split(text);
        int longest = entries.Max(e => e.Tokens);
        var sounds = tokens.Select(t => Sound(t.Text)).ToArray();
        var found = new List<(double Score, int First, int Last, string Text)>();
        for (int first = 0; first < tokens.Count; first++)
        {
            string heard = "";
            for (int last = first; last < tokens.Count && last < first + longest; last++)
            {
                // Never join words across punctuation, except inside spelled letters such as M.C.
                if (last > first)
                {
                    string gap = text[tokens[last - 1].End..tokens[last].Start];
                    if (gap is not (" " or "-" or "'" or "’" or "\u00a0") && !(gap is "." or ". " && tokens[last - 1].Text.Length == 1)) break;
                }
                heard = Regex.Replace(heard + sounds[last], @"(\D)\1+", "$1");
                foreach (var entry in entries)
                {
                    if (last - first >= entry.Tokens) continue;
                    foreach (string sound in entry.Sounds)
                    {
                        int length = Math.Max(sound.Length, heard.Length);
                        // Short words have too many neighbours. They only match when spelled the same.
                        if (sound.Length < 4)
                        {
                            if (string.Equals(string.Concat(tokens.Skip(first).Take(last - first + 1).Select(t => t.Text)), string.Concat(Split(entry.Text).Select(t => t.Text)), StringComparison.OrdinalIgnoreCase))
                                found.Add((0, first, last, entry.Text));
                            continue;
                        }
                        if (Math.Abs(sound.Length - heard.Length) > Tolerance * 2 * length) continue;
                        double score = Distance(sound, heard) / length;
                        // One different consonant turns "machine" into "Marine", so short words need a closer match.
                        if (score <= (length < 7 ? 0.12 : Tolerance)) found.Add((score, first, last, entry.Text));
                    }
                }
            }
        }
        var used = new bool[tokens.Count];
        var chosen = new List<(int Start, int End, string Text)>();
        foreach (var match in found.OrderBy(m => m.Score).ThenByDescending(m => m.Last - m.First))
        {
            if (Enumerable.Range(match.First, match.Last - match.First + 1).Any(i => used[i])) continue;
            for (int i = match.First; i <= match.Last; i++) used[i] = true;
            chosen.Add((tokens[match.First].Start, tokens[match.Last].End, match.Text));
        }
        var result = new StringBuilder(text);
        foreach (var (start, end, value) in chosen.OrderByDescending(c => c.Start)) result.Remove(start, end - start).Insert(start, value);
        return result.ToString();
    }

    public static void Check()
    {
        string[] terms = ["MC Mindlab", "Nexko", "Kubernetes", "Léa", "Marine", "Thomas"];
        void Expect(string heard, string expected)
        {
            string actual = Apply(heard, terms);
            if (actual != expected) throw new InvalidDataException($"Vocabulary: {heard} -> {actual}");
        }
        foreach (string heard in new[] { "MC Mindlab", "mc mind lab", "M.C. Mind Lab", "emcee mindlab", "aime si mind lab", "MC Main Lab", "MC-Mindlabe", "aime c'est mindlab" })
            Expect($"Je travaille chez {heard}, à Lyon.", "Je travaille chez MC Mindlab, à Lyon.");
        foreach (string heard in new[] { "nexko", "Nexco", "next co", "Nex Ko", "Nexcoe" }) Expect($"L'équipe de {heard}.", "L'équipe de Nexko.");
        Expect("Deploy it on cooper netties.", "Deploy it on Kubernetes.");
        Expect("lea et LÉA", "lea et Léa");
        foreach (string text in new[]
        {
            "Je pars au Mexique, puis à Mexico avec Alexis.", "Le texte est correct et le contexte aussi.", "Next, come here. The next code is ready.",
            "On mange dans un lab, mais le mien est mal rangé.", "Elle aime ses amis. C'est malin.", "Ce matin, la machine démarre. I want to make it.", "Il a lu la page, et là il est parti."
        }) Expect(text, text);
    }
}
