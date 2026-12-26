// Stronghold.Sim.Parity / BattleRunParity.cs
//
// 端到端确定性对拍：真实数据 + 固定 seed 跑完一整场普通关卡（1 名干员 × 3 只敌人），
// 比较 resultDigest（JSON 字节 + FNV 哈希）与 compactResult。这是所有模块拼起来后的最终门禁。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<string, object> BattleRunSpec(string stageId) => KitShared.M(
        "v", 1.0, "kind", "normal", "seed", 42.0, "stageId", stageId, "timeLimit", 45.0,
        "players", KitShared.L(KitShared.M(
            "playerId", "p1", "dp", 99.0,
            "units", KitShared.L(KitShared.M(
                "chessId", "chess_char_1_01_a", "uid", "u1", "row", 10.0, "col", 4.0, "dir", "RIGHT")))),
        "spawns", KitShared.L(
            KitShared.M("time", 3.0, "key", "enemy_1000_gopro_2", "route", 0.0, "row", 10.0, "col", 16.0),
            KitShared.M("time", 8.0, "key", "enemy_1000_gopro_2", "route", 0.0, "row", 9.0, "col", 16.0),
            KitShared.M("time", 14.0, "key", "enemy_1000_gopro_2", "route", 0.0, "row", 11.0, "col", 16.0)),
        "routes", KitShared.L(KitShared.M("id", 0.0, "legs", KitShared.L(
            KitShared.M("r", 10.0, "c", 16.0), KitShared.M("r", 10.0, "c", 2.0)))),
        "flags", new Dictionary<string, object>(StringComparer.Ordinal),
        "enemyOverrides", new Dictionary<string, object>(StringComparer.Ordinal),
        "content", "generic");

    static void CompareBattleRun(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var tables = ChoicesTables(root);
        var stages = (Dictionary<string, object>)tables["stages"];
        string stageId = stages.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "run.normal":
                {
                    var b = Spec.CreateBattleFromSpec(BattleRunSpec(stageId), tables);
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
                    Fail("battlerun: 未知场景 " + name);
                    continue;
            }
            CheckStr("battlerun " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("battle run: " + n + " 项");
    }
}
