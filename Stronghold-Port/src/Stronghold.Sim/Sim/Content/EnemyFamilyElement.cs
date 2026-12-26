// Stronghold.Sim / Content/EnemyFamilyElement.cs
//
// 逐行移植自原工程 server/sim/content/enemies/element.js（ELEMENT 元素家族）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyFamilyElement
    {
        const double PARASITE_SPREAD = 1000;
        const double SYUFO_CRAWL_STUN = 0.5;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        static List<EnemyAbility> KitDeepsea(EnemyAbilities ab, bool swim = false, bool drown = false)
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    iv = 0.25,
                    spawn = (ctx, b, e, a, ab2) => { if (swim) e.mem["immuneDrown"] = true; return null; },
                    tick = (b, e, a, dt) =>
                    {
                        bool wet = EnemyContent.OnTerrain(b, e, "deepsea");
                        if (swim)
                        {
                            if (wet && !a.wet)
                                b.AddBuff(e, M("key", "ab:swim", "mods", M("atkPct", EnemyContent.T(ab, "Swim.atk") ?? 0),
                                    "flags", M("stealth", true), "visible", true));
                            if (!wet && a.wet) b.RemoveBuff(e, "ab:swim");
                            if (wet) b.RemoveBuff(e, "terrain:deepsea"); // 免疫水蚀
                        }
                        if (drown && wet)
                        {
                            double v = EnemyContent.T(ab, "Drown.damage") ?? 0;
                            if (v > 0)
                            {
                                var dmg = Damage.PeriodicDamage(v * dt);
                                dmg.tags = new List<string> { "dot", "periodic", "drown" };
                                b.DealDamage(null, e, dmg);
                            }
                        }
                        a.wet = wet;
                        return null;
                    },
                    hitIn = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (swim && a.wet && c.dmg != null && c.dmg.tags != null
                            && c.dmg.tags.Any(t => t == "deepsea" || t == "drown")) c.dmg.cancel = true;
                        return null;
                    },
                },
            };
        }

        /// <summary>控潮术师：攻击命中目标 + 周围四格（格子判定）。</summary>
        static List<EnemyAbility> KitTidmag(EnemyAbilities ab)
        {
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Ep("erosion", EnemyContent.T(ab, "EpDamage.attack@ep_damage_ratio") ?? 0),
                new EnemyAbility
                {
                    before = (ctx, b, e, a, ab2) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (c.targets == null || c.targets.Count == 0) return null;
                        var t0 = c.targets[0];
                        var l = new List<Unit>(c.targets);
                        foreach (var u in EnemyContent.AreaAlliesInTiles(b, e, t0.tileR, t0.tileC, "plus", 1))
                            if (!l.Contains(u)) l.Add(u);
                        c.targets = l;
                        return null;
                    },
                },
            };
        }

        /// <summary>掠海漂移体：近地悬浮；受控后进入爬行模式。</summary>
        static List<EnemyAbility> KitSyufo(EnemyAbilities ab)
        {
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Float(),
                EnemyArchetypes.Ep("erosion", EnemyContent.T(ab, "EpDamage.attack@ep_damage_ratio") ?? 0),
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        if (e.profile != null) e.profile.canTarget = u => !u.isFlying;
                        return null;
                    },
                    status = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        string status = KitShared.Get(c, "status") as string;
                        if (a.crawl || !(status == "stun" || status == "freeze" || status == "sleep" || status == "groundbind"))
                            return null;
                        a.crawl = true;
                        EnemyArchetypes.SetFloat(b, e, false);
                        if (e.profile != null) e.profile.melee = true;
                        b.ApplyStatus(e, "stun", new StatusOpts { duration = SYUFO_CRAWL_STUN, source = null });
                        EnemyContent.SetForm(b, e, "crawl");
                        return null;
                    },
                },
            };
        }

        /// <summary>萨卡兹王庭军精锐术师：死亡之眼引导。</summary>
        static List<EnemyAbility> KitDeathEye(EnemyAbilities ab, Unit e0)
        {
            ab.sk.TryGetValue("DeathEye", out var s);
            double r = e0 != null && e0.@base.TryGetValue("rangeRadius", out var rr) && rr != 0 ? rr : 2.5;
            var list = new List<EnemyAbility>
            {
                EnemyArchetypes.Ep("apoptosis", EnemyContent.T(ab, "empty.attack@ep_damage_ratio") ?? 0),
            };
            var skill = EnemyArchetypes.Skill(s, (b, e, a) =>
            {
                var t = EnemyContent.ByPriority(e, EnemyContent.TargetsNear(b, e, r)).FirstOrDefault();
                if (t == null) return;
                double dur = Num(KitShared.Get(s.bb, "hit_duration"));
                b.AddBuff(e, M("key", "ab:channel", "duration", dur, "flags", M("disarm", true)));
                b.Fx("beam", M("x", e.x, "y", e.y, "from", (double)e.id, "to", (double)t.id, "kind", "deathEye", "dur", dur));
                double n = 0;
                Sched h = null;
                h = b.Every(1, (bb2, __) =>
                {
                    if (!e.alive) { h.Cancel(); return; }
                    if ((e.s.flags.TryGetValue("stun", out var st) && st)
                        || (e.s.flags.TryGetValue("silence", out var si) && si) || !t.alive)
                    {
                        h.Cancel();
                        b.RemoveBuff(e, "ab:channel");
                        b.Fx("beam", M("x", e.x, "y", e.y, "from", (double)e.id, "to", (double)t.id, "kind", "deathEyeEnd"));
                        return;
                    }
                    EnemyContent.Hurt(b, e, t, e.s.atk * Num(KitShared.Get(s.bb, "atk_scale")), "arts");
                    if (++n >= dur)
                    {
                        h.Cancel();
                        b.Fx("explode", M("x", t.x, "y", t.y, "r", 1.0, "kind", "apoptosis"));
                        foreach (var u in EnemyContent.TargetAndArea(t, EnemyContent.AreaAllies(b, e, t.x, t.y, 1)))
                            EnemyContent.Elem(b, e, u, "apoptosis", e.s.atk * Num(KitShared.Get(s.bb, "ep_damage_ratio")));
                    }
                }, e);
            }, cond: (b, e, a) => EnemyContent.TargetsNear(b, e, r).Count > 0, sil: true, atk: true, clip: 0, own: true);
            if (skill != null) list.Add(skill);
            return list;
        }

        /// <summary>淤困：宿主受到的元素损伤提高（一次性战场处理器）。</summary>
        static void EnsureParasiteHook(Battle b)
        {
            var st = EnemyContent.StOf(b);
            if (st.parasiteHook) return;
            st.parasiteHook = true;
            b.On("elementHit", (ctx, _) =>
            {
                var c = (ElementHitCtx)ctx;
                var bf = c.target != null && c.dmg != null && c.dmg.type == "element"
                    ? c.target.FindBuff("ab:parasite") : null;
                double m = bf != null && bf.data != null && bf.data.TryGetValue("epMul", out var epv) ? Num(epv, 1) : 1;
                if (m > 0 && m != 1 && c.dmg != null) c.dmg.mul *= m;
            }, 20);
        }

        /// <summary>假想敌：淤困。</summary>
        static List<EnemyAbility> KitParasite(EnemyAbilities ab)
        {
            double scale = EnemyContent.T(ab, "1.atk_scale") ?? 0;
            double elMul = EnemyContent.T(ab, "1.ep_damage_scale") ?? 1;
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Taunt(-1),
                new EnemyAbility
                {
                    iv = 0.2,
                    tick = (b, e, a, dt) =>
                    {
                        var host = e.blockedBy != null && e.blockedBy.alive ? e.blockedBy : null;
                        if (a.host != null && !ReferenceEquals(a.host, host))
                        {
                            b.RemoveBuff(a.host, "ab:parasite");
                            b.RemoveBuff(e, "ab:parasiteAttached");
                            a.host = null;
                        }
                        if (host == null || ReferenceEquals(a.host, host)) return null;
                        a.host = host;
                        EnsureParasiteHook(b);
                        // 0.4：闪现到宿主的格子中心，并自我束缚（阻挡结束前不再移动）。
                        double fromX = e.x, fromY = e.y;
                        EnemyContent.StepToward(e, host.tileC, host.tileR,
                            Math.Sqrt((host.tileC - fromX) * (host.tileC - fromX) + (host.tileR - fromY) * (host.tileR - fromY)));
                        if (e.route != null) e.route.pts = null;
                        b.AddBuff(e, M("key", "ab:parasiteAttached", "flags", M("noMove", true, "selfBound", true)));
                        b.Fx("teleport", M("x", e.x, "y", e.y, "fromX", fromX, "fromY", fromY, "id", (double)e.id, "kind", "parasite"));
                        b.Fx("beam", M("x", e.x, "y", e.y, "from", (double)e.id, "to", (double)host.id, "kind", "parasite"));
                        b.AddBuff(host, M("key", "ab:parasite", "visible", true, "interval", 1.0,
                            "data", M("src", e, "spread", PARASITE_SPREAD, "epMul", elMul),
                            "onTick", (BuffHook)((buff, bobj, unit) =>
                            {
                                if (e.alive)
                                    b.DealDamage(e, unit, b.MakeDamage(M("amount", e.s.atk * scale, "type", "arts",
                                        "canDodge", false, "ignoreSelect", true,
                                        "tags", KitShared.Tags("enemyAbility", "parasite"))));
                            })));
                        return null;
                    },
                    death = (ctx, b, e, a, ab2) =>
                    {
                        if (a.host != null) b.RemoveBuff(a.host, "ab:parasite");
                        b.RemoveBuff(e, "ab:parasiteAttached");
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitIgnitable(EnemyAbilities ab)
        {
            return new List<EnemyAbility>
            {
                EnemyArchetypes.DeathBoom(new EnemyArchetypes.DeathBoomOpts
                {
                    scale = EnemyContent.T(ab, "boom.atk_scale") ?? 0, type = "arts", sil = true,
                    cond = (e, a) => e.mem.TryGetValue("ab", out var av) && av is EnemyAbilities eab && eab.ignited,
                }),
            };
        }

        /// <summary>灼藤：首次攻击前 ATK 爬升；首次攻击 3×3 溅射 + 灼燃；点燃卷心籽。</summary>
        static List<EnemyAbility> KitFlameVine(EnemyAbilities ab)
        {
            double add = EnemyContent.T(ab, "pow.add_max_atk") ?? 0;
            double time = EnemyContent.T(ab, "pow.time") ?? 0;
            double first = EnemyContent.T(ab, "pow.attack@ep_damage_ratio") ?? 0;
            double normal = EnemyContent.T(ab, "pow.attack@ep_damage_ratio_normal") ?? 0;
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    iv = 0.5,
                    spawn = (ctx, b, e, a, ab2) => { a.t0 = b.time; a.first = true; return null; },
                    tick = (b, e, a, dt) =>
                    {
                        if (!a.first || !(time > 0)) return null;
                        double k = Math.Min(1, (b.time - a.t0) / time);
                        b.AddBuff(e, M("key", "ab:pow", "mods", M("atkPct", add * k), "persist", true));
                        return null;
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var t = c.target;
                        if (a.first)
                        {
                            a.first = false;
                            b.Fx("explode", M("x", t.x, "y", t.y, "r", 1.5, "kind", "flameVine"));
                            foreach (var u in EnemyContent.TargetAndArea(t, EnemyContent.AreaAlliesInTiles(b, e, t.tileR, t.tileC, "box", 1)))
                            {
                                if (!ReferenceEquals(u, t)) EnemyContent.Hurt(b, e, u, e.s.atk, "arts");
                                EnemyContent.Elem(b, e, u, "burn", e.s.atk * first);
                            }
                            b.RemoveBuff(e, "ab:pow");
                        }
                        else EnemyContent.Elem(b, e, t, "burn", e.s.atk * normal);
                        return null;
                    },
                    attack = (ctx, b, e, a, ab2) =>
                    {
                        foreach (var o in b.EnemiesInRadius(e.x, e.y, 1.5))
                            if (o.defId == "enemy_10065_ftzlc" && o.mem.TryGetValue("ab", out var ov)
                                && ov is EnemyAbilities oab && !oab.ignited)
                            {
                                oab.ignited = true;
                                b.Fx("ignite", M("x", o.x, "y", o.y, "id", (double)o.id));
                            }
                        return null;
                    },
                },
            };
        }

        /// <summary>元核孽生者：首次受伤进入战斗状态；神经毒素脉冲。</summary>
        static List<EnemyAbility> KitNucleus(EnemyAbilities ab)
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    taken = (ctx, b, e, a, ab2) =>
                    {
                        if (a.on) return null;
                        a.on = true;
                        b.AddBuff(e, M("key", "ab:combat", "persist", true, "visible", true,
                            "mods", M("moveMul", EnemyContent.T(ab, "0.move_speed") ?? 1)));
                        return null;
                    },
                    iv = EnemyContent.T(ab, "1.interval") ?? 1,
                    tick = (b, e, a, dt) =>
                    {
                        if (!a.on) return null;
                        foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, EnemyContent.T(ab, "1.range_radius") ?? 0))
                            EnemyContent.Elem(b, e, u, "neural", e.s.atk * (EnemyContent.T(ab, "1.ep_damage_ratio") ?? 0));
                        return null;
                    },
                },
            };
        }

        public static void Register(Dictionary<string, EnemyContent.EnemyKitBuilder> reg)
        {
            void Add(string key, EnemyContent.EnemyKitBuilder f) => reg[key] = f;
            Add("enemy_1148_dssbr", EnemyArchetypes.KitEp("neural", "epdamage.attack@ep_damage_ratio"));
            Add("enemy_1148_dssbr_2", EnemyArchetypes.KitEp("neural", "epdamage.attack@ep_damage_ratio"));
            Add("enemy_1158_divman", (ab, e, b) => KitDeepsea(ab, swim: true));
            Add("enemy_1160_hvyslr", (ab, e, b) => EnemyArchetypes.KitStun3(ab).Concat(KitDeepsea(ab, drown: true)).ToList());
            Add("enemy_1160_hvyslr_2", (ab, e, b) => EnemyArchetypes.KitStun3(ab).Concat(KitDeepsea(ab, drown: true)).ToList());
            Add("enemy_1161_tidmag", (ab, e, b) => KitTidmag(ab));
            Add("enemy_1161_tidmag_2", (ab, e, b) => KitTidmag(ab));
            Add("enemy_1162_magmot", (ab, e, b) => KitTidmag(ab).Concat(new[]
            {
                EnemyArchetypes.DeathSpawn(Convert.ToString(KitShared.Get(ab.tS, "DeathRattle.enemy_key"),
                    System.Globalization.CultureInfo.InvariantCulture), 1),
            }).ToList());
            Add("enemy_1305_mhslim", EnemyArchetypes.KitEp("burn", "EpDamage.attack@ep_damage_ratio"));
            Add("enemy_1305_mhslim_2", EnemyArchetypes.KitEp("burn", "EpDamage.attack@ep_damage_ratio"));
            Add("enemy_2021_syfish", EnemyArchetypes.KitEp("erosion", "EpDamage.attack@ep_damage_ratio"));
            Add("enemy_2025_syufo", (ab, e, b) => KitSyufo(ab));
            Add("enemy_1229_darmy", EnemyArchetypes.KitEp("apoptosis", "epdamage.attack@ep_damage_ratio"));
            Add("enemy_1229_darmy_2", EnemyArchetypes.KitEp("apoptosis", "epdamage.attack@ep_damage_ratio"));
            Add("enemy_1275_dwlock_2", (ab, e, b) => KitDeathEye(ab, e));
            Add("enemy_1439_dslntf", (ab, e, b) => KitNucleus(ab));
            Add("enemy_1439_dslntf_2", (ab, e, b) => KitNucleus(ab));
            Add("enemy_9007_acelem", (ab, e, b) => KitParasite(ab));
            Add("enemy_10065_ftzlc", (ab, e, b) => KitIgnitable(ab));
            Add("enemy_10067_ftsjc", (ab, e, b) => KitFlameVine(ab));
        }
    }
}
