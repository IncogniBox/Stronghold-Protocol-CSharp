// Stronghold.Sim.Parity / UiNamesParity.cs
//
// ui/ownerName.js（兼容垫片）+ ui/namecards.js（namecardUrl / namecardOf）+ ui/matchmaking.js
// （人数显示判据）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiNames(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var ids = spec.GetProperty("ids").EnumerateArray().Select(FromJson).ToList();
            var url = ids.Select(id => (object)Namecards.NamecardUrl(id)).ToList();
            var card = ids.Select(id => (object)Namecards.NamecardOf(id)).ToList();

            var names = spec.GetProperty("names").EnumerateArray().Select(FromJson).ToList();
            var owner = names.Select(name => (object)UiNames.IsOwnerName(name)).ToList();

            var decorate = new List<object>();
            foreach (var d in spec.GetProperty("decorate").EnumerateArray())
            {
                object name = FromJson(d[0]);
                decorate.Add(d[1].GetBoolean() ? UiNames.DecorateOwnerName(name, " [服主]")
                    : UiNames.DecorateOwnerName(name));
            }

            var matchmaking = new List<object>();
            foreach (var s in spec.GetProperty("counts").EnumerateArray())
                matchmaking.Add(UiNames.MatchmakingVisible(CountOf(s.GetString())));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["namecardUrl"] = url, ["namecardOf"] = card, ["isOwner"] = owner,
                ["decorate"] = decorate, ["decorateNullElement"] = null, ["matchmaking"] = matchmaking,
            };
            CheckStr("uinames", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("uinames 对拍 " + n + " 项");
        return n;
    }

    static object CountOf(string s)
    {
        switch (s)
        {
            case "NaN": return double.NaN;
            case "Infinity": return double.PositiveInfinity;
            case "null": return null;
            case "safe": return 9007199254740991.0;
            case "unsafe": return 9007199254740992.0;
            case "-0": return -0.0;
        }
        if (s.StartsWith("str:", StringComparison.Ordinal)) return s.Substring(4);
        return double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    }
}
