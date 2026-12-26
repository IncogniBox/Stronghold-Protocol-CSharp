// Stronghold.Sim / Content/StardustBonds/PineBond.cs
//
// 红松骑士团（pineShip，联合盟约）
//   2 人：【红松骑士团】干员获得 dodge_base（10%）物理与法术闪避；
//        触发闪避后的下次攻击额外附带自身 (true_atk_base + true_atk_per_stack×层数)% 攻击力的真实伤害
//        并造成 stun_duration（0.6）秒晕眩。
//   3 人：在场 3 名不同【红松骑士团】干员时，成员技能开启期间额外获得
//        (dodge3_base + dodge3_per_stack×层数)% 物理与法术闪避。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class PineBond
    {
        public const string DODGE_KEY = "bond:pine:dodge";
        public const string DODGE3_KEY = "bond:pine:dodge3";
        const string TAG = "bond:pine";

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static string Str(object v) => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            var set = new HashSet<Unit>(members.Where(u => u != null && u.kind == "op"));
            if (set.Count == 0) return;
            double L() => ContentSupport.BondLayers(b, pid, StardustBonds.PINE);

            // ---- 2 人：基础物理 / 法术闪避 ----
            double dodgeBase = Math.Max(0, Math.Min(1, Num(G(bb, "dodge_base"), 0.1)));
            if (dodgeBase > 0)
            {
                var mods = M("dodgePhys", dodgeBase, "dodgeArts", dodgeBase);
                foreach (var u in set) ContentSupport.PassiveBuff(b, u, DODGE_KEY, mods);
            }

            // ---- 2 人：触发闪避后，下次攻击附带真实伤害并晕眩 ----
            var pending = new HashSet<Unit>();
            b.On("dodge", (ctx, _) =>
            {
                var c = ctx as DodgeCtx;
                if (c == null || c.target == null || !set.Contains(c.target)) return;
                if (!ContentSupport.OnField(c.target)) return;
                pending.Add(c.target);
            });
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc == null || hc.source == null || hc.target == null || hc.dmg == null) return;
                if (!hc.dmg.isAttack || hc.dmg.cancel) return;
                if (!set.Contains(hc.source) || !pending.Contains(hc.source)) return;
                if (hc.target.side != "enemy" || !hc.target.alive) return;
                if (hc.dmg.tags != null && hc.dmg.tags.Contains(TAG)) return;
                pending.Remove(hc.source);

                double pct = Num(G(bb, "true_atk_base"), 0.2) + Num(G(bb, "true_atk_per_stack"), 0.0015) * L();
                double amount = hc.source.s.atk * pct;
                if (amount > 0 && !double.IsNaN(amount) && !double.IsInfinity(amount))
                    b.DealDamage(hc.source, hc.target, b.MakeDamage(M(
                        "amount", amount, "type", "true", "isAttack", false, "isSkill", false,
                        "canDodge", false, "tags", KitShared.Tags(TAG))));
                double stun = Num(G(bb, "stun_duration"), 0.6);
                if (stun > 0 && hc.target.alive)
                    b.ApplyStatus(hc.target, "stun", new StatusOpts { duration = stun, source = hc.source });
            });

            // ---- 3 人：在场 3 名不同成员时，技能开启期间额外闪避 ----
            bool ThreeOnField()
            {
                if (!ContentSupport.BondActive(b, pid, StardustBonds.PINE)) return false;
                int min = Math.Max(1, (int)Math.Floor(Num(G(bb, "range_min_cnt"), 3)));
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var m in ContentSupport.BondMembers(b, pid, StardustBonds.PINE, true))
                {
                    if (m == null || m.kind != "op" || !ContentSupport.OnField(m)) continue;
                    seen.Add(Str(G(m.def, "charId") ?? m.defId ?? m.id.ToString()) ?? "");
                }
                return seen.Count >= min;
            }
            void ApplyThree()
            {
                bool on = ThreeOnField();
                double extra = on ? Num(G(bb, "dodge3_base"), 0.1) + Num(G(bb, "dodge3_per_stack"), 0.001) * L() : 0;
                if (double.IsNaN(extra) || double.IsInfinity(extra)) extra = 0;
                extra = Math.Max(0, Math.Min(1, extra));
                foreach (var u in set)
                {
                    bool active = on && extra > 0 && u != null && u.alive && ContentSupport.OnField(u)
                        && u.skill != null && u.skill.active;
                    if (active)
                        ContentSupport.PassiveBuff(b, u, DODGE3_KEY, M("dodgePhys", extra, "dodgeArts", extra));
                    else b.RemoveBuff(u, DODGE3_KEY);
                }
            }
            ApplyThree();
            b.Every(0.5, (_, __) => ApplyThree());
        }
    }
}
