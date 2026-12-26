// Stronghold.Sim.Parity / MatchBotDevourParity.cs
//
// 上游 0.4 `server/match/bot.js` §37.70 吞噬结构对拍：devourMarks / devourValue（固定夹具，不依赖数据表）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareMatchBotDevour(string path)
    {
        double[] uids = { 1000, 1001, 1002, 1003, 1004, 1005 };
        string[] keys = { "10,5", "10,6", "11,5", "11,6", "12,5", "12,6" };
        string[] dirs = { "RIGHT", "LEFT", "RIGHT", "UP", "RIGHT", "DOWN" };
        double[] hps = { 500, 800, 1200, 300, 200, 900 };
        double[] losses = { 200, 300, 400, 250, 100, 350 };

        var pieces = new List<Dictionary<string, object>>();
        var plan = new LayoutPlan();
        for (int i = 0; i < uids.Length; i++)
        {
            pieces.Add(KitShared.M("kind", "chess", "id", "chess_char_1_02_a", "uid", uids[i],
                "items", new List<object>()));
            plan.Set(uids[i], keys[i]);
            plan.SetDir(uids[i], dirs[i]);
        }
        MatchBot.BotDevourModel Dm(bool trench, bool rowFirst, double revives)
        {
            var dm = new MatchBot.BotDevourModel { revives = revives, rowFirst = rowFirst };
            for (int i = 0; i < uids.Length; i++)
                dm.units[uids[i]] = new MatchBot.BotDevourUnit
                {
                    member = i < 3, tier = i + 1, hp = hps[i], loss = losses[i],
                    trench = trench && i == 0, atk = 100 + i * 10, atkMul = 1,
                };
            return dm;
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Report(string name, MatchBot.BotDevourModel dm)
        {
            var view = MatchBot.PlanView(plan, pieces);
            var (marks, down, markedBy) = MatchBot.DevourMarks(view, dm);
            got["marks." + name] = marks.OrderBy(kv => kv.Key)
                .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
            got["down." + name] = down.OrderBy(x => x).Select(x => (object)x).ToList();
            got["by." + name] = markedBy.OrderBy(kv => kv.Key).Select(kv => (object)new List<object>
            {
                kv.Key, kv.Value.OrderBy(x => x).Select(x => (object)x).ToList(),
            }).ToList();
            got["value." + name] = MatchBot.DevourValue(view, dm, 0.5);
        }
        Report("base", Dm(false, false, 1));
        Report("trench", Dm(true, true, 0));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            string have = got.TryGetValue(name, out var v) ? Canon(v) : "<missing>";
            if (have != want) Fail("matchbotdevour." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchbotdevour 对拍 " + count + " 项");
    }
}
