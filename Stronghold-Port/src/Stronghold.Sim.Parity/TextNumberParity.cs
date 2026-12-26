// Stronghold.Sim.Parity / TextNumberParity.cs
//
// shared/plugins/textNumber.js + textPatterns.js 的对拍：计数短语表 / textFinite / textCount。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Stronghold.Sim;

static partial class Program
{
    static Regex TextNumberRegex(string src, string flags)
    {
        var opts = RegexOptions.CultureInvariant;
        if (flags != null)
        {
            if (flags.IndexOf('i') >= 0) opts |= RegexOptions.IgnoreCase;
            if (flags.IndexOf('m') >= 0) opts |= RegexOptions.Multiline;
            if (flags.IndexOf('s') >= 0) opts |= RegexOptions.Singleline;
        }
        return new Regex(src, opts);
    }

    static double TextNumberFallback(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number) return e.GetDouble();
        if (e.ValueKind == JsonValueKind.Null) return 0;
        var s = e.GetString();
        if (s == "NaN") return double.NaN;
        if (s == "Infinity") return double.PositiveInfinity;
        if (s == "-Infinity") return double.NegativeInfinity;
        return double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }

    static int CompareTextNumber(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        var pats = new List<object>();
        foreach (var p in spec.GetProperty("patterns").EnumerateArray())
        {
            pats.Add(KitShared.M("id", p.GetProperty("id").GetString(),
                "src", p.GetProperty("src").GetString(), "flags", p.GetProperty("flags").GetString()));
        }
        var ours = new List<object>();
        foreach (var (id, re) in TextPatterns.TEXT_COUNT_PATTERNS)
            ours.Add(KitShared.M("id", id, "src", re.ToString(), "flags", ""));
        CheckStr("textnumber.patterns", Canon(ours), Canon(pats));
        n++;

        var official = (Dictionary<string, object>)FromJson(spec.GetProperty("official"));
        OfficialBounds.Install(OfficialBounds.Remember(official));

        foreach (var c in spec.GetProperty("finite").EnumerateArray())
        {
            var re = TextNumberRegex(c.GetProperty("src").GetString(), c.GetProperty("flags").GetString());
            var got = TextNumber.TextFinite(FromJson(c.GetProperty("text")), re,
                TextNumberFallback(c.GetProperty("fallback")));
            CheckStr("textnumber.finite[" + c.GetProperty("name").GetString() + "]", Canon(got),
                c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("count").EnumerateArray())
        {
            var re = TextNumberRegex(c.GetProperty("src").GetString(), c.GetProperty("flags").GetString());
            var got = TextNumber.TextCount(FromJson(c.GetProperty("text")), re,
                TextNumberFallback(c.GetProperty("fallback")), c.GetProperty("id").GetString());
            CheckStr("textnumber.count[" + c.GetProperty("name").GetString() + "]", Canon(got),
                c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("textNumber 对拍 " + n + " 项");
        return n;
    }
}
