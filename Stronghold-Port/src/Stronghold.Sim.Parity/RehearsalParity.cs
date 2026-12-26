// Stronghold.Sim.Parity / RehearsalParity.cs
//
// rehearsal.js 的对拍：tick 上限 / 漏怪计数 / 评分 / 一次排练。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareRehearsal(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "rehearsal.cap":
                {
                    var list = new List<object>();
                    foreach (var t in new double?[] { null, 0, 30, 60, -5 }) list.Add(Rehearsal.Cap(t));
                    got = list;
                    break;
                }
                case "rehearsal.score":
                {
                    var b1 = RehearsalBattle(root);
                    var score = new Rehearsal.RehearsalScore("p1");
                    bool first = score.Note(b1, 0);
                    bool second = score.Note(b1, 1);
                    bool alive = score.Alive(b1);
                    got = KitShared.M("first", first, "second", second, "alive", alive,
                        "state", KitShared.M("index", (double)score.index, "leaks", score.leaks, "score", score.score),
                        "leaks", Rehearsal.Leaks(b1, "p1"));
                    break;
                }
                case "rehearsal.run":
                {
                    var bats = new List<Battle>();
                    var candidates = new List<Func<Battle>>
                    {
                        () => { var b = RehearsalBattle(root); bats.Add(b); return b; },
                        () => { var b = RehearsalBattle(root); bats.Add(b); return b; },
                    };
                    var run = new Rehearsal.RehearsalRun(candidates, "p1", 3);
                    bool done = run.Run();
                    got = KitShared.M(
                        "done", done, "index", (double)run.score.index, "spent", run.spent,
                        "ticks", bats.Select(b => (object)b.time).ToList(),
                        "finished", bats.Select(b => (object)b.finished).ToList(),
                        "candidates", run.candidates.Select(x => (object)(x == null)).ToList());
                    break;
                }
                default:
                    Fail("rehearsal: 未知场景 " + name);
                    continue;
            }
            CheckStr("rehearsal " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("rehearsal: " + n + " 项");
    }

    static Battle RehearsalBattle(string root)
    {
        var tables = PlayersDataTables(root);
        var stages = (Dictionary<string, object>)tables["stages"];
        string stageId = stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        var opts = new BattleOpts
        {
            data = new SimData.DataSource(tables, null), stageId = stageId, kind = "normal", seed = 0,
            timeLimit = 0, autoFinish = false, content = "kits",
        };
        opts.players.Add(KitShared.M("playerId", "p1", "dp", 99.0));
        var b = new Battle(opts);
        b.Start();
        return b;
    }
}
