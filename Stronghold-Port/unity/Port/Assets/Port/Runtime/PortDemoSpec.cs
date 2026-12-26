// unity/Port/Assets/Port/Runtime/PortDemoSpec.cs
//
// 演示用 BattleSpec（与 Node 侧 dump 完全同源）：
//   Build      —— 手写小场景（1 干员 × 3 只 gopro，与 tools/dump-battle-run.mjs 一致）；
//   BuildWaves —— 真实波次（waves.json → SimData.SpawnsFromTemplate，与 tools/dump-battle-waves.mjs 一致）。
// Unity 冒烟与对拍共用它们。
using System.Collections.Generic;
using Stronghold.Sim;

namespace Stronghold.Port
{
    public static class PortDemoSpec
    {
        public const string WavesStage = "act1autochess_escaped_multi";
        public const string WavesId = "act1autochess_01";

        public static Dictionary<string, object> Build(Dictionary<string, object> tables)
            => Build(PortData.FirstStage(tables));

        public static Dictionary<string, object> Build(string stageId) => KitShared.M(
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
            "flags", new Dictionary<string, object>(System.StringComparer.Ordinal),
            "enemyOverrides", new Dictionary<string, object>(System.StringComparer.Ordinal),
            "content", "generic");

        /// <summary>
        /// 真实波次的 **BattleSpec 输入**（`Spec.BuildBattleSpec` 的 options）：routes/spawns 全部来自 waves.json
        /// （多路线 + count/interval 展开）。Unity 侧与 Node 侧走同一个 spec 构建器，而不是手搓一份 spec。
        /// </summary>
        public static Dictionary<string, object> WavesOptions(Dictionary<string, object> tables,
            string waveId = WavesId, string stageId = WavesStage)
        {
            var waves = (Dictionary<string, object>)tables["waves"];
            // 版本数据（如星尘）可能没有默认版本的 wave/stage：退到该数据里字典序最早的一条。
            if (!waves.ContainsKey(waveId)) waveId = FirstKey(waves);
            var tpl = (Dictionary<string, object>)waves[waveId];
            var built = SimData.SpawnsFromTemplate(tpl);
            double tl = KitShared.Num(KitShared.Get(tpl, "maxPlayTime"), 45);
            var stages = (Dictionary<string, object>)tables["stages"];
            if (!stages.ContainsKey(stageId)) stageId = PortData.FirstStage(tables);
            var o = KitShared.M(
                "kind", "normal", "seed", 7.0, "stageId", stageId, "timeLimit", tl,
                "players", KitShared.L(KitShared.M(
                    "playerId", "p1", "dp", 99.0,
                    "units", KitShared.L(KitShared.M(
                        "chessId", "chess_char_1_01_a", "uid", "u1", "row", 9.0, "col", 6.0, "dir", "RIGHT")))),
                "flags", new Dictionary<string, object>(System.StringComparer.Ordinal),
                "enemyOverrides", new Dictionary<string, object>(System.StringComparer.Ordinal),
                "content", "generic");
            o["spawns"] = built["spawns"];
            o["routes"] = built["routes"];
            return o;
        }

        /// <summary>真实波次的 BattleSpec：走真正的 `Spec.BuildBattleSpec`（清洗 / 缺省值与 Node 同源）。</summary>
        public static Dictionary<string, object> BuildWaves(Dictionary<string, object> tables,
            string waveId = WavesId, string stageId = WavesStage)
            => Spec.BuildBattleSpec(WavesOptions(tables, waveId, stageId));

        static string FirstKey(Dictionary<string, object> d)
        {
            string key = null;
            foreach (var k in d.Keys)
                if (key == null || string.CompareOrdinal(k, key) < 0) key = k;
            return key;
        }
    }
}
