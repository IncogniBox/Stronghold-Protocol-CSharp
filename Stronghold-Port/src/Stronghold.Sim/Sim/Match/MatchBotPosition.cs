// Stronghold.Sim / Match/MatchBotPosition.cs
//
// 逐行移植自上游 0.4 `server/match/bot.js` §37.37 的位置特质（positional traits）：
//   * `positionTraitsOf`——一枚棋子身上「站哪才吃得到」的特质；
//   * `prepTraitValue` / `positionTraitValue` / `positionValue`——这些特质每回合值多少层；
//   * `positionPlanSteps`——把默认布阵按位置特质重排（换位 + 挪搭档），只在位置收益变大、
//     且布阵价值不跌破默认布阵 3 % 时采纳；最终布阵时排在演练候选的第一位。
// `devourOnly` / `feed`（§37.70 海沟吞噬、§37.77 喂食）依赖尚未移植的 devourModel / feedDps，先返回 null。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>`positionTraitsOf` 的一项：kind + 该项要读的数据。</summary>
    public sealed class BotPosTrait
    {
        /// <summary>pos / row / row3 / rowSkill / grant / mostRight / extra / trigger / copy。</summary>
        public string kind;
        /// <summary>pos：身前一格（1）或身后一格（-1）。</summary>
        public double off;
        public double n;
        public List<string> bonds;
        /// <summary>row3：同一行需要几枚棋子。</summary>
        public double need;
        /// <summary>grant：只对带这条盟约的棋子生效（没有为 null）。</summary>
        public string needBond;
        /// <summary>row3 / grant's 来源特质（`t.g`）。</summary>
        public Dictionary<string, object> g;
        /// <summary>grant / mostRight：被授予的特质（`t.g2`）。</summary>
        public Dictionary<string, object> g2;
        /// <summary>`t.on`：来源特质的 eventType。</summary>
        public string on;
        /// <summary>copy：复制哪个时点（SERVER_PREP_START / SERVER_PREP_FIN）。</summary>
        public string copyEvent;
        /// <summary>rowSkill：每场封顶。</summary>
        public double cap;
    }

    public static partial class MatchBot
    {
        /// <summary>[ASSUMED] §37.37：每次备战白拿一名干员（歌蕾蒂娅 / 余 同行 3 人），按 focus 盟约的层计。</summary>
        public const double GIFT_VALUE = 12;
        /// <summary>[ASSUMED] §37.37：位置重排最多让掉默认布阵价值的这一份额。</summary>
        public const double POSITION_TOLERANCE = 0.03;

        static readonly ConditionalWeakTable<IMatchGameData, Dictionary<string, List<BotPosTrait>>> POS_TRAITS =
            new ConditionalWeakTable<IMatchGameData, Dictionary<string, List<BotPosTrait>>>();

        /// <summary>§37.37 一枚棋子的位置特质（按 chessId 缓存）。</summary>
        public static List<BotPosTrait> PositionTraitsOf(IMatchGameData gd, Dictionary<string, object> c)
        {
            if (c == null) return new List<BotPosTrait>();
            var cache = POS_TRAITS.GetValue(gd,
                _ => new Dictionary<string, List<BotPosTrait>>(StringComparer.Ordinal));
            string chessId = Get(c, "chessId") as string ?? "";
            if (cache.TryGetValue(chessId, out var hit)) return hit;
            var outp = new List<BotPosTrait>();
            foreach (var raw in Get(c, "garrisonIds") as List<object> ?? new List<object>())
            {
                var g = gd.Garrison(raw as string);
                if (g == null) continue;
                var bb = Get(g, "bb") as Dictionary<string, object>;
                var bs = Get(g, "bbStr") as Dictionary<string, object>;
                string effectKey = Get(g, "effectKey") as string;
                int before = outp.Count;
                string giveId = (Get(bs, "give_garrison_id") as string) ?? (Get(bs, "give_garrion_id") as string);
                if (effectKey == "SERVER_ADD_BOND_POSITION")
                    outp.Add(new BotPosTrait
                    {
                        kind = "pos", n = Num(Get(bb, "count")),
                        off = (Get(bs, "dir") as string) == "behind" ? -1 : 1,
                    });
                else if (effectKey == "SERVER_ADD_BOND_METHOD" && Equals(Get(bs, "add_method"), "same_row"))
                    outp.Add(new BotPosTrait
                    {
                        kind = "row", bonds = SplitBonds(Get(bs, "bond") as string),
                        n = Num(Get(bb, "multi"), 1),
                    });
                else if (Equals(Get(bs, "conditionkey"), "character_same_row"))
                    outp.Add(new BotPosTrait
                    {
                        kind = "row3", need = Num(Get(bb, "check_count"), 3), g = g,
                    });
                else if (Equals(Get(bs, "bond_add_type"), "by_charcount_samerow"))
                    outp.Add(new BotPosTrait
                    {
                        kind = "rowSkill", cap = Num(Get(bb, "max_add_count_per_battle"), 10),
                        n = Num(Get(bb, "bond_add_count_multi"), Num(Get(bb, "bond_add_count"), 1)),
                    });
                else if (!string.IsNullOrEmpty(giveId) && Equals(Get(g, "eventType"), "IN_BATTLE"))
                {
                    // 一条被授予的特质（targets 由文本读，同 garrisons/battle.js grantTargets）：只收「层数+」的那条
                    var g2 = gd.Garrison(giveId);
                    string desc = Get(g, "desc") as string ?? "";
                    if (g2 != null && (Get(g2, "desc") as string ?? "").Contains("层数+") && !desc.Contains("所有"))
                    {
                        if (desc.Contains("同一行最右边"))
                            outp.Add(new BotPosTrait { kind = "mostRight", g2 = g2 });
                        else
                            outp.Add(new BotPosTrait
                            {
                                kind = "grant", g2 = g2,
                                needBond = Get(bs, "check_bond_id") as string,
                            });
                    }
                }
                else if (effectKey == "act1autochess_gar_event_addition_cnt")
                    outp.Add(new BotPosTrait { kind = "extra", n = Num(Get(bb, "extra_cnt"), 1) });
                else if (effectKey == "SERVER_TRIGGER_ANOTHER" && Equals(Get(bs, "scope"), "front")
                    && (Get(bs, "event") as string ?? "").Split(',').Select(x => x.Trim()).Contains("SERVER_GAIN"))
                    outp.Add(new BotPosTrait { kind = "trigger" });
                else if (effectKey == "SERVER_FRONT_SAME_EFFECT_PREP_START")
                    outp.Add(new BotPosTrait { kind = "copy", copyEvent = "SERVER_PREP_START" });
                else if (effectKey == "SERVER_FRONT_SAME_EFFECT_PREP_FIN")
                    outp.Add(new BotPosTrait { kind = "copy", copyEvent = "SERVER_PREP_FIN" });
                string on = Get(g, "eventType") as string;
                for (int i = before; i < outp.Count; i++) outp[i].on = on;
            }
            cache[chessId] = outp;
            return outp;
        }

        /// <summary>一份布阵当成棋盘看：格 → 棋子、uid → 格 / 朝向、uid → 棋子（`planView`）。</summary>
        public sealed class PositionView
        {
            public readonly Dictionary<string, Dictionary<string, object>> at =
                new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            public readonly Dictionary<double, string> keyOf = new Dictionary<double, string>();
            public readonly Dictionary<double, string> dirOf = new Dictionary<double, string>();
            public readonly Dictionary<double, Dictionary<string, object>> byUid =
                new Dictionary<double, Dictionary<string, object>>();
        }

        /// <summary>一份布阵当成棋盘看（对拍 / 工具用）。</summary>
        public static PositionView PlanView(LayoutPlan plan, List<Dictionary<string, object>> pieces)
            => PlanViewOf(plan, pieces);

        static PositionView PlanViewOf(LayoutPlan plan, List<Dictionary<string, object>> pieces)
        {
            var view = new PositionView();
            foreach (var p in pieces) view.byUid[Num(Get(p, "uid"))] = p;
            foreach (var kv in plan.positions)
            {
                if (!view.byUid.TryGetValue(kv.Key, out var p)) continue;
                view.at[kv.Value] = p;
                view.keyOf[kv.Key] = kv.Value;
                view.dirOf[kv.Key] = PlanDir(plan, kv.Key);
            }
            return view;
        }

        /// <summary>`chessAhead`：沿 dir 走 k 格（负数：身后）的棋子，没有 / 不是棋子为 null。</summary>
        static Dictionary<string, object> ChessAhead(PositionView view, string key, string dir, int k = 1)
        {
            MatchBoard.ParseKey(key, out var r, out var c);
            var off = Dir.RotateOffset(0, k, dir);
            if (!view.at.TryGetValue(MatchBoard.TileKey(r + off.r, c + off.c), out var q)) return null;
            return Equals(Get(q, "kind"), "chess") ? q : null;
        }

        /// <summary>`rowChess`：这一行上有几枚棋子。</summary>
        static double RowChess(PositionView view, string key)
        {
            MatchBoard.ParseKey(key, out var r, out _);
            double n = 0;
            foreach (var kv in view.at)
            {
                if (!Equals(Get(kv.Value, "kind"), "chess")) continue;
                MatchBoard.ParseKey(kv.Key, out var rr, out _);
                if (rr == r) n++;
            }
            return n;
        }

        static List<string> BondIdsOf(Dictionary<string, object> rec)
            => (Get(rec, "bonds") as List<object> ?? new List<object>())
                .Select(x => x as string).Where(x => x != null).ToList();

        /// <summary>[ASSUMED] 一次备战里，`self`（站在 key、朝 dir）跑的特质 g 值多少层（白面鸮 / 塞雷娅 复制用）。</summary>
        static double PrepTraitValue(IMatchGameData gd, MatchPlayerState ps, PositionView view,
            Func<string, double> W, Dictionary<string, object> self, string key, string dir,
            Dictionary<string, object> g, bool copied = false)
        {
            var bb = Get(g, "bb") as Dictionary<string, object>;
            var bs = Get(g, "bbStr") as Dictionary<string, object>;
            List<string> own = BondIdsOf(gd.Chess(Get(self, "id") as string));
            double hand = ps.hand.Count(p => p != null && Equals(Get(p, "kind"), "chess"));
            double Sum(List<string> bonds, double n)
            {
                double s = 0;
                foreach (var b in bonds) s += n * W(b);
                return s;
            }
            switch (Get(g, "effectKey") as string)
            {
                case "SERVER_ADD_BOND_CHESS_ALL": return Sum(own, Num(Get(bb, "count")));
                case "SERVER_ADD_BOND": return Sum(SplitBonds(Get(bs, "bond") as string), Num(Get(bb, "count")));
                case "SERVER_ADD_MULTIPLE_BOND":
                {
                    var counts = SplitBonds(Get(bs, "count") as string).Select(x => KitShared.Num(x)).ToList();
                    var bonds = SplitBonds(Get(bs, "bond") as string);
                    double s = 0;
                    for (int i = 0; i < bonds.Count; i++)
                    {
                        double cnt = i < counts.Count ? counts[i]
                            : counts.Count > 0 ? counts[counts.Count - 1] : 0;
                        s += cnt * W(bonds[i]);
                    }
                    return s;
                }
                case "SERVER_ADD_BOND_METHOD":
                {
                    string method = Get(bs, "add_method") as string;
                    double per;
                    if (method == "shoplv") per = Num(Get(ps.shop, "level"));
                    else if (method == "round_gain_char") per = 3;
                    else if (method == "hand_count") per = hand;
                    else if (method == "same_row") per = RowChess(view, key);
                    else if (method == "same_bond_diff_lv") per = 3;
                    else per = 0;
                    return Sum(SplitBonds(Get(bs, "bond") as string), per * Num(Get(bb, "multi"), 1));
                }
                case "SERVER_ADD_BOND_POSITION":
                {
                    var other = ChessAhead(view, key, dir, (Get(bs, "dir") as string) == "behind" ? -1 : 1);
                    double v = Sum(own, Num(Get(bb, "count")));
                    if (other != null)
                        v += Sum(BondIdsOf(gd.Chess(Get(other, "id") as string)), Num(Get(bb, "count")));
                    return v;
                }
                case "SERVER_ADD_BOND_ACTIVATED_MOST_LAYER": return Num(Get(bb, "count"));
                case "SERVER_ADD_ACT_BOND_DIFF_LV_MOST_LAYER": return 3 * Num(Get(bb, "multi"), 1);
                case "SERVER_ADD_REFRESH_CNT_MULTIPLIER_BOND_LAYER":
                    return Sum(SplitBonds(Get(bs, "bond") as string),
                        Math.Min(Num(Get(bb, "max_layer"), double.PositiveInfinity), 3 * Num(Get(bb, "multiplier"))));
                case "SERVER_ADD_BOND_IN_HAND": return hand * Num(Get(bb, "count")) * 0.5;
                case "SERVER_ADD_BOND_ROUND_COIN_COST":
                    return Sum(SplitBonds(Get(bs, "bond") as string),
                        Math.Floor(15 / Math.Max(1, Num(Get(bb, "count"), 1))) * Num(Get(bb, "layer")));
                // 白面鸮复制歌蕾蒂娅 / 余时跳过同行门槛（garrisons/meta.js rowCondition, #473）
                case "SERVER_POOL_CHAR":
                case "SERVER_MOST_BOND":
                    return copied || !Equals(Get(bs, "conditionkey"), "character_same_row")
                        || RowChess(view, key) >= Num(Get(bb, "check_count"), 3) ? GIFT_VALUE : 0;
                case "SERVER_TRIGGER_ANOTHER":
                {
                    var q = ChessAhead(view, key, dir);
                    if (q == null) return 0;
                    double s = 0;
                    foreach (var kv in AcquireLayers(gd, ps, gd.Chess(Get(q, "id") as string)))
                        s += kv.Value * W(kv.Key);
                    return s;
                }
                case "SERVER_GAIN_RANDOM_EQUIP_CHESS_IN_POOL":
                case "SERVER_POOL_EQUIP": return 4;
                case "SERVER_GAIN_FREE_REFRESH_COUNT":
                case "SERVER_ONCE_GOLD_WITH_BOND_CONDITION": return 2;
                default: return 0;
            }
        }

        /// <summary>[ASSUMED] §37.37 `p`（在 key、朝 dir）的一条位置特质每回合加多少层。</summary>
        static double PositionTraitValue(IMatchGameData gd, MatchPlayerState ps, PositionView view,
            Func<string, double> W, Dictionary<string, object> p, string key, string dir,
            BotPosTrait t, bool final)
        {
            // 最终攻势不再吃战斗层（finalAssault.js layerGainsEnabled false），之后也没有备战
            if (final && (t.on == "IN_BATTLE" || t.on == "SERVER_PREP_START")) return 0;
            Dictionary<string, object> Front() => ChessAhead(view, key, dir, 1);
            List<string> BondsOfQ(Dictionary<string, object> q)
                => q == null ? new List<string>() : BondIdsOf(gd.Chess(Get(q, "id") as string));
            double Sum(List<string> bonds, double n)
            {
                double s = 0;
                foreach (var b in bonds) s += n * W(b);
                return s;
            }
            switch (t.kind)
            {
                case "pos":
                {
                    var q = ChessAhead(view, key, dir, (int)t.off);
                    return q != null ? Sum(BondsOfQ(q), t.n) : 0;
                }
                case "row": return Sum(t.bonds ?? new List<string>(), t.n * RowChess(view, key));
                case "row3":
                {
                    if (RowChess(view, key) < t.need) return 0;
                    if (Equals(Get(t.g, "eventType"), "SERVER_PREP_START")) return final ? 0 : GIFT_VALUE;
                    var bs = Get(t.g, "bbStr") as Dictionary<string, object>;
                    return Sum(SplitBonds(Get(bs, "bond_id") as string),
                        3 * Num(Get(Get(t.g, "bb"), "bond_add_count"), 1));
                }
                case "rowSkill": return Math.Min(t.cap, 2 * t.n * RowChess(view, key));
                case "grant":
                {
                    var q = Front();
                    if (q == null || (t.needBond != null && !BondsOfQ(q).Contains(t.needBond))) return 0;
                    var bb = Get(t.g2, "bb") as Dictionary<string, object>;
                    var bs = Get(t.g2, "bbStr") as Dictionary<string, object>;
                    double n = (Get(bs, "key") as string) == "act1autochess_gar_event_useskill"
                        ? 0.5 * Num(Get(bb, "max_add_count_per_battle"), 10) : 4;
                    return Sum((Get(bs, "bond_type") as string) == "bond_self"
                        ? BondsOfQ(q) : SplitBonds(Get(bs, "bond_id") as string), n);
                }
                case "mostRight":
                {
                    // 这一行最右的棋子在每次部署时都吃到：倒下再上场的（砾 / 幽灵鲨 / 瑕光 …）会再拿一次
                    MatchBoard.ParseKey(key, out var r, out _);
                    Dictionary<string, object> q = null;
                    double qc = double.NegativeInfinity;
                    foreach (var kv in view.at)
                    {
                        if (!Equals(Get(kv.Value, "kind"), "chess")) continue;
                        MatchBoard.ParseKey(kv.Key, out var rr, out var cc);
                        if (rr == r && cc > qc) { q = kv.Value; qc = cc; }
                    }
                    if (q == null) return 0;
                    var gd2 = gd;
                    bool stacker = (Get(gd2.Chess(Get(q, "id") as string), "garrisonIds") as List<object>
                            ?? new List<object>())
                        .Any(gid => STACK_RE.IsMatch(Get(Get(gd2.Garrison(gid as string), "bbStr"), "key") as string ?? ""));
                    var tbb = Get(t.g2, "bb") as Dictionary<string, object>;
                    var tbs = Get(t.g2, "bbStr") as Dictionary<string, object>;
                    return Sum(SplitBonds(Get(tbs, "bond_id") as string),
                        Math.Min(Num(Get(tbb, "max_add_count_per_battle"), 24),
                            Num(Get(tbb, "bond_add_count"), 4) * (stacker ? 4 : 1)));
                }
                case "extra":
                {
                    var q = Front();
                    if (q == null) return 0;
                    var rec = gd.Chess(Get(q, "id") as string);
                    double s = 0;
                    foreach (var b in BondsOfQ(q))
                        if (EngineFor(gd, rec, b)) s += 4 * t.n * W(b);
                    return s;
                }
                case "trigger":
                {
                    var q = Front();
                    if (q == null) return 0;
                    double s = 0;
                    foreach (var kv in AcquireLayers(gd, ps, gd.Chess(Get(q, "id") as string)))
                        s += kv.Value * W(kv.Key);
                    return s;
                }
                case "copy":
                {
                    // 「进入休整期时」下一次备战才付：最终攻势的备战之后没有
                    if (final && t.copyEvent == "SERVER_PREP_START") return 0;
                    var q = Front();
                    if (q == null) return 0;
                    double v = 0;
                    foreach (var raw in Get(gd.Chess(Get(q, "id") as string), "garrisonIds") as List<object>
                        ?? new List<object>())
                    {
                        var g = gd.Garrison(raw as string);
                        if (g != null && Equals(Get(g, "eventType"), t.copyEvent)
                            && !(Get(g, "effectKey") as string ?? "").StartsWith("SERVER_FRONT_SAME_EFFECT", StringComparison.Ordinal))
                            v += PrepTraitValue(gd, ps, view, W, p, key, dir, g, true);
                    }
                    return v;
                }
                default: return 0;
            }
        }

        static readonly Regex STACK_RE = new Regex("gar_event_(selfdead|onstart)$", RegexOptions.Compiled);

        // ---- §37.70 阿戈尔的开战吞噬（devour） -------------------------------------------------------------
        const string TRENCH_BUFF = "act1autochess_equip_acarm078_global_buff";
        static readonly int[][] N4 = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };

        /// <summary>`devourModel` 的单位读数。</summary>
        public sealed class BotDevourUnit
        {
            public bool member;
            public double tier = 1, hp, loss, atk, atkMul = 1;
            public bool trench;
        }

        /// <summary>`devourModel` 的结果。</summary>
        public sealed class BotDevourModel
        {
            public Dictionary<double, BotDevourUnit> units = new Dictionary<double, BotDevourUnit>();
            public double revives;
            public bool rowFirst;
        }

        /// <summary>[ASSUMED] §37.70 有激活阿戈尔时，开战吞噬对阵容每块棋子的结果（没有 → null）。</summary>
        public static BotDevourModel DevourModel(IMatchGameData gd, MatchPlayerState ps,
            List<Dictionary<string, object>> chess, Dictionary<string, object> bonds)
        {
            if (!Truthy(Get(Get(bonds, "egirShip"), "active"))) return null;
            var bond = gd.Bond("egirShip");
            var bb = Get(bond, "bb") as Dictionary<string, object>;
            double hit = Num(Get(bb, "damage_value"));
            double memberHp = 1 + Num(Get(bb, "base_max_hp"))
                + Num(Get(bb, "max_hp_per_stack"))
                    * (ps.layers != null && ps.layers.TryGetValue("egirShip", out var lv) ? lv : 0);
            var outp = new BotDevourModel();
            foreach (var p in chess)
            {
                var rec = gd.Chess(Get(p, "id") as string);
                bool member = (Get(rec, "bonds") as List<object> ?? new List<object>()).Contains("egirShip");
                var cv = ps.CultivationFor(rec);
                var mul = cv != null ? Potential.CultivateMul(id => gd.Effect(id), cv.Value.cultivate) : null;
                var stats = Get(rec, "stats") as Dictionary<string, object>;
                double hp = Or(Get(stats, "maxHp"), 0) * (mul?.hp ?? 1) * (member ? memberHp : 1);
                double loss = Damage.Mitigate(hit, "phys",
                    new UnitStats { def = Or(Get(stats, "def"), 0) * (mul?.def ?? 1) }, 0);
                bool trench = (Get(p, "items") as List<object> ?? new List<object>()).Any(it =>
                    (Get(gd.Item(Get(it, "id") as string), "buffs") as List<object> ?? new List<object>())
                        .Any(b => Equals(Get(Get(b, "bbStr"), "key"), TRENCH_BUFF)));
                double uid = Num(Get(p, "uid"));
                outp.units[uid] = new BotDevourUnit
                {
                    member = member, tier = Or(Get(rec, "tier"), 1), hp = hp, loss = loss, trench = trench,
                    atk = Or(Get(stats, "atk"), 0), atkMul = mul?.atk ?? 1,
                };
            }
            // 5 人档按模拟的读法（bonds/core.js reached）：成员数到档，或档位索引到该阈值
            double need = Num(Get(bb, "power_bond_char_cnt"));
            double at = -1;
            if (Get(bond, "thresholds") is List<object> ths)
                for (int i = 0; i < ths.Count; i++) if (Num(ths[i]) == need) { at = i; break; }
            var st = Get(bonds, "egirShip") as Dictionary<string, object>;
            bool five = need > 0 && (Or(Get(st, "count"), 0) >= need || (at >= 0 && Or(Get(st, "tier"), 0) >= at + 1));
            outp.revives = five ? Math.Max(0, Math.Floor(Num(Get(bb, "max_free_respawn_cnt")))) : 0;
            outp.rowFirst = Truthy(Get(gd.Config, "version"));
            return outp;
        }

        /// <summary>吞噬模型下的一份布阵：每块被吞噬的棋子挨了几次、哪些会一直倒下、每名成员各咬了谁。</summary>
        public static (Dictionary<double, double> marks, HashSet<double> down, Dictionary<double, HashSet<double>> markedBy)
            DevourMarks(PositionView view, BotDevourModel dm)
        {
            var tiles = new Dictionary<double, (double r, double c)>();
            (double r, double c) Tile(double uid)
            {
                if (tiles.TryGetValue(uid, out var t)) return t;
                MatchBoard.ParseKey(view.keyOf[uid], out var r, out var c);
                tiles[uid] = (r, c);
                return (r, c);
            }
            var members = view.keyOf.Keys.Where(uid => dm.units.TryGetValue(uid, out var u) && u.member).ToList();
            // 标记顺序：版本数据从最下一行开始、从左；否则从左、从上
            members.Sort((a, b) =>
            {
                var ta = Tile(a);
                var tb = Tile(b);
                double d1 = dm.rowFirst ? ta.r - tb.r : ta.c - tb.c;
                if (d1 != 0) return d1 < 0 ? -1 : 1;
                double d2 = dm.rowFirst ? ta.c - tb.c : tb.r - ta.r;
                if (d2 != 0) return d2 < 0 ? -1 : 1;
                double d3 = a - b;
                return d3 < 0 ? -1 : d3 > 0 ? 1 : 0;
            });
            List<Dictionary<string, object>> Targets(double uid)
            {
                var t = Tile(uid);
                if (dm.units[uid].trench)
                    return N4.Select(o => view.at.TryGetValue(
                        MatchBoard.TileKey(t.r + o[0], t.c + o[1]), out var q) ? q : null).ToList();
                var off = Dir.RotateOffset(0, 1, view.dirOf[uid]);
                return new List<Dictionary<string, object>>
                {
                    view.at.TryGetValue(MatchBoard.TileKey(t.r + off.r, t.c + off.c), out var qq) ? qq : null,
                };
            }
            var marks = new Dictionary<double, double>();
            var markedBy = new Dictionary<double, HashSet<double>>();
            foreach (var uid in members)
            {
                var mine = new HashSet<double>();
                var seen = new HashSet<double> { uid };
                var queue = new List<double> { uid };
                for (int guard = 0; queue.Count > 0 && guard < 64; guard++)
                {
                    var head = queue[0];
                    queue.RemoveAt(0);
                    foreach (var q in Targets(head))
                    {
                        if (q == null) continue;
                        double quid = Num(Get(q, "uid"));
                        if (!dm.units.ContainsKey(quid) || seen.Contains(quid)) continue;
                        if (markedBy.TryGetValue(quid, out var mb) && mb.Contains(uid)) continue;
                        seen.Add(quid);
                        mine.Add(quid);
                        marks[quid] = (marks.TryGetValue(quid, out var mn) ? mn : 0) + 1;
                        if (dm.units[quid].member) queue.Add(quid);
                    }
                }
                markedBy[uid] = mine;
            }
            var down = new HashSet<double>();
            var fallen = new List<double>();
            foreach (var kv in marks)
            {
                var u = dm.units[kv.Key];
                if (!(kv.Value * u.loss >= u.hp)) continue;
                if (u.member) fallen.Add(kv.Key);
                else down.Add(kv.Key);
            }
            // 5 人档的复活：按棋盘位置，从左到右、同一列从下到上（egirReviveScan）
            fallen.Sort((a, b) =>
            {
                var ta = Tile(a);
                var tb = Tile(b);
                double d1 = ta.c - tb.c;
                if (d1 != 0) return d1 < 0 ? -1 : 1;
                double d2 = ta.r - tb.r;
                if (d2 != 0) return d2 < 0 ? -1 : 1;
                double d3 = a - b;
                return d3 < 0 ? -1 : d3 > 0 ? 1 : 0;
            });
            for (int i = (int)dm.revives; i < fallen.Count; i++) down.Add(fallen[i]);
            return (marks, down, markedBy);
        }

        /// <summary>§37.70 一份布阵的吞噬值：被咬掉的棋子按档扣分，没倒下的加分。</summary>
        public static double DevourValue(PositionView view, BotDevourModel dm, double w)
        {
            if (dm == null || w == 0) return 0;
            var (marks, down, _) = DevourMarks(view, dm);
            double v = 0;
            foreach (var uid in marks.Keys)
                v += (down.Contains(uid) ? -1 : 1) * dm.units[uid].tier;
            return v * w;
        }

        /// <summary>§37.37 一份布阵的位置特质总值（`dm` 有则再算吞噬）。</summary>
        static double PositionValue(IMatchGameData gd, MatchPlayerState ps, PositionView view,
            Func<string, double> W, bool final, BotDevourModel dm = null)
        {
            double v = DevourValue(view, dm, W("egirShip"));
            foreach (var kv in view.keyOf)
            {
                var p = view.byUid[kv.Key];
                if (!Equals(Get(p, "kind"), "chess")) continue;
                foreach (var t in PositionTraitsOf(gd, gd.Chess(Get(p, "id") as string)))
                    v += PositionTraitValue(gd, ps, view, W, p, kv.Value, view.dirOf[kv.Key], t, final);
            }
            return v;
        }

        /// <summary>用一行上场棋子算盟约（`computeBonds(gd, { board, hand, layers, bondCountBonus })`）。</summary>
        static Dictionary<string, object> PositionBonds(IMatchGameData gd, MatchPlayerState ps,
            List<Dictionary<string, object>> chess)
        {
            var trial = new MatchPlayerState { m = ps.m, gd = gd };
            for (int i = 0; i < chess.Count; i++) trial.board.Set("x" + i, chess[i]);
            var inSet = new HashSet<double>(chess.Select(p => Num(Get(p, "uid"), double.NaN)));
            trial.hand = ps.hand
                .Where(p => p != null && !inSet.Contains(Num(Get(p, "uid"), double.NaN))).ToList();
            trial.layers = ps.layers;
            trial.bondCountBonus = ps.bondCountBonus;
            return MatchBondsMeta.ComputeBonds(gd, trial);
        }

        /// <summary>
        /// [ASSUMED] §37.70 `devourTwinsSteps`：普通回合里，把每个「吞噬会咬倒一块」的候选按位置重排成吞噬安全的双胞胎。
        /// </summary>
        public static List<LayoutPlan> DevourTwinsSteps(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> pieces, List<LayoutPlan> plans, BotBuyContext ctx)
        {
            var outp = new List<LayoutPlan>();
            foreach (var plan in plans)
            {
                var twin = PositionPlanSteps(m, ps, pieces, plan, ctx, devourOnly: true);
                if (twin != null)
                {
                    twin.lineup = plan.lineup;
                    twin.swaps = plan.swaps;
                    outp.Add(twin);
                }
            }
            return outp;
        }

        /// <summary>一次尝试的候选：计划、位置值、布阵值。</summary>
        sealed class PositionBest
        {
            public LayoutPlan plan;
            public double T;
            public double L;
        }

        /// <summary>
        /// §37.37 [ASSUMED] `positionPlanSteps`：把默认布阵按位置特质重排（特质棋子换到任意合法格 / 朝向，
        /// 与占位者互换；搭档挪到特质看向的格），只在位置值变大、布阵值不跌破默认布阵 3 % 时采纳。
        /// 最终布阵时排在演练候选第一位；没有改善时返回 null。
        /// </summary>
        public static LayoutPlan PositionPlanSteps(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, LayoutPlan basePlan, BotBuyContext ctx,
            bool devourOnly = false, bool feed = false)
            => PositionPlanCore(m, ps, chosen, basePlan, ctx, devourOnly, feed, false, out _, out _);

        /// <summary>§37.77 `positionPlanSteps(..., { feed: true, rate: true })`：只给「喂食」后的首领伤害打分。</summary>
        public static double? PositionFeedRate(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, LayoutPlan basePlan, BotBuyContext ctx)
        {
            PositionPlanCore(m, ps, chosen, basePlan, ctx, false, true, true, out var rate, out var done);
            return done ? rate : (double?)null;
        }

        /// <summary>§37.77 `positionPlanSteps(..., { feed: true })`：按喂食后的首领伤害重排（没有吞噬模型 → null）。</summary>
        public static LayoutPlan PositionFeedPlan(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, LayoutPlan basePlan, BotBuyContext ctx)
            => PositionPlanCore(m, ps, chosen, basePlan, ctx, false, true, false, out _, out _);

        static LayoutPlan PositionPlanCore(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, LayoutPlan basePlan, BotBuyContext ctx,
            bool devourOnly, bool feed, bool rate, out double rateValue, out bool rateDone)
        {
            rateValue = 0;
            rateDone = false;
            var pgd = ps.gd ?? m.Gd;
            var chess = chosen
                .Where(p => Equals(Get(p, "kind"), "chess") && basePlan.positions.ContainsKey(Num(Get(p, "uid"))))
                .ToList();
            bool final = m.Wave == null && m.Round == m.Gd.BossRound;
            // 阵容的盟约（同 lineupScore 的读法）：一层只算激活的盟约，focus 最重
            var bonds = PositionBonds(pgd, ps, chess);
            double W(string b)
            {
                if (!(bonds.TryGetValue(b, out var raw) && raw is Dictionary<string, object> st)
                    || !Truthy(Get(st, "active"))) return 0;
                if (b == ctx.focus) return 1;
                return Truthy(Get(pgd.Bond(b), "isCore")) ? 0.5 : 0.3;
            }
            // §37.70 普通回合里阿戈尔的开战吞噬；§37.77 最终攻势的喂食候选也用它
            var dm = (m.Wave != null || feed) && W("egirShip") > 0 ? DevourModel(pgd, ps, chess, bonds) : null;
            if (feed && dm == null) return null;
            if (devourOnly && (dm == null || DevourMarks(PlanViewOf(basePlan, chess), dm).down.Count == 0))
                return null;
            var traitUids = chess
                .Where(p =>
                {
                    double uid = Num(Get(p, "uid"));
                    return (!devourOnly && !feed
                            && PositionTraitsOf(pgd, pgd.Chess(Get(p, "id") as string)).Count > 0)
                        || (dm != null && dm.units.TryGetValue(uid, out var du) && du.member);
                })
                .Select(p => Num(Get(p, "uid"))).ToList();
            if (traitUids.Count == 0) return null;
            var model = Field(m, ps);
            var deployMap = ps.DeployMap();
            var recs = new Dictionary<double, Dictionary<string, object>>();
            var legal = new Dictionary<double, List<string>>();
            foreach (var p in chess)
            {
                double uid = Num(Get(p, "uid"));
                var rec = RangeRec(ps, pgd.Chess(Get(p, "id") as string));
                if (rec != null) recs[uid] = rec;
                var cls = MatchBoard.PlaceClass(ps, pgd.Chess(Get(p, "id") as string));
                legal[uid] = MatchBoard.LegalTiles(deployMap, cls)
                    .Select(rc => MatchBoard.TileKey(rc[0], rc[1])).ToList();
            }
            var allTiles = MatchBoard.LegalTiles(deployMap, "all");
            var units = new Dictionary<string, BotUnit>(StringComparer.Ordinal);
            BotUnit Unit(double uid, string key, string dir)
            {
                string k = MatchBoard.JsStr(uid) + "|" + key + "|" + dir;
                if (!units.TryGetValue(k, out var u))
                {
                    MatchBoard.ParseKey(key, out var r, out var c);
                    u = UnitOf(recs.TryGetValue(uid, out var rec) ? rec : null, key, r, c, dir, model);
                    units[k] = u;
                }
                return u;
            }
            double LayoutValue(LayoutPlan plan)
            {
                var layout = new MatchBotLayout(model, LAYOUT_PARAMS);
                foreach (var p in chess)
                {
                    double uid = Num(Get(p, "uid"));
                    if (!recs.ContainsKey(uid)) continue;
                    layout.units.Add(Unit(uid, plan.Get(uid), PlanDir(plan, uid)));
                }
                return layout.Value();
            }
            double Score(LayoutPlan plan) => feed
                ? FeedDps(ps, plan, chess, dm, recs, Unit, LeaderShareOf(m, ps), model, FaFightSeconds(m))
                : devourOnly
                    ? DevourValue(PlanViewOf(plan, chess), dm, W("egirShip"))
                    : PositionValue(pgd, ps, PlanViewOf(plan, chess), W, final, dm);
            if (rate)
            {
                rateValue = Score(basePlan);
                rateDone = true;
                return null;
            }
            double baseLayout = LayoutValue(basePlan);
            double floor = feed ? double.NegativeInfinity
                : baseLayout - POSITION_TOLERANCE * Math.Abs(baseLayout);
            var cur = ClonePlan(basePlan);
            double curT = Score(cur);
            double t0 = curT;
            PositionBest TryPlan(LayoutPlan plan, PositionBest best)
            {
                double T = Score(plan);
                if (T <= curT + 0.5 || (best != null && T < best.T)) return best;
                double L = LayoutValue(plan);
                if (L < floor || (best != null && T == best.T && L <= best.L)) return best;
                return new PositionBest { plan = plan, T = T, L = L };
            }
            // 把 uid 挪到 key、朝 dir；占位的棋子（若能站回原格）与之互换
            LayoutPlan Moved(LayoutPlan plan, double uid, string key, string dir)
            {
                string from = plan.Get(uid);
                double? occ = null;
                foreach (var kv in plan.positions)
                    if (kv.Value == key && kv.Key != uid) { occ = kv.Key; break; }
                if (occ != null && !(legal.TryGetValue(occ.Value, out var ok) && ok.Contains(from))) return null;
                var next = ClonePlan(plan);
                next.Set(uid, key);
                next.SetDir(uid, dir);
                if (occ != null) next.Set(occ.Value, from);
                return next;
            }
            for (int iter = 0; iter < 4; iter++)
            {
                PositionBest best = null;
                foreach (var uid in traitUids)
                {
                    foreach (var key in legal[uid])
                        foreach (var dir in PLAN_DIRS)
                        {
                            var next = Moved(cur, uid, key, dir);
                            if (next != null) best = TryPlan(next, best);
                        }
                    // 搭档挪到这枚棋子的特质看的地方（身前、身后、同一行）
                    string key0 = cur.Get(uid), dir0 = PlanDir(cur, uid);
                    MatchBoard.ParseKey(key0, out var r, out _);
                    var spots = new List<string>();
                    var spotSet = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var k in new[] { 1, -1 })
                    {
                        MatchBoard.ParseKey(key0, out var pr, out var pc);
                        var off = Dir.RotateOffset(0, k, dir0);
                        string sk = MatchBoard.TileKey(pr + off.r, pc + off.c);
                        if (spotSet.Add(sk)) spots.Add(sk);
                    }
                    foreach (var rc in allTiles)
                        if (rc[0] == r)
                        {
                            string sk = MatchBoard.TileKey(rc[0], rc[1]);
                            if (spotSet.Add(sk)) spots.Add(sk);
                        }
                    foreach (var q in chess)
                    {
                        double quid = Num(Get(q, "uid"));
                        if (quid == uid) continue;
                        foreach (var spot in spots)
                        {
                            if (!(legal.TryGetValue(quid, out var qlegal) && qlegal.Contains(spot))
                                || cur.Get(quid) == spot) continue;
                            foreach (var qd in PLAN_DIRS)
                            {
                                var next = Moved(cur, quid, spot, qd);
                                if (next != null) best = TryPlan(next, best);
                            }
                        }
                    }
                }
                if (best == null) break;
                cur = best.plan;
                curT = best.T;
            }
            return curT > t0 + 0.5 ? cur : null;
        }
    }
}
