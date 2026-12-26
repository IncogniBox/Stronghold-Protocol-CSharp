// Stronghold.Sim / Match/MatchBotFinalAssault.cs
//
// 逐行移植自上游 0.4 `server/match/bot.js` §37.67 最终攻势的伤害装备：
//   * `faItemMods` / `faSumMods` / `faAttackRate` / `faModDps`——一件装备对携带者输出的增益读数；
//   * `faHunts` / `faHuntDefers` / `faRehearsalTicks` / `faFightSeconds` / `faLead`——狩猎条件与战斗长度；
//   * `faItemTarget` / `faEquipHeld` / `faKeeps` / `faItemHunt`——把伤害装备给排练里首领伤害收益最高的干员、
//     卖掉板凳、刷新商店继续找装备。
// `equipHand`（规程的装备栏）C# 尚未移植，手牌格沿用统一手牌行。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`faItemMods` 的读数。</summary>
    public sealed class FaMod
    {
        public double atk, aspd, stack, cap, resPen;
        public bool weak;
    }

    /// <summary>`ps._botFaLead`：这次排练里每块棋子对首领造成的伤害。</summary>
    public sealed class BotFaLeadState
    {
        public int round;
        public Dictionary<double, double> lead;
    }

    public static partial class MatchBot
    {
        const string FA_STAT_BUFF = "attr_common_global_buff";
        const string FA_RES_PEN_BUFF = "magic_penetrate_global_buff";
        const string FA_WEAK_BUFF = "act1autochess_equip_acarm067_global_buff";
        const string FA_DRAIN_BUFF = "periodic_damage";

        /// <summary>[ASSUMED] #315：首领回合排练的战斗秒数（可见倒计时）。</summary>
        public const double FA_REHEARSAL_SECONDS = 240;

        static double N(object v) => KitShared.Num(v, 0);

        /// <summary>§37.67 一件被动装备对携带者命中的加成；没有伤害 / 不是被动 / 会流失自己 → null。</summary>
        public static FaMod FaItemMods(Dictionary<string, object> rec)
        {
            if (rec == null || !Equals(Get(rec, "itemType"), "EQUIP")) return null;
            string kind = Get(rec, "kind") as string;
            if (kind == null || !kind.StartsWith("passive", StringComparison.Ordinal)) return null;
            var mod = new FaMod();
            bool drain = false;
            foreach (var raw in Get(rec, "buffs") as List<object> ?? new List<object>())
            {
                var b = raw as Dictionary<string, object>;
                var bb = Get(b, "bb") as Dictionary<string, object>;
                string key = Get(Get(b, "bbStr"), "key") as string;
                if (key == FA_DRAIN_BUFF) drain = true;
                else if (key == FA_STAT_BUFF) { mod.atk += N(Get(bb, "atk")); mod.aspd += N(Get(bb, "attack_speed")); }
                else if (key == FA_RES_PEN_BUFF) mod.resPen += N(Get(bb, "magic_resist_penetrate"));
                else if (key == FA_WEAK_BUFF) mod.weak = true;
                else if (Equals(Get(b, "countType"), "COUNTING")
                    && N(Get(bb, "attack_speed")) > 0 && N(Get(bb, "max_buff_cnt")) > 0)
                {
                    mod.stack += N(Get(bb, "attack_speed"));
                    mod.cap = Math.Max(mod.cap, Math.Floor(N(Get(bb, "max_buff_cnt"))));
                }
            }
            if (drain || !(mod.atk > 0 || mod.aspd > 0 || mod.stack > 0 || mod.resPen > 0 || mod.weak)) return null;
            return mod;
        }

        /// <summary>携带者身上几件装备的加成之和（攻击 % / ASPD 直接相加，层数取最大上限）。</summary>
        public static FaMod FaSumMods(List<FaMod> list)
        {
            var outp = new FaMod();
            foreach (var x in list)
            {
                if (x == null) continue;
                outp.atk += x.atk;
                outp.aspd += x.aspd;
                outp.resPen += x.resPen;
                outp.weak = outp.weak || x.weak;
                if (x.stack > 0) { outp.stack += x.stack; outp.cap = Math.Max(outp.cap, x.cap); }
            }
            return outp;
        }

        /// <summary>一场 `T` 秒的战斗里，带 ASPD 加成且每次攻击再加 `stack`（≤ `cap` 层）时的每秒攻击次数。</summary>
        public static double FaAttackRate(Dictionary<string, object> st, double aspd, double stack, double cap, double T)
        {
            double Iv(double a) => Math.Max(0.2, Or(Get(st, "bat"), 1) * 100
                / Math.Max(ASPD_MIN, Or(Get(st, "aspd"), 100) + a));
            if (!(stack > 0 && cap > 0 && T > 0)) return 1 / Iv(aspd);
            double t = 0;
            for (int k = 0; k < cap; k++)
            {
                double d = Iv(aspd + stack * k);
                if (t + d > T) return (k + (T - t) / d) / T;
                t += d;
            }
            return (cap + (T - t) / Iv(aspd + stack * cap)) / T;
        }

        /// <summary>带装备加成的每秒伤害（按战场模型的护甲加权；`dpsVs` 的算法）。</summary>
        public static double FaModDps(Dictionary<string, object> rec, MatchBotModel model, FaMod mod, double T)
        {
            var st = Get(rec, "stats") as Dictionary<string, object>;
            if (st == null || IsHealer(rec)) return 0;
            double atk = Or(Get(st, "atk"), 0) * (1 + mod.atk);
            string type = (Get(rec, "dmgType") as string) == "arts" ? "arts" : "phys";
            double resPen = Math.Min(1, mod.resPen);
            var armor = model != null && model.armor != null && model.armor.Count > 0
                ? model.armor
                : new List<MatchBotArmor> { new MatchBotArmor { w = 1, def = 0, res = 0 } };
            double hit = 0;
            foreach (var a in armor)
            {
                var target = new UnitStats { def = a.def, res = a.res };
                hit += a.w * (mod.weak
                    ? Math.Max(Damage.MitigateIgn(atk, "phys", target, 0, 0, resPen, 0, 0),
                        Damage.MitigateIgn(atk, "arts", target, 0, 0, resPen, 0, 0))
                    : Damage.MitigateIgn(atk, type, target, 0, 0, resPen, 0, 0));
            }
            double d = hit * FaAttackRate(st, mod.aspd, mod.stack, mod.cap, T) * CrowdOf(rec);
            return (Get(rec, "attackKind") as string) == "none" ? d * 0.4 : d;
        }

        /// <summary>这个座位这一备战是否在找伤害装备：最终攻势上机器人自己的座位（非 AI 托管）。</summary>
        public static bool FaHunts(IMatchGameData gd, int round, MatchPlayerState ps)
            => round == gd.BossRound && ps != null && ps.isBot && !ps.autoplay;

        /// <summary>§37.77 喂食候选的数量上限。</summary>
        public const int FA_FEED_PLANS = 2;
        /// <summary>§37.77 鼓舞技能（浊心斯卡蒂 3 技能）的 id。</summary>
        const string TIDE_SKILL = "skchr_skadi2_3";

        /// <summary>§37.77 模拟的取攻击顺序：气流百分比乘自身 ATK，再加被喂的最终加算，最后乘练度。</summary>
        public static double FedAtk(double atk, double marked, double cultivate, double airflow)
            => (atk * airflow + marked) * cultivate;

        /// <summary>
        /// [ASSUMED] §37.77 一块覆盖格里有首领在射程内的时间份额：自缚首领的身体是整场；会走的首领按路线停留时间。
        /// 场上没有首领时每块棋子都算整场。
        /// </summary>
        public static Func<HashSet<string>, double> LeaderShareOf(IMatchBotFieldHost m, MatchPlayerState ps)
        {
            var lead = Field(m, ps, true).lead;
            if (lead != null)
                return cover => cover.Any(k => lead.tiles.Contains(k)) ? 1 : 0;
            var rt = Field(m, ps).routes.FirstOrDefault(x => !x.fly && x.dwell > 0);
            if (rt == null) return _ => 1;
            var time = new Dictionary<string, double>(StringComparer.Ordinal);
            double total = 0;
            for (int i = 0; i < rt.tiles.Count; i++)
            {
                string k = rt.tiles[i];
                double t = rt.tileTime + (i < 2 && rt.dwell != 0 ? rt.dwell : 0);
                time[k] = (time.TryGetValue(k, out var tv) ? tv : 0) + t;
                total += t;
            }
            return cover =>
            {
                double t = 0;
                foreach (var k in cover) if (time.TryGetValue(k, out var x)) t += x;
                return Math.Min(1, t / total);
            };
        }

        /// <summary>带指定 ATK 的每秒伤害（`dpsVs` 的算法；喂食后的攻击用）。</summary>
        static double DpsVsAtk(Dictionary<string, object> rec, double def, double res, double atk)
        {
            var st = Get(rec, "stats") as Dictionary<string, object>;
            if (st == null || IsHealer(rec)) return 0;
            string type = (Get(rec, "dmgType") as string) == "arts" ? "arts" : "phys";
            double hit = Damage.Mitigate(atk, type, new UnitStats { def = def, res = res }, 0);
            double d = hit / IntervalOf(st) * CrowdOf(rec);
            return (Get(rec, "attackKind") as string) == "none" ? d * 0.4 : d;
        }

        /// <summary>[ASSUMED] §37.77 一份布阵在吞噬喂食下对最终攻势首领的每秒伤害。</summary>
        public static double FeedDps(MatchPlayerState ps, LayoutPlan plan,
            List<Dictionary<string, object>> chess, BotDevourModel dm,
            Dictionary<double, Dictionary<string, object>> recs,
            Func<double, string, string, BotUnit> unit,
            Func<HashSet<string>, double> share, MatchBotModel model, double T)
        {
            if (dm == null) return 0;
            var (_, down, markedBy) = DevourMarks(PlanView(plan, chess), dm);
            double Dps(Dictionary<string, object> rec, double atk)
            {
                double v = 0;
                foreach (var a in model.armor) v += a.w * DpsVsAtk(rec, a.def, a.res, atk);
                return v;
            }
            double Up(double uid, Dictionary<string, object> rec)
            {
                if (!down.Contains(uid)) return 1;
                var st = Get(rec, "stats") as Dictionary<string, object>;
                return Math.Max(0, 1 - Num(Get(st, "respawnTime")) / T);
            }
            double AtkOf(double uid, BotUnit u)
            {
                var d = dm.units[uid];
                double F = 0;
                if (markedBy.TryGetValue(uid, out var list))
                    foreach (var t in list)
                        if (dm.units.TryGetValue(t, out var du)) F += du.atk;
                return FedAtk(d.atk, F, d.atkMul, u.atkMul);
            }
            var dealers = new List<(Dictionary<string, object> rec, string key, double atk, double hit)>();
            double total = 0;
            foreach (var p in chess)
            {
                double uid = Num(Get(p, "uid"));
                if (!recs.TryGetValue(uid, out var rec) || !dm.units.ContainsKey(uid)) continue;
                var u = unit(uid, plan.Get(uid), PlanDir(plan, uid));
                if (!u.ground) continue;
                double hit = share(u.cover);
                if (!(hit > 0)) continue;
                double atk = AtkOf(uid, u);
                dealers.Add((rec, u.key, atk, hit * Up(uid, rec)));
                total += Dps(rec, atk) * (hit * Up(uid, rec));
            }
            foreach (var p in chess)
            {
                double uid = Num(Get(p, "uid"));
                if (!recs.TryGetValue(uid, out var rec)) continue;
                var sk = Get(rec, "skill") as Dictionary<string, object>;
                if ((Get(sk, "skillId") as string) != TIDE_SKILL || !dm.units.ContainsKey(uid)) continue;
                var u = unit(uid, plan.Get(uid), PlanDir(plan, uid));
                double atk = AtkOf(uid, u);
                double duration = Num(Get(sk, "duration")), spCost = Num(Get(sk, "spCost"));
                double duty = Up(uid, rec) * duration / Math.Max(1, duration + spCost);
                var bb = Get(sk, "bb") as Dictionary<string, object>;
                foreach (var e in dealers)
                    if (u.cover.Contains(e.key))
                        total += duty * e.hit
                            * (Dps(e.rec, e.atk + Num(Get(bb, "atk")) * atk) - Dps(e.rec, e.atk));
                total += duty * Num(Get(bb, "atk_scale")) * atk * share(u.cover);
            }
            return total;
        }

        /// <summary>[ASSUMED] §37.77 `devourFeedSteps`：喂食后首领伤害最高的至多两份候选。</summary>
        public static List<LayoutPlan> DevourFeedSteps(IMatchBotPlanHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> pieces, List<LayoutPlan> plans, BotBuyContext ctx)
        {
            var outp = new List<LayoutPlan>();
            if (m.Wave != null || m.Round != m.Gd.BossRound) return outp;
            var rated = new List<(LayoutPlan plan, double rate)>();
            foreach (var plan in plans)
            {
                var rate = PositionFeedRate(m, ps, pieces, plan, ctx);
                if (rate.HasValue) rated.Add((plan, rate.Value));
            }
            rated.Sort((a, b) =>
            {
                double d = b.rate - a.rate;
                return !double.IsNaN(d) && d != 0 ? Math.Sign(d) : 0;
            });
            foreach (var (plan, _) in rated)
            {
                if (outp.Count >= FA_FEED_PLANS) break;
                var fed = PositionFeedPlan(m, ps, pieces, plan, ctx);
                if (fed == null) continue;
                fed.lineup = plan.lineup;
                fed.swaps = plan.swaps;
                outp = DistinctPlans(outp.Concat(new[] { fed }).ToList());
            }
            return outp;
        }

        /// <summary>在狩猎之前拿到的伤害装备等狩猎时再装。</summary>
        public static bool FaHuntDefers(IMatchGameData gd, int round, MatchPlayerState ps)
            => FaHunts(gd, round, ps) && ps.BotFaHunt != round;

        /// <summary>首领场的排练要为伤害装备记下每块棋子的首领伤害。</summary>
        public static bool FaCountsLead(IMatchBotFieldHost m, MatchPlayerState ps)
            => m.Wave == null && FaHunts(m.Gd, m.Round, ps) && m.BossGroupOf(ps) != null;

        /// <summary>首领回合排练的 tick 数：可见倒计时，没有就用 `FA_REHEARSAL_SECONDS`。</summary>
        public static double FaRehearsalTicks(IMatchBotFieldHost m)
        {
            double? real = m.Gd?.BossLevelTime(m.Round);
            double scale = m.Gd != null && m.Gd.CombatTimeScale > 0 ? m.Gd.CombatTimeScale : 2;
            double seconds = ((real.HasValue && real.Value > 0) ? real.Value : 120) * scale;
            double s = seconds > 0 ? seconds : FA_REHEARSAL_SECONDS;
            return Math.Floor(s * 30 + 0.5);
        }

        /// <summary>层数在多少秒的战斗里叠起来：首领排练的长度（可见倒计时）。</summary>
        public static double FaFightSeconds(IMatchBotFieldHost m) => FaRehearsalTicks(m) * Constants.TICK;

        /// <summary>这次备战排练出来的每块棋子首领伤害（没有排练 / 委托 / 没有命中 → null）。</summary>
        static Dictionary<double, double> FaLead(int round, MatchPlayerState ps)
        {
            var l = ps.BotFaLead;
            return l != null && l.round == round && l.lead != null && l.lead.Count > 0 ? l.lead : null;
        }

        /// <summary>[ASSUMED] §37.67 伤害装备的落点：排练首领伤害 × 该装备相对 DPS 增益最高的上场干员。</summary>
        public static Dictionary<string, object> FaItemTarget(IMatchBotItemsHost m, MatchPlayerState ps,
            Dictionary<string, object> rec, BotBuyContext ctx, double? T = null)
        {
            var gd = ps.gd ?? m.Gd;
            var mod = FaItemMods(rec);
            if (mod == null) return null;
            double fight = T ?? FaFightSeconds(m);
            string pref = ctx.focus == "victoriaShip" && Truthy(Get(Get(ps.bonds, "victoriaShip"), "active"))
                ? "victoriaShip"
                : LendsEquipment(gd, ps, ctx.focus) > 0 ? ctx.focus : null;
            var lead = FaLead(m.Round, ps);
            Dictionary<string, object> Pick(Dictionary<double, double> leads, string members)
            {
                Dictionary<string, object> best = null;
                double bestV = 0;
                foreach (var p in ps.board.Values)
                {
                    if (!Equals(Get(p, "kind"), "chess") || !SlotFree(ps, p, rec)) continue;
                    if ((Get(p, "items") as List<object> ?? new List<object>())
                        .Any(it => gd.Item(Get(it, "id") as string) is Dictionary<string, object> ir
                            && Equals(Get(ir, "baseId"), Get(rec, "baseId")))) continue;
                    var c = gd.Chess(Get(p, "id") as string);
                    if (c == null || IsHealer(c) || Equals(Get(c, "attackKind"), "none")) continue;
                    if (members != null && !(Get(c, "bonds") as List<object> ?? new List<object>()).Contains(members)) continue;
                    var r = RangeRec(ps, c);
                    var own = FaSumMods((Get(p, "items") as List<object> ?? new List<object>())
                        .Select(it => FaItemMods(gd.Item(Get(it, "id") as string))).ToList());
                    double baseDps = FaModDps(r, ctx.model, own, fight);
                    double gain = baseDps > 0
                        ? FaModDps(r, ctx.model, FaSumMods(new List<FaMod> { own, mod }), fight) / baseDps - 1 : 0;
                    if (!(gain > 0)) continue;
                    double uid = Num(Get(p, "uid"));
                    double v = leads != null
                        ? (leads.TryGetValue(uid, out var lv) ? lv : 0) * gain
                        : baseDps * gain;
                    if (v > bestV + 1e-9
                        || (best != null && Math.Abs(v - bestV) <= 1e-9 && uid < Num(Get(best, "uid"))))
                    {
                        bestV = v;
                        best = p;
                    }
                }
                return best;
            }
            foreach (var members in pref != null ? new[] { pref, null } : new[] { (string)null })
            {
                var t = (lead != null ? Pick(lead, members) : null) ?? Pick(null, members);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>§37.67 手牌 / 临时区的伤害装备逐件装到它们的 `faItemTarget` 上（每件一次）。</summary>
        public static void FaEquipHeld(IMatchBotItemsHost m, MatchPlayerState ps, BotBuyContext ctx)
        {
            var gd = ps.gd ?? m.Gd;
            var tried = new HashSet<double>();
            for (int guard = 0; guard < 12; guard++)
            {
                var item = ps.ItemCards().FirstOrDefault(p => p != null && !tried.Contains(Num(Get(p, "uid")))
                    && FaItemMods(gd.Item(Get(p, "id") as string)) != null
                    && !AiPlan.PlanContains(Get(Get(AiPlan.PlanOf(m.Round, ps, null), "items") as Dictionary<string, object>, "keep"),
                        Get(p, "id") as string));
                if (item == null) return;
                tried.Add(Num(Get(item, "uid")));
                var t = FaItemTarget(m, ps, gd.Item(Get(item, "id") as string), ctx);
                if (t != null)
                {
                    double iu = Num(Get(item, "uid")), tu = Num(Get(t, "uid"));
                    TryDo(() => ps.Equip(iu, tu));
                }
            }
        }

        /// <summary>§37.67 狩猎留下的板凳：带装备、手牌计数盟约（远见 / 奇迹 / 投资人）的成员、有循环特质。</summary>
        public static bool FaKeeps(IMatchBotBuyHost m, MatchPlayerState ps, Dictionary<string, object> p)
        {
            if ((Get(p, "items") as List<object> ?? new List<object>()).Count > 0) return true;
            var gd = ps.gd ?? m.Gd;
            var c = gd.Chess(Get(p, "id") as string);
            if (c == null) return true;
            if ((Get(c, "bonds") as List<object> ?? new List<object>())
                .Any(b => Equals(Get(gd.Bond(b as string), "countMode"), "BOARD_AND_DECK"))) return true;
            return TraitsOf(m, c).recurring > 0;
        }

        /// <summary>
        /// [ASSUMED] §37.67 最终攻势的备战：把板凳卖掉（留下的见 `FaKeeps`），资金刷新商店找伤害装备，买到的立刻装上；
        /// 手里已有的先装。每备战一次。留本金的策略保留 `fundsReserve`。
        /// </summary>
        public static void FaItemHunt(IMatchBotItemsHost m, MatchPlayerState ps)
        {
            if (ps.BotFaHunt == m.Round) return;
            ps.BotFaHunt = m.Round;
            var gd = ps.gd ?? m.Gd;
            foreach (var p in ps.hand.ToList())
            {
                if (p == null || !Equals(Get(p, "kind"), "chess")) continue;
                if (FaKeeps(m, ps, p) || AiEconomy.PlanProtected(gd, m.Round, ps, p)) continue;
                double uid = Num(Get(p, "uid"));
                TryDo(() => ps.Sell(uid));
            }
            var ctx = BuyContext(m, ps);
            double T = FaFightSeconds(m);
            double reserve = FundsReserve(m, ps);
            FaEquipHeld(m, ps, ctx);
            for (int guard = 0; guard < 40; guard++)
            {
                if (ps.HandSlot("item") < 0) break; // 这一轮买的装备没地方放
                int i = -1;
                var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
                for (int j = 0; j < slots.Count; j++)
                {
                    var s = slots[j] as Dictionary<string, object>;
                    if (s == null || Truthy(Get(s, "sold")) || !Equals(Get(s, "kind"), "item")) continue;
                    if (ps.PriceOf(s) > ps.funds - reserve) continue;
                    if (FaItemTarget(m, ps, gd.Item(Get(s, "id") as string), ctx, T) == null) continue;
                    i = j;
                    break;
                }
                if (i >= 0)
                {
                    int idx = i;
                    if (!TryDo(() => ps.Buy(idx))) break;
                    FaEquipHeld(m, ps, ctx);
                    continue;
                }
                double cost = Or(Get(ps.shop, "freeRefreshes"), 0) > 0 ? 0 : gd.RefreshPrice;
                if (ps.funds < cost + 1 + reserve || !TryDo(() => ps.Refresh())) break;
            }
        }
    }
}
