// Stronghold.Sim / Kits/TokenKits.cs
//
// 逐行移植自原工程 server/sim/content/tokens.js 的两段公共实现（tokens.js 尚未整体移植，先放在这里）：
// mapCharTalents（攫升 / 超脱 等“按天赋文本”的天赋安装器）与 touchGospel（Touch 恳切福音，补位与 外勤医疗 共用）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class TokenKits
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);
        static List<object> LA(object o, string k) => KitShared.ListOf(o, k);
        static double Num(object v, double d = 0) => KitShared.Num(v, d);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        static readonly Regex RX_HEAL_SP = new Regex("治疗.*技力", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        static readonly Regex RX_KNOCKDOWN = new Regex("被击倒", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        static readonly Regex RX_CONDITIONAL = new Regex("时|每|若|当", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        static bool ExitCounts(Dictionary<string, object> ctx)
            => (Get(ctx, "reason") as string) == "killed"
               || ((Get(ctx, "reason") as string) == "retreat" && Json.Truthy(Get(ctx, "dying")));

        /// <summary>按 def.talents 的描述文本推出天赋安装器（tokens.js mapCharTalents）。</summary>
        public static List<object> MapCharTalents(Dictionary<string, object> def)
        {
            var outp = new List<object>();
            var talents = LA(def, "talents");
            if (talents == null) return outp;
            foreach (var t in talents)
            {
                if (!(t is Dictionary<string, object> td)) continue;
                var bb = O(td, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                string text = Convert.ToString(Get(td, "description") ?? "", System.Globalization.CultureInfo.InvariantCulture);
                double sp = Num(Get(bb, "sp"));
                if (sp > 0 && RX_HEAL_SP.IsMatch(text))
                {
                    outp.Add(KitShared.M("install", (object)(Action<Battle, Unit>)((battle, unit) =>
                    {
                        battle.On("heal", (ctx, _) =>
                        {
                            var c = (HealCtx)ctx;
                            var tg = c.target;
                            if (!ReferenceEquals(c.source, unit) || (c.opts != null && c.opts.regen) || tg == null) return;
                            if (tg.kind == "device" || tg.skill == null || tg.skill.noSkill) return;
                            tg.skill.GainSp(sp, "talent");
                        }, -200, unit);
                    })));
                }
                else if (sp > 0 && RX_KNOCKDOWN.IsMatch(text))
                {
                    outp.Add(KitShared.M("install", (object)(Action<Battle, Unit>)((battle, unit) =>
                    {
                        battle.On("death", (ctx, _) =>
                        {
                            var c = (Dictionary<string, object>)ctx;
                            var d = Get(c, "unit") as Unit;
                            if (!ExitCounts(c) || !unit.alive || !unit.deployed || unit.skill == null) return;
                            if (d == null || ReferenceEquals(d, unit) || d.kind != "op" || !Equals(d.ownerId, unit.ownerId)) return;
                            var set = unit.rangeKeySet ?? new HashSet<int>(unit.rangeKeys ?? new List<int>());
                            if (set.Contains(d.tileR * Constants.COLS + d.tileC))
                            {
                                unit.skill.GainSp(sp, "talent");
                                battle.Fx("spGain", KitShared.M("x", unit.x, "y", unit.y, "id", (double)unit.id, "n", sp));
                            }
                        }, 0, unit);
                    })));
                }
                else if (!RX_CONDITIONAL.IsMatch(text))
                {
                    var mods = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (Num(Get(bb, "atk")) != 0) mods["atkPct"] = Num(Get(bb, "atk"));
                    if (Num(Get(bb, "def")) != 0) mods["defPct"] = Num(Get(bb, "def"));
                    if (Num(Get(bb, "max_hp")) != 0) mods["hpPct"] = Num(Get(bb, "max_hp"));
                    if (Num(Get(bb, "attack_speed")) != 0) mods["aspd"] = Num(Get(bb, "attack_speed"));
                    if (mods.Count > 0)
                    {
                        string key = "talent:" + ((Get(td, "name") as string) ?? "stat");
                        outp.Add(KitShared.M("install", (object)(Action<Battle, Unit>)((battle, unit) =>
                            battle.AddBuff(unit, KitShared.M("key", key, "persist", true, "allowDead", true,
                                "mods", mods, "tags", KitShared.Tags("talent"))))));
                    }
                }
            }
            return outp;
        }

        /// <summary>Touch 恳切福音（tokens.js touchGospel）：返回 { skill, install }。</summary>
        public static Dictionary<string, object> TouchGospel(Dictionary<string, object> bb, Dictionary<string, object> skill)
        {
            double hpRatio = Num(Get(bb, "hp_ratio"));
            double boost = Num(Get(bb, "heal_scale"), 1);
            double extra = Num(Get(bb, "attack@addition_heal_scale"));
            var targeting = new TargetingSpec();
            if (Num(Get(bb, "attack@max_target")) > 1) targeting.maxTargets = Math.Floor(Num(Get(bb, "attack@max_target"), 1));
            if (Get(skill, "rangeGrid") is List<object> rg && rg.Count > 0) targeting.rangeGrid = rg;
            double dur = Num(Get(skill, "duration"));

            var spec = new SkillSpec
            {
                kind = dur > 0 ? "duration" : "instant",
                heal = true,
                mods = Num(Get(bb, "atk")) != 0 ? KitShared.M("atkPct", Num(Get(bb, "atk"))) : null,
                targeting = targeting,
                onHit = ctx =>
                {
                    double heal = ctx.heal ?? 0;
                    if (!(extra > 0) || ctx.target == null || !(heal > 0)) return null;
                    var battle = (Battle)ctx.battle;
                    var unit = ctx.unit;
                    var target = ctx.target;
                    // onHit 每个被治疗目标触发一次：额外治疗随该次行动的第一次（主目标）
                    double n = unit.stats.attacks;
                    if (unit.mem.TryGetValue("touchExtraAt", out var tv) && Num(tv) == n) return null;
                    unit.mem["touchExtraAt"] = n;
                    var best = target;
                    foreach (var a in battle.AlliesInRadius(target.x, target.y, 1))
                    {
                        if (ReferenceEquals(a, target) || !battle.AllySelectable(a, unit)) continue;
                        if ((a.s.flags.TryGetValue("noHeal", out var nh) && nh) || (a.profile != null && a.profile.noHeal)) continue;
                        if (Math.Abs(a.tileR - target.tileR) + Math.Abs(a.tileC - target.tileC) != 1) continue;
                        if (a.hpRatio < best.hpRatio - 1e-9) best = a;
                    }
                    battle.Heal(unit, best, heal * extra);
                    return null;
                },
            };

            return KitShared.M(
                "skill", spec,
                "install", (Action<Battle, Unit>)((battle, unit) =>
                {
                    battle.On("heal", (ctx, _) =>
                    {
                        var c = (HealCtx)ctx;
                        if (!ReferenceEquals(c.source, unit) || (c.opts != null && c.opts.regen)) return;
                        if (unit.skill == null || !unit.skill.active || c.target == null) return;
                        if (boost != 1 && hpRatio > 0 && c.target.hpRatio < hpRatio - 1e-9) c.amount *= boost;
                    }, 0, unit);
                }));
        }
    }
}
