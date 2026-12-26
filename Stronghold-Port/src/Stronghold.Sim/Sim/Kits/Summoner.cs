// Stronghold.Sim / Kits/Summoner.cs
//
// 逐行移植自原工程 server/sim/content/kits/shared/summoner.js：召唤师分支共用的召唤物牌堆（持有 / 归位 / 回收 /
// 随主人离场 / 技能对召唤物范围的触发）+ holdBuff / tokenStat / summonTriggerArea。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Summoner
    {
        /// <summary>待归位的召唤物多久试一次（主人不在场 / 计时 / 持有 / DP / 格子）。</summary>
        public const double DECK_RETRY = 0.25;

        static double Num(object v, double d) => KitShared.Num(v, d);

        /// <summary>
        /// 在 `want` 成立期间保持 `u` 上的 buff `key`（mods 变化时替换，不想要时移除）——主人的限时技能作用于召唤物，
        /// 每 tick 刷新，技能期间部署的召唤物也能拿到。
        /// </summary>
        public static void HoldBuff(Battle battle, Unit u, string key, bool want, Dictionary<string, object> mods,
            Dictionary<string, object> extra = null)
        {
            var has = u.FindBuff(key);
            if (!want)
            {
                if (has != null) battle.RemoveBuff(u, key);
                return;
            }
            var cur = has?.mods;
            if (has != null && mods != null && cur != null && cur.Count == mods.Count
                && mods.All(kv => cur.TryGetValue(kv.Key, out var cv) && kv.Value is double d && cv == d)) return;
            var desc = KitShared.M("key", key, "mods", mods, "tags", KitShared.Tags("skill"));
            if (extra != null) foreach (var kv in extra) desc[kv.Key] = kv.Value;
            battle.AddBuff(u, desc);
        }

        /// <summary>
        /// 主人的大范围规则（2026-10-06）：当 `owner` 选中的技能是 `skillId` 时，它也能在“她某只场上召唤物周围、
        /// 该效果实际作用的范围”里有敌人时施放。返回注销函数；技能不是这个时返回 null。
        /// </summary>
        public static Action SummonTriggerArea(Battle battle, Unit owner, string skillId,
            Func<Unit, TriggerRangeEntry> area)
        {
            var sk = owner != null ? owner.skill : null;
            if (sk == null || sk.id != skillId) return null;
            return sk.AddTriggerRange((b, u) =>
            {
                var outp = new List<object>();
                var deck = owner.mem.TryGetValue("summonDeck", out var dv) ? dv as Deck : null;
                if (deck == null || !KitShared.Up(owner) || battle.finished) return outp;
                foreach (var t in deck.Standing())
                {
                    var a = area(t);
                    if (a != null && a.keys != null && a.keys.Count > 0) outp.Add(a);
                }
                return outp;
            });
        }

        /// <summary>
        /// 召唤物的 token 记录在主人练度 / 模组 / 潜能下的某个 stats 字段（normalise 会丢掉的 deployLimit / deckStack）。
        /// 找不到返回 null。
        /// </summary>
        public static double? TokenStat(Battle battle, Unit owner, string tokenId, string key)
        {
            var raw = battle.data != null ? battle.data.RawToken(tokenId) : null;
            var variants = KitShared.Get(raw, "variants") as Dictionary<string, object>;
            object variant = variants != null && owner != null && owner.def != null
                ? KitShared.Get(variants, KitShared.Get(owner.def, "tokenOwner") as string) : null;
            var lo = KitShared.Get(owner != null ? owner.def : null, "loadout") as Dictionary<string, object>;
            double? pot = lo != null && lo.TryGetValue("potential", out var pv) && pv is double pd ? pd : (double?)null;
            var v = variant is Dictionary<string, object> vd ? Potential.AtPotential(vd, pot) : null;
            var diy = KitShared.Get(lo, "diy") as Dictionary<string, object>;
            string mod = (diy != null ? KitShared.Get(diy, "uniEquipId") as string : null)
                ?? (lo != null ? KitShared.Get(lo, "moduleId") as string : null);
            Dictionary<string, object> st = null;
            if (mod != null && KitShared.Get(KitShared.Get(v, "byModule"), mod) is Dictionary<string, object> byMod)
                st = KitShared.Get(byMod, "stats") as Dictionary<string, object>;
            if (st == null) st = KitShared.Get(v, "stats") as Dictionary<string, object>;
            if (st == null) st = KitShared.Get(raw, "stats") as Dictionary<string, object>;
            if (st != null && st.TryGetValue(key, out var sv) && sv is double s && !double.IsNaN(s) && !double.IsInfinity(s)) return s;
            if (raw != null && raw.TryGetValue(key, out var rv) && rv is double r && !double.IsNaN(r) && !double.IsInfinity(r)) return r;
            return null;
        }

        /// <summary>主人的召唤物牌堆：持有 / 上限 / 每次部署补充 / 最多同时部署 / 手上的那几枚。</summary>
        public sealed class Deck
        {
            internal Battle battle;
            internal Unit owner;
            internal HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            public double held, cap, charge, maxDeployed;

            /// <summary>主人的每一枚召唤物（在场的与等待的）。</summary>
            public List<Unit> Pieces()
                => battle.allyUnits.Where(t => t.kind == "token" && ReferenceEquals(t.ownerUnit, owner) && ids.Contains(t.defId)).ToList();

            /// <summary>在场上的那几枚。</summary>
            public List<Unit> Standing() => Pieces().Where(KitShared.Up).ToList();

            /// <summary>「获得N个召唤物」：持有 +n，最多到上限。</summary>
            public void Gain(double n = 1)
                => held = Math.Min(cap, held + Math.Max(0, Math.Floor(Num(n, 0))));

            /// <summary>把一枚在场的召唤物因 `kind` 撤下（它会像任何离场的召唤物一样回来）。</summary>
            public bool Withdraw(Unit t, string kind)
            {
                if (!KitShared.Up(t)) return false;
                t.mem["deckLeave"] = kind;
                battle.Retreat(t, "retreat");
                return true;
            }

            /// <summary>回收：召唤物回到持有（+1）并离场（它的再部署计时开始跑）。</summary>
            public bool Recall(Unit t)
            {
                if (!KitShared.Up(t)) return false;
                Gain(1);
                battle.Fx("disappear", KitShared.M("x", t.x, "y", t.y, "id", (double)t.id));
                return Withdraw(t, "recall");
            }
        }

        /// <summary>
        /// 给 `owner` 装上召唤物牌堆，并把在场的召唤物交给 `kit`。`onLeave(piece, kind, ctx)` 告诉 kit 它为什么离场：
        /// "killed" / "recall" / "absorb"（令的弦惊合并）/ "owner"（随主人），否则是引擎的移除原因。
        /// </summary>
        public static Deck SummonDeck(Battle battle, Unit owner, IEnumerable<string> tokenIds, double charge,
            double start = 0, double cap = 0, double maxDeployed = double.PositiveInfinity,
            Func<Unit, Dictionary<string, object>> kit = null,
            Action<Unit, string, Dictionary<string, object>> onLeave = null)
        {
            var deck = new Deck
            {
                battle = battle, owner = owner, ids = new HashSet<string>(tokenIds ?? new List<string>(), StringComparer.Ordinal),
            };
            double c = Math.Max(0, Math.Floor(Num(cap, 0)));
            deck.cap = c;
            deck.held = Math.Min(c, Math.Max(0, Math.Floor(Num(start, 0))));
            deck.charge = Math.Max(0, Math.Floor(Num(charge, 0)));
            double md = Num(maxDeployed, double.PositiveInfinity);
            deck.maxDeployed = md > 0 ? md : double.PositiveInfinity;
            owner.mem["summonDeck"] = deck;

            // 召唤物满足条件后回到自己的格子（见头注释）；每次离场一条等待循环
            void WaitAndReturn(Unit t)
            {
                double seq = Num(t.mem.TryGetValue("deckSeq", out var sv) ? sv : null, 0) + 1;
                t.mem["deckSeq"] = seq;
                battle.Every(DECK_RETRY, (b, sched) =>
                {
                    if (Num(t.mem.TryGetValue("deckSeq", out var s2) ? s2 : null, 0) != seq
                        || t.alive || t.removed || b.finished) { sched.Cancel(); return; }
                    double ready = Num(t.mem.TryGetValue("deckReadyAt", out var rd) ? rd : null, 0);
                    if (!KitShared.Up(owner) || b.time + 1e-9 < ready || deck.held < 1) return;
                    if (deck.Standing().Count >= deck.maxDeployed) return;
                    if (b.Redeploy(t, false))
                    {
                        deck.held = Math.Max(0, deck.held - 1);
                        sched.Cancel();
                    }
                }, t);
            }

            foreach (var t in deck.Pieces())
            {
                if (t.alive || t.deployed) continue;
                if (kit != null)
                {
                    if (t.kit != null) battle.OffOwner(t);   // 主人之前就装好的召唤物：丢掉它通用 kit 的 hook
                    battle.SetupUnit(t, kit(t));
                }
                // 离场的召唤物仍占着自己那一格（removed = false：Battle.redeploy 接受它，hook 保留）
                battle.On("death", (ctx, _) =>
                {
                    var cc = (Dictionary<string, object>)ctx;
                    if (!ReferenceEquals(KitShared.Get(cc, "unit"), t) || battle.finished) return;
                    string reason = KitShared.Get(cc, "reason") as string;
                    string kind = t.mem.TryGetValue("deckLeave", out var lv) && lv is string ls ? ls
                        : (reason == "killed" ? "killed" : reason);
                    t.mem["deckLeave"] = null;
                    t.removed = false;
                    t.mem["deckReadyAt"] = battle.time + Math.Max(0, t.@base.TryGetValue("respawnTime", out var rs) ? rs : 0);
                    if (onLeave != null)
                        battle.Safe(() => { onLeave(t, kind, cc); return null; }, "summonDeck.onLeave", t);
                    WaitAndReturn(t);
                }, -10, t);
            }

            // charge_token[born]：主人的每次部署（含战斗开始）都 +charge
            battle.On("deploy", (ctx, _) =>
            {
                var cc = (Dictionary<string, object>)ctx;
                if (ReferenceEquals(KitShared.Get(cc, "unit"), owner)) deck.Gain(deck.charge);
            }, 100, owner);
            // die_to_kill_token：「干员离场后，附属的召唤物随之消失」
            battle.On("death", (ctx, _) =>
            {
                var cc = (Dictionary<string, object>)ctx;
                if (!ReferenceEquals(KitShared.Get(cc, "unit"), owner)) return;
                foreach (var t in deck.Standing()) deck.Withdraw(t, "owner");
            }, 50, owner);
            return deck;
        }
    }
}
