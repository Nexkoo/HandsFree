using System.Collections.Generic;
using System.Text.RegularExpressions;

sealed class Corrections
{
    public Dictionary<string, string> Terms { get; set; } = new();
    // Expected words, matched by sound. Terms are exact replacements and take priority.
    public List<string> Words { get; set; } = new();
    // Sent to the engine, one word per line.
    public string Hint() => string.Join('\n', Words);
    // Whisper reads this before listening. Its prompt is short, so keep the first words only.
    public static string Prompt(string words)
    {
        string hint = "";
        foreach (string word in words.Split('\n')) { if (hint.Length + word.Length > 300) break; hint += (hint.Length == 0 ? "" : ", ") + word; }
        return hint.Length == 0 ? "" : hint + ".";
    }
    public bool Technical { get; set; }
    public bool Fillers { get; set; }
    public bool French { get; set; }

    static readonly Dictionary<string, string> Technologies = new(StringComparer.OrdinalIgnoreCase)
    {
        ["git hub"] = "GitHub",
        ["github"] = "GitHub",
        ["git lab"] = "GitLab",
        ["type script"] = "TypeScript",
        ["typescript"] = "TypeScript",
        ["java script"] = "JavaScript",
        ["javascript"] = "JavaScript",
        ["node js"] = "Node.js",
        ["next js"] = "Next.js",
        ["chat gpt"] = "ChatGPT",
        ["chat gé pé té"] = "ChatGPT",
        ["chatgpt"] = "ChatGPT",
        ["vs code"] = "VS Code",
        ["c sharp"] = "C#",
        ["c plus plus"] = "C++",
        ["dot net"] = ".NET",
        ["power shell"] = "PowerShell",
        ["open ai"] = "OpenAI",
        ["api"] = "API",
        ["sql"] = "SQL",
        ["html"] = "HTML",
        ["css"] = "CSS",
        ["json"] = "JSON",
        ["docker"] = "Docker"
    };

    // Match the longest phrase once. Replacement text is literal and never becomes another rule.
    public string Apply(string text, string? language = null)
    {
        if (!Technical && !Fillers && !French && Terms.Count == 0 && Words.Count == 0) return text;
        var rules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (Technical) foreach (var pair in Technologies) rules[pair.Key] = pair.Value;
        foreach (var pair in Terms) rules[pair.Key] = pair.Value;
        if (Fillers)
        {
            // "Um" is an ordinary word in German, Portuguese and a few other languages.
            string um = (language ?? System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName) is "de" or "pt" or "lb" or "is" or "fo" or "la" or "af" ? "" : "u+m+|hu+m+|";
            text = Regex.Replace(text, @"(?<![\w'-])(?:e+u+h+|u+h+|" + um + @"h+m+)(?![\w'-])(?:[ \t]*[,;])?[ \t]*", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            text = Regex.Replace(text, @"[ \t]+([.,!?])", "$1").Trim();
            if (!text.Any(char.IsLetterOrDigit)) return "";
        }
        if (French)
        {
            text = Regex.Replace(text, @"[ \t]+([.,])", "$1");
            text = Regex.Replace(text, @"(?<=[\p{L}\d»”)\]])[ \t]*([?!;:])(?=\s|$|[?!])", "\u00a0$1");
            text = Regex.Replace(text, "«[ \t]*", "«\u00a0").Replace("\u00a0\u00a0", "\u00a0");
            text = Regex.Replace(text, @"[ \t\u00a0]*»", "\u00a0»");
        }
        if (rules.Count == 0) return Vocabulary.Apply(text, Words);
        var alternatives = string.Join("|", rules.Keys.OrderByDescending(s => s.Length).Select(k =>
            (Spoken.Unspaced(k[0]) ? "" : @"(?<![\w@/])") + Regex.Escape(k) + (Spoken.Unspaced(k[^1]) ? "" : @"(?![\w@/])")));
        var match = new Regex(alternatives, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        var result = new System.Text.StringBuilder(); int position = 0;
        foreach (Match m in match.Matches(text))
        {
            result.Append(Vocabulary.Apply(text[position..m.Index], Words)).Append(rules[m.Value]);
            position = m.Index + m.Length;
        }
        return result.Append(Vocabulary.Apply(text[position..], Words)).ToString();
    }
    public static void Check()
    {
        static void Expect(string actual, string expected)
        {
            if (actual != expected) throw new InvalidDataException($"Correction: {actual} != {expected}");
        }
        var c = new Corrections();
        Expect(c.Apply("Euh, git hub !"), "Euh, git hub !");
        c.Technical = c.Fillers = c.French = true;
        c.Terms["git hub pro"] = "Nexko"; c.Terms["nexko"] = "$1"; c.Terms["C++"] = "CPP";
        Expect(c.Apply("Euh, GIT HUB PRO et git hub !"), "Nexko et GitHub\u00a0!");
        Expect(c.Apply("Nebuh C++ C++17 nexko"), "Nebuh CPP C++17 $1");
        Expect(c.Apply("12:30 https://github.com/a?b=1"), "12:30 https://github.com/a?b=1");
        Expect(c.Apply("Hum, euh..."), "");
        Expect(c.Apply("Es geht um neun, uh, um zehn", "de"), "Es geht um neun, um zehn");
        c.Terms["耐克"] = "Nexko"; Expect(c.Apply("我在耐克工作。"), "我在Nexko工作。");
        c.Words.Add("Mindlab"); c.Terms["mind lab"] = "exact";
        Expect(c.Apply("mind lab et mine lab sur git hub"), "exact et Mindlab sur GitHub");
        Vocabulary.Check();
        Expect(c.Apply("« oui » ?!"), "«\u00a0oui\u00a0»\u00a0?!");
    }
}
