// Stronghold.Sim / Content/RegulationEnemies.cs
//
// 逐行移植自原工程 server/sim/content/enemies/regulation.js —— 规程·序列Ⅰ 的特殊敌人
// （CRITIC / REBORN 与新的抽取）。这些键只存在于规程数据，不并入默认 KITS，由
// EnemyContent.OnSpawn 在 KITS 未命中时回退到本表。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class RegulationEnemies
    {
        static double Num(object v, double d)
        {
            if (v is double x && !double.IsNaN(x) && !double.IsInfinity(x)) return x;
            if (v is string s && s.Trim().Length > 0 && double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p) && !double.IsNaN(p) && !double.IsInfinity(p))
                return p;
            return d;
        }
        static double Tv(EnemyAbilities ab, string key, double d = 0) => EnemyContent.T(ab, key) ?? d;
        static string Sv(Dictionary<string, object> map, string key)
        {
            var v = KitShared.Get(map, key);
            return v is string s && s.Length > 0 ? s : "";
        }
        static double Bb(EnemySkillSlot sk, string key, double d = 0) => Num(KitShared.Get(sk?.bb, key), d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        /// <summary>无冷却、按 sp 间隔触发（regulation.js spEvery）。</summary>
        static EnemyAbility SpEvery(EnemySkillSlot sk, EnemyFire fire, bool sil = false)
        {
            if (sk == null || !(sk.sp > 0)) return null;
            return new EnemyAbility
            {
                sk = sk,
                sil = sil,
                tick = (b, e, a, dt) =>
                {
                    if (!EnemyContent.CanCast(e, sil, b)) return null;
                    a.acc += dt;
                    if (a.acc + 1e-9 < sk.sp) return null;
                    a.acc = 0;
                    fire(b, e, a);
                    return null;
                },
            };
        }

        static EnemyAbility Timed(EnemySkillSlot sk, EnemyFire fire, bool sil = false)
        {
            if (sk == null || fire == null) return null;
            if (sk.sp > 0 && !(sk.cd > 0)) return SpEvery(sk, fire, sil);
            if (sk.cd > 0) return EnemyArchetypes.Skill(sk, fire, sil: sil);
            return null;
        }

        static void ReplaceLater(Battle b, Unit e, string key, double delay, double n = 1)
        {
            if (string.IsNullOrEmpty(key) || !(n > 0)) return;
            var pos = KitShared.L(e.y, e.x);
            var route = EnemyContent.RemainingRoute(e);
            void Spawn() => EnemyContent.SpawnChildren(b, e, key, n,
                KitShared.M("countInTotal", false, "pos", pos, "route", route));
            if (!(delay > 0)) { Spawn(); return; }
            // 保持空场直到替补到场（普通视觉计时器不延长战斗）。
            b.After(delay, (bb, __) => { Spawn(); }, null, null, true);
        }

        static Unit NearestAlly(Battle b, Unit src, Unit from, double range, HashSet<long> seen)
        {
            Unit best = null;
            double bd = range;
            foreach (var u in EnemyContent.AreaAllies(b, src, from.x, from.y, range))
            {
                if (u == null || seen.Contains(u.id)) continue;
                double d = DetMath.Hypot(u.x - from.x, u.y - from.y);
                if (d > range + 1e-9) continue;
                if (best == null || d < bd - 1e-9 || (Math.Abs(d - bd) <= 1e-9 && u.id < best.id)) { best = u; bd = d; }
            }
            return best;
        }

        // --- CRITIC --------------------------------------------------------------------------------------

        /// <summary>战线推进者：每次阻挡后的第一击 ×sheltr ×(1+atk)。PowerHit 不是冷却。</summary>
        static List<EnemyAbility> KitChghmr(EnemyAbilities ab)
        {
            double sheltr = Tv(ab, "DmgUp.sheltr_atk_scale", 2.5);
            double atk = Bb(ab.sk != null && ab.sk.TryGetValue("PowerHit", out var ph) ? ph : null, "atk", 0.8);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    blocked = (ctx, b, e, a, ab2) => { a.first = true; return null; },
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (!a.first || !c.dmg.isAttack) return null;
                        a.first = false;
                        c.dmg.mul *= sheltr * (1 + atk);
                        return null;
                    },
                },
            };
        }

        /// <summary>管乐家：未被阻挡时每秒 +atk；下一次攻击消耗层数并眩晕。</summary>
        static List<EnemyAbility> KitLtnclr(EnemyAbilities ab)
        {
            double flat = Tv(ab, "atkboostCore.atk", 30);
            double cap = Tv(ab, "atkboostCore.max_stack_count", 30);
            double stun = Tv(ab, "atkboostCore.attack@stun_duration", 10);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    tick = (b, e, a, dt) =>
                    {
                        if (e.blockedBy != null) return null;
                        a.acc += dt;
                        if (a.acc + 1e-9 < 1) return null;
                        a.acc -= 1;
                        a.n = Math.Min(cap, a.n + 1);
                        b.AddBuff(e, KitShared.M("key", "reg:boost", "persist", true, "refresh", "replace",
                            "mods", KitShared.M("atkFlat", flat * a.n)));
                        return null;
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!(a.n > 0)) return null;
                        if (stun > 0 && c.target != null && c.target.alive)
                            b.ApplyStatus(c.target, "stun", new StatusOpts { duration = stun, source = e });
                        a.n = 0;
                        b.RemoveBuff(e, "reg:boost");
                        return null;
                    },
                },
            };
        }

        /// <summary>“投石机”：第一击 ×scale，之后只近战。</summary>
        static List<EnemyAbility> KitWingnt(EnemyAbilities ab)
        {
            double scale = Tv(ab, "FirstAttack.attack@first_atk_scale", 1.5);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (a.done || !c.dmg.isAttack) return null;
                        a.done = true;
                        c.dmg.mul *= scale;
                        if (e.profile != null) e.profile.melee = true;
                        return null;
                    },
                },
            };
        }

        /// <summary>冰原卫法者：可被沉默的死亡爆炸（寒冷 / 冻结）；失衡自伤不可沉默。</summary>
        static List<EnemyAbility> KitKrgrg(EnemyAbilities ab)
        {
            double scale = Tv(ab, "boom.atk_scale", 1);
            double cold = Tv(ab, "boom.cold");
            double freeze = Tv(ab, "boom.freeze");
            double bleed = Tv(ab, "unbalanced_bleed.damage");
            double iv = Tv(ab, "unbalanced_bleed.interval", 0.066);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) != "killed") return null;
                        foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, EnemyContent.BOOM_RADIUS))
                        {
                            if (scale > 0) EnemyContent.Hurt(b, e, u, e.s.atk * scale, "arts");
                            if (!u.alive) continue;
                            if (cold > 0) b.ApplyStatus(u, "cold", new StatusOpts { duration = cold, source = e });
                            if (freeze > 0 && u.alive) b.ApplyStatus(u, "freeze", new StatusOpts { duration = freeze, source = e });
                        }
                        return null;
                    },
                },
                new EnemyAbility
                {
                    tick = (b, e, a, dt) =>
                    {
                        if (!(bleed > 0) || !(iv > 0) || !EnemyContent.UnbalancedNow(b, e)) return null;
                        a.acc += dt;
                        for (int n = 0; n < 4 && a.acc + 1e-9 >= iv && e.alive; n++)
                        {
                            a.acc -= iv;
                            b.LoseHp(e, bleed);
                        }
                        return null;
                    },
                },
            };
        }

        /// <summary>寻路者信使：一次爆头（手册弹药上限），之后近战。</summary>
        static List<EnemyAbility> KitMtrbty(EnemyAbilities ab)
        {
            double scale = Tv(ab, "shotbuff.attack@headshot_atk_scale", 1.5);
            double disarm = Tv(ab, "shotbuff.attack@headshot_disarmed_duration", 15);
            double sp = Tv(ab, "shotbuff.attack@headshot_sp", -1);
            double trap = Tv(ab, "shotbuff.attack@headshot_trapdamage", 5000);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (a.done || !c.dmg.isAttack) return null;
                        a.done = true;
                        c.dmg.mul *= scale;
                        if (e.profile != null) e.profile.melee = true;
                        return null;
                    },
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (a.first || c.target == null) return null;
                        a.first = true;
                        var u = c.target;
                        if (disarm > 0 && u.alive) b.ApplyStatus(u, "disarm", new StatusOpts { duration = disarm, source = e });
                        if (u.skill != null && sp != 0) u.skill.sp = Math.Max(0, u.skill.sp + sp);
                        if (trap > 0 && u.kind == "device" && u.alive) EnemyContent.Hurt(b, e, u, trap, "arts");
                        return null;
                    },
                },
            };
        }

        /// <summary>马特奥的近卫：沿同行 / 同列两次物理射击；未被阻挡时减伤。</summary>
        static List<EnemyAbility> KitBdguad(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("CrossBomb", out var sk);
            double dr = Tv(ab, "DmgResist.damage_resistance", 0.4);
            bool Line(Unit u, Unit e) => Math.Abs(u.y - e.y) < 0.5 || Math.Abs(u.x - e.x) < 0.5;
            return new List<EnemyAbility>
            {
                sk == null ? null : EnemyArchetypes.Skill(sk, (b, e, a) =>
                {
                    double range = Bb(sk, "projectile_range", 1.1);
                    int times = (int)Math.Max(1, Math.Min(4, Bb(sk, "times", 2)));
                    double scale = Bb(sk, "atk_scale", 0.5);
                    Unit best = null;
                    double bd = double.PositiveInfinity;
                    foreach (var u in b.Allies())
                    {
                        if (!u.alive || !Line(u, e)) continue;
                        double d = DetMath.Hypot(u.x - e.x, u.y - e.y);
                        if (d > range + 1e-9) continue;
                        if (best == null || d < bd || (Math.Abs(d - bd) <= 1e-9 && u.id < best.id)) { best = u; bd = d; }
                    }
                    if (best == null) return;
                    void Shot() { if (best.alive) EnemyContent.Hurt(b, e, best, e.s.atk * scale, "phys"); }
                    Shot();
                    for (int i = 1; i < times; i++) b.After(0.3 * i, (bb, __) => { Shot(); });
                }, cond: (b, e, a) =>
                {
                    double range = Bb(sk, "projectile_range", 1.1);
                    foreach (var u in b.Allies())
                    {
                        if (!u.alive || !Line(u, e)) continue;
                        if (DetMath.Hypot(u.x - e.x, u.y - e.y) <= range + 1e-9) return true;
                    }
                    return false;
                }, sil: true),
                new EnemyAbility
                {
                    hitIn = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        if (e.blockedBy != null) return null;
                        string ty = c.dmg != null ? c.dmg.type : null;
                        if (ty != "phys" && ty != "arts") return null;
                        c.dmg.mul *= Math.Max(0, 1 - dr);
                        return null;
                    },
                },
            };
        }

        /// <summary>魂灵法骸：冷却代替一枚环绕碎片（无场景道具拾取）。[ASSUMED]</summary>
        static List<EnemyAbility> KitLrmzrd(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("summonFireball", out var sk);
            double scale = Bb(sk, "atk_scale", 1);
            double maxN = Bb(sk, "max_projectile_count", 3);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    tick = (b, e, a, dt) =>
                    {
                        if (!(e.mem.TryGetValue("regFrags", out var fv) && fv is List<Frag> list) || list.Count == 0) return null;
                        var next = new List<Frag>();
                        for (int i = 0; i < list.Count; i++)
                        {
                            var f = list[i];
                            f.ang += 2 * dt;
                            double x = e.x + Math.Cos(f.ang) * 1;
                            double y = e.y + Math.Sin(f.ang) * 1;
                            bool spent = false;
                            foreach (var u in EnemyContent.AreaAllies(b, e, x, y, 0.4))
                            {
                                EnemyContent.Hurt(b, e, u, e.s.atk * f.scale, "arts");
                                spent = true;
                                break;
                            }
                            if (!spent) next.Add(f);
                        }
                        e.mem["regFrags"] = next;
                        return null;
                    },
                },
                Timed(sk, (b, e, a) =>
                {
                    if (!(e.mem.TryGetValue("regFrags", out var fv) && fv is List<Frag> list))
                        e.mem["regFrags"] = list = new List<Frag>();
                    if (list.Count >= maxN) return;
                    list.Add(new Frag { ang = list.Count * 2.094, scale = scale });
                }),
            };
        }

        sealed class Frag { public double ang, scale; }

        /// <summary>假想敌：丛生：每名目标第一次受伤翻倍，之后该目标无法被治疗。</summary>
        static List<EnemyAbility> KitAccrit(EnemyAbilities ab)
        {
            double scale = Tv(ab, "CriticalHit.damage_scale", 2);
            double dur = Tv(ab, "CriticalHit.duration", 5);
            var seen = new HashSet<long>();
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) => { seen.Clear(); return null; },
                    hitOut = (ctx, b, e, a, ab2) =>
                    {
                        var c = (HitCtx)ctx;
                        var t = c.target;
                        if (t == null || c.dmg == null || seen.Contains(t.id)) return null;
                        seen.Add(t.id);
                        c.dmg.mul *= scale;
                        if (dur > 0)
                            b.AddBuff(t, KitShared.M("key", "reg:crit", "duration", dur,
                                "flags", KitShared.M("healFree", true, "noHeal", true)));
                        return null;
                    },
                },
            };
        }

        // --- REBORN（死亡替补，不是 reborn() 原型，除 1104_3） ------------------------------------------

        static List<EnemyAbility> KitDeathrattle(EnemyAbilities ab)
        {
            string key = Sv(ab.tS, "deathrattle.enemy_key");
            double delay = Tv(ab, "deathrattle.delay", 1);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) == "killed") ReplaceLater(b, e, key, delay);
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitDthrowDeath(EnemyAbilities ab)
        {
            string key = Sv(ab.tS, "Attack.enemy_key");
            double delay = Tv(ab, "Attack.delay", 1);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) == "killed") ReplaceLater(b, e, key, delay);
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitSpnshdDeath(EnemyAbilities ab)
        {
            string key = Sv(ab.tS, "Summon.enemy_key");
            double count = Tv(ab, "Summon.cnt", 0);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) != "killed" || string.IsNullOrEmpty(key) || !(count > 0)) return null;
                        EnemyContent.SpawnChildren(b, e, key, count,
                            KitShared.M("route", EnemyContent.StayRoute(e), "countInTotal", false, "mods", null));
                        return null;
                    },
                },
            };
        }

        static void AuraOf(Battle b, Unit e, EnemyAbilities ab)
        {
            string key = Sv(ab.tS, "deathrattle.enemy_key");
            double step = Tv(ab, "aura.atk", 0);
            double cap = Tv(ab, "aura.max_valid_stack_cnt", 6);
            if (string.IsNullOrEmpty(key) || !(step > 0)) return;
            double n = 0;
            foreach (var o in b.AliveEnemies()) if (o.defId == key) n++;
            n = Math.Min(cap, n);
            if (n > 0)
                b.AddBuff(e, KitShared.M("key", "reg:lord", "duration", 0.35, "refresh", "replace",
                    "mods", KitShared.M("atkPct", step * n)));
            else b.RemoveBuff(e, "reg:lord");
        }

        static List<EnemyAbility> KitDklord(EnemyAbilities ab)
        {
            string key = Sv(ab.tS, "deathrattle.enemy_key");
            double delay = Tv(ab, "deathrattle.delay", 1);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    tick = (b, e, a, dt) => { AuraOf(b, e, ab); return null; },
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) == "killed") ReplaceLater(b, e, key, delay);
                        return null;
                    },
                },
            };
        }

        /// <summary>责罚者：spCost 3 即第 4 次攻击（nthOf）。范围眩晕。死亡立即替补。</summary>
        static List<EnemyAbility> KitDfat(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("StunAttack", out var sk);
            double n = EnemyContent.NthOf(sk);
            double dur = Bb(sk, "stun", 4);
            string key = Sv(ab.tS, "Attack.enemy_key");
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    attack = (ctx, b, e, a, ab2) =>
                    {
                        a.n += 1;
                        if (n > 0 && a.n % n != 0) return null;
                        if (!(dur > 0)) return null;
                        foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, EnemyContent.BOOM_RADIUS))
                            b.ApplyStatus(u, "stun", new StatusOpts { duration = dur, source = e });
                        return null;
                    },
                },
                new EnemyAbility
                {
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) == "killed") ReplaceLater(b, e, key, 0);
                        return null;
                    },
                },
            };
        }

        static List<EnemyAbility> KitDkmage(EnemyAbilities ab)
        {
            double ratio = Tv(ab, "epdamage.attack@ep_damage_ratio", 0);
            double jumps = Math.Max(0, Tv(ab, "epdamage.attack@max_target", 4) - 1);
            double scale = Tv(ab, "epdamage.attack@chain.atk_scale", 0.85);
            double range = Tv(ab, "epdamage.attack@projectile_range", 1.6);
            string key = Sv(ab.tS, "deathrattle.enemy_key");
            double delay = Tv(ab, "deathrattle.delay", 1);
            return new List<EnemyAbility>
            {
                ratio > 0 ? EnemyArchetypes.Ep("apoptosis", ratio) : null,
                new EnemyAbility
                {
                    dealt = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (!(jumps > 0) || c.target == null) return null;
                        var from = c.target;
                        var seen = new HashSet<long> { from.id };
                        double mul = scale;
                        for (int i = 0; i < jumps && i < 8; i++)
                        {
                            var nxt = NearestAlly(b, e, from, range, seen);
                            if (nxt == null) break;
                            seen.Add(nxt.id);
                            EnemyContent.Hurt(b, e, nxt, e.s.atk * mul, "arts");
                            if (ratio > 0) EnemyContent.Elem(b, e, nxt, "apoptosis", e.s.atk * ratio * mul);
                            mul *= scale;
                            from = nxt;
                        }
                        return null;
                    },
                },
                new EnemyAbility
                {
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) == "killed") ReplaceLater(b, e, key, delay);
                        return null;
                    },
                },
            };
        }

        /// <summary>饲育者：按权重死亡生成。move_speed 2 视为移速倍率 [ASSUMED]。</summary>
        static List<EnemyAbility> KitDsfull(EnemyAbilities ab)
        {
            double p1 = Tv(ab, "0.prob1", 0.2);
            double p2 = Tv(ab, "0.prob2", 0.5);
            double mul = Tv(ab, "0.move_speed", 2);
            double cnt = Tv(ab, "0.cnt", 1);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) != "killed") return null;
                        double r = b.rng.Next();
                        string key = Sv(ab.tS, "0.enemy_3");
                        if (r < p1) key = Sv(ab.tS, "0.enemy_1");
                        else if (r < p1 + p2) key = Sv(ab.tS, "0.enemy_2");
                        if (string.IsNullOrEmpty(key)) return null;
                        var pos = KitShared.L(e.y, e.x);
                        var route = EnemyContent.RemainingRoute(e);
                        var kids = EnemyContent.SpawnChildren(b, e, key, cnt,
                            KitShared.M("countInTotal", false, "pos", pos, "route", route));
                        foreach (var k in kids)
                            b.AddBuff(k, KitShared.M("key", "reg:fast", "persist", true, "mods", KitShared.M("moveMul", mul)));
                        return null;
                    },
                },
            };
        }

        /// <summary>“左手”泰特斯：reborn() 加可沉默的最高攻击力减攻。</summary>
        static List<EnemyAbility> KitLfkght(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("AtkDesWeaken", out var sk);
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Reborn(new EnemyArchetypes.RebornOpts { dur = Tv(ab, "reborn.duration", 5) }),
                Timed(sk, (b, e, a) =>
                {
                    Unit best = null;
                    foreach (var u in b.Allies())
                    {
                        if (!u.alive) continue;
                        if (best == null || u.s.atk > best.s.atk || (u.s.atk == best.s.atk && u.id < best.id)) best = u;
                    }
                    if (best == null) return;
                    b.AddBuff(best, KitShared.M("key", "reg:weaken", "duration", Bb(sk, "duration", 25),
                        "mods", KitShared.M("atkPct", Bb(sk, "atk", -0.5))));
                }, sil: true),
            };
        }

        static List<EnemyAbility> KitHarchn(EnemyAbilities ab)
        {
            string key = Sv(ab.tS, "deathrattle.enemy_key");
            double cnt = Tv(ab, "deathrattle.cnt", 4);
            double delay = Tv(ab, "deathrattle.delay", 0.2);
            ab.sk.TryGetValue("SummonToken", out var sk);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) == "killed") ReplaceLater(b, e, key, delay, cnt);
                        return null;
                    },
                },
                Timed(sk, (b, e, a) =>
                {
                    string k = Sv(sk != null ? sk.bs : null, "enemy_key");
                    if (string.IsNullOrEmpty(k)) k = key;
                    double n = Bb(sk, "cnt", 1);
                    var pos = KitShared.L(e.y, e.x);
                    var route = EnemyContent.RemainingRoute(e);
                    EnemyContent.SpawnChildren(b, e, k, n, KitShared.M("countInTotal", false, "pos", pos, "route", route));
                }, sil: true),
            };
        }

        /// <summary>寄生者：附近敌人被击倒时召唤大君之赐（不是自身死亡）。</summary>
        static List<EnemyAbility> KitAcpara(EnemyAbilities ab)
        {
            string key = Sv(ab.tS, "Aura.enemy_key");
            double radius = Tv(ab, "Aura.range_radius", 1.5);
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    sil = true,
                    spawn = (ctx, b, e, a, ab2) => { EnemyContent.WatchDeaths(b, e); return null; },
                    otherDeath = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        var v = KitShared.Get(c, "unit") as Unit;
                        if ((KitShared.Get(c, "reason") as string) != "killed" || v == null || ReferenceEquals(v, e)
                            || v.side != "enemy" || string.IsNullOrEmpty(key) || v.defId == key) return null;
                        if (DetMath.Hypot(v.x - e.x, v.y - e.y) > radius + 1e-9) return null;
                        EnemyContent.SpawnChildren(b, e, key, 1,
                            KitShared.M("countInTotal", false, "pos", KitShared.L(v.y, v.x), "route", EnemyContent.RemainingRoute(e)));
                        return null;
                    },
                },
            };
        }

        // --- 其他新抽取 ----------------------------------------------------------------------------------

        /// <summary>假想敌：影役：隐匿，并使范围内干员阻挡数 −1（共享 buff，不叠加）。</summary>
        static List<EnemyAbility> KitAcblk(EnemyAbilities ab)
        {
            double radius = Tv(ab, "Aura.range_radius", 1.8);
            double block = Tv(ab, "Aura.block_cnt", -1);
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Stealth(),
                new EnemyAbility
                {
                    tick = (b, e, a, dt) =>
                    {
                        foreach (var u in EnemyContent.AuraAllies(b, e, e.x, e.y, radius))
                        {
                            if (u.kind != "op") continue;
                            EnemyContent.AuraBuff(b, u, "reg:blockdown", 0.25,
                                new Dictionary<string, double> { ["blockCnt"] = block }, null, true);
                        }
                        return null;
                    },
                },
            };
        }

        /// <summary>假想敌：镜眼：折射，并沉默地对法术伤害来源降攻速。</summary>
        static List<EnemyAbility> KitAcrefm(EnemyAbilities ab)
        {
            double res = Tv(ab, "refracting.magic_resistance", 70);
            double aspd = Tv(ab, "refracting.attack_speed", -50);
            double dur = Tv(ab, "refracting.duration", 3);
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Refraction(res),
                new EnemyAbility
                {
                    sil = true,
                    taken = (ctx, b, e, a, ab2) =>
                    {
                        var c = (DamagedCtx)ctx;
                        if (c.dmg == null || c.dmg.type != "arts" || c.source == null || !c.source.alive) return null;
                        if (!(dur > 0)) return null;
                        b.AddBuff(c.source, KitShared.M("key", "reg:refslow", "duration", dur, "refresh", "replace",
                            "mods", KitShared.M("aspd", aspd)));
                        return null;
                    },
                },
            };
        }

        /// <summary>假想敌：镜波：折射，死亡时最近的 RES 最低敌人获得 RES。</summary>
        static List<EnemyAbility> KitAcrefd(EnemyAbilities ab)
        {
            double res = Tv(ab, "refracting.magic_resistance", 70);
            double radius = Tv(ab, "refracting.range_radius", 1.2);
            double bonus = Tv(ab, "refracting.acrefd[magic-resistance].magic_resistance", 10);
            return new List<EnemyAbility>
            {
                EnemyArchetypes.Refraction(res),
                new EnemyAbility
                {
                    sil = true,
                    death = (ctx, b, e, a, ab2) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if ((KitShared.Get(c, "reason") as string) != "killed" || !(bonus > 0)) return null;
                        Unit best = null;
                        foreach (var o in b.EnemiesInRadius(e.x, e.y, radius))
                        {
                            if (!o.alive || ReferenceEquals(o, e)) continue;
                            if (best == null || o.s.res < best.s.res || (o.s.res == best.s.res && o.id < best.id)) best = o;
                        }
                        if (best != null)
                            b.AddBuff(best, KitShared.M("key", "reg:res", "persist", true, "mods", KitShared.M("resFlat", bonus)));
                        return null;
                    },
                },
            };
        }

        /// <summary>“模拟宝藏”：随敌人记录生成时是人质；不攻击、不移动。</summary>
        static List<EnemyAbility> KitAchest()
        {
            return new List<EnemyAbility>
            {
                new EnemyAbility
                {
                    spawn = (ctx, b, e, a, ab2) =>
                    {
                        if (e.profile != null) e.profile.noAttack = true;
                        b.AddBuff(e, KitShared.M("key", "reg:hostage", "persist", true, "flags", KitShared.M("noMove", true)));
                        return null;
                    },
                },
            };
        }

        public static readonly Dictionary<string, EnemyContent.EnemyKitBuilder> KITS =
            new Dictionary<string, EnemyContent.EnemyKitBuilder>(StringComparer.Ordinal)
            {
                ["enemy_1406_chghmr"] = (ab, e, b) => KitChghmr(ab),
                ["enemy_1375_ltnclr"] = (ab, e, b) => KitLtnclr(ab),
                ["enemy_1375_ltnclr_2"] = (ab, e, b) => KitLtnclr(ab),
                ["enemy_1388_wingnt"] = (ab, e, b) => KitWingnt(ab),
                ["enemy_1388_wingnt_2"] = (ab, e, b) => KitWingnt(ab),
                ["enemy_1191_krgrg"] = (ab, e, b) => KitKrgrg(ab),
                ["enemy_1191_krgrg_2"] = (ab, e, b) => KitKrgrg(ab),
                ["enemy_1219_mtrbty"] = (ab, e, b) => KitMtrbty(ab),
                ["enemy_1409_bdguad_2"] = (ab, e, b) => KitBdguad(ab),
                ["enemy_1431_lrmzrd"] = (ab, e, b) => KitLrmzrd(ab),
                ["enemy_1431_lrmzrd_2"] = (ab, e, b) => KitLrmzrd(ab),
                ["enemy_9040_accrit"] = (ab, e, b) => KitAccrit(ab),
                ["enemy_1222_dpvt"] = (ab, e, b) => KitDeathrattle(ab),
                ["enemy_1222_dpvt_2"] = (ab, e, b) => KitDeathrattle(ab),
                ["enemy_1223_dmech"] = (ab, e, b) => KitDeathrattle(ab),
                ["enemy_1223_dmech_2"] = (ab, e, b) => KitDeathrattle(ab),
                ["enemy_1361_dthrow"] = (ab, e, b) => KitDthrowDeath(ab),
                ["enemy_1361_dthrow_2"] = (ab, e, b) => KitDthrowDeath(ab),
                ["enemy_1363_spnshd_2"] = (ab, e, b) => KitSpnshdDeath(ab),
                ["enemy_1226_dklord"] = (ab, e, b) => KitDklord(ab),
                ["enemy_1226_dklord_2"] = (ab, e, b) => KitDklord(ab),
                ["enemy_1362_dfat"] = (ab, e, b) => KitDfat(ab),
                ["enemy_1362_dfat_2"] = (ab, e, b) => KitDfat(ab),
                ["enemy_1225_dkmage"] = (ab, e, b) => KitDkmage(ab),
                ["enemy_1225_dkmage_2"] = (ab, e, b) => KitDkmage(ab),
                ["enemy_1437_dsfull"] = (ab, e, b) => KitDsfull(ab),
                ["enemy_1437_dsfull_2"] = (ab, e, b) => KitDsfull(ab),
                ["enemy_1104_lfkght_3"] = (ab, e, b) => KitLfkght(ab),
                ["enemy_1133_harchn"] = (ab, e, b) => KitHarchn(ab),
                ["enemy_1133_harchn_2"] = (ab, e, b) => KitHarchn(ab),
                ["enemy_9030_acpara"] = (ab, e, b) => KitAcpara(ab),
                ["enemy_9034_acblk"] = (ab, e, b) => KitAcblk(ab),
                ["enemy_9039_acrefm"] = (ab, e, b) => KitAcrefm(ab),
                ["enemy_9031_acrefd"] = (ab, e, b) => KitAcrefd(ab),
                ["enemy_9038_achest"] = (ab, e, b) => KitAchest(),
            };
    }
}
