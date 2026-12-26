// Stronghold.Sim / Kits/TokenKitsSimple.cs
//
// 逐行移植自原工程 server/sim/content/tokens.js 的 token kit 注册表与**简单**的几支：
//   inert（投递坐标 / 风雪之眼 ×3 / 保护目标）、医疗探机、诅咒娃娃、沙之碑、战术装备、“小自在”、
//   “耀阳”、纸偶、香槟炸弹、从不混淆的方向、黄金盟誓、预备干员-医疗、Touch。
// 复杂的五支（海嗣 / 狼群 / 流形 / 防护单元 / 炎佑）与 battle 级 install 见 TokenKits2.cs。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class TokenKits
    {
        internal delegate Dictionary<string, object> RawKit(Dictionary<string, object> bb,
            Dictionary<string, object> raw, Dictionary<string, object> def);

        static readonly Regex RX_AUTO_DESTROY = new Regex(@"(\d+(?:\.\d+)?)秒后自动销毁",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>tokenId → kit 构建器（tokens.js 的 RAW_KITS + `fromTokens` 包装）。</summary>
        public static readonly Dictionary<string, Content.KitBuilder> Registry
            = new Dictionary<string, Content.KitBuilder>(StringComparer.Ordinal);

        static TokenKits()
        {
            void Add(string id, RawKit f) => Registry[id] = Wrap(f);
            Add(TokenCore.TOKEN_IDS["healDrone"], HealDrone);
            Add(TokenCore.TOKEN_IDS["curseDoll"], CurseDoll);
            Add(TokenCore.TOKEN_IDS["obelisk"], Obelisk);
            Add(TokenCore.TOKEN_IDS["rosmonGear"], RosmonGear);
            Add(TokenCore.TOKEN_IDS["duskDragon"], DuskDragon);
            Add(TokenCore.TOKEN_IDS["seaborn"], Seaborn);
            Add(TokenCore.TOKEN_IDS["radiantSword"], RadiantSword);
            Add(TokenCore.TOKEN_IDS["paperDoll"], PaperDoll);
            Add(TokenCore.TOKEN_IDS["wolfPack"], WolfPack);
            Add(TokenCore.TOKEN_IDS["manifold"], Manifold);
            Add(TokenCore.TOKEN_IDS["champagne"], Champagne);
            Add(TokenCore.TOKEN_IDS["ulpiaMarker"], UlpiaMarker);
            Add(TokenCore.TOKEN_IDS["goldenOath"], GoldenOath);
            Add(TokenCore.TOKEN_IDS["catShield"], CatShield);
            Add(TokenCore.TOKEN_IDS["deliveryTarget"], Inert(true));
            Add(TokenCore.TOKEN_IDS["eagle1"], Inert(true));
            Add(TokenCore.TOKEN_IDS["eagle2"], Inert(true));
            Add(TokenCore.TOKEN_IDS["eagle3"], Inert(true));
            Add(TokenCore.TOKEN_IDS["iceTarget"], Inert());
            Add(TokenCore.TOKEN_IDS["yanyou"], Yanyou);
            Add(TokenCore.TOKEN_IDS["reserveMedic"], ReserveMedic);
            Add(TokenCore.TOKEN_IDS["touch"], Touch);
        }

        /// <summary>tokens.js 的注册表包装：kit 上盖 `fromTokens`（部署上限只认这一批）。</summary>
        static Content.KitBuilder Wrap(RawKit f) => (bb, raw, def) =>
        {
            var k = f(bb ?? new Dictionary<string, object>(StringComparer.Ordinal),
                raw ?? new Dictionary<string, object>(StringComparer.Ordinal), def);
            if (k != null) k["fromTokens"] = true;
            return k;
        };

        // ---- battle 级共享状态（tokens.js 的 stateOf）----

        internal static Dictionary<string, object> State(Battle battle) => KitShared6.Bstate(battle);

        /// <summary>每一方上一名部署的干员（“耀阳” 的 卡西米尔 判定）。</summary>
        internal static Dictionary<object, Unit> LastOp(Battle battle)
        {
            var st = State(battle);
            if (st.TryGetValue("lastOp", out var v) && v is Dictionary<object, Unit> m) return m;
            var map = new Dictionary<object, Unit>();
            st["lastOp"] = map;
            return map;
        }

        /// <summary>防护单元当前连着的干员（装置效果不叠加）。</summary>
        internal static Dictionary<object, Unit> CatTargets(Battle battle)
        {
            var st = State(battle);
            if (st.TryGetValue("catTargets", out var v) && v is Dictionary<object, Unit> m) return m;
            var map = new Dictionary<object, Unit>();
            st["catTargets"] = map;
            return map;
        }

        // ---- inert（投递坐标 / 风雪之眼 / 保护目标）----

        static RawKit Inert(bool hideFromEnemies = false, double? block = null) => (bb, raw, def) =>
            M("skill", null,
                "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    if (hideFromEnemies) TokenCore.Untargetable(battle, unit);
                    if (block != null)
                        battle.AddBuff(unit, M("key", "token:block", "persist", true, "allowDead", true,
                            "mods", M("blockCnt", block.Value)));
                }));

        // ---- 医疗探机（赫默 S2）----

        static Dictionary<string, object> HealDrone(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def) =>
            M("skill", null,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    var v = TokenCore.VariantOf(unit);
                    var sk = KitShared.Get(v, "skill") as Dictionary<string, object>
                             ?? KitShared.Get(KitShared.Get(unit.def, "raw"), "skill") as Dictionary<string, object>;
                    string sid = Convert.ToString(KitShared.Get(sk, "skillId") ?? KitShared.Get(sk, "id") ?? "",
                        System.Globalization.CultureInfo.InvariantCulture);
                    double life = Regex.IsMatch(sid, "^skcom_withdraw") ? KitShared.Num(KitShared.Get(sk, "duration"), 0) : 0;
                    if (!(life > 0))
                    {
                        string desc = Convert.ToString(KitShared.Get(sk, "desc") ?? KitShared.Get(sk, "description") ?? "",
                            System.Globalization.CultureInfo.InvariantCulture);
                        double secs = Professions.TextFinite(desc, RX_AUTO_DESTROY, double.NaN);
                        if (!double.IsNaN(secs) && !double.IsInfinity(secs)) life = secs;
                    }
                    TokenCore.OnDeploy(battle, unit, _ => TokenCore.ScheduleLifetime(battle, unit, life));
                }));

        // ---- 诅咒娃娃（巫恋 S2）----

        static Dictionary<string, object> CurseDoll(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            var mods = M();
            if (Num(Get(bb, "atk")) != 0) mods["atkPct"] = Num(Get(bb, "atk"));
            if (Num(Get(bb, "def")) != 0) mods["defPct"] = Num(Get(bb, "def"));
            double life = Num(Get(Get(def, "skill"), "duration"));
            const double AURA = 0.2;
            var skill = new SkillSpec
            {
                kind = "passive",
                onStart = ctx => { ctx.unit.mem["auraAcc"] = AURA; return null; },
                onTick = ctx =>
                {
                    var battle = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    double acc = KitShared.Num(unit.mem.TryGetValue("auraAcc", out var av) ? av : null, 0) + ctx.dt;
                    unit.mem["auraAcc"] = acc;
                    if (acc < AURA - 1e-9) return null;
                    unit.mem["auraAcc"] = 0.0;
                    var keys = unit.rangeKeySet ?? new HashSet<int>(unit.rangeKeys ?? new List<int>());
                    foreach (var e in TokenCore.EnemiesOnKeys(battle, keys))
                        battle.AddBuff(e, M("key", "token:curseDoll", "duration", AURA + 0.15, "refresh", "extend",
                            "mods", mods, "source", unit));
                    return null;
                },
            };
            return M("skill", skill,
                "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    TokenCore.OnDeploy(battle, unit, _ => TokenCore.ScheduleLifetime(battle, unit, life));
                    // PRTS 诅咒娃娃 备注：巫恋退场时强制撤退场上的诅咒娃娃
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "unit"), unit.ownerUnit) && unit.alive)
                            battle.Retreat(unit, "expired", true);
                    }, 0, unit);
                }));
        }

        // ---- 沙之碑（蜜蜡 S2）----

        static Dictionary<string, object> Obelisk(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            object grid = Get(Get(def, "skill"), "rangeGrid") ?? TokenCore.GRID_3X3;
            double life = Num(Get(TokenCore.TalentBb(def, "duration"), "duration"));
            return M("skill", null,
                "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    TokenCore.OnDeploy(battle, unit, _ =>
                    {
                        TokenCore.Burst(battle, unit, grid, TokenCore.OwnerAtk(unit) * Num(Get(bb, "atk_scale"), 0),
                            "arts", Num(Get(bb, "stun")), 1, unit, "summonBurst");
                        TokenCore.ScheduleLifetime(battle, unit, life);
                    });
                }));
        }

        // ---- 迷迭香的战术装备 ----

        static Dictionary<string, object> RosmonGear(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            var t = TokenCore.TalentBb(def, "duration");
            double life = Num(Get(t, "duration"));
            double defFlat = Num(Get(t, "def"));
            return M("skill", null,
                "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    TokenCore.OnDeploy(battle, unit, _ =>
                    {
                        TokenCore.Burst(battle, unit, Get(Get(def, "skill"), "rangeGrid") ?? TokenCore.GRID_3X3, 0,
                            "phys", Num(Get(bb, "stun")), 1, unit, "summonStun");
                        TokenCore.ScheduleLifetime(battle, unit, life);
                    });
                    if (defFlat != 0)
                        battle.On("tick", (_, __) =>
                        {
                            if (!unit.alive || unit.blocking.Count == 0) return;
                            foreach (var e in unit.blocking)
                                if (e.alive)
                                    battle.AddBuff(e, M("key", "token:rosmonGear", "duration", 0.2, "refresh", "extend",
                                        "mods", M("defFlat", defFlat), "source", unit));
                        }, 0, unit);
                }));
        }

        // ---- “小自在”（夕 点睛）----

        static Dictionary<string, object> DuskDragon(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            double life = Num(Get(TokenCore.TalentBb(def, "duration"), "duration"));
            return M("skill", null,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                    TokenCore.OnDeploy(battle, unit, _ =>
                        TokenCore.ScheduleLifetime(battle, unit,
                            unit.mem.TryGetValue("lifeOverride", out var lo) ? Num(lo) : life))));
        }

        // ---- “耀阳”（耀骑士临光 S3）----

        static Dictionary<string, object> RadiantSword(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            object grid = Get(Get(def, "skill"), "rangeGrid") ?? TokenCore.GRID_PLUS;
            double blockedScale = Num(Get(Get(def, "traitBb"), "atk_scale"), 1);
            var trait = blockedScale != 1
                ? M("dmgMul", (Func<IAiBattle, Unit, Unit, double>)((b, u, t) => t != null && t.blockedBy != null ? blockedScale : 1))
                : M();
            return M("skill", null,
                "trait", trait,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    TokenCore.BindToOwnerSkill(battle, unit);
                    TokenCore.OnDeploy(battle, unit, _ =>
                    {
                        var last = LastOp(battle).TryGetValue(unit.ownerId ?? KitShared6.NULL_KEY, out var lv) ? lv : null;
                        bool kaz = last != null && last.def != null
                                   && (KitShared.Get(last.def, "bonds") as List<object>)?.Contains("kazimierzShip") == true;
                        TokenCore.Burst(battle, unit, grid, TokenCore.OwnerAtk(unit) * Num(Get(bb, "atk_scale"), 0),
                            "true", Num(Get(bb, "stun")), kaz ? 2 : 1, unit, "radiantSword");
                    });
                }));
        }

        // ---- 纸偶（风丸 S2）----

        static Dictionary<string, object> PaperDoll(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            double scale = Num(Get(TokenCore.TalentBb(def, "damage_scale"), "damage_scale"));
            return M("skill", null,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                    TokenCore.OnDeploy(battle, unit, _ =>
                    {
                        if (scale > 0 && !TokenCore.Managed(unit))
                            TokenCore.Burst(battle, unit, TokenCore.GRID_3X3, unit.s.atk * scale, "arts", 0, 1, unit, "paperDoll");
                    })));
        }

        // ---- 香槟炸弹（琳琅诗怀雅 S2）----

        static Dictionary<string, object> Champagne(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            double scale = Num(KitShared.Get(bb, "attack@atk_scale") ?? Get(bb, "atk_scale"));
            double slug = Num(KitShared.Get(bb, "attack@sluggish") ?? Get(bb, "sluggish"));
            double extraAfter = KitShared.Get(bb, "duration_switch") is double ds ? ds : double.PositiveInfinity;
            var skill = new SkillSpec
            {
                kind = "passive",
                onTick = ctx =>
                {
                    var battle = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    if (!unit.alive) return null;
                    Unit hit = null;
                    foreach (var e in battle.enemies)
                    {
                        if (!Targeting.CanTargetEnemy(unit, e, TokenHolds.CHAMPAGNE_TRIGGER)) continue;
                        bool on = e.def != null && e.def.ContainsKey("hitArea")
                            ? Body.BodyOnTile((IBodyUnit)e, unit.tileR, unit.tileC)
                            : Math.Abs(e.x - unit.tileC) <= 0.5 && Math.Abs(e.y - unit.tileR) <= 0.5;
                        if (on && (hit == null || e.spawnSeq < hit.spawnSeq)) hit = e;
                    }
                    if (hit == null) return null;
                    int hits = battle.time - unit.deployedAt >= extraAfter - 1e-9 ? 2 : 1;
                    double amount = TokenCore.OwnerAtk(unit) * scale;
                    for (int i = 0; i < hits && hit.alive; i++)
                        battle.DealDamage(unit, hit, battle.MakeDamage(M("amount", amount, "type", "phys",
                            "isSkill", true, "tags", KitShared.Tags("summon", "trap"))));
                    if (hit.alive && slug > 0) battle.ApplyStatus(hit, "sluggish", new StatusOpts { duration = slug, source = unit });
                    battle.Fx("champagneBomb", M("x", unit.x, "y", unit.y, "id", (double)unit.id, "target", (double)hit.id,
                        "hits", (double)hits, "consumed", true));
                    battle.Retreat(unit, "expired", true);
                    return null;
                },
            };
            return M("skill", skill,
                "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    TokenCore.Untargetable(battle, unit);
                    TokenHolds.ChampagneHold(battle, unit);
                }));
        }

        // ---- 从不混淆的方向（乌尔比安 S3）----

        static Dictionary<string, object> UlpiaMarker(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def) =>
            M("skill", null,
                "trait", M("noAttack", true),
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    TokenCore.Untargetable(battle, unit);
                    TokenCore.BindToOwnerSkill(battle, unit);

                    void Home()
                    {
                        if (!unit.alive) return;
                        int r = unit.tileR, c = unit.tileC;
                        battle.Retreat(unit, "expired", true);
                        var o = TokenCore.OwnerOf(unit);
                        if (o != null && o.alive && o.deployed && (o.tileR != r || o.tileC != c)
                            && battle.MoveRedeploy(o, r, c, true))
                            battle.Fx("ulpiaReturn", M("x", (double)c, "y", (double)r, "id", (double)o.id));
                    }

                    battle.On("skillEnd", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (!ReferenceEquals(KitShared.Get(c, "unit"), unit.ownerUnit)) return;
                        if (!(unit.mem.TryGetValue("boundActivation", out var ba) && ba != null)) return;
                        var sk = KitShared.Get(c, "skill") as SkillRuntime;
                        if (sk != null && KitShared.Num(ba, double.NaN) == sk.activations) Home();
                    }, 10, unit);
                    battle.On("death", (ctx, _) =>
                    {
                        var c = (Dictionary<string, object>)ctx;
                        if (ReferenceEquals(KitShared.Get(c, "unit"), unit.ownerUnit) && unit.alive)
                            battle.Retreat(unit, "expired", true);
                    }, 0, unit);
                }));

        // ---- 黄金盟誓（维娜·维多利亚 S3）----

        static Dictionary<string, object> GoldenOath(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            bool trueDmg = Regex.IsMatch(Convert.ToString(Get(def, "trait") ?? "",
                System.Globalization.CultureInfo.InvariantCulture), "真实伤害");
            return M("skill", null,
                "trait", trueDmg ? M("dmgType", "true") : M(),
                "install", (Action<Battle, Unit>)((battle, unit) => TokenCore.BindToOwnerSkill(battle, unit)));
        }

        // ---- 预备干员-医疗 / Touch（band map characters）----

        static Dictionary<string, object> ReserveMedic(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            var k = Get(def, "skill") != null
                ? Generic.Kit(bb, raw, def)
                : M("skill", null, "talents", new List<object>());
            var outp = new Dictionary<string, object>(k, StringComparer.Ordinal);
            var talents = KitShared.Get(k, "talents") as List<object> ?? new List<object>();
            outp["talents"] = talents.Concat(MapCharTalents(def)).ToList();
            return outp;
        }

        static Dictionary<string, object> Touch(Dictionary<string, object> bb, Dictionary<string, object> raw,
            Dictionary<string, object> def)
        {
            var sk = Get(def, "skill") as Dictionary<string, object>;
            var talents = MapCharTalents(def);
            if (sk == null) return M("skill", null, "talents", talents);
            var g = TouchGospel(bb, sk);
            if (Get(sk, "rangeGrid") is List<object> rg && rg.Count > 0
                && g["skill"] is SkillSpec spec)
                spec.trigger = new TriggerSpec { rule = "ACTIVE_RANGE", grid = rg };
            return M("talents", talents, "skill", g["skill"], "install", g["install"]);
        }
    }
}
