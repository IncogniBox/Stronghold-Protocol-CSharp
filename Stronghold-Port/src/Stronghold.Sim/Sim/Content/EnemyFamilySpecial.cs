// Stronghold.Sim / Content/EnemyFamilySpecial.cs
//
// 逐行移植自原工程 server/sim/content/enemies/special.js（SPECIAL 特异家族）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyFamilySpecial
    {
        const double CHIMERA_AURA_RADIUS = 1.2, CHIMERA_AURA_EVERY = 0.5;
        const double CANNON_EVERY = 0.5, CANNON_SHOTS = 10;
        static readonly string[] CANNON_IMMUNE = { "stun", "freeze", "cold", "levitate", "sleep" };
        const double TORTURER_RADIUS = 1;
        const double BARREL_RADIUS = 1.5;
        const double PARROT_CHILL_STUN = 0.05;
        const double RUSH_LISTEN = 0.1;
        const double CATAPULT_SPLASH = 1.5;
        const string CATAPULT_STONE = "catapult:stone";
        const double PLUGIN_TIMES_MAX = PluginLimits.PLUGIN_TIMES_MAX;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static double Tv(EnemyAbilities ab, string k, double d = 0) => EnemyContent.T(ab, k) ?? d;

        static List<EnemyAbility> InfectionArts()
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    hitOut = (ctx, b, e, a, ab) =>
                    {
                        var c = (HitCtx)ctx;
                        if (c.dmg != null && c.dmg.isAttack && EnemyContent.OnTerrain(b, e, "infection")) c.dmg.type = "arts";
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitChimera(EnemyAbilities ab)
        {
            double dmg = Tv(ab, "OrigAura.damage"), spr = Tv(ab, "OrigAura.sp_recover_ratio");
            var ability = new EnemyAbility();
            void Activate(Battle b, Unit e, EnemyAbility a)
            {
                if (a.on || !EnemyContent.OnTerrain(b, e, "infection")) return;
                a.on = true;
                EnemyContent.AbOf(b, e).atkType = "arts";
                ab.sk.TryGetValue("triggerAnim", out var ta);
                EnemyContent.CastSlot(b, e, ta);
                b.Fx("telegraph", M("x", e.x, "y", e.y, "r", CHIMERA_AURA_RADIUS, "kind", "chimera", "id", (double)e.id));
            }
            ability.hitOut = (ctx, b, e, a, ab2) =>
            {
                var c = (HitCtx)ctx;
                if (c.dmg != null && c.dmg.isAttack && !a.on)
                {
                    Activate(b, e, a);
                    if (a.on) c.dmg.type = "arts";
                }
                return null;
            };
            ability.iv = 0.25;
            ability.tick = (b, e, a, dt) =>
            {
                Activate(b, e, a);
                if (!a.on) return null;
                a.acc += 0.25;
                bool pulse = a.acc >= CHIMERA_AURA_EVERY - 1e-9;
                if (pulse) a.acc -= CHIMERA_AURA_EVERY;
                foreach (var u in b.AlliesInRadius(e.x, e.y, CHIMERA_AURA_RADIUS))
                {
                    EnemyContent.AuraBuff(b, u, "ab:originium", 0.25,
                        new Dictionary<string, double>(StringComparer.Ordinal) { ["spRecoveryMul"] = Math.Max(0, 1 + spr) }, null, true);
                    double last = u.mem.TryGetValue("chimeraAt", out var cv) ? Num(cv) : double.NegativeInfinity;
                    if (!pulse || !(dmg > 0) || b.time - last < CHIMERA_AURA_EVERY - 1e-6) continue;
                    u.mem["chimeraAt"] = b.time;
                    var d = Damage.PeriodicDamage(dmg);
                    d.tags = new List<string> { "dot", "pollution" };
                    b.DealDamage(e, u, d);
                }
                return null;
            };
            return new List<EnemyAbility> { ability };
        }

        static List<EnemyAbility> KitNazg(EnemyAbilities ab, Unit e0)
        {
            double r = Num(KitShared.Get(KitShared.Get(O(e0?.def, "raw"), "stats"), "rawRangeRadius"));
            if (r == 0) r = e0 != null && e0.@base.TryGetValue("rangeRadius", out var rr) && rr != 0 ? rr : 1.3;
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    before = (ctx, b, e, a, ab2) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        var l = EnemyContent.TargetsNear(b, e, r);
                        if (EnemyContent.OnTerrain(b, e, "infection"))
                            foreach (var u in b.Allies())
                                if (!l.Contains(u) && EnemyContent.OnTerrain(b, u, "infection") && Targeting.CanTargetAlly(e, u, true))
                                    l.Add(u);
                        if (l.Count > 0) c.targets = EnemyContent.ByPriority(e, l);
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitParrot(EnemyAbilities ab)
        {
            double down = Tv(ab, "Stun.duration");
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Float(),
                new EnemyAbility
                {
                    taken = (ctx, b, e, a, ab2) =>
                    {
                        if (a.ran || a.down) return null;
                        a.ran = true;
                        b.AddBuff(e, M("key", "ab:parrotRun", "duration", Tv(ab, "M0SpeedUp.duration"),
                            "mods", M("moveMul", Tv(ab, "M0SpeedUp.move_speed", 1))));
                        return null;
                    },
                    status = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        string status = KitShared.Get(c, "status") as string;
                        if (status == "freeze") { a.chill = true; return null; }
                        if (a.down || !(status == "stun" || status == "sleep" || status == "groundbind")) return null;
                        a.down = true;
                        EnemyArchetypes.SetFloat(b, e, false);
                        b.RemoveBuff(e, "ab:parrotRun");
                        b.AddBuff(e, M("key", "ab:parrotDown", "flags", M("unblockable", true), "persist", true));
                        if (down > 0) b.ApplyStatus(e, "stun", new StatusOpts { duration = down, source = null });
                        b.Fx("phase", M("x", e.x, "y", e.y, "id", (double)e.id, "kind", "grounded"));
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        if (a.chill && !(e.s.flags.TryGetValue("freeze", out var fz) && fz))
                        {
                            a.chill = false;
                            b.ApplyStatus(e, "stun", new StatusOpts { duration = PARROT_CHILL_STUN, source = null });
                        }
                        if (a.down && !(e.s.flags.TryGetValue("stun", out var st) && st)
                            && !(e.s.flags.TryGetValue("groundbind", out var gb) && gb))
                        {
                            a.down = false;
                            b.RemoveBuff(e, "ab:parrotDown");
                            b.RemoveBuff(e, "ab:parrotRun");
                            EnemyArchetypes.SetFloat(b, e, true);
                            b.Fx("phase", M("x", e.x, "y", e.y, "id", (double)e.id, "kind", "float"));
                        }
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitRush(EnemyAbilities ab)
        {
            double ms = Tv(ab, "rush.dlancer_t[trigger].move_speed");
            double iv = KitShared.StepOf("rush.dlancer_t[trigger].interval", Tv(ab, "rush.dlancer_t[trigger].interval", 0.5), 0.5);
            double max = Limits.BoundedCount(Tv(ab, "rush.dlancer_t[trigger].trig_cnt"),
                Limits.BbCap("rush.dlancer_t[trigger].trig_cnt"), 0);
            double scale = Tv(ab, "firstattack.atk_scale");
            bool Held(Unit e) => e.buffs.Any(x => x.status == "stun" || x.status == "bind");
            void Stop(Battle b, Unit e, EnemyAbility a)
            {
                a.on = false;
                a.n = 0;
                b.RemoveBuff(e, "ab:rush");
            }
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    iv = RUSH_LISTEN,
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        a.on = e.blockedBy == null && !Held(e);
                        a.n = 0;
                        a.tries = 0;
                        a.acc = 0;
                        return null;
                    },
                    tick = (b, e, a, dt) =>
                    {
                        if (Held(e)) { if (a.on) Stop(b, e, a); return null; }
                        if (!a.on)
                        {
                            if (e.blockedBy == null) { a.on = true; a.tries = 0; a.acc = 0; }
                            return null;
                        }
                        if (a.tries >= max || !(iv > 0)) return null;
                        a.acc += dt;
                        bool grew = false;
                        int guard = 0;
                        while (a.acc >= iv - 1e-9 && a.tries < max && guard++ < KitShared.STEP_PER_TICK)
                        {
                            a.acc -= iv;
                            a.tries++;
                            a.n++;
                            grew = true;
                        }
                        if (grew)
                            b.AddBuff(e, M("key", "ab:rush", "mods", M("moveMul", 1 + ms * a.n), "persist", true));
                        return null;
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!a.on) return null;
                        var t = c.target;
                        double amount = e.s.moveSpeed * scale;
                        Stop(b, e, a);
                        if (t != null && t.alive && amount > 0)
                            b.DealDamage(e, t, b.MakeDamage(M("amount", amount, "type", "phys", "canDodge", false,
                                "isSkill", true, "noSp", true, "tags", KitShared.Tags("enemyAbility", "rush"))));
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitFirstAoe(EnemyAbilities ab)
        {
            double scale = Tv(ab, "AOEAttack.atk_scale");
            return new List<EnemyAbility>
            {
                EnemyArchetypes.BlockWeight(3),
                new EnemyAbility
                {
                    before = (ctx, b, e, a, ab2) =>
                    {
                        if (!a.done && !a.cast)
                        {
                            a.cast = true;
                            ab.sk.TryGetValue("AOEAttack", out var s);
                            EnemyContent.CastSlot(b, e, s);
                        }
                        return null;
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (a.done) return null;
                        a.done = true;
                        var t = c.target;
                        b.Fx("explode", M("x", t.x, "y", t.y, "r", 1.0, "kind", "aoeAttack"));
                        foreach (var u in b.AlliesInRadius(t.x, t.y, 1))
                            if (!ReferenceEquals(u, t))
                                EnemyContent.Hurt(b, e, u, e.s.atk * scale, "phys", ignoreSelect: true, tags: new[] { "aoeAttack" });
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitDefDecay(EnemyAbilities ab)
        {
            double max = Tv(ab, "def_reduce.max_stack_cnt");
            double def = Tv(ab, "def_reduce.def");
            double res = Tv(ab, "def_reduce.magic_resistance");
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    taken = (ctx, b, e, a, ab2) =>
                    {
                        if (!(max > 0)) return null;
                        b.AddBuff(e, M("key", "ab:defDecay", "refresh", "stack", "stacks", 1.0, "maxStacks", max,
                            "persist", true, "mods", M("defFlat", def / max, "resFlat", res / max)));
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitExposeOnHit(EnemyAbilities ab)
        {
            double dur = Tv(ab, "Expose.weak[limit]");
            double scale = Tv(ab, "Expose.damage_scale", 1);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    taken = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var s = c.source;
                        if (s != null && s.side == "ally" && s.alive && s.kind != "device")
                            EnemyContent.Expose(b, s, dur, scale);
                        return null;
                    },
                },
            };
        }

        static bool CatapultInPlay(Unit e)
        {
            if (e != null && e.s.flags.TryGetValue("inPlay", out var ip) && ip) return true;
            foreach (var bf in e?.buffs ?? new List<Buff>())
                if (bf != null && (bf.key == "inPlay" || (bf.flags != null && bf.flags.TryGetValue("inPlay", out var f) && f)))
                    return true;
            return false;
        }

        static void CatapultSplash(Battle b, Unit e, double x, double y, double r, Unit skip)
        {
            if (!(r > 0)) return;
            foreach (var u in EnemyContent.AreaAllies(b, e, x, y, r))
            {
                if (ReferenceEquals(u, skip)) continue;
                b.DealDamage(e, u, b.MakeDamage(M("amount", e.s.atk, "type", "phys", "isAttack", true,
                    "isSplash", true, "tags", KitShared.Tags(CATAPULT_STONE))));
            }
        }

        static void CatapultStone(Battle b, Unit e, Dictionary<string, object> aim, double radius,
            bool forcePrimary, bool inPlay, double bound)
        {
            double x = Num(KitShared.Get(aim, "x")), y = Num(KitShared.Get(aim, "y"));
            var t = KitShared.Get(aim, "target") as Unit;
            if (inPlay)
            {
                if (t != null && t.alive) { x = t.x; y = t.y; aim["x"] = x; aim["y"] = y; }
                double span = bound > 0 ? bound : 0;
                x += (b.rng.Next() * 2 - 1) * span;
                y += (b.rng.Next() * 2 - 1) * span;
                CatapultSplash(b, e, x, y, radius, null);
                return;
            }
            if (t != null && t.alive) { x = t.x; y = t.y; aim["x"] = x; aim["y"] = y; }
            Unit skip = null;
            if (forcePrimary && t != null && t.alive && Targeting.CanTargetAlly(e, t, true))
            {
                b.DealDamage(e, t, b.MakeDamage(M("amount", e.s.atk, "type", "phys", "isAttack", true,
                    "tags", KitShared.Tags(CATAPULT_STONE))));
                skip = t;
            }
            CatapultSplash(b, e, x, y, radius, skip);
        }

        static void CatapultVolley(EnemyAbilities ab, Battle b, Unit e, Dictionary<string, object> aim)
        {
            double n = Math.Max(1, Math.Floor(Limits.BoundedCount(Tv(ab, "Attack.attack@times", 1), PLUGIN_TIMES_MAX, 1)));
            double interval = Tv(ab, "Attack.attack@hit_interval", 0.3);
            bool inPlay = CatapultInPlay(e);
            double radius = inPlay ? Tv(ab, "Attack.attack@projectile_range", 0.5) : CATAPULT_SPLASH;
            double bound = Tv(ab, "Attack.attack@offset_bound", 3);
            for (int i = 0; i < n; i++)
            {
                void Fire() => CatapultStone(b, e, aim, radius, true, inPlay, bound);
                if (i == 0 || !(interval > 0)) Fire();
                else b.After(interval * i, (bb2, __) => Fire());
            }
        }

        public static void Register(Dictionary<string, EnemyContent.EnemyKitBuilder> reg)
        {
            void Add(string key, EnemyContent.EnemyKitBuilder f) => reg[key] = f;

            Add("enemy_1045_hammer", (ab, e, b) => EnemyArchetypes.KitStun3(ab));
            Add("enemy_1045_hammer_2", (ab, e, b) => EnemyArchetypes.KitStun3(ab));
            Add("enemy_1116_liprr", EnemyArchetypes.KitPrisoner());
            Add("enemy_1116_liprr_2", EnemyArchetypes.KitPrisoner());
            Add("enemy_1118_lidbox_2", EnemyArchetypes.KitPrisoner());
            Add("enemy_1119_vofsd", EnemyArchetypes.KitPrisoner());
            Add("enemy_1121_lifbos", EnemyArchetypes.KitPrisoner(true));
            Add("enemy_1121_lifbos_2", EnemyArchetypes.KitPrisoner(true));
            Add("enemy_1072_dlancer", (ab, e, b) => KitRush(ab));
            Add("enemy_1320_wdrrl_2", (ab, e, b) => KitFirstAoe(ab));
            Add("enemy_1302_ymtro_2", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.BlockWeight(4), EnemyPassengers.PassengerBus(ab),
            });
            Add("enemy_1329_cbshld", (ab, e, b) => KitDefDecay(ab));
            Add("enemy_1329_cbshld_2", (ab, e, b) => KitDefDecay(ab));
            Add("enemy_1249_lysdb_2", (ab, e, b) => new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        EnemyContent.GrantHitShield(b2, e2, Tv(ab, "Shield.max_block_damage_cnt"));
                        return null;
                    },
                },
            });
            Add("enemy_1402_tgshd_2", (ab, e, b) => KitExposeOnHit(ab));
            Add("enemy_1081_sotisd", (ab, e, b) => new List<EnemyAbility> { EnemyArchetypes.Taunt(Tv(ab, "taunt.taunt_level")) });
            Add("enemy_1427_lrnazg", (ab, e, b) => KitNazg(ab, e));
            Add("enemy_1422_lrsldr", (ab, e, b) => InfectionArts());
            Add("enemy_1422_lrsldr_2", (ab, e, b) => InfectionArts());
            Add("enemy_1425_lrcmra", (ab, e, b) => KitChimera(ab));
            Add("enemy_1425_lrcmra_2", (ab, e, b) => KitChimera(ab));
            Add("enemy_1430_lrrook", (ab, e, b) => new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        a.r = Tv(ab, "takeDmg.range_radius", 1.7);
                        a.share = Tv(ab, "takeDmg.damage_scale");
                        EnemyContent.StOf(b2).chalices += 1;
                        return null;
                    },
                    death = (ctx, b2, e2, a, ab2) =>
                    {
                        var st = EnemyContent.StOf(b2);
                        st.chalices = Math.Max(0, st.chalices > 0 ? st.chalices - 1 : 0);
                        return null;
                    },
                },
            });
            Add("enemy_1025_reveng", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.LowHpBuff(0.5, new Dictionary<string, double>(StringComparer.Ordinal)
                {
                    ["atkPct"] = Tv(ab, "atkup.atk"),
                }),
            });
            Add("enemy_1021_bslime", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.DeathBoom(new EnemyArchetypes.DeathBoomOpts { scale = Tv(ab, "boom.atk_scale") }),
            });
            Add("enemy_1067_snslime", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.DeathBoom(new EnemyArchetypes.DeathBoomOpts
                {
                    scale = Tv(ab, "boom.atk_scale"),
                    r = Num(KitShared.Get(KitShared.Get(O(e?.def, "raw"), "stats"), "rawRangeRadius")) is double rr && rr != 0
                        ? rr : EnemyContent.BOOM_RADIUS,
                    statusKey = "cold", statusDur = Tv(ab, "boom.freeze"),
                }),
            });
            Add("enemy_1069_icebrk_2", (ab, e, b) => new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    hitOut = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (c.dmg != null && c.dmg.isAttack && c.target != null
                            && c.target.s.flags.TryGetValue("freeze", out var fz) && fz)
                            c.dmg.amount *= Tv(ab, "atkup.atk_scale", 1);
                        return null;
                    },
                },
            });
            Add("enemy_1026_aghost", (ab, e, b) => new List<EnemyAbility> { EnemyArchetypes.Unblockable() });
            Add("enemy_1062_rager_2", (ab, e, b) => new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    iv = 1,
                    tick = (b2, e2, a, dt) =>
                    {
                        double v = Tv(ab, "periodic_damage.damage");
                        if (v > 0) b2.DealDamage(null, e2, Damage.PeriodicDamage(v));
                        return null;
                    },
                },
            });
            Add("enemy_1183_mlasrt", (ab, e, b) =>
            {
                ab.sk.TryGetValue("PowerAttack", out var pw);
                return new List<EnemyAbility>
                {
                    EnemyArchetypes.Ep("erosion", Tv(ab, "EpDamage.attack@ep_damage_ratio")),
                    EnemyArchetypes.NthAttackPower(EnemyContent.NthOf(pw), Num(KitShared.Get(pw?.bb, "atk_scale"), 1), null, 0, pw),
                };
            });
            Add("enemy_1273_stmgun_2", (ab, e, b) => KitCannon(ab));
            Add("enemy_1364_spnaxe_2", (ab, e, b) => KitTorturer(ab));
            // 血珀：自缚 / 失衡免疫 / 不攻击 / 无法被阻挡；没有祭坛时每秒失去 Passive.hp_ratio 比例最大生命（真实流失）。
            Add("enemy_1367_dseed", (ab, e, b) => new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        if (e2.profile != null) e2.profile.noAttack = true;
                        b2.AddBuff(e2, M("key", "ab:dseed", "persist", true,
                            "flags", M("selfBound", true, "noMove", true, "unblockable", true, "noDisplace", true)));
                        return null;
                    },
                    iv = 1,
                    tick = (b2, e2, a, dt) =>
                    {
                        double r = Tv(ab, "Passive.hp_ratio");
                        if (r > 0) b2.LoseHp(e2, e2.s.maxHp * r);
                        return null;
                    },
                },
            });
            Add("enemy_1501_demonk", (ab, e, b) => new List<EnemyAbility> { EnemyArchetypes.MaxTargets(2) });
            Add("enemy_10018_sgrobh", (ab, e, b) => new List<EnemyAbility> { EnemyArchetypes.MaxTargets(2) });
            Add("enemy_2001_duckmi", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Unblockable(), EnemyArchetypes.RunWhenHit(Tv(ab, "run.attack@move_speed")),
            });
            Add("enemy_2001_duckmi_2", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Unblockable(), EnemyArchetypes.RunWhenHit(Tv(ab, "run.attack@move_speed")),
            });
            Add("enemy_10159_mntrjn", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Unblockable(), EnemyPassengers.PassengerBus(ab, true),
            });
            Add("enemy_2009_csaudc", EnemyArchetypes.KitEp("neural", "combat.attack@ep_damage_ratio"));
            Add("enemy_2010_csdcr", (ab, e, b) => KitCsdcr(ab));
            Add("enemy_10001_trslim", (ab, e, b) =>
            {
                ab.sk.TryGetValue("StartRun", out var s);
                var list = new List<EnemyAbility>();
                var sk = EnemyArchetypes.Skill(s, (bb2, e2, a) =>
                {
                    var bb = s?.bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    b.AddBuff(e2, M("key", "ab:run", "duration", Num(KitShared.Get(bb, "block_free_time")),
                        "mods", M("moveMul", 1 + Num(KitShared.Get(bb, "move_speed"))),
                        "flags", M("unblockable", true), "visible", true));
                }, cond: (bb2, e2, a) => e2.hpRatio < 0.5, sil: true);
                if (sk != null) list.Add(sk);
                return list;
            });
            Add("enemy_10027_vtsk", (ab, e, b) => KitVtsk(ab));
            Add("enemy_10044_wintun", (ab, e, b) => KitWintun(ab));
            Add("enemy_10045_parrot", (ab, e, b) => KitParrot(ab));
            Add("enemy_10087_hlchgr", (ab, e, b) => KitHlchgr(ab));
            Add("enemy_10094_crstf", EnemyArchetypes.KitEp("neural", "ep.ep_damage_ratio"));
            Add("enemy_10097_crshd", (ab, e, b) => new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    iv = 1,
                    tick = (b2, e2, a, dt) =>
                    {
                        if (e2.blockedBy != null)
                            EnemyContent.Elem(b2, e2, e2.blockedBy, "neural", e2.s.atk * Tv(ab, "block.ep_damage_ratio"));
                        return null;
                    },
                },
                EnemyArchetypes.FrontGuard(Tv(ab, "weakness.damage_resistance"), EnemyArchetypes.FaceCrshd),
            });
            Add("enemy_10098_crhro", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Ep("neural", Tv(ab, "inside.attack@ep_damage_ratio")),
                EnemyArchetypes.Reborn(new EnemyArchetypes.RebornOpts
                {
                    dur = Tv(ab, "reborn.duration"), invincible = Tv(ab, "reborn.invincible"),
                }),
            });
            Add("enemy_10099_crvln", EnemyArchetypes.KitEp("neural", "inside.attack@ep_damage_ratio"));
            Add("enemy_10116_ymgtop", (ab, e, b) => KitYmgtop(ab));
            Add("enemy_10118_ymgprc", (ab, e, b) =>
            {
                ab.sk.TryGetValue("PowerAttack", out var p);
                double scale = Num(KitShared.Get(p?.bb, "atk_scale"), 1);
                if (scale == 0) scale = 1;
                var pw = EnemyArchetypes.NthAttackPower(EnemyContent.NthOf(p), scale, null, 0, p);
                return new List<EnemyAbility>
                {
                    pw,
                    new EnemyAbility
                    {
                        dealt = (ctx, b2, e2, a, ab2) =>
                        {
                            var c = (DamagedCtx)ctx;
                            if (c.target == null) return null;
                            EnemyContent.Hurt(b2, e2, c.target, e2.s.atk * (pw.power ? scale : 1), "phys", isSkill: false);
                            return null;
                        },
                    },
                };
            });
            Add("enemy_10127_rkmbst_2", (ab, e, b) => new List<EnemyAbility>
            {
                EnemyArchetypes.Taunt(1),
                new EnemyAbility
                {
                    spawn = (ctx, b2, e2, a, ab2) =>
                    {
                        b2.AddBuff(e2, M("key", "ab:m0", "persist", true, "visible", true,
                            "mods", M("dmgTakenMul", 1 - Tv(ab, "M0Shield.damage_resistance"),
                                "aspd", Tv(ab, "M0Shield.attack_speed"))));
                        double sh = e2.s.maxHp * Tv(ab, "M0Shield.init_shield_hp_ratio");
                        if (sh > 0) b2.AddBuff(e2, M("key", "ab:m0barrier", "shield", sh, "persist", true));
                        return null;
                    },
                },
            });
            Add("enemy_10156_mncrer", (ab, e, b) => new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    death = (ctx, b2, e2, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) != "killed") return null;
                        double r = Tv(ab, "Boom.projectile_range", 1);
                        double amt = e2.s.atk * Tv(ab, "Boom.heal_scale");
                        b2.Fx("explode", M("x", e2.x, "y", e2.y, "r", r, "kind", "heal"));
                        foreach (var o in b2.EnemiesInRadius(e2.x, e2.y, r))
                            if (!ReferenceEquals(o, e2)) b2.Heal(e2, o, amt);
                        return null;
                    },
                },
            });
            Add("enemy_10162_mnctpt", (ab, e, b) => KitCatapult(ab));
        }

        static List<EnemyAbility> KitCsdcr(EnemyAbilities ab)
        {
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Ep("neural", Tv(ab, "attack.attack@ep_damage_ratio")),
                new EnemyAbility
                {
                    taken = (ctx, b, e, a, ab2) =>
                    {
                        a.n++;
                        double need = EnemyContent.T(ab, "AttackSpeedUp.stack_cnt") ?? double.PositiveInfinity;
                        if (a.n < need) return null;
                        a.n = 0;
                        b.Fx("telegraph", M("x", e.x, "y", e.y, "r", 99.0, "kind", "songOfWar", "id", (double)e.id));
                        foreach (var o in b.AliveEnemies())
                            b.AddBuff(o, M("key", "ab:songOfWar", "duration", Tv(ab, "AttackSpeedUp.duration"),
                                "refresh", "extend", "mods", M("aspd", Tv(ab, "AttackSpeedUp.attack_speed")), "visible", true));
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitCannon(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("Cannon", out var cannon);
            List<Unit> InRange(Battle b, Unit e)
                => EnemyContent.AllTargets(b, e)
                    .Where(a => DetMath.Hypot(a.x - e.x, a.y - e.y)
                                <= (e.@base.TryGetValue("rangeRadius", out var rr) ? rr : 0) + Constants.ALLY_COLLIDER_RADIUS + 1e-9)
                    .ToList();
            var list = new List<EnemyAbility>();
            var sk = EnemyArchetypes.Skill(cannon, (b, e, a) =>
            {
                var lockT = InRange(b, e).OrderByDescending(p => p.s.maxHp).FirstOrDefault();
                if (lockT == null) return;
                int r0 = (int)Math.Floor(lockT.y + 0.5), c0 = (int)Math.Floor(lockT.x + 0.5);
                double dur = CANNON_SHOTS * CANNON_EVERY;
                b.Fx("telegraph", M("x", (double)c0, "y", (double)r0, "r", 1.5, "dur", dur, "kind", "cannon"));
                b.AddBuff(e, M("key", "ab:cannon", "duration", dur, "flags", M("noDisplace", true)));
                var ab2 = EnemyContent.AbOf(b, e);
                var had = new HashSet<string>(ab2.immune ?? new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
                ab2.immune = new HashSet<string>(had.Concat(CANNON_IMMUNE), StringComparer.Ordinal);
                for (int i = 1; i <= CANNON_SHOTS; i++)
                {
                    int shot = i;
                    b.After(shot * CANNON_EVERY, (bb2, __) =>
                    {
                        if (!e.alive) return;
                        if (shot == CANNON_SHOTS) ab2.immune = had;
                        var t = b.Allies()
                            .Where(a => Targeting.AreaSelectable(e, a)
                                        && Math.Abs((int)Math.Floor(a.y + 0.5) - r0) <= 1
                                        && Math.Abs((int)Math.Floor(a.x + 0.5) - c0) <= 1)
                            .OrderByDescending(p => p.hpRatio).FirstOrDefault();
                        if (t != null)
                        {
                            b.Fx("explode", M("x", t.x, "y", t.y, "r", 0.5, "kind", "cannon"));
                            EnemyContent.Hurt(b, e, t, e.s.atk * Num(KitShared.Get(cannon?.bb, "atk_scale")), "arts");
                        }
                    }, e);
                }
            }, cond: (b, e, a) => InRange(b, e).Count > 0, atk: true, clip: 10, own: true);
            if (sk != null) list.Add(sk);
            return list;
        }

        static List<EnemyAbility> KitTorturer(EnemyAbilities ab)
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        string key = Convert.ToString(KitShared.Get(ab.tS, "Summon.enemy_key"),
                            System.Globalization.CultureInfo.InvariantCulture);
                        double n = Tv(ab, "Summon.cnt");
                        if ((KitShared.Get(c, "reason") as string) != "killed" || key == null || !(n > 0)) return null;
                        EnemyContent.SpawnChildren(b, e, key, n,
                            M("route", EnemyContent.StayRoute(e), "countInTotal", false, "mods", null));
                        return null;
                    },
                },
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) => { EnemyContent.WatchDeaths(b, e); return null; },
                    otherDeath = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var u = KitShared.Get(c, "unit") as Unit;
                        if (u == null || ReferenceEquals(u, e) || (KitShared.Get(c, "reason") as string) != "killed"
                            || DetMath.Hypot(u.x - e.x, u.y - e.y) > (EnemyContent.T(ab, "Attack.range_radius") ?? TORTURER_RADIUS) + 1e-9)
                            return null;
                        b.Heal(e, e, e.s.maxHp * Tv(ab, "Attack.hp_ratio"), new HealOpts { self = true });
                        b.AddBuff(e, M("key", "ab:torture", "refresh", "stack", "stacks", 1.0,
                            "maxStacks", Tv(ab, "Attack.max_stack_cnt", 1), "persist", true,
                            "mods", M("atkPct", Tv(ab, "Attack.atk"))));
                        return null;
                    },
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (c.dmg != null && c.dmg.isAttack && !ReferenceEquals(c.target, e.blockedBy))
                            c.dmg.amount *= Tv(ab, "Attack.attack@ranged_atk_scale", 1);
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitVtsk(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("Appear", out var ap);
            ab.sk.TryGetValue("MultiCombat", out var mc);
            var first = new EnemyAbility
            {
                spawn = (ctx, b, e, a, ab2) =>
                {
                    double n = Limits.BoundedCount(ap != null ? Num(KitShared.Get(ap.bb, "times")) : 0, PLUGIN_TIMES_MAX, 0);
                    b.After(0.5, (bb2, __) =>
                    {
                        if (!e.alive || !(n > 0)) return;
                        var lockT = EnemyContent.AllTargets(b, e).OrderByDescending(p => p.hp).FirstOrDefault();
                        if (lockT == null) return;
                        EnemyContent.CastSlot(b, e, ap);
                        b.Fx("telegraph", M("x", lockT.x, "y", lockT.y, "r", 1.0, "kind", "barrage", "id", (double)e.id));
                        for (int i = 0; i < n; i++)
                        {
                            var t = EnemyContent.AreaAlliesInTiles(b, e, lockT.tileR, lockT.tileC, "box", 1)
                                .OrderByDescending(p => p.hp).FirstOrDefault();
                            if (t != null) EnemyContent.Hurt(b, e, t, e.s.atk, "phys");
                        }
                    }, e);
                    return null;
                },
                hitOut = (ctx, b, e, a, ab2) =>
                {
                    var c = (HitCtx)ctx;
                    if (c.dmg != null && c.dmg.isAttack && !ReferenceEquals(c.target, e.blockedBy))
                        c.dmg.amount *= Tv(ab, "range.attack@atk_scale_range", 1);
                    return null;
                },
            };
            var list = new List<EnemyAbility> { first };
            if (mc != null)
                list.Add(new EnemyAbility
                {
                    cd = mc.cd, icd = mc.icd, sk = mc,
                    fire = (b, e, a) =>
                    {
                        EnemyContent.AbOf(b, e).multi = Limits.BoundedCount(Num(KitShared.Get(mc.bb, "times"), 1), PLUGIN_TIMES_MAX, 1);
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        var eab = EnemyContent.AbOf(b, e);
                        double m = eab.multi ?? 0;
                        if (!(m > 1)) return null;
                        eab.multi = 0;
                        for (int i = 1; i < m; i++)
                            if (c.target != null) EnemyContent.Hurt(b, e, c.target, e.s.atk, "phys");
                        return null;
                    },
                });
            return list;
        }

        static List<EnemyAbility> KitWintun(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("BlockedBoom", out var blocked);
            var s = blocked?.bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        b.AddBuff(e, M("key", "ab:barrel", "persist", true,
                            "mods", M("moveMul", Tv(ab, "1.move_speed", 1))));
                        return null;
                    },
                    before = (ctx, b, e, a, ab2) =>
                    {
                        if (!a.done) EnemyContent.CastSlot(b, e, blocked);
                        return null;
                    },
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!a.done && c.dmg != null && c.dmg.isAttack)
                            c.dmg.amount *= Num(KitShared.Get(s, "blockee_atk_scale"), 1);
                        return null;
                    },
                    attack = (ctx, b, e, a, ab2) =>
                    {
                        if (a.done) return null;
                        a.done = true;
                        b.RemoveBuff(e, "ab:barrel");
                        double x = e.x, y = e.y, life = Num(KitShared.Get(s, "fixed_duration"));
                        b.Fx("zone", M("x", x, "y", y, "r", BARREL_RADIUS, "dur", life, "kind", "barrel"));
                        double left = life;
                        Sched h = null;
                        h = b.Every(0.5, (bb2, __) =>
                        {
                            foreach (var o in b.EnemiesInRadius(x, y, BARREL_RADIUS))
                                EnemyContent.AuraBuff(b, o, "ab:barrelZone", 0.5,
                                    new Dictionary<string, double>(StringComparer.Ordinal)
                                    {
                                        ["aspd"] = Num(KitShared.Get(s, "attack_speed")),
                                        ["dodgePhys"] = Num(KitShared.Get(s, "prob")),
                                    });
                            left -= 0.5;
                            if (left <= 0) h.Cancel();
                        });
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitHlchgr(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("ForeverEnhance", out var fe);
            var s = fe?.bb ?? new Dictionary<string, object>(StringComparer.Ordinal);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    iv = Tv(ab, "SkillTrigger.interval", 6),
                    tick = (b, e, a, dt) =>
                    {
                        a.n++;
                        if (a.n > 5) return null;
                        EnemyContent.CastSlot(b, e, fe);
                        b.AddBuff(e, M("key", "ab:enhance", "refresh", "stack", "stacks", 1.0, "maxStacks", 5.0,
                            "persist", true,
                            "mods", M("moveFlat", Num(KitShared.Get(s, "move_speed_add")) * (e.@base.TryGetValue("moveSpeed", out var msv) ? msv : 0),
                                "atkPct", Num(KitShared.Get(s, "atk_add")))));
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitYmgtop(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("SwitchModeTrigger", out var sw);
            var spin = new EnemyAbility
            {
                sil = true,
                cd = sw != null ? sw.cd : 60,
                icd = sw != null ? sw.icd : 10,
                fire = (b, e, a) =>
                {
                    a.until = b.time + Tv(ab, "EndRotate.rotate_duration");
                    b.Fx("telegraph", M("x", e.x, "y", e.y, "r", 1.0, "kind", "spin", "id", (double)e.id));
                },
                iv = Tv(ab, "RotateDamage.interval", 1),
                tick = (b, e, a, dt) =>
                {
                    if (!(a.until > b.time) || (e.s.flags.TryGetValue("stun", out var st) && st)
                        || (e.s.flags.TryGetValue("sleep", out var sl) && sl)
                        || (e.s.flags.TryGetValue("disarm", out var di) && di)) return null;
                    foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, Tv(ab, "RotateDamage.attack@range_radius", 1)))
                        if (!u.isFlying)
                            EnemyContent.Hurt(b, e, u, e.s.atk * Tv(ab, "RotateDamage.attack@atk_scale", 1), "phys");
                    return null;
                },
            };
            var noAtk = new EnemyAbility
            {
                tick = (b, e, a, dt) =>
                {
                    if (e.profile != null) e.profile.noAttack = spin.until > b.time;
                    return null;
                },
            };
            var unbal = EnemyArchetypes.Unbalanced((b, e, a, tiles) =>
            {
                if (spin.until > b.time)
                {
                    spin.until = 0;
                    b.Fx("phase", M("x", e.x, "y", e.y, "id", (double)e.id, "kind", "spinStop"));
                }
            });
            return new List<EnemyAbility> { spin, noAtk, unbal };
        }

        static List<EnemyAbility> KitCatapult(EnemyAbilities ab)
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        if (e.profile != null) { e.profile.blockFree = true; e.profile.deferHit = true; }
                        return null;
                    },
                    before = (ctx, b, e, a, ab2) =>
                    {
                        var c = (BeforeAttackCtx)ctx;
                        if (e.profile != null) e.profile.deferHit = true;
                        var t = c.targets != null && c.targets.Count > 0 ? c.targets[0] : null;
                        if (t != null) e.mem["catapultAim"] = M("target", t, "x", t.x, "y", t.y);
                        else if (!(e.mem.TryGetValue("catapultAim", out var aim) && aim is Dictionary<string, object>))
                            e.mem["catapultAim"] = M("target", null, "x", e.x, "y", e.y);
                        return null;
                    },
                    attack = (ctx, b, e, a, ab2) =>
                    {
                        var aim = e.mem.TryGetValue("catapultAim", out var av) && av is Dictionary<string, object> ad
                            ? ad : M("target", null, "x", e.x, "y", e.y);
                        CatapultVolley(ab, b, e, aim);
                        return null;
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (c.dmg != null && c.dmg.tags != null && c.dmg.tags.Contains(CATAPULT_STONE)) return null;
                        return null;
                    },
                },
            };
        }
    }
}
