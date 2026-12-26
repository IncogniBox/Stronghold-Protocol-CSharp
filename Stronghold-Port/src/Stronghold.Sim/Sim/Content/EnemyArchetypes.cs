// Stronghold.Sim / Content/EnemyArchetypes.cs
//
// 逐行移植自原工程 server/sim/content/enemies/archetypes.js：敌人 kit 的能力积木
// （隐匿 / 不可阻挡 / 频次 / 溅射攻击 / 死亡爆炸 / 折射 / 近地悬浮 / 囚犯 / 重生 / 正面减伤 / 失衡 /
//  法术屏障 / 余烬 / 石像 / 出血 / 污染秽蚀 / 伤害区域 / 冷却技能 / 闪现）与按原型复用的 kit 构造器。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class EnemyArchetypes
    {
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);

        // ---- 隐匿 ----

        /// <summary>隐匿：永久隐身；被阻挡时解除，阻挡结束后按其恢复时间再隐。</summary>
        public static EnemyAbility Stealth() => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) =>
            {
                double? n = EnemyContent.STEALTH_RESTORE_BY_KEY.TryGetValue(ab.key ?? "", out var v) ? v : (double?)null;
                if (Equals(e.tag, "duck") && (n ?? Constants.STEALTH_RESTORE) < EnemyContent.DUCK_STEALTH_RESTORE)
                    n = EnemyContent.DUCK_STEALTH_RESTORE;
                b.AddBuff(e, M("key", "ab:stealth", "flags", M("stealth", true), "persist", true,
                    "data", n != null ? M("stealthRestore", n.Value) : M()));
                return null;
            },
        };

        /// <summary>无法被阻挡。</summary>
        public static EnemyAbility Unblockable() => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) =>
            {
                b.AddBuff(e, M("key", "ab:unblockable", "flags", M("unblockable", true), "persist", true));
                return null;
            },
        };

        /// <summary>“受到伤害时开始奔跑，移动速度 +N%”。</summary>
        public static EnemyAbility RunWhenHit(double v) => new EnemyAbility
        {
            taken = (ctx, b, e, a, ab) =>
            {
                if (a.on || !(v > 0)) return null;
                a.on = true;
                b.AddBuff(e, M("key", "ab:duckRun", "persist", true, "mods", M("moveMul", 1 + v)));
                return null;
            },
        };

        /// <summary>频次：maxHp = 命中数 = 数据最大生命 × 出现倍率。</summary>
        public static EnemyAbility Times(bool artsOnly = false) => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) =>
            {
                double s = Num(KitShared.Get(e.mods, "supplyHpMul"));
                EnemyContent.SetHits(e, e.@base["maxHp"] / (!double.IsNaN(s) && !double.IsInfinity(s) && s > 0 ? s : 1));
                EnemyContent.HitCount(b, e, true, artsOnly);
                return null;
            },
        };

        /// <summary>“只能被阻挡数大于等于 N 的单位阻挡”。</summary>
        public static EnemyAbility BlockWeight(double n) => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) => { e.blockWeight = n; return null; },
        };

        public static EnemyAbility Taunt(double n) => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) =>
            {
                if (n != 0) b.AddBuff(e, M("key", "ab:taunt", "mods", M("taunt", n), "persist", true));
                return null;
            },
        };

        public static EnemyAbility MaxTargets(double n) => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) =>
            {
                if (n > 1 && e.profile != null) e.profile.maxTargets = n;
                return null;
            },
        };

        /// <summary>每次攻击命中附带元素伤害：ATK × ratio。</summary>
        public static EnemyAbility Ep(string el, double ratio, bool sil = false) => new EnemyAbility
        {
            sil = sil,
            dealt = (ctx, b, e, a, ab) =>
            {
                var c = (DamagedCtx)ctx;
                if (ratio > 0) EnemyContent.Elem(b, e, c.target, el, e.s.atk * ratio);
                return null;
            },
        };

        /// <summary>每次攻击命中附带状态。</summary>
        public static EnemyAbility OnHitStatus(string key, double dur, double? value = null) => new EnemyAbility
        {
            dealt = (ctx, b, e, a, ab) =>
            {
                var c = (DamagedCtx)ctx;
                if (dur > 0 && c.target != null)
                    b.ApplyStatus(c.target, key, new StatusOpts { duration = dur, source = e, value = value });
                return null;
            },
        };

        public sealed class SplashOpts
        {
            public double scale = 1, meleeScale = 1;
            public bool unblocked = true, noAir, dodge;
            public int tiles;
            public double radius;
            public string fxKind = "splash";
            public Action<Battle, Unit, Unit> onEach;
        }

        /// <summary>普通攻击会对目标周围溅射（中点 / 格子判定）。</summary>
        public static EnemyAbility SplashAttack(SplashOpts o = null)
        {
            o = o ?? new SplashOpts();
            return new EnemyAbility
            {
                before = (ctx, b, e, a, ab) =>
                {
                    a.splash = !o.unblocked || e.blockedBy == null;
                    if (e.profile != null) e.profile.atkScale = a.splash ? o.scale : o.meleeScale;
                    return null;
                },
                hitOut = (ctx, b, e, a, ab) =>
                {
                    var c = (HitCtx)ctx;
                    var t = c.target;
                    if (!a.splash || c.dmg == null || !c.dmg.isAttack || t == null) return null;
                    var fx = M("x", t.x, "y", t.y, "r", o.tiles > 0 ? o.tiles + 0.5 : o.radius, "kind", o.fxKind);
                    if (o.tiles > 0) fx["tiles"] = "box";
                    b.Fx("explode", fx);
                    var area = o.tiles > 0
                        ? EnemyContent.AreaAlliesInTiles(b, e, t.tileR, t.tileC, "box", o.tiles)
                        : EnemyContent.AreaAllies(b, e, t.x, t.y, o.radius);
                    foreach (var u in area)
                    {
                        if (ReferenceEquals(u, t) || (o.noAir && u.isFlying)) continue;
                        EnemyContent.Hurt(b, e, u, e.s.atk * o.scale, c.dmg.type,
                            canDodge: o.dodge, tags: new[] { "splash" });
                        if (o.onEach != null && u.alive) o.onEach(b, e, u);
                    }
                    return null;
                },
                dealt = (ctx, b, e, a, ab) =>
                {
                    var c = (DamagedCtx)ctx;
                    if (a.splash && o.onEach != null && c.target != null && c.target.alive) o.onEach(b, e, c.target);
                    return null;
                },
            };
        }

        /// <summary>敌人下个检查点前会经过的格（含自身格）。</summary>
        internal static HashSet<int> PathKeysAhead(Unit e)
        {
            var keys = new HashSet<int>
            {
                ((int)Math.Floor(e.y + 0.5)) * Constants.COLS + (int)Math.Floor(e.x + 0.5),
            };
            var R = e.route;
            if (R == null || R.pts == null) return keys;
            double x = e.x, y = e.y;
            for (int i = R.ptIdx; i < R.pts.Count; i++)
            {
                var p = R.pts[i];
                int n = Math.Max(1, (int)Math.Ceiling(DetMath.Hypot(p.x - x, p.y - y) * 4));
                for (int k = 1; k <= n; k++)
                    keys.Add(((int)Math.Floor(y + (p.y - y) * k / n + 0.5)) * Constants.COLS
                             + (int)Math.Floor(x + (p.x - x) * k / n + 0.5));
                x = p.x;
                y = p.y;
            }
            return keys;
        }

        /// <summary>“不会攻击飞行单位”。</summary>
        public static EnemyAbility NoAirTargets() => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) =>
            {
                if (e.profile != null) e.profile.canTarget = u => !u.isFlying;
                return null;
            },
        };

        /// <summary>抵抗 + 可选免疫。</summary>
        public static EnemyAbility Resist(IEnumerable<string> immune = null) => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) =>
            {
                double v = -(EnemyContent.T(ab, "Buff.one_minus_status_resistance") ?? -0.5);
                b.ApplyStatus(e, "resist", new StatusOpts { source = e, value = v > 0 ? Math.Min(1, v) : 0.5 });
                if (immune != null)
                {
                    ab.immune = ab.immune != null ? new HashSet<string>(ab.immune, StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);
                    foreach (var k in immune) ab.immune.Add(k);
                }
                return null;
            },
        };

        public static EnemyAbility ImmuneTo(params string[] keys) => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) =>
            {
                ab.immune = ab.immune != null ? new HashSet<string>(ab.immune, StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);
                foreach (var k in keys) ab.immune.Add(k);
                return null;
            },
        };

        /// <summary>每第 N 次攻击给目标上状态。</summary>
        public static EnemyAbility NthAttackStatus(double n, string key, double dur, bool sil = true, EnemySkillSlot s = null)
            => new EnemyAbility
            {
                sil = sil,
                spawn = (ctx, b, e, a, ab) => { a.n = 0; return null; },
                before = (ctx, b, e, a, ab) =>
                {
                    if (s != null && (a.n + 1) % n == 0) EnemyContent.CastSlot(b, e, s);
                    return null;
                },
                attack = (ctx, b, e, a, ab) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    a.n++;
                    if (a.n % n != 0) return null;
                    var targets = KitShared.Get(c, "targets") as List<Unit>;
                    var deployments = KitShared.Get(c, "targetDeployments") as Dictionary<Unit, int>;
                    foreach (var t in targets ?? new List<Unit>())
                    {
                        if (!t.alive || !(dur > 0)) continue;
                        if (deployments != null && (!deployments.TryGetValue(t, out var seq) || seq != t.deploySeq)) continue;
                        b.ApplyStatus(t, key, new StatusOpts { duration = dur, source = e });
                    }
                    return null;
                },
            };

        /// <summary>每第 N 次攻击 ×scale（可附带元素）。</summary>
        public static EnemyAbility NthAttackPower(double n, double scale, string el = null, double ratio = 0,
            EnemySkillSlot s = null) => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) => { a.n = 0; a.power = false; return null; },
            before = (ctx, b, e, a, ab) =>
            {
                a.power = (a.n + 1) % n == 0;
                if (a.power && s != null) EnemyContent.CastSlot(b, e, s);
                return null;
            },
            hitOut = (ctx, b, e, a, ab) =>
            {
                var c = (HitCtx)ctx;
                if (a.power && c.dmg != null && c.dmg.isAttack) c.dmg.amount *= scale;
                return null;
            },
            dealt = (ctx, b, e, a, ab) =>
            {
                var c = (DamagedCtx)ctx;
                if (a.power && el != null && ratio > 0) EnemyContent.Elem(b, e, c.target, el, e.s.atk * ratio);
                return null;
            },
            attack = (ctx, b, e, a, ab) => { a.n++; return null; },
        };

        /// <summary>半径内其他敌人的光环。</summary>
        public static EnemyAbility EnemyAura(double r, string key, Dictionary<string, double> mods, bool sil = true, double iv = 0.5)
            => new EnemyAbility
            {
                sil = sil, iv = iv,
                tick = (b, e, a, dt) =>
                {
                    foreach (var o in b.EnemiesInRadius(e.x, e.y, r))
                        if (!ReferenceEquals(o, e)) EnemyContent.AuraBuff(b, o, key, iv, mods);
                    return null;
                },
            };

        /// <summary>半径内己方的光环（含隐匿）。</summary>
        public static EnemyAbility AllyAura(double r, string key, Dictionary<string, double> mods, bool sil = true,
            double iv = 0.5, Dictionary<string, object> flags = null) => new EnemyAbility
        {
            sil = sil, iv = iv,
            tick = (b, e, a, dt) =>
            {
                foreach (var u in b.AlliesInRadius(e.x, e.y, r))
                    EnemyContent.AuraBuff(b, u, key, iv, mods, flags, true);
                return null;
            },
        };

        /// <summary>生命值首次低于比例时给自己上 buff。</summary>
        public static EnemyAbility LowHpBuff(double ratio, Dictionary<string, double> mods, string key = "ab:lowhp")
            => new EnemyAbility
            {
                taken = (ctx, b, e, a, ab) =>
                {
                    if (a.on || !(e.hpRatio < ratio)) return null;
                    a.on = true;
                    b.AddBuff(e, M("key", key, "mods", mods.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                        "persist", true, "visible", true));
                    return null;
                },
            };

        /// <summary>死亡生成（“被击倒后生成 N 个 <X>”）。</summary>
        public static EnemyAbility DeathSpawn(string key, double cnt, Dictionary<string, object> extra = null)
            => new EnemyAbility
            {
                death = (ctx, b, e, a, ab) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if ((KitShared.Get(c, "reason") as string) == "killed" && key != null && cnt > 0)
                        EnemyContent.SpawnChildren(b, e, key, cnt, extra);
                    return null;
                },
            };

        public sealed class DeathBoomOpts
        {
            public double scale;
            public string type = "phys";
            public double? r;
            public string statusKey;
            public double statusDur, statusValue;
            public bool sil = true, noAir = true;
            public Func<Unit, EnemyAbility, bool> cond;
        }

        /// <summary>死亡爆炸（区域选中；默认不可对空）。</summary>
        public static EnemyAbility DeathBoom(DeathBoomOpts o) => new EnemyAbility
        {
            sil = o.sil,
            death = (ctx, b, e, a, ab) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if ((KitShared.Get(c, "reason") as string) != "killed" || (o.cond != null && !o.cond(e, a))) return null;
                double atk = e.s.atk;
                double r = o.r ?? EnemyContent.BOOM_RADIUS;
                b.Fx("explode", M("x", e.x, "y", e.y, "r", r, "kind", "deathBoom", "id", (double)e.id));
                foreach (var u in EnemyContent.AreaAllies(b, e, e.x, e.y, r))
                {
                    if (o.noAir && u.isFlying) continue;
                    if (o.scale > 0) EnemyContent.Hurt(b, e, u, atk * o.scale, o.type);
                    if (o.statusKey != null && u.alive)
                        b.ApplyStatus(u, o.statusKey, new StatusOpts { duration = o.statusDur, source = e, value = o.statusValue });
                }
                return null;
            },
        };

        /// <summary>折射：未被沉默时 RES +res（可附带生命上限加成）。</summary>
        public static EnemyAbility Refraction(double res, double hpPct = 0) => new EnemyAbility
        {
            tick = (b, e, a, dt) =>
            {
                bool on = !(e.s.flags.TryGetValue("silence", out var sil) && sil);
                if (hpPct != 0 && !on && !a.hpLost)
                {
                    a.hpLost = true;
                    EnemyContent.SetForm(b, e, "stopped");
                }
                if (on == a.on) return null;
                a.on = on;
                if (on)
                    b.AddBuff(e, M("key", "ab:refraction",
                        "mods", hpPct != 0 && !a.hpLost
                            ? M("resFlat", res, "hpPct", hpPct)
                            : M("resFlat", res),
                        "persist", true, "visible", true));
                else b.RemoveBuff(e, "ab:refraction");
                return null;
            },
        };

        public const string FLOAT_KEY = "ab:float";

        public static void SetFloat(Battle b, Unit e, bool on)
        {
            if (on)
                b.AddBuff(e, M("key", FLOAT_KEY, "flags", M("unblockable", true, "float", true, "noDisplace", true), "persist", true));
            else b.RemoveBuff(e, FLOAT_KEY);
        }

        /// <summary>近地悬浮。</summary>
        public static EnemyAbility Float() => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) => { SetFloat(b, e, true); return null; },
        };

        /// <summary>“生命值首次降至一半以下时，在数秒内陷入恐惧”（恐惧 + 移速）。</summary>
        public static EnemyAbility SelfFear(EnemyAbilities ab) => new EnemyAbility
        {
            taken = (ctx, b, e, a, ab2) =>
            {
                if (a.done || !(e.hpRatio < 0.5)) return null;
                a.done = true;
                double fear = EnemyContent.T(ab, "SelfFear.fear") ?? 0;
                if (fear > 0) b.ApplyStatus(e, "fear", new StatusOpts { duration = fear, source = e });
                double ms = EnemyContent.T(ab, "SelfFear.move_speed") ?? 0;
                double sd = EnemyContent.T(ab, "SelfFear.speed_duration") ?? 0;
                if (ms > 0 && sd > 0)
                    b.AddBuff(e, M("key", "ab:fearRun", "duration", sd, "mods", M("moveMul", ms),
                        "flags", M("unblockable", true)));
                return null;
            },
        };

        /// <summary>囚犯（禁锢 → 警告 → 解放）。</summary>
        public static EnemyAbility Prisoner(EnemyAbilities ab, bool freeAll = false)
        {
            double Tv(string k) => EnemyContent.T(ab, k) ?? 0;
            double times = Math.Max(1, Math.Round(EnemyContent.T(ab, "confinement.times") ?? 4));
            var ability = new EnemyAbility();
            void Liberate(Battle b, Unit e, EnemyAbility a)
            {
                if (a.free || !e.alive) return;
                a.free = true;
                b.RemoveBuff(e, "ab:confined");
                b.AddBuff(e, M("key", "ab:liberty", "persist", true, "visible", true, "mods", M(
                    "atkPct", Tv("liberty.atk"), "defIgnorePct", Tv("liberty.def_penetrate"),
                    "resFlat", Tv("liberty.magic_resistance"), "hpRegen", Tv("liberty.hp_recovery_per_sec"))));
                EnemyContent.SetForm(b, e, "liberty", "liberate");
                if (freeAll && !EnemyContent.StOf(b).freedAll)
                {
                    // “第一次解放时同时解放全场敌人”
                    EnemyContent.StOf(b).freedAll = true;
                    foreach (var o in b.AliveEnemies())
                    {
                        var oab = o.mem.TryGetValue("ab", out var ov) ? ov as EnemyAbilities : null;
                        foreach (var x in oab?.list ?? new List<EnemyAbility>())
                            if (x != null && x != null && IsPrisoner(x) && !x.free) PrisonerLiberate(b, o, x, ab);
                    }
                }
            }
            ability.spawn = (ctx, b, e, a, ab2) =>
            {
                a.n = 0;
                a.free = false;
                b.AddBuff(e, M("key", "ab:confined", "persist", true, "visible", true,
                    "mods", M("aspd", Tv("confinement.attack_speed"), "defFlat", Tv("confinement.def"))));
                return null;
            };
            ability.before = (ctx, b, e, a, ab2) =>
            {
                if (a.free) return null;
                a.n++;
                if (a.n >= times) Liberate(b, e, a);
                else if (a.n == times - 1) EnemyContent.SetForm(b, e, "warning");
                return null;
            };
            ability.meta = M("liberate", (Action<Battle, Unit, EnemyAbility>)((b, e, a) => Liberate(b, e, a)));
            return ability;
        }

        static bool IsPrisoner(EnemyAbility a) => a.meta != null && a.meta.ContainsKey("liberate");

        static void PrisonerLiberate(Battle b, Unit e, EnemyAbility a, EnemyAbilities ab)
        {
            if (a.meta != null && a.meta.TryGetValue("liberate", out var f) && f is Action<Battle, Unit, EnemyAbility> act)
                act(b, e, a);
        }

        /// <summary>解放场上所有仍被禁锢的囚犯。</summary>
        public static void FreeAllPrisoners(Battle b)
        {
            foreach (var o in b.AliveEnemies())
            {
                var oab = o.mem.TryGetValue("ab", out var ov) ? ov as EnemyAbilities : null;
                foreach (var x in oab?.list ?? new List<EnemyAbility>())
                    if (x != null && IsPrisoner(x) && !x.free) PrisonerLiberate(b, o, x, oab);
            }
        }

        /// <summary>重生的清场：清掉干员 / 召唤物 / 装置给的 buff 与无来源状态。</summary>
        internal static void RebirthCleanse(Battle b, Unit e)
        {
            const string INFECTION_BUFF = "terrain:infection";
            foreach (var x in e.buffs.ToList())
            {
                if (x.persist) continue;
                if (x.source is Unit su && su.side == "enemy") continue;
                if (x.source != null || x.status != null || x.key == INFECTION_BUFF) b.RemoveBuff(e, x);
            }
        }

        internal static void RebirthCooldowns(Unit e)
        {
            var ab = e.mem.TryGetValue("ab", out var av) ? av as EnemyAbilities : null;
            foreach (var s in ab?.list ?? new List<EnemyAbility>())
                if (s != null && s.cd != null) s.left = s.icd ?? 0;
        }

        public sealed class RebornOpts
        {
            public double dur, hpRatio = 1, invincible;
            public bool invincibleUntargetable;
            public Action<Battle, Unit, EnemyAbility> onKo, during, onReborn;
            public string key = "ab:reborn";
        }

        /// <summary>“首次被击倒后重生 / 进入第二形态”。</summary>
        public static EnemyAbility Reborn(RebornOpts o)
        {
            void Finish(Battle b, Unit e, EnemyAbility a)
            {
                if (!e.alive || a.state != "reborn") return;
                a.state = "form2";
                b.RemoveBuff(e, o.key);
                if (e.profile != null) e.profile.noAttack = a.noAtk;
                if (o.onReborn != null) EnemyContent.Safe(b, e, () => { o.onReborn(b, e, a); return null; });
                e.hp = Math.Max(1, e.s.maxHp * Math.Max(0, Math.Min(1, o.hpRatio)));
                if (o.invincible > 0)
                    b.AddBuff(e, M("key", o.key + ":inv", "duration", o.invincible, "visible", true,
                        "flags", o.invincibleUntargetable
                            ? M("invulnerable", true, "untargetable", true)
                            : M("invulnerable", true)));
                if (e.route != null) e.route.pts = null;
                e.atkCd = 0;
                RebirthCooldowns(e);
                EnemyContent.SetForm(b, e, "form2", "revive", M("kind", "reborn"));
            }
            return new EnemyAbility
            {
                killed = (ctx, b, e, a, ab) =>
                {
                    if (a.state != null) return false;
                    a.state = "reborn";
                    a.t0 = b.time;
                    a.noAtk = e.profile != null && e.profile.noAttack;
                    e.unbalanceUntil = double.NegativeInfinity;
                    RebirthCleanse(b, e);
                    e.hp = Math.Min(1, e.s.maxHp);
                    if (o.onKo != null) EnemyContent.Safe(b, e, () => { o.onKo(b, e, a); return null; });
                    if (!(o.dur > 0)) { Finish(b, e, a); return true; }
                    if (e.profile != null) e.profile.noAttack = true;
                    b.AddBuff(e, M("key", o.key, "duration", o.dur, "visible", true, "persist", true,
                        "flags", M("invulnerable", true, "untargetable", true, "unblockable", true,
                            "noMove", true, "stun", true),
                        "onTick", o.during != null
                            ? (BuffHook)((buff, bobj, unit) => o.during((Battle)bobj, unit, a))
                            : null,
                        "onExpire", (BuffHook)((buff, bobj, unit) => Finish((Battle)bobj, unit, a))));
                    EnemyContent.SetForm(b, e, "reborn", "telegraph", M("r", 1.0, "dur", o.dur, "kind", "reborn"));
                    return true;
                },
            };
        }

        /// <summary>正面减伤：来自面朝一侧的物理 / 法术伤害 ×(1 − cut)。</summary>
        public static EnemyAbility FrontGuard(double cut, Action<Battle, Unit, EnemyAbility> face) => new EnemyAbility
        {
            spawn = (ctx, b, e, a, ab) => { a.facing = -1; a.px = e.x; return null; },
            tick = (b, e, a, dt) => { face?.Invoke(b, e, a); return null; },
            hitIn = (ctx, b, e, a, ab) =>
            {
                var c = (HitCtx)ctx;
                var s = c.source;
                string ty = c.dmg != null ? c.dmg.type : null;
                if (s == null || s.side != "ally" || (ty != "phys" && ty != "arts") || !(cut > 0)) return null;
                if ((s.x - e.x) * a.facing > 1e-6 && c.dmg != null) c.dmg.mul *= Math.Max(0, 1 - cut);
                return null;
            },
        };

        /// <summary>面朝行走方向（水平分量；站立时保持上一次）。</summary>
        public static readonly Action<Battle, Unit, EnemyAbility> FaceMove = (b, e, a) =>
        {
            double dx = e.x - a.px;
            if (Math.Abs(dx) > 1e-6) a.facing = dx > 0 ? 1 : -1;
            a.px = e.x;
        };

        /// <summary>
        /// 心虚设计师：挡它的单位在同列之外时正面朝那一侧，否则按行走（faceMove）。单位的 `dir` 与快照里只读的
        /// `face` 用同一个符号；同列的阻挡者保持上一次的符号（special.js faceCrshd）。
        /// </summary>
        public static readonly Action<Battle, Unit, EnemyAbility> FaceCrshd = (b, e, a) =>
        {
            var blk = e.blockedBy;
            double? sign = null;
            if (blk != null && blk.alive)
            {
                double dx = blk.x - e.x;
                if (Math.Abs(dx) > 1e-6) sign = dx > 0 ? 1 : -1;
            }
            else
            {
                double dx = e.x - a.px;
                if (Math.Abs(dx) > 1e-6) sign = dx > 0 ? 1 : -1;
            }
            if (sign.HasValue) a.facing = sign.Value;
            e.dir = Dir.Norm(a.facing, e.dir);   // JS `e.facing = a.facing`（setter → normDir）
            e.mem["publishFacing"] = true;
            a.px = e.x;
        };

        /// <summary>“始终面向我方干员数量较多的方向”。</summary>
        public static readonly Action<Battle, Unit, EnemyAbility> FaceCrowd = (b, e, a) =>
        {
            int l = 0, r = 0;
            foreach (var u in b.Allies())
            {
                if (u.kind != "op") continue;
                if (u.x > e.x + 1e-6) r++;
                else if (u.x < e.x - 1e-6) l++;
            }
            if (r != l) a.facing = r > l ? 1 : -1;
        };

        /// <summary>失衡检测：两个 tick 间超出自身路线速度的移动。</summary>
        public static EnemyAbility Unbalanced(Action<Battle, Unit, EnemyAbility, double> onMove) => new EnemyAbility
        {
            tick = (b, e, a, dt) =>
            {
                bool has = a.meta != null && a.meta.ContainsKey("px");
                double px = has ? Num(a.meta["px"]) : 0, py = has ? Num(a.meta["py"]) : 0;
                bool hid = a.meta != null && a.meta.ContainsKey("hid") && Json.Truthy(a.meta["hid"]);
                a.meta = a.meta ?? M();
                a.meta["px"] = e.x;
                a.meta["py"] = e.y;
                a.meta["hid"] = e.hidden;
                if (!has || hid || e.hidden) return null;
                double own = e.s.moveSpeed * Constants.MOVE_SCALE * dt * 1.5 + 1e-3;
                double extra = DetMath.Hypot(e.x - px, e.y - py) - own;
                a.lx = px;
                a.ly = py;
                if (extra > 0.05) onMove(b, e, a, extra);
                return null;
            },
        };

        /// <summary>法术屏障（吸收 amount 点法术伤害）。</summary>
        public static EnemyAbility ArtsBarrier(double amount, string key = "ab:artsBarrier",
            Dictionary<string, double> whileUp = null)
        {
            var ability = new EnemyAbility();
            void Refresh(Battle b, Unit e, EnemyAbility a)
            {
                a.left = amount;
                b.Fx("phase", M("x", e.x, "y", e.y, "id", (double)e.id, "kind", "artsBarrier", "value", amount));
                // 0.4：屏障挂在 buff 的 injury 伤判上（不再用能力的 hitIn/taken）。
                var buff = b.AddBuff(e, M("key", key, "persist", true, "visible", true,
                    "mods", whileUp == null ? null
                        : whileUp.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal)));
                if (buff == null) return;
                buff.injury = (BuffInjuryHook)((own, battleObj, ev) =>
                {
                    if (ev.type != "arts" || !(a.left > 0)) return;
                    var battle = battleObj as Battle;
                    double take = Math.Min(a.left.Value, ev.amount);
                    a.left -= take;
                    ev.amount -= take;
                    if (a.left > 1e-6) return;
                    a.left = 0;
                    battle.Fx("shieldBreak", M("x", e.x, "y", e.y, "id", (double)e.id));
                    // HP 变化类加成在破盾那一次之后才移除（即使后续效果闪掉了溢出）。
                    ev.defer?.Invoke(() => battle.RemoveBuff(e, ev.buff ?? own));
                });
            }
            ability.meta = M("refresh", (Action<Battle, Unit, EnemyAbility>)((b, e, a) => Refresh(b, e, a)));
            ability.spawn = (ctx, b, e, a, ab) => { if (amount > 0) Refresh(b, e, a); return null; };
            return ability;
        }

        public sealed class HuskOpts
        {
            public double hits, delay;
            public bool stealthy = true, unblock;
            public Action<Battle, Unit> onHusk;
            public string key = "ab:ember";
        }

        /// <summary>“被击倒时暂时变为…，一段时间后重生”（逐火余烬 / 再生傀儡）。</summary>
        public static EnemyAbility Husk(HuskOpts o)
        {
            void Revive(Battle b, Unit e, EnemyAbility a)
            {
                if (!e.alive || a.state != "husk") return;
                a.state = null;
                EnemyContent.HitCount(b, e, false);
                e.@base["maxHp"] = a.max;
                e.MarkDirty();
                _ = e.s;
                e.hp = e.s.maxHp;
                if (e.profile != null) e.profile.noAttack = a.noAtk;
                b.RemoveBuff(e, o.key);
                b.RemoveBuff(e, o.key + ":reborn");
                if (e.route != null) e.route.pts = null;
                e.atkCd = 0;
                EnemyContent.SetForm(b, e, "revived", "revive");
            }
            return new EnemyAbility
            {
                killed = (ctx, b, e, a, ab) =>
                {
                    // 1 s 重生期间的流失（绕过无敌）不能把它提前结束
                    if (a.state == "husk" && b.time < a.rebornUntil) { e.hp = e.s.maxHp; return true; }
                    if (a.state == "husk" || !(o.hits > 0) || !(o.delay > 0)) return false;
                    a.state = "husk";
                    a.rebornUntil = b.time + EnemyContent.HUSK_REBIRTH;
                    e.unbalanceUntil = double.NegativeInfinity;
                    a.noAtk = e.profile != null && e.profile.noAttack;
                    if (a.max == 0) a.max = e.@base["maxHp"];
                    RebirthCleanse(b, e);
                    if (e.profile != null) e.profile.noAttack = true;
                    e.lastAttackAt = double.NegativeInfinity;
                    EnemyContent.SetHits(e, o.hits);
                    EnemyContent.HitCount(b, e, true);
                    b.AddBuff(e, M("key", o.key, "visible", true, "persist", true,
                        "flags", o.stealthy
                            ? (o.unblock ? M("disarm", true, "stealth", true, "unblockable", true) : M("disarm", true, "stealth", true))
                            : (o.unblock ? M("disarm", true, "unblockable", true) : M("disarm", true))));
                    b.AddBuff(e, M("key", o.key + ":reborn", "duration", EnemyContent.HUSK_REBIRTH,
                        "flags", M("invulnerable", true, "untargetable", true, "unblockable", true,
                            "noMove", true, "noDisplace", true)));
                    b.Unblock(e);
                    if (e.route != null) e.route.pts = null;
                    EnemyContent.SetForm(b, e, "husk", "ember",
                        M("hits", o.hits, "dur", EnemyContent.HUSK_REBIRTH + o.delay));
                    b.After(EnemyContent.HUSK_REBIRTH, (bb, __) =>
                    {
                        if (e.alive && a.state == "husk")
                        {
                            RebirthCooldowns(e);
                            o.onHusk?.Invoke(bb, e);
                        }
                    }, e);
                    b.After(EnemyContent.HUSK_REBIRTH + o.delay, (bb, __) => Revive(bb, e, a), e);
                    return true;
                },
            };
        }

        /// <summary>守墓石像：首次击倒 → 瞬时重生为石像 → 飞行模式。</summary>
        public static EnemyAbility Statue(EnemyAbilities ab)
        {
            double dur = EnemyContent.T(ab, "stone.duration") ?? 0;
            return new EnemyAbility
            {
                spawn = (ctx, b, e, a, ab2) =>
                {
                    if (e.profile != null) e.profile.melee = true;
                    return null;
                },
                killed = (ctx, b, e, a, ab2) =>
                {
                    if (a.done || !(dur > 0)) return false;
                    a.done = true;
                    a.noAtk = e.profile != null && e.profile.noAttack;
                    RebirthCleanse(b, e);
                    RebirthCooldowns(e);
                    if (e.profile != null) e.profile.noAttack = true;
                    e.hp = e.s.maxHp;
                    ab2.immune = ab2.immune != null ? new HashSet<string>(ab2.immune, StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);
                    ab2.immune.Add("levitate");
                    EnemyContent.SetForm(b, e, "stone", "stone", M("dur", dur));
                    b.AddBuff(e, M("key", "ab:stone", "duration", dur, "visible", true,
                        "flags", M("noMove", true, "selfBound", true, "unblockable", true, "noDisplace", true),
                        "mods", M("defFlat", EnemyContent.T(ab, "stone.def") ?? 0,
                            "resFlat", EnemyContent.T(ab, "stone.magic_resistance") ?? 0),
                        "onExpire", (BuffHook)((buff, bobj, unit) =>
                        {
                            var battle = (Battle)bobj;
                            if (!unit.alive) return;
                            unit.motion = "FLY";
                            if (unit.profile != null)
                            {
                                unit.profile.noAttack = a.noAtk;
                                unit.profile.melee = false;
                                unit.profile.dmgType = "arts";
                                unit.profile.canTarget = u => !u.isFlying;
                            }
                            battle.AddBuff(unit, M("key", "ab:flight", "persist", true,
                                "flags", M("noDisplace", true)));
                            if (unit.route != null) unit.route.pts = null;
                            EnemyContent.SetForm(battle, unit, "fly", "revive", M("kind", "fly"));
                        })));
                    return true;
                },
            };
        }

        /// <summary>逐腐兽出血：每秒法术伤害，受到治疗时移除。</summary>
        public static EnemyAbility Bleed(EnemyAbilities ab)
        {
            double dmg = EnemyContent.T(ab, "Bleeding.attack@bleeding_damage") ?? 0;
            double dur = EnemyContent.T(ab, "Bleeding.attack@duration") ?? 0;
            return new EnemyAbility
            {
                dealt = (ctx, b, e, a, ab2) =>
                {
                    var c = (DamagedCtx)ctx;
                    if (!(dmg > 0 && dur > 0) || c.target == null) return null;
                    b.AddBuff(c.target, M("key", "ab:bleed", "duration", dur, "refresh", "replace", "interval", 1.0,
                        "visible", true,
                        "onTick", (BuffHook)((buff, bobj, unit) =>
                            b.DealDamage(e, unit, b.MakeDamage(M("amount", dmg, "type", "arts", "canDodge", false,
                                "ignoreSelect", true, "tags", KitShared.Tags("enemyAbility", "bleed")))))));
                    return null;
                },
            };
        }

        /// <summary>【污染秽蚀】：低地 / 高地每秒真实伤害（可对空、无视无法选择、同名不叠加）。</summary>
        public static Sched Pollution(Battle b, Unit src, double x, double y, double r, double life, double low, double high)
        {
            return EnemyContent.Zone(b, x, y, r, life,
                null,
                units =>
                {
                    foreach (var u in units)
                    {
                        double v = u.ground ? low : high;
                        double last = u.mem.TryGetValue("pollutedAt", out var pv) ? Num(pv) : double.NegativeInfinity;
                        if (!(v > 0) || b.time - last < EnemyContent.POLLUTION_INTERVAL - 1e-6) continue;
                        u.mem["pollutedAt"] = b.time;
                        EnemyContent.Hurt(b, src, u, v, "true", tags: new[] { "pollution" }, ignoreSelect: true);
                    }
                },
                EnemyContent.POLLUTION_INTERVAL, "pollution", src != null ? (double?)src.id : null);
        }

        /// <summary>伤害区域（区域选中；可带元素伤害）。</summary>
        public static Sched DmgZone(Battle b, Unit src, double x, double y, double r, double life, double iv,
            double amount, string type = "arts", string kind = "zone", string el = null, double elAmount = 0,
            bool noAir = false)
        {
            return EnemyContent.Zone(b, x, y, r, life,
                (zx, zy, zr) => EnemyContent.AreaAllies(b, src, zx, zy, zr)
                    .Where(u => !(noAir && u.isFlying)).ToList(),
                units =>
                {
                    foreach (var u in units)
                    {
                        EnemyContent.Hurt(b, src, u, amount, type, tags: new[] { kind });
                        if (el != null && elAmount > 0) EnemyContent.Elem(b, src, u, el, elAmount, false, new[] { kind });
                    }
                }, iv, kind);
        }

        /// <summary>带冷却的技能能力。atk/clip/own：攻击类技能占用普通攻击回合（enemies.js attackTurnSkill）。</summary>
        public static EnemyAbility Skill(EnemySkillSlot s, EnemyFire fire, EnemyCond cond = null, bool sil = false,
            double? cd = null, double? icd = null, string id = null,
            bool atk = false, double clip = 0, bool own = false, double? pr = null)
        {
            if (s == null && cd == null) return null;
            if (fire == null) return null;
            var a = new EnemyAbility
            {
                sil = sil,
                cd = cd ?? s?.cd ?? 0,
                icd = icd ?? s?.icd ?? 0,
                cond = cond,
                fire = fire,
                sk = s,
                meta = M("id", id),
                atk = atk,
                clip = clip,
                own = own,
                pr = pr,
            };
            return a;
        }

        /// <summary>沿路线闪现过阻挡者；返回起点（失败 null）。</summary>
        public static (double x, double y)? BlinkForward(Battle b, Unit e, double dist)
        {
            if (EnemyContent.UnbalancedNow(b, e)) return null;
            double fromX = e.x, fromY = e.y;
            var R = e.route;
            double left = dist;
            if (R != null && R.pts != null && R.ptIdx < R.pts.Count)
            {
                int i = R.ptIdx;
                while (left > 1e-9 && i < R.pts.Count)
                {
                    var p = R.pts[i];
                    double d = DetMath.Hypot(p.x - e.x, p.y - e.y);
                    if (d <= left) { e.x = p.x; e.y = p.y; left -= d; i++; }
                    else { EnemyContent.StepToward(e, p.x, p.y, left); left = 0; }
                }
            }
            else if (R != null && R.legs != null && R.legIdx < R.legs.Count && R.legs[R.legIdx] != null)
            {
                var L = R.legs[R.legIdx];
                EnemyContent.StepToward(e, L.c, L.r, dist);
            }
            // 不能停在墙里
            if (!b.grid.GroundPassable((int)Math.Floor(e.y + 0.5), (int)Math.Floor(e.x + 0.5)) && e.motion != "FLY")
            {
                e.x = fromX;
                e.y = fromY;
                return null;
            }
            b.AddBuff(e, M("key", "ab:blink", "duration", 1.0, "flags", M("invulnerable", true, "unblockable", true)));
            if (R != null) R.pts = null;
            b.Fx("blink", M("x", e.x, "y", e.y, "id", (double)e.id, "fx", fromX, "fy", fromY));
            return (fromX, fromY);
        }

        // ---- 按原型复用的 kit 构造器 ----

        public static EnemyContent.EnemyKitBuilder KitEp(string el, params string[] keys)
            => (ab, e, b) => new List<EnemyAbility> { Ep(el, EnemyContent.T(ab, keys) ?? 0) };

        public static EnemyContent.EnemyKitBuilder KitStealth() => (ab, e, b) => new List<EnemyAbility> { Stealth() };

        public static EnemyContent.EnemyKitBuilder KitTimes(bool artsOnly = false)
            => (ab, e, b) => new List<EnemyAbility> { Times(artsOnly), Unblockable() };

        public static List<EnemyAbility> KitRefraction(EnemyAbilities ab)
            => new List<EnemyAbility> { Refraction(EnemyContent.T(ab, "refracting.magic_resistance", "Refracting.magic_resistance") ?? 0) };

        public static EnemyContent.EnemyKitBuilder KitPrisoner(bool freeAll = false)
            => (ab, e, b) => new List<EnemyAbility> { Prisoner(ab, freeAll) };

        public static EnemyContent.EnemyKitBuilder KitDeathSpawn(params EnemyAbility[] extra)
            => (ab, e, b) =>
            {
                var list = new List<EnemyAbility>
                {
                    DeathSpawn(Convert.ToString(KitShared.Get(ab.tS, "DeadSpawn.enemy_key"),
                        System.Globalization.CultureInfo.InvariantCulture), EnemyContent.T(ab, "DeadSpawn.cnt") ?? 0),
                };
                list.AddRange(extra);
                return list;
            };

        public static List<EnemyAbility> KitStun3(EnemyAbilities ab)
        {
            ab.sk.TryGetValue("stuncombat", out var s);
            return new List<EnemyAbility>
            {
                NthAttackStatus(EnemyContent.NthOf(s), "stun", Num(KitShared.Get(s?.bb, "stun")), true, s),
            };
        }

        public static List<EnemyAbility> KitSelfFear(EnemyAbilities ab) => new List<EnemyAbility> { SelfFear(ab) };

        public static List<EnemyAbility> KitEmber(EnemyAbilities ab) => new List<EnemyAbility>
        {
            Husk(new HuskOpts
            {
                hits = EnemyContent.T(ab, "Revive[Trigger].prop_max_hp") ?? 0,
                delay = EnemyContent.T(ab, "Revive[Trigger].interval") ?? 0,
            }),
        };

        public static List<EnemyAbility> KitPolluted(EnemyAbilities ab) => new List<EnemyAbility>
        {
            new EnemyAbility
            {
                sil = true,
                death = (ctx, b, e, a, ab2) =>
                {
                    var c = (Dictionary<string, object>)ctx;
                    if ((KitShared.Get(c, "reason") as string) != "killed") return null;
                    Pollution(b, e, e.x, e.y,
                        EnemyContent.T(ab, "PollutedDie.projectile_range") ?? 1,
                        EnemyContent.T(ab, "PollutedDie.projectile_life_time") ?? 0,
                        EnemyContent.T(ab, "PollutedDie.polluted_damage_low") ?? 0,
                        EnemyContent.T(ab, "PollutedDie.polluted_damage_high") ?? 0);
                    return null;
                },
            },
        };
    }
}
