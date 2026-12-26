// Stronghold.Sim / BondAuthoring.cs
//
// 逐行移植自原工程 shared/bondAuthoring.js：盟约（羁绊）的创作层 —— spec → 记录、记录 → spec、记录能被引擎接受多少，
// 外加阈值 / 通用加成 / 战斗效果三行人话。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class BondAuthoring
    {
        public static readonly List<string> BOND_COUNT_MODES = new List<string> { "BOARD", "BOARD_AND_DECK", "BOARD_ALL_CHESS" };
        public static readonly List<string> BOND_THRESHOLD_TEMPLATES = new List<string>
        {
            "count_threshold_upward", "count_threshold_downward", "count_threshold_upward_golden",
        };
        public static readonly List<string> BOND_ACTIVE_TYPES = new List<string> { "BATTLE", "ALL", "MANI" };
        public static readonly List<string> BOND_TYPES = new List<string> { "SEASON", "REGULAR" };
        public static readonly List<string> GENERIC_BB_KEYS = new List<string>
        {
            "base_atk", "atk_per_stack", "base_def", "def_per_stack", "base_max_hp", "max_hp_per_stack",
        };
        public static readonly List<string> OFFICIAL_ONLY_BB_KEYS = new List<string>
        {
            "power_bond_char_cnt", "ex_bond_char_cnt", "base_prob", "prob_per_stack", "power_def_penetrate",
            "power_magic_resist_penetrate", "respawn_time", "sp", "atk", "def", "max_hp", "power_atk",
        };

        /// <summary>`undefined` 的哨兵（用于区分缺键与 null 的文案）。</summary>
        static readonly object Undefined = new object();

        static readonly Regex BOND_ID_RE = new Regex("^[A-Za-z][A-Za-z0-9_\\-.:]{0,63}$", RegexOptions.CultureInvariant);

        // ---- 小工具 ----

        static bool IsPlainObj(object v) => DataUtils.IsPlain(v);
        static bool IsFin(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
        static double Num(object v) => v is double d ? d : double.NaN;
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static object Prop(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v : Undefined;
        static double JsRound(double v) => Math.Floor(v + 0.5);

        static string JsStr(object v)
            => ReferenceEquals(v, Undefined) ? "undefined" : v == null ? "null" : DataUtils.JsString(v);

        static string JsTrim(string s)
        {
            int a = 0, b = s.Length;
            while (a < b && JsSpace(s[a])) a++;
            while (b > a && JsSpace(s[b - 1])) b--;
            return s.Substring(a, b - a);
        }

        static bool JsSpace(char ch)
            => ch == ' ' || ch == '\t' || ch == '\n' || ch == '\v' || ch == '\f' || ch == '\r'
               || ch == '\u00A0' || ch == '\u1680' || (ch >= '\u2000' && ch <= '\u200A')
               || ch == '\u2028' || ch == '\u2029' || ch == '\u202F' || ch == '\u205F' || ch == '\u3000' || ch == '\uFEFF';

        /// <summary>JS 的 `String(v || fallback)`。</summary>
        static string StrOr(object v, string fallback)
            => Json.Truthy(v) ? DataUtils.JsString(v) : fallback;

        static HashSet<string> ToSet(object v)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (v is HashSet<string> hs) foreach (var x in hs) set.Add(x);
            else if (v is List<object> l) foreach (var x in l) if (x is string s) set.Add(s);
            return set;
        }

        static List<object> CopyList(object v)
            => v is List<object> l ? new List<object>(l) : new List<object>();

        static Dictionary<string, object> CopyObj(object v)
            => v is Dictionary<string, object> d ? new Dictionary<string, object>(d) : new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- 判定 ----

        /// <summary>盟约 id 的写法：字母开头、最多 64 个字母数字或 _ - . :。</summary>
        public static bool LooksLikeBondId(object id)
            => id is string s && BOND_ID_RE.IsMatch(s);

        // ---- spec → 记录 ----

        public static Dictionary<string, object> DeriveBondRecord(object spec, Dictionary<string, object> ctx = null)
        {
            var errors = new List<object>();
            var warnings = new List<object>();
            void Req(bool cond, string field, string code, string message, string hint = null)
            {
                if (cond) return;
                var d = KitShared.M("field", field, "code", code, "message", message);
                if (!string.IsNullOrEmpty(hint)) d["hint"] = hint;
                errors.Add(d);
            }

            if (!(spec is Dictionary<string, object> sp))
            {
                return KitShared.M("ok", false, "errors", new List<object>
                {
                    KitShared.M("field", "", "code", "NOT_AN_OBJECT", "message", "spec must be a JSON object"),
                });
            }
            var cx = ctx ?? new Dictionary<string, object>(StringComparer.Ordinal);

            var id = Json.Get(sp, "id") is string ids ? JsTrim(ids) : "";
            Req(LooksLikeBondId(id), "id", "BAD_ID",
                "id must start with a letter and use only letters, digits, _ - . :", "e.g. \"myShip\"");
            var nameVal = Json.Get(sp, "name");
            Req(nameVal is string nm && JsTrim(nm).Length > 0, "name", "MISSING", "name is required");
            Req(BOND_COUNT_MODES.Contains(StrOr(Json.Get(sp, "countMode"), "BOARD")), "countMode", "BAD_ENUM",
                "countMode must be one of " + string.Join(", ", BOND_COUNT_MODES));
            Req(BOND_THRESHOLD_TEMPLATES.Contains(StrOr(Json.Get(sp, "thresholdTemplate"), "count_threshold_upward")),
                "thresholdTemplate", "BAD_ENUM", "thresholdTemplate must be one of " + string.Join(", ", BOND_THRESHOLD_TEMPLATES));
            if (sp.ContainsKey("activeType"))
                Req(BOND_ACTIVE_TYPES.Contains(StrOr(Json.Get(sp, "activeType"), "")), "activeType", "BAD_ENUM",
                    "activeType must be one of " + string.Join(", ", BOND_ACTIVE_TYPES));
            if (sp.ContainsKey("bondType"))
                Req(BOND_TYPES.Contains(StrOr(Json.Get(sp, "bondType"), "")), "bondType", "BAD_ENUM",
                    "bondType must be one of " + string.Join(", ", BOND_TYPES));

            var thresholds = new List<double>();
            if (Json.Get(sp, "thresholds") is List<object> thIn)
                foreach (var n in thIn)
                    if (n is double dd && !double.IsNaN(dd) && !double.IsInfinity(dd) && Math.Floor(dd) == dd && dd > 0)
                        thresholds.Add(dd);
            Req(thresholds.Count >= 1, "thresholds", "MISSING", "thresholds needs at least one positive integer", "e.g. [2, 4, 6]");
            for (int i = 1; i < thresholds.Count; i++)
                Req(thresholds[i] > thresholds[i - 1], "thresholds", "NOT_ASCENDING", "thresholds must be strictly ascending",
                    "got " + string.Join(", ", thresholds.Select(x => DataUtils.JsString(x))));
            Req(!sp.ContainsKey("weight") || (IsFin(Json.Get(sp, "weight")) && (double)Json.Get(sp, "weight") >= 0),
                "weight", "BAD_NUMBER", "weight must be a number >= 0");
            if (sp.ContainsKey("thresholds") && Json.Get(sp, "thresholds") is List<object> rawTh && thresholds.Count != rawTh.Count)
                warnings.Add("thresholds 里的非正整数已被丢掉：只接受 1 以上的整数");

            var bb = CopyObj(Json.Get(sp, "bb"));
            foreach (var kv in bb)
                if (!IsFin(kv.Value))
                    errors.Add(KitShared.M("field", "bb." + kv.Key, "code", "BAD_NUMBER",
                        "message", "bb[\"" + kv.Key + "\"] must be a number"));
            var generic = Json.Get(sp, "genericBuffs") is bool gb && gb;
            var knownGeneric = GENERIC_BB_KEYS.Where(k => IsFin(Json.Get(bb, k))).ToList();
            if (knownGeneric.Count == 0 && generic)
                warnings.Add("打开了通用加成，但 " + string.Join(" / ", GENERIC_BB_KEYS) + " 一个都没写 —— 战斗里不会有任何加成");
            foreach (var k in bb.Keys)
            {
                if (GENERIC_BB_KEYS.Contains(k)) continue;
                if (OFFICIAL_ONLY_BB_KEYS.Contains(k))
                    warnings.Add("bb[\"" + k + "\"] 只有官方盟约的处理器读它：覆盖官方盟约时它照样生效，**新盟约写了没用**");
                else
                    warnings.Add("bb[\"" + k + "\"] 不是本模块认识的键：覆盖官方盟约时可能仍被官方处理器读到，新盟约里它什么也不做");
            }
            var iconIds = ToSet(Prop(cx, "iconIds"));
            var iconId = Json.Get(sp, "iconId") is string ic ? JsTrim(ic) : "";
            if (iconIds.Count > 0 && !iconIds.Contains(id))
                warnings.Add("盟约 id \"" + id + "\" 在本机的盟约图标清单里没有条目（data/assets.json 的 bonds）：盟约条与详情面板会显示一个圆点。覆盖官方盟约时沿用官方图标。");
            var effectIds = ToSet(Prop(cx, "effectIds"));
            var effectId = Json.Get(sp, "effectId") is string ef ? JsTrim(ef) : "";
            if (effectId.Length > 0 && effectIds.Count > 0 && !effectIds.Contains(effectId))
                warnings.Add("效果 \"" + effectId + "\" 不在 data/effects.json 里：效果说明那段文字仍然会显示，但没有对应的效果记录");
            if (!(Json.Get(sp, "desc") is string desc0) || JsTrim(desc0).Length == 0)
                warnings.Add("desc 是空的：盟约条与详情面板会显示一个没有说明的盟约");

            if (errors.Count > 0) return KitShared.M("ok", false, "errors", errors);

            var memberIds = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (Prop(cx, "memberIds") is List<object> mi)
                foreach (var m in mi)
                    if (m is string ms && ms.Length > 0 && seen.Add(ms)) memberIds.Add(ms);
            memberIds.Sort((a, b) => string.CompareOrdinal((string)a, (string)b));

            var bbStr = CopyObj(Json.Get(sp, "bbStr"));
            var bond = KitShared.M(
                "bondId", id,
                "name", JsTrim((string)nameVal),
                "identifier", IsFin(Json.Get(sp, "identifier")) ? JsRound((double)Json.Get(sp, "identifier"))
                    : (IsFin(Json.Get(sp, "bondOrder")) ? JsRound((double)Json.Get(sp, "bondOrder")) : 50.0),
                "isCore", Json.Get(sp, "isCore") is bool core && core,
                "bondType", BOND_TYPES.Contains(StrOr(Json.Get(sp, "bondType"), "")) ? StrOr(Json.Get(sp, "bondType"), "") : "REGULAR",
                "bondOrder", IsFin(Json.Get(sp, "bondOrder")) ? JsRound((double)Json.Get(sp, "bondOrder"))
                    : (IsFin(Json.Get(sp, "identifier")) ? JsRound((double)Json.Get(sp, "identifier")) : 50.0),
                "weight", IsFin(Json.Get(sp, "weight")) ? Math.Max(0, JsRound((double)Json.Get(sp, "weight"))) : 10.0,
                "iconId", iconId.Length > 0 ? iconId : "icon_" + id,
                "activeCount", thresholds[0],
                "thresholds", thresholds.Select(x => (object)x).ToList(),
                "maxCount", Json.Get(sp, "maxCount") is double mc && Math.Floor(mc) == mc && mc > 0 ? mc : null,
                "thresholdTemplate", StrOr(Json.Get(sp, "thresholdTemplate"), "count_threshold_upward"),
                "countMode", StrOr(Json.Get(sp, "countMode"), "BOARD"),
                "countsHand", Json.Get(sp, "countsHand") is bool ch && ch,
                "countsGoldenOnly", Json.Get(sp, "countsGoldenOnly") is bool cg && cg,
                "activeType", BOND_ACTIVE_TYPES.Contains(StrOr(Json.Get(sp, "activeType"), "")) ? StrOr(Json.Get(sp, "activeType"), "") : "BATTLE",
                "isActiveInDeck", Json.Get(sp, "isActiveInDeck") is bool ad && ad,
                "noStack", Json.Get(sp, "noStack") is bool ns && ns,
                "maxInactiveBondCount", Json.Get(sp, "maxInactiveBondCount") is double mb && Math.Floor(mb) == mb ? mb : -1.0,
                "layerMilestones", CopyList(Json.Get(sp, "layerMilestones")),
                "desc", Json.Get(sp, "desc") is string ds ? ds : "",
                "descRaw", Json.Get(sp, "desc") is string dr ? dr : "",
                "effectId", effectId.Length > 0 ? effectId : null,
                "effectName", Json.Get(sp, "effectName") is string en && en.Length > 0 ? en : JsTrim((string)nameVal),
                "effectDesc", Json.Get(sp, "effectDesc") is string ed ? ed : (Json.Get(sp, "desc") is string dsc1 ? dsc1 : ""),
                "effectDescRaw", Json.Get(sp, "effectDesc") is string edr ? edr : (Json.Get(sp, "desc") is string dsc2 ? dsc2 : ""),
                "effectDescParams", CopyList(Json.Get(sp, "effectDescParams")),
                "bb", new Dictionary<string, object>(bb),
                "bbStr", bbStr,
                "buffs", bb.Count > 0
                    ? new List<object>
                    {
                        KitShared.M("key", "env_gbuff_new", "bb", new Dictionary<string, object>(bb),
                            "bbStr", new Dictionary<string, object>(bbStr)),
                    }
                    : new List<object>(),
                "baseParams", CopyList(Json.Get(sp, "baseParams")),
                "perStackParams", CopyList(Json.Get(sp, "perStackParams")),
                "members", memberIds,
                "visibleMembers", new List<object>(memberIds));
            if (generic) bond["genericBuffs"] = true;
            return KitShared.M("ok", true, "bond", bond, "warnings", warnings);
        }

        // ---- 记录 → spec ----

        public static Dictionary<string, object> SpecFromBondRecord(object rec)
        {
            if (!(rec is Dictionary<string, object> r)) return null;
            var bb = CopyObj(Json.Get(r, "bb"));
            var spec = KitShared.M(
                "id", "",
                "name", Json.Get(r, "name") is string nm ? nm : "",
                "isCore", Json.Get(r, "isCore") is bool core && core,
                "bondType", Json.Get(r, "bondType") is string bt ? bt : "REGULAR",
                "bondOrder", IsFin(Json.Get(r, "bondOrder")) ? Json.Get(r, "bondOrder")
                    : (IsFin(Json.Get(r, "identifier")) ? Json.Get(r, "identifier") : 50.0),
                "identifier", IsFin(Json.Get(r, "identifier")) ? Json.Get(r, "identifier")
                    : (IsFin(Json.Get(r, "bondOrder")) ? Json.Get(r, "bondOrder") : 50.0),
                "weight", IsFin(Json.Get(r, "weight")) ? Json.Get(r, "weight") : 10.0,
                "iconId", Json.Get(r, "iconId") is string ic ? ic : "",
                "thresholds", Json.Get(r, "thresholds") is List<object> th && th.Count > 0
                    ? new List<object>(th)
                    : new List<object> { Json.Truthy(Json.Get(r, "activeCount")) ? Json.Get(r, "activeCount") : 2.0 },
                "maxCount", Json.Get(r, "maxCount") is double mc && Math.Floor(mc) == mc ? mc : null,
                "thresholdTemplate", Json.Get(r, "thresholdTemplate") is string tt ? tt : "count_threshold_upward",
                "countMode", Json.Get(r, "countMode") is string cm ? cm : "BOARD",
                "countsHand", Json.Get(r, "countsHand") is bool ch && ch,
                "countsGoldenOnly", Json.Get(r, "countsGoldenOnly") is bool cg && cg,
                "activeType", Json.Get(r, "activeType") is string at ? at : "BATTLE",
                "isActiveInDeck", Json.Get(r, "isActiveInDeck") is bool ad && ad,
                "noStack", Json.Get(r, "noStack") is bool ns && ns,
                "maxInactiveBondCount", Json.Get(r, "maxInactiveBondCount") is double mb && Math.Floor(mb) == mb ? mb : -1.0,
                "layerMilestones", CopyList(Json.Get(r, "layerMilestones")),
                "desc", Json.Get(r, "desc") is string ds ? ds : "",
                "effectId", Json.Get(r, "effectId") is string ef ? ef : "",
                "effectName", Json.Get(r, "effectName") is string en ? en : "",
                "effectDesc", Json.Get(r, "effectDesc") is string ed ? ed : "",
                "effectDescParams", CopyList(Json.Get(r, "effectDescParams")),
                "bb", bb,
                "bbStr", CopyObj(Json.Get(r, "bbStr")),
                "baseParams", CopyList(Json.Get(r, "baseParams")),
                "perStackParams", CopyList(Json.Get(r, "perStackParams")),
                "genericBuffs", Json.Get(r, "genericBuffs") is bool gb && gb);
            return spec;
        }

        // ---- 校验 ----

        public static List<object> ValidateBondRecord(object rec, Dictionary<string, object> opts = null)
        {
            var outp = new List<object>();
            void Err(string field, string code, string message, string hint = null)
            {
                var d = KitShared.M("field", field, "code", code, "message", message, "severity", "error");
                if (!string.IsNullOrEmpty(hint)) d["hint"] = hint;
                outp.Add(d);
            }
            void Warn(string field, string code, string message, string hint = null)
            {
                var d = KitShared.M("field", field, "code", code, "message", message, "severity", "warning");
                if (!string.IsNullOrEmpty(hint)) d["hint"] = hint;
                outp.Add(d);
            }

            if (!(rec is Dictionary<string, object> r))
            {
                Err("", "NOT_AN_OBJECT", "record must be a JSON object");
                return outp;
            }
            var op = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            object idObj = op.TryGetValue("id", out var idv) && idv != null ? idv : Prop(r, "bondId");
            if (ReferenceEquals(idObj, Undefined)) idObj = Undefined;
            if (!LooksLikeBondId(idObj))
                Err("bondId", "BAD_ID", "\"" + JsStr(idObj) + "\" is not a usable bond id");
            if (r.ContainsKey("bondId") && !Equals(Json.Get(r, "bondId"), idObj))
                Err("bondId", "ID_MISMATCH", "bondId \"" + JsStr(Json.Get(r, "bondId")) + "\" does not equal its key \"" + JsStr(idObj) + "\"");

            var official = ToSet(Prop(op, "officialIds"));
            var engine = ToSet(Prop(op, "engineIds"));
            if (idObj is string id && official.Contains(id))
                Err("bondId", "OFFICIAL_ID_COLLISION", "\"" + id + "\" already exists in the official data",
                    "replace it only on purpose: add \"bonds:" + id + "\" to the pack's overrides");

            if (!(Json.Get(r, "name") is string nm) || JsTrim(nm).Length == 0)
                Err("name", "MISSING", "name is required");
            if (!(Json.Get(r, "countMode") is string cm) || !BOND_COUNT_MODES.Contains(cm))
                Err("countMode", "BAD_ENUM", "countMode must be one of " + string.Join(", ", BOND_COUNT_MODES));
            if (!(Json.Get(r, "thresholdTemplate") is string tt) || !BOND_THRESHOLD_TEMPLATES.Contains(tt))
                Err("thresholdTemplate", "BAD_ENUM", "thresholdTemplate must be one of " + string.Join(", ", BOND_THRESHOLD_TEMPLATES));
            if (!(Json.Get(r, "activeType") is string at) || !BOND_ACTIVE_TYPES.Contains(at))
                Err("activeType", "BAD_ENUM", "activeType must be one of " + string.Join(", ", BOND_ACTIVE_TYPES));

            var th = Json.Get(r, "thresholds") is List<object> thl ? thl : null;
            if (th == null || th.Count == 0)
            {
                Err("thresholds", "MISSING", "thresholds needs at least one positive integer");
            }
            else
            {
                foreach (var n in th)
                    if (!(n is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d >= 1))
                        Err("thresholds", "BAD_NUMBER", "every threshold must be an integer >= 1");
                for (int i = 1; i < th.Count; i++)
                    if (!(th[i] is double a && th[i - 1] is double b && a > b))
                        Err("thresholds", "NOT_ASCENDING", "thresholds must be strictly ascending");
                var activeCount = Prop(r, "activeCount");
                if (!Equals(ReferenceEquals(activeCount, Undefined) ? null : activeCount, th[0]))
                    Err("activeCount", "MISMATCH",
                        "activeCount " + JsStr(activeCount) + " must equal the first threshold " + JsStr(th[0]),
                        "the editor derives it");
            }
            if (!IsFin(Json.Get(r, "weight")) || (double)Json.Get(r, "weight") < 0)
                Err("weight", "BAD_NUMBER", "weight must be a number >= 0");
            if (Json.Get(r, "weight") is double w0 && w0 == 0)
                Warn("weight", "NEVER_BANNED", "weight 0 means this bond is never drawn into the 本局禁用 set");
            if (!(Json.Get(r, "members") is List<object>))
                Warn("members", "MISSING", "members is missing: the bond popup lists no members");
            if (!r.ContainsKey("effectId") || Json.Get(r, "effectId") == null)
                Warn("effectId", "NO_EFFECT", "no effectId: 效果说明 still shows, but no effect record is attached");
            if (!(Json.Get(r, "bb") is Dictionary<string, object> bb) || bb.Count == 0)
                Warn("bb", "NO_BB", "no blackboard numbers: neither the official handler nor the generic one has anything to read");
            if (Json.Get(r, "genericBuffs") is bool gb && gb
                && !(Json.Get(r, "bb") is Dictionary<string, object> bbg && bbg.Keys.Any(k => GENERIC_BB_KEYS.Contains(k))))
                Warn("genericBuffs", "NO_GENERIC_KEYS",
                    "genericBuffs is on but no " + string.Join(" / ", GENERIC_BB_KEYS) + " is set: nothing happens in battle");
            if (!(Json.Get(r, "genericBuffs") is bool gb2 && gb2)
                && !(idObj is string id2 && official.Contains(id2)) && !(idObj is string id3 && engine.Contains(id3)))
                Warn("genericBuffs", "NO_IMPLEMENTATION",
                    "this is a NEW bond and genericBuffs is off: it has no battle effect at all (only counting / bans / UI)");
            return outp;
        }

        public static List<object> BondErrors(object issues)
        {
            if (!(issues is List<object> list)) return new List<object>();
            return list.Where(i => i is Dictionary<string, object> d && Json.Get(d, "severity") is string s && s == "error").ToList();
        }

        /// <summary>一行一条的中文摘要（CLI / 日志用）。</summary>
        public static string FormatBondIssues(object issues)
        {
            if (!(issues is List<object> list)) return "";
            var lines = new List<string>();
            foreach (var it in list)
            {
                var d = it as Dictionary<string, object>;
                string sev = d != null && Json.Get(d, "severity") is string s && s == "error" ? "✘" : "⚠";
                string field = d != null && d.TryGetValue("field", out var fv) && Json.Truthy(fv) ? DataUtils.JsString(fv) : "(record)";
                string code = d != null && d.TryGetValue("code", out var cv) ? JsStr(cv) : "undefined";
                string message = d != null && d.TryGetValue("message", out var mv) ? JsStr(mv) : "undefined";
                string hint = d != null && d.TryGetValue("hint", out var hv) && Json.Truthy(hv) ? JsStr(hv) : "";
                lines.Add(sev + " " + field + " [" + code + "] " + message + (hint.Length > 0 ? " — " + hint : ""));
            }
            return string.Join("\n", lines);
        }

        /// <summary>阈值阶梯的人话：`2 / 4 / 6 名`；没有阈值时返回空串。</summary>
        public static string ThresholdLine(object thresholds)
        {
            var list = new List<double>();
            if (thresholds is List<object> l)
                foreach (var n in l)
                    if (n is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d > 0) list.Add(d);
            return list.Count > 0 ? string.Join(" / ", list.Select(x => DataUtils.JsString(x) + " 名")) : "";
        }

        /// <summary>通用加成的人话（预览用）：`攻击力 +10% +1%/层`；什么都没写返回空串。</summary>
        public static string GenericBonusLine(object bb)
        {
            var src = bb as Dictionary<string, object>;
            var parts = new List<string>();
            void One(string label, string baseKey, string perKey)
            {
                double b = IsFin(Json.Get(src, baseKey)) ? (double)Json.Get(src, baseKey) : 0;
                double per = IsFin(Json.Get(src, perKey)) ? (double)Json.Get(src, perKey) : 0;
                if (b == 0 && per == 0) return;
                string Pct(double v) => (v > 0 ? "+" : "") + DataUtils.JsString(JsRound(v * 1000) / 10) + "%";
                parts.Add(label + " " + Pct(b) + (per != 0 ? " " + Pct(per) + "/层" : ""));
            }
            One("攻击力", "base_atk", "atk_per_stack");
            One("防御力", "base_def", "def_per_stack");
            One("生命上限", "base_max_hp", "max_hp_per_stack");
            return string.Join(" · ", parts);
        }

        /// <summary>这个盟约在战斗里到底会不会加东西。</summary>
        public static Dictionary<string, object> BattleEffectVerdict(object rec, Dictionary<string, object> opts = null)
        {
            if (!IsPlainObj(rec))
                return KitShared.M("kind", "none", "text", "没有记录");
            bool isOfficialId = opts != null && opts.TryGetValue("isOfficialId", out var ov) && ov is bool b && b;
            if (isOfficialId)
                return KitShared.M("kind", "official", "text",
                    "官方盟约：效果由引擎里逐条实现，数值从这条记录读 —— 改 bb 立刻生效");
            if (Get(rec, "genericBuffs") is bool gb && gb
                && (Get(rec, "bb") is Dictionary<string, object> bb && bb.Keys.Any(k => GENERIC_BB_KEYS.Contains(k))))
                return KitShared.M("kind", "generic", "text",
                    "新盟约：走通用加成（按 bb 的 base_*/*_per_stack 给成员加百分比）");
            return KitShared.M("kind", "none", "text",
                "新盟约且没有通用加成：只有计数、阈值、禁用抽签与界面，战斗里不加任何东西");
        }
    }
}
