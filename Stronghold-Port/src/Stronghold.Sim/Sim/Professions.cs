// Stronghold.Sim / Professions.cs
//
// 逐行移植自原工程 server/sim/professions.js（DESIGN §5.6 traits）。
//
// 一个 profile 描述单位怎么攻击，按
//   PROFESSION_DEFAULTS[profession] → SUB[subProfessionId] → trait 黑板 (TUNE[sub]) →
//   data 字段 (dmgType/attackKind/projectile/canHitFly/targetPriority，来自 data/chess.json) → kit.trait 覆盖
// 的顺序解析一次。
//
// 与原实现的**结构差异**（只有两处）：
//   1. JS 的 profile 是一张普通对象，表里的键直接展开。这里 ResolveProfile 同样返回一张扁平的
//      Dictionary<string,object>（对拍就比它），ToProfile 再把同一张表装进 UnitProfile 供 ai/targeting/skills 读。
//   2. JS 的 install 是函数。这里登记成 InstallRef { name, fn }：对拍按“有安装器”比较；fn 是安装器的 C# 实现。
//      18 个安装器全部落地（hunter / loopshooter / funnel / mystic / musha / reaper / incantation / hpDrain /
//      merchant / charger / dollkeeper / librator / phalanx / bearer / stalker / tactician / bard / skywalker）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Professions
    {
        /// <summary>profile.install（JS 里是函数；这里名字 + 委托 `fn`；18 个安装器全部有实现）。</summary>
        public sealed class InstallRef
        {
            public string name;
            public Action<Battle, Unit> fn;
        }

        // =============================================================================================================
        // 表

        static Dictionary<string, object> P(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static InstallRef I(string name, Action<Battle, Unit> fn = null) => new InstallRef { name = name, fn = fn };

        public static readonly Dictionary<string, Dictionary<string, object>> PROFESSION_DEFAULTS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["SNIPER"] = P("attack", "ranged", "dmgType", "phys", "projectile", "arrow", "canHitFly", true),
                ["CASTER"] = P("attack", "ranged", "dmgType", "arts", "projectile", "bolt", "canHitFly", true),
                ["MEDIC"] = P("attack", "ranged", "dmgType", "heal", "projectile", "orb", "canHitFly", true,
                    "heal", P("mode", "single")),
                ["SUPPORT"] = P("attack", "ranged", "dmgType", "arts", "projectile", "bolt", "canHitFly", true),
                ["TANK"] = P("attack", "melee", "dmgType", "phys", "projectile", "none", "canHitFly", false),
                ["WARRIOR"] = P("attack", "melee", "dmgType", "phys", "projectile", "none", "canHitFly", false),
                ["PIONEER"] = P("attack", "melee", "dmgType", "phys", "projectile", "none", "canHitFly", false),
                ["SPECIAL"] = P("attack", "melee", "dmgType", "phys", "projectile", "none", "canHitFly", false),
                ["TOKEN"] = P("attack", "melee", "dmgType", "phys", "projectile", "none", "canHitFly", false),
            };

        /// <summary>子职业表（SUB）。每个条目是覆盖 PROFESSION_DEFAULTS 的一组键。</summary>
        public static readonly Dictionary<string, Dictionary<string, object>> SUB =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                // --- SNIPER
                ["fastshot"] = P("priority", "fly",
                    "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => t.isFlying ? (u.profile.flyScale ?? 1) : 1)),
                ["closerange"] = P(),
                ["longrange"] = P("priority", "lowDef"),
                ["aoesniper"] = P("splashRadius", 1.1, "projectile", "bomb"),
                // PRTS 溅射半径一览 (特性): 投掷手 0.9, 扩散术师 1.1 (格雷伊 1.0, TUNE), 链术师 1.7 jumps; 炮手 1.0
                ["bombarder"] = P("splashRadius", 0.9, "projectile", "bomb", "groundOnly", true, "canHitFly", false,
                    "afterHit", (Func<IAiBattle, Unit, Unit, AfterHitCtx, object>)((battle, unit, target, info) =>
                    {
                        // 余震：(times − 1) 次额外命中，append_atk_scale × ATK（默认一次 50 %）
                        double n = Math.Max(1, (unit.profile.shockTimes ?? 2) - 1);
                        for (int i = 1; i <= n; i++)
                        {
                            battle.After(0.3 * i, () =>
                            {
                                double r = unit.profile.splashRadius != 0 ? unit.profile.splashRadius : 1;
                                foreach (var e in battle.FoesInRadius(info.x, info.y, r, true)) // 溅射：中点判定
                                {
                                    if (e.isFlying) continue;
                                    battle.DealDamage(unit, e, new DamageInfo
                                    {
                                        amount = unit.s.atk * (unit.profile.shockScale ?? 0.5),
                                        type = "phys", isSplash = true, tags = new List<string> { "aftershock" },
                                    });
                                }
                            });
                        }
                        return null;
                    })),
                ["hunter"] = P("install", I("installHunter", installHunter),
                    "canAttack", (Func<IAiBattle, Unit, bool>)((battle, unit) => TraitNum(unit, "ammo", 8) > 0),
                    "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => u.profile.ammoScale ?? 1.2),
                    "afterAttack", (Func<IAiBattle, Unit, List<Unit>, object>)((battle, unit, targets) =>
                    {
                        unit.trait["ammo"] = Math.Max(0, TraitNum(unit, "ammo", 8) - 1);
                        return null;
                    })),
                ["loopshooter"] = P("projectile", "boomerang", "boomerang", true,
                    "install", I("installLoopshooter", installLoopshooter),
                    "canAttack", (Func<IAiBattle, Unit, bool>)((battle, unit) => !(TraitNum(unit, "boomerangsOut", 0) > 0))),
                ["reaperrange"] = P("allInRange", true,
                    "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((battle, unit, target) =>
                    {
                        object grid = unit.profile.frontGrid;
                        bool front = grid != null ? InTraitGrid(unit, target, grid) : OnFrontLine(unit, target);
                        return front ? (unit.profile.frontScale ?? 1.5) : 1;
                    })),
                // --- CASTER
                ["splashcaster"] = P("splashRadius", 1.1),
                ["blastcaster"] = P("rangeAoe", true),
                ["chain"] = P("chain", P("count", 3.0, "falloff", 0.15, "radius", Constants.CHAIN_RADIUS, "sluggish", 0.5)),
                ["funnel"] = P("projectile", "drone", "install", I("installFunnel", installFunnel),
                    "funnelMul", (Func<IAiBattle, Unit, Unit, double>)((battle, unit, target) =>
                    {
                        var f = unit.profile.funnel ?? new FunnelSpec();
                        if (unit.trait.TryGetValue("funnelTarget", out var ft) && ft is double fid && fid == target.id)
                            unit.trait["funnelScale"] = Math.Min(f.max, TraitNum(unit, "funnelScale", f.init) + f.delta);
                        else
                        {
                            unit.trait["funnelTarget"] = (double)target.id;
                            unit.trait["funnelScale"] = f.init;
                        }
                        return TraitNum(unit, "funnelScale", f.init);
                    })),
                ["mystic"] = P("install", I("installMystic", installMystic),
                    "storeEnergy", (Func<IAiBattle, Unit, bool>)((battle, unit) =>
                    {
                        double n = TraitNum(unit, "stored", 0);
                        if (n >= (unit.profile.storeMax ?? 3)) return false;
                        unit.trait["stored"] = n + 1;
                        return true;
                    }),
                    "releaseEnergy", (Func<IAiBattle, Unit, double>)((battle, unit) =>
                    {
                        double n = TraitNum(unit, "stored", 0);
                        unit.trait["stored"] = 0.0;
                        return n;
                    }),
                    "hitsFn", (Func<IAiBattle, Unit, AttackInfo, double>)((battle, unit, info) => 1 + (info != null ? info.energy : 0))),
                ["phalanx"] = P("noAttackUnlessSkill", true, "rangeAoe", true, "install", I("installPhalanx", installPhalanx)),
                ["primcaster"] = P(),
                ["corecaster"] = P(),
                // --- MEDIC
                ["physician"] = P("heal", P("mode", "single")),
                ["ringhealer"] = P("heal", P("mode", "multi", "count", 3.0)),
                ["chainhealer"] = P("heal", P("mode", "chain", "count", 3.0, "falloff", 0.25)),
                ["healer"] = P("heal", P("mode", "single", "farMul", 0.8, "nearDist", 2.0)),
                ["wandermedic"] = P("heal", P("mode", "single", "elementHealRatio", 0.5)),
                ["incantationmedic"] = P("dmgType", "arts", "projectile", "bolt", "heal", null,
                    "install", I("installIncantation", installIncantation)),
                // --- SUPPORT
                ["slower"] = P("onHitStatus", P("key", "sluggish", "duration", 0.8)),
                ["underminer"] = P(),
                ["bard"] = P("noAttack", true, "dmgType", "heal", "heal", null, "install", I("installBard", installBard)),
                ["ritualist"] = P(),
                ["craftsman"] = P("attack", "melee", "dmgType", "phys", "projectile", "none", "canHitFly", false),
                ["summoner"] = P(),
                // --- TANK
                ["protector"] = P(),
                ["heavyguard"] = P("install", I("installHeavyguard", installHeavyguard)),
                ["guardian"] = P(),
                ["shotprotector"] = P("attack", "ranged", "canHitFly", true, "projectile", "arrow"),
                ["primprotector"] = P(),
                ["unyield"] = P("noHeal", true),
                ["duelist"] = P(),
                ["fortress"] = P("fortress", true, "splashRadius", 1.0, "projectile", "bomb", "canHitFly", false, "groundOnly", true),
                // --- WARRIOR
                ["centurion"] = P("hitAllBlocked", true),
                ["crusher"] = P("hitAllBlocked", true),
                ["fearless"] = P(),
                ["fighter"] = P(),
                ["hammer"] = P("splashRadius", 1.0, "splashScale", 0.5, "splashOthersOnly", true),
                ["instructor"] = P("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((battle, unit, target) =>
                    target.blockedBy == unit ? 1 : (unit.profile.unblockedScale ?? 1.2))),
                ["librator"] = P("noAttackUnlessSkill", true, "install", I("installLibrator", installLibrator)),
                ["lord"] = P("canHitFly", true,
                    "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((battle, unit, target) =>
                    {
                        if (target.blockedBy == unit) return 1;
                        var front = Dir.FrontOf(unit.tileR, unit.tileC, unit.dir);
                        return Body.BodyInRangeTile(target, unit.tileR, unit.tileC)
                            || Body.BodyInRangeTile(target, front.r, front.c) ? 1 : (unit.profile.rangedScale ?? 0.8);
                    })),
                ["musha"] = P("noHeal", true, "install", I("installMushaHeal", installMushaHeal)),
                ["reaper"] = P("noHeal", true, "allInRange", true, "install", I("installReaperHeal", installReaperHeal)),
                ["sword"] = P("hits", 2.0),
                ["artsfghter"] = P("dmgType", "arts"),
                ["swordmaster"] = P("hits", 2.0),
                // --- PIONEER
                ["pioneer"] = P(),
                ["charger"] = P("install", I("installCharger", installCharger)),
                ["tactician"] = P("install", I("installTactician", installTactician),
                    "dmgMul", (Func<IAiBattle, Unit, Unit, double>)((battle, unit, target) =>
                        unit.trait.TryGetValue("reinforcement", out var r) && r is Unit reinf && target.blockedBy == reinf
                            ? (unit.profile.reinforceScale ?? 1.5) : 1)),
                ["agent"] = P("canHitFly", true),
                ["counsellor"] = P(),
                ["bearer"] = P("install", I("installBearer", installBearer)),
                // --- SPECIAL
                ["alchemist"] = P("attack", "ranged", "canHitFly", true, "projectile", "lob"),
                ["dollkeeper"] = P("install", I("installDollkeeper", installDollkeeper)),
                ["executor"] = P(),
                ["geek"] = P("install", I("installHpDrain", installHpDrain)),
                ["hookmaster"] = P("canHitFly", true),
                ["merchant"] = P("install", I("installMerchant", installMerchant)),
                ["pusher"] = P("hitAllBlocked", true),
                ["skywalker"] = P("canHitFly", true, "blockFly", true, "install", I("installSkywalker", installSkywalker)),
                ["stalker"] = P("allInRange", true, "install", I("installStalker", installStalker)),
                ["traper"] = P("attack", "ranged", "canHitFly", false, "projectile", "none"),
            };

        /// <summary>每个有专属行为的 subProfessionId（tests 用来查覆盖）。</summary>
        public static readonly List<string> KNOWN_SUBPROFESSIONS = new List<string>(SUB.Keys);

        // =============================================================================================================
        // 安装器（每单位一次的钩子）

        static double TraitNum(Unit unit, string key, double dflt)
        {
            if (unit == null || unit.trait == null || !unit.trait.TryGetValue(key, out var v) || v == null) return dflt;
            if (v is double d) return double.IsNaN(d) || double.IsInfinity(d) ? dflt : d;
            if (v is int i) return i;
            if (v is long l) return l;
            return dflt;
        }

        static void SetTrait(Unit unit, string key, double v) { unit.trait[key] = v; }

        static bool CtxUnitIs(object ctx, Unit unit)
            => ctx is Dictionary<string, object> cd && cd.TryGetValue("unit", out var u) && ReferenceEquals(u, unit);

        static bool CtxFlag(object ctx, string key)
            => ctx is Dictionary<string, object> cd && cd.TryGetValue(key, out var v) && Json.Truthy(v);

        /// <summary>重装弹药：停火 1 s 后每秒装 1 发（上限 ammoMax）。</summary>
        static void installHeavyguard(Battle battle, Unit unit)
        {
            unit.profile.exclusiveTarget = () =>
            {
                var candidates = battle.AlliesInGrid(unit).Where(a => a != unit && a.kind == "op")
                    .SelectMany(a => a.blocking.Where(e => e.blockedBy == a))
                    .Where(e => Targeting.CanTargetEnemy(unit, e, unit.profile)).Distinct().ToList();
                Targeting.SortEnemyTargets(battle, unit, candidates, unit.profile.priority);
                return candidates.FirstOrDefault();
            };
        }

        static void installHunter(Battle battle, Unit unit)
        {
            double max = unit.profile.ammoMax ?? 8;
            SetTrait(unit, "ammo", max);
            SetTrait(unit, "reloadAcc", 0);
            battle.On("tick", (ctx, _) =>
            {
                if (!unit.alive || !unit.deployed) return;
                if (battle.time - unit.lastAttackAt >= 1 && TraitNum(unit, "ammo", 0) < max)
                {
                    double dt = ctx is Dictionary<string, object> cd && cd.TryGetValue("dt", out var d) ? BattleUtil.Fin(d, 0) : 0;
                    double acc = TraitNum(unit, "reloadAcc", 0) + dt;
                    if (acc >= 1) { acc -= 1; SetTrait(unit, "ammo", TraitNum(unit, "ammo", 0) + 1); }
                    SetTrait(unit, "reloadAcc", acc);
                }
                else SetTrait(unit, "reloadAcc", 0);
            }, owner: unit);
            battle.On("deploy", (ctx, _) => { if (CtxUnitIs(ctx, unit)) SetTrait(unit, "ammo", max); }, owner: unit);
        }

        /// <summary>回环射手：持有回旋投射物时才能攻击；每次 (重) 部署手里各有一只。</summary>
        static void installLoopshooter(Battle battle, Unit unit)
        {
            SetTrait(unit, "boomerangsOut", 0);
            battle.On("deploy", (ctx, _) => { if (CtxUnitIs(ctx, unit)) SetTrait(unit, "boomerangsOut", 0); }, owner: unit);
        }

        /// <summary>驭械术师：换目标 / 重新部署立刻重置无人机爬升（自由移动保留）。</summary>
        static void installFunnel(Battle battle, Unit unit)
        {
            void Reset()
            {
                unit.trait["funnelTarget"] = null;
                SetTrait(unit, "funnelScale", unit.profile.funnel != null ? unit.profile.funnel.init : 0.2);
                if (unit.trait.TryGetValue("funnelMap", out var m) && m is System.Collections.IDictionary map) map.Clear();
            }
            Reset();
            battle.On("deploy", (ctx, _) => { if (CtxUnitIs(ctx, unit) && !CtxFlag(ctx, "move")) Reset(); }, owner: unit);
        }

        /// <summary>秘术师：没有有效目标时把一次攻击存成能量（上限 storeMax），随下一次攻击一起打出。</summary>
        static void installMystic(Battle battle, Unit unit)
        {
            SetTrait(unit, "stored", 0);
            battle.On("deploy", (ctx, _) =>
            {
                if (CtxUnitIs(ctx, unit) && !CtxFlag(ctx, "move")) SetTrait(unit, "stored", 0);
            }, owner: unit);
        }

        static bool Tagged(DamageInfo dmg, params string[] tags)
            => dmg != null && dmg.tags != null && tags.Any(t => dmg.tags.Contains(t));

        /// <summary>武者（0.4）：damageOutput 上每次对敌造成正伤害回复自身 selfHeal（不筛 BUFF 分类），无视禁疗。</summary>
        static void installMushaHeal(Battle battle, Unit unit)
        {
            battle.On("damageOutput", (ctx, _) =>
            {
                var c = (HpDamageCtx)ctx;
                if (!ReferenceEquals(c.source, unit) || !unit.alive || c.target == null || c.target.side != "enemy"
                    || !(c.amount > 0)) return;
                var dmg = c.dmg;
                if (dmg == null || Damage.IsHpLoss(dmg) || dmg.type == "element") return;
                battle.Heal(unit, unit, unit.profile.selfHeal ?? 50, new HealOpts { self = true, ignoreHealFree = true });
            }, -10, unit);
        }

        /// <summary>
        /// 收割者（0.4）：damageOutput 上按 0.05 s 窗口收下最多 blockCnt 次，再以 0.12 s 间隔逐个回复；
        /// kit 可给 selfHealFilter 排除某些伤害分类（隐德来希排除 BUFF）。
        /// </summary>
        static void installReaperHeal(Battle battle, Unit unit)
        {
            double windowEnd = double.NegativeInfinity, nextHealAt = double.NegativeInfinity;
            int accepted = 0, limit = 0;
            Sched delivery = null;
            var queue = new List<double>();
            void Reset()
            {
                if (delivery != null) delivery.cancelled = true;
                delivery = null;
                queue.Clear();
                windowEnd = nextHealAt = double.NegativeInfinity;
                accepted = limit = 0;
            }
            void Schedule()
            {
                if (delivery != null || queue.Count == 0) return;
                delivery = battle.After(Math.Max(0, nextHealAt - battle.time), (b, s) =>
                {
                    delivery = null;
                    if (!unit.alive || !unit.deployed) { Reset(); return; }
                    double amount = queue[0];
                    queue.RemoveAt(0);
                    nextHealAt = b.time + 0.12;
                    b.Heal(unit, unit, amount, new HealOpts { self = true, ignoreHealFree = true });
                    Schedule();
                }, unit);
            }
            foreach (var ev in new[] { "deploy", "death" })
                battle.On(ev, (ctx, _) =>
                {
                    var cd = ctx as Dictionary<string, object>;
                    if (cd != null && ReferenceEquals(KitShared.Get(cd, "unit"), unit)) Reset();
                }, 0, unit);
            battle.On("damageOutput", (ctx, _) =>
            {
                var c = (HpDamageCtx)ctx;
                if (!ReferenceEquals(c.source, unit) || !unit.alive || !unit.deployed || c.target == null
                    || c.target.side != "enemy" || !(c.amount > 0)) return;
                if (c.dmg == null || Damage.IsHpLoss(c.dmg) || c.dmg.type == "element") return;
                if (unit.profile.selfHealFilter != null && !unit.profile.selfHealFilter(c.dmg)) return;
                if (battle.time + 1e-9 >= windowEnd)
                {
                    limit = Math.Max(0, (int)Math.Floor(unit.s.blockCnt));
                    if (limit == 0) return;
                    windowEnd = battle.time + 0.05;
                    accepted = 0;
                }
                if (accepted >= limit) return;
                accepted++;
                queue.Add(unit.profile.selfHeal ?? 50);
                Schedule();
            }, -10, unit);
        }

        /// <summary>咒愈师（0.4）：damageApplied 上把对敌伤害按 healRatio 治疗一名友军（dmg.traitAlly 可指定那一名）。</summary>
        static void installIncantation(Battle battle, Unit unit)
        {
            battle.On("damageApplied", (ctx, _) =>
            {
                var c = (DamageAppliedCtx)ctx;
                if (!ReferenceEquals(c.source, unit) || !unit.alive || c.target == null || c.target.side != "enemy") return;
                // 原生 AssignDamageValueToBlackboard 的 assignRealDelta=false：用伤害值而不是掉血值。
                var ally = c.dmg != null && c.dmg.traitAlly != null ? c.dmg.traitAlly : battle.LowestHpAllyInRange(unit);
                if (ally != null)
                    battle.Heal(unit, ally, c.amount * (unit.profile.healRatio ?? 0.5),
                        new HealOpts { tags = new List<string> { "incantation" } });
            }, 0, unit);
        }

        /// <summary>工匠（geek）：每秒流失 hpDrain × 生命上限，非致命。</summary>
        static void installHpDrain(Battle battle, Unit unit)
        {
            battle.Every(1, (b, _) =>
            {
                if (!unit.alive || !unit.deployed) return;
                double loss = unit.s.maxHp * (unit.profile.hpDrain ?? 0.03);
                if (unit.hp - loss < 1) unit.hp = Math.Min(unit.hp, 1);
                else b.LoseHp(unit, loss, new LoseHpOpts { source = unit, silent = true });
            }, unit);
        }

        /// <summary>行商：每 interval 秒付 cost DP；付不起就撤离。付款前 merchantCost 可改写 / 取消，付款后 merchantPay。</summary>
        static void installMerchant(Battle battle, Unit unit)
        {
            double iv = unit.profile.merchantInterval ?? 3;
            double cost = unit.profile.merchantCost ?? 3;
            battle.Every(iv, (b, _) =>
            {
                if (!unit.alive || !unit.deployed) return;
                var pl = b.GetPlayer(unit.ownerId);
                if (pl == null) return;
                var ctx = P("unit", unit, "cost", cost);
                if (b.HasHook("merchantCost")) b.Emit("merchantCost", ctx);
                if (!unit.alive || !unit.deployed || Json.Truthy(Get(ctx, "cancel"))) return;
                double c = Get(ctx, "cost") is double cd && !double.IsNaN(cd) && !double.IsInfinity(cd) ? Math.Max(0, cd) : cost;
                if (pl.dp >= c)
                {
                    b.AddDp(unit.ownerId, -c);
                    b.Emit("merchantPay", P("unit", unit, "cost", c));
                }
                else b.Retreat(unit, "merchant");
            }, unit);
        }

        /// <summary>冲锋手：击杀敌人 +dpOnKill DP。</summary>
        static void installCharger(Battle battle, Unit unit)
        {
            battle.On("kill", (ctx, _) =>
            {
                var c = ctx as Dictionary<string, object>;
                var victim = c != null ? KitShared.Get(c, "victim") as Unit : null;
                if (c != null && ReferenceEquals(KitShared.Get(c, "killer"), unit) && victim != null && victim.side == "enemy")
                    battle.AddDp(unit.ownerId, unit.profile.dpOnKill ?? 1);
            }, 0, unit);
        }

        /// <summary>傀儡师切换动画的时长（秒）。</summary>
        public const double DOLL_SWITCH = 1;
        static readonly HashSet<string> DOLL_SWITCH_IMMUNE = new HashSet<string>(StringComparer.Ordinal)
        { "stun", "freeze", "sleep" };

        /// <summary>傀儡师：致命伤时切换成替身（20 s、阻挡 0、阻回），到时切回；切换动画期间不死。</summary>
        static void installDollkeeper(Battle battle, Unit unit)
        {
            double DollHpMul()
            {
                string tokId = null;
                foreach (var t in KitShared.ListOf(unit.def, "tokens") ?? new List<object>())
                {
                    string id = t as string ?? KitShared.Get(t, "tokenId") as string;
                    if (id != null && Regex.IsMatch(id, "shadow|doll")) { tokId = id; break; }
                }
                var tok = tokId != null ? battle.data.GetToken(tokId, unit.defId, null) : null;
                var stats = KitShared.Get(tok, "stats") as Dictionary<string, object>;
                double maxHp = stats != null && stats.TryGetValue("maxHp", out var mh) && mh is double md ? md : 0;
                double baseMax = unit.@base.TryGetValue("maxHp", out var bm) ? bm : 0;
                return maxHp > 0 ? Math.Max(0.05, maxHp / Math.Max(1, baseMax)) : 1;
            }
            Dictionary<string, object> At(Dictionary<string, object> extra)
            {
                var m = P("x", unit.x, "y", unit.y, "id", (double)unit.id);
                if (extra != null) foreach (var kv in extra) m[kv.Key] = kv.Value;
                return m;
            }
            void StartSwitch()
            {
                var sk = unit.skill;
                if (sk != null && sk.active && sk.kind != "passive") sk.End("substitute");
                foreach (var b in unit.buffs.ToList()) if (!string.IsNullOrEmpty(b.status)) battle.RemoveBuff(unit, b);
                unit.trait["dollSwitching"] = true;
                void Done() => unit.trait["dollSwitching"] = false;
                void Ended()
                {
                    Done();
                    if (!unit.alive || !unit.deployed) return;
                    unit.MarkDirty();
                    unit.hp = unit.s.maxHp;
                }
                battle.AddBuff(unit, P("key", "trait:dollSwitching", "duration", (double)DOLL_SWITCH,
                    "onExpire", (BuffHook)((buff, bobj, u) => Ended()),
                    "onRemove", (BuffHook)((buff, bobj, u) => Done()),
                    "flags", P("invulnerable", true, "noSp", true, "noHeal", true, "healFree", true,
                        "isolated", true, "disarm", true)));
            }
            void Leave()
            {
                if (!(unit.trait.TryGetValue("doll", out var dv) && Json.Truthy(dv))) return;
                unit.trait["doll"] = false;
                unit.form = null;
                if (!unit.alive || !unit.deployed) return;
                StartSwitch();
                unit.MarkDirty();
                unit.hp = unit.s.maxHp;
                battle.Fx("swap", At(null));
                if (battle.HasHook("dollSwap")) battle.Emit("dollSwap", P("unit", unit, "form", null));
            }
            bool Enter()
            {
                if ((unit.trait.TryGetValue("doll", out var dv) && Json.Truthy(dv)) || !unit.alive || !unit.deployed) return false;
                unit.trait["doll"] = true;
                StartSwitch();
                double dur = DOLL_SWITCH + (unit.profile.dollDuration ?? 20);
                double mul = DollHpMul();
                var mods = P("blockCnt", -99.0);
                if (mul != 1) mods["hpMul"] = mul;
                var flags = P("noSp", true);
                if (unit.profile.dollNoAttack) { flags["disarm"] = true; flags["silence"] = true; }
                battle.AddBuff(unit, P("key", "trait:substitute", "duration", dur, "visible", true,
                    "onExpire", (BuffHook)((buff, bobj, u) => Leave()),
                    "onRemove", (BuffHook)((buff, bobj, u) => Leave()),
                    "mods", mods, "flags", flags));
                battle.ReleaseBlocked(unit);
                unit.form = "doll";
                unit.MarkDirty();
                unit.hp = unit.s.maxHp;
                battle.Fx("substitute", At(P("form", "doll", "dur", dur)));
                if (battle.HasHook("dollSwap")) battle.Emit("dollSwap", P("unit", unit, "form", "doll"));
                return true;
            }
            battle.On("fatal", (ctx, _) =>
            {
                var c = (FatalCtx)ctx;
                if (!ReferenceEquals(c.unit, unit) || c.prevented) return;
                if (unit.trait.TryGetValue("dollSwitching", out var sv) && Json.Truthy(sv)) { c.prevented = true; return; }
                if (unit.trait.TryGetValue("doll", out var dv) && Json.Truthy(dv)) return;
                c.prevented = Enter();
            }, -100, unit);
            battle.On("dollSwitch", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (ReferenceEquals(KitShared.Get(c, "unit"), unit) && !Json.Truthy(KitShared.Get(c, "done")))
                    c["done"] = Enter();
            }, 0, unit);
            battle.On("beforeStatus", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (ReferenceEquals(KitShared.Get(c, "target"), unit)
                    && unit.trait.TryGetValue("dollSwitching", out var sv) && Json.Truthy(sv)
                    && DOLL_SWITCH_IMMUNE.Contains(KitShared.Get(c, "status") as string)) c["cancel"] = true;
            }, 0, unit);
            battle.On("death", (ctx, _) =>
            {
                var c = (Dictionary<string, object>)ctx;
                if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                unit.trait["doll"] = false;
                unit.trait["dollSwitching"] = false;
                if (!string.IsNullOrEmpty(unit.form)) { unit.form = null; battle.Fx("dollEnd", At(null)); }
            }, 0, unit);
        }

        /// <summary>解放者：未开技能时攻击力线性爬升（rampMax over rampTime），且不阻挡。</summary>
        static void installLibrator(Battle battle, Unit unit)
        {
            double rampMax = unit.profile.rampMax ?? 2;
            double rampTime = unit.profile.rampTime ?? 40;
            double rampInit = Math.Min(rampMax, unit.profile.rampInit ?? 0);
            void ApplyBlock()
            {
                if (unit.skill != null && unit.skill.active) battle.RemoveBuff(unit, "trait:libratorBlock");
                else
                {
                    battle.AddBuff(unit, P("key", "trait:libratorBlock", "mods", P("blockCnt", -99.0)));
                    battle.ReleaseBlocked(unit);
                }
            }
            unit.trait["ramp"] = 0.0;
            battle.Every(1, (b, _) =>
            {
                if (!unit.alive || !unit.deployed || (unit.skill != null && unit.skill.active)) return;
                double ramp = Math.Min(rampMax, TraitNum(unit, "ramp", 0) + rampMax / rampTime);
                SetTrait(unit, "ramp", ramp);
                b.AddBuff(unit, P("key", "trait:libratorRamp", "mods", P("atkPct", ramp)));
            }, unit);
            void ApplyRamp()
            {
                double ramp = TraitNum(unit, "ramp", 0);
                if (ramp > 0) battle.AddBuff(unit, P("key", "trait:libratorRamp", "mods", P("atkPct", ramp)));
                else battle.RemoveBuff(unit, "trait:libratorRamp");
            }
            battle.On("deploy", (ctx, _) =>
            {
                if (!CtxUnitIs(ctx, unit)) return;
                SetTrait(unit, "ramp", rampInit);
                ApplyRamp();
                ApplyBlock();
            }, 0, unit);
            battle.On("skillStart", (ctx, _) => { if (CtxUnitIs(ctx, unit)) ApplyBlock(); }, 0, unit);
            battle.On("skillEnd", (ctx, _) =>
            {
                if (!CtxUnitIs(ctx, unit)) return;
                SetTrait(unit, "ramp", 0);
                ApplyRamp();
                ApplyBlock();
            }, 0, unit);
        }

        /// <summary>阵法术师：未开技能时 +guardDef% DEF / +guardRes RES。</summary>
        static void installPhalanx(Battle battle, Unit unit)
        {
            void Apply()
            {
                if (unit.skill != null && unit.skill.active) battle.RemoveBuff(unit, "trait:phalanxGuard");
                else
                    battle.AddBuff(unit, P("key", "trait:phalanxGuard",
                        "mods", P("defPct", unit.profile.guardDef ?? 2, "resFlat", unit.profile.guardRes ?? 20)));
            }
            battle.On("deploy", (ctx, _) => { if (CtxUnitIs(ctx, unit)) Apply(); }, 0, unit);
            battle.On("skillStart", (ctx, _) => { if (CtxUnitIs(ctx, unit)) Apply(); }, 0, unit);
            battle.On("skillEnd", (ctx, _) => { if (CtxUnitIs(ctx, unit)) Apply(); }, 0, unit);
        }

        /// <summary>执旗手：技能期间不阻挡。</summary>
        static void installBearer(Battle battle, Unit unit)
        {
            battle.On("skillStart", (ctx, _) =>
            {
                if (!CtxUnitIs(ctx, unit)) return;
                battle.AddBuff(unit, P("key", "trait:bearer", "mods", P("blockCnt", -99.0)));
                battle.ReleaseBlocked(unit);
            }, 0, unit);
            battle.On("skillEnd", (ctx, _) => { if (CtxUnitIs(ctx, unit)) battle.RemoveBuff(unit, "trait:bearer"); }, 0, unit);
        }

        /// <summary>伏击客：闪避 + 嘲讽 −1。</summary>
        static void installStalker(Battle battle, Unit unit)
        {
            double p = unit.profile.dodge ?? 0.5;
            battle.AddBuff(unit, P("key", "trait:stalker",
                "mods", P("dodgePhys", p, "dodgeArts", p, "taunt", -1.0), "persist", true, "allowDead", true));
        }

        /// <summary>战术家：部署时在战术点放出援军（base × 0.7 生命 / 0.5 攻击）。</summary>
        static void installTactician(Battle battle, Unit unit)
        {
            void Spawn()
            {
                if (!unit.alive || !unit.deployed) return;
                if (unit.trait.TryGetValue("reinforcement", out var rv) && rv is Unit reinf && reinf.alive) return;
                var tile = battle.FindTacticalPoint(unit);
                if (tile == null) return;
                var def = P("name", "援军", "stats", P(
                    "maxHp", (unit.@base.TryGetValue("maxHp", out var bp) ? bp : 0) * 0.7,
                    "atk", (unit.@base.TryGetValue("atk", out var ba) ? ba : 0) * 0.5,
                    "def", unit.@base.TryGetValue("def", out var bd) ? bd : 0,
                    "magicResistance", 0.0, "blockCnt", 1.0, "baseAttackTime", 1.2, "attackSpeed", 100.0,
                    "respawnTime", 999.0, "cost", 0.0),
                    "rangeGrid", KitShared.L(KitShared.L(0.0, 0.0)), "dmgType", "phys",
                    "attackKind", "melee", "profession", "TOKEN");
                unit.trait["reinforcement"] = battle.SpawnToken(unit, "token_tactician_reinforce", tile[0], tile[1], P("def", def));
            }
            battle.On("deploy", (ctx, _) => { if (CtxUnitIs(ctx, unit)) Spawn(); }, 0, unit);
        }

        /// <summary>吟游者生命回复速度 buff 的刷新周期与寿命。</summary>
        public const double BARD_REGEN_IV = 0.25, BARD_REGEN_DUR = 0.5;

        /// <summary>吟游者：不攻击，范围内所有友军获得生命回复速度（攻击力 × auraRatio）。</summary>
        static void installBard(Battle battle, Unit unit)
        {
            battle.Every(BARD_REGEN_IV, (b, _) =>
            {
                // 持续回复是光环：眩晕不停它
                if (!unit.alive || !unit.deployed || unit.hidden) return;
                double v = unit.s.atk * (unit.profile.auraRatio ?? 0.1);
                foreach (var ally in b.AlliesInGrid(unit)) KitShared6.BardRegen(b, unit, ally, v, BARD_REGEN_DUR);
            }, unit);
        }

        /// <summary>领主（skywalker）：可阻挡飞行单位。</summary>
        static void installSkywalker(Battle battle, Unit unit)
        {
            battle.AddBuff(unit, P("key", "trait:skywalker", "flags", P("blockFly", true), "persist", true, "allowDead", true));
        }

        // =============================================================================================================
        // TUNE（trait 文本 / 黑板里的调参）

        static readonly Regex RX_JUMP_ALLY = new Regex(@"在(\d+)个友方单位间跳跃");
        static readonly Regex RX_JUMP_ENEMY = new Regex(@"在(\d+)个敌人间跳跃");
        static readonly Regex RX_HEAL_DOWN = new Regex(@"治疗量降低(\d+)%");
        static readonly Regex RX_DMG_DOWN = new Regex(@"伤害降低(\d+)%");
        static readonly Regex RX_RING3 = new Regex(@"同时恢复三个|同时恢复3个");

        /// <summary>shared/plugins/textNumber.js textFinite：文本里捕获的有限数，没有捕获用 fallback（NaN = 没有）。</summary>
        public static double TextFinite(object text, Regex re, double fallback)
            => TextNumber.TextFinite(text, re, fallback);

        /// <summary>
        /// textNumber.js textCount：文本里的计数，封顶 max(10 × 官方最大值, 64)。
        /// </summary>
        public static double TextCount(object text, Regex re, double fallback, string patternId)
            => TextNumber.TextCount(text, re, fallback, patternId);

        delegate Dictionary<string, object> TuneFn(Dictionary<string, object> tb, Dictionary<string, object> def, Dictionary<string, object> p);

        static double N(Dictionary<string, object> d, string k, double dflt)
            => d != null && d.TryGetValue(k, out var v) && v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : dflt;

        static bool Has(Dictionary<string, object> d, string k) => d != null && d.ContainsKey(k) && d[k] != null;

        static Dictionary<string, object> CopyHeal(Dictionary<string, object> p)
        {
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            if (p != null && p.TryGetValue("heal", out var h) && h is Dictionary<string, object> hd)
                foreach (var kv in hd) o[kv.Key] = kv.Value;
            return o;
        }

        static readonly Dictionary<string, TuneFn> TUNE = new Dictionary<string, TuneFn>(StringComparer.Ordinal)
        {
            ["fastshot"] = (tb, def, p) => P("flyScale", N(tb, "atk_scale", 1)),
            ["bombarder"] = (tb, def, p) => P(
                "shockScale", N(tb, "attack@append_atk_scale", 0.5),
                "shockTimes", N(tb, "attack@times", 2)),
            // PRTS 溅射半径一览 特殊: 格雷伊 1.0（否则 1.1）
            ["splashcaster"] = (tb, def, p) =>
                (Convert.ToString(Get(def, "charId"), System.Globalization.CultureInfo.InvariantCulture) ?? "") == "char_253_greyy"
                    ? P("splashRadius", 1.0) : P(),
            ["hunter"] = (tb, def, p) => P("ammoMax", N(tb, "value", 8), "ammoScale", N(tb, "atk_scale", 1.2)),
            ["reaperrange"] = (tb, def, p) => P(
                "frontScale", N(tb, "atk_scale", 1.5),
                "frontGrid", Get(Get(Get(def, "raw") as Dictionary<string, object>, "trait") as Dictionary<string, object>, "rangeGrid")),
            ["funnel"] = (tb, def, p) => P("funnel", P(
                "init", N(tb, "init_atk_scale", 0.2),
                "delta", N(tb, "delta_atk_scale", 0.15),
                "max", N(tb, "max_atk_scale", 1.1))),
            ["mystic"] = (tb, def, p) => P("storeMax", N(tb, "times", 3)),
            ["phalanx"] = (tb, def, p) => P("guardDef", N(tb, "def", 2), "guardRes", N(tb, "magic_resistance", 20)),
            ["healer"] = (tb, def, p) =>
            {
                var h = CopyHeal(p);
                h["farMul"] = N(tb, "heal_scale", 0.8);
                return P("heal", h);
            },
            ["wandermedic"] = (tb, def, p) =>
            {
                var h = CopyHeal(p);
                h["elementHealRatio"] = N(tb, "ep_heal_ratio", 0.5);
                return P("heal", h);
            },
            ["incantationmedic"] = (tb, def, p) => P("healRatio", N(tb, "scale", 0.5)),
            ["chainhealer"] = (tb, def, p) =>
            {
                var o = CopyHeal(p);
                double jumped = TextCount(Get(def, "trait"), RX_JUMP_ALLY, double.NaN, "jump-ally");
                if (jumped > 0) o["count"] = jumped; // loop-cap: textCount jump-ally
                double pct = TextFinite(Get(def, "trait"), RX_HEAL_DOWN, double.NaN);
                if (!double.IsNaN(pct) && !double.IsInfinity(pct)) o["falloff"] = pct / 100;
                if (Has(tb, "attack@chain.max_target")) o["count"] = N(tb, "attack@chain.max_target", NumOf(o, "count"));
                if (Has(tb, "attack@chain.atk_scale")) o["falloff"] = 1 - N(tb, "attack@chain.atk_scale", 1 - NumOf(o, "falloff"));
                return P("heal", o);
            },
            ["ringhealer"] = (tb, def, p) =>
            {
                var h = CopyHeal(p);
                h["count"] = RX_RING3.IsMatch(Convert.ToString(Get(def, "trait"), System.Globalization.CultureInfo.InvariantCulture) ?? "")
                    ? (object)3.0 : (h.ContainsKey("count") ? h["count"] : (object)3.0);
                return P("heal", h);
            },
            ["chain"] = (tb, def, p) =>
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                if (p != null && p.TryGetValue("chain", out var c) && c is Dictionary<string, object> cd)
                    foreach (var kv in cd) o[kv.Key] = kv.Value;
                double jumped = TextCount(Get(def, "trait"), RX_JUMP_ENEMY, double.NaN, "jump-enemy");
                if (jumped > 0) o["count"] = jumped; // loop-cap: textCount jump-enemy
                double pct = TextFinite(Get(def, "trait"), RX_DMG_DOWN, double.NaN);
                if (!double.IsNaN(pct) && !double.IsInfinity(pct)) o["falloff"] = pct / 100;
                if (Has(tb, "attack@max_target")) o["count"] = N(tb, "attack@max_target", NumOf(o, "count"));
                if (Has(tb, "attack@sluggish")) o["sluggish"] = N(tb, "attack@sluggish", NumOf(o, "sluggish"));
                if (Has(tb, "attack@chain.atk_scale")) o["falloff"] = 1 - N(tb, "attack@chain.atk_scale", 1 - NumOf(o, "falloff"));
                return P("chain", o);
            },
            ["slower"] = (tb, def, p) => P("onHitStatus", P("key", "sluggish", "duration", N(tb, "sluggish", 0.8))),
            ["underminer"] = (tb, def, p) =>
                tb != null && tb.ContainsKey("atk") && tb["atk"] != null && tb.ContainsKey("duration") && tb["duration"] != null
                    ? P("onHitStatus", P("key", "weaken", "duration", N(tb, "duration", 2),
                        "value", Math.Abs(N(tb, "atk", 0.1))))
                    : P(),
            ["bard"] = (tb, def, p) => P("auraRatio", N(tb, "attack@atk_to_hp_recovery_ratio", 0.1)),
            ["hammer"] = (tb, def, p) => P(
                "splashScale", N(tb, "attack@atk_scale_2", 0.5),
                "splashRadius", N(tb, "attack@ability_range_radius", 1)),
            ["instructor"] = (tb, def, p) => P("unblockedScale", N(tb, "atk_scale", 1.2)),
            ["librator"] = (tb, def, p) => P(
                "rampMax", N(tb, "atk", 2), "rampTime", N(tb, "max_stack_cnt", 40), "rampInit", N(tb, "init_atk", 0)),
            ["lord"] = (tb, def, p) => P("rangedScale", N(tb, "atk_scale", 0.8)),
            ["musha"] = (tb, def, p) => P("selfHeal", N(tb, "value", 50)),
            ["reaper"] = (tb, def, p) => P("selfHeal", N(tb, "value", 50)),
            ["charger"] = (tb, def, p) => P("dpOnKill", N(tb, "cost", 1)),
            ["tactician"] = (tb, def, p) => P("reinforceScale", N(tb, "atk_scale", 1.5)),
            ["dollkeeper"] = (tb, def, p) => P("dollDuration", N(tb, "duration", 20)),
            ["geek"] = (tb, def, p) => P("hpDrain", N(tb, "hp_ratio", 0.03)),
            ["merchant"] = (tb, def, p) => P(
                "merchantInterval", N(tb, "interval", 3), "merchantCost", Math.Abs(N(tb, "cost", -3))),
            ["stalker"] = (tb, def, p) => P("dodge", N(tb, "prob", 0.5)),
        };

        static double NumOf(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is double x ? x : double.NaN;

        static readonly Dictionary<string, string> PRIORITY_ALIASES = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["FLY_FIRST"] = "fly", ["fly"] = "fly", ["LOW_DEF"] = "lowDef", ["lowDef"] = "lowDef", ["lowestDef"] = "lowDef",
            ["RANGED"] = "ranged", ["ranged"] = "ranged", ["lowestHp"] = "lowestHp", ["highestHp"] = "highestHp",
            ["nearest"] = "nearest", ["farthest"] = "farthest",
        };

        // =============================================================================================================
        // resolveProfile

        static object Get(Dictionary<string, object> d, string k) => Json.Get(d, k);

        static string StrOf(object v) => v == null ? null : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);

        static void Merge(Dictionary<string, object> into, Dictionary<string, object> from)
        {
            if (from == null) return;
            foreach (var kv in from) into[kv.Key] = kv.Value;
        }

        /// <summary>
        /// 解析一个单位 def 的攻击档案。kitTrait（可选）最后覆盖一切。
        /// 返回的是一张与 JS profile 同形的扁平表；ToProfile 负责装进 UnitProfile。
        /// </summary>
        public static Dictionary<string, object> ResolveProfile(Dictionary<string, object> def, Dictionary<string, object> kitTrait = null)
        {
            def = def ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string profession = StrOf(Get(def, "profession"));
            if (profession == null || !PROFESSION_DEFAULTS.TryGetValue(profession, out var prof))
                prof = PROFESSION_DEFAULTS["WARRIOR"];

            string subId = StrOf(Get(def, "subProf"));
            Dictionary<string, object> sub = null;
            if (!string.IsNullOrEmpty(subId)) SUB.TryGetValue(subId, out sub);
            sub = sub ?? new Dictionary<string, object>(StringComparer.Ordinal);

            object tbRaw = Get(def, "traitBb");
            var tb = tbRaw as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);

            var p = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sub"] = string.IsNullOrEmpty(subId) ? null : subId,
                ["attack"] = "melee", ["dmgType"] = "phys", ["projectile"] = "none", ["canHitFly"] = false,
                ["maxTargets"] = 1.0, ["hitAllBlocked"] = false, ["allInRange"] = false, ["splashRadius"] = 0.0,
                ["splashScale"] = 1.0, ["splashOthersOnly"] = false, ["groundOnly"] = false, ["hits"] = 1.0,
                ["chain"] = null, ["heal"] = null, ["priority"] = null, ["noAttack"] = false,
                ["noAttackUnlessSkill"] = false, ["noHeal"] = false, ["blockFly"] = false,
            };
            Merge(p, prof);
            Merge(p, sub);
            // JS 的对象字面量 `{ ...prof, ...sub, tb }` 里 tb 是简写属性（profile.tb = 特性黑板），不是展开
            p["tb"] = tb;

            if (!string.IsNullOrEmpty(subId) && TUNE.TryGetValue(subId, out var tune))
                Merge(p, tune(tb, def, p));

            // data 提供的字段（build-data 从特性文本解析）优先于表里的默认值；
            // 但 'none'（无普通攻击：阵法术师 / 解放者 / 吟游者）与 'heal' 类仍由表决定攻击形态。
            string ak = Get(def, "attackKind") != null ? (StrOf(Get(def, "attackKind")) ?? "").ToLowerInvariant() : null;
            object dmgTypeDef = Get(def, "dmgType");
            if (dmgTypeDef != null) p["dmgType"] = dmgTypeDef;
            if (ak == "ranged" || ak == "melee")
            {
                p["attack"] = ak;
                if (Get(def, "projectile") != null) p["projectile"] = Get(def, "projectile");
                object fly = Get(def, "canHitFly");
                if (fly != null) p["canHitFly"] = Json.Truthy(fly);
                else p["canHitFly"] = Equals(p["attack"], "ranged") || Json.Truthy(p["canHitFly"]);
            }
            else if (ak == "heal")
            {
                p["attack"] = "ranged";
                p["dmgType"] = "heal";
            }
            else if (ak == "none")
            {
                if (!Json.Truthy(p["noAttack"]) && !Json.Truthy(p["noAttackUnlessSkill"])) p["noAttackUnlessSkill"] = true;
            }
            object tp = Get(def, "targetPriority");
            if (tp != null)
            {
                string tps = StrOf(tp);
                p["priority"] = tps != null && PRIORITY_ALIASES.TryGetValue(tps, out var alias) ? alias : tp;
            }
            object sr = Get(def, "splashRadius");
            if (sr != null && BattleUtil.Fin(sr, 0) > 0) p["splashRadius"] = sr;

            // 回环射手总是扔回旋镖：data 的通用远程 projectile（'arrow'，build-data 默认值）会把往返飞行变成普通射击
            if (Json.Truthy(Get(p, "boomerang")) && Equals(p["attack"], "ranged")) p["projectile"] = "boomerang";

            if (Equals(Get(def, "type"), "token"))
            {
                if (Equals(p["dmgType"], "heal"))
                {
                    if (p["heal"] == null) p["heal"] = P("mode", "single");
                }
                var stats = Get(def, "stats") as Dictionary<string, object>;
                if (stats != null && stats.TryGetValue("atk", out var atk) && BattleUtil.Fin(atk, 1) <= 0) p["noAttack"] = true;
            }
            if (Equals(p["dmgType"], "heal") && p["heal"] == null && !Json.Truthy(p["noAttack"]))
                p["heal"] = P("mode", "single");
            if (!Equals(p["dmgType"], "heal") && p["heal"] != null) p["heal"] = null;
            if (Equals(p["dmgType"], "none")) p["noAttack"] = true;
            // 要塞分支只打地面溅射：data 的通用远程默认值会让它打到空中
            if (Json.Truthy(Get(p, "fortress")) || Json.Truthy(p["groundOnly"]))
            {
                p["canHitFly"] = false;
                p["groundOnly"] = true;
            }
            Merge(p, kitTrait);
            // 锁定攻击范围的 AoE（阵法术师 / 轰击术师）同时打范围内的所有敌人、没有投射物
            if (Json.Truthy(Get(p, "rangeAoe")))
            {
                p["allInRange"] = true;
                if (Equals(p["attack"], "ranged")) p["projectile"] = "beam";
            }
            return p;
        }

        // =============================================================================================================
        // 扁平表 → UnitProfile

        static bool B(Dictionary<string, object> p, string k) => Json.Truthy(Get(p, k));

        static double? DN(Dictionary<string, object> p, string k)
            => p != null && p.TryGetValue(k, out var v) && v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : (double?)null;

        static HealInfo HealOf(object v)
        {
            if (!(v is Dictionary<string, object> h)) return null;
            var o = new HealInfo { mode = StrOf(Get(h, "mode")) };
            o.count = h.TryGetValue("count", out var c) && c is double cd ? cd : (double?)null;
            o.falloff = h.TryGetValue("falloff", out var f) && f is double fd ? fd : (double?)null;
            o.hpAtMost = h.TryGetValue("hpAtMost", out var hp) && hp is double hpd ? hpd : (double?)null;
            o.farMul = h.TryGetValue("farMul", out var fm) && fm is double fmd ? fmd : (double?)null;
            o.nearDist = h.TryGetValue("nearDist", out var nd) && nd is double ndd ? ndd : (double?)null;
            o.elementHealRatio = h.TryGetValue("elementHealRatio", out var er) && er is double erd ? erd : 0;
            return o;
        }

        /// <summary>攻击档案里的 heal 描述（dict）→ HealInfo。</summary>
        public static HealInfo HealInfoOf(object v) => HealOf(v);

        static ChainSpec ChainOf(object v)
        {
            if (!(v is Dictionary<string, object> c)) return null;
            return new ChainSpec
            {
                count = c.TryGetValue("count", out var a) && a is double ad ? ad : (double?)null,
                falloff = c.TryGetValue("falloff", out var b) && b is double bd ? bd : (double?)null,
                radius = c.TryGetValue("radius", out var r) && r is double rd ? rd : (double?)null,
                sluggish = c.TryGetValue("sluggish", out var s) && s is double sd ? sd : (double?)null,
            };
        }

        static HitStatusSpec StatusOf(object v)
        {
            if (!(v is Dictionary<string, object> s)) return null;
            return new HitStatusSpec
            {
                key = StrOf(Get(s, "key")),
                duration = s.TryGetValue("duration", out var d) && d is double dd ? dd : 0,
                value = s.TryGetValue("value", out var x) && x is double xd ? xd : (double?)null,
            };
        }

        static FunnelSpec FunnelOf(object v)
        {
            if (!(v is Dictionary<string, object> f)) return null;
            return new FunnelSpec
            {
                init = f.TryGetValue("init", out var a) && a is double ad ? ad : 0.2,
                delta = f.TryGetValue("delta", out var b) && b is double bd ? bd : 0.15,
                max = f.TryGetValue("max", out var c) && c is double cd ? cd : 1.1,
            };
        }

        /// <summary>把 ResolveProfile 的扁平表装进 UnitProfile（ai / targeting / skills 的读面）。</summary>
        public static UnitProfile ToProfile(Dictionary<string, object> p)
        {
            var u = new UnitProfile();
            if (p == null) return u;
            u.sub = StrOf(Get(p, "sub"));
            u.attack = StrOf(Get(p, "attack"));
            u.dmgType = StrOf(Get(p, "dmgType"));
            u.projectile = StrOf(Get(p, "projectile"));
            u.canHitFly = B(p, "canHitFly");
            u.maxTargets = Get(p, "maxTargets") is double mt ? mt : 1;
            u.hitAllBlocked = B(p, "hitAllBlocked");
            u.allInRange = B(p, "allInRange");
            u.rangeAoe = B(p, "rangeAoe");
            u.splashRadius = Get(p, "splashRadius") is double sr ? sr : 0;
            u.splashScale = Get(p, "splashScale") is double ss ? ss : 1;
            u.splashOthersOnly = B(p, "splashOthersOnly");
            u.splashHitsFly = B(p, "splashHitsFly");
            u.fortressMeleeSplash = B(p, "fortressMeleeSplash");
            u.hitSleep = B(p, "hitSleep");
            u.dollHitsFly = B(p, "dollHitsFly");
            u.blockFree = B(p, "blockFree");
            u.groundOnly = B(p, "groundOnly");
            u.hits = Get(p, "hits") is double h ? h : 1;
            u.chain = ChainOf(Get(p, "chain"));
            u.heal = HealOf(Get(p, "heal"));
            u.priority = StrOf(Get(p, "priority"));
            u.noAttack = B(p, "noAttack");
            u.noAttackUnlessSkill = B(p, "noAttackUnlessSkill");
            u.noHeal = B(p, "noHeal");
            u.selfHealFilter = Get(p, "selfHealFilter") as Func<DamageInfo, bool>;
            u.blockFly = B(p, "blockFly");
            u.fortress = B(p, "fortress");
            u.boomerang = B(p, "boomerang");
            u.dollNoAttack = B(p, "dollNoAttack");
            u.hitDmgMul = Get(p, "hitDmgMul") is double hd ? hd : 0;
            u.funnelBodyHits = Get(p, "funnelBodyHits") is double fb ? fb : 1;
            u.skillDmgMul = Get(p, "skillDmgMul") is double sd ? sd : 1;
            u.atkScale = DN(p, "atkScale");
            u.healScale = DN(p, "healScale");
            u.dmgMul = Get(p, "dmgMul");
            u.onHitStatus = StatusOf(Get(p, "onHitStatus"));
            u.hitsFn = Get(p, "hitsFn") as Func<IAiBattle, Unit, AttackInfo, double>;
            u.rangeTiles = B(p, "rangeTiles");
            u.funnelMul = Get(p, "funnelMul") as Func<IAiBattle, Unit, Unit, double>;
            u.afterHit = Get(p, "afterHit") as Func<IAiBattle, Unit, Unit, AfterHitCtx, object>;
            u.onEachHit = Get(p, "onEachHit") as Func<IAiBattle, Unit, Unit, AttackHitCtx, object>;
            u.afterAttack = Get(p, "afterAttack") as Func<IAiBattle, Unit, List<Unit>, object>;
            u.canAttackFn = Get(p, "canAttack") as Func<IAiBattle, Unit, bool>;
            u.storeEnergy = Get(p, "storeEnergy") as Func<IAiBattle, Unit, bool>;
            u.releaseEnergy = Get(p, "releaseEnergy") as Func<IAiBattle, Unit, double>;
            u.skipEnemy = Get(p, "skipEnemy") as Func<Unit, bool>;
            u.healThrough = Get(p, "healThrough") as Func<Unit, Unit, bool>;
            if (Get(p, "melee") is bool melee) u.melee = melee;
            if (Get(p, "attackMoves") is bool moves) u.attackMoves = moves;
            u.deferHit = B(p, "deferHit");
            u.shot = StrOf(Get(p, "shot"));
            u.tags = Get(p, "tags") is List<string> tags ? tags : null;
            // TUNE 调参
            u.flyScale = DN(p, "flyScale");
            u.shockScale = DN(p, "shockScale");
            u.shockTimes = DN(p, "shockTimes");
            u.ammoMax = DN(p, "ammoMax");
            u.ammoScale = DN(p, "ammoScale");
            u.frontScale = DN(p, "frontScale");
            u.frontGrid = Get(p, "frontGrid");
            u.storeMax = DN(p, "storeMax");
            u.guardDef = DN(p, "guardDef");
            u.guardRes = DN(p, "guardRes");
            u.healRatio = DN(p, "healRatio");
            u.selfHeal = DN(p, "selfHeal");
            u.auraRatio = DN(p, "auraRatio");
            u.rampMax = DN(p, "rampMax");
            u.rampTime = DN(p, "rampTime");
            u.rampInit = DN(p, "rampInit");
            u.rangedScale = DN(p, "rangedScale");
            u.unblockedScale = DN(p, "unblockedScale");
            u.reinforceScale = DN(p, "reinforceScale");
            u.dollDuration = DN(p, "dollDuration");
            u.hpDrain = DN(p, "hpDrain");
            u.merchantInterval = DN(p, "merchantInterval");
            u.merchantCost = DN(p, "merchantCost");
            u.dodge = DN(p, "dodge");
            u.dpOnKill = DN(p, "dpOnKill");
            u.funnel = FunnelOf(Get(p, "funnel"));
            if (Get(p, "install") is InstallRef ir)
            {
                u.installName = ir.name;
                u.install = ir.fn;
            }
            else if (Get(p, "install") is Action<Battle, Unit> kitInstall)
                u.install = kitInstall; // kit trait 自带的 install（veen 的 trait 等）
            return u;
        }

        /// <summary>players.js 的 `if (u.profile.install) profile.install(this, u)`。</summary>
        public static void Install(Battle battle, Unit unit)
        {
            var fn = unit?.profile?.install;
            if (fn != null) fn(battle, unit);
        }

        // =============================================================================================================
        // 方位判定（reaperrange 用）

        /// <summary>目标（它的整个 body：巨型敌人的每一格）是否落在单位周围 grid 的某一格上（单位朝向坐标系）。</summary>
        public static bool InTraitGrid(Unit unit, Unit target, object grid)
        {
            return Body.BodyInRange(target, Targeting.AbsoluteRangeKeys(grid, unit.tileR, unit.tileC, unit.dir, 0));
        }

        /// <summary>
        /// reaperrange 的默认正面判定：目标站在单位所在的那一行上、且沿朝向在单位前方或平齐（巨型敌人任一格满足即可）。
        /// </summary>
        public static bool OnFrontLine(Unit unit, Unit target)
        {
            var fwd = unit.fwd;
            int Lateral(int r, int c) => Dir.ToLocal(r - unit.tileR, c - unit.tileC, unit.dir).r;
            int RoundJs(double v) => (int)Math.Floor(v + 0.5); // JS Math.round
            if (!((IBodyUnit)target).hitArea.HasValue)
            {
                return Lateral(RoundJs(target.y), RoundJs(target.x)) == 0
                    && (target.x - unit.x) * fwd.c + (target.y - unit.y) * fwd.r >= 0;
            }
            foreach (int k in Body.BodyKeys(target))
            {
                int r = (int)Math.Floor(k / (double)Constants.COLS), c = k % Constants.COLS;
                if (Lateral(r, c) == 0 && (c - unit.tileC) * fwd.c + (r - unit.tileR) * fwd.r >= 0) return true;
            }
            return false;
        }
    }
}
