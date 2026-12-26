// Stronghold.Sim / ItemAuthoring.cs
//
// 逐行移植自原工程 shared/itemAuthoring.js：工坊 **EQUIP 道具** 的作者层 —— 词表、id 对（_a/_b）、黑板扁平化、
// mergeable / shopExcluded 两个推导量、派生 base + golden、校验与一行读数。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ItemAuthoring
    {
        public static readonly List<string> ITEM_TYPES = new List<string> { "EQUIP", "MAGIC" };
        public static readonly List<string> ITEM_CATEGORIES = new List<string>
        {
            "STAT", "ON_HIT", "RECRUIT", "SURVIVAL", "BOND_SIGNATURE", "ECONOMY", "SET", "MAGIC", "BOND", "SP", "BOND_GRANT",
        };
        public static readonly List<string> COUNT_TYPES = new List<string> { "NONE", "COUNTING" };
        public static readonly List<object> ITEM_DURATIONS = new List<object> { -1.0, 0.0 };
        public static readonly List<object> UPGRADE_NUMS = new List<object> { 0.0, 2.0, 100.0 };

        static readonly Regex SLUG_BAD = new Regex("[^a-z0-9_]+", RegexOptions.CultureInvariant);
        static readonly Regex AB_SUFFIX = new Regex("_[ab]$", RegexOptions.CultureInvariant);
        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.CultureInvariant);

        static readonly object Undefined = new object();

        // ---- 小工具 ----

        static bool IsPlain(object v) => DataUtils.IsPlain(v);
        static bool IsFin(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;
        static double Fin(object v, double dflt) => IsFin(v) ? (double)v : dflt;
        static double Int(object v, double dflt) => IsInt(v) ? (double)v : dflt;
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static object Prop(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v : Undefined;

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

        // ---- id / 扁平化 ----

        /// <summary>`chess_item_ws_<slug>_a` / `_b` from a slug or an id。</summary>
        public static Dictionary<string, object> ItemIds(object idOrSlug)
        {
            string raw = Json.Truthy(idOrSlug) ? DataUtils.JsString(idOrSlug) : "";
            raw = JsTrim(raw).ToLowerInvariant();
            raw = SLUG_BAD.Replace(raw, "_").Trim('_');
            var slug = raw;
            const string PrefixWs = "chess_item_ws_";
            const string Prefix = "chess_item_";
            if (slug.StartsWith(PrefixWs, StringComparison.Ordinal)) slug = slug.Substring(PrefixWs.Length);
            else if (slug.StartsWith(Prefix, StringComparison.Ordinal)) slug = slug.Substring(Prefix.Length);
            slug = AB_SUFFIX.Replace(slug, "");
            return slug.Length > 0
                ? KitShared.M("slug", slug, "base", PrefixWs + slug + "_a", "golden", PrefixWs + slug + "_b")
                : null;
        }

        /// <summary>buff 黑板的扁平化：`{...bb, ...bbStr}`，跨 buff 先到先得。</summary>
        public static Dictionary<string, object> EffectParams(object buffs)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!(buffs is List<object> list)) return outp;
            foreach (var b in list)
            {
                if (!(b is Dictionary<string, object> bd)) continue;
                var merged = new Dictionary<string, object>(StringComparer.Ordinal);
                if (Json.Get(bd, "bb") is Dictionary<string, object> bb)
                    foreach (var kv in bb) merged[kv.Key] = kv.Value;
                if (Json.Get(bd, "bbStr") is Dictionary<string, object> bs)
                    foreach (var kv in bs) merged[kv.Key] = kv.Value;
                foreach (var kv in merged)
                    if (!outp.ContainsKey(kv.Key)) outp[kv.Key] = kv.Value;
            }
            return outp;
        }

        /// <summary>mergeable：不是金色、点名了金色孪生、0 &lt; upgradeNum &lt; 100。</summary>
        public static bool IsMergeable(object isGolden, object upgradeNum, object goldenId)
            => !Json.Truthy(isGolden) && Json.Truthy(goldenId)
               && Json.Num(upgradeNum) > 0 && Json.Num(upgradeNum) < 100;

        static double Num(object v) => v is double d ? d : double.NaN;

        static bool RandGridOk(object g)
            => g is List<object> list && list.Count > 0 && list.All(p =>
                p is List<object> pair && pair.Count == 2 && pair.All(IsInt));

        // ---- 派生 ----

        public static Dictionary<string, object> DeriveItem(object spec)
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
            var ids = ItemIds(Json.Get(sp, "id"));
            Req(ids != null, "id", "BAD_ID", "id must contain at least one letter or digit", "e.g. \"frost_charm\"");
            var nameVal = Json.Get(sp, "name");
            Req(nameVal is string nm && JsTrim(nm).Length > 0, "name", "MISSING", "name is required");
            if (sp.ContainsKey("itemType"))
                Req(Json.Get(sp, "itemType") is string it && ITEM_TYPES.Contains(it), "itemType", "BAD_ENUM",
                    "itemType must be one of " + string.Join(", ", ITEM_TYPES));
            if (Json.Get(sp, "category") != null)
                Req(Json.Get(sp, "category") is string ct && ITEM_CATEGORIES.Contains(ct), "category", "BAD_ENUM",
                    "category must be one of " + string.Join(", ", ITEM_CATEGORIES) + " or null");
            if (sp.ContainsKey("duration"))
                Req(DurationOk(Json.Get(sp, "duration")), "duration", "BAD_ENUM",
                    "duration must be one of " + string.Join(", ", ITEM_DURATIONS.Select(x => DataUtils.JsString(x))));
            if (sp.ContainsKey("upgradeNum"))
                Req(IsInt(Json.Get(sp, "upgradeNum")) && (double)Json.Get(sp, "upgradeNum") >= 0, "upgradeNum", "BAD_NUMBER",
                    "upgradeNum must be an integer >= 0");
            Req(IsInt(Json.Get(sp, "tier")) && (double)Json.Get(sp, "tier") >= 1 && (double)Json.Get(sp, "tier") <= 6,
                "tier", "BAD_TIER", "tier must be an integer 1..6");
            Req(IsInt(Json.Get(sp, "price")) && (double)Json.Get(sp, "price") >= 0, "price", "BAD_NUMBER",
                "price must be an integer >= 0");
            if (sp.ContainsKey("rangeGrid"))
                Req(RandGridOk(Json.Get(sp, "rangeGrid")), "rangeGrid", "BAD_RANGE",
                    "rangeGrid must be a non-empty array of [row, col] integer pairs");
            if (sp.ContainsKey("buffs"))
            {
                Req(Json.Get(sp, "buffs") is List<object>, "buffs", "BAD_BUFFS", "buffs must be an array of { key, bb, countType? }");
                var buffList = Json.Get(sp, "buffs") as List<object> ?? new List<object>();
                for (int i = 0; i < buffList.Count; i++)
                {
                    if (!(buffList[i] is Dictionary<string, object> b))
                    {
                        errors.Add(KitShared.M("field", "buffs[" + i + "]", "code", "BAD_BUFF", "message", "a buff must be an object"));
                        continue;
                    }
                    if (!(Json.Get(b, "key") is string key) || key.Length == 0)
                        errors.Add(KitShared.M("field", "buffs[" + i + "].key", "code", "MISSING", "message", "a buff key is required"));
                    if (b.ContainsKey("countType") && !(Json.Get(b, "countType") is string ctv && COUNT_TYPES.Contains(ctv)))
                        errors.Add(KitShared.M("field", "buffs[" + i + "].countType", "code", "BAD_ENUM",
                            "message", "countType must be one of " + string.Join(", ", COUNT_TYPES)));
                    if (b.ContainsKey("bb") && !IsPlain(Json.Get(b, "bb")))
                        errors.Add(KitShared.M("field", "buffs[" + i + "].bb", "code", "BAD_BB",
                            "message", "bb must be an object of numbers"));
                }
            }
            if (errors.Count > 0) return KitShared.M("ok", false, "errors", errors);

            double upgradeNum = Int(Json.Get(sp, "upgradeNum"), 2);
            bool wantGolden = !(Json.Get(sp, "golden") is bool g0 && !g0) && upgradeNum > 0 && upgradeNum < 100;
            if (!(Json.Get(sp, "golden") is bool g1 && !g1) && !wantGolden)
                warnings.Add("upgradeNum " + DataUtils.JsString(upgradeNum)
                    + " means the item is not mergeable, so no golden twin is emitted (set golden: false to silence this).");

            var buffs = new List<object>();
            if (Json.Get(sp, "buffs") is List<object> buffIn)
                foreach (var b in buffIn)
                {
                    var bd = (Dictionary<string, object>)b;
                    buffs.Add(KitShared.M(
                        "key", Json.Get(bd, "key"),
                        "countType", Json.Get(bd, "countType") is string ct && COUNT_TYPES.Contains(ct) ? ct : "NONE",
                        "bb", Json.Get(bd, "bb") is Dictionary<string, object> bb ? new Dictionary<string, object>(bb) : new Dictionary<string, object>(StringComparer.Ordinal),
                        "bbStr", Json.Get(bd, "bbStr") is Dictionary<string, object> bs ? new Dictionary<string, object>(bs) : new Dictionary<string, object>(StringComparer.Ordinal)));
                }
            if (buffs.Count == 0) warnings.Add("no buffs: the item has no mechanical effect, only its card text.");

            var name = (string)nameVal;
            var common = KitShared.M(
                "name", name,
                "itemType", Json.Get(sp, "itemType") ?? "EQUIP",
                "tier", Json.Get(sp, "tier"),
                "shopSortId", Int(Json.Get(sp, "shopSortId"), 0),
                "price", Json.Get(sp, "price"),
                "hideInShop", Json.Get(sp, "hideInShop") is bool his && his,
                "shopExcludedBy", Json.Get(sp, "shopExcludedBy") ?? null,
                "shopExcluded", Json.Get(sp, "shopExcludedBy") != null,
                "duration", DurationOk(Json.Get(sp, "duration")) ? Json.Get(sp, "duration") : -1.0,
                "giveBondId", Json.Get(sp, "giveBondId") ?? null,
                "givePowerId", Json.Get(sp, "givePowerId") ?? null,
                "canGiveBond", Json.Get(sp, "canGiveBond") is bool cgb && cgb,
                "requiresBondId", Json.Get(sp, "requiresBondId") ?? null,
                "effectId", Json.Get(sp, "effectId") is string eid && eid.Length > 0 ? eid : "eff_ws_" + ids["slug"],
                "effectName", Json.Get(sp, "effectName") is string en && en.Length > 0 ? en : name,
                "desc", Json.Get(sp, "desc") ?? "",
                "descRaw", Json.Get(sp, "descRaw") ?? Json.Get(sp, "desc") ?? "",
                "buffs", buffs,
                "params", EffectParams(buffs),
                "category", Json.Get(sp, "category") ?? null,
                "kind", Json.Get(sp, "kind") ?? null,
                "family", Json.Get(sp, "family") ?? null,
                "implFormula", Json.Get(sp, "implFormula") ?? null,
                "note", Json.Get(sp, "note") ?? null,
                "rangeGrid", Json.Get(sp, "rangeGrid") ?? new List<object> { KitShared.L(0.0, 0.0) },
                "flavor", Json.Get(sp, "flavor") ?? null,
                "trapId", Json.Get(sp, "trapId") ?? null,
                "iconId", Json.Get(sp, "trapId") ?? null,
                "identifier", IsInt(Json.Get(sp, "identifier")) ? Json.Get(sp, "identifier") : null,
                "workshop", KitShared.M("schema", 1.0, "id", ids["slug"]));

            var baseRec = new Dictionary<string, object>(common, StringComparer.Ordinal)
            {
                ["id"] = ids["base"],
                ["baseId"] = ids["base"],
                ["goldenId"] = wantGolden ? ids["golden"] : null,
                ["isGolden"] = false,
                ["upgradeNum"] = upgradeNum,
                ["mergeable"] = IsMergeable(false, upgradeNum, wantGolden ? ids["golden"] : null),
                ["upgradeChessId"] = wantGolden ? ids["golden"] : null,
            };
            Dictionary<string, object> golden = null;
            if (wantGolden)
            {
                golden = new Dictionary<string, object>(common, StringComparer.Ordinal)
                {
                    ["id"] = ids["golden"],
                    ["baseId"] = ids["base"],
                    ["goldenId"] = ids["golden"],
                    ["isGolden"] = true,
                    ["upgradeNum"] = upgradeNum,
                    ["mergeable"] = IsMergeable(true, upgradeNum, ids["golden"]),
                    ["upgradeChessId"] = null,
                };
            }
            if (!Json.Truthy(common["trapId"]))
                warnings.Add("no trapId: the item renders with the fallback icon. Reusing an existing trap/equip id is the only way to get real art without shipping assets.");
            return KitShared.M("ok", true, "base", baseRec, "golden", golden, "warnings", warnings);
        }

        static bool DurationOk(object v) => v is double d && (d == -1 || d == 0);

        // ---- 校验 ----

        public static List<object> ValidateItem(object rec, Dictionary<string, object> opts = null)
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
            object idObj = op.TryGetValue("id", out var idv) && idv != null ? idv : Prop(r, "id");
            if (!(idObj is string id) || !ID_RE.IsMatch(id))
                Err("id", "BAD_ID", "\"" + JsStr(idObj) + "\" is not a usable item id");
            if (r.ContainsKey("id") && !Equals(Json.Get(r, "id"), idObj))
                Err("id", "ID_MISMATCH", "id \"" + JsStr(Json.Get(r, "id")) + "\" does not equal its map key \"" + JsStr(idObj) + "\"");

            var official = new HashSet<string>(StringComparer.Ordinal);
            if (op.TryGetValue("officialIds", out var oid))
            {
                if (oid is HashSet<string> hs) foreach (var x in hs) official.Add(x);
                else if (oid is List<object> ol) foreach (var x in ol) if (x is string xs) official.Add(xs);
            }
            if (idObj is string istr && official.Contains(istr))
                Err("id", "OFFICIAL_ID_COLLISION", "\"" + istr + "\" already exists in the official data",
                    "replace it only on purpose: add \"items:" + istr + "\" to the pack's overrides");

            if (!(Json.Get(r, "name") is string nm) || JsTrim(nm).Length == 0)
                Err("name", "MISSING", "name is required");
            if (!(Json.Get(r, "itemType") is string it) || !ITEM_TYPES.Contains(it))
                Err("itemType", "BAD_ENUM", "itemType must be one of " + string.Join(", ", ITEM_TYPES));
            if (Json.Get(r, "category") != null && !(Json.Get(r, "category") is string cat && ITEM_CATEGORIES.Contains(cat)))
                Err("category", "BAD_ENUM", "category must be one of " + string.Join(", ", ITEM_CATEGORIES) + " or null");
            if (!(IsInt(Json.Get(r, "tier")) && (double)Json.Get(r, "tier") >= 1 && (double)Json.Get(r, "tier") <= 6))
                Err("tier", "BAD_TIER", "tier must be an integer 1..6");
            if (!(IsInt(Json.Get(r, "price")) && (double)Json.Get(r, "price") >= 0))
                Err("price", "BAD_NUMBER", "price must be an integer >= 0");
            if (!DurationOk(Json.Get(r, "duration")))
                Err("duration", "BAD_ENUM", "duration must be one of " + string.Join(", ", ITEM_DURATIONS.Select(x => DataUtils.JsString(x))));
            if (!RandGridOk(Json.Get(r, "rangeGrid")))
                Err("rangeGrid", "BAD_RANGE", "rangeGrid must be a non-empty array of [row, col] integer pairs");
            if (!(Json.Get(r, "buffs") is List<object>)) Err("buffs", "BAD_BUFFS", "buffs must be an array");
            if (!IsPlain(Json.Get(r, "params")))
                Err("params", "MISSING_DERIVED", "params is missing: it is derived from the buffs, not authored");

            if (Json.Get(r, "buffs") is List<object> rb && IsPlain(Json.Get(r, "params")))
            {
                var want = EffectParams(rb);
                if (RecordDiff.Stringify(want) != RecordDiff.Stringify(Json.Get(r, "params")))
                    Err("params", "STALE_DERIVED",
                        "params is " + RecordDiff.Stringify(Json.Get(r, "params")) + " but the buffs give " + RecordDiff.Stringify(want),
                        "re-derive it (the engine reads params, not the buffs)");
            }
            bool wantMerge = IsMergeable(Json.Get(r, "isGolden") is bool ig && ig, Int(Json.Get(r, "upgradeNum"), 0),
                r.ContainsKey("goldenId") ? Json.Get(r, "goldenId") : null);
            object mergeVal = r.ContainsKey("mergeable") ? Json.Get(r, "mergeable") : null;
            if (!Equals(mergeVal, wantMerge))
                Err("mergeable", "STALE_DERIVED",
                    "mergeable is " + JsStr(mergeVal) + " but isGolden=" + (Json.Get(r, "isGolden") is bool ig2 && ig2 ? "true" : "false")
                    + ", goldenId=" + (r.ContainsKey("goldenId") ? JsonStringify(Json.Get(r, "goldenId")) : "undefined")
                    + " and upgradeNum=" + JsStr(Prop(r, "upgradeNum")) + " give " + (wantMerge ? "true" : "false"),
                    "re-derive it");
            object shopBy = r.ContainsKey("shopExcludedBy") ? Json.Get(r, "shopExcludedBy") : null;
            if (!Equals(Json.Get(r, "shopExcluded"), shopBy != null))
                Err("shopExcluded", "STALE_DERIVED",
                    "shopExcluded is " + JsStr(Json.Get(r, "shopExcluded")) + " but shopExcludedBy is " + (r.ContainsKey("shopExcludedBy") ? JsonStringify(shopBy) : "undefined"),
                    "shopExcluded is exactly \"shopExcludedBy is set\"");
            if (Json.Get(r, "isGolden") is bool gold && gold && !Equals(Json.Get(r, "goldenId"), Json.Get(r, "id")))
                Err("goldenId", "PAIR_MISMATCH",
                    "a golden record's goldenId must be its own id (" + JsStr(Json.Get(r, "id")) + "), got "
                    + (r.ContainsKey("goldenId") ? JsonStringify(Json.Get(r, "goldenId")) : "undefined"));
            if (Json.Get(r, "isGolden") is bool gold2 && !gold2 && Json.Truthy(Json.Get(r, "goldenId"))
                && !Equals(Json.Get(r, "upgradeChessId"), Json.Get(r, "goldenId")))
                Err("upgradeChessId", "PAIR_MISMATCH",
                    "upgradeChessId " + (r.ContainsKey("upgradeChessId") ? JsonStringify(Json.Get(r, "upgradeChessId")) : "undefined")
                    + " must equal goldenId " + JsStr(Json.Get(r, "goldenId")),
                    "the merge target is the golden twin");
            if (!(Json.Get(r, "isGolden") is bool gold3 && gold3) && Json.Get(r, "mergeable") is bool mv && mv
                && !Json.Truthy(Json.Get(r, "goldenId")))
                Err("goldenId", "PAIR_MISSING", "a mergeable item must name its golden twin",
                    "set upgradeNum 0 (or golden false) for a standalone item");
            if (!Json.Truthy(Json.Get(r, "trapId")))
                Warn("trapId", "NO_ICON", "no trapId: the item renders with the fallback icon");
            return outp;
        }

        static string JsonStringify(object v) => v == null ? "null" : RecordDiff.Stringify(v);

        public static List<object> ItemErrors(object issues)
        {
            if (!(issues is List<object> list)) return new List<object>();
            return list.Where(i => i is Dictionary<string, object> d && Json.Get(d, "severity") is string s && s == "error").ToList();
        }

        /// <summary>编辑器 / CLI 用的一行读数。</summary>
        public static string ItemSummaryLine(object rec)
        {
            var parts = new List<string>();
            if (Get(rec, "params") is Dictionary<string, object> ps)
                foreach (var kv in ps.Take(4)) parts.Add(kv.Key + "=" + JsValue(kv.Value));
            var bb = string.Join(" ", parts);
            return JsStr(Get(rec, "name") ?? "?") + " · " + JsStr(Get(rec, "tier") ?? "?") + " 阶 · "
                + JsStr(Get(rec, "price") ?? "?") + " 金 · "
                + (Json.Truthy(Get(rec, "mergeable")) ? "可合成" : "独立") + (bb.Length > 0 ? " · " + bb : "");
        }

        static string JsValue(object v)
            => v == null ? "null" : v is double d ? GameLogicShared.JsNum(d) : DataUtils.JsString(v);
    }
}
