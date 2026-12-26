// Stronghold.Sim / Kits/TokenKits2.cs
//
// 逐行移植自原工程 server/sim/content/tokens.js 的**复杂**五支 token kit：
//   斯卡蒂的海嗣（seaborn）、狼群（wolfPack）、流形（manifold）、爬行号·防护单元（catShield）、炎佑（yanyouKit）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class TokenKits
    {
        /// <summary>凯瑟琳 S1 岁月锻打读取的屏障键（tokens.js CAT_SHIELD_KEY）。</summary>
        public const string CAT_SHIELD_KEY = "cathy:shield";

        static readonly Regex RX_ATK_SCALE = new Regex("atk_scale$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        static readonly Regex RX_AT_MOST = new Regex(@"至多(\d+)只", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        static readonly Regex RX_INITIAL = new Regex(@"初始(两|二|\d+)只", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        // =============================================================================================================
        // 斯卡蒂的海嗣（浊心斯卡蒂 天赋 远古血亲）

        static Dictionary<string, object> Seaborn(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            double life = Num(Get(TokenCore.TalentBb(def, "duration"), "duration"));
            double healRatio = Num(Get(Get(def, "traitBb"), "attack@atk_to_hp_recovery_ratio"));
            double dmgScale = Num(Get(bb, "atk_scale"));
            double inspire = Num(Get(bb, "atk"));
            return M("skill", null,
                "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    TokenCore.OnDeploy(battle, unit, _ =>
                    {
                        unit.mem["pulseAcc"] = 0.0;
                        if (!TokenCore.Managed(unit)) TokenCore.ScheduleLifetime(battle, unit, life);
                    });
                    TokenCore.EnableRespawn(battle, unit, u => u.@base["respawnTime"], true, true);
                    battle.On("tick", (ctx, _) =>
                    {
                        if (!unit.alive || !unit.deployed || !unit.canAct || TokenCore.Managed(unit)) return;
                        double acc = KitShared.Num(unit.mem.TryGetValue("pulseAcc", out var pv) ? pv : null, 0) + ctxDt(ctx);
                        if (acc < 1 - 1e-9) { unit.mem["pulseAcc"] = acc; return; }
                        unit.mem["pulseAcc"] = acc - 1;
                        var o = TokenCore.OwnerOf(unit);
                        double atk = TokenCore.OwnerAtk(unit);
                        var keys = unit.rangeKeySet ?? new HashSet<int>(unit.rangeKeys ?? new List<int>());
                        bool skillOn = o != null && o.alive && o.skill != null && o.skill.active && o.skill.kind != "passive";
                        if (skillOn)
                        {
                            foreach (var e in TokenCore.EnemiesOnKeys(battle, keys))
                                battle.DealDamage(unit, e, battle.MakeDamage(M("amount", atk * dmgScale, "type", "true",
                                    "isSkill", true, "canDodge", false, "tags", KitShared.Tags("seaborn"))));
                            if (inspire > 0)
                                foreach (var a in battle.AlliesInGrid(unit))
                                {
                                    if (ReferenceEquals(a, unit) || ReferenceEquals(a, o)) continue; // 自身不受鼓舞影响
                                    battle.AddBuff(a, M("key", "inspire:" + o.id, "duration", 1.25, "refresh", "replace",
                                        "mods", M("atkFlat", atk * inspire), "source", unit));
                                }
                        }
                        else if (healRatio > 0)
                        {
                            var ownerKeys = o != null && o.alive && o.deployed
                                ? (o.rangeKeySet ?? new HashSet<int>(o.rangeKeys ?? new List<int>()))
                                : null;
                            foreach (var a in battle.AlliesInGrid(unit))
                            {
                                if (ReferenceEquals(a, unit)) continue;
                                if (ownerKeys != null && ownerKeys.Contains(a.tileR * Constants.COLS + a.tileC)) continue;
                                KitShared6.BardRegen(battle, o ?? unit, a, atk * healRatio, 1.25);
                            }
                        }
                    }, 0, unit);
                }));
        }

        /// <summary>hook ctx 的 dt（tick 事件是 Dictionary；其它为 0）。</summary>
        static double ctxDt(object ctx)
            => ctx is Dictionary<string, object> d && d.TryGetValue("dt", out var v) ? KitShared.Num(v) : 0;

        // =============================================================================================================
        // 狼群（伺夜 天赋 狼群领袖/狼群天性；S3 bb 在 token 上）

        static Dictionary<string, object> WolfPack(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            var leader = TokenHolds.WolfLeader(def);
            var lb = O(leader, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double interval = TokenHolds.WolfShadowInterval(def);
            double perBlock = Num(KitShared.Get(lb, "vigil_wolf_t_1_enhance[trigger].block_cnt")
                                  ?? Get(lb, "block_cnt"), 1);
            double maxShadows = KitShared3.TextCount(Get(leader, "description"), RX_AT_MOST,
                1 + Num(Get(lb, "vigil_wolf_t_1_enhance[trigger].max_stack_cnt")), "at-most-pack");
            double defPen = Num(Get(TokenCore.TalentBb(def, "def_penetrate_fixed"), "def_penetrate_fixed"));
            double guardMul = Num(Get(Get(TokenCore.TalentWith(def, "prob"), "bb"), "damage_scale"), 1);
            string s3Key = bb != null ? bb.Keys.FirstOrDefault(k => RX_ATK_SCALE.IsMatch(k)) : null;
            double s3Scale = s3Key != null ? Num(Get(bb, s3Key)) : 0;

            void SetShadows(Battle battle, Unit unit, double n)
            {
                unit.mem["shadows"] = n;
                battle.AddBuff(unit, M("key", "wolf:shadows", "persist", true, "allowDead", true, "refresh", "replace",
                    "mods", M("blockCnt", n * perBlock)));
            }

            return M("skill", null,
                "trait", M("hitsFn", (Func<IAiBattle, Unit, AttackInfo, double>)((b, u, info) =>
                    Math.Max(1, u.mem.TryGetValue("shadows", out var sv) ? KitShared.Num(sv, 1) : 1))),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    unit.mem["wolfCapacity"] = maxShadows; // 快照的 wolves（血量条下的狼影点）
                    // 初始狼影：伺夜天赋文本（“初始两只”），否则最大值少一
                    var o0 = TokenCore.OwnerOf(unit);
                    var ownerTalents = o0 != null && o0.def != null
                        ? KitShared.Get(o0.def, "talents") as List<object> : null;
                    var ot = string.Join(" ", (ownerTalents ?? new List<object>())
                        .OfType<Dictionary<string, object>>()
                        .Select(t => Convert.ToString(Get(t, "description") ?? "", System.Globalization.CultureInfo.InvariantCulture)));
                    double initShadows = Math.Max(1, Math.Min(maxShadows,
                        KitShared3.TextCount(ot, RX_INITIAL, maxShadows - 1, "initial-pack")));
                    TokenCore.OnDeploy(battle, unit, _ =>
                    {
                        var back = unit.mem.TryGetValue("wolfReturn", out var bv) ? bv as Dictionary<string, object> : null;
                        SetShadows(battle, unit, back != null ? 1 : initShadows);
                        unit.hp = unit.s.maxHp;
                        if (back != null && Get(back, "src") == null)
                            battle.Fx("wolfShadow", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", 1.0));
                        int seq = unit.deploySeq;
                        if (interval > 0)
                            battle.Every(interval, (b, sched) =>
                            {
                                if (!unit.alive || unit.deploySeq != seq) { sched.Cancel(); return; }
                                double n = KitShared.Num(unit.mem.TryGetValue("shadows", out var sv) ? sv : null, 0);
                                if (n < maxShadows)
                                {
                                    SetShadows(b, unit, n + 1);
                                    b.Fx("wolfShadow", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", n + 1));
                                }
                            }, unit);
                        var o = TokenCore.OwnerOf(unit);
                        if (o != null && o.profile != null && o.profile.sub == "tactician") o.trait["reinforcement"] = unit;
                    }, 20);
                    // 致命伤且狼影 > 1：损失一层、满血；最后一层才真的倒下（战术点形态）
                    battle.On("fatal", (ctx, _) =>
                    {
                        var f = (FatalCtx)ctx;
                        if (!ReferenceEquals(f.unit, unit) || f.prevented) return;
                        double n = KitShared.Num(unit.mem.TryGetValue("shadows", out var sv) ? sv : null, 0);
                        if (!(n > 1)) return;
                        f.prevented = true;
                        SetShadows(battle, unit, n - 1);
                        unit.hp = unit.s.maxHp;
                        battle.Fx("wolfShadowLost", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", n - 1));
                    }, -50, unit);
                    TokenHolds.InstallWolfTacticalPoint(battle, unit, (b, u) =>
                    {
                        SetShadows(b, u, 0);
                        b.Fx("wolfShadowLost", M("x", u.x, "y", u.y, "id", (double)u.id, "n", 0.0));
                    });
                    // 狼群天性与伺夜 S3 加成覆盖狼群和伺夜自己的攻击（managed 时交给手写 kit）
                    bool PackOrOwner(Unit s) => ReferenceEquals(s, unit)
                        || (s != null && ReferenceEquals(s, TokenCore.OwnerOf(unit)));
                    if (defPen > 0 || guardMul != 1)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (defPen > 0 && c.target != null && ReferenceEquals(c.target.blockedBy, unit) && unit.alive
                                && PackOrOwner(c.source) && c.dmg != null && c.dmg.isAttack && !TokenCore.Managed(unit))
                                c.dmg.defIgnoreFlat += defPen;
                            if (ReferenceEquals(c.target, unit) && guardMul != 1 && c.source != null
                                && ReferenceEquals(c.source.blockedBy, unit) && c.dmg != null)
                                c.dmg.mul *= guardMul;
                        }, 0, unit);
                    if (s3Scale > 0)
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var e = c.target;
                            var o = TokenCore.OwnerOf(unit);
                            if (o == null || c.dmg == null || !c.dmg.isAttack || !PackOrOwner(c.source)
                                || e == null || e.side != "enemy" || !e.alive || !ReferenceEquals(e.blockedBy, unit)) return;
                            if (!unit.alive || !o.alive || o.skill == null || !o.skill.active || !o.skill.isTimed
                                || TokenCore.Managed(unit)) return;
                            battle.DealDamage(c.source, e, battle.MakeDamage(M("amount", o.s.atk * s3Scale,
                                "type", "arts", "isSkill", true, "canDodge", false, "tags", KitShared.Tags("vigil"))));
                        }, 0, unit);
                    // 援军随战术家离场（手写伺夜 kit 对自己的狼群做同样的事）
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit.ownerUnit) || !unit.alive
                            || TokenCore.Managed(unit)) return;
                        var o = TokenCore.OwnerOf(unit);
                        if (o == null || o.profile == null || o.profile.sub != "tactician") return;
                        battle.Retreat(unit, "expired", true);
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 流形（缪尔赛思 天赋 净水即生命）

        static readonly string[] MANIFOLD_STATS = { "maxHp", "atk", "def", "res", "blockCnt", "bat", "aspd" };

        static Unit PickCopyTarget(Battle battle, Unit unit)
        {
            Unit best = null;
            double[] bs = null;
            foreach (var a in battle.allyUnits)
            {
                if (a.kind != "op" || !a.alive || !a.deployed || a.removed || a.hidden
                    || ReferenceEquals(a, unit.ownerUnit) || !Equals(a.ownerId, unit.ownerId)) continue;
                double d = Math.Max(Math.Abs(a.tileR - unit.tileR), Math.Abs(a.tileC - unit.tileC));
                double[] s = { d, -(a.@base.TryGetValue("atk", out var atkv) ? atkv : 0), a.id };
                bool less = bs == null;
                if (!less)
                    for (int i = 0; i < 3; i++)
                    {
                        if (s[i] < bs[i] - 1e-9) { less = true; break; }
                        if (s[i] > bs[i] + 1e-9) break;
                    }
                if (less) { best = a; bs = s; }
            }
            return best;
        }

        static void ApplyManifoldCopy(Battle battle, Unit unit, Unit target, double scale)
        {
            var tb = target.@base;
            var b = unit.@base;
            b["maxHp"] = Math.Max(1, (tb.TryGetValue("maxHp", out var mh) ? mh : 1) * scale);
            b["atk"] = (tb.TryGetValue("atk", out var ak) ? ak : 0) * scale;
            b["def"] = (tb.TryGetValue("def", out var df) ? df : 0) * scale;
            b["res"] = (tb.TryGetValue("res", out var rs) ? rs : 0) * scale;
            b["blockCnt"] = tb.TryGetValue("blockCnt", out var bc) ? bc : 0;
            b["bat"] = tb.TryGetValue("bat", out var ba) ? ba : 1;
            b["aspd"] = tb.TryGetValue("aspd", out var asp) ? asp : 100;
            unit.MarkDirty();
            unit.hp = unit.s.maxHp;
            if (target.rangeGrid is List<object> rg && rg.Count > 0)
            {
                unit.rangeGrid = rg;
                battle.RefreshRange(unit);
            }
            var tp = target.profile ?? new UnitProfile();
            bool ranged = tp.attack == "ranged"
                          || (target.def != null && Convert.ToString(Get(target.def, "position"),
                              System.Globalization.CultureInfo.InvariantCulture) == "RANGED");
            var p = unit.profile;
            if (p != null)
            {
                p.attack = ranged ? "ranged" : "melee";
                p.projectile = ranged
                    ? (tp.projectile != null && tp.projectile != "none" && tp.projectile != "orb" && tp.projectile != "beam"
                        ? tp.projectile : "bolt")
                    : "none";
                p.canHitFly = ranged || tp.canHitFly;
                if (!(tp.dmgType == "heal" || tp.dmgType == "none" || tp.noAttack || tp.noAttackUnlessSkill))
                    p.dmgType = tp.dmgType;
                p.heal = null;
                p.noAttack = false;
                p.noAttackUnlessSkill = false;
            }
            battle.RemoveBuff(unit, "mlyss:steal");
            unit.mem["copy"] = M("id", (double)target.id, "defId", target.defId, "ranged", ranged, "scale", scale);
            unit.mem["stolenAtk"] = 0.0;
            unit.mem["stolenDef"] = 0.0;
            unit.mem["atkCount"] = 0.0;
            battle.Fx("manifoldCopy", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "from", (double)target.id));
        }

        static void CloneManifold(Battle battle, Unit clone, Unit origin)
        {
            foreach (var k in MANIFOLD_STATS) clone.@base[k] = origin.@base.TryGetValue(k, out var v) ? v : 0;
            if (origin.rangeGrid is List<object> rg && rg.Count > 0)
            {
                clone.rangeGrid = rg;
                battle.RefreshRange(clone);
            }
            if (clone.profile != null && origin.profile != null)
            {
                clone.profile.attack = origin.profile.attack;
                clone.profile.projectile = origin.profile.projectile;
                clone.profile.canHitFly = origin.profile.canHitFly;
                clone.profile.dmgType = origin.profile.dmgType;
                clone.profile.heal = origin.profile.heal;
                clone.profile.noAttack = origin.profile.noAttack;
                clone.profile.noAttackUnlessSkill = origin.profile.noAttackUnlessSkill;
            }
            if (clone.profile != null) clone.profile.noAttack = false;
            clone.MarkDirty();
            clone.hp = clone.s.maxHp;
            clone.mem["copy"] = origin.mem.TryGetValue("copy", out var cv) && cv is Dictionary<string, object> cd
                ? new Dictionary<string, object>(cd, StringComparer.Ordinal) : null;
        }

        static Dictionary<string, object> Manifold(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            var tCopy = TokenCore.TalentBb(def, "scale");
            var tSteal = TokenCore.TalentBb(def, "steal_atk");
            var tSp = TokenCore.TalentBb(def, "sp");
            double guardMul = Num(Get(TokenCore.TalentBb(def, "damage_scale"), "damage_scale"), 1);
            double scale = Num(Get(tCopy, "scale"), 1);
            double respawn = Num(Get(tCopy, "interval"));
            double stealAtk = Num(Get(tSteal, "steal_atk")), stealAtkMax = Num(Get(tSteal, "steal_atk_max"));
            double stealDef = Num(Get(tSteal, "steal_def")), stealDefMax = Num(Get(tSteal, "steal_def_max"));
            double splitEvery = Math.Floor(Num(Get(tSteal, "mlyss_wtrman_t_2[range].max_stack_cnt")));
            double splitLife = Num(Get(tSteal, "interval"));
            var sk = Get(def, "skill");
            double spCost = Num(Get(sk, "spCost"));
            double initSp = Math.Min(spCost, Num(Get(sk, "initSp")));
            double firstSp = Num(Get(tSp, "sp"));

            void Split(Battle battle, Unit unit)
            {
                var tile = TokenCore.FindSummonTile(battle, unit, "plus", M("melee", false));
                if (tile == null) return;
                var st = State(battle);
                st["spawningClone"] = true;
                Unit c = null;
                try
                {
                    c = battle.SpawnToken((object)unit.ownerUnit ?? unit.ownerId, TokenCore.TOKEN_IDS["manifold"],
                        tile[0], tile[1], M("duration", splitLife));
                }
                finally { st["spawningClone"] = false; }
                if (c == null) return;
                CloneManifold(battle, c, unit);
                battle.Fx("manifoldSplit", M("x", c.x, "y", c.y, "id", (double)c.id, "from", (double)unit.id));
            }

            var skill = new SkillSpec
            {
                kind = "toggle", trigger = "NEVER", spType = "time", spCost = spCost, initSp = initSp,
                onStart = ctx =>
                {
                    var battle = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    if ((unit.mem.TryGetValue("noCopy", out var nc) && Json.Truthy(nc)) || TokenCore.Managed(unit)) return null;
                    var t = PickCopyTarget(battle, unit);
                    if (t != null) ApplyManifoldCopy(battle, unit, t, scale);
                    return null;
                },
            };
            var trait = M("noAttack", true,
                "afterHit", (Func<IAiBattle, Unit, Unit, AfterHitCtx, object>)((b, u, target, _) =>
                {
                    var battle = b as Battle;
                    var c = u.mem.TryGetValue("copy", out var cv) ? cv as Dictionary<string, object> : null;
                    if (c == null || Json.Truthy(Get(c, "ranged")) || target == null || !target.alive
                        || target.side != "enemy" || TokenCore.Managed(u)) return null;
                    double stolenAtk = KitShared.Num(u.mem.TryGetValue("stolenAtk", out var sa) ? sa : null, 0);
                    double stolenDef = KitShared.Num(u.mem.TryGetValue("stolenDef", out var sd) ? sd : null, 0);
                    double ga = Math.Max(0, Math.Min(stealAtk, stealAtkMax - stolenAtk));
                    double gd = Math.Max(0, Math.Min(stealDef, stealDefMax - stolenDef));
                    if (!(ga > 0 || gd > 0)) return null;
                    u.mem["stolenAtk"] = stolenAtk + ga;
                    u.mem["stolenDef"] = stolenDef + gd;
                    battle.AddBuff(u, M("key", "mlyss:steal", "refresh", "replace",
                        "mods", M("atkFlat", stolenAtk + ga, "defFlat", stolenDef + gd)));
                    var robbed = target.mem.TryGetValue("mlyssRobbed", out var rv) && rv is Dictionary<string, object> rd
                        ? rd : new Dictionary<string, object>(StringComparer.Ordinal);
                    target.mem["mlyssRobbed"] = robbed;
                    double ratk = KitShared.Num(Get(robbed, "atk"), 0) + ga;
                    double rdef = KitShared.Num(Get(robbed, "def"), 0) + gd;
                    robbed["atk"] = ratk;
                    robbed["def"] = rdef;
                    battle.AddBuff(target, M("key", "mlyss:stolen", "refresh", "replace",
                        "mods", M("atkFlat", -ratk, "defFlat", -rdef), "source", u));
                    return null;
                }),
                "afterAttack", (Func<IAiBattle, Unit, List<Unit>, object>)((b, u, targets) =>
                {
                    var battle = b as Battle;
                    var c = u.mem.TryGetValue("copy", out var cv) ? cv as Dictionary<string, object> : null;
                    if (c == null || !Json.Truthy(Get(c, "ranged"))
                        || (u.mem.TryGetValue("isClone", out var ic) && Json.Truthy(ic))
                        || !(splitEvery > 0) || TokenCore.Managed(u)) return null;
                    double n = KitShared.Num(u.mem.TryGetValue("atkCount", out var ac) ? ac : null, 0) + 1;
                    u.mem["atkCount"] = n;
                    if (n % splitEvery == 0) Split(battle, u);
                    return null;
                }));
            return M("skill", skill,
                "trait", trait,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (Json.Truthy(State(battle).TryGetValue("spawningClone", out var sc) ? sc : null))
                    {
                        unit.mem["isClone"] = true;
                        unit.mem["noCopy"] = true;
                    }
                    // 未复制的流形（数据面板、自身格范围、不攻击）：每次（再）部署都从这里重新开始
                    var defaultsBase = new Dictionary<string, double>(StringComparer.Ordinal);
                    foreach (var k in MANIFOLD_STATS) defaultsBase[k] = unit.@base.TryGetValue(k, out var v) ? v : 0;
                    object defaultsRange = unit.rangeGrid;
                    var defaultsProfile = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (unit.profile != null)
                    {
                        defaultsProfile["attack"] = unit.profile.attack;
                        defaultsProfile["projectile"] = unit.profile.projectile;
                        defaultsProfile["canHitFly"] = unit.profile.canHitFly;
                        defaultsProfile["dmgType"] = unit.profile.dmgType;
                        defaultsProfile["heal"] = unit.profile.heal;
                        defaultsProfile["noAttack"] = unit.profile.noAttack;
                        defaultsProfile["noAttackUnlessSkill"] = unit.profile.noAttackUnlessSkill;
                    }
                    TokenCore.OnDeploy(battle, unit, _ =>
                    {
                        if (Json.Truthy(unit.mem.TryGetValue("isClone", out var icl) ? icl : null)) return;
                        if ((unit.mem.TryGetValue("copy", out var cp) && cp != null)
                            || (unit.mem.TryGetValue("mlyss", out var my) && my != null))
                        {
                            foreach (var kv in defaultsBase) unit.@base[kv.Key] = kv.Value;
                            if (unit.profile != null)
                            {
                                unit.profile.attack = defaultsProfile["attack"] as string;
                                unit.profile.projectile = defaultsProfile["projectile"] as string;
                                unit.profile.canHitFly = Json.Truthy(defaultsProfile["canHitFly"]);
                                unit.profile.dmgType = defaultsProfile["dmgType"] as string;
                                unit.profile.heal = defaultsProfile["heal"] as HealInfo;
                                unit.profile.noAttack = Json.Truthy(defaultsProfile["noAttack"]);
                                unit.profile.noAttackUnlessSkill = Json.Truthy(defaultsProfile["noAttackUnlessSkill"]);
                            }
                            if (!ReferenceEquals(unit.rangeGrid, defaultsRange))
                            {
                                unit.rangeGrid = defaultsRange;
                                battle.RefreshRange(unit);
                            }
                            battle.RemoveBuff(unit, "mlyss:steal");
                            battle.RemoveBuff(unit, "mlyss:stolen");
                            unit.MarkDirty();
                            unit.hp = unit.s.maxHp;
                        }
                        unit.mem["copy"] = null;
                        unit.mem["mlyss"] = null;
                        var o = TokenCore.OwnerOf(unit);
                        if (o != null && o.profile != null && o.profile.sub == "tactician") o.trait["reinforcement"] = unit;
                        // 手写的缪尔赛思 kit 自己给首次部署的技力（它跨再部署跟踪第一只流形）
                        if (firstSp > 0 && !(unit.mem.TryGetValue("firstSpDone", out var fsd) && Json.Truthy(fsd))
                            && !TokenCore.Managed(unit) && unit.skill != null)
                        {
                            unit.mem["firstSpDone"] = true;
                            unit.skill.GainSp(firstSp, "talent");
                        }
                    }, 20);
                    // 复制技能：技力满且场上有可复制的干员才开启（两种模式：缪尔赛思 kit 在 skillStart 复制）
                    if (!(unit.mem.TryGetValue("noCopy", out var nc0) && Json.Truthy(nc0)))
                        battle.On("tick", (_, __) =>
                        {
                            var skr = unit.skill;
                            if (skr == null || !unit.alive || !unit.deployed || skr.active || !skr.ready || skr.opCooling
                                || !unit.canAct || (unit.s.flags.TryGetValue("silence", out var sil) && sil)) return;
                            if (PickCopyTarget(battle, unit) != null) skr.Activate("MLYSS_WTRMAN");
                        }, 0, unit);
                    // 模组 梳妆流形：援军受到来自自身阻挡单位的伤害降低（managed 也生效）
                    if (guardMul != 1)
                        battle.On("hit", (ctx, _) =>
                        {
                            var c = (HitCtx)ctx;
                            if (ReferenceEquals(c.target, unit) && c.source != null
                                && ReferenceEquals(c.source.blockedBy, unit) && c.dmg != null)
                                c.dmg.mul *= guardMul;
                        }, 0, unit);
                    // 与缪尔赛思 kit 相同：召唤师倒下期间不刷新（她的再部署带它回来）
                    if (respawn > 0)
                        TokenCore.EnableRespawn(battle, unit, _ => respawn, false, true, () => unit.ownerUnit != null);
                }));
        }

        // =============================================================================================================
        // 爬行号·防护单元（凯瑟琳 天赋 定向支援信号）

        static Dictionary<string, object> CatShield(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            var t = TokenCore.TalentBb(def, "max_shield_ratio");
            double idle = Num(Get(t, "interval"));
            double every = Num(Get(t, "catsld_t_1[timer][interval].interval"), 1);
            double maxRatio = Num(Get(t, "max_shield_ratio"));
            double refill = Num(Get(t, "shield_ratio_each_trigger"));
            return M("skill", null,
                "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    var st = State(battle);
                    battle.AddBuff(unit, M("key", "token:catDevice",
                        "flags", M("invulnerable", true), "persist", true, "allowDead", true));
                    double OwnerHp()
                    {
                        var o = TokenCore.OwnerOf(unit);
                        return o != null ? o.s.maxHp : unit.s.maxHp;
                    }
                    bool Valid(Unit a) => a != null && a.alive && a.deployed && a.kind == "op";

                    Unit Pick()
                    {
                        var catTargets = CatTargets(battle);
                        Unit best = null;
                        foreach (var k in unit.rangeKeys ?? new List<int>())
                        {
                            var a = battle.UnitAt(k / Constants.COLS, k % Constants.COLS);
                            if (!Valid(a) || !Equals(a.ownerId, unit.ownerId)) continue;
                            if (catTargets.TryGetValue(a.id, out var holder) && holder != null
                                && !ReferenceEquals(holder, unit) && holder.alive) continue; // 装置效果不叠加
                            best = a;
                            break;
                        }
                        var prev = unit.mem.TryGetValue("target", out var tv) ? tv as Unit : null;
                        if (prev != null && catTargets.TryGetValue(prev.id, out var h) && ReferenceEquals(h, unit))
                            catTargets.Remove(prev.id);
                        unit.mem["target"] = best;
                        if (best != null) catTargets[best.id] = unit;
                        return best;
                    }

                    void Give(Unit a, double amount)
                    {
                        double cap = OwnerHp() * maxRatio;
                        if (!(cap > 0) || !(amount > 0)) return;
                        var b = a.FindBuff(CAT_SHIELD_KEY);
                        if (b != null)
                        {
                            b.shield = Math.Min(cap, b.shield + amount);
                            a.MarkDirty();
                        }
                        else
                            battle.AddBuff(a, M("key", CAT_SHIELD_KEY, "shield", Math.Min(cap, amount),
                                "duration", double.PositiveInfinity, "visible", true, "source", unit));
                    }

                    Unit Connect()
                    {
                        var a = Pick();
                        if (a != null)
                        {
                            Give(a, OwnerHp() * maxRatio);
                            battle.Fx("catShield", M("x", a.x, "y", a.y, "id", (double)a.id, "from", (double)unit.id));
                        }
                        return a;
                    }

                    TokenCore.OnDeploy(battle, unit, _ => Connect());
                    battle.Every(every, (b, __) =>
                    {
                        if (!unit.alive || !unit.deployed) return;
                        var a = unit.mem.TryGetValue("target", out var tv) ? tv as Unit : null;
                        if (!Valid(a)) { Connect(); return; }
                        var o = TokenCore.OwnerOf(unit);
                        bool skillOn = o != null && o.alive && o.skill != null && o.skill.active && o.skill.isTimed;
                        double rate = skillOn ? Num(Get(o.skill.bb, "overwrite_ratio"), refill) : refill;
                        if (skillOn || b.time - a.lastHitAt >= idle - 1e-9) Give(a, OwnerHp() * rate * every);
                    }, unit);
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit)) return;
                        var a = unit.mem.TryGetValue("target", out var tv) ? tv as Unit : null;
                        var catTargets = CatTargets(battle);
                        if (a != null && catTargets.TryGetValue(a.id, out var h) && ReferenceEquals(h, unit))
                            catTargets.Remove(a.id);
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 炎佑（enemy_9012_acloon 作为友方）

        const double YANYOU_STOP = 0.25;
        const double YANYOU_FRAGILE_RADIUS = 1.5;
        const double YANYOU_AURA_EVERY = 0.2;

        static readonly UnitProfile YANYOU_PROFILE = new UnitProfile { canHitFly = true };

        static Unit TopAggroEnemy(Battle battle, Unit u)
        {
            Unit best = null;
            double[] bk = null;
            foreach (var e in battle.enemies)
            {
                if (!Targeting.CanTargetEnemy(u, e, YANYOU_PROFILE)) continue;
                double taunt = -e.s.taunt;
                double dist = Ai.RemainingDistance(battle, e);
                double seq = e.spawnSeq;
                bool less = bk == null;
                if (!less)
                {
                    less = taunt < bk[0]
                        || (taunt == bk[0] && (dist < bk[1] - 1e-9
                            || (Math.Abs(dist - bk[1]) <= 1e-9 && seq < bk[2])));
                }
                if (less) { best = e; bk = new[] { taunt, dist, seq }; }
            }
            return best;
        }

        static Dictionary<string, object> Yanyou(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            // 敌人形状的记录：`talents` 是一个 { bb } 对象，`skills` 是敌人技能列表
            var tal = Get(raw, "talents") is Dictionary<string, object> talObj ? O(talObj, "bb") : O(raw, "talent");
            tal = tal ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var skills = Get(raw, "skills") as List<object> ?? new List<object>();
            var sk = skills.OfType<Dictionary<string, object>>().FirstOrDefault(s => Get(s, "prefabKey") as string == "Skill_2")
                     ?? skills.OfType<Dictionary<string, object>>().FirstOrDefault(s => Get(s, "prefabKey") as string == "Skill")
                     ?? skills.OfType<Dictionary<string, object>>().FirstOrDefault()
                     ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double maxTargets = Math.Max(1, Math.Floor(Num(Get(tal, "1.attack@max_target"), 1)));
            double epRatio = Num(Get(tal, "2.ep_damage_ratio"));
            double fragMul = Num(Get(tal, "2.damage_scale"), 1);
            var stats = Get(raw, "stats") as Dictionary<string, object>;
            double radius = Num(Get(stats, "rangeRadius")) > 0 ? Num(Get(stats, "rangeRadius")) : 2;
            double moveSpeed = Num(Get(stats, "moveSpeed"), 1);
            double cd = Num(Get(sk, "cooldown"));
            double initCd = KitShared.Get(sk, "initCooldown") is double icd ? icd : cd;
            double flameScale = Num(Get(O(sk, "bb"), "atk_scale"));
            double flameDur = Num(Get(O(sk, "bb"), "hit_duration"));
            double flameR = Num(Get(O(sk, "bb"), "range_radius"));

            Unit LockOf(Unit u)
            {
                var t = u.mem.TryGetValue("flame", out var fv) && fv is Dictionary<string, object> fd
                    ? Get(fd, "target") as Unit : null;
                return t != null && t.alive && Targeting.CanTargetEnemy(u, t, YANYOU_PROFILE) ? t : null;
            }

            void RefreshKeys(Unit u)
            {
                // 悬停不动时缓存 —— 除非引擎期间按（假）网格重建过范围
                if (u.mem.TryGetValue("keysAt", out var ka) && ka is Dictionary<string, object> kad
                    && ReferenceEquals(u.mem.TryGetValue("keysRef", out var kr) ? kr : null, u.rangeKeys)
                    && Math.Abs(Num(Get(kad, "x")) - u.x) < 0.05 && Math.Abs(Num(Get(kad, "y")) - u.y) < 0.05) return;
                var keys = new List<int>();
                int r0 = (int)Math.Floor(u.y - radius), r1 = (int)Math.Ceiling(u.y + radius);
                int c0 = (int)Math.Floor(u.x - radius), c1 = (int)Math.Ceiling(u.x + radius);
                for (int r = Math.Max(0, r0); r <= Math.Min(Constants.ROWS - 1, r1); r++)
                    for (int c = Math.Max(0, c0); c <= Math.Min(Constants.COLS - 1, c1); c++)
                        if (DetMath.Hypot(c - u.x, r - u.y) <= radius + 1e-9) keys.Add(r * Constants.COLS + c);
                u.rangeKeys = keys;
                u.rangeKeySet = new HashSet<int>(keys);
                u.baseRangeKeys = keys;
                u.mem["keysRef"] = keys;
                u.mem["keysAt"] = M("x", u.x, "y", u.y);
            }

            SkillSpec skill = null;
            if (cd > 0 && flameDur > 0)
                skill = new SkillSpec
                {
                    kind = "duration", duration = flameDur, spType = "time", spCost = cd,
                    initSp = Math.Max(0, cd - initCd), trigger = "DEFAULT",
                    attack = M("noAttack", true), // 施法中：不普通攻击
                    onStart = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        // “触发索敌和普通攻击相同”：普通攻击的第一个目标
                        var list = battle.EnemiesInKeys(unit.rangeKeys, unit, YANYOU_PROFILE);
                        Targeting.SortEnemyTargets(battle, unit, list, null);
                        unit.mem["flame"] = M("target", (object)(list.Count > 0 ? list[0] : null), "acc", 1.0);
                        if (list.Count == 0) unit.skill.End("noTarget");
                        return null;
                    },
                    onTick = ctx =>
                    {
                        var battle = (Battle)ctx.battle;
                        var unit = ctx.unit;
                        if (!(unit.mem.TryGetValue("flame", out var fv) && fv is Dictionary<string, object> f)) return null;
                        if (unit.s.flags.TryGetValue("silence", out var sil) && sil) { unit.skill.End("silence"); return null; }
                        var t = LockOf(unit);
                        if (t == null) { unit.skill.End("targetLost"); return null; }
                        if (!unit.canAct) return null; // 眩晕 / 冻结：锁还在，不造成伤害
                        double acc = Num(Get(f, "acc")) + ctx.dt;
                        if (acc < 1 - 1e-9) { f["acc"] = acc; return null; }
                        f["acc"] = acc - 1;
                        // 以锁定目标为中心的半径伤害，每秒重新搜一次（目标自己也在内）
                        var hit = flameR > 0 ? battle.FoesInRadius(t.x, t.y, flameR) : new List<Unit>();
                        if (!hit.Contains(t)) hit.Insert(0, t);
                        foreach (var e in hit)
                            battle.DealDamage(unit, e, battle.MakeDamage(M("amount", unit.s.atk * flameScale,
                                "type", "arts", "isSkill", true, "tags", KitShared.Tags("flame"))));
                        battle.Fx("yanyouFlame", M("x", t.x, "y", t.y, "id", (double)unit.id,
                            "target", (double)t.id, "r", flameR, "n", (double)hit.Count, "dur", 1.0));
                        return null;
                    },
                    onEnd = ctx => { ctx.unit.mem["flame"] = null; return null; },
                };

            return M("skill", skill,
                "trait", M("attack", "ranged", "dmgType", "arts", "projectile", "bolt", "canHitFly", true,
                    "maxTargets", maxTargets, "heal", null, "noAttack", false),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    unit.motion = "FLY";
                    if (!(unit.@base["spRecovery"] > 0)) unit.@base["spRecovery"] = 1;
                    unit.@base["blockCnt"] = 0;
                    double speed = moveSpeed * Constants.MOVE_SCALE;
                    TokenCore.OnDeploy(battle, unit, _ => { unit.mem["keysAt"] = null; RefreshKeys(unit); });
                    // 它造成的每次伤害附加灼燃（灼燃本身、元素爆发不加；致死一击也不加 —— hook 在击杀前以 0 血运行）
                    if (epRatio > 0)
                        battle.On("damaged", (ctx, _) =>
                        {
                            var c = (DamagedCtx)ctx;
                            var t = c.target;
                            if (!ReferenceEquals(c.source, unit) || t == null || t.side != "enemy" || !Damage.HasHp(t)) return;
                            if (c.type == "element" || c.type == "elemental" || !(c.amount > 0)) return;
                            double ratio = epRatio;
                            if (!(ratio > 0)) return;
                            battle.DealDamage(unit, t, battle.MakeDamage(M("type", "element", "element", "burn",
                                "amount", unit.s.atk * ratio, "tags", KitShared.Tags("yanyou"))));
                        }, 0, unit);
                    // “即将受到元素损伤前取消此元素损伤”
                    battle.On("elementHit", (ctx, _) =>
                    {
                        var c = (ElementHitCtx)ctx;
                        if (ReferenceEquals(c.target, unit) && c.dmg != null) c.dmg.cancel = true;
                    }, 0, unit);
                    double auraAcc = YANYOU_AURA_EVERY;
                    battle.On("tick", (ctx, _) =>
                    {
                        double dt = ctxDt(ctx);
                        if (!unit.alive || !unit.deployed) return;
                        if (unit.canAct
                            && !(unit.s.flags.TryGetValue("noMove", out var nm) && nm) && speed > 0)
                        {
                            var tgt = LockOf(unit) ?? TopAggroEnemy(battle, unit);
                            if (tgt != null)
                            {
                                double hoverDy = KitShared.Num(unit.mem.TryGetValue("hoverDy", out var hd) ? hd : null, 0);
                                double dx = tgt.x - unit.x, dy = tgt.y + hoverDy - unit.y;
                                double d = DetMath.Hypot(dx, dy);
                                if (d > YANYOU_STOP + 1e-6)
                                {
                                    double step = Math.Min(d - YANYOU_STOP, speed * dt);
                                    var R = battle.rect;
                                    unit.x = Math.Max(R.c0, Math.Min(R.c1, unit.x + (dx / d) * step));
                                    unit.y = Math.Max(R.r0, Math.Min(R.r1, unit.y + (dy / d) * step));
                                }
                            }
                        }
                        RefreshKeys(unit);
                        auraAcc += dt;
                        double fragNow = fragMul;
                        if (fragNow > 1 && auraAcc >= YANYOU_AURA_EVERY - 1e-9)
                        {
                            auraAcc = 0;
                            foreach (var e in battle.FoesInRadius(unit.x, unit.y, YANYOU_FRAGILE_RADIUS))
                                battle.ApplyStatus(e, "elemFragile", new StatusOpts
                                {
                                    duration = 2 * YANYOU_AURA_EVERY, value = fragNow - 1, source = unit,
                                });
                        }
                    }, 0, unit);
                }));
        }
    }
}
