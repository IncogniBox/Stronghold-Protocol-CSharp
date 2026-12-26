// Stronghold.Sim / AiPlan.cs
//
// 逐行移植自上游 0.4 `server/match/aiPlan.js` 的纯函数（第 724r 批）：外部 AI / 队友计划座位的计划校验
// （`validPlan` / `validNote` / `validUsage`）与计划主盟约（`planMain`）。
// `advisorPlan`（`externalAI.planFor` + `ps._botSelf` 合并）依赖尚未移植的外部 AI 计划通道，另行接入。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class AiPlan
    {
        /// <summary>`NOTE_MAX`：计划回复附注的长度上限。</summary>
        public const int NOTE_MAX = 300;

        static readonly string[] PLAN_KEYS =
            { "bonds", "buy", "keep", "sell", "economy", "items", "placements", "choice" };
        static readonly string[] ECONOMY_KEYS =
            { "saveForInterest", "reserve", "level", "holdLevel", "why", "maxRefreshes", "refreshAbove", "freezeSearch" };
        static readonly string[] ITEM_KEYS = { "buy", "keep", "equip" };
        static readonly string[] PLACEMENT_KEYS = { "id", "row", "col", "dir" };
        static readonly string[] DIRECTIONS = { "UP", "DOWN", "LEFT", "RIGHT" };
        static readonly Regex CHOICE = new Regex("^a[1-9][0-9]{0,5}$", RegexOptions.Compiled);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Obj(object v) => v is Dictionary<string, object>;
        static bool Keys(Dictionary<string, object> d, string[] allowed)
            => d != null && d.Keys.All(k => Array.IndexOf(allowed, k) >= 0);
        static bool Integer(object v, double max)
        {
            double d;
            if (v is double dd) d = dd;
            else if (v is int i) d = i;
            else if (v is long l) d = l;
            else return false;
            return !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d >= 0 && d <= max;
        }
        static bool Ids(object v)
            => v is List<object> list && list.Count <= 32
                && list.All(x => x is string s && s.Length > 0 && s.Length <= 128);

        /// <summary>`validPlan(p)`：只认列出的字段与边界（从不新增玩法规则）。</summary>
        public static bool ValidPlan(Dictionary<string, object> p)
        {
            if (!Keys(p, PLAN_KEYS)) return false;
            foreach (var k in new[] { "buy", "keep", "sell" })
            {
                var v = Get(p, k);
                if (p.ContainsKey(k) && !Ids(v)) return false;
            }
            if (p.ContainsKey("bonds"))
            {
                if (!(Get(p, "bonds") is List<object> bonds) || bonds.Count > 8) return false;
                foreach (var raw in bonds)
                {
                    if (!(raw is Dictionary<string, object> b) || !Keys(b, new[] { "id", "priority" })) return false;
                    if (!Ids(new List<object> { Get(b, "id") })) return false;
                    var pr = Get(b, "priority");
                    if (!Integer(pr, 5) || !(pr is double pd && pd > 0)) return false;
                }
            }
            if (p.ContainsKey("economy"))
            {
                if (!(Get(p, "economy") is Dictionary<string, object> e) || !Keys(e, ECONOMY_KEYS)) return false;
                foreach (var kv in e)
                {
                    if (kv.Key == "saveForInterest" || kv.Key == "holdLevel" || kv.Key == "freezeSearch")
                    {
                        if (!(kv.Value is bool)) return false;
                    }
                    else if (kv.Key == "why")
                    {
                        if (!(kv.Value is string why) || why.Trim().Length == 0 || why.Length > 360) return false;
                    }
                    else
                    {
                        double max = kv.Key == "level" ? 6 : kv.Key == "maxRefreshes" ? 16 : 100;
                        if (!Integer(kv.Value, max)) return false;
                    }
                }
                if (Get(e, "holdLevel") is bool hold && hold
                    && (!(Get(e, "level") is double lv && lv >= 1)
                        || !(Get(e, "why") is string why2 && why2.Trim().Length > 0)))
                    return false;
            }
            if (p.ContainsKey("items"))
            {
                if (!(Get(p, "items") is Dictionary<string, object> items) || !Keys(items, ITEM_KEYS)) return false;
                if (items.ContainsKey("buy") && (!Ids(Get(items, "buy")) || ((List<object>)Get(items, "buy")).Count > 8))
                    return false;
                if (items.ContainsKey("keep") && !Ids(Get(items, "keep"))) return false;
                if (items.ContainsKey("equip"))
                {
                    if (!(Get(items, "equip") is List<object> equip) || equip.Count > 16) return false;
                    foreach (var raw in equip)
                    {
                        if (!(raw is Dictionary<string, object> e) || !Keys(e, new[] { "id", "target" })) return false;
                        if (!Ids(new List<object> { Get(e, "id"), Get(e, "target") })) return false;
                    }
                }
            }
            if (p.ContainsKey("placements"))
            {
                if (!(Get(p, "placements") is List<object> places) || places.Count > 16) return false;
                foreach (var raw in places)
                {
                    if (!(raw is Dictionary<string, object> e) || !Keys(e, PLACEMENT_KEYS)) return false;
                    if (!Ids(new List<object> { Get(e, "id") })) return false;
                    if (!Integer(Get(e, "row"), 12) || !Integer(Get(e, "col"), 10)) return false;
                    if (e.ContainsKey("dir") && !(Get(e, "dir") is string dir && DIRECTIONS.Contains(dir))) return false;
                }
            }
            return !p.ContainsKey("choice") || (Get(p, "choice") is string choice && CHOICE.IsMatch(choice));
        }

        /// <summary>`validNote(n)`：缺省 / 字符串且 ≤ NOTE_MAX。</summary>
        public static bool ValidNote(object n)
            => n == null || (n is string s && s.Length <= NOTE_MAX);

        /// <summary>`validUsage(u)`：缺省，或三个非负整数的用量计数。</summary>
        public static bool ValidUsage(Dictionary<string, object> u)
        {
            if (u == null) return true;
            if (!Keys(u, new[] { "inputTokens", "outputTokens", "cachedTokens" })) return false;
            return u.Values.All(v => Integer(v, 1e9));
        }

        /// <summary>
        /// `advisorPlan(m, ps)`：本回合采用的计划 —— 外部 AI 计划优先，否则机器人自报的 focus 计划（`ps._botSelf`）；
        /// 两者都有时把外部计划的其余字段和自报的 `bonds` 合并。没有计划返回 null。
        /// </summary>
        public static Dictionary<string, object> AdvisorPlan(int round, MatchPlayerState ps, Dictionary<string, object> ext)
        {
            var own = ps?.BotSelf;
            var extBonds = Get(ext, "bonds") as List<object>;
            if (own == null || own.round != round || (extBonds != null && extBonds.Count > 0)) return ext;
            if (ext == null) return own.plan;
            if (!ReferenceEquals(own.from, ext))
            {
                own.from = ext;
                var merged = new Dictionary<string, object>(ext, StringComparer.Ordinal);
                merged["bonds"] = Get(own.plan, "bonds");
                own.merged = merged;
            }
            return own.merged;
        }

        /// <summary>`planOf(m, ps)`：`advisorPlan ?? {}`（执行器只读字段，没有计划时保留 legacy 规则）。</summary>
        public static Dictionary<string, object> PlanOf(int round, MatchPlayerState ps, Dictionary<string, object> ext)
            => AdvisorPlan(round, ps, ext) ?? new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>`planContains(_m, list, id)`：名单里是否有这个精确 id。</summary>
        public static bool PlanContains(object list, string id)
            => list is List<object> xs && xs.Any(x => Equals(x, id));

        /// <summary>`planSells(m, ps, id)`。</summary>
        public static bool PlanSells(int round, MatchPlayerState ps, string id, Dictionary<string, object> ext = null)
            => PlanContains(Get(PlanOf(round, ps, ext), "sell"), id);

        /// <summary>`planItemWanted(m, ps, id)`：计划里要在商店买的装备。</summary>
        public static bool PlanItemWanted(int round, MatchPlayerState ps, string id, Dictionary<string, object> ext = null)
            => PlanContains(Get(Get(PlanOf(round, ps, ext), "items") as Dictionary<string, object>, "buy"), id);

        /// <summary>`planEquips(m, ps, itemId)`：计划点名这件装备要装。</summary>
        public static bool PlanEquips(int round, MatchPlayerState ps, string itemId, Dictionary<string, object> ext = null)
        {
            var items = Get(PlanOf(round, ps, ext), "items") as Dictionary<string, object>;
            var equip = Get(items, "equip") as List<object>;
            return equip != null && equip.OfType<Dictionary<string, object>>()
                .Any(e => Equals(Get(e, "id"), itemId));
        }

        /// <summary>`ownsElite(m, ps, id)`：已经持有这个基础干员的精锐形态。</summary>
        public static bool OwnsElite(IMatchGameData gd, MatchPlayerState ps, string id)
        {
            string baseId = gd.BaseIdOf(id);
            return baseId != null && ps.AllChess().Any(p =>
            {
                string pid = Get(p, "id") as string;
                return gd.BaseIdOf(pid) == baseId && gd.IsGolden(pid);
            });
        }

        /// <summary>`planCopyUseful(m, ps, id)`：再买一份普通副本还有意义（可合成，或计划的核心盟约还缺这个成员）。</summary>
        public static bool PlanCopyUseful(int round, MatchPlayerState ps, string id, Dictionary<string, object> ext = null)
        {
            var gd = ps?.gd;
            if (gd == null) return false;
            var rec = gd.Chess(id);
            if (rec == null || gd.IsGolden(id) || OwnsElite(gd, ps, id)) return false;
            string baseId = gd.BaseIdOf(id);
            if (gd.MergeCount(baseId) > 1) return true;
            var planBonds = Get(AdvisorPlan(round, ps, ext), "bonds") as List<object>;
            if (planBonds == null) return false;
            var bonds = Get(rec, "bonds") as List<object> ?? new List<object>();
            bool useful = planBonds.OfType<Dictionary<string, object>>().Any(b =>
            {
                string bid = Get(b, "id") as string;
                return bid != null && !gd.ModeInactiveBonds.Contains(bid) && bonds.Contains(bid);
            });
            if (!useful) return false;
            return !ps.AllChess().Any(p => gd.BaseIdOf(Get(p, "id") as string) == baseId);
        }

        /// <summary>`planBuyTarget(m, ps, id)`：计划点名要买的棋子（不在 sell 里、副本有用、id 对得上）。</summary>
        public static bool PlanBuyTarget(int round, MatchPlayerState ps, string id, Dictionary<string, object> ext = null)
        {
            var gd = ps?.gd;
            var p = AdvisorPlan(round, ps, ext);
            if (gd == null || p == null) return false;
            if (PlanContains(Get(p, "sell"), id)) return false;
            if (!PlanCopyUseful(round, ps, id, ext)) return false;
            var buy = Get(p, "buy") as List<object>;
            return buy != null && buy.Any(w => Matches(gd, id, w as string));
        }

        /// <summary>`planUnitWeight(m, ps, id, buying)`：计划成员 / keep / sell 的加减分。</summary>
        public static double PlanUnitWeight(int round, MatchPlayerState ps, string id, bool buying = false,
            Dictionary<string, object> ext = null)
        {
            var gd = ps?.gd;
            var p = AdvisorPlan(round, ps, ext);
            if (gd == null || p == null) return 0;
            var rec = gd.Chess(id);
            bool golden = rec != null && Json.Truthy(Get(rec, "isGolden"));
            bool useful = buying ? PlanCopyUseful(round, ps, id, ext)
                : golden || PlanCopyUseful(round, ps, id, ext);
            double v = 0;
            bool keepHit = buying ? PlanBuyTarget(round, ps, id, ext) : PlanContains(Get(p, "keep"), id);
            if (keepHit) v += buying ? 24 : 18;
            if (PlanContains(Get(p, "sell"), id)) v -= 24;
            var bonds = Get(rec, "bonds") as List<object> ?? new List<object>();
            foreach (var raw in Get(p, "bonds") as List<object> ?? new List<object>())
            {
                var b = raw as Dictionary<string, object>;
                string bid = Get(b, "id") as string;
                if (bid == null || !useful || gd.ModeInactiveBonds.Contains(bid) || !bonds.Contains(bid)) continue;
                v += KitShared.Num(Get(b, "priority")) * 6;
            }
            return v;
        }

        /// <summary>`planPlacementWeight(m, ps, id, row, col, dir)`：计划落位的小偏好（合法地形与演练仍决定最终布局）。</summary>
        public static double PlanPlacementWeight(int round, MatchPlayerState ps, string id, double row, double col,
            string dir, Dictionary<string, object> ext = null, IMatchGameData gdFallback = null)
        {
            var gd = ps?.gd ?? gdFallback;
            var places = Get(AdvisorPlan(round, ps, ext), "placements") as List<object>;
            if (gd == null || places == null) return 0;
            var pref = places.OfType<Dictionary<string, object>>()
                .FirstOrDefault(p => Matches(gd, id, Get(p, "id") as string));
            if (pref == null) return 0;
            string wantDir = Get(pref, "dir") as string;
            return KitShared.Num(Get(pref, "row")) == row && KitShared.Num(Get(pref, "col")) == col
                && (wantDir == null || wantDir == dir) ? 0.05 : 0;
        }

        static bool Matches(IMatchGameData gd, string id, string want)
            => id != null && want != null && (id == want || gd.BaseIdOf(id) == gd.BaseIdOf(want));

        /// <summary>
        /// `planMain(m, ps)`：计划的最高优先级核心盟约（模式没关掉、规程下可抽）；计划没点名时 null。
        /// </summary>
        public static string PlanMain(Dictionary<string, object> plan, IMatchGameData gd, Func<string, bool> bondPlayable)
        {
            if (gd == null || !(Get(plan, "bonds") is List<object> bonds)) return null;
            var ordered = bonds.OfType<Dictionary<string, object>>()
                .OrderByDescending(b => KitShared.Num(Get(b, "priority")))
                .ThenBy(b => Get(b, "id") as string ?? "", StringComparer.Ordinal);
            foreach (var b in ordered)
            {
                string id = Get(b, "id") as string;
                if (id == null) continue;
                var rec = gd.Bond(id);
                if (!Json.Truthy(Get(rec, "isCore")) || gd.ModeInactiveBonds.Contains(id)) continue;
                if (gd.RegulationBondDraw && !(bondPlayable != null && bondPlayable(id))) continue;
                return id;
            }
            return null;
        }

        /// <summary>`planMain(m, ps)` 的便捷入口：先取本回合计划再挑主盟约。</summary>
        public static string PlanMainFor(int round, MatchPlayerState ps, IMatchGameData gd,
            Func<string, bool> bondPlayable, Dictionary<string, object> ext = null)
            => PlanMain(PlanOf(round, ps, ext), gd, bondPlayable);
    }
}
