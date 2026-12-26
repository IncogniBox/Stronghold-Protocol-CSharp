// Stronghold.Sim / Match/BotIoletaPolicy.cs
//
// 逐行移植自上游 0.4 `server/match/botIoletaPolicy.js`：伊奥莱塔（band_ioleta）席位的采购策略。
// 所有数值与阶段目标都是上游的 [ASSUMED] 经验值；只读自己的持有、可见商店与公共存量。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`IOLETA_PARAMS` / `IOLETA_OPS` / `IOLETA_POLICY` 的常量与实现。</summary>
    public sealed class BotIoletaPolicy : IBotPolicy
    {
        public const double IOLETA_ELITE_VALUE = 24;
        public const int SecondaryEarliestRound = 4;
        public const int SoftenL1Round = 6;
        public const int ExitL1Round = 7;
        public const int ExitL2Round = 9;
        public const int ExitL3Round = 11;
        public const int L4UpgradeRound = 10;
        public const int L5UpgradeRound = 12;
        public const int L1MissingAllowance = 2;
        public const double CoreFirst = 20;
        public const double CorePair = 30;
        public const double CoreMerge = 48;
        public const double SingleFirst = 16;
        public const double SurplusCopy = -160;
        public const string FallbackTie = "arcaneShip";

        public static readonly string[] CORE = { "deputShip", "steadShip", "preciShip" };
        public static readonly string[] ALTERNATES = { "arcaneShip", "swiftShip" };
        static readonly Dictionary<string, double> WEIGHT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["deputShip"] = 14, ["steadShip"] = 11, ["preciShip"] = 10, ["arcaneShip"] = 8, ["swiftShip"] = 8,
        };
        static readonly Dictionary<string, string> OPS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["hibiscus"] = "chess_char_1_06_a", ["podenco"] = "chess_char_1_13_a",
            ["jump"] = "chess_char_1_09_a", ["matterhorn"] = "chess_char_1_02_a", ["gummy"] = "chess_char_1_10_a",
            ["indigo"] = "chess_char_1_17_a", ["perfumer"] = "chess_char_2_14_a", ["executor"] = "chess_char_2_01_a",
            ["bough"] = "chess_char_2_17_a", ["cuora"] = "chess_char_3_16_a", ["skadi"] = "chess_char_3_05_a",
        };

        public static readonly BotIoletaPolicy Instance = new BotIoletaPolicy();

        static object Get(object o, string k) => KitShared.Get(o, k);
        static double Num(object v) => KitShared.Num(v);

        // ---- 公共判据 ----------------------------------------------------------------------------------------------

        /// <summary>`inactive(m, gd, id)`：模式静态禁用或本局抽灰。</summary>
        static bool Inactive(IMatchBotBondHost m, IMatchGameData gd, string id)
            => gd.ModeInactiveBonds.Contains(id) || (m != null && m.DisabledBonds.Contains(id));

        static bool Enabled(MatchPlayerState ps) => ps != null && ps.bandId == "band_ioleta";

        /// <summary>静态索引：核心 / 备选盟约的可见干员（按基础 id）。</summary>
        sealed class DataIndex
        {
            public Dictionary<string, List<string>> byBond = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IMatchGameData, DataIndex> DATA_CACHE =
            new System.Runtime.CompilerServices.ConditionalWeakTable<IMatchGameData, DataIndex>();

        static DataIndex IndexOf(IMatchGameData gd)
        {
            if (DATA_CACHE.TryGetValue(gd, out var hit)) return hit;
            var idx = new DataIndex();
            foreach (var bond in CORE.Concat(ALTERNATES))
                idx.byBond[bond] = new List<string>();
            foreach (var id in gd.VisibleChess)
            {
                var rec = gd.Chess(id);
                if (rec == null) continue;
                var bonds = Get(rec, "bonds") as List<object> ?? new List<object>();
                string baseId = gd.BaseIdOf((Get(rec, "chessId") as string) ?? id);
                foreach (var b in bonds.OfType<string>())
                    if (idx.byBond.TryGetValue(b, out var list)) list.Add(baseId);
            }
            DATA_CACHE.AddOrUpdate(gd, idx);
            return idx;
        }

        sealed class Holdings
        {
            public Dictionary<string, int> normal = new Dictionary<string, int>(StringComparer.Ordinal);
            public HashSet<string> elites = new HashSet<string>(StringComparer.Ordinal);
            public List<Dictionary<string, object>> pieces = new List<Dictionary<string, object>>();
        }

        static Holdings Hold(IMatchGameData gd, MatchPlayerState ps, Dictionary<string, int> copies = null)
        {
            var h = new Holdings();
            if (copies != null) foreach (var kv in copies) h.normal[kv.Key] = kv.Value;
            var pieces = ps.AllChess();
            h.pieces = pieces;
            foreach (var p in pieces)
            {
                string id = Get(p, "id") as string;
                string b = gd.BaseIdOf(id);
                if (gd.IsGolden(id)) h.elites.Add(b);
                else if (copies == null) h.normal[b] = (h.normal.TryGetValue(b, out var n) ? n : 0) + 1;
            }
            return h;
        }

        static Dictionary<string, int> VisibleCounts(IMatchGameData gd, MatchPlayerState ps)
        {
            var outp = new Dictionary<string, int>(StringComparer.Ordinal);
            void Take(Dictionary<string, object> s)
            {
                if (s == null || Json.Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "chess")) return;
                string b = gd.BaseIdOf(Get(s, "id") as string);
                outp[b] = (outp.TryGetValue(b, out var n) ? n : 0) + 1;
            }
            foreach (var raw in Get(ps.shop, "slots") as List<object> ?? new List<object>()) Take(raw as Dictionary<string, object>);
            foreach (var offer in ps.offers)
                foreach (var raw in Get(offer, "slots") as List<object> ?? new List<object>()) Take(raw as Dictionary<string, object>);
            return outp;
        }

        static double StockLeft(MatchPlayerState ps, string baseId)
            => Math.Max(0, ps.PoolOf(baseId)?.Left(baseId) ?? 0);

        static bool Obtainable(MatchPlayerState ps, string baseId, Holdings h, Dictionary<string, int> visible)
            => h.elites.Contains(baseId) || (h.normal.TryGetValue(baseId, out var n) && n > 0)
                || visible.ContainsKey(baseId) || StockLeft(ps, baseId) > 0;

        static List<double> Thresholds(IMatchGameData gd, string bond)
        {
            var rec = gd.Bond(bond);
            if (Get(rec, "thresholds") is List<object> th && th.Count > 0) return MatchBondsMeta.ThresholdsOf(rec);
            var ac = Get(rec, "activeCount");
            return new List<double> { ac is double d && !double.IsNaN(d) ? d : 2 };
        }

        static double ReadyCount(Dictionary<string, object> bonds, string bond)
        {
            var st = bonds != null && bonds.TryGetValue(bond, out var v) ? v as Dictionary<string, object> : null;
            double count = Num(Get(st, "count"));
            double tier = Num(Get(st, "tier"));
            return bond == "deputShip" && tier >= 2 ? Math.Max(3, count) : count;
        }

        /// <summary>全部持有棋子的盟约计数（以「全在棋盘上」计：computeBonds 的 board 口径）。</summary>
        static Dictionary<string, object> OwnedBondsOf(IMatchGameData gd, MatchPlayerState ps)
        {
            var counts = new Dictionary<string, double>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in ps.AllChess())
            {
                string id = Get(p, "id") as string;
                string baseId = gd.BaseIdOf(id);
                foreach (var b in MatchBondsMeta.PieceBonds(gd, p, ps.m?.Rules))
                {
                    if (gd.ModeInactiveBonds.Contains(b)) continue;
                    if (!seen.Add(b + "|" + baseId)) continue;
                    counts[b] = (counts.TryGetValue(b, out var n) ? n : 0) + 1;
                }
            }
            var harmony = gd.Bond("maniShip");
            bool harmonyActive = harmony != null && counts.TryGetValue("maniShip", out var hr)
                && MatchBondsMeta.TierFor(harmony, hr) >= 1;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in counts)
            {
                var bond = gd.Bond(kv.Key);
                bool union = Equals(Get(bond, "bondCategory"), "UNION");
                var unionHarmony = gd.Bond("unionShip");
                bool unionHarmonyActive = unionHarmony != null && counts.TryGetValue("unionShip", out var uhr)
                    && MatchBondsMeta.TierFor(unionHarmony, uhr) >= 1;
                double count = kv.Value + (harmonyActive && Json.Truthy(Get(bond, "isCore"))
                    && !union && kv.Value >= 1 ? 1 : 0)
                    + (unionHarmonyActive && union && kv.Value >= 1 ? 1 : 0);
                double tier = MatchBondsMeta.TierFor(bond, count);
                outp[kv.Key] = KitShared.M("count", count, "active", tier >= 1, "tier", tier,
                    "layers", ps.layers != null && ps.layers.TryGetValue(kv.Key, out var lv) ? lv : 0);
            }
            return outp;
        }

        // ---- 计划 --------------------------------------------------------------------------------------------------

        public sealed class Plan
        {
            public string framework, fallback;
            public Dictionary<string, double> goals = new Dictionary<string, double>(StringComparer.Ordinal);
            public List<Dictionary<string, object>> targets = new List<Dictionary<string, object>>();
            public int round;
        }

        static Plan MakePlan(IMatchBotBondHost m, MatchPlayerState ps, Plan previous)
        {
            var gd = ps.gd;
            var index = IndexOf(gd);
            var held = Hold(gd, ps);
            var visible = VisibleCounts(gd, ps);
            var owned = OwnedBondsOf(gd, ps);
            var deployed = MatchBondsMeta.ComputeBonds(gd, ps);

            bool Active(string bond)
            {
                if (Inactive(m, gd, bond)) return false;
                if (!index.byBond.TryGetValue(bond, out var bases)) return false;
                int n = bases.Count(b => Obtainable(ps, b, held, visible));
                var th = Thresholds(gd, bond);
                return n >= th[0];
            }

            bool allCore = CORE.All(Active);
            string framework = allCore ? "primary" : "fallback";
            if (allCore)
            {
                bool primaryReady = ReadyCount(owned, "deputShip") >= 3;
                bool secondaryReady = ReadyCount(owned, "deputShip") >= 2 && ReadyCount(owned, "steadShip") >= 3
                    && ReadyCount(owned, "preciShip") >= 3;
                bool secondaryStable = previous != null && previous.framework == "secondary"
                    && ReadyCount(deployed, "deputShip") >= 2 && ReadyCount(deployed, "steadShip") >= 3
                    && ReadyCount(deployed, "preciShip") >= 3;
                bool deputyShown = (index.byBond.TryGetValue("deputShip", out var db) ? db : new List<string>())
                    .Any(b => visible.ContainsKey(b) && !held.normal.ContainsKey(b) && !held.elites.Contains(b));
                if (secondaryStable || (!primaryReady && secondaryReady && !deputyShown
                    && m.Round >= SecondaryEarliestRound)) framework = "secondary";
            }
            var goals = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var bond in CORE)
                if (Active(bond))
                    goals[bond] = bond == "preciShip"
                        ? (framework == "secondary" ? 3 : 2)
                        : (bond == "deputShip" && framework == "secondary" ? 2 : 3);
            string fallback = null;
            if (!allCore)
            {
                double best = double.NegativeInfinity;
                foreach (var bond in ALTERNATES)
                {
                    if (!Active(bond)) continue;
                    double score = Math.Min(40, ps.layers != null && ps.layers.TryGetValue(bond, out var lv) ? lv : 0) * 0.1;
                    foreach (var baseId in index.byBond.TryGetValue(bond, out var bb) ? bb : new List<string>())
                    {
                        score += held.elites.Contains(baseId) ? 8 : (held.normal.TryGetValue(baseId, out var hn) && hn > 0 ? 4 : 0);
                        if ((held.normal.TryGetValue(baseId, out var hn2) ? hn2 : 0) >= 2) score += 3;
                        if (visible.ContainsKey(baseId)) score += 2;
                        double shopLevel = Num(Get(ps.shop, "level"));
                        if (gd.TierOf(baseId) <= Math.Max(2, shopLevel) && StockLeft(ps, baseId) > 0) score += 0.1;
                    }
                    if (score > best || (score == best && bond == FallbackTie)) { best = score; fallback = bond; }
                }
                if (fallback != null)
                {
                    var th = Thresholds(gd, fallback);
                    double room = Math.Max(th[0], ps.DeployCap - goals.Values.Sum());
                    goals[fallback] = Math.Min(th[th.Count - 1], room);
                }
            }
            var targets = new List<Dictionary<string, object>>();
            void Add(string baseId, string bond, bool elite, double stage)
            {
                if (string.IsNullOrEmpty(baseId) || !goals.ContainsKey(bond) || gd.Chess(baseId) == null
                    || !Obtainable(ps, baseId, held, visible)) return;
                var existing = targets.FirstOrDefault(t => Equals(Get(t, "base"), baseId));
                if (existing != null)
                {
                    if (elite) { existing["elite"] = true; existing["copies"] = (double)gd.MergeCount(baseId); }
                    return;
                }
                targets.Add(KitShared.M("base", baseId, "bond", bond, "elite", elite, "stage", stage,
                    "copies", elite ? (double)gd.MergeCount(baseId) : 1.0));
            }
            string O(string k) => OPS[k];
            var deputies = new List<string> { O("hibiscus"), O("podenco"), O("perfumer") };
            if (framework == "secondary")
                deputies.Sort((a, b) =>
                {
                    int d = (held.elites.Contains(b) ? 1 : 0) - (held.elites.Contains(a) ? 1 : 0);
                    if (d != 0) return d;
                    d = (held.normal.TryGetValue(b, out var bn) ? bn : 0) - (held.normal.TryGetValue(a, out var an) ? an : 0);
                    if (d != 0) return d;
                    return gd.TierOf(a).CompareTo(gd.TierOf(b));
                });
            int depGoals = goals.TryGetValue("deputShip", out var dg) ? (int)dg : 0;
            for (int i = 0; i < deputies.Count && i < depGoals; i++) Add(deputies[i], "deputShip", true, gd.TierOf(deputies[i]));
            Add(O("jump"), "preciShip", true, gd.TierOf(O("jump")));
            Add(O("matterhorn"), "steadShip", true, gd.TierOf(O("matterhorn")));
            Add(O("gummy"), "steadShip", true, gd.TierOf(O("gummy")));
            Add(O("executor"), "preciShip", true, gd.TierOf(O("executor")));
            Add(O("indigo"), "preciShip", false, gd.TierOf(O("indigo")));
            Add(O("bough"), "steadShip", false, gd.TierOf(O("bough")));
            string turtle = Obtainable(ps, O("cuora"), held, visible) ? O("cuora") : O("skadi");
            Add(turtle, "steadShip", true, 3);
            if (fallback != null)
            {
                var candidates = (index.byBond.TryGetValue(fallback, out var fb) ? fb : new List<string>())
                    .Where(b => Obtainable(ps, b, held, visible)).ToList();
                double Priority(string baseId) => (held.elites.Contains(baseId) ? 100 : 0)
                    + (held.normal.TryGetValue(baseId, out var n) ? n : 0) * 12
                    + (visible.ContainsKey(baseId) ? 3 : 0) - gd.TierOf(baseId) * 5;
                candidates.Sort((a, b) =>
                {
                    int d = Priority(b).CompareTo(Priority(a));
                    return d != 0 ? d : string.CompareOrdinal(a, b);
                });
                int fg = goals.TryGetValue(fallback, out var fgoal) ? (int)fgoal : 0;
                for (int i = 0; i < candidates.Count && i < fg; i++)
                    Add(candidates[i], fallback, gd.TierOf(candidates[i]) <= 2, gd.TierOf(candidates[i]));
            }
            return new Plan { framework = framework, fallback = fallback, goals = goals, targets = targets, round = m.Round };
        }

        // ---- 对外（0.4 botIoletaPolicy 的导出） -------------------------------------------------------------------

        /// <summary>`refreshIoletaPlan`：备战开始时唯一的策略记忆写入。</summary>
        public static Plan RefreshIoletaPlan(IMatchBotBondHost m, MatchPlayerState ps)
        {
            if (!Enabled(ps)) return null;
            var prev = IoletaPlan(m, ps);
            var plan = MakePlan(m, ps, prev);
            ps.botStrategyState = ps.botStrategyState ?? new Dictionary<string, object>(StringComparer.Ordinal);
            ps.botStrategyState["ioleta"] = KitShared.M("plan", plan);
            return plan;
        }

        /// <summary>`ioletaPlan`：读计划（不会提交框架切换）。</summary>
        public static Plan IoletaPlan(IMatchBotBondHost m, MatchPlayerState ps)
        {
            if (!Enabled(ps)) return null;
            if (ps.botStrategyState != null && ps.botStrategyState.TryGetValue("ioleta", out var raw)
                && Get(raw, "plan") is Plan p) return p;
            return MakePlan(m, ps, null);
        }

        public static Dictionary<string, object> IoletaTarget(IMatchBotBondHost m, MatchPlayerState ps, string id)
        {
            if (!Enabled(ps) || id == null) return null;
            var gd = ps.gd;
            var plan = IoletaPlan(m, ps);
            if (plan == null) return null;
            string baseId = gd.BaseIdOf(id);
            return plan.targets.FirstOrDefault(t => Equals(Get(t, "base"), baseId)
                && !Inactive(m, gd, Get(t, "bond") as string));
        }

        public static bool IoletaCore(IMatchBotBondHost m, MatchPlayerState ps, string id)
        {
            var target = IoletaTarget(m, ps, id);
            return target != null && Json.Truthy(Get(target, "elite"))
                && Num(Get(target, "stage")) <= Num(Get(ps.shop, "level"));
        }

        static bool CanFinish(MatchPlayerState ps, Dictionary<string, object> target, Holdings held,
            Dictionary<string, int> visible)
        {
            string baseId = Get(target, "base") as string;
            if (held.elites.Contains(baseId)) return true;
            double need = Num(Get(target, "copies")) - (held.normal.TryGetValue(baseId, out var n) ? n : 0);
            return need <= StockLeft(ps, baseId) + (visible.TryGetValue(baseId, out var v) ? v : 0);
        }

        /// <summary>`ioletaSearchTargets`：当前商店等级下还能凑齐、值得刷新去搜的目标。</summary>
        public static List<Dictionary<string, object>> IoletaSearchTargets(IMatchBotBondHost m, MatchPlayerState ps)
        {
            var outp = new List<Dictionary<string, object>>();
            if (!Enabled(ps)) return outp;
            var gd = ps.gd;
            var plan = IoletaPlan(m, ps);
            if (plan == null) return outp;
            var held = Hold(gd, ps);
            var visible = VisibleCounts(gd, ps);
            double level = Num(Get(ps.shop, "level"));
            foreach (var t in plan.targets)
            {
                string baseId = Get(t, "base") as string;
                string bond = Get(t, "bond") as string;
                if (Num(Get(t, "stage")) > level || Inactive(m, gd, bond)) continue;
                if (held.elites.Contains(baseId)) continue;
                if ((held.normal.TryGetValue(baseId, out var n) ? n : 0) >= Num(Get(t, "copies"))) continue;
                if (!CanFinish(ps, t, held, visible)) continue;
                outp.Add(t);
            }
            return outp;
        }

        /// <summary>`ioletaBuyBonus`：普通买分之上的伊奥莱塔加成。</summary>
        public static double IoletaBuyBonus(IMatchBotBondHost m, MatchPlayerState ps, string id, BotBuyContext ctx)
        {
            if (!Enabled(ps)) return 0;
            var gd = ps.gd;
            var rec = gd.Chess(id);
            if (rec == null) return 0;
            string baseId = gd.BaseIdOf(id);
            var held = Hold(gd, ps, ctx?.copies);
            int n = held.normal.TryGetValue(baseId, out var hn) ? hn : 0;
            var target = IoletaTarget(m, ps, id);
            if (!Json.Truthy(Get(rec, "isGolden"))
                && (held.elites.Contains(baseId) || (target != null && n >= Num(Get(target, "copies")))))
                return SurplusCopy;
            double score = Json.Truthy(Get(rec, "isGolden")) ? IOLETA_ELITE_VALUE : 0;
            if (target != null && !Inactive(m, gd, Get(target, "bond") as string) && !held.elites.Contains(baseId))
            {
                if (Json.Truthy(Get(rec, "isGolden")))
                    score += Json.Truthy(Get(target, "elite")) ? CoreMerge : SingleFirst;
                else if (Json.Truthy(Get(target, "elite"))
                    && CanFinish(ps, target, held, VisibleCounts(gd, ps)))
                    score += n + 1 >= Num(Get(target, "copies")) ? CoreMerge : (n > 0 ? CorePair : CoreFirst);
                else if (!Json.Truthy(Get(target, "elite")) && n == 0) score += SingleFirst;
            }
            var plan = IoletaPlan(m, ps);
            if (!held.elites.Contains(baseId) && n == 0 && plan != null)
            {
                foreach (var bond in (Get(rec, "bonds") as List<object> ?? new List<object>()).OfType<string>())
                {
                    if (Inactive(m, gd, bond) || !plan.goals.ContainsKey(bond)) continue;
                    double count = ctx?.owned != null && ctx.owned.counts.TryGetValue(bond, out var c) ? c : 0;
                    if (count < plan.goals[bond])
                    {
                        var th = Thresholds(gd, bond);
                        double weight = WEIGHT.TryGetValue(bond, out var w) ? w : 0;
                        score += weight * (th.Contains(count + 1) ? 1.5 : 0.5);
                    }
                }
            }
            return score;
        }

        /// <summary>`ioletaCanLevel`：纯资格 + 买得起（调用方只做一次合法升级）。</summary>
        public static bool IoletaCanLevel(IMatchBotBondHost m, MatchPlayerState ps)
        {
            if (!Enabled(ps)) return true;
            var gd = ps.gd;
            double level = Num(Get(ps.shop, "level"));
            if (level >= gd.MaxShopLevel || ps.funds < Math.Max(0, Num(Get(ps.shop, "upgradePrice")))) return false;
            if (level >= 4) return m.Round >= (level == 4 ? L4UpgradeRound : L5UpgradeRound);
            var plan = IoletaPlan(m, ps);
            if (plan == null) return true;
            var held = Hold(gd, ps);
            var visible = VisibleCounts(gd, ps);
            var targets = plan.targets.Where(t => Json.Truthy(Get(t, "elite")) && Num(Get(t, "stage")) == level
                && !Inactive(m, gd, Get(t, "bond") as string) && CanFinish(ps, t, held, visible)).ToList();
            int missing = targets.Count(t => !held.elites.Contains(Get(t, "base") as string));
            if (level == 1) return m.Round >= ExitL1Round || missing == 0
                || (m.Round >= SoftenL1Round && missing <= L1MissingAllowance);
            return missing == 0 || m.Round >= (level == 2 ? ExitL2Round : ExitL3Round);
        }

        // ---- IBotPolicy（自定义经济策略的挂钩） --------------------------------------------------------------------

        double IBotPolicy.BuyBonus(IMatchBotBuyHost m, MatchPlayerState ps, string id, BotBuyContext ctx)
            => IoletaBuyBonus(m, ps, id, ctx);
        bool IBotPolicy.Core(IMatchBotBuyHost m, MatchPlayerState ps, string id) => IoletaCore(m, ps, id);
        bool IBotPolicy.CanLevel(IMatchBotBuyHost m, MatchPlayerState ps) => IoletaCanLevel(m, ps);
        Dictionary<string, object> IBotPolicy.Target(IMatchBotBuyHost m, MatchPlayerState ps, string id)
            => IoletaTarget(m, ps, id);
        List<Dictionary<string, object>> IBotPolicy.SearchTargets(IMatchBotBuyHost m, MatchPlayerState ps)
            => IoletaSearchTargets(m, ps);
    }
}
