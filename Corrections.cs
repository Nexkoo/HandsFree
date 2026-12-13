using System.Collections.Generic;
using System.Text.RegularExpressions;

sealed class Corrections
{
    public Dictionary<string, string> Terms { get; set; } = new();
    public bool Technical { get; set; }
    public bool Fillers { get; set; }
    public bool French { get; set; }

    static readonly Dictionary<string, string> Vocabulary = new(StringComparer.OrdinalIgnoreCase)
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
    public string Apply(string text)
    {
        if (!Technical && !Fillers && !French && Terms.Count == 0) return text;
        var rules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (Technical) foreach (var pair in Vocabulary) rules[pair.Key] = pair.Value;
        foreach (var pair in Terms) rules[pair.Key] = pair.Value;
        if (Fillers)
        {
            text = Regex.Replace(text, @"(?<![\w'-])(?:e+u+h+|u+h+|u+m+|hu+m+|h+m+)(?![\w'-])(?:[ \t]*[,;])?[ \t]*", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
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
        if (rules.Count == 0) return text;
        var alternatives = string.Join("|", rules.Keys.OrderByDescending(s => s.Length).Select(Regex.Escape));
        var match = new Regex(@"(?<![\w@/])(?:" + alternatives + @")(?![\w@/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        return match.Replace(text, m => rules[m.Value]);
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
        Expect(c.Apply("« oui » ?!"), "«\u00a0oui\u00a0»\u00a0?!");
    }
}
