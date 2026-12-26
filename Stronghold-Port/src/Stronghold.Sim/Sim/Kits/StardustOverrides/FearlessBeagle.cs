using System;
using System.Collections.Generic;
using System.Linq;
using static Stronghold.Sim.KitShared;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace Stronghold.Sim
{
    internal static partial class StardustOverrides
    {
        const string GuardS1 = "skchr_stardust_beagle2_1";
        const string GuardS2 = "skchr_stardust_beagle2_2";

        static Content.KitBuilder FearlessBeagle(Content.KitBuilder _) => (bb, chess, def) =>
        {
            var s1 = new SkillSpec { kind = "duration" };
            var s2 = new SkillSpec { kind = "instant", trigger = "SP_FULL" };
            var skills = M(GuardS1, s1, GuardS2, s2);
            var talent = TalentBb(chess, 0);
            var s1bb = SkillBbOf(chess, GuardS1);
            var s2bb = SkillBbOf(chess, GuardS2);
            return M("skills", skills, "skill", Get(skills, Get(Get(def, "skill"), "id") as string ?? GuardS1),
                "talents", L(M("install", (Action<Battle, Unit>)((b, u) =>
                {
                    double defPct = Num(Get(talent, "def"), .30), cut = Num(Get(talent, "guard_cut"), .24);
                    StatBuff(b, u, "fearlessBeagle:talent", ("defPct", defPct));
                    bool Near(Unit a) => a != null && a.side == "ally" && Up(a)
                        && a.kind == "op" && (ReferenceEquals(a, u) || b.AlliesInGrid(u).Contains(a));
                    var armed = new Dictionary<Unit, double>();
                    b.On("damageOutput", (ctx, _) =>
                    {
                        var d = ctx as HpDamageCtx;
                        if (!Up(u) || d == null || !Near(d.target) || d.dmg == null) return;
                        if ((d.dmg.type == "phys" || d.dmg.type == "arts")
                            && d.target.blocking.Any(e => e.alive && e.blockedBy == d.target))
                            d.amount *= 1 - cut;
                    }, 0, u);
                    b.On("skillStart", (ctx, _) =>
                    {
                        if (!ReferenceEquals(Get(ctx, "unit"), u)) return;
                        double per = Num(Get(talent, "module_def_stack"));
                        double cap = Num(Get(talent, "module_max_stack"));
                        if (per > 0 && cap > 0)
                            b.AddBuff(u, M("key", "fearlessBeagle:module", "refresh", "stack", "maxStacks", cap,
                                "duration", double.PositiveInfinity, "mods", M("defPct", per)));
                        if (u.skill?.id == GuardS2)
                        {
                            armed[u] = u.deploySeq;
                            foreach (var a in b.AlliesInGrid(u).Where(Near)) armed[a] = a.deploySeq;
                        }
                    }, 0, u);
                    b.On("attack", (ctx, _) =>
                    {
                        if (!Up(u) || u.skill?.id != GuardS2) return;
                        var a = Get(ctx, "attacker") as Unit;
                        if (a != null && !ReferenceEquals(a, u) && Near(a)
                            && Get(ctx, "targets") is List<Unit> ts && ts.Any(t => t.side == "enemy"))
                            GiveSp(u, 1, "talent");
                    }, 0, u);
                    b.On("damageApplied", (ctx, _) =>
                    {
                        var d = ctx as DamageAppliedCtx;
                        if (!Up(u) || d?.dmg == null || d.source == null || d.target == null
                            || !d.dmg.isAttack || d.kind != "damage") return;
                        if (d.dmg.tags != null && d.dmg.tags.Contains("fearlessBeagle")) return;
                        if (u.skill?.id == GuardS1 && u.skill.active && d.source.side == "enemy"
                            && Near(d.target))
                        {
                            if (d.source.alive)
                                b.DealDamage(u, d.source, b.MakeDamage(M("amount", u.s.def * Num(Get(s1bb, "def_scale"), .5),
                                    "type", "phys", "isSkill", true, "tags", Tags("skill", "fearlessBeagle"))));
                            var ally = b.AlliesInGrid(u).Concat(new[] { u }).Distinct().Where(Near)
                                .Where(a => a.skill != null && a.skill.spCost > 0 && !a.skill.noSkill && !SkillBusy(a))
                                .OrderBy(a => a.skill.sp / a.skill.spCost).ThenBy(a => a.id).FirstOrDefault();
                            if (ally != null) GiveSp(ally, 1, "skill");
                        }
                        if (u.skill?.id == GuardS2 && !d.dmg.isSplash && d.source.side == "ally" && d.target.side == "enemy"
                            && armed.TryGetValue(d.source, out var seq) && seq == d.source.deploySeq)
                        {
                            armed.Remove(d.source);
                            if (d.target.alive)
                            {
                                b.DealDamage(d.source, d.target, b.MakeDamage(M("amount", u.s.def * Num(Get(s2bb, "def_scale"), 2.2),
                                    "type", "phys", "isSkill", true, "tags", Tags("skill", "fearlessBeagle"))));
                                if (d.target.alive) b.ApplyStatus(d.target, "sluggish",
                                    new StatusOpts { duration = Num(Get(s2bb, "sluggish"), .4), source = u });
                            }
                        }
                    }, 0, u);
                }))));
        };
    }
}
