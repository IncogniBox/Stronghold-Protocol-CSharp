// Stronghold.Sim / Match/MatchWaves.cs
//
// 逐行移植自原工程 server/match/waves.js 的**纯工具 / 路线 / 联防**部分（第 525 批）：
//   * 常量（ACLOON / DEFAULT_PLACEHOLDERS / MIN_ACTION_INTERVAL_RATIO / MAX_ACTION_UNITS / 联防的两格步长）；
//   * weightedPick / roundHalfEven；
//   * 敌方属性（isFlyKey / attrPower / beFactor / replacedCount / classOf）；
//   * 预览坑位（gateOf / previewInfo / previewOf）；
//   * 路线选择（routeByMotion）；
//   * 联防出怪（hostAction / buildUniteWave）。
// 回合抽取与普通 / boss 波次（setupMatchWaves / pickRoundEntry / makeTypeSchedule / templateSpawns /
// buildNormalWave / buildBossWave / bountyPlan / withBounties）留给下一批。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>server/match/waves.js 的移植。</summary>
    public static class MatchWaves
    {
        public const string ACLOON = "enemy_9012_acloon";
        public const double MIN_ACTION_INTERVAL_RATIO = 0.05;
        /// <summary>一个波次动作最多出几只（PLUGIN_ACTION_UNITS）。</summary>
        public const double MAX_ACTION_UNITS = PluginLimits.PLUGIN_ACTION_UNITS;
        /// <summary>联防：每位主人的起跑偏移（客户端 ACTION_INTERVAL_FOR_UID）。</summary>
        public const double UNITE_OWNER_STEP = 0.5;
        /// <summary>联防：单个单位的步长上限（客户端 MAX_ACTION_INTERVAL_FOR_UID）。</summary>
        public const double UNITE_MAX_UNIT_STEP = 5;

        /// <summary>预览的上方锚点行（(18,7)；下方锚点 (15,7)）与客户端行偏移。</summary>
        public const int PEN_UPPER_ROW = 18;
        public const int PREVIEW_ROW_OFFSET = 6;
        public const int PREVIEW_ROW_OFFSET_LEADER = 13;

        /// <summary>boss 场地中线列（0.4 waves.js 的 BOSS_MID_COL：目标列 2–3 / 17）。</summary>
        public const double BOSS_MID_COL = 10;

        /// <summary>占位符的默认槽位（factions.generation.placeholders 缺省时）。</summary>
        public static readonly Dictionary<string, Dictionary<string, object>> DEFAULT_PLACEHOLDERS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["N"] = Slot("normal", false), ["E"] = Slot("elite", false), ["S"] = Slot("special", false),
                ["NF"] = Slot("normal", true), ["EF"] = Slot("elite", true), ["SF"] = Slot("special", true),
            };

        static Dictionary<string, object> Slot(string cls, bool fly)
            => new Dictionary<string, object>(StringComparer.Ordinal) { ["cls"] = cls, ["fly"] = fly };

        // ---- 基础助手 -------------------------------------------------------------------------------------------------

        /// <summary>按权重取 [id, weight] 对（JS `Math.max(0, Number(w) || 0)`）。</summary>
        public static string WeightedPick(Rng rng, IReadOnlyList<KeyValuePair<string, object>> pairs)
        {
            if (pairs == null) return null;
            double total = 0;
            foreach (var p in pairs) total += Math.Max(0, Json.Num(p.Value));
            if (total <= 0) return pairs.Count > 0 ? pairs[0].Key : null;
            double r = rng.Next() * total;
            foreach (var p in pairs)
            {
                r -= Math.Max(0, Json.Num(p.Value));
                if (r < 0) return p.Key;
            }
            return pairs[pairs.Count - 1].Key;
        }

        /// <summary>C# Math.Round(double)：银行家舍入（half to even）。</summary>
        public static double RoundHalfEven(double x)
        {
            double f = Math.Floor(x);
            double d = x - f;
            if (d == 0.5) return f % 2 == 0 ? f : f + 1;
            return Math.Floor(x + 0.5);
        }

        static Dictionary<string, object> Gen(IMatchGameData gd)
        {
            var f = gd?.Factions;
            return Json.Get(f, "generation") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        static double IntOr(object v, double d)
            => v is double x && MatchBoard.IsInteger(x) && x > 0 ? x : d;

        // ---- 敌方属性 -------------------------------------------------------------------------------------------------

        /// <summary>敌人键的官方移动类别（randomEnemyAttributeDict.isFlyEnemy，否则看 motion）。</summary>
        public static bool IsFlyKey(IMatchGameData gd, string key)
        {
            var e = gd?.Enemy(key);
            if (e == null) return false;
            var fly = Json.Get(e, "isFlyEnemy");
            if (fly is bool b) return b;
            var st = Json.Get(e, "stats") as Dictionary<string, object>;
            return (Json.Get(st, "motion") as string) == "FLY";
        }

        /// <summary>官方属性战力 P(k)（float32），enemies.json `attrPower`；缺省时由 stats 反推。</summary>
        public static double AttrPower(IMatchGameData gd, string key)
        {
            var e = gd?.Enemy(key);
            if (e == null) return 0;
            var ap = Json.Get(e, "attrPower");
            if (ap is double apd && !double.IsNaN(apd) && !double.IsInfinity(apd)) return apd;
            var s = Json.Get(e, "stats") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var bf = Json.Get(Gen(gd), "beFactors") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double N(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : 0;
            double F(double v) => (float)v;
            double p = F(F(F(N(Json.Get(s, "atk")) * NumOr(Json.Get(bf, "atk"), 5))
                + F(N(Json.Get(s, "maxHp")) * NumOr(Json.Get(bf, "hp"), 1)))
                + F(N(Json.Get(s, "def")) * NumOr(Json.Get(bf, "def"), 3)));
            p = F(p + F(NumOr(Json.Get(bf, "res"), 3) * N(Json.Get(s, "res"))));
            return p;
        }

        static double NumOr(object v, double d)
        {
            double n = Json.Num(v);
            return double.IsNaN(n) ? d : n;
        }

        /// <summary>enemies.json `beFactor`（缺失 / ≤ 0 → 1）。</summary>
        public static double BeFactor(IMatchGameData gd, string key)
        {
            var v = Json.Get(gd?.Enemy(key), "beFactor");
            return v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d > 0 ? d : 1;
        }

        /// <summary>
        /// 一个 n 只模板敌人的占位符动作换新键后变成几只（客户端 `_CalculateEnemyCountByBattleEffectiveness`）：
        /// clamp(roundHalfEven(f32(f32(f32(n·P(t))/f(t)) / f32(P(new)/f(new)))), min, max)。
        /// </summary>
        public static double ReplacedCount(IMatchGameData gd, string tplKey, double n, string newKey)
        {
            var g = Gen(gd);
            double min = Math.Max(1, Math.Min(MAX_ACTION_UNITS, IntOr(Json.Get(g, "minReplacedEnemyCount"), 1)));
            double max = Math.Max(1, Math.Min(MAX_ACTION_UNITS, IntOr(Json.Get(g, "maxReplacedEnemyCount"), 5)));
            double F(double v) => (float)v;
            double origin = F(F(n * AttrPower(gd, tplKey)) / BeFactor(gd, tplKey));
            double unit = F(AttrPower(gd, newKey) / BeFactor(gd, newKey));
            if (!(unit > 0)) return min;
            double ratio = F(origin / unit);
            return Math.Max(min, Math.Min(max, RoundHalfEven(ratio)));
        }

        /// <summary>没有占位槽的敌人（模板里的字面键 / 悬赏追加）的槽位类别。</summary>
        public static string ClassOf(IMatchGameData gd, string enemyKey)
        {
            var e = gd?.Enemy(enemyKey);
            bool fly = IsFlyKey(gd, enemyKey);
            bool elite = e != null && (Json.Get(e, "rank") as string) == "ELITE";
            if (fly) return elite ? "EF" : "NF";
            return elite ? "E" : "N";
        }

        // ---- 预览 -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// 路线起点的 'upper' | 'lower' 预览区（客户端 AutoChessEnemyPreviewManager）：目标行 = 起点行 + 6
        /// （领袖回合 + 13）；锚点行 ≤ 目标行里曼哈顿最近的一个 —— (18,7) 上、(15,7) 下。
        /// </summary>
        public static string GateOf(object start, bool? leader = null)
        {
            object r = start is List<object> a && a.Count > 0 ? a[0] : null;
            if (!(r is double rd) || double.IsNaN(rd) || double.IsInfinity(rd)) return "lower";
            bool lead = leader ?? rd <= 8;
            double target = rd + (lead ? PREVIEW_ROW_OFFSET_LEADER : PREVIEW_ROW_OFFSET);
            return target >= PEN_UPPER_ROW ? "upper" : "lower";
        }

        static bool IsLeaderTemplate(Dictionary<string, object> tpl)
        {
            if (tpl == null) return false;
            var k = Json.Get(tpl, "kind") as string;
            return k == "boss" || k == "hidden";
        }

        /// <summary>`preview` = { gate, start, fly, elite, boss }。</summary>
        public static Dictionary<string, object> PreviewInfo(IMatchGameData gd, string key,
            Dictionary<string, object> route, bool boss = false, bool? leader = null)
        {
            var e = gd?.Enemy(key);
            List<object> start = null;
            var s = Json.Get(route, "start") as List<object>;
            if (s != null) start = s.Take(2).ToList();
            var rank = Json.Get(e, "rank") as string;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["gate"] = GateOf(start, leader),
                ["start"] = start,
                ["fly"] = IsFlyKey(gd, key),
                ["elite"] = e != null && !string.IsNullOrEmpty(rank) && rank != "NORMAL",
                ["boss"] = boss,
            };
        }

        /// <summary>
        /// 「全量模拟」面板现场添加的一条出怪（与波次表里的一条同形）：预览与战斗读的是同一份 `wave.spawns`。
        /// </summary>
        public static Dictionary<string, object> DevSpawnSpec(IMatchGameData gd, string enemyKey, int count,
            int routeIndex, List<object> routes)
        {
            Dictionary<string, object> route = null;
            if (routes != null && routeIndex >= 0 && routeIndex < routes.Count)
                route = routes[routeIndex] as Dictionary<string, object>;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["time"] = 0.0,
                ["enemyKey"] = enemyKey,
                ["routeIndex"] = (double)routeIndex,
                ["count"] = (double)count,
                ["interval"] = 2.0,
                ["mods"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["slot"] = ClassOf(gd, enemyKey),
                },
                ["actionIndex"] = 0.0,
                ["preview"] = PreviewInfo(gd, enemyKey, route),
            };
        }

        /// <summary>
        /// nextEnemies 预告：每个出怪动作一条（部位略过），按时间排序；领袖条目带它的出生格 `start`。
        /// </summary>
        public static List<object> PreviewOf(IEnumerable<object> spawns)
        {
            var outp = new List<object>();
            int seq = 0;
            foreach (var o in spawns ?? Enumerable.Empty<object>())
            {
                var s = o as Dictionary<string, object>;
                if (s == null) continue;
                if (!(Json.Get(s, "enemyKey") is string key)) continue;
                var tagRaw = Json.Get(s, "tag") as string;
                if (tagRaw == "part") continue;
                string tag = tagRaw == "boss" ? "boss" : tagRaw == "bounty" ? "bounty" : null;
                var pv = Json.Get(s, "preview") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var startArr = Json.Get(pv, "start") as List<object>;
                var start = startArr != null && startArr.Count >= 2 ? startArr : null;
                string gate = (Json.Get(pv, "gate") as string) == "upper" ? "upper" : "lower";
                var e = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemyKey"] = key,
                    ["count"] = Math.Max(1, Math.Truncate(NumOrZero(Json.Get(s, "count")) == 0 ? 1 : NumOrZero(Json.Get(s, "count")))), // Number(count) || 1
                    ["gate"] = gate,
                    ["t"] = Math.Max(0, NumOrZero(Json.Get(s, "time"))),
                    ["fly"] = Json.Truthy(Json.Get(pv, "fly")),
                    ["elite"] = Json.Truthy(Json.Get(pv, "elite")) || tag == "boss",
                    ["boss"] = tag == "boss",
                    ["source"] = tag == "bounty" ? "bounty" : "wave",
                    ["tag"] = tag,
                };
                if (tag == "boss" && start != null && start.All(v => v is double d && !double.IsNaN(d) && !double.IsInfinity(d)))
                    e["start"] = new List<object> { start[0], start[1] };
                e["_seq"] = (double)seq++;
                outp.Add(e);
            }
            var sorted = outp
                .Select(x => (Dictionary<string, object>)x)
                .OrderBy(x => Json.Num(x["t"]))
                .ThenBy(x => Json.Num(x["_seq"]))
                .ToList();
            var result = new List<object>();
            foreach (var e in sorted)
            {
                e.Remove("_seq");
                result.Add(e);
            }
            return result;
        }

        /// <summary>`Number(v) || 0`（NaN / 空 → 0）。</summary>
        public static double NumOrZero(object v)
        {
            double n = Json.Num(v);
            return double.IsNaN(n) ? 0 : n;
        }

        // ---- 路线 -----------------------------------------------------------------------------------------------------

        static List<object> RoutesOf(Dictionary<string, object> wave)
            => Json.Get(wave, "routes") as List<object> ?? new List<object>();

        static bool MotionOk(object r, bool fly)
        {
            var motion = r is Dictionary<string, object> d ? Json.Get(d, "motion") as string : null;
            return r != null && (fly ? motion == "FLY" : motion != "FLY" && motion != "E_NUM");
        }

        static bool EndOnSide(object r, string side, double mid)
        {
            if (side != "L" && side != "R") return true;
            var end = r is Dictionary<string, object> d ? Json.Get(d, "end") as List<object> : null;
            if (end == null || end.Count < 2) return false;
            double c = Json.Num(end[1]);
            return side == "R" ? c > mid : c < mid;
        }

        /// <summary>移动方式匹配的第一条模板路线（`side` 优先终点在该半场的；找不到退 0）。</summary>
        public static int RouteByMotion(List<object> routes, bool fly, string side = null)
        {
            var list = routes ?? new List<object>();
            if (side == "L" || side == "R")
            {
                for (int i = 0; i < list.Count; i++)
                    if (MotionOk(list[i], fly) && EndOnSide(list[i], side, BOSS_MID_COL)) return i;
            }
            for (int i = 0; i < list.Count; i++) if (MotionOk(list[i], fly)) return i;
            return 0;
        }

        // ---- 自绘地图的路线（0.4 已随 shared/layout.js 一起退场） ----------------------------------------------------

        // ---- 联防出怪 -------------------------------------------------------------------------------------------------

        public sealed class HostActionInfo
        {
            public int index;
            public Dictionary<string, object> s;
        }

        /// <summary>
        /// 追加出来的敌人加入的模板动作（客户端 `_GetSpEnemyActionData`）：该移动方式普通占位符的第一条 SPAWN
        /// 动作（召唤物用 T / TF），否则第一条 SPAWN。
        /// </summary>
        public static HostActionInfo HostAction(IMatchGameData gd, Dictionary<string, object> wave, bool fly, bool token = false)
        {
            var tpl = wave != null && Json.Get(wave, "templateId") is string id ? gd.Wave(id) : null;
            var list = Json.Get(tpl, "spawns") as List<object> ?? new List<object>();
            var ts = Json.Get(gd.Factions, "templateSlots") as Dictionary<string, object>;
            var want = token ? Json.Get(ts, fly ? "TF" : "T") : Json.Get(ts, fly ? "NF" : "N");
            int first = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i] as Dictionary<string, object>;
                if (s == null) continue;
                if (Json.Get(s, "action") is string act && act.ToUpperInvariant() != "SPAWN") continue;
                if (first < 0) first = i;
                var k = Json.Get(s, "key") ?? Json.Get(s, "enemyKey");
                if (k is string ks && want is string ws && ks == ws) return new HostActionInfo { index = i, s = s };
            }
            return first >= 0 ? new HostActionInfo { index = first, s = list[first] as Dictionary<string, object> } : null;
        }

        /// <summary>
        /// 联防出怪（客户端 GenerateHelpBattleEnemyData / _GetSpEnemyActionData /
        /// _CalculateActionPredelayConsiderUid）：每条漏怪变成宿主动作上的 1 只；按主人分组，W = count·interval、
        /// M = 最大主人组，step = min(max(W/M, 0.05·W), 5)，第 k 位主人的第 i 只在 t0 + k·0.5 + i·step 出。
        /// </summary>
        public static Dictionary<string, object> BuildUniteWave(IMatchGameData gd,
            IEnumerable<Dictionary<string, object>> leaked, int helperCount, double timeLimit)
        {
            var unite = gd?.Unite;
            var templates = Json.Get(unite, "templates") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["1"] = "act1autochess_escaped_single",
                    ["2"] = "act1autochess_escaped_multi",
                };
            string templateId = Json.Get(templates, helperCount.ToString()) as string;
            var tpl = templateId != null ? gd?.Wave(templateId) : null;
            var routes = RoutesOf(tpl);
            var ts = Json.Get(gd?.Factions, "templateSlots") as Dictionary<string, object>;
            var list = Json.Get(tpl, "spawns") as List<object> ?? new List<object>();
            bool IsSpawn(Dictionary<string, object> s)
                => s != null && !(Json.Get(s, "action") is string act && act.ToUpperInvariant() != "SPAWN");

            int HostIndex(bool fly, bool token)
            {
                var want = token ? Json.Get(ts, fly ? "TF" : "T") : Json.Get(ts, fly ? "NF" : "N");
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i] as Dictionary<string, object>;
                    if (!IsSpawn(s)) continue;
                    var k = Json.Get(s, "key") ?? Json.Get(s, "enemyKey");
                    if (k is string ks && want is string ws && ks == ws) return i;
                }
                return list.Count > 0 ? 0 : -1;
            }

            var order = new List<int>();
            var groups = new Dictionary<int, List<KeyValuePair<string, List<Dictionary<string, object>>>>>();
            var flyOf = new Dictionary<int, bool>();
            foreach (var l in leaked ?? Enumerable.Empty<Dictionary<string, object>>())
            {
                if (l == null) continue;
                var enemyKey = Json.Get(l, "enemyKey") as string;
                if (gd?.Enemy(enemyKey) == null) continue;
                bool fly = IsFlyKey(gd, enemyKey);
                var tokRaw = Json.Get(l, "isToken");
                bool token = tokRaw is bool tb && tb || Json.Get(gd.Enemy(enemyKey), "tokenOnly") is bool ot && ot;
                int idx = HostIndex(fly, token);
                if (!groups.TryGetValue(idx, out var owners))
                {
                    owners = new List<KeyValuePair<string, List<Dictionary<string, object>>>>();
                    groups[idx] = owners;
                    order.Add(idx);
                    flyOf[idx] = fly;
                }
                var owner = Json.Get(l, "sourcePlayerId") as string ?? "";
                var slot = owners.FirstOrDefault(kv => kv.Key == owner);
                if (slot.Value == null)
                {
                    slot = new KeyValuePair<string, List<Dictionary<string, object>>>(owner, new List<Dictionary<string, object>>());
                    owners.Add(slot);
                }
                slot.Value.Add(l);
            }

            var spawns = new List<object>();
            foreach (int idx in order)
            {
                var owners = groups[idx];
                var a = idx >= 0 && idx < list.Count ? list[idx] as Dictionary<string, object> : null;
                double t0 = a != null ? Math.Max(0, NumOrZero(Json.Get(a, "time"))) : 3;
                double window = a != null
                    ? Math.Max(1, Json.Get(a, "count") is double c && MatchBoard.IsInteger(c) ? c : 1)
                      * Math.Max(0, NumOrZero(Json.Get(a, "interval")))
                    : 40;
                double most = 1;
                foreach (var units in owners) most = Math.Max(most, units.Value.Count);
                double step = Math.Min(Math.Max(window / most, MIN_ACTION_INTERVAL_RATIO * window), UNITE_MAX_UNIT_STEP);
                int routeIndex = a != null && Json.Get(a, "routeIndex") is double ri && MatchBoard.IsInteger(ri)
                    ? (int)ri
                    : RouteByMotion(routes, flyOf[idx]);
                if (routeIndex < 0 || routeIndex >= routes.Count) routeIndex = 0;
                int k = 0;
                foreach (var units in owners)
                {
                    double start = t0 + k * UNITE_OWNER_STEP;
                    for (int i = 0; i < units.Value.Count; i++)
                    {
                        var l = units.Value[i];
                        var mods = Json.Get(l, "mods") as Dictionary<string, object>;
                        var spec = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["time"] = start + i * step,
                            ["enemyKey"] = Json.Get(l, "enemyKey"),
                            ["routeIndex"] = (double)routeIndex,
                            ["count"] = 1.0,
                            ["interval"] = 0.0,
                            ["mods"] = mods != null
                                ? Copy(mods)
                                : new Dictionary<string, object>(StringComparer.Ordinal)
                                {
                                    ["slot"] = ClassOf(gd, Json.Get(l, "enemyKey") as string),
                                },
                            ["sourcePlayerId"] = Json.Get(l, "sourcePlayerId"),
                            ["preview"] = PreviewInfo(gd, Json.Get(l, "enemyKey") as string,
                                routeIndex >= 0 && routeIndex < routes.Count ? routes[routeIndex] as Dictionary<string, object> : null),
                        };
                        if (idx >= 0) spec["actionIndex"] = (double)idx;
                        var bounty = Json.Get(l, "bounty") as Dictionary<string, object>;
                        if (bounty != null && NumOrZero(Json.Get(bounty, "coins")) > 0)
                            spec["bounty"] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["coins"] = Json.Get(bounty, "coins"),
                                ["ownerPlayerId"] = Json.Get(bounty, "ownerPlayerId") ?? Json.Get(l, "sourcePlayerId"),
                            };
                        if ((Json.Get(l, "tag") as string) == "bounty") spec["tag"] = "bounty";
                        spawns.Add(spec);
                    }
                    k++;
                }
            }
            var sorted = spawns.Select(x => (Dictionary<string, object>)x)
                .OrderBy(x => Json.Num(x["time"]));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["templateId"] = templateId,
                ["spawns"] = sorted.Cast<object>().ToList(),
                ["routes"] = routes,
            };
        }

        // ---- 模式抽取与回合表 -----------------------------------------------------------------------------------------

        /// <summary>占位符键 → { slot, cls, fly }（generation.placeholders，否则由 templateSlots 拼）。</summary>
        public static Dictionary<string, object> PlaceholderMap(IMatchGameData gd)
        {
            var g = Gen(gd);
            if (Json.Get(g, "placeholders") is Dictionary<string, object> ph) return ph;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var ts = Json.Get(gd?.Factions, "templateSlots") as Dictionary<string, object>;
            if (ts == null) return outp;
            foreach (var kv in ts)
            {
                if (!DEFAULT_PLACEHOLDERS.TryGetValue(kv.Key, out var def)) continue;
                var rec = new Dictionary<string, object>(StringComparer.Ordinal) { ["slot"] = kv.Key };
                foreach (var d in def) rec[d.Key] = d.Value;
                if (kv.Value is string key) outp[key] = rec;
            }
            return outp;
        }

        static double FirstHalfMax(IMatchGameData gd)
            => IntOr(Json.Get(Gen(gd), "firstHalfMaxRound"),
                Math.Floor(IntOr(Json.Get(Gen(gd), "maxLevelCnt"), 15) / 2));

        static List<Dictionary<string, object>> EntryList(IMatchGameData gd)
        {
            var e = Json.Get(gd?.Factions, "entries") as Dictionary<string, object>;
            if (e == null) return new List<Dictionary<string, object>>();
            return e.Values.OfType<Dictionary<string, object>>()
                .Where(x => Json.Get(x, "key") is string)
                .OrderBy(x => (string)Json.Get(x, "key"), StringComparer.Ordinal)
                .ToList();
        }

        public sealed class RoundPickInfo
        {
            public int round;
            public string type;
            public string key;
            public string normal;
            public string elite;
            public bool fly;
            public bool firstHalf;

            public Dictionary<string, object> ToDict() => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["round"] = (double)round, ["type"] = type, ["key"] = key, ["normal"] = normal,
                ["elite"] = elite, ["fly"] = fly, ["firstHalf"] = firstHalf,
            };
        }

        /// <summary>
        /// 一个类型的回合 pick（客户端 `_GenerateRandomEnemyData`）：该类型该半区、特殊键未被模式停用的加权条目，
        /// 外加随机的普通 / 精锐键（永不被模式过滤）。
        /// </summary>
        public static RoundPickInfo PickRoundEntry(IMatchGameData gd, Rng rng, string type, int round)
        {
            bool half = round <= FirstHalfMax(gd);
            var inactive = gd?.InactiveEnemies ?? new HashSet<string>(StringComparer.Ordinal);
            bool Ok(Dictionary<string, object> e)
            {
                var k = Json.Get(e, "key") as string;
                return (Json.Get(e, "type") as string) == type
                    && Json.Truthy(Json.Get(e, "firstHalf")) == half
                    && k != null && k != ACLOON && gd.Enemy(k) != null && !inactive.Contains(k);
            }
            var cands = EntryList(gd).Where(Ok).ToList();
            if (cands.Count == 0 && type != "SPECIAL") return PickRoundEntry(gd, rng, "SPECIAL", round);
            if (cands.Count == 0) return null;
            var pairs = cands.Select((e, i) =>
                    new KeyValuePair<string, object>(i.ToString(), Json.Get(e, "weight") ?? 1.0))
                .ToList();
            var idxStr = WeightedPick(rng, pairs);
            int idx = int.TryParse(idxStr, out var parsed) ? parsed : 0;
            var pickE = cands[Math.Max(0, Math.Min(cands.Count - 1, idx))];

            string PickKey(object list)
            {
                var keys = (list as List<object> ?? new List<object>())
                    .Select(x => x as string ?? Json.Get(x as Dictionary<string, object>, "key") as string)
                    .Where(k => k != null && gd.Enemy(k) != null && k != ACLOON)
                    .ToList();
                return keys.Count > 0 ? keys[(int)Math.Floor(rng.Next() * keys.Count)] : null;
            }

            var fly = Json.Get(pickE, "fly");
            var key = Json.Get(pickE, "key") as string;
            return new RoundPickInfo
            {
                round = round,
                type = Json.Get(pickE, "type") as string,
                key = key,
                normal = PickKey(Json.Get(pickE, "N")),
                elite = PickKey(Json.Get(pickE, "E")),
                fly = fly is bool b ? b : IsFlyKey(gd, key),
                firstHalf = half,
            };
        }

        /// <summary>
        /// 回合类型排程：每个选中类型 × 它的槽位数，其余填 SPECIAL，然后洗牌。
        /// </summary>
        public static List<string> MakeTypeSchedule(IMatchGameData gd, Rng rng, List<string> factions)
        {
            var g = Gen(gd);
            var maxD = Math.Min(256, Math.Max(0, IntOr(Json.Get(g, "maxLevelCnt"), 15)));
            int max = (int)maxD;
            string fill = Json.Get(g, "fillType") as string
                ?? (Json.Get(g, "alwaysIncludedType") as string ?? "SPECIAL");
            var types = Json.Get(gd.Factions, "types") as Dictionary<string, object>;
            var slots = new List<string>(max);
            for (int i = 0; i < max; i++) slots.Add(null);
            var rest = new List<string>();
            foreach (var t in factions)
            {
                var typeRec = Json.Get(types, t) as Dictionary<string, object>;
                double want = IntOr(Json.Get(typeRec, "count"), 3);
                int n = Math.Max(0, (int)want);
                for (int i = 0; i < n; i++) rest.Add(t);
            }
            while (rest.Count < max) rest.Add(fill);
            if (rest.Count > max) rest.RemoveRange(max, rest.Count - max);
            rng.Shuffle(rest);
            for (int i = 0, k = 0; i < max; i++) if (slots[i] == null) slots[i] = k < rest.Count ? rest[k++] : fill;
            return slots;
        }

        /// <summary>从 setup 的 rng 状态里派生一条独立的排程流（抽签与调用方后续的抽取都不受影响）。</summary>
        static Rng ScheduleRng(Rng rng)
            => Rng.Create(Rng.DeriveSeed(rng.State(), "waves:schedule"));


        public sealed class MatchWavesSetup
        {
            public string stageId;
            public List<string> factions;
            public string bossId;
            public string hiddenBossId;
            public List<string> typeSlots;
            public List<RoundPickInfo> picks;
        }

        /// <summary>
        /// 一局的敌人设置：地图（按权重的 mode.stages）、三个随机类型（shuffle 取 3）、首领 / 隐藏首领（加权）、
        /// 回合类型排程与每回合的 pick。
        /// </summary>
        public static MatchWavesSetup SetupMatchWaves(IMatchGameData gd, Rng rng)
        {
            // stage
            var stageIds = Json.Get(gd.Mode, "stages") as List<object> ?? new List<object>();
            var stagePairs = new List<KeyValuePair<string, object>>();
            foreach (var ido in stageIds)
            {
                var id = ido as string;
                var s = id != null ? gd.Stage(id) : null;
                if (s == null || (Json.Get(s, "active") is bool act && !act)) continue;
                double w = Json.Num(Json.Get(s, "weight"));
                if (!(w > 0)) continue;
                stagePairs.Add(new KeyValuePair<string, object>(id, Json.Get(s, "weight")));
            }
            string stageId = stagePairs.Count > 0 ? WeightedPick(rng, stagePairs) : null;
            if (stageId == null)
            {
                var any = (gd.StageIds ?? Enumerable.Empty<string>())
                    .Where(id => { var s = gd.Stage(id); return s != null && Json.Truthy(Json.Get(s, "active")); })
                    .OrderBy(x => x, StringComparer.Ordinal)
                    .ToList();
                stageId = any.Count > 0 ? any[0] : null;
            }
            // factions
            var types = Json.Get(gd.Factions, "types") as Dictionary<string, object> ?? new Dictionary<string, object>();
            var specialNum = Json.Get(Gen(gd), "specialEnemyNum");
            int n = specialNum is double sd && MatchBoard.IsInteger(sd) ? (int)sd : 3;
            var random = types.Values.OfType<Dictionary<string, object>>()
                .Where(t => Json.Truthy(Json.Get(t, "involveRandom")))
                .Select(t => Json.Get(t, "type") as string)
                .Where(t => t != null)
                .OrderBy(t => t, StringComparer.Ordinal)
                .ToList();
            var shuffled = random.ToList();
            rng.Shuffle(shuffled);
            var chosen = shuffled.Take(Math.Min(n, random.Count)).ToList();
            double SortId(string t)
            {
                var v = Json.Get(Json.Get(types, t) as Dictionary<string, object>, "sortId");
                return v == null ? 9 : Json.Num(v);
            }
            var factions = chosen.OrderBy(SortId).ToList();
            // bosses
            var bw = gd.BossWeights(false) ?? new List<KeyValuePair<string, object>>();
            string bossId = bw.Count > 0 ? WeightedPick(rng, bw) : null;
            var hw = gd.BossWeights(true) ?? new List<KeyValuePair<string, object>>();
            string hiddenBossId = hw.Count > 0 && gd.HiddenRound != null ? WeightedPick(rng, hw) : null;
            // 回合排程与 pick（独立流）
            var srng = ScheduleRng(rng);
            var typeSlots = MakeTypeSchedule(gd, srng, chosen);
            var picks = new List<RoundPickInfo> { null };
            for (int r = 1; r <= typeSlots.Count; r++)
            {
                picks.Add(PickRoundEntry(gd, srng, typeSlots[r - 1], r));
            }
            return new MatchWavesSetup
            {
                stageId = stageId, factions = factions, bossId = bossId, hiddenBossId = hiddenBossId,
                typeSlots = typeSlots, picks = picks,
            };
        }

        /// <summary>第 r 回合的 pick：setup 里现成的，或给纯 factions 数组现抽（按排程的边缘分布）。</summary>
        public static RoundPickInfo RoundPick(MatchWavesSetup setup, int round)
            => setup != null && round >= 0 && round < setup.picks.Count ? setup.picks[round] : null;

        public static RoundPickInfo RoundPick(IMatchGameData gd, Rng rng, List<string> factions, int round)
        {
            var types = Json.Get(gd?.Factions, "types") as Dictionary<string, object>;
            var g = Gen(gd);
            double max = IntOr(Json.Get(g, "maxLevelCnt"), 15);
            var pairs = factions.Select(t => new KeyValuePair<string, object>(
                t, IntOr(Json.Get(Json.Get(types, t) as Dictionary<string, object>, "count"), 3))).ToList();
            double used = pairs.Sum(p => Json.Num(p.Value));
            string fill = Json.Get(g, "fillType") as string ?? "SPECIAL";
            pairs.Add(new KeyValuePair<string, object>(fill, Math.Max(1, max - used)));
            return PickRoundEntry(gd, rng, WeightedPick(rng, pairs), round);
        }

        /// <summary>第 r 回合的敌人倍率（调用方只对非首领用）。</summary>
        public static Dictionary<string, object> ScaleFor(IMatchGameData gd, int r)
            => gd.EnemyScale(r) ?? new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hpMul"] = 1.0, ["atkMul"] = 1.0, ["speedMul"] = 1.0,
            };

        /// <summary>一回合倍率里非领袖敌人吃的那几项（HP / ATK / 移速，加上有补给线时的 supplyHpMul）。</summary>
        public static Dictionary<string, object> RoundMods(Dictionary<string, object> scale)
        {
            var m = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hpMul"] = Json.Get(scale, "hpMul"),
                ["atkMul"] = Json.Get(scale, "atkMul"),
                ["speedMul"] = Json.Get(scale, "speedMul"),
            };
            if (Json.Get(scale, "supplyHpMul") != null) m["supplyHpMul"] = Json.Get(scale, "supplyHpMul");
            return m;
        }

        // ---- 模板动作 -------------------------------------------------------------------------------------------------

        public sealed class TemplateSpawnsResult
        {
            public List<object> spawns = new List<object>();
            public List<object> actions = new List<object>();
        }

        /// <summary>
        /// 一个模板套上回合 pick 之后的出怪动作。占位符键按 pick 换键，移动类别不同则整条跳过（不出现、不预告）；
        /// 字面键与 T / TF 保持；炎佑永不出场。
        /// </summary>
        public static TemplateSpawnsResult TemplateSpawnsOf(IMatchGameData gd, Dictionary<string, object> tpl,
            int round, RoundPickInfo pick)
        {
            var scale = ScaleFor(gd, round);
            var ph = PlaceholderMap(gd);
            var routes = Json.Get(tpl, "routes") as List<object> ?? new List<object>();
            bool leader = IsLeaderTemplate(tpl);
            var outp = new TemplateSpawnsResult();
            var list = Json.Get(tpl, "spawns") as List<object> ?? new List<object>();
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i] as Dictionary<string, object>;
                if (s == null) continue;
                if (Json.Get(s, "action") is string act && act.ToUpperInvariant() != "SPAWN") continue;
                var key0Raw = Json.Get(s, "key") ?? Json.Get(s, "enemyKey");
                if (!(key0Raw is string key0) || key0 == ACLOON) continue;
                var tag = Json.Get(s, "tag") as string;
                bool isBoss = tag == "boss";
                bool isPart = tag == "part";
                double n = Math.Max(1, Math.Min(50,
                    Json.Get(s, "count") is double c && MatchBoard.IsInteger(c) ? c : 1));
                double interval = Math.Max(0, NumOrZero(Json.Get(s, "interval")));
                double time = Math.Max(0, NumOrZero(Json.Get(s, "time")));
                int routeIndex = Json.Get(s, "routeIndex") is double ri && MatchBoard.IsInteger(ri) ? (int)ri : 0;
                double window = n * interval;
                string key = key0;
                double count = n;
                double step = interval;
                var p = !isBoss && !isPart ? Json.Get(ph, key0) as Dictionary<string, object> : null;
                if (p != null && pick != null)
                {
                    var cls = Json.Get(p, "cls") as string;
                    string newKey = cls == "special" ? pick.key : cls == "elite" ? pick.elite : pick.normal;
                    if (newKey != null && gd.Enemy(newKey) != null)
                    {
                        if (IsFlyKey(gd, newKey) != Json.Truthy(Json.Get(p, "fly")))
                        {
                            // 另一类移动方式：不出场、不发给服务端、不预告（isValid = false）
                            outp.actions.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["index"] = (double)i, ["key"] = null, ["tplKey"] = key0,
                                ["slot"] = Json.Get(p, "slot") ?? Json.Get(s, "slot"),
                                ["time"] = time, ["count"] = 0.0, ["tplCount"] = n, ["window"] = window,
                                ["routeIndex"] = (double)routeIndex, ["valid"] = false, ["server"] = false,
                            });
                            continue;
                        }
                        count = ReplacedCount(gd, key0, n, newKey);
                        step = Math.Max(window / count, MIN_ACTION_INTERVAL_RATIO * window);
                        key = newKey;
                    }
                }
                if (gd.Enemy(key) == null) continue;
                var slotRaw = Json.Get(s, "slot") as string;
                string slot = string.IsNullOrEmpty(slotRaw) ? ClassOf(gd, key) : slotRaw;
                var mods = isBoss
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["atkMul"] = Json.Get(scale, "atkMul"),
                        ["speedMul"] = Json.Get(scale, "speedMul"),
                        ["slot"] = slot,
                    }
                    : RoundMods(scale);
                if (!isBoss) mods["slot"] = slot;
                var spec = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["time"] = time,
                    ["enemyKey"] = key,
                    ["routeIndex"] = (double)routeIndex,
                    ["count"] = count,
                    ["interval"] = count > 1 ? step : 0.0,
                    ["mods"] = mods,
                    ["actionIndex"] = (double)i,
                    ["preview"] = PreviewInfo(gd, key, routeIndex >= 0 && routeIndex < routes.Count
                        ? routes[routeIndex] as Dictionary<string, object> : null, isBoss, leader),
                };
                if (tag != null) spec["tag"] = tag;
                if (Json.Truthy(Json.Get(s, "unharmful")) || isPart) spec["countInTotal"] = false;
                outp.spawns.Add(spec);
                // 客户端 ShouldActionUpToServer：有效、不是领袖、没有随机组
                outp.actions.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["index"] = (double)i, ["key"] = key, ["tplKey"] = key0,
                    ["slot"] = Json.Get(s, "slot"), ["time"] = time, ["count"] = count,
                    ["tplCount"] = n, ["window"] = window, ["routeIndex"] = (double)routeIndex,
                    ["valid"] = true, ["server"] = !isBoss && !Json.Truthy(Json.Get(s, "group")),
                });
            }
            return outp;
        }

        /// <summary>敌方情报的 ground / fly 视图（pack 里有这条记录时整条带 pick）。</summary>
        public static Dictionary<string, object> EntriesView(IMatchGameData gd, RoundPickInfo pick)
        {
            if (pick == null) return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ground"] = null, ["fly"] = null,
            };
            var entries = Json.Get(gd.Factions, "entries") as Dictionary<string, object>;
            var e = Json.Get(entries, pick.key) as Dictionary<string, object>;
            Dictionary<string, object> view;
            if (e != null)
            {
                view = Copy(e);
                view["pick"] = pick.ToDict();
            }
            else
            {
                view = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = pick.key, ["type"] = pick.type, ["firstHalf"] = pick.firstHalf, ["pick"] = pick.ToDict(),
                };
            }
            return pick.fly
                ? new Dictionary<string, object>(StringComparer.Ordinal) { ["ground"] = null, ["fly"] = view }
                : new Dictionary<string, object>(StringComparer.Ordinal) { ["ground"] = view, ["fly"] = null };
        }


        public sealed class WaveBuild
        {
            public string templateId;
            public List<object> spawns = new List<object>();
            public List<object> routes = new List<object>();
            public List<object> extraRoutes = new List<object>();
            public double timeLimit;
            public Dictionary<string, object> overrides = new Dictionary<string, object>(StringComparer.Ordinal);
            public RoundPickInfo pick;
            public Dictionary<string, object> entries;
            public List<object> actions = new List<object>();
        }

        static WaveBuild EmptyWave(string templateId, double timeLimit)
            => new WaveBuild
            {
                templateId = templateId, timeLimit = timeLimit,
                entries = EntriesView(null, null),
            };

        /// <summary>普通回合的共享编排（同一份出怪给每位玩家）。</summary>
        public static WaveBuild BuildNormalWave(IMatchGameData gd, Rng rng, MatchWavesSetup setup, int round)
            => BuildNormalWave(gd, rng, setup?.factions, round, setup);

        public static WaveBuild BuildNormalWave(IMatchGameData gd, Rng rng, List<string> factions,
            int round, MatchWavesSetup setup = null, string templateOverride = null)
        {
            var rc = gd.RoundCfg(round);
            string templateId = templateOverride ?? Json.Get(rc, "template") as string;
            var tpl = templateId != null ? gd.Wave(templateId) : null;
            double timeLimit = gd.CombatTimeLimit(round);
            if (tpl == null) return EmptyWave(templateId, timeLimit);
            var pick = setup != null ? RoundPick(setup, round) : RoundPick(gd, rng, factions ?? new List<string>(), round);
            var ts = TemplateSpawnsOf(gd, tpl, round, pick);
            return new WaveBuild
            {
                templateId = templateId,
                spawns = ts.spawns,
                routes = Json.Get(tpl, "routes") as List<object> ?? new List<object>(),
                extraRoutes = Json.Get(tpl, "extraRoutes") as List<object> ?? new List<object>(),
                timeLimit = timeLimit,
                overrides = Json.Get(tpl, "overrides") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                pick = pick,
                entries = EntriesView(gd, pick),
                actions = ts.actions,
            };
        }

        /// <summary>一块 boss 场地的首领 / 隐藏首领回合模板（护送小怪跟本回合自己的 pick）。</summary>
        public static WaveBuild BuildBossWave(IMatchGameData gd, Rng rng, MatchWavesSetup setup,
            int round, string bossId, bool solo, Dictionary<string, object> bossTemplatesOverride = null)
            => BuildBossWave(gd, rng, setup?.factions, round, bossId, solo, setup, bossTemplatesOverride);

        public static WaveBuild BuildBossWave(IMatchGameData gd, Rng rng, List<string> factions,
            int round, string bossId, bool solo, MatchWavesSetup setup = null,
            Dictionary<string, object> bossTemplatesOverride = null)
        {
            var rc = gd.RoundCfg(round);
            var map = bossTemplatesOverride
                ?? Json.Get(rc, "bossTemplates") as Dictionary<string, object> ?? new Dictionary<string, object>();
            string templateId = map.TryGetValue(bossId ?? "", out var mv) ? mv as string : null;
            if (templateId == null) templateId = map.Values.OfType<string>().FirstOrDefault();
            if (templateId != null && solo && !templateId.EndsWith("_s", StringComparison.Ordinal)
                && gd.Wave(templateId + "_s") != null) templateId += "_s";
            if (templateId != null && !solo && templateId.EndsWith("_s", StringComparison.Ordinal)
                && gd.Wave(templateId.Substring(0, templateId.Length - 2)) != null)
                templateId = templateId.Substring(0, templateId.Length - 2);
            var tpl = templateId != null ? gd.Wave(templateId) : null;
            if (tpl == null) return EmptyWave(templateId, double.PositiveInfinity);
            var pick = setup != null ? RoundPick(setup, round) : RoundPick(gd, rng, factions ?? new List<string>(), round);
            var ts = TemplateSpawnsOf(gd, tpl, round, pick);
            return new WaveBuild
            {
                templateId = templateId,
                spawns = ts.spawns,
                routes = Json.Get(tpl, "routes") as List<object> ?? new List<object>(),
                extraRoutes = Json.Get(tpl, "extraRoutes") as List<object> ?? new List<object>(),
                timeLimit = double.PositiveInfinity,
                overrides = Json.Get(tpl, "overrides") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                pick = pick,
                entries = EntriesView(gd, pick),
                actions = ts.actions,
            };
        }

        // ---- 悬赏出怪 -------------------------------------------------------------------------------------------------

        /// <summary>连续相同标记的段：[{ v, start, len }]。</summary>
        static List<Dictionary<string, object>> RunsOf(List<object> list)
        {
            var outp = new List<Dictionary<string, object>>();
            for (int j = 0; j < list.Count; j++)
            {
                if (outp.Count > 0 && ReferenceEquals(outp[outp.Count - 1]["v"], list[j]))
                {
                    outp[outp.Count - 1]["len"] = (double)outp[outp.Count - 1]["len"] + 1;
                }
                else
                {
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["v"] = list[j], ["start"] = (double)j, ["len"] = 1.0,
                    });
                }
            }
            return outp;
        }

        static readonly object OWN = new object();

        public sealed class BountyRetime
        {
            public double time;
            public double step;
            public List<Dictionary<string, object>> ownRuns;
        }

        public sealed class BountyPlan
        {
            public List<object> specs = new List<object>();
            public Dictionary<int, BountyRetime> retime = new Dictionary<int, BountyRetime>();
        }

        sealed class BountyGroup
        {
            public HostActionInfo host;
            public List<Dictionary<string, object>> items = new List<Dictionary<string, object>>();
        }

        static BountyPlan BountyPlanOf(IMatchGameData gd, int round, WaveBuild wave,
            IEnumerable<Dictionary<string, object>> bounties, string playerId, string side)
        {
            var scale = ScaleFor(gd, round);
            var routes = wave?.routes ?? new List<object>();
            var acts = wave?.actions ?? new List<object>();
            var tpl = wave != null && wave.templateId != null ? gd.Wave(wave.templateId) : null;
            bool leader = IsLeaderTemplate(tpl);
            var order = new List<int>();
            var groups = new Dictionary<int, BountyGroup>();
            // 每个宿主动作一组：{ host, items: [{ b, c, fly, count }] }
            foreach (var b in bounties ?? Enumerable.Empty<Dictionary<string, object>>())
            {
                var c = Json.Get(b, "card") as Dictionary<string, object> ?? new Dictionary<string, object>();
                var enemyKey = Json.Get(c, "enemyKey") as string;
                if (gd.Enemy(enemyKey) == null) continue;
                bool fly = IsFlyKey(gd, enemyKey);
                var host = HostAction(gd, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["templateId"] = wave?.templateId,
                }, fly);
                int key = host != null ? host.index : -1;
                if (!groups.TryGetValue(key, out var grp))
                {
                    grp = new BountyGroup { host = host };
                    groups[key] = grp;
                    order.Add(key);
                }
                double cnt = Json.Get(c, "count") is double cd && MatchBoard.IsInteger(cd) ? cd : 1;
                grp.items.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["b"] = b, ["c"] = c, ["fly"] = fly, ["count"] = Math.Max(1, Math.Min(20, cnt)),
                });
            }
            var outp = new BountyPlan();
            foreach (int key in order)
            {
                var group = groups[key];
                var host = group.host;
                var hs = host?.s;
                double time = hs != null ? Math.Max(0, NumOrZero(Json.Get(hs, "time"))) : 4;
                double window = hs != null
                    ? Math.Max(1, Json.Get(hs, "count") is double hc && MatchBoard.IsInteger(hc) ? hc : 1)
                      * Math.Max(0, NumOrZero(Json.Get(hs, "interval")))
                    : 0;
                Dictionary<string, object> act = null;
                if (host != null)
                    act = acts.OfType<Dictionary<string, object>>()
                        .FirstOrDefault(a => Json.Num(Json.Get(a, "index")) == host.index);
                // 客户端保证过的动作：valid && server !== false
                double own = act != null && Json.Truthy(Json.Get(act, "valid"))
                    && !(Json.Get(act, "server") is bool sv && !sv)
                    ? Math.Min(MAX_ACTION_UNITS, Json.Num(Json.Get(act, "count")))
                    : 0;

                var sp = new List<object>();
                foreach (var rec in group.items)
                {
                    int cnt = (int)Json.Num(Json.Get(rec, "count"));
                    for (int k = 0; k < cnt; k++) sp.Add(rec);
                }
                List<object> list;
                if (own > 0)
                {
                    list = Enumerable.Repeat(OWN, (int)own).Cast<object>().ToList();
                    for (int i = 0; i < sp.Count; i++)
                        list.Insert((int)Math.Floor(((i + 1) * (double)list.Count) / (sp.Count + 1)), sp[i]);
                }
                else list = new List<object>(sp);
                double step = window > 0 ? Math.Max(window / list.Count, MIN_ACTION_INTERVAL_RATIO * window) : 0;
                var runs = RunsOf(list);
                if (host != null && own > 0)
                    outp.retime[host.index] = new BountyRetime
                    {
                        time = time, step = step, ownRuns = runs.Where(r => ReferenceEquals(r["v"], OWN)).ToList(),
                    };
                foreach (var run in runs)
                {
                    if (ReferenceEquals(run["v"], OWN)) continue;
                    var rec = (Dictionary<string, object>)run["v"];
                    var b = Json.Get(rec, "b") as Dictionary<string, object>;
                    var c = Json.Get(rec, "c") as Dictionary<string, object>;
                    bool fly = Json.Truthy(Json.Get(rec, "fly"));
                    int routeIndex = hs != null && Json.Get(hs, "routeIndex") is double hri && MatchBoard.IsInteger(hri)
                        ? (int)hri
                        : RouteByMotion(routes, fly, side);
                    var r = routeIndex >= 0 && routeIndex < routes.Count ? routes[routeIndex] : null;
                    bool motionOk = MotionOk(r, fly);
                    bool sideOk = !(side == "L" || side == "R") || EndOnSide(r, side, BOSS_MID_COL);
                    if (!motionOk || !sideOk) routeIndex = RouteByMotion(routes, fly, side);
                    int len = (int)Json.Num(Json.Get(run, "len"));
                    var mods = RoundMods(scale);
                    mods["slot"] = ClassOf(gd, Json.Get(c, "enemyKey") as string);
                    mods["bountyId"] = Json.Get(b, "id");
                    var spec = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["time"] = time + Json.Num(Json.Get(run, "start")) * step,
                        ["enemyKey"] = Json.Get(c, "enemyKey"),
                        ["routeIndex"] = (double)routeIndex,
                        ["count"] = (double)len,
                        ["interval"] = len > 1 ? step : 0.0,
                        ["mods"] = mods,
                        ["tag"] = "bounty",
                        ["ownerPlayerId"] = playerId,
                        ["preview"] = PreviewInfo(gd, Json.Get(c, "enemyKey") as string,
                            routeIndex >= 0 && routeIndex < routes.Count ? routes[routeIndex] as Dictionary<string, object> : null,
                            false, leader),
                    };
                    if (host != null) spec["actionIndex"] = (double)host.index;
                    if ((Json.Get(c, "payout") as string) != "perfect" && NumOrZero(Json.Get(c, "coin")) > 0)
                        spec["bounty"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["coins"] = Math.Truncate(Json.Num(Json.Get(c, "coin"))),
                            ["ownerPlayerId"] = playerId,
                        };
                    outp.specs.Add(spec);
                }
            }
            return outp;
        }

        /// <summary>一位玩家的悬赏出怪（只返回悬赏条目；宿主动作自己的单位不重排）。</summary>
        public static List<object> BountySpawns(IMatchGameData gd, int round, WaveBuild wave,
            IEnumerable<Dictionary<string, object>> bounties, string playerId,
            bool solo = false, string side = null)
            => BountyPlanOf(gd, round, wave, bounties, playerId, side).specs;

        /// <summary>一位玩家整回合的出怪：波次条目（宿主动作按插入的悬赏单位重排）+ 悬赏条目。</summary>
        public static List<object> WithBounties(IMatchGameData gd, int round, WaveBuild wave,
            IEnumerable<Dictionary<string, object>> bounties, string playerId,
            string side = null)
        {
            var plan = BountyPlanOf(gd, round, wave, bounties, playerId, side);
            var outp = new List<object>();
            foreach (var o in wave?.spawns ?? new List<object>())
            {
                var s = o as Dictionary<string, object>;
                if (s == null) continue;
                BountyRetime rt = null;
                if ((Json.Get(s, "tag") as string) != "bounty"
                    && Json.Get(s, "actionIndex") is double ai && MatchBoard.IsInteger(ai))
                    plan.retime.TryGetValue((int)ai, out rt);
                var modsIn = Json.Get(s, "mods") as Dictionary<string, object>;
                if (rt == null)
                {
                    var copy = Copy(s);
                    copy["mods"] = modsIn != null ? Copy(modsIn) : null;
                    outp.Add(copy);
                    continue;
                }
                foreach (var run in rt.ownRuns)
                {
                    int len = (int)Json.Num(Json.Get(run, "len"));
                    var copy = Copy(s);
                    copy["mods"] = modsIn != null ? Copy(modsIn) : null;
                    copy["time"] = rt.time + Json.Num(Json.Get(run, "start")) * rt.step;
                    copy["count"] = (double)len;
                    copy["interval"] = len > 1 ? rt.step : 0.0;
                    outp.Add(copy);
                }
            }
            outp.AddRange(plan.specs);
            return outp;
        }

        // ---- 小工具 ---------------------------------------------------------------------------------------------------

        /// <summary>浅拷贝一个字典（JS 的对象展开）。</summary>
        public static Dictionary<string, object> Copy(Dictionary<string, object> d)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (d != null) foreach (var kv in d) outp[kv.Key] = kv.Value;
            return outp;
        }
    }
}
