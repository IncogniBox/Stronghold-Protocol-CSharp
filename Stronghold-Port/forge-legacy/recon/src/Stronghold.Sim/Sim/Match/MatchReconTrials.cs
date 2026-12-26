// Stronghold.Sim / Match/MatchReconTrials.cs
//
// 逐行移植自原工程 server/match/match/reconTrials.js —— 重构模拟的「试炼首领」：
// 1. `ReconTrialBossFor(r)`：这一回合该出哪个候选（座位序里第一个合法 choice id 赢；没人交就从独占流
//    `deriveSeed(seed, 'recon-trial')` 抽一条；人数不足的组先剔掉）；
// 2. `ReconBossSpawnKeyFor` / `ReconBossWaveFor`：首领回合把波次里 `tag:'boss'` 的那条换成「·重构」记录
//    （多 key 组按 boss 场地分场；隐秘核心的官方部件先摘掉）；
// 3. `ReconTrialSpawnsFor`：普通回合追加的出怪（一条选择可能两只）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>试炼首领需要的一局（JS 的 `m`）。</summary>
    public interface IMatchReconTrialsHost
    {
        IMatchGameData GData { get; }
        IEnumerable<IMatchReconPlayer> Order { get; }
        /// <summary>`m.reconChoices`：playerId → `{ bosses: { "<round>": choiceId } }`。</summary>
        Dictionary<string, object> ReconChoices { get; }
        double Seed { get; }
    }

    public static class MatchReconTrials
    {
        /// <summary>追加的试炼首领在回合开始后几游戏秒入场。</summary>
        public const double RECON_TRIAL_SPAWN_TIME = 3;

        /// <summary>抽签流的名字（独占一口流，不动别人的随机数）。</summary>
        const string TRIAL_STREAM = "recon-trial";

        /// <summary>追加出怪用的路线下标（本回合波次的第一条）。</summary>
        const int TRIAL_ROUTE_INDEX = 0;

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static List<object> Arr(object o) => o as List<object>;
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && Math.Floor(d) == d;

        static Dictionary<string, object> Shallow(Dictionary<string, object> d)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (d != null) foreach (var kv in d) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>这一回合候选里 `id` 匹配的那一条（没有则 null）。</summary>
        static ReconTrialChoice ChoiceById(int r, string id)
        {
            if (!ReconModes.RECON_TRIAL_BOSSES.TryGetValue(r, out var choices)) return null;
            return choices.FirstOrDefault(c => c != null && c.id == id);
        }

        /// <summary>这一个回合该出哪一个候选（返回 choice id；没有则 null）。</summary>
        public static string ReconTrialBossFor(IMatchReconTrialsHost m, int r)
        {
            var gd = m.GData;
            if (gd == null || !gd.IsRecon) return null;
            if (!ReconModes.RECON_TRIAL_BOSSES.TryGetValue(r, out var choices) || choices == null || choices.Count == 0)
                return null;
            int players = m.Order?.Count() ?? 0;
            var usable = choices.Where(c => !(c.minPlayers.HasValue && players < c.minPlayers.Value)).ToList();
            if (usable.Count == 0) return null;
            foreach (var ps in m.Order ?? Enumerable.Empty<IMatchReconPlayer>())
            {
                var c = m.ReconChoices != null && m.ReconChoices.TryGetValue(ps.PlayerId, out var own) ? Obj(own) : null;
                var bosses = Obj(Get(c, "bosses"));
                var pick = Get(bosses, r.ToString(System.Globalization.CultureInfo.InvariantCulture)) as string;
                if (pick != null && usable.Any(ch => ch.id == pick)) return pick;
            }
            var rng = Rng.Create(Rng.DeriveSeed(m.Seed, TRIAL_STREAM));
            var drawn = rng.Pick(usable);
            return drawn?.id;
        }

        /// <summary>首领回合用来替换抽到的那只首领的 enemy key：候选的第一个 key。</summary>
        public static string ReconBossSpawnKeyFor(IMatchReconTrialsHost m, int r)
        {
            string id = ReconTrialBossFor(m, r);
            var choice = id != null ? ChoiceById(r, id) : null;
            return choice != null && choice.keys.Count > 0 ? choice.keys[0] : null;
        }

        /// <summary>把首领回合波次里 `tag:'boss'` 的那一条换成候选的 key（其它出怪原样保留）。</summary>
        public static Dictionary<string, object> ReconBossWaveFor(IMatchReconTrialsHost m, int r,
            Dictionary<string, object> wave, int areaIndex = 0)
        {
            string id = ReconTrialBossFor(m, r);
            var choice = id != null ? ChoiceById(r, id) : null;
            if (choice == null || choice.keys.Count == 0 || wave == null || Arr(Get(wave, "spawns")) == null) return wave;
            var spawns0 = Arr(Get(wave, "spawns"));
            // 隐秘核心模板自带的官方部件属于官方那只首领；·重构首领自己带部件时由下面追加。
            var cleaned = Shallow(wave);
            cleaned["spawns"] = spawns0.Where(s => !Equals(Get(s, "tag"), "part")).ToList();
            wave = cleaned;
            spawns0 = Arr(Get(wave, "spawns"));

            // 多 key 组按 boss 场地分场。
            if (choice.id == "enemy_ws_recon_shp_group" && areaIndex <= 0)
            {
                var bossSpawn = spawns0.FirstOrDefault(s => Equals(Get(s, "tag"), "boss"));
                var tpl = Obj(bossSpawn) ?? Obj(spawns0.Count > 0 ? spawns0[0] : null) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                string key1 = choice.keys.Count > 1 ? choice.keys[1] : choice.keys[0];
                var solo = Shallow(tpl);
                solo["key"] = key1;
                solo["enemyKey"] = key1;
                solo["count"] = 1.0;
                solo["interval"] = 0.0;
                solo["tag"] = "boss";
                solo["actionIndex"] = IsInt(Get(tpl, "actionIndex")) ? (object)Json.Num(Get(tpl, "actionIndex")) : null;
                solo["preview"] = MatchWaves.PreviewInfo(m.GData, key1, Obj(Get(tpl, "route")), true, true);
                var outp = Shallow(wave);
                outp["spawns"] = spawns0.Where(s => !Equals(Get(s, "tag"), "boss")).Cast<object>().ToList();
                ((List<object>)outp["spawns"]).Add(solo);
                return outp;
            }

            List<string> keys;
            if (choice.id == "enemy_ws_recon_ama_group")
                keys = new List<string> { areaIndex == 0 ? At(choice, 2) : areaIndex == 1 ? At(choice, 0) : At(choice, 1) };
            else if (choice.id == "enemy_ws_recon_sui_group")
                keys = new List<string> { choice.keys[Math.Min(Math.Max(0, areaIndex), choice.keys.Count - 1)] };
            else if (choice.id == "enemy_ws_recon_shp_group")
                keys = areaIndex >= 1 ? new List<string>(choice.keys) : new List<string>();
            else
                keys = new List<string>(choice.keys);

            if (keys.Count == 0 || keys[0] == null)
            {
                var outp = Shallow(wave);
                outp["spawns"] = spawns0.Where(s => !Equals(Get(s, "tag"), "boss")).ToList();
                return outp;
            }

            string key = keys[0];
            var boss = spawns0.FirstOrDefault(s => Equals(Get(s, "tag"), "boss"));
            var spawns = spawns0.Select(s =>
            {
                if (!Equals(Get(s, "tag"), "boss")) return s;
                var copy = Shallow(Obj(s));
                copy["key"] = key;
                copy["enemyKey"] = key;
                copy["preview"] = MatchWaves.PreviewInfo(m.GData, key, Obj(Get(s, "route")), true, true);
                return (object)copy;
            }).ToList();

            var extra = keys.Skip(1).ToList();
            if (extra.Count == 0)
            {
                var outp = Shallow(wave);
                outp["spawns"] = spawns;
                return outp;
            }
            var tplBoss = Obj(boss) ?? Obj(spawns0.Count > 0 ? spawns0[0] : null) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i < extra.Count; i++)
            {
                string k = extra[i];
                var companion = Shallow(tplBoss);
                companion["key"] = k;
                companion["enemyKey"] = k;
                companion["count"] = 1.0;
                companion["interval"] = 0.0;
                companion["tag"] = "part";
                companion["countInTotal"] = false;
                companion["actionIndex"] = IsInt(Get(tplBoss, "actionIndex"))
                    ? (object)(Json.Num(Get(tplBoss, "actionIndex")) + i + 1)
                    : null;
                companion["preview"] = MatchWaves.PreviewInfo(m.GData, k, Obj(Get(tplBoss, "route")), false, true);
                spawns.Add(companion);
            }
            var outp2 = Shallow(wave);
            outp2["spawns"] = spawns;
            return outp2;
        }

        static string At(ReconTrialChoice c, int i) => i < c.keys.Count ? c.keys[i] : null;

        /// <summary>这一回合的追加出怪列表（没有试炼首领 / 首领回合 ⇒ 空）。</summary>
        public static List<Dictionary<string, object>> ReconTrialSpawnsFor(IMatchReconTrialsHost m, int r, bool isBoss = false)
        {
            var outp = new List<Dictionary<string, object>>();
            if (isBoss || m.GData == null || !m.GData.IsRecon) return outp;
            string id = ReconTrialBossFor(m, r);
            var choice = id != null ? ChoiceById(r, id) : null;
            if (choice == null || choice.keys == null) return outp;
            foreach (var enemyKey in choice.keys)
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemyKey"] = enemyKey,
                    ["time"] = RECON_TRIAL_SPAWN_TIME,
                    ["count"] = 1.0,
                    ["interval"] = 0.0,
                    ["routeIndex"] = (double)TRIAL_ROUTE_INDEX,
                });
            return outp;
        }
    }
}
