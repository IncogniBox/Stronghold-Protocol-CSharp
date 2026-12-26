// Stronghold.Sim.Parity / BotFormationCandidatesParity.cs
//
// 上游 0.4 `server/match/botFormationCandidates.js` 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> ObjList<T>(IEnumerable<T> xs) => xs.Select(x => (object)x).ToList();

    static Dictionary<string, object> RelView(BotFormationRelations r) => KitShared.M(
        "contacts", r.contacts.Select(row => (object)row.Select(x => (object)x).ToList()).ToList(),
        "active", ObjList(r.active),
        "held", ObjList(r.held),
        "air", ObjList(r.air),
        "healed", ObjList(r.healed),
        "rank", ObjList(r.rank));

    static int CompareBotFormationCandidates(string path)
    {
        var model = new MatchBotModel();
        model.routes.Add(new MatchBotRoute
        {
            fly = false, n = 1, tiles = new List<string> { "1,1", "1,2", "1,3", "1,4" },
        });
        model.routes.Add(new MatchBotRoute
        {
            fly = true, n = 2, tiles = new List<string> { "2,1", "2,2", "2,3" },
        });

        BotUnit Unit(double uid, string key, Action<BotUnit> over = null)
        {
            var u = new BotUnit
            {
                uid = uid, key = key, kind = "op", heal = false, dps = 10, ground = true, air = false,
                block = 1,
                rec = KitShared.M("attackKind", "normal", "stats", KitShared.M("blockCnt", 1.0)),
                cover = new HashSet<string>(StringComparer.Ordinal) { key },
            };
            over?.Invoke(u);
            return u;
        }

        var units = new List<BotUnit>
        {
            Unit(1, "1,2", u => u.cover = new HashSet<string>(StringComparer.Ordinal) { "1,1", "1,2", "1,3" }),
            Unit(2, "1,3", u => u.cover = new HashSet<string>(StringComparer.Ordinal) { "1,3", "1,4" }),
            Unit(3, "2,1", u => { u.ground = false; u.air = true; u.cover = new HashSet<string>(StringComparer.Ordinal) { "2,1", "2,2" }; }),
            Unit(4, "4,4", u => { u.heal = true; u.dps = 0; u.block = 0; u.cover = new HashSet<string>(StringComparer.Ordinal) { "1,2" }; }),
            Unit(5, "1,1", u => { u.kind = "token"; u.cover = new HashSet<string>(StringComparer.Ordinal) { "1,1" }; }),
        };

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        got["relations"] = RelView(BotFormationCandidates.Relations(model, units));

        var before = BotFormationCandidates.Relations(model, units);
        var unitsAfter = new List<BotUnit>
        {
            Unit(1, "1,1", u => u.cover = new HashSet<string>(StringComparer.Ordinal) { "1,1", "1,2" }),
            units[1], units[2], units[3], units[4],
        };
        var after = BotFormationCandidates.Relations(model, unitsAfter);
        got["preserves"] = new List<object>
        {
            BotFormationCandidates.Preserves(before, after),
            BotFormationCandidates.Preserves(before, before),
            BotFormationCandidates.Preserves(after, before),
        };

        Func<BotUnit, IEnumerable<BotUnit>> Places = u =>
        {
            var outp = new List<BotUnit>();
            foreach (var key in new[] { "1,1", "1,2", "1,3", "1,4", "2,2" })
                foreach (var dir in MatchBot.PLAN_DIRS)
                {
                    var cand = Unit(u.uid, key, c =>
                    {
                        c.kind = u.kind; c.heal = u.heal; c.dps = u.dps; c.ground = u.ground;
                        c.air = u.air; c.block = u.block; c.rec = u.rec; c.dir = dir;
                        c.cover = new HashSet<string>(StringComparer.Ordinal) { key, dir == "RIGHT" ? key : "0,0" };
                    });
                    outp.Add(cand);
                }
            return outp;
        };

        List<object> RefineView(List<BotUnit> list) => list
            .Select(u => (object)KitShared.M("uid", u.uid, "key", u.key, "dir", u.dir)).ToList();

        got["refine"] = RefineView(BotFormationCandidates.Refine(model, units, Places, 2));
        got["refine1"] = RefineView(BotFormationCandidates.Refine(model, units, Places, 1));
        got["refine0"] = BotFormationCandidates.Refine(model, units, Places, 0).Select(u => u.key).Cast<object>().ToList();

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            string want = c.GetProperty("out").GetString();
            if (!got.TryGetValue(name, out var value)) { Fail("botformationcandidates." + name + " (missing in C#)"); continue; }
            string have = Canon(value);
            if (have != want) Fail("botformationcandidates." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("botformationcandidates 对拍 " + n + " 项");
        return n;
    }
}
