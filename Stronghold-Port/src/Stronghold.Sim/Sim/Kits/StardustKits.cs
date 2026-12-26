// Stronghold.Sim / Kits/StardustKits.cs
//
// 「规程·序列Ⅰ（重返星尘）」颂乐人偶 5 名干员的技能 kit（移植自 workshop/ave-mujica/kits/*.js）。
// 只注册在新版本棋子的 baseId 上；官方版本没有这些 id，因此不会影响原版对局。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        const string AMORIS_CHAR = "char_4185_amoris";
        const string MORTIS_CHAR = "char_4183_mortis";
        const string DOLRIS_CHAR = "char_4184_dolris";
        const string TMORIS_CHAR = "char_4186_tmoris";
        const string OBLVNS_CHAR = "char_4182_oblvns";

        static object Gs(object o, string k) => KitShared.Get(o, k);
        static double Ns(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> Ms(params object[] kv) => KitShared.M(kv);
        static Dictionary<string, object> Kb(Dictionary<string, object> chess, string id)
            => KitShared.SkillBbOf(chess, id);

        static List<Unit> Foes(ISkillBattle battle, Unit unit)
        {
            var b = battle as Battle;
            return b == null ? new List<Unit>()
                : b.EnemiesInKeys(unit.rangeKeys ?? new List<int>(), unit, new UnitProfile { canHitFly = true })
                    .Where(e => e != null && e.alive).ToList();
        }

        /// <summary>随机选一个范围内存活敌人。</summary>
        static Unit RandomFoe(Battle b, Unit unit)
        {
            var list = b.EnemiesInKeys(unit.rangeKeys ?? new List<int>(), unit, new UnitProfile { canHitFly = true })
                .Where(e => e != null && e.alive).ToList();
            if (list.Count == 0) return null;
            int i = Math.Max(0, Math.Min(list.Count - 1, (int)Math.Floor(b.rng.Next() * list.Count)));
            return list[i];
        }

        /// <summary>多段攻击：引擎打第 1 段，其余在 onEachHit 里逐段补（每段重新随机目标）。</summary>
        static void AddCombo(Dictionary<string, object> attack, double[] scales, string dmgType, string tag)
        {
            attack["hits"] = 1.0;
            attack["atkScale"] = scales.Length > 0 ? scales[0] : 1.0;
            attack["dmgType"] = dmgType;
            attack["onEachHit"] = (Func<SkillHitCtx, object>)(hc =>
            {
                if (hc.kind != "main" || hc.unit == null) return null;
                var b = hc.battle as Battle;
                if (b == null) return null;
                for (int i = 1; i < scales.Length; i++)
                {
                    var e = RandomFoe(b, hc.unit);
                    if (e == null) break;
                    b.DealDamage(hc.unit, e, b.MakeDamage(Ms(
                        "amount", hc.unit.s.atk * hc.unit.s.atkScaleMul * scales[i],
                        "type", dmgType, "isAttack", true, "isSkill", true,
                        "tags", KitShared.Tags("skill", tag))));
                }
                return null;
            });
        }

        // =============================================================================================================
        // 祐天寺若麦 / Amoris
        static Dictionary<string, object> AmorisKit(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            const string S1 = "skchr_amoris_1", S2 = "skchr_amoris_2";
            var b1 = Kb(chess, S1);
            var b2 = Kb(chess, S2);
            int h1 = Math.Max(1, (int)Math.Floor(Ns(Gs(b1, "hits"), 3)));
            int h2 = Math.Max(1, (int)Math.Floor(Ns(Gs(b2, "hits"), 8)));
            double a1 = Ns(Gs(b1, "atk_scale"), 1.38), a2 = Ns(Gs(b2, "atk_scale"), 1.07);
            var sc1 = Enumerable.Range(0, h1)
                .Select(i => Ns(Gs(b1, i == 0 ? "first_scale" : "sub_scale"), a1)).ToArray();
            var sc2 = Enumerable.Range(0, h2)
                .Select(i => Ns(Gs(b2, i == 0 || i == 4 ? "main_scale" : "sub_scale"), a2)).ToArray();

            var atk1 = Ms();
            AddCombo(atk1, sc1, "phys", "amoris");
            atk1["splashRadius"] = Ns(Gs(b1, "splash_radius"), 1.1);
            var atk2 = Ms();
            AddCombo(atk2, sc2, "phys", "amoris");

            var s1 = new SkillSpec
            {
                kind = "duration",
                duration = Ns(Gs(b1, "duration"), 15),
                attack = atk1,
            };
            var s2 = new SkillSpec
            {
                kind = "duration",
                duration = Ns(Gs(b2, "duration"), 24),
                targeting = new TargetingSpec { rangeExtend = Math.Max(1, (int)Math.Floor(Ns(Gs(b2, "rangeExtend"), 1))) },
                attack = atk2,
            };

            var t1 = KitShared.TalentBb(chess, 0);
            double tprob = Ns(Gs(t1, "prob"), 0.1), tfrag = Ns(Gs(t1, "fragile"), 0.08), tfragDur = Ns(Gs(t1, "fragile_dur"), 2);
            double modScale = Ns(Gs(KitShared.TraitBb(chess), "atk_scale"), 1);

            return Ms(
                "skill", s1,
                "skills", Ms(S1, s1, S2, s2),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        if (!(tprob > 0 && tfrag > 0 && tfragDur > 0)) return;
                        battle.On("hit", (ctx, _) =>
                        {
                            var hc = ctx as HitCtx;
                            if (hc?.source == null || !ReferenceEquals(hc.source, unit)) return;
                            var t = hc.target;
                            if (t == null || t.side != "enemy" || !t.alive) return;
                            if (!(tprob >= 1 || battle.rng.Chance(tprob))) return;
                            battle.ApplyStatus(t, "fragile", new StatusOpts { duration = tfragDur, value = tfrag, source = unit });
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        if (!(modScale > 1)) return;
                        battle.On("hit", (ctx, _) =>
                        {
                            var hc = ctx as HitCtx;
                            if (hc?.source == null || !ReferenceEquals(hc.source, unit) || hc.dmg == null) return;
                            if (!KitShared.IsMainHit(hc.dmg) || hc.target == null || hc.target.side != "enemy") return;
                            int n = 0;
                            foreach (var e in battle.enemies)
                                if (e != null && e.alive
                                    && Math.Abs(e.y - hc.target.y) <= 1.5 && Math.Abs(e.x - hc.target.x) <= 1.5) n++;
                            if (n >= 3) hc.dmg.amount *= modScale;
                        }, 0, unit);
                    })));
        }

        // =============================================================================================================
        // 八幡海铃 / Timoris
        static Dictionary<string, object> TimorisKit(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            const string S1 = "skchr_tmoris_1", S2 = "skchr_tmoris_2";
            var b1 = Kb(chess, S1);
            var b2 = Kb(chess, S2);
            var s1 = new SkillSpec
            {
                kind = "charges",
                charges = Ns(Gs(b1, "charges"), 2),
                attack = Ms("hits", Math.Max(1, Math.Floor(Ns(Gs(b1, "hits"), 5))),
                    "atkScale", Ns(Gs(b1, "atk_scale"), 0.61), "dmgType", "arts"),
            };
            var s2 = new SkillSpec
            {
                kind = "duration",
                duration = Ns(Gs(b2, "duration"), 15),
                onStart = ctx =>
                {
                    double fd = Ns(Gs(b2, "fear_dur"), 1.5);
                    if (fd > 0)
                        foreach (var e in Foes(ctx.battle, ctx.unit))
                        {
                            ((Battle)ctx.battle).ApplyStatus(e, "fear", new StatusOpts { duration = fd, source = ctx.unit });
                            // 官方 `tmoris_skill_2_debuff_01`：被恐惧的敌人身上的循环标记（buff 数据播放，索引里没有引用）。
                            ((Battle)ctx.battle).Fx("amTmorisFear", Ms("id", (double)e.id, "src", (double)ctx.unit.id, "dur", fd));
                        }
                    return null;
                },
                onTick = ctx =>
                {
                    var unit = ctx.unit;
                    double acc = unit.mem.TryGetValue("tmoris:acc", out var av) && av is double ad ? ad : 0;
                    acc += ctx.dt;
                    if (acc < 1) { unit.mem["tmoris:acc"] = acc; return null; }
                    unit.mem["tmoris:acc"] = 0;
                    double dps = Ns(Gs(b2, "dps_scale"), 0.78);
                    if (!(dps > 0)) return null;
                    var b = (Battle)ctx.battle;
                    foreach (var e in Foes(ctx.battle, unit))
                        b.DealDamage(unit, e, b.MakeDamage(Ms(
                            "amount", unit.s.atk * dps, "type", "arts", "isSkill", true,
                            "canDodge", false, "tags", KitShared.Tags("skill", "am:timoris"))));
                    return null;
                },
            };
            return Ms("skill", s1, "skills", Ms(S1, s1, S2, s2));
        }

        // =============================================================================================================
        // 若叶睦 / Mortis
        static Dictionary<string, object> MortisKit(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            const string S1 = "skchr_mortis_1", S2 = "skchr_mortis_2";
            var b1 = Kb(chess, S1);
            var b2 = Kb(chess, S2);
            var s1mods = Ms();
            double dv = Ns(Gs(b1, "def")), bv = Ns(Gs(b1, "block_cnt")), tv = Ns(Gs(b1, "taunt_level"));
            if (dv != 0) s1mods["defPct"] = dv;
            if (bv != 0) s1mods["blockCnt"] = bv;
            if (tv != 0) s1mods["taunt"] = tv;

            var s1 = new SkillSpec
            {
                kind = "duration",
                mods = s1mods,
                onStart = ctx => { ctx.unit.mem["mortisS1"] = true; return null; },
                onEnd = ctx =>
                {
                    if (ctx.reason != "substitute") ctx.unit.mem["mortisS1"] = false;
                    return null;
                },
            };

            var s2 = new SkillSpec
            {
                kind = "duration",
                mods = Ms("batPct", KitShared.BatMod(Gs(bb, "base_attack_time"), chess)),
                attack = Ms(
                    "dmgType", "arts",
                    "atkScale", Ns(Gs(bb, "attack@atk_scale"), 1),
                    "hits", 3.0,
                    "onEachHit", (Func<SkillHitCtx, object>)(hc =>
                    {
                        var t = hc.target;
                        double v = Ns(Gs(bb, "value"), 0);
                        if (t == null || !t.alive || t.side != "enemy" || !(v > 0)) return null;
                        var b = hc.battle as Battle;
                        b?.DealDamage(hc.unit, hc.unit, b.MakeDamage(Ms(
                            "amount", v, "type", "arts", "isSkill", true,
                            "tags", KitShared.Tags("skill", "mortis:self"))));
                        return null;
                    })),
            };
            var grid = Gs(KitsSkillRec(chess, S2), "rangeGrid");
            if (grid != null)
                s2.targeting = new TargetingSpec { rangeGrid = grid };

            var t0 = KitShared.TalentBb(chess, 0);
            double dr = Ns(Gs(t0, "damage_resistance")), half = Ns(Gs(t0, "dark_damage_mul_factor"), 0.5);
            double dollDef = Ns(Gs(t0, "def"));

            return Ms(
                "skill", s2,
                "skills", Ms(S1, s1, S2, s2),
                "trait", Ms("dollNoAttack", true),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        if (dr > 0)
                            battle.On("damaged", (ctx, _) =>
                            {
                                var c = ctx as DamagedCtx;
                                if (c?.target == null || !ReferenceEquals(c.target, unit)) return;
                                if (c.type != "phys" && c.type != "arts") return;
                                if (!(c.amount > 0)) return;
                                double fill = c.amount * dr * half;
                                if (!(fill > 0)) return;
                                battle.DealDamage(unit, unit, battle.MakeDamage(Ms(
                                    "amount", fill, "type", "element", "element", "apoptosis",
                                    "tags", KitShared.Tags("talent", "mortis:apoptosis"))));
                            }, 0, unit);
                        if (dollDef > 0)
                            battle.Every(0.2, (_, __) =>
                            {
                                if (unit.trait.TryGetValue("doll", out var d) && Json.Truthy(d))
                                    battle.AddBuff(unit, Ms("key", "talent:mortis:dollDef", "duration", 0.3,
                                        "mods", Ms("defPct", dollDef), "tags", KitShared.Tags("talent")));
                            }, unit);
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    battle.On("dollSwap", (ctx, _) =>
                    {
                        var c = ctx as Dictionary<string, object>;
                        if (c == null || !ReferenceEquals(Gs(c, "unit"), unit)) return;
                        string form = Gs(c, "form") as string;
                        if (form == "doll" && Json.Truthy(unit.mem.TryGetValue("mortisS1", out var mv) ? mv : null) && s1mods.Count > 0)
                            battle.AddBuff(unit, Ms("key", "skill:mortis:s1doll", "persist", true,
                                "mods", s1mods, "tags", KitShared.Tags("skill")));
                        else if (form == null)
                            battle.RemoveBuff(unit, "skill:mortis:s1doll");
                    }, 0, unit);
                }));
        }

        static Dictionary<string, object> KitsSkillRec(Dictionary<string, object> chess, string id)
            => KitShared.SkillRec(chess, id) ?? new Dictionary<string, object>(StringComparer.Ordinal);

        // =============================================================================================================
        // 三角初华 / Doloris（吟游者：治疗 + 鼓舞）
        static Dictionary<string, object> DolrisKit(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            const string S1 = "skchr_dolris_1", S2 = "skchr_dolris_2";
            const string INSPIRE = "am:doloris:inspire";
            var b1 = Kb(chess, S1);
            var b2 = Kb(chess, S2);

            void Gift(Battle battle, Unit unit, double atkShare, double defShare, double dur)
            {
                var mods = Ms();
                if (atkShare > 0) mods["atkFlat"] = unit.s.atk * atkShare;
                if (defShare > 0) mods["defFlat"] = unit.s.def * defShare;
                if (mods.Count == 0) return;
                foreach (var a in battle.AlliesInGrid(unit))
                {
                    if (ReferenceEquals(a, unit) || !a.alive) continue;
                    battle.AddBuff(a, Ms("key", INSPIRE, "duration", dur, "refresh", "replace",
                        "source", unit, "mods", mods, "tags", KitShared.Tags("aura")));
                }
            }

            Unit Lowest(Battle battle, Unit unit)
            {
                Unit best = null;
                foreach (var a in battle.AlliesInGrid(unit))
                {
                    if (a == null || !a.alive || a.hp >= a.s.maxHp) continue;
                    if (best == null || a.hpRatio < best.hpRatio) best = a;
                }
                return best;
            }

            // 「谎言的假面」后半：技能期间优先选择丰川祥子作为治疗目标（受伤的祥子才优先，否则仍按最低血量）。
            Unit HealTarget(Battle battle, Unit unit)
            {
                if (unit.skill != null && unit.skill.active)
                {
                    foreach (var a in battle.AlliesInGrid(unit))
                        if (a != null && a.alive && a.hp < a.s.maxHp
                            && AveMujicaData.CharOf(a) == AveMujicaBond.OBLVNS) return a;
                }
                return Lowest(battle, unit);
            }

            var s1 = new SkillSpec
            {
                kind = "duration",
                duration = Ns(Gs(b1, "duration"), 30),
                targeting = new TargetingSpec { rangeExtend = Math.Max(1, (int)Math.Floor(Ns(Gs(b1, "rangeExtend"), 1))) },
            };
            var s2 = new SkillSpec
            {
                kind = "duration",
                duration = Ns(Gs(b2, "duration"), 12),
                onTick = ctx =>
                {
                    var unit = ctx.unit;
                    var b = (Battle)ctx.battle;
                    double acc = unit.mem.TryGetValue("dolris:acc", out var av) && av is double ad ? ad : 0;
                    double iv = Math.Max(0.05, Ns(Gs(b2, "interval"), 0.3));
                    acc += ctx.dt;
                    if (acc < iv) { unit.mem["dolris:acc"] = acc; return null; }
                    unit.mem["dolris:acc"] = 0;
                    double dps = Ns(Gs(b2, "dps_scale"), 0.7);
                    if (dps > 0)
                    {
                        var e = RandomFoe(b, unit);
                        if (e != null)
                            b.DealDamage(unit, e, b.MakeDamage(Ms("amount", unit.s.atk * dps, "type", "arts",
                                "isSkill", true, "canDodge", false, "tags", KitShared.Tags("skill", "am:doloris"))));
                    }
                    double hs = Ns(Gs(b2, "heal_scale"), 0.15);
                    if (hs > 0)
                    {
                        var t = Lowest(b, unit);
                        if (t != null) b.Heal(unit, t, unit.s.atk * hs);
                    }
                    double insp = Ns(Gs(b2, "inspire"), 0.8);
                    if (insp > 0)
                        foreach (var a in b.AlliesInGrid(unit))
                        {
                            if (ReferenceEquals(a, unit) || !a.alive) continue;
                            b.AddBuff(a, Ms("key", INSPIRE, "duration", iv + 0.1, "refresh", "replace",
                                "source", unit, "mods", Ms("atkFlat", unit.s.atk * insp), "tags", KitShared.Tags("aura")));
                        }
                    return null;
                },
            };

            var t1 = KitShared.TalentBb(chess, 0);
            double tiv = Math.Max(0.5, Ns(Gs(t1, "interval"), 4));
            double tsc = Ns(Gs(t1, "heal_scale"), 0.3);
            double modAtk = Ns(Gs(KitShared.TraitBb(chess), "atk"), 0);

            return Ms(
                "skill", s1,
                "skills", Ms(S1, s1, S2, s2),
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        if (!(tsc > 0)) return;
                        battle.Every(tiv, (b2b, __) =>
                        {
                            if (!unit.alive || !unit.deployed) return;
                            var t = HealTarget(b2b, unit);
                            if (t != null) b2b.Heal(unit, t, unit.s.atk * tsc);
                        }, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        if (!(modAtk > 0)) return;
                        KitShared.ToggleBuff(battle, unit, "am:doloris:modAtk",
                            () => battle.AlliesInGrid(unit).Count(a => !ReferenceEquals(a, unit)) >= 2,
                            Ms("atkPct", modAtk));
                    })),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    unit.mem["noInspire"] = true;
                    battle.Every(0.5, (b, __) =>
                    {
                        if (!unit.alive || !unit.deployed || unit.skill == null || !unit.skill.active || unit.skill.id != S1) return;
                        Gift(b, unit, Ns(Gs(b1, "share"), 0.3), Ns(Gs(b1, "def_share"), 0.3), 0.7);
                    }, unit);
                    battle.On("damaged", (ctx, _) =>
                    {
                        if (unit.skill == null || !unit.skill.active || unit.skill.id != S1) return;
                        var c = ctx as DamagedCtx;
                        var t = c?.target;
                        if (t == null || t.side != "ally" || t.kind == "device" || !t.alive) return;
                        if (!battle.AlliesInGrid(unit).Any(a => ReferenceEquals(a, t))) return;
                        double h = Ns(Gs(b1, "heal"), 50);
                        if (h > 0) battle.Heal(unit, t, h);
                    }, 0, unit);
                }));
        }

        // =============================================================================================================
        // 丰川祥子 / Oblivionis
        static Dictionary<string, object> OblvnsKit(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            const string S1 = "skchr_oblvns_1", S2 = "skchr_oblvns_2", S3 = "skchr_oblvns_3";
            var b1 = Kb(chess, S1);
            var b2 = Kb(chess, S2);
            var b3 = Kb(chess, S3);
            double[] scales;
            if (Gs(b1, "scales") is List<object> sl && sl.Count > 0)
                scales = sl.Select(x => Ns(x)).ToArray();
            else scales = new[] { 0.65, 0.6, 0.49, 0.38, 0.27, 0.22, 0.11, 0.04 };

            var s1 = new SkillSpec
            {
                kind = "charges",
                charges = Ns(Gs(b1, "charges"), 2),
                // 官方：可充能 2 次，**充能至最大层数时自动释放一次**（1 层不提前放）。引擎默认在 charges≥1
                // 时就自动开，永远攒不满，所以关掉默认触发，由 install 里的循环在满层且有敌人时释放。
                trigger = "NEVER",
                autoAtMaxCharges = true,
                onStart = ctx =>
                {
                    var b = (Battle)ctx.battle;
                    var u = ctx.unit;
                    b.Fx("amSkillCast", Ms("u", (double)u.id));
                    // 官方客户端：演奏 8 枚音符，以朝向为中心 ±angle（官方黑板 15°）扇形飞出，
                    // 每枚音符各自按天赋规则索敌——**不是**锁同一个"范围内第一个敌人"。
                    double angle = Ns(Gs(b1, "angle"), 15);
                    if (AveMujicaNotes.TryPlayS1(b, u, scales, angle)) return null;

                    // 兜底：未启用 aveMujica 盟约（没有音符系统）时，按官方索敌取范围内离自身最近的敌人依次结算。
                    var list = b.EnemiesInKeys(ctx.unit.rangeKeys ?? new List<int>(), ctx.unit, new UnitProfile { canHitFly = true });
                    Unit e = null;
                    double bd = double.MaxValue;
                    foreach (var x in list)
                    {
                        if (x == null || !x.alive) continue;
                        double dx = x.x - u.x, dy = x.y - u.y, d = dx * dx + dy * dy;
                        if (d < bd) { bd = d; e = x; }
                    }
                    if (e == null) return null;
                    foreach (var sc in scales)
                    {
                        if (!e.alive) break;
                        b.DealDamage(ctx.unit, e, b.MakeDamage(Ms(
                            "amount", ctx.unit.s.atk * sc, "type", "arts", "isSkill", true,
                            "canDodge", false, "tags", KitShared.Tags("skill", "am:oblivionis"))));
                    }
                    return null;
                },
            };
            var s2 = new SkillSpec
            {
                kind = "toggle",
                // 官方 S2 双音色：钢琴 = 攻击力加成 + 物理穿透音符；风琴 = 攻速加成 + 法术音符。
                // 两种加成由盟约的音符系统按当前音色分别结算，这里不能再叠加静态 mods，
                // 否则钢琴/风琴会同时吃到「攻击力 + 攻速」两份加成。
                attack = Ms("hits", Math.Max(1, Math.Floor(Ns(Gs(b2, "hits"), 2))), "dmgType", "arts", "atkScale", 1.0),
            };
            var s3 = new SkillSpec
            {
                kind = "duration",
                duration = Ns(Gs(b3, "duration"), 25),
                targeting = new TargetingSpec { rangeExtend = Math.Max(1, (int)Math.Floor(Ns(Gs(b3, "rangeExtend"), 1))) },
                attack = Ms("hits", Math.Max(1, Math.Floor(Ns(Gs(b3, "hits"), 4))),
                    "dmgType", "arts", "atkScale", Ns(Gs(b3, "atk_scale"), 1.55)),
            };
            return Ms("skill", s1, "skills", Ms(S1, s1, S2, s2, S3, s3),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    // 充能满 2 层时自动释放一次（释放后剩 1 层，继续攒满可再次触发）。
                    // 只对「多层充能技能」生效（S2 开关 / S3 都是 1 层，不会误触发）；不按技能 id 判断，
                    // 避免换装/自选技能后 def 里的 id 与预期不一致导致永远不释放。
                    // 不做敌人判定：官方「充能至上限自动开启」，而 SP 只来自攻击，充满时必然刚打过敌人。
                    Console.WriteLine($"[oblvns-s1] install id={unit.defId} skill={unit.skill?.id} kind={unit.skill?.kind} max={unit.skill?.maxCharges} rule={unit.skill?.rule} cost={unit.skill?.spCost}");
                    double lastCharges = -1;
                    battle.Every(0.05, (bt, __) =>
                    {
                        var sk = unit.skill;
                        if (sk == null) return;
                        if (!(sk.maxCharges > 1.5))
                        {
                            if (lastCharges >= 0)
                            {
                                lastCharges = -1;
                                Console.WriteLine($"[oblvns-s1] 单层技能: id={sk.id} kind={sk.kind} max={sk.maxCharges}");
                            }
                            return;
                        }
                        if (Math.Abs(sk.charges - lastCharges) > 1e-9)
                        {
                            lastCharges = sk.charges;
                            Console.WriteLine($"[oblvns-s1] id={sk.id} kind={sk.kind} sp={sk.sp:0.##}/{sk.spCost} charges={sk.charges}/{sk.maxCharges} active={sk.active} deployed={unit.deployed} canAct={unit.canAct} silenced={unit.hasFlag("silence")} enemies={battle.Enemies.Count(e => e.alive && !e.hidden)}");
                        }
                        if (!unit.alive || !unit.deployed || !unit.canAct) return;
                        if (sk.active || sk.noSkill) return;
                        if (sk.charges < sk.maxCharges - 1e-9) return;
                        if (unit.hasFlag("silence")) return;
                        Console.WriteLine($"[oblvns-s1] auto-cast t={bt.time:0.00}");
                        sk.Activate("DEFAULT", false);
                    }, unit);
                }));
        }

        // =============================================================================================================
        // 晓歌 / 九色鹿（新版本补充：官方无对应棋盘包，技能按技能表黑板实现）
        static Dictionary<string, object> CtableKit(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            const string S1 = "skchr_ctable_1", S2 = "skchr_ctable_2";
            var b1 = Kb(chess, S1);
            var b2 = Kb(chess, S2);
            var s1 = new SkillSpec { kind = "passive", mods = Ms("atkPct", Ns(Gs(b1, "atk"), 0.35)) };
            var s2 = new SkillSpec
            {
                kind = "duration",
                duration = 15,
                mods = Ms("atkPct", Ns(Gs(b2, "atk"), 0.1), "aspd", Ns(Gs(b2, "attack_speed"), 10)),
            };
            return Ms("skill", s1, "skills", Ms(S1, s1, S2, s2));
        }

        static Dictionary<string, object> NcdeerKit(Dictionary<string, object> bb, Dictionary<string, object> chess)
        {
            const string S1 = "skchr_ncdeer_1", S2 = "skchr_ncdeer_2";
            var b1 = Kb(chess, S1);
            var b2 = Kb(chess, S2);
            var s1 = new SkillSpec
            {
                kind = "duration",
                duration = Ns(Gs(b1, "duration"), 15),
                mods = Ms("atkPct", Ns(Gs(b1, "atk"), 0.1)),
            };
            var s2 = new SkillSpec
            {
                kind = "duration",
                duration = Ns(Gs(b2, "duration"), 5),
                mods = Ms("aspd", Ns(Gs(b2, "attack_speed"), 10), "dmgTakenMul", 0.7),
            };
            return Ms("skill", s1, "skills", Ms(S1, s1, S2, s2));
        }

        // =============================================================================================================
        // 苇草 / 行箸 / 濯尘芙蓉 / 炎狱炎熔（补齐缺失 kit）
        static Dictionary<string, object> SddragKit(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_quickattack[3]", S2 = "skchr_sddrag_2";
            var t0 = KitShared.TalentBb(chess, 0);
            var hidden = KitShared.ModuleBb(chess);
            double s2Extra = 0;
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1)
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec) ?? 35,
                        mods = Mods("atkPct", Ns(Gs(sbb, "atk")), "aspd", Ns(Gs(sbb, "attack_speed"))),
                    };
                if (id == S2)
                {
                    s2Extra = Ns(Gs(sbb, "attack@skill.atk_scale"), 0.2);
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec) ?? 23,
                        mods = Mods("atkPct", Ns(Gs(sbb, "atk"))),
                    };
                }
                return new SkillSpec { id = id, kind = "instant" };
            });
            return Ms(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(
                    Talent((battle, unit) =>
                    {
                        double mr = Ns(Gs(t0, "magic_resistance"));
                        if (mr > 0) KitShared.StatBuff(battle, unit, "talent:sddrag:res", ("resFlat", mr));
                    }),
                    Talent((battle, unit) =>
                    {
                        // 精英模组：攻击生命值低于 40% 的敌人时攻击力提升至 115%
                        double ratio = Ns(Gs(hidden, "hp_ratio")), sc = Ns(Gs(hidden, "atk_scale"), 1);
                        if (!(ratio > 0 && sc > 1)) return;
                        battle.On("hit", (ctx, _) =>
                        {
                            var hc = ctx as HitCtx;
                            if (hc?.source == null || !ReferenceEquals(hc.source, unit) || hc.target == null || hc.dmg == null) return;
                            if (hc.target.side != "enemy" || !KitShared.IsMainHit(hc.dmg)) return;
                            if (hc.target.hpRatio <= ratio + 1e-9) hc.dmg.mul *= sc;
                        }, 0, unit);
                    }),
                    Talent((battle, unit) =>
                    {
                        // S2：每次攻击附加攻击力 20%/25% 的法术伤害；期间击败敌人回复 1 点部署费用
                        battle.On("hit", (ctx, _) =>
                        {
                            var hc = ctx as HitCtx;
                            if (hc?.source == null || !ReferenceEquals(hc.source, unit) || hc.target == null || hc.dmg == null) return;
                            if (hc.target.side != "enemy" || !hc.target.alive || hc.dmg.cancel) return;
                            if (!KitShared.IsMainHit(hc.dmg)) return;
                            if (hc.dmg.tags != null && hc.dmg.tags.Contains("sddrag:s2")) return;
                            if (!(s2Extra > 0) || unit.skill == null || !unit.skill.active || unit.skill.id != S2) return;
                            double amount = unit.s.atk * s2Extra;
                            if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return;
                            battle.DealDamage(unit, hc.target, battle.MakeDamage(Ms(
                                "amount", amount, "type", "arts", "isAttack", false, "isSkill", true,
                                "canDodge", false, "tags", KitShared.Tags("skill", "sddrag:s2"))));
                        }, 0, unit);
                        battle.On("death", (ctx, _) =>
                        {
                            if (!Equals(Gs(ctx, "reason"), "killed")) return;
                            if (!(Gs(ctx, "unit") is Unit dead) || dead.side != "enemy") return;
                            var killer = Gs(ctx, "killer") as Unit;
                            var who = killer != null && killer.kind == "token" ? killer.ownerUnit : killer;
                            if (!ReferenceEquals(who, unit)) return;
                            if (unit.skill == null || !unit.skill.active || unit.skill.id != S2) return;
                            if (unit.ownerId == null) return;
                            battle.AddDp(unit.ownerId, 1);
                            battle.Fx("dp", Ms("x", unit.x, "y", unit.y, "n", 1.0, "id", (double)unit.id));
                        }, 0, unit);
                    })));
        }

        static Dictionary<string, object> XingzhKit(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_xingzh_1", S2 = "skchr_xingzh_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double dr = Ns(Gs(t0, "damage_resistance"));
            double traitHeal = Ns(Gs(KitShared.TraitBb(chess), "heal_scale"), 0.75);
            double s2HealRatio = 0, s2Interval = 1;
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1)
                    return new SkillSpec
                    {
                        id = id, kind = "instant", heal = true,
                        onStart = ctx =>
                        {
                            var battle = ctx.battle as Battle;
                            if (battle == null) return null;
                            double scale = Ns(Gs(sbb, "heal_scale"), 2.4);
                            double amount = ctx.unit.s.atk * scale;
                            if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return null;
                            foreach (var a in KitShared.AlliesInGridOf(battle, ctx.unit))
                            {
                                if (a == null || !a.alive) continue;
                                battle.Heal(ctx.unit, a, amount, new HealOpts { tags = new List<string> { "skill", "xingzh" } });
                            }
                            battle.Fx("heal", Ms("x", ctx.unit.x, "y", ctx.unit.y, "id", (double)ctx.unit.id));
                            return null;
                        },
                    };
                if (id == S2)
                {
                    s2HealRatio = Ns(Gs(sbb, "attack@xingzh_s_2[heal].atk_to_hp_recovery_ratio"), 0.15);
                    s2Interval = Math.Max(0.2, Ns(Gs(sbb, "attack@xingzh_s_2[heal].interval"), 1));
                    int targets = Math.Max(1, (int)Math.Floor(Ns(Gs(sbb, "attack@max_target"), 2)));
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec) ?? 24,
                        heal = true, allyTargets = false,
                        mods = Mods("aspd", Ns(Gs(sbb, "attack_speed"))),
                        attack = Ms("dmgType", "heal", "heal",
                            Ms("mode", "multi", "count", (double)targets), "healScale", traitHeal, "maxTargets", (double)targets,
                            "projectile", "none"),
                        onTick = ctx =>
                        {
                            var battle = ctx.battle as Battle;
                            var unit = ctx.unit;
                            if (battle == null || !KitShared.Up(unit)) return null;
                            double acc = (unit.mem.TryGetValue("xingzh:acc", out var av) ? Ns(av) : 0) + ctx.dt;
                            if (acc + 1e-9 < s2Interval) { unit.mem["xingzh:acc"] = acc; return null; }
                            unit.mem["xingzh:acc"] = 0.0;
                            if (!(s2HealRatio > 0)) return null;
                            double amount = unit.s.atk * s2HealRatio;
                            if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return null;
                            foreach (var a in XingzhTargets(battle, unit))
                                if (a != null && a.alive)
                                    battle.Heal(unit, a, amount, new HealOpts { tags = new List<string> { "skill", "xingzh" } });
                            return null;
                        },
                    };
                }
                return new SkillSpec { id = id, kind = "instant" };
            });
            return Ms(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (!(dr > 0)) return;
                    battle.Every(0.5, (b, __) =>
                    {
                        if (!KitShared.Up(unit)) return;
                        var targets = KitShared.AlliesInGridOf(b, unit)
                            .Where(a => a != null && a.alive && !ReferenceEquals(a, unit))
                            .OrderBy(a => a.hpRatio).Take(2).ToList();
                        unit.mem["xingzh:targets"] = targets;
                        foreach (var a in targets) KitShared.HoldProtect(b, a, dr, 0.7, unit);
                    }, unit, null, true);
                })));
        }

        static List<Unit> XingzhTargets(Battle battle, Unit unit)
        {
            if (unit.mem.TryGetValue("xingzh:targets", out var raw) && raw is List<Unit> list && list.Count > 0)
                return list.Where(a => a != null && a.alive).ToList();
            return KitShared.AlliesInGridOf(battle, unit)
                .Where(a => a != null && a.alive && !ReferenceEquals(a, unit))
                .OrderBy(a => a.hpRatio).Take(2).ToList();
        }

        static Dictionary<string, object> Hbisc2Kit(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skcom_atk_up[3]", S2 = "skchr_hbisc2_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double weak = Math.Max(0, Ns(Gs(t0, "damage_scale"), 1.08) - 1);
            double weakDur = Ns(Gs(t0, "weak[magic][limit]"), 5);
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1)
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec) ?? 30,
                        mods = Mods("atkPct", Ns(Gs(sbb, "atk"))),
                    };
                if (id == S2)
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec) ?? 8,
                        onTick = ctx =>
                        {
                            var battle = ctx.battle as Battle;
                            var unit = ctx.unit;
                            if (battle == null || !KitShared.Up(unit)) return null;
                            double acc = (unit.mem.TryGetValue("hbisc2:acc", out var av) ? Ns(av) : 0) + ctx.dt;
                            if (acc + 1e-9 < 1.0) { unit.mem["hbisc2:acc"] = acc; return null; }
                            unit.mem["hbisc2:acc"] = 0.0;
                            double scale = Ns(Gs(sbb, "atk_scale"), 1.1);
                            double slow = Math.Abs(Ns(Gs(sbb, "move_speed"), 0.3));
                            int maxT = Math.Max(1, (int)Math.Floor(Ns(Gs(sbb, "max_target"), 2)));
                            double amount = unit.s.atk * scale;
                            if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return null;
                            var foes = Foes(battle, unit);
                            foreach (var e in foes.Take(maxT))
                            {
                                if (e == null || !e.alive) continue;
                                battle.DealDamage(unit, e, battle.MakeDamage(Ms(
                                    "amount", amount, "type", "arts", "isSkill", true,
                                    "canDodge", false, "tags", KitShared.Tags("skill", "hbisc2"))));
                                if (slow > 0 && e.alive)
                                    battle.ApplyStatus(e, "slow", new StatusOpts { value = slow, duration = 1.5, source = unit });
                            }
                            return null;
                        },
                    };
                return new SkillSpec { id = id, kind = "instant" };
            });
            return Ms(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    if (!(weak > 0 && weakDur > 0)) return;
                    battle.On("hit", (ctx, _) =>
                    {
                        var hc = ctx as HitCtx;
                        if (hc?.source == null || !ReferenceEquals(hc.source, unit) || hc.target == null || hc.dmg == null) return;
                        if (hc.target.side != "enemy" || !hc.target.alive) return;
                        if (!KitShared.IsMainHit(hc.dmg) || hc.dmg.cancel) return;
                        battle.ApplyStatus(hc.target, "artsFragile",
                            new StatusOpts { duration = weakDur, value = weak, source = unit });
                    }, 0, unit);
                })));
        }

        static Dictionary<string, object> Lava2Kit(Dictionary<string, object> bb, Dictionary<string, object> chess,
            Dictionary<string, object> def)
        {
            const string S1 = "skchr_lava2_1", S2 = "skchr_lava2_2";
            var t0 = KitShared.TalentBb(chess, 0);
            double selfSp = Ns(Gs(t0, "lava2_t_1[self].sp"), 20);
            double allySp = Ns(Gs(t0, "lava2_t_1[ally].sp"), 3);
            double s2Scale = 0, s2Interval = 1;
            var ks = VersionKitShared.KitSkills(chess, def, (id, rec, sbb) =>
            {
                if (id == S1)
                {
                    int ext = Math.Max(0, (int)Math.Floor(Ns(Gs(sbb, "ability_range_forward_extend"), 1)));
                    int mt = Math.Max(1, (int)Math.Floor(Ns(Gs(sbb, "attack@max_target"), 2)));
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec) ?? 28,
                        mods = Mods("atkPct", Ns(Gs(sbb, "atk"))),
                        targeting = new TargetingSpec { rangeExtend = ext, maxTargets = mt },
                    };
                }
                if (id == S2)
                {
                    s2Scale = Ns(Gs(sbb, "atk_scale"), 0.35);
                    s2Interval = Math.Max(0.2, Ns(Gs(sbb, "interval"), 1));
                    return new SkillSpec
                    {
                        id = id, kind = "duration", duration = VersionKitShared.PosDur(rec) ?? 33,
                        attack = Ms("noAttack", true),
                        onStart = ctx =>
                        {
                            var battle = ctx.battle as Battle;
                            var unit = ctx.unit;
                            if (battle == null) return null;
                            var best = KitShared.AlliesInGridOf(battle, unit)
                                .Where(a => a != null && a.alive && !ReferenceEquals(a, unit))
                                .OrderByDescending(a => a.s.maxHp).FirstOrDefault();
                            unit.mem["lava2:ring"] = best;
                            unit.mem["lava2:acc"] = 0.0;
                            return null;
                        },
                        onTick = ctx =>
                        {
                            var battle = ctx.battle as Battle;
                            var unit = ctx.unit;
                            if (battle == null || !KitShared.Up(unit)) return null;
                            double acc = (unit.mem.TryGetValue("lava2:acc", out var av) ? Ns(av) : 0) + ctx.dt;
                            if (acc + 1e-9 < s2Interval) { unit.mem["lava2:acc"] = acc; return null; }
                            unit.mem["lava2:acc"] = 0.0;
                            if (!(s2Scale > 0)) return null;
                            var ring = unit.mem.TryGetValue("lava2:ring", out var rv) ? rv as Unit : null;
                            var centers = new List<Unit> { unit };
                            if (ring != null && ring.alive) centers.Add(ring);
                            double amount = unit.s.atk * s2Scale;
                            if (!(amount > 0) || double.IsNaN(amount) || double.IsInfinity(amount)) return null;
                            foreach (var c in centers)
                            {
                                foreach (var e in battle.enemies.ToList())
                                {
                                    if (e == null || !e.alive || !e.deployed || e.hidden) continue;
                                    double d = KitShared.Cheb(c, e);
                                    if (d < 0.5 || d > 1.5) continue;
                                    battle.DealDamage(unit, e, battle.MakeDamage(Ms(
                                        "amount", amount, "type", "arts", "isSkill", true,
                                        "canDodge", false, "tags", KitShared.Tags("skill", "lava2:ring"))));
                                }
                            }
                            return null;
                        },
                    };
                }
                return new SkillSpec { id = id, kind = "instant" };
            });
            return Ms(
                "skills", ks.skills, "skill", ks.skill,
                "talents", KitShared.L(Talent((battle, unit) =>
                {
                    bool IsCaster(Unit a) => Equals(Gs(a?.def, "profession"), "CASTER");
                    void GiveInitial(Unit a)
                    {
                        if (a == null || ReferenceEquals(a, unit) || !IsCaster(a) || !(allySp > 0)) return;
                        if (a.mem.ContainsKey("lava2:init")) return;
                        a.mem["lava2:init"] = true;
                        KitShared.GiveSp(a, allySp, "talent:lava2");
                    }
                    battle.On("deploy", (ctx, _) =>
                    {
                        if (!(ctx is Dictionary<string, object> c)) return;
                        if (!(Gs(c, "unit") is Unit x) || x.kind != "op" || !Equals(x.ownerId, unit.ownerId)) return;
                        if (ReferenceEquals(x, unit))
                        {
                            if (!unit.mem.ContainsKey("lava2:first"))
                            {
                                unit.mem["lava2:first"] = true;
                                if (selfSp > 0) KitShared.GiveSp(unit, selfSp, "talent:lava2");
                            }
                            if (allySp > 0)
                                foreach (var a in battle.allyUnits)
                                    if (a != null && a.alive && a.deployed && a.kind == "op"
                                        && Equals(a.ownerId, unit.ownerId) && IsCaster(a))
                                        KitShared.GiveSp(a, allySp, "talent:lava2");
                        }
                        else if (KitShared.Up(unit))
                            GiveInitial(x);
                    }, 0, unit);
                    battle.On("battleStart", (_, __) =>
                    {
                        if (!KitShared.Up(unit) || !(allySp > 0)) return;
                        foreach (var a in battle.allyUnits)
                            if (a != null && a.alive && a.deployed && a.kind == "op"
                                && Equals(a.ownerId, unit.ownerId) && IsCaster(a))
                                GiveInitial(a);
                    }, 0, unit);
                })));
        }

        // =============================================================================================================
        // 注册（版本棋子 baseId + charId）
        static void RegisterStardustKits()
        {
            void Add(string key, Content.KitBuilder fn)
            {
                if (key == null || Registry.ContainsKey(key)) return;
                Registry[key] = fn;
            }
            Content.KitBuilder amoris = (bb, chess, def) => AmorisKit(bb, chess);
            Content.KitBuilder timoris = (bb, chess, def) => TimorisKit(bb, chess);
            Content.KitBuilder mortis = (bb, chess, def) => MortisKit(bb, chess);
            Content.KitBuilder dolris = (bb, chess, def) => DolrisKit(bb, chess);
            Content.KitBuilder oblvns = (bb, chess, def) => OblvnsKit(bb, chess);

            Add("chess_x_stardust_4185amoris_a", amoris); Add(AMORIS_CHAR, amoris);
            Add("chess_x_stardust_4186tmoris_a", timoris); Add(TMORIS_CHAR, timoris);
            Add("chess_x_stardust_4183mortis_a", mortis); Add(MORTIS_CHAR, mortis);
            Add("chess_x_stardust_4184dolris_a", dolris); Add(DOLRIS_CHAR, dolris);
            Add("chess_x_stardust_4182oblvns_a", oblvns); Add(OBLVNS_CHAR, oblvns);

            Content.KitBuilder ctable = (bb, chess, def) => CtableKit(bb, chess);
            Content.KitBuilder ncdeer = (bb, chess, def) => NcdeerKit(bb, chess);
            Add("chess_x_stardust_497ctable_a", ctable); Add("char_497_ctable", ctable);
            Add("chess_x_stardust_4019ncdeer_a", ncdeer); Add("char_4019_ncdeer", ncdeer);

            // 更改干员：新 id 指回同名官方 kit
            Add("chess_x_stardust_1021kroos2_a", (bb, chess, def) => Kroos2(bb, chess, def));
            Add("chess_x_stardust_373lionhd_a", (bb, chess, def) => Lionhd(bb, chess, def));
            Add("chess_x_stardust_294ayer_a", (bb, chess, def) => Ayer(bb, chess, def));
            Add("chess_x_stardust_440pinecn_a", (bb, chess, def) => Pinecn(bb, chess, def));
            Add("chess_x_stardust_4212nasti_a", (bb, chess, def) => OpNasti(bb, chess, def));
            // 德克萨斯（调度员成员，替代晓歌）：沿用官方 tier1 kit。
            Add("chess_x_stardust_102texas_a", (bb, chess, def) => Texas(bb, chess, def));
            // 凯尔希·思衡托：沿用官方守望者 kit。
            Add("chess_x_stardust_1052kalts2_a", (bb, chess, def) => OpKalts2(bb, chess, def));
            // 塔拉：焰影苇草沿用官方咒愈师 kit，死芒沿用官方塑灵术师 kit；苇草 / 和弦走通用 kit。
            Add("chess_x_stardust_1020reed2_a", (bb, chess, def) => Reed2(bb, chess, def));
            Add("chess_x_stardust_450necras_a", (bb, chess, def) => OpNecras(bb, chess, def));
            // 莫菲丝：沿用官方自选套件里的塑灵术师 kit。
            Add("chess_x_stardust_4152morphs_a", (bb, chess, def) => Morphs(bb, chess, def));
            // 炎批次：斩业星熊 / 赤刃明霄陈沿用官方自选套件 kit，琳琅诗怀雅沿用官方行商 kit；行箸走通用 kit。
            Add("chess_x_stardust_1044hsgma2_a", (bb, chess, def) => OpHsgma2(bb, chess, def));
            Add("chess_x_stardust_1050chen3_a", (bb, chess, def) => OpChen3(bb, chess, def));
            Add("chess_x_stardust_1033swire2_a", Swire2);

            // 补齐：苇草 / 行箸 / 濯尘芙蓉 / 炎狱炎熔
            Content.KitBuilder sddrag = (bb, chess, def) => SddragKit(bb, chess, def);
            Content.KitBuilder xingzh = (bb, chess, def) => XingzhKit(bb, chess, def);
            Content.KitBuilder hbisc2 = (bb, chess, def) => Hbisc2Kit(bb, chess, def);
            Content.KitBuilder lava2 = (bb, chess, def) => Lava2Kit(bb, chess, def);
            Add("chess_x_stardust_261sddrag_a", sddrag); Add("char_261_sddrag", sddrag);
            Add("chess_x_stardust_4172xingzh_a", xingzh); Add("char_4172_xingzh", xingzh);
            Add("chess_x_stardust_1024hbisc2_a", hbisc2); Add("char_1024_hbisc2", hbisc2);
            Add("chess_x_stardust_1011lava2_a", lava2); Add("char_1011_lava2", lava2);
        }
    }
}

