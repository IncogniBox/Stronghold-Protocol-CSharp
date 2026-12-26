// Stronghold.Sim.Parity / BattleWavesParity.cs
//
// 端到端确定性对拍（波次版）：真实数据 + waves.json 的真实波次模板（routes 多路线 + spawns 的 count/interval 展开），
// 与 dump-battle-waves.mjs 跑同一个 spec，比较 resultDigest / compactResult / 计数。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    const string WAVES_STAGE = "act1autochess_escaped_multi";
    const string WAVES_ID = "act1autochess_01";

    static Dictionary<string, object> BattleWavesSpec(Dictionary<string, object> tables)
    {
        var waves = (Dictionary<string, object>)tables["waves"];
        var tpl = (Dictionary<string, object>)waves[WAVES_ID];
        var built = SimData.SpawnsFromTemplate(tpl);
        double tl = KitShared.Num(KitShared.Get(tpl, "maxPlayTime"), 45);
        var spec = KitShared.M(
            "v", 1.0, "kind", "normal", "seed", 7.0, "stageId", WAVES_STAGE, "timeLimit", tl,
            "players", KitShared.L(KitShared.M(
                "playerId", "p1", "dp", 99.0,
                "units", KitShared.L(KitShared.M(
                    "chessId", "chess_char_1_01_a", "uid", "u1", "row", 9.0, "col", 6.0, "dir", "RIGHT")))),
            "flags", new Dictionary<string, object>(StringComparer.Ordinal),
            "enemyOverrides", new Dictionary<string, object>(StringComparer.Ordinal),
            "content", "generic");
        spec["spawns"] = built["spawns"];
        spec["routes"] = built["routes"];
        return spec;
    }

    static void CompareBattleWaves(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var tables = ChoicesTables(root);
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "run.waves":
                {
                    var b = Spec.CreateBattleFromSpec(BattleWavesSpec(tables), tables);
                    b.Start();
                    b.RunToEnd();
                    var res = b.Result();
                    got = KitShared.M(
                        "finished", b.finished, "reason", b.reason, "time", b.time, "tickCount", (double)b.tickCount,
                        "killed", b.killed, "total", b.total, "errors", b.errorCount,
                        "digest", Spec.ResultDigest(res),
                        "compact", Spec.CompactResult(res));
                    break;
                }
                default:
                    Fail("battlewaves: 未知场景 " + name);
                    continue;
            }
            CheckStr("battlewaves " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("battle waves: " + n + " 项");
    }
}
