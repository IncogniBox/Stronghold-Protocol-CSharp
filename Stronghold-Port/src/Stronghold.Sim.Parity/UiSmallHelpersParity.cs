// Stronghold.Sim.Parity / UiSmallHelpersParity.cs
//
// public/js/ui/abilityLines.js、playerName.js、titleHexagon.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> Units(string s) => s.Select(ch => (object)(double)ch).ToList();

    /// <summary>spec 里的字符串按 UTF-16 码元给（System.Text.Json 拒绝孤立代理项的转义）。</summary>
    static object Decode(JsonElement e)
    {
        if (e.TryGetProperty("units", out var u))
            return new string(u.EnumerateArray().Select(x => (char)x.GetInt32()).ToArray());
        return FromJson(e.GetProperty("value"));
    }

    static int CompareUiAbilityLines(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var rows = new List<object>();
            foreach (var cs in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                var abilities = FromJson(cs);
                rows.Add(new List<object>
                {
                    AbilityLines.AbilityRows(abilities, false), AbilityLines.AbilityRows(abilities, true),
                });
            }
            var outs = new Dictionary<string, object>(StringComparer.Ordinal) { ["rows"] = rows };
            CheckStr("abilitylines", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui abilitylines pure: " + n + " 项");
        return n;
    }

    static int CompareUiPlayerName(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var inputs = spec.GetProperty("inputs").EnumerateArray().Select(x => Decode(x)).ToList();
            var strips = spec.GetProperty("strips").EnumerateArray().Select(x => (string)Decode(x)).ToList();
            var sanitize = inputs.Select(x => (object)Units(PlayerName.SanitizeName(x))).ToList();
            var valid = inputs.Select(x => (object)PlayerName.IsValidName(x)).ToList();
            var strip = strips.Select(x => (object)Units(PlayerName.StripLoneSurrogates(x))).ToList();
            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["nameMaxLen"] = (double)PlayerName.NAME_MAX_LEN, ["sanitize"] = sanitize, ["valid"] = valid, ["strip"] = strip,
            };
            CheckStr("playername", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui playername pure: " + n + " 项");
        return n;
    }

    static int CompareUiTitleHex(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var clips = c.GetProperty("spec").GetProperty("counts").EnumerateArray()
                .Select(x => (object)TitleHexagon.TitleSectorClip(FromJson(x))).ToList();
            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sectors"] = TitleHexagon.TITLE_HEX_SECTORS, ["clips"] = clips,
            };
            CheckStr("titlehex", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui titlehex pure: " + n + " 项");
        return n;
    }
}
