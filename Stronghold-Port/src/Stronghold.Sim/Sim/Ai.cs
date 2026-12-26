// Stronghold.Sim / Ai.cs
//
// 逐行移植自原工程 server/sim/ai.js（我方攻击循环、敌人路线/阻挡/攻击）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class PointD
    {
        public double x, y;
    }

    public sealed class Leg
    {
        public string t;      // move / wait / disappear / appear
        public int r, c;
        public double time;
        public bool final;
    }

    public sealed class Route
    {
        public List<Leg> legs = new List<Leg>();
        public int legIdx;
        public List<PointD> pts;
        public int ptIdx;
        public double[] suffix;
        public double? waitLeft;
        public int version;
        public double[] tail;
        public int tailVersion = -1;
        public double spawnX, spawnY;
    }

    public struct ProjectileHit
    {
        public Unit target;
        public double x, y;
    }

    public sealed class Projectile
    {
        public int id;
        public Unit fromUnit;
        public double? fromX, fromY;
        public Unit target;
        public double speed;
        public string visual;
        public Unit source;
        public bool hitDead;
        public Action<ProjectileHit> onHit;
        // ProjectileSystem 的飞行状态（projectiles.js）
        public double x, y, tx, ty;
        public double? toX, toY;
        public int tseq;
        public double age, maxAge;
        public object data;
        /// <summary>0.4 projectiles.js：变速资格（缺省 = 可见弹道），以及「可被拦截移除」的资格。</summary>
        public bool? speedChangeable, removable;
    }

    public sealed class ChainSpec
    {
        public double? count, radius, falloff, sluggish;
    }

    public sealed class HitStatusSpec
    {
        public string key;
        public double duration;
        public double? value;
    }

    public sealed class AttackInfo
    {
        public bool isSkill;
        public int index;
        public double attackId;
        public bool fortressMelee;
        public double energy;
    }

    public sealed class AttackHitCtx
    {
        public double dealt;
        public string kind;
        public bool isSplash, isChain;
        public Unit main;
        public double attackId;
        public bool isSkill;
    }

    public sealed class AfterHitCtx
    {
        public double dealt, x, y;
        public bool isSkill;
    }

    public sealed class SkillHitCtx
    {
        public IAiBattle battle;
        public Unit unit, target;
        public SkillRuntime skill;
        public Dictionary<string, object> bb;
        public double dealt, x, y;
        public string kind;
        public bool isSplash, isChain, isSkill;
        public Unit main;
        public double attackId;
    }

    public sealed class BoomerangCtx
    {
        public IAiBattle battle;
        public Unit unit;
        public UnitProfile profile;
        public Unit target;
        public double x, y, attackId;
        public bool isSkill;
        public Func<bool> home;
        public Func<double, double, Projectile> comeBack;
        public Func<Unit, double, double, object> hit;
    }

    public sealed class AttractData
    {
        public int r, c;
        public List<PointD> pts;
        public int i;
        public int ver;
        public double px, py;
    }

    /// <summary>ai.js 需要 Battle 提供的能力。</summary>
    public interface IAiBattle
    {
        double time { get; }
        Grid grid { get; }
        double Rng();
        List<Unit> allyUnits { get; }
        List<Unit> enemies { get; }
        bool HasHook(string name);
        object Emit(string name, object ctx);
        void Ev(List<object> parts);
        object Safe(Func<object> fn, string label, Unit unit);
        void Fx(string name, Dictionary<string, object> payload);
        /// <summary>battle.after（professions 的 afterHit / 余震里用到）。</summary>
        Sched After(double seconds, Action fn);
        double DealDamage(Unit source, Unit target, DamageInfo dmg);
        double Heal(Unit source, Unit target, double amount);
        void ApplyStatus(Unit target, string key, StatusOpts opts);
        void RemoveBuff(Unit target, Buff buff);
        List<Unit> InjuredAlliesInKeys(IEnumerable<int> keys, Unit healer, bool includeElement);
        List<Unit> EnemiesInKeys(IEnumerable<int> keys, Unit attacker, UnitProfile profile);
        List<Unit> BlockedTargets(Unit u, UnitProfile profile);
        List<Unit> AllyTargetsInKeys(IEnumerable<int> keys, Unit attacker);
        bool HasAllyTargets { get; }
        List<Unit> FoesInRadius(double x, double y, double r, bool aliveOnly);
        List<Unit> EnemiesInRadius(double x, double y, double r);
        List<Unit> AlliesInRadius(double x, double y, double r);
        bool IsAllyTarget(Unit u);
        bool CheckBlock(Unit e);
        void Unblock(Unit e);
        void SetHidden(Unit e, bool hidden);
        void CutAttackStand(Unit e);
        void StealthSwitch(Unit e);
        void Leak(Unit e);
        void RefreshRange(Unit u);
        bool RangeChanged(Unit u);
        Projectile AddProjectile(Projectile p);
        double NextAttackSeq();
        Dictionary<int, List<Unit>> attackCommit { get; set; }
        double fearSeq { get; set; }
    }

    public sealed class AttackOpts
    {
        public bool noAmmo;
    }

    public static class Ai
    {
        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        static bool Flag(Unit u, string k) => u != null && u.s.flags.TryGetValue(k, out var v) && v;
        static double JsRound(double v) => Math.Floor(v + 0.5);

        static double Num(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? Json.Num(v, 0) : 0;

        static bool DefBool(Unit e, string k)
            => e.def != null && e.def.TryGetValue(k, out var v) && Json.Truthy(v);

        static double TraitNum(Unit u, string k)
            => u.trait.TryGetValue(k, out var v) ? Json.Num(v, 0) : 0;

        static double ProjectileSpeed(string kind)
        {
            switch (kind)
            {
                case "arrow": return Constants.PROJECTILE_SPEEDS.arrow;
                case "bolt": return Constants.PROJECTILE_SPEEDS.bolt;
                case "bomb": return Constants.PROJECTILE_SPEEDS.bomb;
                case "lob": return Constants.PROJECTILE_SPEEDS.lob;
                case "orb": return Constants.PROJECTILE_SPEEDS.orb;
                case "drone": return Constants.PROJECTILE_SPEEDS.drone;
                case "enemy": return Constants.PROJECTILE_SPEEDS.enemy;
                case "boomerang": return Constants.PROJECTILE_SPEEDS.boomerang;
                case "droneBomb": return Constants.PROJECTILE_SPEEDS.droneBomb;
                default: return Constants.PROJECTILE_SPEED;
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // profiles

        /// <summary>我方的有效攻击档案（基础档案 + 运行中技能覆盖）。</summary>
        public static UnitProfile EffectiveProfile(Unit u)
        {
            var baseP = u.profile;
            var sk = u.skill;
            var ov = sk != null ? sk.AttackOverride() : null;
            var tg = sk != null ? sk.TargetingOverride() : null;
            if (ov == null && tg == null) return baseP;
            var p = baseP.Clone();
            p.isSkill = true;
            if (ov != null)
            {
                foreach (var kv in ov)
                {
                    if (kv.Key == "onHit") p.skillOnHit = kv.Value as Func<SkillHitCtx, object>;
                    else if (kv.Key == "onEachHit") p.skillOnEachHit = kv.Value as Func<SkillHitCtx, object>;
                    else if (kv.Key == "dmgMul" && kv.Value is double dm) p.skillDmgMul = dm;
                    else SetProfileField(p, kv.Key, kv.Value);
                }
                if (p.dmgType == "heal" && p.heal == null) p.heal = new HealInfo { mode = "single" };
                if (p.dmgType != null && p.dmgType != "heal" && !(ov.TryGetValue("heal", out var ovh) && Json.Truthy(ovh))) p.heal = null;
            }
            if (tg != null)
            {
                if (tg.maxTargets != null) p.maxTargets = Json.Num(tg.maxTargets, 0);
                if (tg.priority != null) p.priority = tg.priority as string;
                if (tg.allInRange != null) p.allInRange = Json.Truthy(tg.allInRange);
                if (tg.canHitFly != null) p.canHitFly = Json.Truthy(tg.canHitFly);
            }
            return p;
        }

        static void SetProfileField(UnitProfile p, string k, object v)
        {
            switch (k)
            {
                case "dmgType": p.dmgType = v as string; break;
                case "atkScale": p.atkScale = Json.Num(v, 1); break;
                case "healScale": p.healScale = Json.Num(v, 1); break;
                case "attack": p.attack = v as string; break;
                case "projectile": p.projectile = v as string; break;
                case "splashRadius": p.splashRadius = Json.Num(v, 0); break;
                case "splashScale": p.splashScale = Json.Num(v, 1); break;
                case "splashHitsFly": p.splashHitsFly = Json.Truthy(v); break;
                case "fortressMeleeSplash": p.fortressMeleeSplash = Json.Truthy(v); break;
                case "hits": p.hits = Json.Num(v, 1); break;
                case "hitDmgMul": p.hitDmgMul = Json.Num(v, 0); break;
                case "dmgMul":
                    p.dmgMul = v is Func<IAiBattle, Unit, Unit, double> df ? (object)df : Json.Num(v, 0);
                    break;
                case "funnelMul": p.funnelMul = v as Func<IAiBattle, Unit, Unit, double>; break;
                case "funnelBodyHits": p.funnelBodyHits = Json.Num(v, 0); break;
                case "maxTargets": p.maxTargets = Json.Num(v, 0); break;
                case "hitAllBlocked": p.hitAllBlocked = Json.Truthy(v); break;
                case "priority": p.priority = v as string; break;
                case "allInRange": p.allInRange = Json.Truthy(v); break;
                case "canHitFly": p.canHitFly = Json.Truthy(v); break;
                case "groundOnly": p.groundOnly = Json.Truthy(v); break;
                case "noAttack": p.noAttack = Json.Truthy(v); break;
                case "noAttackUnlessSkill": p.noAttackUnlessSkill = Json.Truthy(v); break;
                case "heal":
                    p.heal = v as HealInfo
                             ?? (v is Dictionary<string, object> hd ? Professions.HealInfoOf(hd)
                                 : (Json.Truthy(v) ? new HealInfo { mode = "single" } : null));
                    break;
                case "tags": p.tags = (v as List<object>)?.Select(x => x as string).Where(x => x != null).ToList(); break;
                case "chain": p.chain = v as ChainSpec; break;
                case "onHitStatus": p.onHitStatus = v as HitStatusSpec; break;
                case "onEachHit": p.onEachHit = v as Func<IAiBattle, Unit, Unit, AttackHitCtx, object>; break;
                case "afterHit": p.afterHit = v as Func<IAiBattle, Unit, Unit, AfterHitCtx, object>; break;
                case "afterAttack": p.afterAttack = v as Func<IAiBattle, Unit, List<Unit>, object>; break;
                case "canTarget": p.canTarget = v as Func<Unit, bool>; break;
                case "canAttack": p.canAttackFn = v as Func<IAiBattle, Unit, bool>; break;
                case "storeEnergy": p.storeEnergy = v as Func<IAiBattle, Unit, bool>; break;
                case "melee": p.melee = Json.Truthy(v); break;
                case "attackMoves": p.attackMoves = Json.Truthy(v); break;
                case "deferHit": p.deferHit = Json.Truthy(v); break;
                case "shot": p.shot = v as string; break;
                case "releaseEnergy": p.releaseEnergy = v as Func<IAiBattle, Unit, double>; break;
                case "boomerangOnward": p.boomerangOnward = v as Func<BoomerangCtx, bool>; break;
                case "hitsFn": p.hitsFn = v as Func<IAiBattle, Unit, AttackInfo, double>; break;
                // 其余与 UnitProfile 同名的键（JS 的 effectiveProfile 是逐键复制，这里补齐常用项）
                case "hitSleep": p.hitSleep = Json.Truthy(v); break;
                case "noHeal": p.noHeal = Json.Truthy(v); break;
                case "healThrough": p.healThrough = v as Func<Unit, Unit, bool>; break;
                case "dollHitsFly": p.dollHitsFly = Json.Truthy(v); break;
                case "blockFree": p.blockFree = Json.Truthy(v); break;
                case "rangeTiles": p.rangeTiles = Json.Truthy(v); break;
                case "skipEnemy": p.skipEnemy = v as Func<Unit, bool>; break;
                case "fortress": p.fortress = Json.Truthy(v); break;
                case "blockFly": p.blockFly = Json.Truthy(v); break;
                case "rangeAoe": p.rangeAoe = Json.Truthy(v); break;
                case "splashOthersOnly": p.splashOthersOnly = Json.Truthy(v); break;
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // ally attack loop

        public static double AttackCountdown(double cd, double dt)
        {
            double left = cd - dt;
            return left > 1e-9 ? left : 0;
        }

        public static void UpdateAlly(IAiBattle b, Unit u, double dt)
        {
            if (u.atkCd > 0 && u.canAct) u.atkCd = AttackCountdown(u.atkCd, dt);
            if (u.blocking.Count > 0) EnforceBlockCapacity(b, u);
            if (!u.canAct || u.profile == null) return;
            if (b.RangeChanged(u)) b.RefreshRange(u);
            var sk = u.skill;
            var prof = EffectiveProfile(u);
            if (prof.noAttack) return;
            if (prof.noAttackUnlessSkill && !(sk != null && sk.active)) return;
            if (Flag(u, "disarm")) return;
            if (u.atkCd > 0) return;
            if (prof.canAttackFn != null && !prof.canAttackFn(b, u))
            {
                if (prof.storeEnergy != null) { u.trait["hadTarget"] = false; StoreEnergy(b, u, prof); }
                return;
            }
            var targets = AcquireTargets(b, u, prof);
            if (targets.Count == 0 && sk != null && sk.triggerAllies && sk.OnAboutToAttack())
            {
                prof = EffectiveProfile(u);
                if (prof.noAttack || !u.alive) return;
                targets = AcquireTargets(b, u, prof);
            }
            else if (targets.Count == 0)
            {
                var committed = CommittedAttackTargets(b, u, prof);
                if (committed.Count > 0) targets = committed;
            }
            if (targets.Count == 0) { u.trait["hadTarget"] = false; StoreEnergy(b, u, prof); return; }
            u.trait["hadTarget"] = true;
            if (sk != null && sk.OnAboutToAttack())
            {
                prof = EffectiveProfile(u);
                if (prof.noAttack || !u.alive) return;
                targets = AcquireTargets(b, u, prof);
                if (targets.Count == 0) { StoreEnergy(b, u, prof); return; }
            }
            PerformAttack(b, u, prof, targets, null);
            u.atkCd = Math.Max(u.atkCd, u.s.interval);
        }

        static void StoreEnergy(IAiBattle b, Unit u, UnitProfile prof)
        {
            if (prof.storeEnergy != null && prof.storeEnergy(b, u)) u.atkCd = Math.Max(u.atkCd, u.s.interval);
        }

        /// <summary>超出阻挡容量时释放敌人（后阻挡的先放）。</summary>
        public static void EnforceBlockCapacity(IAiBattle b, Unit u)
        {
            double cap = u.alive && u.deployed ? u.s.blockCnt : 0;
            double used = 0;
            foreach (var e in u.blocking) used += e.blockWeight ?? 1;
            while (used > cap && u.blocking.Count > 0)
            {
                var e = u.blocking[u.blocking.Count - 1];
                u.blocking.RemoveAt(u.blocking.Count - 1);
                if (e.blockedBy == u) { e.blockedBy = null; b.StealthSwitch(e); }
                used -= e.blockWeight ?? 1;
            }
        }

        /// <summary>敌人移动前记录本帧冷却归零的我方目标。</summary>
        public static void NoteAttackCommit(IAiBattle b, double dt)
        {
            b.attackCommit = null;
            var allies = b.allyUnits;
            if (allies == null || allies.Count == 0) return;
            Dictionary<int, List<Unit>> map = null;
            for (int i = 0; i < allies.Count; i++)
            {
                var u = allies[i];
                if (!u.alive || !u.deployed || !u.canAct || u.profile == null) continue;
                if (Flag(u, "disarm")) continue;
                if (u.atkCd > dt + 1e-9) continue;
                if (u.atkCd <= 0 && u.trait.TryGetValue("hadTarget", out var ht) && ht is bool hb && !hb) continue;
                var prof = EffectiveProfile(u);
                if (prof.noAttack || (prof.noAttackUnlessSkill && !(u.skill != null && u.skill.active))) continue;
                if (prof.heal != null && prof.dmgType == "heal") continue;
                if (prof.allInRange || prof.rangeAoe) continue;
                if (prof.canAttackFn != null && !prof.canAttackFn(b, u)) continue;
                var targets = AcquireTargets(b, u, EffectiveProfile(u));
                if (targets.Count == 0) continue;
                (map ??= new Dictionary<int, List<Unit>>())[u.id] = targets.Where(t => t != null && t.alive).ToList();
            }
            b.attackCommit = map;
        }

        static List<Unit> CommittedAttackTargets(IAiBattle b, Unit u, UnitProfile prof)
        {
            var outp = new List<Unit>();
            if (prof == null || prof.rangeAoe || prof.allInRange || (prof.heal != null && prof.dmgType == "heal")) return outp;
            var map = b.attackCommit;
            if (map == null || !map.TryGetValue(u.id, out var raw) || raw == null || raw.Count == 0) return outp;
            foreach (var x in raw) if (x != null && Targeting.CanTargetEnemy(u, x, prof)) outp.Add(x);
            return outp;
        }

        /// <summary>为 `prof` 收集我方攻击目标。</summary>
        public static List<Unit> AcquireTargets(IAiBattle b, Unit u, UnitProfile prof)
        {
            var exclusive = prof.exclusiveTarget?.Invoke();
            if (exclusive != null && exclusive.alive && exclusive.deployed) return new List<Unit> { exclusive };
            if (prof.heal != null && prof.dmgType == "heal")
            {
                var cands = b.InjuredAlliesInKeys(u.rangeKeys, u, prof.heal != null && prof.heal.elementHealRatio != 0);
                if ((prof.heal.hpAtMost ?? 0) > 0) cands = cands.Where(a => a.hpRatio <= (prof.heal.hpAtMost ?? 0) + 1e-9).ToList();
                if (cands.Count == 0) return cands;
                int n = prof.heal.mode == "multi" ? Math.Max(1, (int)(prof.heal.count != 0 ? prof.heal.count : 3)) : 1;
                if (prof.maxTargets > n) n = (int)Math.Floor(prof.maxTargets);
                int take = n + Math.Max(0, (int)Math.Floor(u.s.maxTargets));
                return cands.Count > take ? cands.GetRange(0, take) : cands;
            }
            if (prof.fortress)
            {
                if (u.blocking.Count > 0)
                {
                    var t = u.blocking.Where(e => Targeting.CanTargetEnemy(u, e, new UnitProfile { canHitFly = false })).ToList();
                    prof._fortressMelee = true;
                    return t.Count > 1 ? t.GetRange(0, 1) : t;
                }
                prof._fortressMelee = false;
            }
            var cands2 = b.EnemiesInKeys(u.rangeKeys, u, prof);
            if (u.blocking.Count > 0)
                foreach (var e in b.BlockedTargets(u, prof)) if (!cands2.Contains(e)) cands2.Add(e);
            var extra = b.HasAllyTargets ? b.AllyTargetsInKeys(u.rangeKeys, u) : null;
            if (prof.fortress && cands2.Count == 0 && (extra == null || extra.Count == 0))
            {
                var here = new List<int> { u.tileR * Constants.COLS + u.tileC };
                var near = b.EnemiesInKeys(here, u, prof);
                if (near.Count == 0 && b.HasAllyTargets) near.AddRange(b.AllyTargetsInKeys(here, u));
                prof._fortressMelee = near.Count > 0;
                Targeting.SortEnemyTargets(b as ITargetingBattle, u, near, prof.priority);
                return near.Count > 1 ? near.GetRange(0, 1) : near;
            }
            if (extra != null && extra.Count > 0)
            {
                if (prof.allInRange) { var allr = new List<Unit>(cands2); allr.AddRange(extra); return allr; }
                Targeting.SortEnemyTargets(b as ITargetingBattle, u, cands2, prof.priority);
                var all = new List<Unit>(cands2);
                all.AddRange(extra);
                int n = TargetCount(u, prof);
                return n >= all.Count ? all : all.GetRange(0, n);
            }
            if (cands2.Count == 0) return cands2;
            if (prof.allInRange) return cands2;
            int nn = TargetCount(u, prof);
            Targeting.SortEnemyTargets(b as ITargetingBattle, u, cands2, prof.priority);
            return nn >= cands2.Count ? cands2 : cands2.GetRange(0, nn);
        }

        static int TargetCount(Unit u, UnitProfile prof)
        {
            double baseN = prof.hitAllBlocked ? Math.Max(1, Math.Floor(u.s.blockCnt)) : (prof.maxTargets != 0 ? prof.maxTargets : 1);
            return (int)Math.Max(1, Math.Floor(baseN + u.s.maxTargets));
        }

        /// <summary>执行一次攻击/治疗。</summary>
        public static void PerformAttack(IAiBattle b, Unit u, UnitProfile prof, List<Unit> targets, AttackOpts opts = null)
        {
            bool isSkill = prof.isSkill;
            if (b.HasHook("beforeAttack"))
            {
                var ctx = new BeforeAttackCtx { attacker = u, targets = targets, isSkill = isSkill, profile = prof };
                b.Emit("beforeAttack", ctx);
                targets = (ctx.targets ?? new List<Unit>()).Where(t => t != null && t.alive).ToList();
                if (targets.Count == 0 || !u.alive) return;
            }
            u.lastAttackAt = b.time;
            u.stats.attacks++;
            double attackId = b.NextAttackSeq();
            bool isHeal = prof.heal != null && prof.dmgType == "heal";
            if (!isHeal && u.side == "ally" && !(u.mem.TryGetValue("engaged", out var eng) && Json.Truthy(eng))
                && targets.Any(t => t != null && t.side == "enemy"))
            {
                u.mem["engaged"] = true;
                b.Ev(new List<object> { "engage", (double)u.id });
            }
            bool ranged = !prof._fortressMelee && prof.attack == "ranged" && !string.IsNullOrEmpty(prof.projectile)
                && prof.projectile != "none" && prof.projectile != "beam";
            string vis = prof._fortressMelee ? "none" : (prof.projectile ?? "none");
            double energy = !isHeal && prof.releaseEnergy != null ? prof.releaseEnergy(b, u) : 0;
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                b.Ev(new List<object> { "atk", (double)u.id, (double)t.id, vis });
                if (isHeal) { DoHeal(b, u, prof, t); continue; }
                var info = new AttackInfo
                {
                    isSkill = isSkill, index = i, attackId = attackId,
                    fortressMelee = prof._fortressMelee, energy = i == 0 ? energy : 0,
                };
                bool foe = t.side == "enemy" || b.IsAllyTarget(t);
                if (ranged && foe && prof.projectile == "boomerang")
                {
                    ThrowBoomerang(b, u, prof, t, info);
                }
                else if (ranged && foe)
                {
                    double speed = ProjectileSpeed(prof.projectile);
                    var tgt = t;
                    b.AddProjectile(new Projectile
                    {
                        fromUnit = u, target = t, speed = speed, visual = prof.projectile, source = u,
                        hitDead = prof.splashRadius > 0,
                        onHit = c => ResolveHit(b, u, prof, c.target, info, c.x, c.y),
                    });
                }
                else ResolveHit(b, u, prof, t, info, t.x, t.y);
            }
            if (b.HasHook("attack"))
                b.Emit("attack", new Dictionary<string, object>
                {
                    ["attacker"] = u, ["targets"] = targets, ["isSkill"] = isSkill,
                });
            if (u.skill != null) u.skill.OnAttackPerformed(targets, isSkill, opts != null && opts.noAmmo);
            if (prof.afterAttack != null) b.Safe(() => prof.afterAttack(b, u, targets), "profile.afterAttack", u);
        }

        static void ThrowBoomerang(IAiBattle b, Unit u, UnitProfile prof, Unit t, AttackInfo info)
        {
            double seq = u.deploySeq;
            u.trait["boomerangsOut"] = TraitNum(u, "boomerangsOut") + 1;
            bool Home() => u.alive && u.deployed && u.deploySeq == seq;
            bool sent = false;
            Projectile ComeBack(double x, double y)
            {
                if (sent || !Home()) return null;
                sent = true;
                return b.AddProjectile(new Projectile
                {
                    fromX = x, fromY = y, target = u, speed = Constants.BOOMERANG_RETURN_SPEED,
                    visual = "boomerangReturn", source = u, hitDead = true,
                    onHit = r =>
                    {
                        if (!Home() || !(TraitNum(u, "boomerangsOut") > 0)) return;
                        u.trait["boomerangsOut"] = TraitNum(u, "boomerangsOut") - 1;
                        if (b.HasHook("boomerangCaught"))
                            b.Emit("boomerangCaught", new Dictionary<string, object>
                            {
                                ["unit"] = u, ["attackId"] = info.attackId, ["isSkill"] = info.isSkill,
                                ["x"] = r.x, ["y"] = r.y,
                            });
                    },
                });
            }
            b.AddProjectile(new Projectile
            {
                fromUnit = u, target = t, speed = Constants.PROJECTILE_SPEEDS.boomerang, visual = "boomerang",
                source = u, hitDead = true,
                onHit = c =>
                {
                    if (c.target != null || prof.splashRadius > 0)
                        b.Safe(() => { ResolveHit(b, u, prof, c.target, info, c.x, c.y); return null; }, "boomerang.hit", u);
                    if (!Home()) return;
                    if (prof.boomerangOnward != null)
                    {
                        var ctx = new BoomerangCtx
                        {
                            battle = b, unit = u, profile = prof, target = c.target, x = c.x, y = c.y,
                            attackId = info.attackId, isSkill = info.isSkill, home = Home, comeBack = ComeBack,
                            hit = (tgt, hx, hy) => b.Safe(() => { ResolveHit(b, u, prof, tgt, info, hx, hy); return null; }, "boomerang.hit", u),
                        };
                        if (b.Safe(() => prof.boomerangOnward(ctx) ? (object)true : null, "boomerang.onward", u) is bool onw && onw) return;
                    }
                    ComeBack(c.x, c.y);
                },
            });
        }

        /// <summary>一次命中结算（弹道命中时调用）。target 可为 null（在死亡点溅射）。</summary>
        public static void ResolveHit(IAiBattle b, Unit u, UnitProfile prof, Unit target, AttackInfo info, double x, double y)
        {
            double atk = u.s.atk;
            double scale = (prof.atkScale ?? 1) * u.s.atkScaleMul;
            double dealtTotal = 0;
            string baseType = prof.dmgType == "heal" || prof.dmgType == "none" ? "phys" : prof.dmgType;
            double skillMul = prof.skillDmgMul;
            double attackId = info.attackId;
            Action<Unit, double, string> each = null;
            if (prof.onEachHit != null || prof.skillOnEachHit != null)
            {
                each = (victim, dealt, kind) =>
                {
                    var hc = new AttackHitCtx
                    {
                        dealt = dealt, kind = kind, isSplash = kind == "splash", isChain = kind == "chain",
                        main = target, attackId = attackId, isSkill = info.isSkill,
                    };
                    if (prof.onEachHit != null) b.Safe(() => prof.onEachHit(b, u, victim, hc), "profile.onEachHit", u);
                    if (prof.skillOnEachHit != null && u.skill != null)
                        b.Safe(() => prof.skillOnEachHit(new SkillHitCtx
                        {
                            battle = b, unit = u, target = victim, skill = u.skill, bb = u.skill.bb,
                            dealt = dealt, kind = kind, isSplash = hc.isSplash, isChain = hc.isChain,
                            main = target, attackId = attackId, isSkill = info.isSkill,
                        }), "skill.attack.onEachHit", u);
                };
            }
            if (target != null && target.alive)
            {
                double mulT = skillMul;
                if (prof.dmgMul != null)
                {
                    double m = prof.dmgMul is Func<IAiBattle, Unit, Unit, double> mf ? mf(b, u, target) : Json.Num(prof.dmgMul, 0);
                    if (Fin(m)) mulT *= m;
                }
                double funnelMul = prof.funnelMul != null ? prof.funnelMul(b, u, target) : 1;
                bool attachedFunnel = prof.funnelMul != null && prof.funnelBodyHits != 0;
                if (!attachedFunnel) mulT *= funnelMul;
                double hits = Math.Min(PluginLimits.PLUGIN_TIMES_MAX, prof.hitsFn != null ? prof.hitsFn(b, u, info) : Math.Max(1, prof.hits));
                double? split = Fin(prof.hitDmgMul) && prof.hitDmgMul > 0 ? prof.hitDmgMul : (double?)null;
                double dealtMain = 0;
                if (attachedFunnel && info.index == 0)
                {
                    double bodyHits = Math.Min(PluginLimits.PLUGIN_TIMES_MAX, Math.Max(1, prof.funnelBodyHits > 0 ? prof.funnelBodyHits : 1));
                    for (int h = 0; h < bodyHits && target.alive; h++)
                        dealtMain += b.DealDamage(u, target, new DamageInfo
                        {
                            amount = atk * scale * mulT, type = baseType, isAttack = true, isSkill = info.isSkill,
                            tags = prof.tags != null ? new List<string>(prof.tags) : new List<string>(), attackId = attackId,
                        });
                }
                for (int h = 0; h < hits && target.alive; h++)
                {
                    var tags = prof.tags != null ? new List<string>(prof.tags) : new List<string>();
                    if (attachedFunnel) { tags.Add("addition"); tags.Add("funnel"); }
                    var d = new DamageInfo
                    {
                        amount = atk * scale * mulT * (attachedFunnel ? funnelMul : 1), type = baseType,
                        isAttack = !attachedFunnel, isSkill = info.isSkill, tags = tags, attackId = attackId,
                    };
                    if (split.HasValue) { d.mul = split.Value; if (h > 0) d.noSp = true; }
                    dealtMain += b.DealDamage(u, target, d);
                }
                dealtTotal += dealtMain;
                if (prof.onHitStatus != null && target.alive)
                    b.ApplyStatus(target, prof.onHitStatus.key, new StatusOpts
                    {
                        duration = prof.onHitStatus.duration, source = u, value = prof.onHitStatus.value,
                    });
                each?.Invoke(target, dealtMain, "main");
                x = target.x; y = target.y;
            }
            if (prof.splashRadius > 0 && (!info.fortressMelee || prof.fortressMeleeSplash))
            {
                double r = prof.splashRadius;
                double sc = prof.splashScale;
                foreach (var e in b.FoesInRadius(x, y, r, true))
                {
                    if (e == target) continue;
                    if (prof.groundOnly && e.isFlying) continue;
                    if (!prof.canHitFly && e.isFlying && !prof.splashHitsFly) continue;
                    if (Flag(e, "untargetable")) continue;
                    double d = b.DealDamage(u, e, new DamageInfo
                    {
                        amount = atk * scale * sc * skillMul, type = baseType, isAttack = true, isSplash = true,
                        isSkill = info.isSkill, attackId = attackId,
                    });
                    dealtTotal += d;
                    each?.Invoke(e, d, "splash");
                }
            }
            if (prof.chain != null && target != null)
            {
                var hit = new HashSet<int> { target.id };
                var prev = target;
                int n = Math.Max(1, (int)(prof.chain.count ?? 3));
                for (int k = 1; k < n; k++)
                {
                    Unit best = null;
                    double bd = double.PositiveInfinity;
                    foreach (var e in b.EnemiesInRadius(prev.x, prev.y, prof.chain.radius ?? Constants.CHAIN_RADIUS))
                    {
                        if (hit.Contains(e.id) || !Targeting.CanTargetEnemy(u, e, prof)) continue;
                        double d = DetMath.Hypot(e.x - prev.x, e.y - prev.y);
                        if (d < bd - 1e-9 || (Math.Abs(d - bd) <= 1e-9 && best != null && e.spawnSeq < best.spawnSeq)) { bd = d; best = e; }
                    }
                    if (best == null) break;
                    hit.Add(best.id);
                    b.Ev(new List<object> { "atk", (double)prev.id, (double)best.id, "chain" });
                    double dd = b.DealDamage(u, best, new DamageInfo
                    {
                        amount = atk * scale * skillMul * DetMath.Powi(1 - (prof.chain.falloff ?? 0.15), k),
                        type = baseType, isAttack = true, isSkill = info.isSkill,
                        tags = new List<string> { "chain" }, attackId = attackId,
                    });
                    dealtTotal += dd;
                    if ((prof.chain.sluggish ?? 0) != 0 && best.alive)
                        b.ApplyStatus(best, "sluggish", new StatusOpts { duration = prof.chain.sluggish, source = u });
                    each?.Invoke(best, dd, "chain");
                    prev = best;
                }
                if ((prof.chain.sluggish ?? 0) != 0 && target.alive)
                    b.ApplyStatus(target, "sluggish", new StatusOpts { duration = prof.chain.sluggish, source = u });
            }
            var hctx = new AfterHitCtx { dealt = dealtTotal, x = x, y = y, isSkill = info.isSkill };
            if (prof.afterHit != null) b.Safe(() => prof.afterHit(b, u, target, hctx), "profile.afterHit", u);
            if (prof.skillOnHit != null && u.skill != null)
                b.Safe(() => prof.skillOnHit(new SkillHitCtx
                {
                    battle = b, unit = u, target = target, skill = u.skill, bb = u.skill.bb,
                    dealt = dealtTotal, x = x, y = y, isSkill = info.isSkill,
                }), "skill.attack.onHit", u);
            if (u.skill != null && u.skill.active && u.skill.spec.onHit != null)
                b.Safe(() => u.skill.spec.onHit(new SkillCtx
                {
                    battle = b as ISkillBattle, unit = u, skill = u.skill, bb = u.skill.bb,
                    target = target, dealt = dealtTotal, x = x, y = y,
                }), "skill.onHit", u);
        }

        /// <summary>链愈师治疗链的下一跳。</summary>
        public static Unit ChainHealNext(IAiBattle b, Unit healer, Unit prev, HashSet<int> seen)
        {
            var through = healer != null && healer.profile != null ? healer.profile.healThrough : null;
            int r0 = prev.tileR, c0 = prev.tileC;
            Unit best = null;
            foreach (var a in b.allyUnits)
            {
                if (!a.alive || !a.deployed || a.hidden || a.kind == "device" || seen.Contains(a.id)) continue;
                if (Math.Abs(a.tileR - r0) > 1 || Math.Abs(a.tileC - c0) > 1) continue;
                if (a != healer && (Flag(a, "isolated") || (Flag(a, "noHeal") && !(through != null && through(healer, a)))
                    || (a.profile != null && a.profile.noHeal))) continue;
                if (best == null || a.hpRatio < best.hpRatio - 1e-12
                    || (Math.Abs(a.hpRatio - best.hpRatio) <= 1e-12 && a.aggroSeq > best.aggroSeq)) best = a;
            }
            return best;
        }

        static void DoHeal(IAiBattle b, Unit u, UnitProfile prof, Unit t)
        {
            double atk = u.s.atk;
            double scale = (prof.atkScale ?? 1) * (prof.healScale ?? 1) * u.s.atkScaleMul;
            var h = prof.heal ?? new HealInfo { mode = "single" };
            double amount = atk * scale;
            if ((h.farMul ?? 0) != 0 && Math.Max(Math.Abs(t.tileR - u.tileR), Math.Abs(t.tileC - u.tileC)) > (h.nearDist ?? 2)) amount *= h.farMul.Value;
            if (h.elementHealRatio != 0) Damage.ReduceElement(t, atk * h.elementHealRatio);
            b.Heal(u, t, amount);
            if (h.mode == "chain")
            {
                var seen = new HashSet<int> { t.id };
                var prev = t;
                int n = Math.Max(1, (int)(h.count ?? 3));
                for (int k = 1; k < n; k++)
                {
                    var best = ChainHealNext(b, u, prev, seen);
                    if (best == null) break;
                    seen.Add(best.id);
                    b.Ev(new List<object> { "atk", (double)prev.id, (double)best.id, "chainHeal" });
                    b.Heal(u, best, amount * DetMath.Powi(1 - (h.falloff ?? 0.25), k));
                    prev = best;
                }
            }
            if (u.skill != null && u.skill.active && u.skill.spec.onHit != null)
                b.Safe(() => u.skill.spec.onHit(new SkillCtx
                {
                    battle = b as ISkillBattle, unit = u, skill = u.skill, bb = u.skill.bb,
                    target = t, heal = amount, x = t.x, y = t.y,
                }), "skill.onHit", u);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // enemy routes

        /// <summary>把 RouteSpec 编译成 legs。</summary>
        public static List<Leg> CompileRoute(Dictionary<string, object> route, (int r0, int r1, int c0, int c1)? rect = null)
        {
            var legs = new List<Leg>();
            int Cr(int r) => rect.HasValue ? Math.Max(rect.Value.r0, Math.Min(rect.Value.r1, r)) : r;
            int Cc(int c) => rect.HasValue ? Math.Max(rect.Value.c0, Math.Min(rect.Value.c1, c)) : c;
            if (route != null && route.TryGetValue("checkpoints", out var cps) && cps is List<object> list)
            {
                foreach (var cpv in list)
                {
                    var cp = cpv as Dictionary<string, object>;
                    if (cp == null) continue;
                    var type = Json.Get(cp, "type") as string;
                    var pos = Json.Get(cp, "pos") as List<object>;
                    if (type == "MOVE") legs.Add(new Leg { t = "move", r = Cr((int)Json.Num(pos?[0], 0)), c = Cc((int)Json.Num(pos?[1], 0)) });
                    else if (type == "WAIT")
                    {
                        double tm = Json.Num(Json.Get(cp, "time"), double.NaN);
                        legs.Add(new Leg { t = "wait", time = Fin(tm) ? Math.Max(0, tm) : 0 });
                    }
                    else if (type == "DISAPPEAR") legs.Add(new Leg { t = "disappear" });
                    else if (type == "APPEAR") legs.Add(new Leg { t = "appear", r = Cr((int)Json.Num(pos?[0], 0)), c = Cc((int)Json.Num(pos?[1], 0)) });
                }
            }
            if (route != null && route.TryGetValue("end", out var endv) && endv is List<object> end)
                legs.Add(new Leg { t = "move", r = Cr((int)Json.Num(end[0], 0)), c = Cc((int)Json.Num(end[1], 0)), final = true });
            return legs;
        }

        static FlowField LegField(IAiBattle b, int r, int c, int k)
        {
            var g = b.grid;
            var f = g.FlowField(r, c);
            if (k >= 0 && f.dist[k] >= 0) return f;
            var f2 = g.FlowField(r, c, true, true);
            if (k >= 0 && f2.dist[k] >= 0) return f2;
            return null;
        }

        static int TileKey(IAiBattle b, Unit e)
        {
            int r = (int)JsRound(e.y), c = (int)JsRound(e.x);
            return b.grid.InBounds(r, c) ? r * Constants.COLS + c : -1;
        }

        static void PlanLeg(IAiBattle b, Unit e, Leg leg)
        {
            var R = e.route;
            List<PointD> pts;
            if (e.motion == "FLY")
            {
                pts = new List<PointD> { new PointD { x = leg.c, y = leg.r } };
            }
            else
            {
                int k = TileKey(b, e);
                var f = LegField(b, leg.r, leg.c, k);
                pts = new List<PointD>();
                if (f != null)
                {
                    int x = k;
                    int guard = Constants.COLS * 32;
                    while (x != f.dest && guard-- > 0)
                    {
                        x = f.next[x];
                        if (x < 0) break;
                        pts.Add(new PointD { x = x % Constants.COLS, y = x / Constants.COLS });
                    }
                }
                var last = pts.Count > 0 ? pts[pts.Count - 1] : null;
                if (last == null || last.x != leg.c || last.y != leg.r) pts.Add(new PointD { x = leg.c, y = leg.r });
                if (f != null && (e.x != k % Constants.COLS || e.y != (k / Constants.COLS)) && !b.grid.StraightClear(e.x, e.y, new Cell((int)pts[0].y, (int)pts[0].x)))
                    pts.Insert(0, new PointD { x = k % Constants.COLS, y = k / Constants.COLS });
            }
            R.pts = pts;
            R.ptIdx = 0;
            R.version = b.grid.version;
            var suf = new double[pts.Count];
            for (int i = pts.Count - 2; i >= 0; i--)
                suf[i] = suf[i + 1] + DetMath.Hypot(pts[i + 1].x - pts[i].x, pts[i + 1].y - pts[i].y);
            R.suffix = suf;
        }

        static double TailLength(IAiBattle b, Unit e, int idx)
        {
            var R = e.route;
            if (R.tailVersion != b.grid.version || R.tail == null)
            {
                R.tail = new double[R.legs.Count + 1];
                var starts = new List<(int r, int c)>();
                double sy = double.IsNaN(e.spawnY) ? e.y : e.spawnY;
                double sx = double.IsNaN(e.spawnX) ? e.x : e.spawnX;
                int pr = (int)JsRound(sy), pc = (int)JsRound(sx);
                for (int i = 0; i < R.legs.Count; i++)
                {
                    starts.Add((pr, pc));
                    var L = R.legs[i];
                    if (L.t == "move" || L.t == "appear") { pr = L.r; pc = L.c; }
                }
                for (int i = R.legs.Count - 1; i >= 0; i--)
                {
                    var L = R.legs[i];
                    double len = 0;
                    if (L.t == "move")
                    {
                        var (sr, sc) = starts[i];
                        len = DetMath.Hypot(L.r - sr, L.c - sc);
                        if (e.motion != "FLY" && b.grid.InBounds(sr, sc))
                        {
                            var f = LegField(b, L.r, L.c, sr * Constants.COLS + sc);
                            double fl = f != null ? b.grid.FieldLength(f, sr * Constants.COLS + sc) : double.PositiveInfinity;
                            if (Fin(fl)) len = fl;
                        }
                    }
                    R.tail[i] = R.tail[i + 1] + len;
                }
                R.tailVersion = b.grid.version;
            }
            return idx >= 0 && idx < R.tail.Length ? R.tail[idx] : 0;
        }

        /// <summary>敌人到终点的剩余路程（格）。</summary>
        public static double RemainingDistance(IAiBattle b, Unit e)
        {
            var R = e.route;
            if (R == null) return 0;
            double d = TailLength(b, e, R.legIdx + 1);
            var leg = R.legIdx < R.legs.Count ? R.legs[R.legIdx] : null;
            if (leg != null && leg.t == "move" && R.pts != null && R.ptIdx < R.pts.Count)
            {
                var p = R.pts[R.ptIdx];
                d += DetMath.Hypot(p.x - e.x, p.y - e.y) + R.suffix[R.ptIdx];
            }
            else if (leg != null && leg.t == "move") d += DetMath.Hypot(leg.c - e.x, leg.r - e.y);
            return d;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // enemy update

        public static void UpdateEnemy(IAiBattle b, Unit e, double dt)
        {
            var R = e.route;
            if (!e.alive) return;
            if (e.mem.TryGetValue("carrier", out var car) && Json.Truthy(car)) { e.moving = false; return; }
            bool stunned = Flag(e, "stun");
            if (stunned || e.hidden || Flag(e, "fear")) b.CutAttackStand(e);
            if (Flag(e, "levitate") && e.unbalanceUntil > b.time) e.unbalanceUntil = double.NegativeInfinity;
            bool unbalanced = b.time < e.unbalanceUntil - 1e-9;
            double prevCd = e.atkCd;
            if (e.atkCd > 0 && !stunned && !e.hidden) e.atkCd = AttackCountdown(e.atkCd, dt);
            if (e.swing && (stunned || e.hidden || unbalanced)) { e.swing = false; e.swingTargets = null; }
            bool winding = !e.hidden && !stunned && !unbalanced && EnemyAttack(b, e, prevCd);
            if (!e.alive) return;
            if (stunned && !e.hidden)
            {
                e.atkStandUntil = double.NegativeInfinity;
                if (e.blockedBy != null && Flag(e, "sleep")) b.Unblock(e);
                b.CheckBlock(e);
                return;
            }
            if (e.blockedBy != null)
            {
                var bl = e.blockedBy;
                if (!bl.alive || !bl.deployed || bl.hidden || Flag(bl, "noBlock") || Flag(bl, "sleep")
                    || Flag(e, "unblockable") || Flag(e, "levitate") || Flag(e, "fear")) b.Unblock(e);
                else return;
            }
            if (!e.hidden && b.CheckBlock(e)) return;
            if (b.time < e.pauseUntil) return;
            // 持续施法（ab:channel）原地不动：只看 buff，不写 noMove（否则会冻结路线 WAIT / 传送 / 恐惧）。
            bool channeling = e.FindBuff("ab:channel") != null;
            bool standing = winding || unbalanced || (channeling && !Flag(e, "fear"))
                || (b.time < e.atkStandUntil && !Flag(e, "fear"));
            if (Flag(e, "noMove")) { e.moving = false; return; }
            if (Flag(e, "fear") && !e.hidden)
            {
                if (unbalanced) e.moving = false;
                else Fear.MoveFeared(b, e, dt);
                return;
            }
            if (e.mem.TryGetValue("fearMove", out var fm) && fm != null) Fear.EndFear(e);
            if (Flag(e, "attract"))
            {
                if (standing) e.moving = false;
                else MoveAttracted(b, e, dt);
                return;
            }
            AdvanceRoute(b, e, dt, R, standing);
        }

        static void MoveAttracted(IAiBattle b, Unit e, double dt)
        {
            AttractData A = null;
            foreach (var x in e.buffs)
                if (x.status == "attract" && x.data != null && x.data.TryGetValue("attract", out var av)) { A = av as AttractData; break; }
            if (A == null) { e.moving = false; return; }
            if (A.pts == null || A.ver != b.grid.version || e.x != A.px || e.y != A.py)
            {
                int sr = (int)JsRound(e.y), sc = (int)JsRound(e.x);
                List<PointD> pts = null;
                if (e.motion != "FLY")
                {
                    var path = b.grid.Waypoints(sr, sc, A.r, A.c) ?? b.grid.Waypoints(sr, sc, A.r, A.c, true);
                    if (path != null)
                    {
                        pts = new List<PointD>();
                        for (int i = 0; i < path.Count; i++)
                        {
                            if (i == 0 && Math.Abs(e.x - path[i].c) < 1e-6 && Math.Abs(e.y - path[i].r) < 1e-6) continue;
                            pts.Add(new PointD { x = path[i].c, y = path[i].r });
                        }
                    }
                }
                A.pts = pts ?? new List<PointD> { new PointD { x = A.c, y = A.r } };
                A.i = 0;
                A.ver = b.grid.version;
            }
            double dist = e.s.moveSpeed * Constants.MOVE_SCALE * dt;
            bool moved = false;
            while (dist > 1e-9 && A.i < A.pts.Count)
            {
                var p = A.pts[A.i];
                double dx = p.x - e.x, dy = p.y - e.y, d = DetMath.Hypot(dx, dy);
                if (d <= dist) { e.x = p.x; e.y = p.y; dist -= d; A.i++; }
                else { e.x += (dx / d) * dist; e.y += (dy / d) * dist; dist = 0; }
                moved = true;
            }
            A.px = e.x; A.py = e.y;
            e.moving = moved;
            if (moved && e.route != null) e.route.pts = null;
        }

        static void AdvanceRoute(IAiBattle b, Unit e, double dt, Route R, bool standing = false)
        {
            double budget = dt;
            int guard = 16;
            while (budget > 1e-9 && guard-- > 0 && e.alive)
            {
                var leg = R.legIdx < R.legs.Count ? R.legs[R.legIdx] : null;
                if (leg == null)
                {
                    if (!PortalPickup(b, e)) { b.Leak(e); return; }
                    continue;
                }
                if (leg.t == "wait")
                {
                    if (R.waitLeft == null) R.waitLeft = leg.time;
                    double use = Math.Min(budget, R.waitLeft.Value);
                    R.waitLeft -= use;
                    budget -= use;
                    e.moving = false;
                    if (R.waitLeft <= 1e-9) { R.waitLeft = null; R.legIdx++; R.pts = null; }
                    continue;
                }
                if (leg.t == "disappear")
                {
                    b.CutAttackStand(e);
                    b.SetHidden(e, true);
                    e.atkStandUntil = double.NegativeInfinity;
                    standing = false;
                    R.legIdx++; R.pts = null;
                    continue;
                }
                if (leg.t == "appear")
                {
                    e.x = leg.c; e.y = leg.r;
                    b.SetHidden(e, false);
                    e.unbalanceUntil = double.NegativeInfinity;
                    R.legIdx++; R.pts = null;
                    continue;
                }
                if (standing) { e.moving = false; return; }
                if (R.pts == null || R.version != b.grid.version) PlanLeg(b, e, leg);
                double speed = e.s.moveSpeed * Constants.MOVE_SCALE;
                if (speed <= 0) { e.moving = false; return; }
                double dist = speed * budget;
                e.moving = true;
                int steps = 64;
                while (dist > 1e-9 && steps-- > 0)
                {
                    if (R.pts == null || R.version != b.grid.version) PlanLeg(b, e, leg);
                    if (R.ptIdx >= R.pts.Count) break;
                    var p = R.pts[R.ptIdx];
                    double dx = p.x - e.x, dy = p.y - e.y;
                    double d = DetMath.Hypot(dx, dy);
                    if (d <= dist) { e.x = p.x; e.y = p.y; dist -= d; R.ptIdx++; }
                    else { e.x += (dx / d) * dist; e.y += (dy / d) * dist; dist = 0; }
                    if (b.CheckBlock(e)) return;
                }
                budget = dist / speed;
                if (R.pts != null && R.ptIdx >= R.pts.Count)
                {
                    if (leg.final)
                    {
                        if (!PortalPickup(b, e)) { b.Leak(e); return; }
                    }
                    R.legIdx++;
                    R.pts = null;
                }
            }
        }

        const double PORTAL_WAIT = 3;

        static bool PortalPickup(IAiBattle b, Unit e)
        {
            int r = (int)JsRound(e.y), c = (int)JsRound(e.x);
            if (!b.grid.InBounds(r, c) || b.grid.Tile(r, c).special != "telin") return false;
            var outs = b.grid.SpecialTiles("telout");
            if (outs.Count == 0) return false;
            double Dist(Cell p) => DetMath.Hypot(p.r - r, p.c - c);
            var outp = outs[0];
            foreach (var x in outs) if (Dist(x) > Dist(outp)) outp = x;
            var R = e.route;
            R.legs.Insert(R.legIdx + 1, new Leg { t = "disappear" });
            R.legs.Insert(R.legIdx + 2, new Leg { t = "wait", time = PORTAL_WAIT });
            R.legs.Insert(R.legIdx + 3, new Leg { t = "appear", r = outp.r, c = outp.c });
            var ends = b.grid.SpecialTiles("end");
            if (ends.Count > 0)
            {
                var door = ends[0];
                foreach (var x in ends) if (Dist(x) < Dist(door)) door = x;
                R.legs.Add(new Leg { t = "move", r = door.r, c = door.c, final = true });
            }
            R.pts = null;
            R.tailVersion = -1;
            return true;
        }

        public struct Stand
        {
            public double wind, rest;
        }

        /// <summary>敌人一次攻击的站立时长（前摇/后摇）。</summary>
        public static Stand AttackStand(Unit e)
        {
            var outp = new Stand();
            if ((e.profile != null && e.profile.attackMoves.HasValue && e.profile.attackMoves.Value) || DefBool(e, "attackMoves")) return outp;
            var a = e.def != null && e.def.TryGetValue("attackAnim", out var av) ? av as Dictionary<string, object> : null;
            if (a == null || !(Num(a, "dur") > 0)) { outp.rest = Constants.ATTACK_PAUSE; return outp; }
            double speed = ClipSpeed(e, a);
            double hit = ClipHit(a);
            outp.wind = hit / speed;
            outp.rest = (Num(a, "dur") - hit) / speed;
            return outp;
        }

        static double ClipHit(Dictionary<string, object> a)
        {
            double dur = Num(a, "dur");
            double hit = Json.Num(Json.Get(a, "hit"), double.NaN);
            return Fin(hit) ? Math.Min(dur, Math.Max(0, hit)) : dur / 2;
        }

        static double ClipSpeed(Unit e, Dictionary<string, object> a)
        {
            double iv = e.s.interval, dur = Num(a, "dur");
            return iv > 0 && iv < dur ? dur / iv : 1;
        }

        /// <summary>敌人普通攻击的伤害帧（秒）。</summary>
        public static double AttackWindup(Unit e)
        {
            var a = e.def != null && e.def.TryGetValue("attackAnim", out var av) ? av as Dictionary<string, object> : null;
            return a != null && Num(a, "dur") > 0 ? ClipHit(a) / ClipSpeed(e, a) : 0;
        }

        static List<Unit> AttackTargets(IAiBattle b, Unit e, double radius, double reach, Func<Unit, bool> own)
        {
            var targets = new List<Unit>();
            if (e.blockedBy != null && !(radius > 0 && e.profile != null && e.profile.blockFree))
            {
                var bl = e.blockedBy;
                if (radius > 0)
                {
                    targets = b.AlliesInRadius(e.x, e.y, reach).Where(a => a == bl || Targeting.CanTargetAlly(e, a, true)).ToList();
                    if (!targets.Contains(bl) && bl.alive) targets.Add(bl);
                }
                else if (bl.alive && bl.deployed) targets = new List<Unit> { bl };
            }
            else if (radius > 0)
            {
                targets = b.AlliesInRadius(e.x, e.y, reach).Where(a => Targeting.CanTargetAlly(e, a, true)).ToList();
            }
            if (own != null && targets.Count > 0) targets = targets.Where(own).ToList();
            return targets;
        }

        static bool EnemyAttack(IAiBattle b, Unit e, double prevCd)
        {
            var def = e.def;
            if (e.profile != null && e.profile.noAttack) { e.swing = false; return false; }
            if (Fin(e.skillBusyUntil) && e.skillBusyUntil > b.time + 1e-9) { e.swing = false; e.swingTargets = null; return false; }
            string dmgType = (e.profile != null && e.profile.dmgType != null ? e.profile.dmgType : Json.Get(def, "dmgType") as string);
            if (dmgType == "none" || e.s.atk <= 0) { e.swing = false; return false; }
            if (Flag(e, "fear") || Flag(e, "disarm") || (Flag(e, "tremble") && e.blockedBy != null))
            { e.swing = false; e.swingTargets = null; return false; }
            if (dmgType == "heal") { if (e.atkCd <= 0) EnemyHeal(b, e, e.@base["rangeRadius"]); return false; }
            bool melee = e.profile != null && e.profile.melee.HasValue ? e.profile.melee.Value
                : (Json.Get(def, "applyWay") as string) == "MELEE";
            double radius = melee ? 0 : e.@base["rangeRadius"];
            double reach = radius > 0 ? radius + Constants.ALLY_COLLIDER_RADIUS : 0;
            Func<Unit, bool> own = e.profile != null ? e.profile.canTarget : null;
            double wind = AttackWindup(e);
            if (e.atkCd > wind + 1e-9) { e.swing = false; e.swingTargets = null; return false; }
            List<Unit> targets;
            if (e.swing)
            {
                targets = e.swingTargets ?? new List<Unit>();
            }
            else
            {
                targets = AttackTargets(b, e, radius, reach, own);
                if (targets.Count == 0) { e.swing = false; e.swingTargets = null; return false; }
                e.swing = true;
                e.swingTargets = new List<Unit>(targets);
                if (prevCd < wind) e.atkCd = wind;
            }
            if (e.atkCd > 0)
                return e.blockedBy == null && radius > 0
                    && !((e.profile != null && e.profile.attackMoves.HasValue ? e.profile.attackMoves.Value : DefBool(e, "attackMoves")));
            e.swing = false;
            var locked = new List<Unit>(targets);
            e.swingTargets = null;
            bool Still(Unit t)
            {
                if (t == null || !t.alive) return false;
                if (e.blockedBy == t && !(radius > 0 && e.profile != null && e.profile.blockFree)) return t.deployed;
                return Targeting.CanTargetAlly(e, t, radius > 0);
            }
            targets = locked.Where(Still).ToList();
            if (targets.Count > 1) Targeting.SortAllyTargets(e, targets);
            if (b.HasHook("enemyAttackStart"))
            {
                b.Emit("enemyAttackStart", new Dictionary<string, object> { ["enemy"] = e, ["targets"] = targets });
                if (!e.alive || Flag(e, "stun")) return false;
            }
            var palsy = e.buffs.Count > 0 ? e.FindBuff("palsy") : null;
            if (palsy != null)
            {
                bool keep = false;
                if (b.HasHook("palsyTrigger"))
                {
                    var ctx = new Dictionary<string, object> { ["enemy"] = e, ["buff"] = palsy, ["keep"] = false };
                    b.Emit("palsyTrigger", ctx);
                    keep = Json.Truthy(Json.Get(ctx, "keep"));
                    if (!e.alive) return false;
                }
                if (!keep)
                {
                    palsy.stacks--;
                    if (palsy.stacks <= 0) b.RemoveBuff(e, palsy);
                    else e.MarkDirty();
                }
                e.atkCd = e.s.interval;
                if (e.blockedBy == null && radius > 0
                    && !((e.profile != null && e.profile.attackMoves.HasValue ? e.profile.attackMoves.Value : DefBool(e, "attackMoves"))))
                    e.atkStandUntil = b.time + Constants.ATTACK_PAUSE;
                b.Fx("palsy", new Dictionary<string, object> { ["x"] = e.x, ["y"] = e.y, ["id"] = (double)e.id });
                return false;
            }
            int n = (int)Math.Max(1, Math.Floor(e.profile != null ? e.profile.maxTargets : 1) + Math.Floor(e.s.maxTargets));
            if (targets.Count > n) targets = targets.GetRange(0, n);
            if (b.HasHook("beforeAttack"))
            {
                var ctx = new BeforeAttackCtx
                {
                    attacker = e, targets = targets.Count > 0 ? targets : locked, isSkill = false, profile = e.profile,
                };
                b.Emit("beforeAttack", ctx);
                if (!e.alive || ctx.targets == null || ctx.targets.Count == 0) return false;
                targets = ctx.targets.Where(Still).ToList();
            }
            e.lastAttackAt = b.time;
            e.stats.attacks++;
            double attackId = b.NextAttackSeq();
            string type = dmgType == "heal" ? "arts" : dmgType;
            bool rangedShot = radius > 0 && !(e.blockedBy != null && targets[0] == e.blockedBy && radius < 1);
            bool deferred = e.profile != null && e.profile.deferHit;
            var targetDeployments = new Dictionary<Unit, int>();
            foreach (var t in targets) targetDeployments[t] = t.deploySeq;
            foreach (var t in targets)
            {
                b.Ev(new List<object>
                {
                    "atk", (double)e.id, (double)t.id,
                    deferred ? (e.profile?.shot ?? "none") : rangedShot ? "enemy" : "none",
                });
                if (deferred) continue;
                void Hit(Unit tt, bool isProjectile = false)
                {
                    if (tt == null || !tt.alive || (!e.alive && !rangedShot)) return;
                    b.DealDamage(e, tt, new DamageInfo
                    {
                        amount = e.s.atk * (e.profile != null ? (e.profile.atkScale ?? 1) : 1),
                        type = type, isAttack = true, attackId = attackId, isProjectile = isProjectile,
                    });
                }
                if (rangedShot && DetMath.Hypot(t.x - e.x, t.y - e.y) > 0.75)
                {
                    b.AddProjectile(new Projectile
                    {
                        fromUnit = e, target = t, speed = Constants.PROJECTILE_SPEEDS.enemy, visual = "enemy",
                        source = e, onHit = c => Hit(c.target, true),
                    });
                }
                else Hit(t);
            }
            if (b.HasHook("attack"))
                b.Emit("attack", new Dictionary<string, object>
                {
                    ["attacker"] = e, ["targets"] = targets, ["targetDeployments"] = targetDeployments, ["isSkill"] = false,
                });
            e.atkCd = e.s.interval;
            e.atkStandUntil = b.time + AttackStand(e).rest;
            return false;
        }

        static void EnemyHeal(IAiBattle b, Unit e, double radius)
        {
            Unit best = null;
            foreach (var o in b.EnemiesInRadius(e.x, e.y, Math.Max(radius, 1)))
            {
                if (o == e || o.hp >= o.s.maxHp || o.bossPool != null) continue;
                if (best == null || o.hpRatio < best.hpRatio) best = o;
            }
            if (best == null) return;
            e.lastAttackAt = b.time;
            e.stats.attacks++;
            b.Ev(new List<object> { "atk", (double)e.id, (double)best.id, "orb" });
            b.Heal(e, best, e.s.atk);
            e.atkCd = e.s.interval;
        }
    }

    /// <summary>beforeAttack 钩子的 ctx（内容可改写 targets）。</summary>
    public sealed class BeforeAttackCtx
    {
        public Unit attacker;
        public List<Unit> targets;
        public bool isSkill;
        public UnitProfile profile;
    }
}
