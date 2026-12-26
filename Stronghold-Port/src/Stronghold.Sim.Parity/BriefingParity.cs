// Stronghold.Sim.Parity / BriefingParity.cs
//
// screens/briefing.js 的纯判定对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareBriefing(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var config = FromJson(spec.GetProperty("config")) as Dictionary<string, object>;
            var enemies = FromJson(spec.GetProperty("enemies")) as Dictionary<string, object>;
            var bosses = FromJson(spec.GetProperty("bosses")) as Dictionary<string, object>;
            var stages = FromJson(spec.GetProperty("stages")) as Dictionary<string, object>;

            object EnemyOf(string k) => KitShared.Get(enemies, k);
            object BossOf(string k) => KitShared.Get(bosses, k);
            object StageOf(string k) => KitShared.Get(stages, k);

            var outs = new List<object>();
            foreach (var caseEl in spec.GetProperty("cases").EnumerateArray())
            {
                var pub = FromJson(caseEl.GetProperty("pub")) as Dictionary<string, object>;
                var room = FromJson(caseEl.GetProperty("room")) as Dictionary<string, object>;
                object myId = FromJson(caseEl.GetProperty("myId"));
                outs.Add(BriefingScreen.Facts(pub, room, myId, config, EnemyOf, BossOf, StageOf));
            }
            CheckStr("briefing", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("briefing 对拍 " + n + " 项");
        return n;
    }
}
