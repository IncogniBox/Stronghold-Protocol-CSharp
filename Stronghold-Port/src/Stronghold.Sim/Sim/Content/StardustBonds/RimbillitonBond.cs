// Stronghold.Sim / Content/StardustBonds/RimbillitonBond.cs
//
// 雷姆必拓（rimbillitonShip）
//   3 人：成员生命值 +(25 + 1×层数)%；最后上场的成员获得「开拓心」：受到的伤害 -(5 + 0.1×层数)%。
//   6 人：成员每 5 秒获得 1 层护盾（至多 2 层）；持盾时下次攻击额外造成 150% 生命上限物理伤害
//         （每 5 秒至多 1 次）；护盾被消耗时对自身周围八格敌人造成 100% 生命上限法术伤害并眩晕 2 秒。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class RimbillitonBond
    {
        const string SHIELD_KEY = "bond:rimbillitonShip:shield";
        const string BURST_TAG = "bond:rimbillitonShip:burst";
        const string EXTRA_TAG = "bond:rimbillitonShip:extra";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            double L() => ContentSupport.BondLayers(b, pid, StardustBonds.RIMBILLITON);
            double Hp() => Num(G(bb, "hp_base")) + Num(G(bb, "hp_per_stack")) * L();
            double Dr()
            {
                double d = Num(G(bb, "dr_base")) + Num(G(bb, "dr_per_stack")) * L();
                return Math.Max(0, Math.Min(0.95, d));
            }

            void ApplyHp()
            {
                var stat = ContentSupport.DirectMods(hp: Hp());
                foreach (var u in members)
                    ContentSupport.PassiveBuff(b, u, StardustBonds.KEY_RIMBILLITON, stat);
            }

            void Mark(Unit latest)
            {
                foreach (var u in members) b.RemoveBuff(u, StardustBonds.KEY_RIMBILLITON_LAST);
                if (latest == null || !members.Contains(latest) || latest.kind != "op" || !ContentSupport.OnField(latest)) return;
                // 只用一个减伤乘区；dmgTakenMul 与 phys/artsTakenMul 会在伤害结算里相乘，
                // 三个都写会变成 (1-dr)^2。
                var taken = ContentSupport.DirectMods(extra: M("dmgTakenMul", 1 - Dr()));
                ContentSupport.PassiveBuff(b, latest, StardustBonds.KEY_RIMBILLITON_LAST, taken);
            }

            Unit Latest()
            {
                Unit best = null;
                foreach (var u in members)
                {
                    if (u == null || u.kind != "op" || !ContentSupport.OnField(u)) continue;
                    if (best == null || u.deploySeq > best.deploySeq) best = u;
                }
                return best;
            }

            ApplyHp();
            b.On("battleStart", (_, __) => Mark(Latest()));
            b.On("deploy", (c, _) =>
            {
                if (G(c, "unit") is Unit u && u.kind == "op" && members.Contains(u)) Mark(u);
            });
            // 层数在战斗中变化（黑的加层、维什戴尔复制等）时同步刷新生命与开拓心。
            BondsCore.OnLayers(b, pid, StardustBonds.RIMBILLITON, () => { ApplyHp(); Mark(Latest()); });

            if (ContentSupport.BondTier(b, pid, StardustBonds.RIMBILLITON) < 2) return;
            InstallShieldTier(b, bb, members);
        }

        // ---- 6 人档：护盾 / 持盾攻击 / 破盾爆发 ----
        static void InstallShieldTier(Battle b, Dictionary<string, object> bb, List<Unit> members)
        {
            double every = Num(G(bb, "shield_every"), 5);
            int maxLayers = (int)Math.Max(1, Num(G(bb, "shield_max"), 2));
            double hitScale = Num(G(bb, "shield_hit_scale"), 1.5);
            double burstScale = Num(G(bb, "shield_burst_scale"), 1.0);
            double stun = Num(G(bb, "shield_stun"), 2);
            if (!(every > 0)) return;

            var set = new HashSet<Unit>(members.Where(u => u != null && u.kind == "op"));

            Buff ShieldOf(Unit u)
            {
                var bf = u.FindBuff(SHIELD_KEY);
                if (bf != null) return bf;
                bf = b.AddBuff(u, M("key", SHIELD_KEY, "duration", double.PositiveInfinity,
                    "persist", true, "allowDead", true, "visible", true, "keepEmptyShield", true,
                    "shieldHits", 0.0));
                if (bf == null) return null;
                bf.observeInjury = (BuffInjuryHook)((own, battleObj, ev) =>
                {
                    int prev = u.mem.TryGetValue("rimbilliton:layers", out var pv) && pv is double pd ? (int)pd : 0;
                    int now = (int)Math.Floor(own.shieldHits + 1e-6);
                    u.mem["rimbilliton:layers"] = (double)now;
                    if (now >= prev || ev.target == null || !ev.target.alive) return;
                    Burst(b, u, burstScale, stun);
                });
                return bf;
            }

            void Tick(Unit u)
            {
                if (!ContentSupport.OnField(u) || u.FindBuff(SHIELD_KEY) == null && ShieldOf(u) == null) return;
                var bf = u.FindBuff(SHIELD_KEY);
                if (bf == null) return;
                int cur = (int)Math.Floor(bf.shieldHits + 1e-6);
                if (cur >= maxLayers) return;
                bf.shieldHits = cur + 1;
                u.mem["rimbilliton:layers"] = (double)(cur + 1);
                u.MarkDirty();
            }

            foreach (var u in set)
            {
                ShieldOf(u);
                b.On("deploy", (c, _) =>
                {
                    if (G(c, "unit") is Unit x && ReferenceEquals(x, u)) ShieldOf(u);
                }, 0, u);
                b.Every(every, (_, __) => Tick(u), u);
            }

            // 持盾时下次攻击额外造成 150% 生命上限物理伤害（每 5 秒一次）
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                var u = hc.source;
                if (!set.Contains(u) || hc.target.side != "enemy" || !hc.target.alive) return;
                if (hc.dmg.cancel || !KitShared.IsMainHit(hc.dmg)) return;
                if (hc.dmg.tags != null && (hc.dmg.tags.Contains(EXTRA_TAG) || hc.dmg.tags.Contains(BURST_TAG))) return;
                var bf = u.FindBuff(SHIELD_KEY);
                double layers = bf != null ? bf.shieldHits : 0;
                if (!(layers > 0)) return;
                double last = u.mem.TryGetValue("rimbilliton:extraAt", out var av) && av is double ad ? ad : -999;
                if (b.time - last < 5 - 1e-6) return;
                u.mem["rimbilliton:extraAt"] = b.time;
                b.DealDamage(u, hc.target, b.MakeDamage(M(
                    "amount", u.s.maxHp * hitScale,
                    "type", "phys",
                    "canDodge", false,
                    "tags", KitShared.Tags(EXTRA_TAG))));
            });
        }

        static void Burst(Battle b, Unit u, double scale, double stun)
        {
            if (b == null || u == null || !u.alive || !(scale > 0)) return;
            foreach (var e in b.FoesInRadius(u.x, u.y, 1.55))
            {
                if (e == null || !e.alive || e.side != "enemy") continue;
                b.DealDamage(u, e, b.MakeDamage(M(
                    "amount", u.s.maxHp * scale,
                    "type", "arts",
                    "canDodge", false,
                    "tags", KitShared.Tags(BURST_TAG))));
                if (stun > 0) b.ApplyStatus(e, "stun", new StatusOpts { duration = stun, source = u });
            }
            ContentSupport.FxOn(b, "explode", u, StardustBonds.RIMBILLITON, "shieldBurst");
        }
    }
}
