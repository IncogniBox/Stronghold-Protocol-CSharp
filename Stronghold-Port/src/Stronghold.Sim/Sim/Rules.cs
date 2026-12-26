// Stronghold.Sim / Rules.cs
//
// 逐行移植自原工程 shared/plugins/rules.js（玩法规则开关：表、声明读取、Forge 行为导入、合成、变形配对策略）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>装备槽策略（官方单例 / plus 策略，与 rules.js 的同名对象逐字同形）。</summary>
    public sealed class SlotPolicy
    {
        public Func<object, double> slotsUsed;
        public Func<object, object> slotCap;
        public Func<object, bool> occupies;
        public Func<object, object, bool> accepts;
        public Func<object, object, int> replacedIndex;
    }

    public static class Rules
    {
        static Dictionary<string, object> Phrase(string option, string text)
            => new Dictionary<string, object>(StringComparer.Ordinal) { [option] = text };

        /// <summary>闭枚举的四个规则开关：options[0] 是缺省；phrase 只写非缺省选项。</summary>
        public static readonly Dictionary<string, object> RULE_SWITCHES = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["shopBias"] = KitShared.M("options", new List<object> { "official", "bondBias" },
                "phrase", Phrase("bondBias", "商店装备偏向已激活盟约")),
            ["prepLoadout"] = KitShared.M("options", new List<object> { "locked", "prep" },
                "phrase", Phrase("prep", "休整期可调整技能与模组")),
            ["morphPairing"] = KitShared.M("options", new List<object> { "official", "plus" },
                "phrase", Phrase("plus", "变形同构体不占格，仅配对最左盟约装备")),
            ["unequip"] = KitShared.M("options", new List<object> { "official", "allow" },
                "phrase", Phrase("allow", "可以卸下装备")),
        };

        public static readonly List<object> RULE_NAMES = RULE_SWITCHES.Keys.Cast<object>().ToList();

        public static readonly List<object> GAMEPLAY_RULE_CLASSES = new List<object> { "content", "script", "trusted" };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Own(IDictionary<string, object> o, string k) => o != null && o.ContainsKey(k);
        static bool Truthy(object v) => Json.Truthy(v);

        static List<object> OptionsOf(string name) => (List<object>)Get(Get(RULE_SWITCHES, name), "options");

        static bool IsOption(string name, object option)
            => name != null && RULE_SWITCHES.ContainsKey(name) && option is string s && OptionsOf(name).Any(o => Equals(o, s));

        /// <summary>生效的选项（缺声明 / 未知值 → 缺省）。</summary>
        public static string RuleOption(object rules, string name)
        {
            if (name == null || !RULE_SWITCHES.ContainsKey(name)) return "";
            var v = IsObj(rules) ? Get(rules, name) : null;
            return v is string s && OptionsOf(name).Any(o => Equals(o, s)) ? s : (string)OptionsOf(name)[0];
        }

        /// <summary>非缺省选项的中文短句（按开关顺序）。</summary>
        public static List<object> RulePhrases(object rules)
        {
            var outp = new List<object>();
            foreach (var name in RULE_NAMES)
            {
                var option = RuleOption(rules, (string)name);
                var phrase = Get(Get(Get(RULE_SWITCHES, (string)name), "phrase"), option);
                if (Truthy(phrase)) outp.Add(phrase);
            }
            return outp;
        }

        /// <summary>读清单的 rules；`present` 表示原对象上确实有 rules 键（undefined 与 null 区分）。</summary>
        public static Dictionary<string, object> ReadDeclaredRules(object raw, bool present, IssueList list, string cls)
        {
            if (!present) return null;
            Dictionary<string, object> Bad(string message)
            {
                list.Problem("PLUGIN_RULES", message, KitShared.M("at", new List<object> { "rules" }));
                return null;
            }
            if (!IsObj(raw)) return Bad("\"rules\" is not an object");
            if (!GAMEPLAY_RULE_CLASSES.Any(c => Equals(c, cls)))
                return Bad("\"rules\" belongs to a gameplay plugin, not a " + cls + " one");
            foreach (var name in ((Dictionary<string, object>)raw).Keys)
            {
                if (!RULE_SWITCHES.ContainsKey(name))
                    return Bad("unknown rule switch " + Identity.JsonString(name.Length > 40 ? name.Substring(0, 40) : name));
                if (!IsOption(name, Get(raw, name)))
                    return Bad("\"" + name + "\" must be one of " + string.Join(", ", OptionsOf(name)));
            }
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var nameRaw in RULE_NAMES)
            {
                var name = (string)nameRaw;
                if (((Dictionary<string, object>)raw).ContainsKey(name)) outp[name] = Get(raw, name);
            }
            return outp.Count > 0 ? outp : null;
        }

        /// <summary>Forge 的 behaviour 声明 → 我们的 rules（不抛、不整包拒绝）。</summary>
        public static Dictionary<string, object> ReadForgeBehaviour(object raw)
        {
            var skipped = new List<object>();
            if (raw == null) return KitShared.M("rules", null, "skipped", skipped);
            if (!(raw is List<object> list))
            {
                skipped.Add(KitShared.M("path", "pack.json:behaviour",
                    "zh", "behaviour 不是列表，没有导入。", "en", "behaviour is not a list, so it was not imported."));
                return KitShared.M("rules", null, "skipped", skipped);
            }
            var rules = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                var entry = list[i] as Dictionary<string, object>;
                var at = "pack.json:behaviour[" + i + "]";
                if (entry == null)
                {
                    skipped.Add(KitShared.M("path", at, "zh", "这条行为声明不是对象，跳过。",
                        "en", "This behaviour entry is not an object, so it was skipped."));
                    continue;
                }
                var nameRaw = Get(entry, "switch");
                if (!(nameRaw is string name) || !RULE_SWITCHES.ContainsKey(name))
                {
                    var shown = JsSlice(nameRaw);
                    skipped.Add(KitShared.M("path", at, "zh", "不认识的开关「" + shown + "」，跳过。",
                        "en", "Unknown switch \"" + shown + "\", skipped."));
                    continue;
                }
                var option = entry.ContainsKey("option") ? entry["option"] : OptionsOf(name)[0];
                if (!IsOption(name, option))
                {
                    var shown = JsSlice(option);
                    skipped.Add(KitShared.M("path", at, "zh", "开关「" + name + "」没有选项「" + shown + "」，跳过。",
                        "en", "Switch \"" + name + "\" has no option \"" + shown + "\", skipped."));
                    continue;
                }
                if (rules.ContainsKey(name))
                {
                    if (!Equals(rules[name], option))
                        skipped.Add(KitShared.M("path", at, "zh",
                            "开关「" + name + "」重复且选项不同，保留先写的「" + rules[name] + "」。",
                            "en", "Switch \"" + name + "\" is repeated with a different option; the first (\"" + rules[name] + "\") is kept."));
                    continue;
                }
                rules[name] = option;
            }
            return KitShared.M("rules", rules.Count > 0 ? rules : null, "skipped", skipped);
        }

        static string JsSlice(object v)
        {
            string s = v is string str ? str
                : v is double d ? GameLogicShared.JsNum(d)
                : v is bool b ? (b ? "true" : "false")
                : v == null ? "" : v.ToString();
            return s.Length > 40 ? s.Substring(0, 40) : s;
        }

        /// <summary>按加载顺序合成声明的规则（不同选项 = PLUGIN_RULE_CONFLICT）。</summary>
        public static Dictionary<string, object> ComposeRules(List<object> entries)
        {
            var problems = new List<object>();
            var rules = new Dictionary<string, object>(StringComparer.Ordinal);
            var owners = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var e in entries ?? new List<object>())
            {
                var declared = Get(e, "rules");
                if (!IsObj(declared)) continue;
                foreach (var nameRaw in RULE_NAMES)
                {
                    var name = (string)nameRaw;
                    if (!((Dictionary<string, object>)declared).ContainsKey(name) || !IsOption(name, Get(declared, name))) continue;
                    var option = Get(declared, name);
                    if (!rules.ContainsKey(name))
                    {
                        rules[name] = option;
                        owners[name] = Truthy(Get(e, "id")) ? Convert.ToString(Get(e, "id")) : "";
                        continue;
                    }
                    if (!Equals(rules[name], option))
                        problems.Add(KitShared.M("code", "PLUGIN_RULE_CONFLICT", "path", name,
                            "message", owners[name] + " and " + Convert.ToString(Get(e, "id")) + " set " + name + " to different options"));
                }
            }
            return KitShared.M("problems", problems, "rules", problems.Count > 0 || rules.Count == 0 ? null : rules);
        }

        /// <summary>变形同构体配对授予的盟约。</summary>
        public static List<object> GrantedBondsByMorph(object items, Func<string, object> getItem,
            string mode = "official", Func<string, bool> bondOk = null)
        {
            bondOk = bondOk ?? (_ => true);
            var list = items as List<object> ?? new List<object>();
            if (mode != "plus" && list.Count < 2) return new List<object>();
            var recs = new List<Dictionary<string, object>>();
            foreach (var it in list)
            {
                var id = it is string s ? s : Get(it, "id") as string;
                if (id == null) continue;
                var rec = getItem?.Invoke(id);
                if (IsObj(rec)) recs.Add((Dictionary<string, object>)rec);
            }
            if (!recs.Any(r => Truthy(Get(r, "canGiveBond")))) return new List<object>();
            var outp = new List<object>();
            foreach (var r in recs)
            {
                if (Truthy(Get(r, "canGiveBond"))) continue;
                var id = Get(r, "giveBondId");
                if (id is string s && s.Length > 0 && bondOk(s) && !outp.Contains(s))
                {
                    outp.Add(s);
                    if (mode == "plus") break;
                }
            }
            return outp;
        }

        static bool IsMorphRec(object rec, Func<object, bool> isMorph)
        {
            if (!Truthy(rec)) return false;
            if (IsObj(rec) && Truthy(Get(rec, "canGiveBond"))) return true;
            return isMorph != null && isMorph(rec);
        }

        /// <summary>官方装备槽算术（冻结单例）。</summary>
        public static readonly SlotPolicy OFFICIAL_SLOT_POLICY = new SlotPolicy
        {
            slotsUsed = items => items is List<object> l ? l.Count : 0,
            slotCap = equipPerChess => equipPerChess,
            occupies = _ => true,
            accepts = (_, __) => true,
            replacedIndex = (items, replaceUid) =>
            {
                if (!(items is List<object> list) || replaceUid == null) return 0;
                for (int i = 0; i < list.Count; i++)
                    if (Truthy(list[i]) && Equals(Get(list[i], "uid"), replaceUid)) return i;
                return 0;
            },
        };

        /// <summary>morphPairing 的槽位策略（非 plus 直接返回官方单例）。</summary>
        public static SlotPolicy MorphSlotPolicy(string mode, Func<object, bool> isMorph = null)
        {
            if (mode != "plus") return OFFICIAL_SLOT_POLICY;
            bool Morph(object it) => IsMorphRec(it, isMorph);
            return new SlotPolicy
            {
                slotsUsed = items =>
                {
                    var list = items as List<object> ?? new List<object>();
                    return list.Count(it => !Morph(it));
                },
                slotCap = equipPerChess => equipPerChess,
                occupies = rec => !Morph(rec),
                accepts = (items, rec) =>
                {
                    if (!Morph(rec)) return true;
                    var list = items as List<object> ?? new List<object>();
                    return !list.Any(Morph);
                },
                replacedIndex = (items, replaceUid) =>
                {
                    var list = items as List<object> ?? new List<object>();
                    int first = -1;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (Morph(list[i])) continue;
                        if (first < 0) first = i;
                        if (replaceUid != null && Truthy(list[i]) && Equals(Get(list[i], "uid"), replaceUid)) return i;
                    }
                    return first >= 0 ? first : 0;
                },
            };
        }

        /// <summary>战斗 / spec 字段：只有 plus 才写 morphPairing。</summary>
        public static Dictionary<string, object> MorphBattleOpt(object rules)
            => RuleOption(rules, "morphPairing") == "plus"
                ? KitShared.M("morphPairing", "plus")
                : new Dictionary<string, object>(StringComparer.Ordinal);
    }
}
