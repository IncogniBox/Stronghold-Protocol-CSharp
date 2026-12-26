// Stronghold.Sim / Kits/Tier6c.cs
//
// 逐行移植自原工程 server/sim/content/kits/ops/chess_char_6_04-skadi2.js、6_05-pasngr.js 与 6_06-pepe.js。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        static readonly HashSet<string> ABYSSAL6 = new HashSet<string>(StringComparer.Ordinal)
        {
            "char_143_ghost", "char_263_skadi", "char_474_glady", "char_4145_ulpia", "char_1023_ghost2",
        };

        // =============================================================================================================
        // 浊心斯卡蒂 6_04（吟游者）
        static Dictionary<string, object> Skadi2(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var mod = KitShared6.ModuleBb(chess);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            bool isDef = KitShared6.OnDefaultSkill(chess);
            string sid = KitShared6.SelectedSkill(chess, def);
            string tokId = (G5(LA5(def, "talents")?.FirstOrDefault(), "tokenKey") as string)
                           ?? (LA5(chess, "tokens")?.OfType<string>().FirstOrDefault())
                           ?? "token_10017_skadi2_dedant";
            double auraRatio = KitShared5.Num(G5(tb, "attack@atk_to_hp_recovery_ratio"), 0.1);
            double skillRatio = KitShared5.Num(G5(bb, "attack@atk_to_hp_recovery_ratio"), auraRatio);

            List<Unit> Seaborns(Battle battle, Unit unit)
                => battle.allyUnits.Where(t => KitShared6.IsTok(t, tokId, unit) && KitShared6.Live(t)).ToList();

            List<Unit> Covered(Battle battle, Unit unit, List<Unit> toks)
            {
                var set = new HashSet<Unit>(battle.AlliesInGrid(unit));
                foreach (var t in toks)
                    foreach (var a in battle.AlliesInGrid(t)) set.Add(a);
                foreach (var t in toks) set.Remove(t);
                return set.ToList();
            }

            bool InCover(Battle battle, Unit unit, Unit a)
            {
                int k = a.tileR * Constants.COLS + a.tileC;
                if (unit.rangeKeySet != null && unit.rangeKeySet.Contains(k)) return true;
                return Seaborns(battle, unit).Any(t => t.rangeKeySet != null && t.rangeKeySet.Contains(k));
            }

            var skills = KitShared5.Skills(
                ("skchr_skadi2_1", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("hpPct", KitShared5.Num(G5(bb, "max_hp"))),
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        ctx.unit.hp = ctx.unit.s.maxHp;
                        KitShared3.FxAt(battle, "heal", ctx.unit);
                        return null;
                    },
                }),
                ("skchr_skadi2_2", () => new SkillSpec
                {
                    kind = "toggle",
                    trigger = "SP_FULL",
                }));

            return M(
                "skills", skills,
                "skill", new SkillSpec
                {
                    kind = "duration",
                    onStart = ctx =>
                    {
                        ctx.unit.mem["tideTicks"] = 0.0;
                        KitShared3.FxAt((Battle)ctx.battle, "tide", ctx.unit);
                        return null;
                    },
                    // 0.4.2：完整持续时间内每秒流失一次；脉冲对齐导致的漏计在结束时补齐
                    onEnd = ctx =>
                    {
                        if (ctx.reason != "duration" || !KitShared6.Live(ctx.unit)) return null;
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        double loss = unit.s.maxHp * KitShared5.Num(G5(bb, "hp_ratio"));
                        int ticks = (int)KitShared5.Num(unit.mem.TryGetValue("tideTicks", out var tv) ? tv : null);
                        int due = (int)Math.Floor((ctx.skill != null ? ctx.skill.duration : 0) + 1e-6) - ticks;
                        for (int i = 0; i < due && loss > 0 && KitShared6.Live(unit); i++)
                        {
                            unit.mem["tideTicks"] = (double)(ticks + i + 1);
                            battle.LoseHp(unit, loss, new LoseHpOpts { source = unit, silent = true });
                        }
                        return null;
                    },
                },
                "trait", M("install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    unit.mem["noInspire"] = true;
                    bool IsInspire(Buff b) => b.key == "inspire" || b.status == "inspire"
                        || b.key.StartsWith("inspire:", StringComparison.Ordinal)
                        || b.key.EndsWith(":inspire", StringComparison.Ordinal);
                    if (unit.skill != null)
                        unit.skill.AddTriggerRange((b, u) => Seaborns(battle, unit).Cast<object>().ToList());
                    int n = 0;
                    battle.Every(0.5, (b, __) =>
                    {
                        if (!KitShared6.Live(unit)) return;
                        for (int i = unit.buffs.Count - 1; i >= 0; i--)
                            if (IsInspire(unit.buffs[i])) b.RemoveBuff(unit, unit.buffs[i]);
                        n++;
                        var toks = Seaborns(b, unit);
                        var allies = Covered(b, unit, toks);
                        var sk = unit.skill;
                        bool on = sk != null && sk.active;
                        if (on && isDef)
                        {
                            double val = unit.s.atk * KitShared5.Num(G5(bb, "atk"));
                            foreach (var a in allies)
                                if (!ReferenceEquals(a, unit)) KitShared6.Inspire(b, a, val, unit);
                            if (n % 2 == 0)
                            {
                                double dmg = unit.s.atk * KitShared5.Num(G5(bb, "atk_scale"));
                                if (dmg > 0)
                                    foreach (var src in new[] { unit }.Concat(toks))
                                        foreach (var e in KitShared6.EnemiesIn(b, src, null))
                                            b.DealDamage(unit, e, b.MakeDamage(M(
                                                "amount", dmg, "type", "true", "isSkill", true,
                                                "tags", KitShared.Tags("skill", "tide"))));
                                double loss = unit.s.maxHp * KitShared5.Num(G5(bb, "hp_ratio"));
                                unit.mem["tideTicks"] = KitShared5.Num(unit.mem.TryGetValue("tideTicks", out var ttv) ? ttv : null) + 1;
                                if (loss > 0) b.LoseHp(unit, loss, new LoseHpOpts { source = unit, silent = true });
                            }
                            return;
                        }
                        if (on && sid == "skchr_skadi2_2")
                        {
                            double va = unit.s.atk * KitShared5.Num(G5(bb, "atk"));
                            double vd = unit.s.def * KitShared5.Num(G5(bb, "def"));
                            foreach (var a in allies)
                            {
                                if (ReferenceEquals(a, unit)) continue;
                                KitShared6.Inspire(b, a, va, unit);
                                KitShared6.Inspire(b, a, vd, unit, "def");
                            }
                        }
                        double v = unit.s.atk * (on ? skillRatio
                            : KitShared5.Num(unit.profile != null ? (object)unit.profile.auraRatio : null, auraRatio));
                        foreach (var a in allies) KitShared6.BardRegen(b, unit, a, v, 0.75);
                    }, unit);
                })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == "skchr_skadi2_1")
                    {
                        double share = Math.Max(0, Math.Min(1, KitShared5.Num(G5(bb, "damage_resistance"))));
                        string TAG = "skadi2:transfer:" + unit.id;
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var t = c.target;
                            var d = c.dmg;
                            if (!(share > 0) || t == null || ReferenceEquals(t, unit) || t.side != "ally"
                                || t.kind == "device" || !KitShared6.Live(unit)) return;
                            if (unit.skill == null || !unit.skill.active) return;
                            if (d == null || d.type == "element" || d.type == "elemental") return;
                            if (KitShared.Extra(d).ContainsKey("skadiShare")) return;
                            if (d.tags != null && d.tags.Contains("transfer")) return;
                            if (!InCover(battle, unit, t)) return;
                            KitShared.SetExtra(d, "skadiShare", M("share", share, "tag", TAG));
                            Damage.ApplyRedirectCut(d, share);
                        }, -20, unit);
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var x = c.dmg != null ? KitShared.Extra(c.dmg).TryGetValue("skadiShare", out var xv) ? xv as Dictionary<string, object> : null : null;
                            if (x == null || (G5(x, "tag") as string) != TAG || !(c.amount > 0) || !KitShared6.Live(unit)) return;
                            var tags = new List<object> { "transfer" };
                            if (c.dmg.tags != null && c.dmg.tags.Contains("bond:stead:share")) tags.Add("bond:stead:share");
                            battle.DealDamage(c.source, unit, battle.MakeDamage(M(
                                "amount", Damage.RedirectShare(c.amount, KitShared5.Num(G5(x, "share")), c.dmg.redirectCuts),
                                "type", "true", "canDodge", false, "tags", tags)));
                        }, 0, unit);
                    }
                    double flat = -KitShared5.Num(G5(mod, "damage_resistance"));
                    if (flat > 0)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var t = c.target;
                            var d = c.dmg;
                            if (t == null || t.side != "ally" || t.kind == "device" || d == null) return;
                            if (!KitShared6.Live(unit) || unit.skill == null || !unit.skill.active) return;
                            if (!InCover(battle, unit, t)) return;
                            if (d.type == "phys") d.defIgnoreFlat -= flat;
                            else if (d.type == "arts")
                                d.amount = Math.Max(0, d.amount - flat / Math.Max(0.05, 1 - t.s.res / 100));
                        }, -10, unit);
                }),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("deploy", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var t = G5(c, "unit") as Unit;
                            if (t == null || !KitShared6.IsTok(t, tokId, unit)) return;
                            if (t.profile != null) t.profile.noAttack = true;
                            double dur = KitShared5.Num(G5(KitShared6.Tbb(t.def, 0), "duration"),
                                KitShared3.TextNum(KitShared6.Tdesc(def, 0),
                                    new Regex(@"持续(\d+(?:\.\d+)?)秒"), 25));
                            int seq = t.deploySeq, r = t.tileR, cc = t.tileC;
                            KitShared6.StartCountdown(battle, t, dur);
                            battle.After(dur, (b, __) =>
                            {
                                if (!t.alive || t.deploySeq != seq) return;
                                b.Retreat(t, "expired", true);
                                double wait = KitShared5.Num(t.@base.TryGetValue("respawnTime", out var rt) ? rt : null, 30);
                                double cost = KitShared5.Num(t.@base.TryGetValue("cost", out var co) ? co : null, 0);
                                int tries = 0;
                                void Again()
                                {
                                    if (b.finished || tries++ > 300) return;
                                    var ps = b.GetPlayer(unit.ownerId);
                                    if (!KitShared6.Live(unit) || ps == null || ps.dp + 1e-9 < cost || b.UnitAt(r, cc) != null)
                                    {
                                        b.After(1, (b2, __2) => Again(), unit);
                                        return;
                                    }
                                    b.AddDp(unit.ownerId, -cost);
                                    if (b.SpawnToken(unit, tokId, r, cc) == null)
                                    {
                                        b.AddDp(unit.ownerId, cost);
                                        b.After(1, (b2, __2) => Again(), unit);
                                    }
                                }
                                b.After(wait, (b2, __2) => Again(), unit);
                            }, t);
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double a1 = KitShared5.Num(G5(t1, "skadi2_e_003_t_2[atk][1].atk"),
                            KitShared6.Bv(t1, "skadi2_t_2[atk][1].atk", 0));
                        double a2 = KitShared5.Num(G5(t1, "skadi2_e_003_t_2[atk][2].atk"),
                            KitShared6.Bv(t1, "skadi2_t_2[atk][2].atk", a1));
                        double d1 = KitShared5.Num(G5(t1, "skadi2_e_003_t_2[def].def"));
                        double sp = KitShared5.Num(G5(t1, "sp"));
                        double mCnt = KitShared5.Num(G5(mod, "cnt"), double.PositiveInfinity);
                        double mAtk = KitShared5.Num(G5(mod, "atk"));
                        KitShared6.Aura(battle, unit, 0.5, () =>
                        {
                            var toks = Seaborns(battle, unit);
                            var ops = Covered(battle, unit, toks).Where(a => !ReferenceEquals(a, unit) && a.kind == "op").ToList();
                            double val = ops.Any(a => ABYSSAL6.Contains(G5(a.def, "charId") as string))
                                ? a2
                                : ops.Count > 0 ? a1 : 0;
                            int own = battle.AlliesInGrid(unit).Count(a => !ReferenceEquals(a, unit) && a.kind == "op");
                            double total = val + (own >= mCnt ? mAtk : 0);
                            double dPct = ops.Count > 0 ? d1 : 0;
                            if (total > 0 || dPct > 0)
                                battle.AddBuff(unit, M("key", "skadi2:predator",
                                    "mods", M("atkPct", total, "defPct", dPct), "duration", 0.75, "refresh", "replace"));
                        });
                        if (sp > 0)
                            battle.On("deploy", (ctx, _) =>
                            {
                                var c = (Dictionary<string, object>)ctx;
                                var u = G5(c, "unit") as Unit;
                                if (u == null || ReferenceEquals(u, unit) || u.kind != "op" || u.side != "ally") return;
                                if (!KitShared6.Live(unit) || unit.skill == null) return;
                                if (InCover(battle, unit, u)) unit.skill.GainSp(sp, "talent");
                            }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 异客 6_05（链术师）
        static readonly List<object> STORM_GRID = new List<object>
        {
            KitShared.L(2.0, 0.0), KitShared.L(1.0, -1.0), KitShared.L(1.0, 0.0), KitShared.L(1.0, 1.0),
            KitShared.L(0.0, -2.0), KitShared.L(0.0, -1.0), KitShared.L(0.0, 0.0), KitShared.L(0.0, 1.0), KitShared.L(0.0, 2.0),
            KitShared.L(-1.0, -1.0), KitShared.L(-1.0, 0.0), KitShared.L(-1.0, 1.0), KitShared.L(-2.0, 0.0),
        };

        static Dictionary<string, object> Pasngr(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const double STORM_FX_RADIUS = 2;
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object skillGrid = KitShared6.SkillGridOf(def);

            ChainSpec ChainOf(Unit unit, ChainSpec over)
            {
                var src = unit.profile != null ? unit.profile.chain : null;
                var c = new ChainSpec
                {
                    count = src != null ? src.count : 4,
                    falloff = src != null ? src.falloff : 0.15,
                    radius = src != null ? src.radius : Constants.CHAIN_RADIUS,
                    sluggish = src != null ? src.sluggish : 0.5,
                };
                if (over.count.HasValue) c.count = over.count;
                if (over.falloff.HasValue) c.falloff = over.falloff;
                if (over.radius.HasValue) c.radius = over.radius;
                if (over.sluggish.HasValue) c.sluggish = over.sluggish;
                return c;
            }

            void Strike(Battle battle, Unit unit, Unit first, double scale)
            {
                var ch0 = unit.profile != null && unit.profile.chain != null ? unit.profile.chain
                    : new ChainSpec { count = 4, falloff = 0.15, radius = Constants.CHAIN_RADIUS };
                double falloff = G5(tb, "skill@chain.atk_scale") != null
                    ? 1 - KitShared5.Num(G5(tb, "skill@chain.atk_scale"))
                    : KitShared5.Num(ch0.falloff, 0.15);
                double count = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "chain.max_target"), KitShared5.Num(ch0.count, 4))));
                double slug = KitShared5.Num(G5(tb, "skill@sluggish"),
                    KitShared5.Num(G5(bb, "sluggish"), KitShared5.Num(ch0.sluggish, 0)));
                var hit = new HashSet<int>();
                var prev = first;
                for (int i = 0; i < count && prev != null; i++)
                {
                    hit.Add(prev.id);
                    battle.Fx("lightning", M("x", prev.x, "y", prev.y, "id", (double)prev.id, "src", (double)unit.id));
                    battle.DealDamage(unit, prev, battle.MakeDamage(M(
                        "amount", unit.s.atk * scale * DetMath.Powi(1 - falloff, i), "type", "arts",
                        "isSkill", true, "isAttack", true, "tags", KitShared.Tags("skill", "storm"))));
                    if (slug > 0 && prev.alive)
                        battle.ApplyStatus(prev, "sluggish", new StatusOpts { duration = slug, source = unit });
                    Unit best = null;
                    double bd = double.PositiveInfinity;
                    foreach (var x in battle.FoesInRadius(prev.x, prev.y,
                                 KitShared5.Num(ch0.radius, Constants.CHAIN_RADIUS)))
                    {
                        if (hit.Contains(x.id) || !Targeting.CanTargetEnemy(unit, x, KitShared6.Any())) continue;
                        double d = Body.BodyDist((IBodyUnit)x, prev.x, prev.y);
                        if (d < bd - 1e-9) { bd = d; best = x; }
                    }
                    prev = best;
                }
            }

            var skills = KitShared5.Skills(
                ("skchr_pasngr_1", () => new SkillSpec
                {
                    kind = "instant",
                    attack = M("atkScale", KitShared6.Bv(bb, "atk_scale", 1)),
                    onStart = ctx =>
                    {
                        var unit = ctx.unit;
                        var o = new ChainSpec
                        {
                            count = Math.Max(1, Math.Floor(KitShared6.Bv(bb, "max_target", 4))),
                            sluggish = KitShared6.Bv(bb, "sluggish", 0.5),
                        };
                        if (G5(tb, "skill@pasngr_s_1.chain.atk_scale") != null)
                            o.falloff = 1 - KitShared5.Num(G5(tb, "skill@pasngr_s_1.chain.atk_scale"));
                        if (ctx.skill.spec.attack == null) ctx.skill.spec.attack = new Dictionary<string, object>(StringComparer.Ordinal);
                        ctx.skill.spec.attack["chain"] = ChainOf(unit, o);
                        return null;
                    },
                }),
                ("skchr_pasngr_2", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared5.Num(G5(bb, "atk")),
                        "batPct", KitShared6.BatOf(G5(bb, "base_attack_time"), def, true)),
                    targeting = new TargetingSpec { rangeExtend = KitShared5.Num(G5(bb, "ability_range_forward_extend")) },
                    attack = new Dictionary<string, object>(StringComparer.Ordinal),
                    onStart = ctx =>
                    {
                        if (ctx.skill.spec.attack == null) ctx.skill.spec.attack = new Dictionary<string, object>(StringComparer.Ordinal);
                        ctx.skill.spec.attack["chain"] = ChainOf(ctx.unit, new ChainSpec
                        {
                            count = Math.Max(1, Math.Floor(KitShared5.Num(G5(bb, "attack@max_target"), 5))),
                        });
                        return null;
                    },
                }));

            var skill = new SkillSpec
            {
                kind = "charges",
                onStart = ctx =>
                {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        var keys = skillGrid != null
                            ? Targeting.AbsoluteRangeKeys(skillGrid, unit.tileR, unit.tileC, unit.dir, unit.s.rangeExtend)
                            : unit.rangeKeys;
                        var cands = KitShared6.EnemiesIn(battle, unit, keys);
                        if (cands.Count == 0) return null;
                        var tgt = cands.Aggregate((a, b) => b.hp > a.hp ? b : a);
                        int cx = (int)Math.Floor(tgt.x + 0.5), cy = (int)Math.Floor(tgt.y + 0.5);
                        var zoneKeys = Targeting.AbsoluteRangeKeys(STORM_GRID, cy, cx, "RIGHT", 0);
                        double dur = KitShared5.Num(G5(bb, "duration"), 4);
                        double iv = Math.Max(0.1, KitShared5.Num(G5(bb, "interval"), 0.5));
                        double scale = KitShared5.Num(G5(bb, "atk_scale"), 1);
                        int n = (int)Math.Max(1, Math.Round(dur / iv));
                        battle.Fx("storm", M("x", (double)cx, "y", (double)cy, "id", (double)unit.id,
                            "duration", dur, "r", STORM_FX_RADIUS));
                        int k = 0;
                        int seq = unit.deploySeq;
                        battle.Every(iv, (b, s) =>
                        {
                            if (!KitShared6.Live(unit) || unit.deploySeq != seq) { s.Cancel(); return; }
                            if (++k >= n) s.Cancel();
                            var zone = KitShared6.EnemiesIn(b, unit, zoneKeys);
                            var e = b.rng.Pick(zone);
                            if (e != null) Strike(b, unit, e, scale);
                        }, unit);
                        return null;
                    },
            };
            skills["skchr_pasngr_3"] = skill;

            return M(
                "skills", skills,
                "skill", skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double thr = KitShared5.Num(G5(t0, "hp_ratio"), 0.8);
                        double ds = KitShared6.Bv(t0, "damage_scale", 1);
                        double dur = KitShared6.Bv(t0, "duration", 3);
                        string key = "pasngr:enhance:" + unit.id;
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            var t = c.target;
                            if (!ReferenceEquals(c.source, unit) || t == null || t.side != "enemy") return;
                            if (c.dmg == null || c.dmg.type == "element") return;
                            if (c.dmg.isAttack && t.hpRatio >= thr - 1e-9)
                                battle.AddBuff(t, M("key", key, "duration", dur, "refresh", "replace", "source", unit));
                            if (t.FindBuff(key) != null) c.dmg.mul *= ds;
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double atk = KitShared5.Num(G5(t1, "atk"));
                        double spr = KitShared5.Num(G5(t1, "sp_recovery_per_sec"));
                        KitShared6.Aura(battle, unit, 0.25, () =>
                        {
                            var near = new HashSet<int>(Targeting.AbsoluteRangeKeys(KitShared6.N4,
                                unit.tileR, unit.tileC, "RIGHT", 0));
                            if (battle.enemies.Any(e => e.alive && !e.hidden && Body.BodyInRange((IBodyUnit)e, near))) return;
                            battle.AddBuff(unit, M("key", "pasngr:lone",
                                "mods", M("atkPct", atk, "spRecoveryFlat", spr), "duration", 0.4, "refresh", "replace"));
                        });
                    })));
        }

        // =============================================================================================================
        // 佩佩 6_06（撼地者）
        static Dictionary<string, object> Pepe(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            var t0 = KitShared6.Tbb(def, 0);
            var t1 = KitShared6.Tbb(def, 1);
            var tb = O5(def, "traitBb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string sid = KitShared6.SelectedSkill(chess, def);
            double stackAtk = KitShared5.Num(G5(bb, "attack@atk"));
            double maxStack = Math.Max(0, Math.Floor(KitShared5.Num(G5(bb, "attack@max_stack_cnt"))));
            double ext = KitShared5.Num(G5(bb, "attack@ability_range_forward_extend"));
            double stun = KitShared5.Num(G5(bb, "attack@stun"));
            double stunMain = KitShared5.Num(G5(bb, "attack@stun_main"), stun);

            void PastSp(Unit unit, SkillRuntime skill)
            {
                double gain = Math.Min(KitShared5.Num(G5(t0, "max_sp"), double.PositiveInfinity),
                    KitShared5.Num(unit.mem.TryGetValue("pepeKills", out var pk) ? pk : null) * KitShared5.Num(G5(t0, "sp")));
                unit.mem["pepeKills"] = 0.0;
                if (gain > 0 && unit.alive) skill.GainSp(gain, "talent");
            }

            var skills = KitShared5.Skills(
                ("skchr_pepe_1", () => new SkillSpec
                {
                    kind = "instant",
                    attack = M("atkScale", KitShared5.Num(G5(bb, "atk_scale"), 1)),
                }),
                ("skchr_pepe_2", () => new SkillSpec
                {
                    kind = "duration",
                    mods = M("atkPct", KitShared5.Num(G5(bb, "atk")), "aspd", KitShared5.Num(G5(bb, "attack_speed"))),
                    targeting = KitShared6.SkillGridOf(def) != null
                        ? new TargetingSpec { rangeGrid = KitShared6.SkillGridOf(def) } : null,
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        unit.mem["pepeKills"] = 0.0;
                        double n = KitShared5.Num(unit.mem.TryGetValue("pepeRage", out var pr) ? pr : null);
                        if (n > 0)
                            battle.AddBuff(unit, M("key", "pepe:rage",
                                "mods", M("aspd", KitShared5.Num(G5(bb, "attack_speed_extra")) * n)));
                        unit.mem["pepeRage"] = Math.Min(Math.Floor(KitShared5.Num(G5(bb, "max_stack_cnt"), 2)), n + 1);
                        return null;
                    },
                    onEnd = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        battle.RemoveBuff(ctx.unit, "pepe:rage");
                        PastSp(ctx.unit, ctx.skill);
                        return null;
                    },
                }));

            var defaultSkill = new SkillSpec
            {
                kind = "duration",
                mods = M("atkPct", KitShared5.Num(G5(bb, "atk")),
                    "batPct", KitShared6.BatOf(G5(bb, "base_attack_time"), def)),
                attack = M(
                    "splashRadius", 1.0,
                    "onHit", (Func<SkillHitCtx, object>)(hc =>
                    {
                        if (hc.target != null && hc.target.alive && stunMain > 0)
                            hc.battle.ApplyStatus(hc.target, "stun", new StatusOpts
                            {
                                duration = stunMain, source = hc.unit,
                            });
                        return null;
                    })),
                onStart = ctx =>
                {
                    var unit = ctx.unit;
                    unit.mem["pepeStack"] = 0.0;
                    unit.mem["pepeKills"] = 0.0;
                    double r0 = KitShared5.Num(unit.profile != null ? (object)unit.profile.splashRadius : null, 1);
                    unit.mem["pepeR0"] = r0;
                    ctx.skill.spec.attack["splashRadius"] = r0;
                    return null;
                },
                onAttack = ctx =>
                {
                    var unit = ctx.unit;
                    double stack = KitShared5.Num(unit.mem.TryGetValue("pepeStack", out var ps) ? ps : null);
                    if (stack >= maxStack) return null;
                    stack++;
                    unit.mem["pepeStack"] = stack;
                    ((Battle)ctx.battle).AddBuff(unit, M("key", "pepe:tremor", "mods", M("atkPct", stackAtk * stack)));
                    double r0 = KitShared5.Num(unit.mem.TryGetValue("pepeR0", out var rv) ? rv : null);
                    ctx.skill.spec.attack["splashRadius"] = r0 + ext * stack;
                    return null;
                },
                onEnd = ctx =>
                {
                    var unit = ctx.unit;
                    ((Battle)ctx.battle).RemoveBuff(unit, "pepe:tremor");
                    ctx.skill.spec.attack["splashRadius"] = KitShared5.Num(unit.mem.TryGetValue("pepeR0", out var rv) ? rv : null, 1);
                    PastSp(unit, ctx.skill);
                    return null;
                },
            };

            return M(
                "skills", skills,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (sid == "skchr_pepe_1")
                        battle.On("tick", (ctx, _) =>
                        {
                            var sk = unit.skill;
                            if (!KitShared6.Live(unit) || sk == null || !sk.ready || sk.active) return;
                            if (!KitShared6.HasAbnormal(unit)) return;
                            KitShared6.CleanseAbnormal(battle, unit);
                            sk.Activate("abnormal");
                        }, 0, unit);
                    if (sid == "skchr_pepe_2")
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit) || unit.skill == null || !unit.skill.active) return;
                            var list = battle.EnemiesInKeys(unit.rangeKeys, unit, c.profile);
                            foreach (var e in battle.BlockedTargets(unit, c.profile))
                                if (!list.Contains(e)) list.Add(e);
                            if (list.Count > 0) c.targets = new List<Unit> { battle.rng.Pick(list) };
                        }, 0, unit);
                }),
                "skill", defaultSkill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (!ReferenceEquals(c.source, unit) || unit.skill == null || !unit.skill.active) return;
                            if (c.dmg == null || !c.dmg.isSplash || c.target == null || !c.target.alive || !(stun > 0)) return;
                            battle.ApplyStatus(c.target, "stun", new StatusOpts { duration = stun, source = unit });
                        }, 0, unit);
                        battle.On("kill", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var killer = G5(c, "killer") as Unit;
                            var victim = G5(c, "victim") as Unit;
                            if (ReferenceEquals(killer, unit) && victim != null && victim.side == "enemy"
                                && unit.skill != null && unit.skill.active)
                                unit.mem["pepeKills"] = KitShared5.Num(unit.mem.TryGetValue("pepeKills", out var pk) ? pk : null) + 1;
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        double atk = KitShared5.Num(G5(t1, "atk"));
                        if (atk == 0) return;
                        KitShared6.Aura(battle, unit, 0.5, () =>
                        {
                            foreach (var a in battle.allyUnits)
                                if (KitShared6.Live(a) && a.kind == "op" && (G5(a.def, "profession") as string) == "WARRIOR")
                                    battle.AddBuff(a, M("key", "pepe:lotus",
                                        "mods", M("atkPct", atk), "duration", 0.75, "refresh", "replace"));
                        });
                    }),
                    Talent((battle, unit) =>
                    {
                        double sc = KitShared5.Num(G5(tb, "atk_scale_e"), 1);
                        double cnt = KitShared5.Num(G5(tb, "cnt"), double.PositiveInfinity);
                        if (!(sc > 1)) return;
                        battle.On("beforeAttack", (ctx, _) =>
                        {
                            var c = (BeforeAttackCtx)ctx;
                            if (!ReferenceEquals(c.attacker, unit)) return;
                            var t = c.targets.Count > 0 ? c.targets[0] : null;
                            double r = KitShared5.Num(c.profile != null ? (object)c.profile.splashRadius : null, 1);
                            unit.mem["pepeBoost"] = t != null && battle.FoesInRadius(t.x, t.y, r).Count >= cnt;
                        }, 0, unit);
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.source, unit) && c.dmg != null && c.dmg.isAttack
                                && unit.mem.TryGetValue("pepeBoost", out var pb) && Json.Truthy(pb))
                                c.dmg.mul *= sc;
                        }, 0, unit);
                        battle.On("attack", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            if (ReferenceEquals(G5(c, "attacker"), unit)) unit.mem["pepeBoost"] = false;
                        }, -100, unit);
                    })));
        }
    }
}
