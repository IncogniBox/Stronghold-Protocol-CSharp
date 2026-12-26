// Stronghold.Sim / Match/MatchAudit.cs
//
// 第 665 批：逐条移植原工程 server/match/audit.js —— 规则审计器（tools/matchrun.mjs --check / 测试里
// `attachAudit(m)` 用的那一份）。它在不改引擎的前提下观察阶段流转与若干备战处理器，记下看到的每条违规。
//
// **取舍**：JS 用实例级猴补丁（`wrap(ps, 'buy', …)`）包住方法；C# 没有猴补丁，改为在引擎里留显式钩子
// （`m.audit?.…`）：`MatchPlayerState` 的回合 / 买卖 / 刷新 / 升级 / 合成 / 结束备战、`MatchSession` 的阶段入口、
// `MatchSettle.Settle` / `MatchBossStart.StartFinalAssault` / `MatchFinish.Finish`。钩子只在 `audit != null`
// 时工作（默认 null，逐字节行为不变）。临时区的到期 prep 直接读引擎已有的 `_tempDue`（player/basics.js 的那份），
// 不再像 JS 那样在审计里另记一份。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`attachAudit` 之后的宿主（阶段流转的静态函数用它找审计器）。</summary>
    public interface IMatchAuditHost
    {
        MatchAudit Audit { get; }
    }

    public sealed partial class MatchSession : IMatchAuditHost
    {
        /// <summary>`attachAudit(m)` 挂上来的审计器（默认 null）。</summary>
        public MatchAudit audit;
        public MatchAudit Audit => audit;
    }

    public sealed partial class MatchPlayerState
    {
        /// <summary>这位棋手所在对局的审计器（没有挂时 null）。</summary>
        public MatchAudit Audit => (m as MatchSession)?.audit;
    }

    /// <summary>`audit.js` 的审计器：观察一局，收集规则违规。</summary>
    public sealed class MatchAudit
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static double Num(object v) => MatchBoard.JsNumber(v);
        static bool Truthy(object v) => Json.Truthy(v);

        public readonly MatchSession m;
        readonly bool invariants;
        readonly int limit;
        public readonly List<string> violations = new List<string>();
        public int checks;
        /// <summary>商店抽签的层级直方图：商店等级 → 层级 → 次数。</summary>
        public readonly Dictionary<string, object> odds = new Dictionary<string, object>(StringComparer.Ordinal);
        public int phases;

        // `onIncome` 的派发记录（round start 的检查读它）
        readonly Dictionary<MatchPlayerState, IncomeRec> incomeEv =
            new Dictionary<MatchPlayerState, IncomeRec>();
        sealed class IncomeRec
        {
            public double income, pending;
            public Dictionary<string, object> ev;
        }

        // 联防触发：`_afterCombat` 记下预期，`settle` 核对
        bool expectUniteArmed;
        int expectUniteRound;
        bool expectUniteValue;

        public MatchAudit(MatchSession m, bool invariants = true, int limit = 200)
        {
            this.m = m;
            this.invariants = invariants;
            this.limit = limit;
        }

        /// <summary>`attachAudit(m, opts)`：挂到这一局上（返回审计器）。</summary>
        public static MatchAudit Attach(MatchSession m, bool invariants = true, int limit = 200)
        {
            var audit = new MatchAudit(m, invariants, limit);
            m.audit = audit;
            return audit;
        }

        string Where() => m.phase + " R" + m.round.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public void Fail(string msg)
        {
            if (violations.Count < limit) violations.Add("[" + Where() + "] " + msg);
        }

        public void Check(string label, Action fn)
        {
            checks++;
            try { fn(); }
            catch (Exception e) { Fail("audit " + label + " threw: " + e.Message); }
        }

        public void RunInvariants()
        {
            if (!invariants) return;
            phases++;
            foreach (var v in MatchInvariants.CollectViolations(m, 10)) Fail("invariant: " + v);
        }

        IMatchGameData Gd => m.boot.gd;

        bool Carries(MatchPlayerState ps) => MatchBandCommands.KeepsFunds(ps);

        void ExpectDeadline(double seconds, string label, bool silentSolo = false)
            => Check("deadline " + label, () =>
            {
                double want = seconds > 0 && !(silentSolo && m.SoloUntimed)
                    ? Math.Max(0, Math.Floor(seconds * 1000 * m.timerScale + 0.5)) : 0;
                double got = m.deadline != 0 ? m.deadline - m.sched.Now() : 0;
                if (Math.Abs(got - want) > 1)
                    Fail(label + ": deadline in " + Text(got) + " ms, expected " + Text(want) + " ms");
            });

        static string Text(double v)
            => v.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>JS 模板字符串里的对象（null ⇒ "null"）。</summary>
        static string JsText(object v) => v == null ? "null" : v.ToString();

        /// <summary>临时区里到期（`tempDue &lt; prepsEnded`）的件不允许活过这个点。</summary>
        void Overdue(MatchPlayerState ps, string label)
        {
            foreach (var p in ps.TempPieces())
            {
                if (p == null) continue;
                // `dueOf(ps).get(p.uid)`：装备行的件不在到期表里（永不过期）
                if (!ps._tempDue.TryGetValue((int)KitShared.Num(Get(p, "uid"), -1), out var due)) continue;
                if (due < ps.prepsEnded)
                    Fail(ps.playerId + ": temp piece " + Get(p, "id") + " (due at prep " + due + ") survived "
                        + label + " (" + ps.prepsEnded + " preps ended)");
            }
        }

        // ---- 备战处理器 / 回合开始 ------------------------------------------------------------------------------------
        public sealed class RoundStartCap
        {
            public double funds, pending, upgradePrice;
            public List<Dictionary<string, object>> kept;
            public List<object> offers;
            public double layoutChess;
        }

        public RoundStartCap CapturePlayerRoundStart(MatchPlayerState ps)
        {
            var cap = new RoundStartCap
            {
                funds = ps.funds, pending = ps.pendingFunds,
                upgradePrice = Num(Get(ps.shop, "upgradePrice")),
                kept = new List<Dictionary<string, object>>(),
                offers = new List<object>(ps.offers),
                layoutChess = LayoutChess(ps),
            };
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] is Dictionary<string, object> s)
                    cap.kept.Add(KitShared.M(
                        "i", (double)i, "kind", Get(s, "kind"), "id", Get(s, "id"),
                        "frozen", Truthy(Get(s, "frozen")), "sold", Truthy(Get(s, "sold"))));
            incomeEv.Remove(ps);
            return cap;
        }

        double LayoutChess(MatchPlayerState ps)
        {
            if (Get(ps.shop, "layout") is Dictionary<string, object> lay) return Num(Get(lay, "chess"));
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            return slots.Count;
        }

        public void OnIncome(MatchPlayerState ps, Dictionary<string, object> ev)
        {
            incomeEv[ps] = new IncomeRec
            {
                income = Num(Get(ev, "income")), pending = Num(Get(ev, "pending")), ev = ev,
            };
        }

        public void CheckPlayerRoundStart(MatchPlayerState ps, int r, RoundStartCap cap)
        {
            Check("round start", () =>
            {
                string id = ps.playerId;
                double want = Gd.Income(r);
                bool hasIncomeCfg = m.boot.gd.economy.ContainsKey("income");
                if (Math.Abs(want - Math.Min(3 + r, 12)) > 1e-9 && !hasIncomeCfg)
                    Fail("income(" + r + ") " + Text(want));
                if (!incomeEv.TryGetValue(ps, out var inc)) Fail(id + ": no onIncome dispatch");
                else
                {
                    if (Math.Abs(inc.income - want) > 1e-9 || Math.Abs(inc.pending - cap.pending) > 1e-9)
                        Fail(id + ": onIncome started with " + Text(inc.income) + "+" + Text(inc.pending)
                            + ", expected " + Text(want) + "+" + Text(cap.pending));
                    double Nn(object v)
                    {
                        double n = Num(v);
                        return !double.IsNaN(n) && !double.IsInfinity(n) && n > 0 ? Math.Truncate(n) : 0;
                    }
                    double credited = Nn(Get(inc.ev, "income")) + Nn(Get(inc.ev, "pending"));
                    if (Math.Abs((ps.funds - cap.funds) - credited) > 1e-9)
                        Fail(id + ": funds " + Text(cap.funds) + " → " + Text(ps.funds)
                            + ", credited " + Text(credited));
                }
                double upWant = r > 1 ? Math.Max(0, cap.upgradePrice - 1) : cap.upgradePrice;
                if (Math.Abs(Num(Get(ps.shop, "upgradePrice")) - upWant) > 1e-9)
                    Fail(id + ": upgrade price " + Text(cap.upgradePrice) + " → "
                        + Text(Num(Get(ps.shop, "upgradePrice"))) + ", expected " + Text(upWant));
                if (ps.pendingFunds != 0) Fail(id + ": pending funds not cleared");
                // 临时区不在这里清：上个 prep 期限后溢出的件在这个 prep 里显示
                Overdue(ps, "the round start");
                if (cap.offers.Any(o => !ps.offers.Contains(o)))
                    Fail(id + ": a queued reward offer was dropped at the round start");
                if (Truthy(Get(ps.shop, "frozen"))) Fail(id + ": freeze toggle still on after the round start");
                var ss = Gd.ShopSlots((int)Num(Get(ps.shop, "level")));
                double chess = Num(Get(ss, "chess")), item = Num(Get(ss, "item"));
                var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
                if (slots.Count != (int)(chess + item))
                    Fail(id + ": " + slots.Count + " shop slots at level " + Get(ps.shop, "level")
                        + ", expected " + Text(chess) + "+" + Text(item));
                foreach (var k in cap.kept)
                {
                    if (!Truthy(Get(k, "frozen")) || Truthy(Get(k, "sold")))
                    {
                        Fail(id + ": slot " + Get(k, "i") + " (" + Get(k, "id") + ") survived combat unfrozen/sold");
                        continue;
                    }
                    // 干员位保持下标；装备位跟在干员位后面（干员位数可能变多）
                    double i = Num(Get(k, "i"));
                    int at = i < cap.layoutChess ? (int)i : (int)(chess + (i - cap.layoutChess));
                    var s = at >= 0 && at < slots.Count ? slots[at] as Dictionary<string, object> : null;
                    if (s == null || !Equals(Get(s, "id"), Get(k, "id")) || !Equals(Get(s, "kind"), Get(k, "kind")))
                        Fail(id + ": frozen slot " + Get(k, "i") + " (" + Get(k, "id")
                            + ") not kept in place (slot " + at + " now " + (s == null ? "empty" : Get(s, "id")) + ")");
                }
                foreach (var raw in slots)
                    if (raw is Dictionary<string, object> s && Truthy(Get(s, "frozen")))
                        Fail(id + ": slot " + Get(s, "id") + " still frozen after the round start");
            });
        }

        public sealed class BuyCap
        {
            public Dictionary<string, object> slot;
            public double price, funds;
            public bool fx;
        }

        public BuyCap CaptureBuy(MatchPlayerState ps, int slotIdx)
        {
            var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
            var slot = slotIdx >= 0 && slotIdx < slots.Count ? slots[slotIdx] as Dictionary<string, object> : null;
            return new BuyCap
            {
                slot = slot,
                price = slot != null && !Truthy(Get(slot, "sold")) ? ps.PriceOf(slot) : double.NaN,
                funds = ps.funds,
                fx = HasSpendEffects(ps),
            };
        }

        public void CheckBuy(MatchPlayerState ps, BuyCap cap, Dictionary<string, object> res)
        {
            if (!Truthy(Get(res, "ok"))) return;
            Check("buy", () =>
            {
                if (cap.slot == null || !Truthy(Get(cap.slot, "sold")))
                    Fail(ps.playerId + ": bought slot is not marked sold");
                if (Math.Abs(ps.funds - (cap.funds - cap.price)) > 1e-9 && !cap.fx && !HasSpendEffects(ps))
                    Fail(ps.playerId + ": buy paid " + Text(cap.funds - ps.funds) + ", price " + Text(cap.price));
            });
        }

        public sealed class SellCap
        {
            public Dictionary<string, object> loc;
            public double gain, funds;
            public bool fx;
            public double uid;
        }

        public SellCap CaptureSell(MatchPlayerState ps, double uid)
        {
            var loc = ps.Find(uid);
            var piece = loc != null ? Get(loc, "piece") as Dictionary<string, object> : null;
            return new SellCap
            {
                loc = loc,
                gain = piece != null && Equals(Get(piece, "kind"), "chess")
                    ? Gd.SellPrice(Get(piece, "id") as string) : double.NaN,
                funds = ps.funds,
                fx = HasSpendEffects(ps),
                uid = uid,
            };
        }

        public void CheckSell(MatchPlayerState ps, SellCap cap, Dictionary<string, object> res)
        {
            if (!Truthy(Get(res, "ok"))) return;
            Check("sell", () =>
            {
                if (Math.Abs((ps.funds - cap.funds) - cap.gain) > 1e-9 && !cap.fx && !HasSpendEffects(ps))
                    Fail(ps.playerId + ": sell paid " + Text(ps.funds - cap.funds) + ", expected " + Text(cap.gain));
                if (ps.Find(cap.uid) != null) Fail(ps.playerId + ": sold piece " + Text(cap.uid) + " still owned");
            });
        }

        public sealed class RefreshCap
        {
            public bool free, fx;
            public double funds, freeRefreshes;
        }

        public RefreshCap CaptureRefresh(MatchPlayerState ps) => new RefreshCap
        {
            free = Num(Get(ps.shop, "freeRefreshes")) > 0,
            funds = ps.funds,
            freeRefreshes = Num(Get(ps.shop, "freeRefreshes")),
            fx = HasSpendEffects(ps),
        };

        public void CheckRefresh(MatchPlayerState ps, RefreshCap cap, Dictionary<string, object> res)
        {
            if (!Truthy(Get(res, "ok")) || cap.fx || HasSpendEffects(ps)) return;
            Check("refresh", () =>
            {
                double paid = cap.funds - ps.funds;
                bool bad = cap.free
                    ? paid != 0 || Num(Get(ps.shop, "freeRefreshes")) != cap.freeRefreshes - 1
                    : Math.Abs(paid - Gd.RefreshPrice) > 1e-9;
                if (bad) Fail(ps.playerId + ": refresh (free " + cap.free.ToString().ToLowerInvariant()
                    + ") paid " + Text(paid));
            });
        }

        public sealed class LevelUpCap
        {
            public double level, price, funds, layoutChess;
            public bool fx;
            public List<object> slots;
        }

        public LevelUpCap CaptureLevelUp(MatchPlayerState ps)
        {
            var slots = new List<object>(Get(ps.shop, "slots") as List<object> ?? new List<object>());
            return new LevelUpCap
            {
                level = Num(Get(ps.shop, "level")),
                price = Num(Get(ps.shop, "upgradePrice")),
                funds = ps.funds,
                fx = HasSpendEffects(ps),
                slots = slots,
                layoutChess = LayoutChess(ps),
            };
        }

        public void CheckLevelUp(MatchPlayerState ps, LevelUpCap cap, Dictionary<string, object> res)
        {
            if (!Truthy(Get(res, "ok"))) return;
            Check("levelUp", () =>
            {
                double level = Num(Get(ps.shop, "level"));
                if (level != cap.level + 1) Fail(ps.playerId + ": level " + Text(cap.level) + " → " + Text(level));
                if (Math.Abs((cap.funds - ps.funds) - cap.price) > 1e-9 && !cap.fx && !HasSpendEffects(ps))
                    Fail(ps.playerId + ": level-up paid " + Text(cap.funds - ps.funds) + ", price " + Text(cap.price));
                double next = Gd.UpgradeBase((int)level) ?? 0;
                if (Math.Abs(Num(Get(ps.shop, "upgradePrice")) - next) > 1e-9)
                    Fail(ps.playerId + ": upgrade price after level-up " + Text(Num(Get(ps.shop, "upgradePrice")))
                        + ", expected " + Text(next));
                var ss = Gd.ShopSlots((int)level);
                double chess = Num(Get(ss, "chess")), item = Num(Get(ss, "item"));
                double want = Math.Max(chess, cap.layoutChess) + Math.Max(item, 0);
                var slots = Get(ps.shop, "slots") as List<object> ?? new List<object>();
                if (slots.Count != (int)want)
                    Fail(ps.playerId + ": " + slots.Count + " shop slots after the level-up to " + Text(level)
                        + ", expected " + Text(want));
                double layoutChess = LayoutChess(ps);
                for (int i = 0; i < cap.slots.Count; i++)
                {
                    int at = i < cap.layoutChess ? i : (int)(layoutChess + (i - cap.layoutChess));
                    if (at < 0 || at >= slots.Count || !ReferenceEquals(slots[at], cap.slots[i]))
                        Fail(ps.playerId + ": shop slot " + i + " changed by the level-up");
                }
            });
        }

        public sealed class MergeCap
        {
            public Dictionary<string, string> tiles;
            public int deployed;
        }

        /// <summary>`_mergeChess` 之前的棋盘副本（格键 → 朝向）与部署数。</summary>
        public MergeCap CaptureMerge(MatchPlayerState ps, string baseId)
        {
            var tiles = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var e in MatchBoard.BoardOrder(ps.board.Entries))
            {
                var p = e.piece;
                if (!Equals(Get(p, "kind"), "chess")) continue;
                string id = Get(p, "id") as string;
                if (Gd.IsGolden(id) || Gd.BaseIdOf(id) != baseId) continue;
                tiles[MatchBoard.TileKey(e.r, e.c)] = MatchBoard.PieceDir(p);
            }
            return new MergeCap { tiles = tiles, deployed = ps.DeployCount };
        }

        public void CheckMerge(MatchPlayerState ps, string baseId, MergeCap cap,
            Dictionary<string, object> elite)
        {
            if (elite == null) return;
            Check("merge", () =>
            {
                string id = ps.playerId;
                var loc = ps.Find(KitShared.Num(Get(elite, "uid"), -1));
                if (loc == null)
                {
                    Fail(id + ": the elite of " + baseId + " is not owned after its merge");
                    return;
                }
                if (ps.DeployCount > cap.deployed)
                    Fail(id + ": a merge of " + baseId + " grew the deploy count " + cap.deployed + " → " + ps.DeployCount);
                // 部署图的纯读（不刷新缓存）
                string dfield = m.DeployFieldOf(ps);
                var dmap = m.DeployMapFor(ps, dfield);
                string pos = MatchBoard.PlaceClass(ps, Gd.Chess(Get(elite, "id") as string));
                var tiles = cap.tiles.Select(kv => KitShared.M("key", kv.Key, "dir", kv.Value)).ToList();
                var want = MatchBoard.MergeTile(tiles,
                    (r, c) => MatchBoard.CanPlace(dmap, pos, r, c));
                if (want != null)
                {
                    string key = Get(want, "key") as string;
                    bool onBoard = Equals(Get(loc, "area"), "board");
                    string locKey = Get(loc, "key") as string;
                    if (!onBoard || locKey != key)
                        Fail(id + ": the elite of " + baseId + " went to " + Get(loc, "area") + " "
                            + (locKey ?? "") + ", expected the deployed copy's tile " + key);
                    else if (MatchBoard.PieceDir(elite) != cap.tiles[key])
                        Fail(id + ": the elite of " + baseId + " faces " + MatchBoard.PieceDir(elite)
                            + ", its copy faced " + cap.tiles[key]);
                }
                else if (Equals(Get(loc, "area"), "board"))
                {
                    // 没有合法的被消耗格时，精锐必须进手牌 / 可扩展的临时区
                    Fail(id + ": the elite of " + baseId + " took tile " + Get(loc, "key")
                        + " although no consumed copy stood on a legal tile");
                }
            });
        }

        public void CheckEndPrep(MatchPlayerState ps, Dictionary<string, object> res)
        {
            Check("prep end", () =>
            {
                // 备战期结束时没保留余钱（带 carry 的盟约除外）；之后（SETTLE 效果）的收益照留
                if (ps.funds != 0 && !Carries(ps))
                    Fail(ps.playerId + ": kept " + Text(ps.funds) + " funds past the prep end without a carry band");
                Overdue(ps, "its prep end");
            });
        }

        /// <summary>`_rollChessSlot`：记层级直方图并核对池 / 自选 / 基价。</summary>
        public void OnRollChessSlot(MatchPlayerState ps, Dictionary<string, object> slot)
        {
            if (slot == null) return;
            string id = Get(slot, "id") as string;
            double tier = Gd.TierOf(id);
            string lvlKey = Text(Num(Get(ps.shop, "level")));
            if (!(odds.TryGetValue(lvlKey, out var rowObj) && rowObj is Dictionary<string, object> row))
            {
                row = new Dictionary<string, object>(StringComparer.Ordinal);
                odds[lvlKey] = row;
            }
            string tierKey = Text(tier);
            row[tierKey] = Num(row.TryGetValue(tierKey, out var c) ? c : 0) + 1;
            Check("shop roll", () =>
            {
                double level = Num(Get(ps.shop, "level"));
                string baseId = Gd.BaseIdOf(id);
                if (tier > level) Fail(ps.playerId + ": rolled tier " + Text(tier) + " at shop level " + Text(level));
                var diy = ps.diyStock != null && ps.diyStock.Has(baseId) ? ps.diyStock.entries.Get(baseId) : null;
                if ((m.pool == null || !m.pool.Has(baseId)) && diy == null)
                    Fail(ps.playerId + ": rolled " + id + " outside the match pool (banned/hidden)");
                if (diy != null && level < diy.shopLevel)
                    Fail(ps.playerId + ": rolled 自选 " + id + " at shop level " + Text(level) + " < " + diy.shopLevel);
                if (Math.Abs(Num(Get(slot, "basePrice")) - Gd.ChessPrice(id)) > 1e-9)
                    Fail(ps.playerId + ": " + id + " basePrice " + Text(Num(Get(slot, "basePrice")))
                        + " != " + Text(Gd.ChessPrice(id)));
            });
        }

        /// <summary>`setReady`：Ready 时临时区必须为空。</summary>
        public void CheckReady(MatchPlayerState ps, bool on, Dictionary<string, object> res)
        {
            if (!Truthy(Get(res, "ok")) || !on) return;
            Check("ready", () =>
            {
                if (!ps.TempEmpty) Fail(ps.playerId + ": ready with a non-empty temp");
            });
        }

        // ---- 阶段 ----------------------------------------------------------------------------------------------------
        public void CheckEnterInfoCheck()
        {
            RunInvariants();
            if (m.phase == Phase.INFO_CHECK && m.SoloUntimed)
                Check("briefing", () => { if (m.deadline != 0) Fail("untimed briefing is timed"); });
            else if (m.phase == Phase.INFO_CHECK && m.deadline != 0)
                ExpectDeadline(Gd.Timer("infoCheck"), "INFO_CHECK");
        }

        public void CheckEnterBandDraft()
        {
            RunInvariants();
            Check("band draft", () =>
            {
                if (m.phase != Phase.BAND_DRAFT) return;
                var d = m.draft;
                var ids = m.order.Select(p => p.playerId).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var order = d.order.OrderBy(x => x, StringComparer.Ordinal).ToList();
                if (!order.SequenceEqual(ids))
                    Fail("draft order [" + string.Join(",", d.order) + "] != seats [" + string.Join(",", ids) + "]");
                if (m.SoloUntimed)
                {
                    if (m.deadline != 0 || d.turnDeadline != 0) Fail("untimed band draft is timed");
                }
                else
                {
                    if (m.deadline != d.turnDeadline)
                        Fail("BAND_DRAFT: deadline " + Text(m.deadline) + " is not the turn's " + Text(d.turnDeadline));
                    ExpectDeadline(MatchCommon.BAND_TURN_SECONDS, "BAND_DRAFT turn");
                }
            });
        }

        public void CheckEnterCustomCheck()
        {
            RunInvariants();
            // 全员已确认（机器人）：maybeEnd 在阶段仍是 CUSTOM_CHECK 时清了时限
            if (m.phase == Phase.CUSTOM_CHECK && m.SoloUntimed)
                Check("diy bring", () => { if (m.deadline != 0) Fail("untimed 选择自编 is timed"); });
            else if (m.phase == Phase.CUSTOM_CHECK && m.deadline != 0)
                ExpectDeadline(Gd.CustomCheckSeconds(), "CUSTOM_CHECK");
        }

        public void CheckEnterBattleCheck()
        {
            RunInvariants();
            Check("bands", () =>
            {
                foreach (var ps in m.order)
                {
                    if (ps.bandId == null || !Gd.BandAllowed(ps.bandId))
                        Fail(ps.playerId + ": band " + JsText(ps.bandId) + " not allowed");
                    // 挑策略前就离席的座位保留离席时的 0 LP
                    if (!ps.alive) { if (ps.lp != 0) Fail(ps.playerId + ": LP " + Text(ps.lp) + " of a departed seat"); continue; }
                    if (ps.lp != Gd.StartLp(ps.bandId))
                        Fail(ps.playerId + ": LP " + Text(ps.lp) + " != totalHp " + Text(Gd.StartLp(ps.bandId))
                            + " of " + JsText(ps.bandId));
                }
                ExpectDeadline(Gd.Timer("battleCheck"), "BATTLE_CHECK", silentSolo: true);
            });
        }

        public void CheckStartRoundPhase(int rr)
        {
            RunInvariants();
            Check("round start phase", () =>
            {
                if (m.phase != Phase.ROUND_START) return;
                ExpectDeadline(2, "ROUND_START", silentSolo: true);
                bool isBoss = rr == Gd.BossRound || (Gd.HiddenRound.HasValue && rr == Gd.HiddenRound.Value);
                if (isBoss ? m.bossWaves == null : m.wave == null) Fail("round without its wave");
            });
        }

        public void CheckStartSpTurn()
        {
            Check("sp turn", () =>
            {
                if (m.phase != Phase.SP_DRAFT || m.sp == null) return;
                var s = m.sp;
                if (s.idx >= s.order.Count) return;
                if (m.SoloUntimed) { if (m.deadline != 0) Fail("untimed 机变 is timed"); }
                else ExpectDeadline(s.idx == 0 ? Gd.Timer("spFirst") : Gd.Timer("spTurn"), "SP_DRAFT turn " + s.idx);
            });
        }

        public void CheckBeforeFinishSpDraft()
        {
            var s = m.sp;
            if (m.phase != Phase.SP_DRAFT || s == null) return;
            Check("sp draft", () =>
            {
                var alive = m.AlivePlayerList().Select(p => p.playerId).ToList();
                // 重构模拟最多 20 人：6 人以上一人一张
                int want = m.isSolo ? 3 : Math.Max(6, alive.Count);
                if (s.cards.Count > want) Fail(s.cards.Count + " 机变 cards (max " + want + ")");
                if (s.order.Count != alive.Count) Fail("机变 order " + s.order.Count + " for " + alive.Count + " alive");
                foreach (var pid in alive)
                {
                    if (!s.picks.TryGetValue(pid, out var idx)) Fail(pid + " ends 机变 without a card");
                    else if (!s.taken.TryGetValue(idx, out var holder) || holder != pid)
                        Fail(pid + " picked card " + idx + " held by " + (s.taken.TryGetValue(idx, out var h) ? h : null));
                }
                var holders = s.taken.Values.ToList();
                if (holders.Distinct().Count() != holders.Count) Fail("a player took two 机变 cards");
            });
        }

        public void CheckEnterPrep()
        {
            RunInvariants();
            Check("prep", () =>
            {
                if (m.phase != Phase.PREP) return;
                // 0.4 prep.js：`soloUntimed ? null : gd.prepTime(round)`（不再有兜底 infoCheck 规则）
                double? want = m.SoloUntimed ? (double?)null : Gd.PrepTime(m.round);
                if (m.prepEndQueued) return;
                if (!want.HasValue) { if (m.deadline != 0) Fail("untimed prep is timed"); return; }
                ExpectDeadline(want.Value, "PREP");
            });
        }

        public void CheckStartCombat()
        {
            RunInvariants();
            Check("combat start", () =>
            {
                foreach (var ps in m.AlivePlayerList())
                {
                    string id = ps.playerId;
                    Overdue(ps, "into combat");
                    if (!ps.ready) Fail(id + ": not ready at combat start");
                    if (ps.funds != 0 && !Carries(ps)) Fail(id + ": kept " + Text(ps.funds) + " funds into combat");
                    foreach (var raw in Get(ps.shop, "slots") as List<object> ?? new List<object>())
                        if (raw is Dictionary<string, object> s
                            && (!Truthy(Get(s, "frozen")) || Truthy(Get(s, "sold"))))
                            Fail(id + ": unfrozen/sold slot " + Get(s, "id") + " survived into combat");
                }
            });
        }

        public void CheckBeforeAfterCombat()
        {
            if (m.phase != Phase.COMBAT) return;
            Check("unite trigger", () =>
            {
                double Counted(string pid)
                    => (Get(m.lastResults.TryGetValue(pid, out var r) ? r : null, "leaked") as List<object>
                        ?? new List<object>()).Count(l => l != null && !Equals(Get(l, "counted"), false));
                var alive = m.AlivePlayerList();
                bool leak = alive.Any(p => Counted(p.playerId) > 0);
                bool perfect = alive.Any(p => Counted(p.playerId) == 0);
                expectUniteArmed = true;
                expectUniteRound = m.round;
                expectUniteValue = !m.isSolo && leak && perfect;
            });
        }

        static double CountedOf(Dictionary<string, Dictionary<string, object>> res, string pid)
            => (Get(res.TryGetValue(pid, out var r) ? r : null, "leaked") as List<object>
                ?? new List<object>()).Count(l => l != null && !Equals(Get(l, "counted"), false));

        public void CheckBeforeStartUnite(object plan)
        {
            Check("unite plan", () =>
            {
                var res = m.lastResults;
                double Counted(string pid) => CountedOf(res, pid);
                var single = plan as MatchUnite.UnitePlan;
                var alive = m.AlivePlayerList();
                var leakers = alive.Where(p => Counted(p.playerId) > 0).Select(p => p.playerId)
                    .OrderBy(x => x, StringComparer.Ordinal).ToList();
                var perfectSingle = alive.Where(p => Counted(p.playerId) == 0).ToList();
                var helpersSingle = MatchUnite.HelperOrder(Gd, perfectSingle, res).Select(p => p.playerId).ToList();
                double maxH = MaxHelpers();
                if (helpersSingle.Count > maxH)
                    Fail(helpersSingle.Count + " 联防 helpers (max " + Text(maxH) + ")");
                if (single == null) return;
                if (single.helpers.Any(p => !p.alive || p.left))
                    Fail("联防 helper eliminated / departed: ["
                        + string.Join(",", single.helpers.Where(p => !p.alive || p.left).Select(p => p.playerId)) + "]");
                if (m.isSolo) Fail("联防 in solo");
                var singleLeakers = single.leakers.Select(p => p.playerId)
                    .OrderBy(x => x, StringComparer.Ordinal).ToList();
                if (!singleLeakers.SequenceEqual(leakers))
                    Fail("联防 leakers [" + string.Join(",", single.leakers.Select(p => p.playerId))
                        + "] != [" + string.Join(",", leakers) + "]");
                var singleHelpers = single.helpers.Select(p => p.playerId).ToList();
                if (!singleHelpers.SequenceEqual(helpersSingle))
                    Fail("联防 helpers [" + string.Join(",", singleHelpers)
                        + "] != [" + string.Join(",", helpersSingle) + "]");
            });
        }

        double MaxHelpers()
        {
            var unite = Gd.Unite;
            double v = Num(Get(unite, "maxHelpers"));
            return double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;
        }

        public void CheckBeforeSettle(MatchUnite.UnitePlan plan, out Dictionary<MatchPlayerState, double> lp0)
        {
            if (expectUniteArmed && expectUniteRound == m.round && expectUniteValue != (plan != null))
                Fail("联防 " + (plan != null ? "ran" : "skipped") + " but " + (expectUniteValue
                    ? "≥ 1 leaker and ≥ 1 perfect player" : "not both a leaker and a perfect player"));
            expectUniteArmed = false;
            lp0 = new Dictionary<MatchPlayerState, double>();
            foreach (var ps in m.AlivePlayerList()) lp0[ps] = ps.lp;
        }

        public void CheckAfterSettle(MatchUnite.UnitePlan plan, Dictionary<string, object> uniteResult,
            Dictionary<MatchPlayerState, double> lp0)
        {
            Check("settle", () =>
            {
                double cap = Gd.LpCapPerRound;
                bool uniteRan = plan != null && uniteResult != null && !Truthy(Get(uniteResult, "synthetic"));
                foreach (var kv in lp0)
                {
                    var ps = kv.Key;
                    double lpBefore = kv.Value;
                    var r = m.lastResults.TryGetValue(ps.playerId, out var rr) ? rr : null;
                    double counted = (Get(r, "leaked") as List<object> ?? new List<object>())
                        .Count(l => l != null && Truthy(Get(l, "counted")) != false);
                    // 联防后漏怪者按每一只存活敌人的来源赔付（场里自己刷出来的不算），只有上限约束它
                    double max = uniteRan && plan.leakers.Contains(ps) ? cap : Math.Min(cap, counted);
                    if (ps.alive)
                    {
                        double loss = lpBefore - ps.lp;
                        if (loss < 0) Fail(ps.playerId + ": LP rose in settle " + Text(lpBefore) + " → " + Text(ps.lp));
                        if (loss > max) Fail(ps.playerId + ": lost " + Text(loss) + " LP with " + Text(counted)
                            + " counted leaks (cap " + Text(cap) + ")");
                        if (!uniteRan && loss != max) Fail(ps.playerId + ": lost " + Text(loss)
                            + " LP, expected min(" + Text(cap) + ", " + Text(counted) + ")");
                        if (ps.lp <= 0) Fail(ps.playerId + ": alive with LP " + Text(ps.lp));
                    }
                    else
                    {
                        if (lpBefore > max) Fail(ps.playerId + ": eliminated from " + Text(lpBefore)
                            + " LP with only " + Text(counted) + " counted leaks");
                        if (ps.eliminatedRound != m.round)
                            Fail(ps.playerId + ": eliminated round " + ps.eliminatedRound + " != " + m.round);
                        if (ps.lp != 0) Fail(ps.playerId + ": eliminated with LP " + Text(ps.lp));
                    }
                }
                ExpectDeadline(3, "SETTLE", silentSolo: true);
            });
            RunInvariants();
        }

        public void CheckStartFinalAssault(bool hidden, List<MatchPlayerState> alive,
            List<List<string>> before, double lpSum, double? teamLp0)
        {
            RunInvariants();
            Check("final assault", () =>
            {
                if (alive.Count == 0) return;
                var pairs = m.bossPairs ?? new List<List<string>>();
                var memberIds = pairs.SelectMany(g => g).ToList();
                bool coverBad = pairs.Count != (int)Math.Ceiling(alive.Count / 2.0)
                    || pairs.Any(g => g.Count < 1 || g.Count > 2)
                    || memberIds.Distinct().Count() != memberIds.Count
                    || !memberIds.OrderBy(x => x, StringComparer.Ordinal)
                        .SequenceEqual(alive.Select(p => p.playerId).OrderBy(x => x, StringComparer.Ordinal));
                if (coverBad) Fail("boss pairing does not cover every alive player once");
                if (before != null
                    && before.SelectMany(g => g).All(id => alive.Any(p => p.playerId == id))
                    && before.SelectMany(g => g).Count() == alive.Count
                    && !before.Select(g => string.Join(",", g)).SequenceEqual(pairs.Select(g => string.Join(",", g))))
                    Fail("boss pairing changed after preparation");
                var groups = pairs.Select(g => string.Join(",", g)).ToList();
                var fields = m.fields.Select(f =>
                    string.Join(",", (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>())).ToList();
                if (!groups.SequenceEqual(fields))
                    Fail("boss fields " + string.Join(" | ", fields) + " != saved pairs " + string.Join(" | ", groups));
                for (int i = 0; i < m.fields.Count; i++)
                    if (!Equals(Get(m.fields[i], "fieldId"), "b" + (i + 1))) Fail("boss field id " + Get(m.fields[i], "fieldId"));
                if (!hidden && (m.teamLp ?? 0) != lpSum)
                    Fail("team LP " + Text(m.teamLp ?? 0) + " != Σ alive LP " + Text(lpSum));
                if (hidden && m.teamLp != teamLp0)
                    Fail("hidden core changed team LP " + Text(teamLp0 ?? 0) + " → " + Text(m.teamLp ?? 0));
                double want = MatchFinalAssault.BossPoolHp(Gd, hidden ? m.hiddenBossId : m.bossId, alive.Count);
                if (m.bossPool == null || m.bossPool.MaxHp != want)
                    Fail("boss pool " + (m.bossPool == null ? "null" : Text(m.bossPool.MaxHp)) + " != " + Text(want));
                if (hidden && !MatchFinalAssault.HiddenEligible(Gd, m.hiddenLayerSum, m.teamLp ?? 0))
                    Fail("hidden core entered while not eligible");
                if (hidden && Gd.DifficultyName == "FUNNY") Fail("hidden core on FUNNY");
            });
        }

        public void CheckFinish()
        {
            Check("result", () =>
            {
                var r = m.lastResultMsg;
                if (r == null) { Fail("no m.result"); return; }
                var players = Get(r, "players") as List<object> ?? new List<object>();
                var titles = players.OfType<Dictionary<string, object>>()
                    .Select(p => Get(Get(p, "title"), "id")).Where(x => x != null).ToList();
                if (titles.Distinct().Count() != titles.Count)
                    Fail("a title was given twice: [" + string.Join(",", titles) + "]");
                var cfg = Get(Gd.Config, "titles") as List<object> ?? new List<object>();
                foreach (var raw in players)
                {
                    if (!(raw is Dictionary<string, object> p)) continue;
                    var title = Get(p, "title") as Dictionary<string, object>;
                    var cfgTitle = title == null ? null : cfg.OfType<Dictionary<string, object>>()
                        .FirstOrDefault(x => Equals(Get(x, "id"), Get(title, "id")));
                    if (cfgTitle != null && Truthy(Get(cfgTitle, "onlyOnWin")) && !Truthy(Get(r, "victory")))
                        Fail(Get(p, "playerId") + ": win-only title " + Get(title, "id") + " on a defeat");
                    var ps = m.players.TryGetValue(Get(p, "playerId") as string, out var p0) ? p0 : null;
                    double want = ps != null && !ps.alive && ps.eliminatedRound.HasValue
                        ? Math.Max(0, ps.eliminatedRound.Value - 1)
                        : Truthy(Get(r, "victory"))
                            ? Gd.BossRound + (Truthy(Get(r, "hiddenCleared")) ? 1 : 0)
                            : Math.Max(0, Math.Min(m.round, Gd.BossRound) - 1);
                    if (Num(Get(p, "roundsPassed")) != want)
                        Fail(Get(p, "playerId") + ": roundsPassed " + Text(Num(Get(p, "roundsPassed")))
                            + ", expected " + Text(want));
                }
                if (Truthy(Get(r, "hiddenReached")) && !m.hiddenReached) Fail("hiddenReached mismatch");
                if (Get(r, "teamLp") != null && m.AlivePlayerList().Any(p => p.lpAtFinal.HasValue))
                {
                    double sum = players.OfType<Dictionary<string, object>>()
                        .Where(p => Truthy(Get(p, "alive"))).Sum(p => Num(Get(p, "lp")));
                    if (sum != Num(Get(r, "teamLp")))
                        Fail("Σ alive result LP " + Text(sum) + " != team LP " + Text(Num(Get(r, "teamLp"))));
                }
            });
        }

        // ---- hasSpendEffects ----------------------------------------------------------------------------------------
        static readonly string[] SPEND_HOOKS =
        {
            "onBuy", "onSpend", "onSold", "onRefresh", "onLevelUp", "onGain", "onLayers", "onActiveBonds",
        };

        static bool Any(Dictionary<string, object> h)
            => h != null && SPEND_HOOKS.Any(k => h.ContainsKey(k) && h[k] != null);

        /// <summary>内容可能在购买前后付款 / 退款（有则跳过精确价格检查）。</summary>
        bool HasSpendEffects(MatchPlayerState ps)
        {
            var reg = m.registry;
            if (reg.Globals().OfType<List<object>>().Any(g => g.Count > 1 && Any(g[1] as Dictionary<string, object>)))
                return true;
            if (ps.bandId != null && Any(reg.Get("band:" + ps.bandId))) return true;
            foreach (var id in Gd.BondIds)
                if (Any(reg.Get("bond:" + id))) return true;
            foreach (var e in ps.effects)
                if (e != null && Get(e, "key") is string key && Any(reg.Get(key))) return true;
            foreach (var p in ps.AllChess())
            {
                var rec = Gd.Chess(Get(p, "id") as string);
                var ids = ps.PieceGarrisonIds(p);
                if (ids == null && Get(rec, "garrisonIds") is List<object> gl) ids = gl.OfType<string>().ToList();
                foreach (var gidObj in ids ?? new List<string>())
                {
                    var g = Gd.Garrison(gidObj as string);
                    if (g != null && reg.Get("garrison:" + (Get(g, "effectKey") as string)) != null) return true;
                }
                foreach (var raw in Get(p, "items") as List<object> ?? new List<object>())
                {
                    string itId = (Get(raw, "id") as string ?? "").TrimEnd('_');
                    if (itId.EndsWith("_a", StringComparison.Ordinal) || itId.EndsWith("_b", StringComparison.Ordinal))
                        itId = itId.Substring(0, itId.Length - 2);
                    if (Any(reg.Get("item:" + itId))) return true;
                }
            }
            return false;
        }
    }
}
