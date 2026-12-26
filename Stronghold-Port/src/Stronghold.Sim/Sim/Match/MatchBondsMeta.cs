// Stronghold.Sim / Match/MatchBondsMeta.cs
//
// 逐行移植自原工程 server/match/bondsMeta.js —— 盟约成员计数、激活层数与持久层数：
//   BOARD / BOARD_AND_DECK / BOARD_ALL_CHESS 三种计数、调和（+1 核心盟约）、助力（上阶按同名/精锐变体）、
//   独行（向下阈值）、本局静态禁用（offBondCounts）、bondList 的视图排序与 m.private 的扩展字段、
//   bondsWithGains（战果层数预览）与 bondSnapshot（战斗输入）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class MatchBondsMeta
    {
        public const string HARMONY_BOND = "maniShip";
        public const string UNION_HARMONY_BOND = "unionShip";
        public const string DEPUTY_BOND = "deputShip";

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => MatchBoard.Truthy(v);
        static bool IsFinite(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>
        /// 一枚棋子的盟约：自己的 ∪ 变形同构体配对授予（0.4：不再有特质 / 引擎级授予，也不按 removed 过滤）。
        /// `off`：本局被整条禁用的联合盟约，词条从这枚棋子身上移除。
        /// </summary>
        public static List<string> PieceBonds(IMatchGameData gd, Dictionary<string, object> piece,
            object rules = null, HashSet<string> off = null, HashSet<string> coreOff = null)
        {
            var c = gd.Chess(KitShared.Get(piece, "id") as string);
            var items = KitShared.Get(piece, "items") as List<object> ?? new List<object>();
            var mode = Rules.RuleOption(rules, "morphPairing");
            var outp = new List<string>();
            bool Off(string s) => off != null && off.Contains(s);
            if (KitShared.Get(c, "bonds") is List<object> own)
                foreach (var b in own) if (b is string s && !Off(s)) outp.Add(s);
            // 棋子级追加盟约（如白金“休整期结束时获得身前一格干员的盟约”）。
            if (KitShared.Get(piece, "bondGrants") is List<object> grants)
                foreach (var b in grants) if (b is string s && !Off(s) && !outp.Contains(s)) outp.Add(s);
            foreach (var b in Rules.GrantedBondsByMorph(items, id => gd.Item(id), mode, id => gd.Bond(id) != null))
                if (b is string s && !Off(s) && !outp.Contains(s)) outp.Add(s);
            // 联合盟约干员：其核心盟约被禁用时，不能靠该干员激活对应被禁用的核心盟约（附加盟约不受影响）。
            if (coreOff != null && coreOff.Count > 0 && outp.Any(s => IsUnionBond(gd, s)))
                outp.RemoveAll(s => coreOff.Contains(s));
            return outp;
        }

        static bool IsUnionBond(IMatchGameData gd, string id)
            => !string.IsNullOrEmpty(id) && Equals(KitShared.Get(gd.Bond(id), "bondCategory"), "UNION");

        /// <summary>
        /// 本局被禁用的非联合核心盟约（联合盟约由 UnionBannedBonds 单独整条剥离）。
        /// 只用于「联合盟约干员不靠禁用核心盟约激活」的成员统计。
        /// </summary>
        static HashSet<string> CoreOffFor(IMatchGameData gd, MatchPlayerState ps)
        {
            if (!(ps?.m is MatchSession ms)) return null;
            var set = new HashSet<string>(StringComparer.Ordinal);
            void Add(string id)
            {
                if (string.IsNullOrEmpty(id) || IsUnionBond(gd, id)) return;
                if (Truthy(KitShared.Get(gd.Bond(id), "isCore"))) set.Add(id);
            }
            foreach (var id in ms.disabledBonds ?? new List<string>()) Add(id);
            foreach (var id in ms.staticInactiveBonds ?? new List<string>()) Add(id);
            return set.Count > 0 ? set : null;
        }

        sealed class Membership
        {
            public Dictionary<string, HashSet<string>> onBoard = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            public Dictionary<string, HashSet<string>> onBoardVariant = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            public Dictionary<string, HashSet<string>> inHand = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            public int goldenOnBoard;
        }

        static void Add(Dictionary<string, HashSet<string>> m, string bond, string key)
        {
            if (!m.TryGetValue(bond, out var set)) { set = new HashSet<string>(StringComparer.Ordinal); m[bond] = set; }
            set.Add(key);
        }

        /// <summary>谁带着哪条盟约（computeBonds / offBondCounts 共用的第一步）。</summary>
        static Membership MembershipOf(IMatchGameData gd, MatchPlayerState ps)
            => MembershipOf(gd, ps,
                ps.board.Values.Where(p => p != null && Equals(KitShared.Get(p, "kind"), "chess")).ToList(),
                ps.hand.Where(p => p != null && Equals(KitShared.Get(p, "kind"), "chess")).ToList());

        static Membership MembershipOf(IMatchGameData gd, MatchPlayerState ps,
            List<Dictionary<string, object>> boardChess, List<Dictionary<string, object>> handChess)
        {
            var mem = new Membership();
            var off = (ps.m as MatchSession)?.UnionBannedBonds();
            var coreOff = CoreOffFor(gd, ps);
            foreach (var p in boardChess)
            {
                var baseId = gd.BaseIdOf(KitShared.Get(p, "id") as string);
                bool golden = gd.IsGolden(KitShared.Get(p, "id") as string);
                foreach (var b in PieceBonds(gd, p, ps.m?.Rules, off, coreOff))
                {
                    Add(mem.onBoard, b, baseId);
                    Add(mem.onBoardVariant, b, baseId + "|" + (golden ? "1" : "0"));
                }
            }
            foreach (var p in handChess)
            {
                var baseId = gd.BaseIdOf(KitShared.Get(p, "id") as string);
                foreach (var b in PieceBonds(gd, p, ps.m?.Rules, off, coreOff)) Add(mem.inHand, b, baseId);
            }
            mem.goldenOnBoard = boardChess.Count(p => gd.IsGolden(KitShared.Get(p, "id") as string));
            return mem;
        }

        static double RawCount(IMatchGameData gd, string id, Membership mem, MatchPlayerState ps)
        {
            var bond = gd.Bond(id);
            double count;
            if (Equals(KitShared.Get(bond, "countMode"), "BOARD_ALL_CHESS")
                || Equals(KitShared.Get(bond, "thresholdTemplate"), "count_threshold_upward_golden"))
            {
                count = mem.goldenOnBoard;
            }
            else if (Equals(KitShared.Get(bond, "countMode"), "BOARD_AND_DECK"))
            {
                var set = new HashSet<string>(StringComparer.Ordinal);
                if (mem.onBoard.TryGetValue(id, out var ob)) set.UnionWith(ob);
                if (mem.inHand.TryGetValue(id, out var ih)) set.UnionWith(ih);
                count = set.Count;
            }
            else count = mem.onBoard.TryGetValue(id, out var only) ? only.Count : 0;
            double bonus = ps.bondCountBonus != null && ps.bondCountBonus.TryGetValue(id, out var b)
                && MatchBoard.IsInteger(b) ? b : 0;
            return Math.Max(0, count + bonus);
        }

        static double LayersIn(MatchPlayerState ps, string id)
        {
            // 规程：noStack 盟约不保留层数（盟约 periods 仍保留隐藏层数）。
            if (ps.gd != null && ps.gd.RegulationLayers && Truthy(KitShared.Get(ps.gd.Bond(id), "noStack"))) return 0;
            var v = ps.layers != null && ps.layers.TryGetValue(id, out var lv) ? lv : 0;
            return !double.IsNaN(v) && !double.IsInfinity(v) && v > 0 ? v : 0;
        }

        /// <summary>`computeBonds` 去掉一枚棋子之后的结果（aiEconomy `planProtected` 用）。</summary>
        public static Dictionary<string, object> ComputeBondsWithout(IMatchGameData gd, MatchPlayerState ps, double uid)
        {
            var board = ps.board.Values
                .Where(p => p != null && Equals(KitShared.Get(p, "kind"), "chess")
                    && KitShared.Num(KitShared.Get(p, "uid"), double.NaN) != uid)
                .ToList();
            var hand = ps.hand
                .Where(p => p != null && Equals(KitShared.Get(p, "kind"), "chess")
                    && KitShared.Num(KitShared.Get(p, "uid"), double.NaN) != uid)
                .ToList();
            return ComputeBondsCore(gd, ps, MembershipOf(gd, ps, board, hand));
        }

        /// <summary>每条盟约的状态：{ count, active, tier, layers, harmony? }。</summary>
        public static Dictionary<string, object> ComputeBonds(IMatchGameData gd, MatchPlayerState ps)
            => ComputeBondsCore(gd, ps, MembershipOf(gd, ps));

        static Dictionary<string, object> ComputeBondsCore(IMatchGameData gd, MatchPlayerState ps, Membership mem)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var raw = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var id in gd.BondIds)
            {
                if (gd.ModeInactiveBonds.Contains(id)) continue;
                // 被禁用的联合盟约整条移除：不计成员、不进 m.private 的盟约列表。
                if (ps.m is MatchSession ms && ms.UnionBondBanned(id)) continue;
                raw[id] = RawCount(gd, id, mem, ps);
            }
            var harmony = gd.Bond(HARMONY_BOND);
            bool harmonyActive = harmony != null && raw.TryGetValue(HARMONY_BOND, out var harmonyRaw)
                && TierFor(harmony, harmonyRaw) >= 1;
            var unionHarmony = gd.Bond(UNION_HARMONY_BOND);
            bool unionHarmonyActive = unionHarmony != null
                && raw.TryGetValue(UNION_HARMONY_BOND, out var unionHarmonyRaw)
                && TierFor(unionHarmony, unionHarmonyRaw) >= 1;
            foreach (var id in raw.Keys.ToList())
            {
                var bond = gd.Bond(id);
                bool union = IsUnionBond(gd, id);
                bool core = Truthy(KitShared.Get(bond, "isCore")) && !union;
                int boardCount = mem.onBoard.TryGetValue(id, out var ob) ? ob.Count : 0;
                double harmonyBonus = harmonyActive && core && boardCount >= 1 ? 1 : 0;
                double unionHarmonyBonus = unionHarmonyActive && union && boardCount >= 1 ? 1 : 0;
                double count = raw[id] + harmonyBonus + unionHarmonyBonus;
                double tier = TierFor(bond, count);
                if (id == DEPUTY_BOND && tier >= 1)
                {
                    // 上阶：同名或精锐状态不同的干员数
                    int variants = (mem.onBoardVariant.TryGetValue(id, out var ov) ? ov.Count : 0)
                        + (int)(ps.bondCountBonus != null && ps.bondCountBonus.TryGetValue(id, out var bv)
                            && MatchBoard.IsInteger(bv) ? bv : 0);
                    var th = ThresholdsOf(bond);
                    double t = 1;
                    for (int i = 1; i < th.Count; i++) if (variants >= th[i]) t = i + 1;
                    tier = t;
                }
                var state = KitShared.M("count", count, "active", tier >= 1, "tier", tier,
                    "layers", LayersIn(ps, id));
                if (harmonyBonus != 0) state["harmony"] = harmonyBonus;
                if (unionHarmonyBonus != 0) state["unionHarmony"] = unionHarmonyBonus;
                outp[id] = state;
            }
            return outp;
        }

        /// <summary>本局被模式关掉、但玩家确实有成员的那些盟约：{ bondId: { count, layers } }（视图的灰盘）。</summary>
        public static Dictionary<string, object> OffBondCounts(IMatchGameData gd, MatchPlayerState ps)
        {
            if (gd.ModeInactiveBonds == null || gd.ModeInactiveBonds.Count == 0) return null;
            var mem = MembershipOf(gd, ps);
            Dictionary<string, object> outp = null;
            foreach (var id in gd.BondIds)
            {
                if (!gd.ModeInactiveBonds.Contains(id)) continue;
                double count = RawCount(gd, id, mem, ps);
                if (!(count > 0)) continue;
                outp = outp ?? new Dictionary<string, object>(StringComparer.Ordinal);
                outp[id] = KitShared.M("count", count, "layers", LayersIn(ps, id));
            }
            return outp;
        }

        /// <summary>一条盟约的成员阈值（升序；兜底 activeCount，再兜底 2）。</summary>
        public static List<double> ThresholdsOf(Dictionary<string, object> bond)
        {
            var raw = KitShared.Get(bond, "thresholds") as List<object>;
            if (raw != null && raw.Count > 0)
                return raw.Select(v => MatchBoard.JsNumber(v)).Where(v => !double.IsNaN(v) && !double.IsInfinity(v))
                    .OrderBy(v => v).ToList();
            var ac = KitShared.Get(bond, "activeCount");
            if (IsFinite(ac)) return new List<double> { (double)ac };
            return new List<double> { 2 };
        }

        /// <summary>成员数对应的层数（独行：1 ≤ count ≤ maxCount 时为 1）。</summary>
        public static double TierFor(Dictionary<string, object> bond, double count)
        {
            var th = ThresholdsOf(bond);
            if (Equals(KitShared.Get(bond, "thresholdTemplate"), "count_threshold_downward"))
            {
                var mc = KitShared.Get(bond, "maxCount");
                double max = IsFinite(mc) ? (double)mc : th[0];
                return count >= th[0] && count <= max ? 1 : 0;
            }
            double t = 0;
            foreach (var n in th) if (count >= n) t++;
            return t;
        }

        /// <summary>激活盟约的层数之和（隐藏核心判据 / 不朽称号）。</summary>
        public static double ActivatedLayers(Dictionary<string, object> bonds)
        {
            double n = 0;
            if (bonds == null) return 0;
            foreach (var kv in bonds)
                if (kv.Value is Dictionary<string, object> b && Truthy(KitShared.Get(b, "active")))
                    n += KitShared.Num(KitShared.Get(b, "layers"));
            return n;
        }

        /// <summary>m.private / m.public 的盟约视图：有成员或有层数的，激活优先、层数降序、数据顺序。</summary>
        public static List<object> BondList(IMatchGameData gd, Dictionary<string, object> bonds,
            bool full = false, Dictionary<string, object> off = null, Dictionary<string, double> tempLayers = null)
        {
            var order = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < gd.BondIds.Count; i++) order[gd.BondIds[i]] = i;
            var list = new List<(Dictionary<string, object> e, double count, bool active, double tier, double layers)>();
            Dictionary<string, object> Extras(Dictionary<string, object> e)
            {
                string bid = KitShared.Get(e, "bondId") as string;
                bool noStackBond = gd.RegulationLayers && Truthy(KitShared.Get(gd.Bond(bid), "noStack"));
                if (!noStackBond && tempLayers != null && tempLayers.TryGetValue(bid, out var tl) && tl > 0)
                    e["tempLayers"] = tl;
                if (!full) return e;
                var bond = gd.Bond(KitShared.Get(e, "bondId") as string);
                e["thresholds"] = bond != null
                    ? ThresholdsOf(bond).Select(v => (object)v).ToList() : new List<object>();
                e["countsHand"] = bond != null && Equals(KitShared.Get(bond, "countMode"), "BOARD_AND_DECK");
                return e;
            }
            if (bonds != null)
                foreach (var kv in bonds)
                {
                    if (!(kv.Value is Dictionary<string, object> b)) continue;
                    double count = KitShared.Num(KitShared.Get(b, "count"));
                    bool active = Truthy(KitShared.Get(b, "active"));
                    bool noStack = gd.RegulationLayers && Truthy(KitShared.Get(gd.Bond(kv.Key), "noStack"));
                    double layers = noStack ? 0 : KitShared.Num(KitShared.Get(b, "layers"));
                    double tl0 = tempLayers != null && tempLayers.TryGetValue(kv.Key, out var tv) ? tv : 0;
                    if (!(count > 0 || active || (!noStack && (layers > 0 || tl0 > 0)))) continue;
                    var e = KitShared.M("bondId", kv.Key, "count", count, "active", active,
                        "tier", KitShared.Num(KitShared.Get(b, "tier")), "layers", layers);
                    if (KitShared.Num(KitShared.Get(b, "harmony")) > 0)
                        e["harmony"] = KitShared.Get(b, "harmony");
                    if (KitShared.Num(KitShared.Get(b, "unionHarmony")) > 0)
                        e["unionHarmony"] = KitShared.Get(b, "unionHarmony");
                    Extras(e);
                    list.Add((e, count, active, KitShared.Num(KitShared.Get(b, "tier")), layers));
                }
            // JS sort((a,b) => (b.active - a.active) || (b.layers - a.layers) || (order - order))：稳定，末位按原序
            var ordered = list.Select((x, i) => (x, i)).ToList();
            ordered.Sort((a, b) =>
            {
                int d1 = (b.x.active ? 1 : 0) - (a.x.active ? 1 : 0);
                if (d1 != 0) return d1;
                double d2 = b.x.layers - a.x.layers;
                if (d2 != 0) return d2 < 0 ? -1 : 1;
                int ao = order.TryGetValue(KitShared.Get(a.x.e, "bondId") as string ?? "", out var oa) ? oa : 99;
                int bo = order.TryGetValue(KitShared.Get(b.x.e, "bondId") as string ?? "", out var ob) ? ob : 99;
                if (ao != bo) return ao - bo;
                return a.i - b.i;
            });
            var outp = ordered.Select(t => (object)t.x.e).ToList();
            if (off != null)
                foreach (var bondId in gd.BondIds)
                {
                    if (!off.TryGetValue(bondId, out var raw) || !(raw is Dictionary<string, object> o)) continue;
                    double count = KitShared.Num(KitShared.Get(o, "count"));
                    if (!(count > 0) || (bonds != null && bonds.ContainsKey(bondId))) continue;
                    double lv = KitShared.Num(KitShared.Get(o, "layers"));
                    var e = KitShared.M("bondId", bondId, "count", count, "active", false, "tier", 0.0,
                        "layers", !double.IsNaN(lv) && !double.IsInfinity(lv) && lv > 0 ? lv : 0.0, "off", true);
                    Extras(e);
                    outp.Add(e);
                }
            return outp;
        }

        /// <summary>战果层数的视图预览：把本场 IN_BATTLE 收益按上限加进副本（持久状态不动）。</summary>
        public static Dictionary<string, object> BondsWithGains(Dictionary<string, object> bonds,
            Dictionary<string, double> gains, IMatchGameData gd = null)
        {
            if (gains == null) return bonds;
            Dictionary<string, object> outp = null;
            foreach (var kv in gains)
            {
                if (bonds == null || !bonds.TryGetValue(kv.Key, out var raw)
                    || !(raw is Dictionary<string, object> b)) continue;
                if (gd != null && gd.RegulationLayers && Truthy(KitShared.Get(gd.Bond(kv.Key), "noStack"))) continue;
                double before = KitShared.Num(KitShared.Get(b, "layers"));
                double add = Constants.LayerGainRoom(before, Math.Floor(kv.Value));
                if (!(add > 0)) continue;
                if (outp == null) outp = new Dictionary<string, object>(bonds, StringComparer.Ordinal);
                var nb = new Dictionary<string, object>(b, StringComparer.Ordinal) { ["layers"] = before + add };
                outp[kv.Key] = nb;
            }
            return outp ?? bonds;
        }

        /// <summary>PlayerBattleInput.bonds 的快照（只留 count / active / tier / layers）。</summary>
        public static Dictionary<string, object> BondSnapshot(Dictionary<string, object> bonds)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (bonds == null) return outp;
            foreach (var kv in bonds)
                if (kv.Value is Dictionary<string, object> b)
                    outp[kv.Key] = KitShared.M("count", KitShared.Get(b, "count"),
                        "active", KitShared.Get(b, "active"), "tier", KitShared.Get(b, "tier"),
                        "layers", KitShared.Get(b, "layers"));
            return outp;
        }
    }
}
