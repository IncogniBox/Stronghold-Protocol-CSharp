// Stronghold.Sim / TraitMods.cs
//
// 逐行移植自原工程 server/sim/content/traitMods.js：引擎级「特性里的攻击速度行」。官方表把一行拆成两半 —— 数值在
// battle_equip_table 的黑板（attack_speed），条件只在候选句子里；build-data 把黑板折进 trait.bb 后，没有任何 sim 代码
// 读它。本文件只认一种条件：「攻击范围内存在N名及以上敌人时」（REA-Y 模组），条件成立才加 aspd。其余形状（手写 kit
// 已实现的、仅限集成战略的、不认识的）一律不装，规则里给出 reason 便于对拍与排查。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>特性攻击速度行的解析结果（JS 的 {value, condition, clause, source, reason}）。</summary>
    public sealed class TraitAspdRule
    {
        public double value;
        public Func<Battle, Unit, bool> condition;
        public string clause;
        public string source;
        /// <summary>ok / kit / mode / unknown / no-text</summary>
        public string reason;
    }

    public static class TraitMods
    {
        /// <summary>引擎规则装的 buff 键（每个干员一条；refresh:'keep' 让重复检查不续时长）。</summary>
        public const string TRAIT_ASPD_BUFF = "trait:attack_speed";

        static readonly Regex RX_TAG = new Regex("<[^>]*>", RegexOptions.Compiled);
        static readonly Regex RX_CROWD = new Regex("攻击范围内(?:存在|有)", RegexOptions.Compiled);
        static readonly Regex RX_EXIST_N = new Regex(@"存在\s*(\d+)\s*名", RegexOptions.Compiled);
        static readonly Regex RX_LIFELOST = new Regex("被击倒时不撤退", RegexOptions.Compiled);
        static readonly Regex RX_NOT_BLOCKING = new Regex("未阻挡敌人时", RegexOptions.Compiled);
        static readonly Regex RX_NOT_BLOCKING2 = new Regex("不阻挡敌人时", RegexOptions.Compiled);
        static readonly Regex RX_HP_ABOVE = new Regex(@"生命值高于\s*\d+(?:\.\d+)?\s*%", RegexOptions.Compiled);
        static readonly Regex RX_GROUND_ENEMY = new Regex("存在地面敌人", RegexOptions.Compiled);
        static readonly Regex RX_ELEM_ALLY = new Regex("受到元素损伤的友方单位", RegexOptions.Compiled);
        static readonly Regex RX_STORED_ENERGY = new Regex("拥有已储存的攻击能量时", RegexOptions.Compiled);
        static readonly Regex RX_MODE = new Regex("在集成战略中", RegexOptions.Compiled);

        static readonly Regex[] KIT_OWNED =
        {
            RX_LIFELOST, RX_NOT_BLOCKING, RX_NOT_BLOCKING2, RX_HP_ABOVE,
            RX_GROUND_ENEMY, RX_ELEM_ALLY, RX_STORED_ENERGY,
        };

        static readonly Regex[] MODE_SPECIFIC = { RX_MODE };

        static object Get(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        static double Num(object v, double d = 0)
            => v is double dd && !double.IsNaN(dd) && !double.IsInfinity(dd) ? dd : d;

        static bool IsFiniteAttackSpeed(object bb)
            => bb is Dictionary<string, object> d && d.TryGetValue("attack_speed", out var v)
               && v is double x && !double.IsNaN(x) && !double.IsInfinity(x);

        /// <summary>去掉官方的行内标记（`&lt;@ba.vup&gt;+12&lt;/&gt;`）。</summary>
        public static string PlainText(object s)
            => RX_TAG.Replace(s == null ? "" : Convert.ToString(s, CultureInfo.InvariantCulture), "");

        /// <summary>句子中「最后一次『攻击速度』」之前的那段 —— 条件；没有攻击速度或它在最前面时为 ''。</summary>
        public static string ConditionClause(object text)
        {
            string s = PlainText(text);
            int i = s.LastIndexOf("攻击速度", StringComparison.Ordinal);
            return i <= 0 ? "" : s.Substring(0, i).Trim();
        }

        /// <summary>可以读出条件的 trait/statement 文本，最具体的（模组加的那行）在前。</summary>
        public static List<string> TraitClauses(Dictionary<string, object> def)
        {
            var raw = Get(def, "raw") as Dictionary<string, object>;
            var t = raw != null ? Get(raw, "trait") as Dictionary<string, object> : null;
            var outp = new List<string>();
            var candidates = new List<object>
            {
                Get(t, "moduleDescRaw"), Get(t, "moduleDesc"), Get(t, "descRaw"), Get(t, "desc"),
                raw != null && Get(raw, "trait") is string ? Get(raw, "trait") : null,
            };
            foreach (var c in candidates)
            {
                string p = PlainText(c).Trim();
                if (p != "" && !outp.Contains(p)) outp.Add(p);
            }
            return outp;
        }

        /// <summary>trait 级攻击速度行可能落在的黑板，最权威的在前：trait.bb，然后是隐藏模组天赋（index −1）。</summary>
        public static List<Dictionary<string, object>> AttackSpeedSources(Dictionary<string, object> def)
        {
            var outp = new List<Dictionary<string, object>>();
            var raw = Get(def, "raw") as Dictionary<string, object>;
            var trait = Get(raw, "trait") as Dictionary<string, object>;
            var tb = Get(trait, "bb") as Dictionary<string, object>;
            if (IsFiniteAttackSpeed(tb)) outp.Add(tb);
            if (Get(raw, "talents") is List<object> talents)
                foreach (var t in talents)
                {
                    if (!(t is Dictionary<string, object> td)) continue;
                    if (!(Get(td, "index") is double idx) || idx != -1) continue;
                    var bb = Get(td, "bb") as Dictionary<string, object>;
                    if (!IsFiniteAttackSpeed(bb)) continue;
                    bool seen = false;
                    foreach (var x in outp) if (ReferenceEquals(x, bb)) { seen = true; break; }
                    if (!seen) outp.Add(bb);
                }
            return outp;
        }

        /// <summary>「攻击范围内存在N名及以上敌人时」：N 从句子读（默认 2），用引擎自己的索敌计数。</summary>
        static Func<Battle, Unit, bool> CrowdInRange(string clause)
        {
            if (!RX_CROWD.IsMatch(clause)) return null;
            if (!clause.Contains("敌人")) return null; // 排除「…存在受到元素损伤的友方单位时」
            double need = Math.Max(1, Math.Floor(Professions.TextCount(clause, RX_EXIST_N, 2, "exist-n"))); // loop-cap: textCount exist-n
            return (battle, unit) => battle.EnemiesInKeys(unit.rangeKeys, unit, unit.profile).Count >= need;
        }

        /// <summary>解析 def 的特性攻击速度行；def 没有这一行时返回 null。</summary>
        public static TraitAspdRule TraitAttackSpeedRule(Dictionary<string, object> def)
        {
            var sources = AttackSpeedSources(def);
            if (sources.Count == 0) return null;
            double value = Num(sources[0]["attack_speed"]);
            if (value == 0) return null;
            foreach (var text in TraitClauses(def))
            {
                string clause = ConditionClause(text);
                if (clause == "") continue;
                var condition = CrowdInRange(clause);
                if (condition != null)
                    return new TraitAspdRule { value = value, condition = condition, clause = clause, source = text, reason = "ok" };
                bool mode = false;
                foreach (var re in MODE_SPECIFIC) if (re.IsMatch(clause)) { mode = true; break; }
                if (mode)
                    return new TraitAspdRule { value = value, condition = null, clause = clause, source = text, reason = "mode" };
                bool kit = false;
                foreach (var re in KIT_OWNED) if (re.IsMatch(clause)) { kit = true; break; }
                return new TraitAspdRule
                {
                    value = value, condition = null, clause = clause, source = text,
                    reason = kit ? "kit" : "unknown",
                };
            }
            return new TraitAspdRule { value = value, condition = null, clause = "", source = null, reason = "no-text" };
        }

        /// <summary>把 def 的特性攻击速度行装到干员上（条件成立时才有该属性）。从 _setupUnit 调一次。</summary>
        public static TraitAspdRule InstallTraitAttackSpeed(Battle battle, Unit unit)
        {
            if (unit == null || unit.kind != "op" || unit._traitAspdInstalled) return null;
            TraitAspdRule rule;
            try { rule = TraitAttackSpeedRule(unit.def); } catch { rule = null; }
            if (rule == null || rule.condition == null) return rule;
            unit._traitAspdInstalled = true;
            var mods = new Dictionary<string, object>(StringComparer.Ordinal) { ["aspd"] = rule.value };
            void Check()
            {
                bool want = unit.alive && unit.deployed && rule.condition(battle, unit);
                bool has = unit.FindBuff(TRAIT_ASPD_BUFF) != null;
                if (want && !has)
                    battle.AddBuff(unit, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = TRAIT_ASPD_BUFF, ["mods"] = mods, ["refresh"] = "keep",
                        ["tags"] = new List<object> { "trait" },
                    });
                else if (!want && has) battle.RemoveBuff(unit, TRAIT_ASPD_BUFF);
            }
            battle.On("tick", (ctx, b) => Check(), 0, unit);
            battle.On("battleStart", (ctx, b) => Check(), 0, unit);
            battle.On("deploy", (ctx, b) =>
            {
                if (ctx is Dictionary<string, object> d && d.TryGetValue("unit", out var u2) && ReferenceEquals(u2, unit)) Check();
            }, 0, unit);
            return rule;
        }
    }
}
