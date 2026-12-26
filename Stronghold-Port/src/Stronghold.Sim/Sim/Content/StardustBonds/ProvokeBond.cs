// Stronghold.Sim / Content/StardustBonds/ProvokeBond.cs
//
// 激发（provokeShip）
//   2 人：
//     * 技能开启时，攻击造成元素损伤时额外造成 (50+层数) 的对应元素损伤；
//     * 若攻击没有造成元素损伤，则使下次攻击额外造成 (50+层数) 的狂躁损伤（用 burn 元素表示）；
//     * 对处于元素损伤爆发期间（burstLock）的目标造成伤害时，把伤害类型变更为元素伤害（elemental）；
//     * <达到 40 层> 每次攻击处于元素损伤爆发期间的目标，使自身本场造成的伤害提高 (2+0.01×层数)%（至多 20 层）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    static class ProvokeBond
    {
        const string TAG = "bond:provoke";
        const string MANIA = "burn"; // 狂躁损伤用 burn 元素表示

        static object G(object o, string k) => KitShared.Get(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        sealed class ProvokeState
        {
            public readonly HashSet<Unit> pendingMania = new HashSet<Unit>();
            public readonly Dictionary<Unit, double> lastAttack = new Dictionary<Unit, double>();
            public readonly Dictionary<Unit, int> dmgStacks = new Dictionary<Unit, int>();
        }

        static ProvokeState State(Battle b)
            => ContentSupport.BattleStore(b, "stardust:provoke", () => new ProvokeState()) as ProvokeState;

        static bool SkillOn(Unit u) => u != null && u.skill != null && u.skill.active;

        /// <summary>目标元素爆发期间对应的元素（burstLock buff 的 key 去掉 Burst 后缀）。</summary>
        static string BurstElement(Unit target)
        {
            if (target?.buffs == null) return null;
            foreach (var bf in target.buffs)
            {
                if (bf?.flags == null || !bf.flags.TryGetValue("burstLock", out var bl) || !bl) continue;
                if (bf.key != null && bf.key.EndsWith("Burst", StringComparison.Ordinal))
                    return bf.key.Substring(0, bf.key.Length - "Burst".Length);
                return MANIA;
            }
            return null;
        }

        public static void Install(Battle b, object pid, Dictionary<string, object> bb, List<Unit> members)
        {
            if (b == null || members == null || members.Count == 0) return;
            double maniaBase = Num(G(bb, "mania_base"), 50);
            double maniaPer = Num(G(bb, "mania_per_stack"), 1);
            double upBase = Num(G(bb, "ally_dmg_up_base"), 0.02);
            double upPer = Num(G(bb, "ally_dmg_up_per_stack"), 0.0001);
            int stackMax = Math.Max(1, (int)Math.Floor(Num(G(bb, "dmg_stack_max"), 20)));
            double extend = Num(G(bb, "extend_layer"), 40);
            var set = new HashSet<Unit>(members.Where(u => u != null && u.kind == "op"));
            if (set.Count == 0) return;
            var st = State(b);

            double Layers() => ContentSupport.BondLayers(b, pid, StardustBonds.PROVOKE);
            double Mania() => maniaBase + maniaPer * Layers();

            void DealGauge(Unit src, Unit tgt, string element, double amount)
            {
                if (src == null || tgt == null || !tgt.alive || tgt.side != "enemy" || string.IsNullOrEmpty(element)) return;
                if (!(amount > 0) || tgt.elem == null || !tgt.elem.ContainsKey(element)) return;
                b.DealDamage(src, tgt, b.MakeDamage(M(
                    "type", "element", "element", element, "amount", amount,
                    "canDodge", false, "tags", KitShared.Tags(TAG))));
            }

            // 同一次攻击（同一 attackId 的溅射 / 连击）只处理一次攻击级效果。
            bool FirstOfAttack(Unit u, DamageInfo dmg)
            {
                double id = dmg?.attackId ?? 0;
                if (!(id > 0)) return true;
                if (st.lastAttack.TryGetValue(u, out var last) && last == id) return false;
                st.lastAttack[u] = id;
                return true;
            }

            // ---- 攻击命中（非元素伤害走 hit；元素损伤走 elementApplied） ----
            b.On("hit", (ctx, _) =>
            {
                var hc = ctx as HitCtx;
                if (hc?.source == null || hc.target == null || hc.dmg == null) return;
                var u = hc.source;
                if (!set.Contains(u) || hc.target.side != "enemy" || !hc.target.alive) return;
                var dmg = hc.dmg;
                if (dmg.tags != null && dmg.tags.Contains(TAG)) return;

                bool bursting = Damage.BurstLocked(hc.target);

                // 对处于元素损伤爆发期间的目标造成伤害：伤害类型变更为元素伤害（始终生效）。
                if (bursting && dmg.type != "element" && dmg.type != "elemental")
                {
                    dmg.type = "elemental";
                    string el = BurstElement(hc.target);
                    if (el != null) dmg.element = el;
                }

                if (!dmg.isAttack) return;
                bool first = FirstOfAttack(u, dmg);

                // <达到 40 层> 每次攻击处于元素损伤爆发期间的目标 → 自身本场伤害提高（至多 20 层）。
                if (first && bursting && Layers() >= extend)
                {
                    int cur = st.dmgStacks.TryGetValue(u, out var c) ? c : 0;
                    if (cur < stackMax)
                    {
                        cur++;
                        st.dmgStacks[u] = cur;
                        double per = upBase + upPer * Layers();
                        ContentSupport.PassiveBuff(b, u, TAG + ":dmg",
                            ContentSupport.DirectMods(extra: M("dmgDealtMul", 1 + cur * per)));
                    }
                }

                // 技能开启时：非元素攻击 → 消耗“下次攻击”狂躁，并为下一次攻击挂起狂躁。
                if (!SkillOn(u))
                {
                    st.pendingMania.Remove(u);
                    return;
                }
                if (first && st.pendingMania.Remove(u))
                    DealGauge(u, hc.target, MANIA, Mania());
                if (first)
                    st.pendingMania.Add(u);
            }, 100);

            // ---- 攻击造成元素损伤：额外造成 (50+层数) 的对应元素损伤 ----
            b.On("elementApplied", (ctx, _) =>
            {
                if (!(ctx is ElementAppliedCtx ec)) return;
                var u = ec.source;
                var dmg = ec.dmg;
                if (u == null || !set.Contains(u) || ec.target == null || ec.target.side != "enemy" || !ec.target.alive) return;
                if (dmg == null || !dmg.isAttack || string.IsNullOrEmpty(dmg.element)) return;
                if (dmg.tags != null && dmg.tags.Contains(TAG)) return;
                bool first = FirstOfAttack(u, dmg);
                if (!SkillOn(u))
                {
                    st.pendingMania.Remove(u);
                    return;
                }
                if (first && st.pendingMania.Remove(u))
                    DealGauge(u, ec.target, MANIA, Mania());
                DealGauge(u, ec.target, dmg.element, Mania());
            }, 100);
        }
    }
}
