// Stronghold.Sim / Kits/TokenHolds.cs
//
// 逐行移植自原工程 server/sim/content/tokens.js 里 **tier-3 kits 直接用到** 的两组函数：
//   · 香槟炸弹：champagneHold / CHAMPAGNE_TRIGGER（3_04 琳琅诗怀雅 S2）
//   · 狼群：wolfLeader / wolfShadowInterval / wolfTacticalPoint / wolfReturnNow / installWolfTacticalPoint（3_19 伺夜）
// tokens.js 的其余部分分别在 TokenCore.cs（投放 / 找格 / startCountdown）、SkillSummons.cs（手牌停靠与释放）、
// TokenKits*.cs（各 token kit）与 KitShared3.TacticalPoint。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class TokenHolds
    {
        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static double N(object v, double d = 0) => KitShared.Num(v, d);

        // =============================================================================================================
        // 香槟炸弹

        /// <summary>香槟炸弹的不可选中 / 保护层（禁疗、不掉血、不会因生命值消失）。</summary>
        public static void ChampagneHold(Battle battle, Unit bomb)
        {
            battle.AddBuff(bomb, KitShared.M("key", "token:champagneHold",
                "flags", KitShared.M("noHeal", true, "healFree", true, "isolated", true),
                "persist", true, "allowDead", true));
            battle.On("hit", (ctx, _) =>
            {
                var c = (HitCtx)ctx;
                if (ReferenceEquals(c.target, bomb) && c.dmg != null) c.dmg.cancel = true;
            }, 1000, bomb);
            battle.On("elementHit", (ctx, _) =>
            {
                var c = (ElementHitCtx)ctx;
                if (ReferenceEquals(c.target, bomb) && c.dmg != null) c.dmg.cancel = true;
            }, 1000, bomb);
            battle.On("damaged", (ctx, _) =>
            {
                var c = (DamagedCtx)ctx;
                if (ReferenceEquals(c.target, bomb) && bomb.alive) bomb.hp = bomb.s.maxHp;
            }, 1000, bomb);
        }

        /// <summary>香槟炸弹可以引爆的敌人：地面且可被选中。</summary>
        public static readonly UnitProfile CHAMPAGNE_TRIGGER = new UnitProfile { canHitFly = false, groundOnly = true };

        // =============================================================================================================
        // 狼群

        /// <summary>带这个黑板键的天赋（狼群领袖）。</summary>
        static Dictionary<string, object> TalentWith(Dictionary<string, object> def, string key)
        {
            var list = LA(def, "talents");
            if (list == null) return null;
            foreach (var t in list)
                if (t is Dictionary<string, object> td && O(td, "bb") != null && O(td, "bb").ContainsKey(key)) return td;
            return null;
        }

        /// <summary>狼群的「狼群领袖」天赋（否则第一条天赋）。</summary>
        public static Dictionary<string, object> WolfLeader(Dictionary<string, object> def)
        {
            var t = TalentWith(def, "vigil_wolf_t_1_enhance[trigger].max_stack_cnt");
            if (t != null) return t;
            var list = LA(def, "talents");
            return list != null && list.Count > 0 ? list[0] as Dictionary<string, object> : null;
        }

        /// <summary>“狼影”恢复时间（成长周期 / 战术点形态时长）。</summary>
        public static double WolfShadowInterval(Dictionary<string, object> def)
        {
            var lb = O(WolfLeader(def), "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object v = lb.ContainsKey("vigil_wolf_t_1_enhance[trigger].interval")
                ? lb["vigil_wolf_t_1_enhance[trigger].interval"] : (lb.ContainsKey("interval") ? lb["interval"] : null);
            return Math.Max(0, N(v, 0));
        }

        /// <summary>狼群的战术点形态（`{ seq, since, until }`）；不在形态中返回 null。</summary>
        public sealed class WolfTacPoint
        {
            public double seq, since, until;
            public Sched timer;
        }

        public static WolfTacPoint WolfTacticalPoint(Unit unit)
        {
            if (unit == null || !unit.mem.TryGetValue("wolfTac", out var v) || !(v is WolfTacPoint tp)) return null;
            return !unit.alive && !unit.removed ? tp : null;
        }

        static bool WolfOwnerStands(Unit u)
            => u.ownerUnit == null || (u.ownerUnit.alive && u.ownerUnit.deployed);

        /// <summary>立刻从战术点形态回来（1 层狼影 + 新的成长周期）。</summary>
        public static bool WolfReturnNow(Battle battle, Unit unit, object src = null)
        {
            var tp = WolfTacticalPoint(unit);
            if (tp == null || battle.finished || !WolfOwnerStands(unit)) return false;
            unit.mem["wolfReturn"] = KitShared.M("src", src);
            bool ok;
            try { ok = battle.Redeploy(unit, true); }
            finally { unit.mem["wolfReturn"] = null; }
            if (!ok) return false;
            if (ReferenceEquals(unit.mem.TryGetValue("wolfTac", out var cur) ? cur : null, tp)) unit.mem["wolfTac"] = null;
            tp.timer?.Cancel();
            return true;
        }

        static void WolfTimerReturn(Battle battle, Unit unit, double seq)
        {
            var tp = WolfTacticalPoint(unit);
            if (tp == null || tp.seq != seq || battle.finished) return;
            if (WolfReturnNow(battle, unit)) return;
            tp.timer = battle.After(0.25, (b, __) => WolfTimerReturn(b, unit, seq), unit);
        }

        /// <summary>狼群死亡 ⇒ 战术点形态（在归位时间后回来；主人离场则直接结束）。</summary>
        public static void InstallWolfTacticalPoint(Battle battle, Unit unit, Action<Battle, Unit> onEnter = null)
        {
            battle.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var reason = G(c, "reason") as string;
                if (!ReferenceEquals(G(c, "unit"), unit) || battle.finished) return;
                if (!(reason == "killed" || reason == "retreat" || reason == Constants.FORCED_EXIT)) return;
                if (!WolfOwnerStands(unit)) return;
                unit.removed = false;
                double t = WolfShadowInterval(unit.def);
                if (!(t > 0)) t = Math.Max(0, unit.@base["respawnTime"]);
                double seq = (unit.mem.TryGetValue("wolfTacSeq", out var sv) ? N(sv) : 0) + 1;
                unit.mem["wolfTacSeq"] = seq;
                var tp = new WolfTacPoint { seq = seq, since = battle.time, until = battle.time + t };
                unit.mem["wolfTac"] = tp;
                onEnter?.Invoke(battle, unit);
                tp.timer = battle.After(t, (b, __) => WolfTimerReturn(b, unit, seq), unit);
            }, -10, unit);
            battle.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                var tp = WolfTacticalPoint(unit);
                if (tp == null || unit.ownerUnit == null || !ReferenceEquals(G(c, "unit"), unit.ownerUnit)) return;
                unit.mem["wolfTac"] = null;
                tp.timer?.Cancel();
            }, 0, unit);
        }
    }
}
