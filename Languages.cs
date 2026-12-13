using System.Collections.Generic;
using System.Globalization;
using System.Text;

// Language codes differ between model families: "fr", "fr-FR", "nb-NO", "iw". The app uses one short code for each language.
static class Spoken
{
    public const string Auto = "auto";
    public static string Short(string code)
    {
        string part = code.Split('-', '_')[0].ToLowerInvariant();
        return part switch { "iw" => "he", "jw" => "jv", "nb" => "no", "fil" => "tl", "cmn" => "zh", _ => part };
    }
    public static readonly string[] All = Model.All.SelectMany(m => m.Languages).Select(Short).Distinct().ToArray();

    // The code this model expects, or null when it does not know the language.
    public static string? Match(Model model, string language) =>
        model.Languages.FirstOrDefault(l => l == language) ?? model.Languages.FirstOrDefault(l => Short(l) == language);
    public static string Name(string code, bool english)
    {
        if (code == Auto) return english ? "Automatic" : "Automatique";
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(english ? "en" : "fr");
            var culture = new CultureInfo(code);
            string name = culture.DisplayName;
            return name.Length == 0 || name.Contains(code + ")") || name == code ? code : char.ToUpperInvariant(name[0]) + name[1..];
        }
        catch (CultureNotFoundException) { return code; }
        finally { CultureInfo.CurrentUICulture = before; }
    }
    // Chinese, Japanese, Thai, Lao, Khmer and Burmese do not separate words with spaces.
    public static bool Unspaced(char c) => c is (>= '\u0E00' and <= '\u0EFF') or (>= '\u1000' and <= '\u109F') or (>= '\u1780' and <= '\u17FF')
        or (>= '\u3000' and <= '\u30FF') or (>= '\u3400' and <= '\u9FFF') or (>= '\uFF00' and <= '\uFFEF');
    public static string Join(string first, string next) =>
        first.Length == 0 || next.Length == 0 || (Unspaced(first[^1]) && Unspaced(next[0])) ? first + next : first + " " + next;

    public static void Check()
    {
        static void Expect(bool ok, string name) { if (!ok) throw new InvalidDataException("Language · " + name); }
        Expect(Join("你好。", "再见") == "你好。再见" && Join("Bonjour.", "Salut") == "Bonjour. Salut" && Join("สวัสดี", "ครับ") == "สวัสดีครับ" && Join("안녕", "하세요") == "안녕 하세요", "joining");
        Expect(Model.All.Length > 70 && Model.All.Select(m => m.Id).Distinct().Count() == Model.All.Length, "catalog");
        Expect(Model.All[0].Id == "tiny" && Model.All[4].IsParakeet && !Model.All[4].Languages.Contains("ja"), "old models");
        foreach (var m in Model.All)
        {
            Expect(m.Languages.Length > 0 && m.Bytes > 0 && (m.IsParakeet || m.Hash.Length == 64), m.Id);
            Expect(m.Old || (m.Id.EndsWith(".gguf") && Path.GetFileName(m.Id) == m.Id && m.Revision.Length == 40 && Model.At("x/" + m.Id) == m), m.Id);
            Expect(!m.Featured || (m.French.Length > 0 && m.English.Length > 0), m.Id + " text");
        }
        var streaming = Model.All.First(m => m.Name.StartsWith("Nemotron Streaming"));
        Expect(Match(streaming, "fr") == "fr-FR" && Match(streaming, "no") == "nb-NO" && Match(streaming, "sw") == null, "codes");
        foreach (string code in All) Expect(Name(code, true).Length > 1 && Name(code, false).Length > 1, code);
        Expect(Name("de", false) == "Allemand" && Name("de", true) == "German", "names");
        var strong = new Hardware("", 12, 32); var small = new Hardware("", 0, 8);
        Expect(strong.Recommend(true, "fr").Name == "Cohere Transcribe 2" && small.Recommend(false, "fr").Name == "Parakeet Ultra", "recommendation");
        var before = Options.Read("""{"ModelIndex":0,"Language":1,"Mode":1,"Shortcut":"Ctrl+F8","Configured":true,"Corrections":{"Words":["Nexko"]}}""");
        Expect(before.ModelId == "tiny" && before.Speech == "fr" && before.Mode == 1 && before.Shortcut == "Ctrl+F8" && before.Corrections.Words.Single() == "Nexko", "migration");
        Expect(new Options().Mode == 1 && Options.Read("{}").Mode == 0 && Options.Read("""{"Mode":0}""").Mode == 0, "shortcut mode kept");
        Expect(Options.Read(JsonSerializer.Serialize(new Options { ModelId = "tiny", Speech = "ja", Language = 1 })).Speech == "ja", "saved language");
        Expect(before.Duration == 400 && Options.Read("""{"Duration":1500}""").Duration == 1500 && Options.Read("""{"Duration":-5}""").Duration == 400 && Options.Read("""{"Duration":90000}""").Duration == 400, "writing time");
        Expect(strong.Recommend(true, "fr", 800L << 20) is { Featured: true } light && light.Bytes <= 800L << 20 && strong.Recommend(true, "fr", light.Bytes - 1).Bytes < light.Bytes, "lighter choice");
        Expect(new Hardware("", 0, 4).Recommend(false, "fr").Id == "tiny" && Match(small.Recommend(false, "sw"), "sw") != null, "fallback");
    }
}
