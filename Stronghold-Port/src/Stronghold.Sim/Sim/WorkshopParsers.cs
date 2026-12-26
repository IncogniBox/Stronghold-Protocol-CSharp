// Stronghold.Sim / WorkshopParsers.cs
//
// 逐行移植自原工程 shared/workshop.js 的形状解析器：routes / i18n / notices / dependencies+conflicts / matchKinds /
// forms / fx / art（spine 与条目）/ operators 的字符串列表。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class WorkshopParsers
    {
        static readonly List<string> NOTICES_FIELDS = new List<string> { "announcement", "credits" };
        static readonly List<string> FX_FIELDS = new List<string> { "silentPhases", "manifest" };
        const string FX_MANIFEST_EXT = ".json";
        static readonly Regex DIGITS_RE = new Regex("^\\d+$", RegexOptions.CultureInvariant);

        public static readonly List<string> ROUTE_FIELDS = new List<string> { "path", "file", "cache" };
        public static readonly List<string> OPERATOR_LIST_FIELDS = new List<string> { "powers", "bonds" };

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;

        static Dictionary<string, object> Fail(string error, string detail)
            => KitShared.M("ok", false, "error", error, "detail", detail);

        static string Str(object v) => v == null ? "undefined" : DataUtils.JsString(v);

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

        static string StrField(object v, int max)
            => v is string s && JsTrim(s).Length > 0
                ? (JsTrim(s).Length <= max ? JsTrim(s) : JsTrim(s).Substring(0, max))
                : null;

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        // ---- routes ----

        public static Dictionary<string, object> ParseRoutesDecl(object raw)
        {
            if (!(raw is List<object> list))
                return Fail("ROUTES_BAD_SHAPE", "routes must be an array of { path, file, cache? }");
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                if (!IsPlainObj(list[i]))
                    return Fail("ROUTES_BAD_SHAPE", "routes[" + i + "] must be an object: { path, file, cache? }");
                var route = (Dictionary<string, object>)list[i];
                foreach (var key in route.Keys)
                    if (!ROUTE_FIELDS.Contains(key))
                        return Fail("ROUTE_UNKNOWN_FIELD", "routes[" + i + "]: \"" + key + "\" is not a route field (path, file, cache)");
                var pathObj = Get(route, "path");
                if (!(pathObj is string path) || !path.StartsWith("/", StringComparison.Ordinal) || path.Length < 2
                    || path.Contains("\\") || path.Split('/').Any(seg => seg == ".." || seg == "."))
                    return Fail("ROUTE_BAD_PATH", "routes[" + i + "].path must be an absolute HTTP path (e.g. \"/data/resource-manifest.json\")");
                if (seen.Contains(path))
                    return Fail("ROUTE_DUPLICATE_PATH", "routes: \"" + path + "\" is declared twice (one path, one file)");
                seen.Add(path);
                var fileObj = Get(route, "file");
                if (!WorkshopPaths.IsSafeRelativePath(fileObj))
                    return Fail("ROUTE_BAD_FILE", "routes[\"" + path + "\"].file must be a relative path inside the pack (no absolute paths, no \"..\")");
                if (!((string)fileObj).EndsWith(".json", StringComparison.Ordinal))
                    return Fail("ROUTE_BAD_FILE", "routes[\"" + path + "\"].file must name a .json file — this channel never serves code or markup");
                object cache = route.ContainsKey("cache") ? route["cache"] : "no-cache";
                if (!WorkshopDecls.ROUTE_CACHE_POLICIES.Contains(cache))
                    return Fail("ROUTE_BAD_CACHE", "routes[\"" + path + "\"].cache must be one of: "
                        + string.Join(", ", WorkshopDecls.ROUTE_CACHE_POLICIES));
                outp.Add(KitShared.M("path", path, "file", fileObj, "cache", cache));
            }
            return KitShared.M("ok", true, "decl", outp);
        }

        // ---- i18n ----

        public static Dictionary<string, object> ParseI18nDecl(object raw)
        {
            if (!IsPlainObj(raw))
                return Fail("I18N_BAD_SHAPE", "i18n must be an object: { \"<lang code>\": \"<relative path to a .json of msgid → translation>\" }");
            var d = (Dictionary<string, object>)raw;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var code in d.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
            {
                if (!I18nPacks.IsLangCode(code))
                    return Fail("I18N_BAD_LANG", "i18n: \"" + code + "\" is not a language code in its usual case (en, ja, ko, zh-TW, pt-BR …)");
                if (code == I18nPacks.SOURCE_LANG)
                    return Fail("I18N_SOURCE_LANG", "i18n: \"" + I18nPacks.SOURCE_LANG + "\" is the source language (the msgids themselves) — it has no language file to add to");
                var file = d[code];
                if (!WorkshopPaths.IsSafeRelativePath(file) || !((string)file).EndsWith(".json", StringComparison.Ordinal))
                    return Fail("I18N_BAD_FILE", "i18n[\"" + code + "\"] must be a relative path inside the pack, ending in .json (e.g. \"i18n/" + code + ".json\") — the loader reads those bytes, and they are part of this pack's identity");
                outp[code] = file;
            }
            return KitShared.M("ok", true, "decl", outp);
        }

        // ---- notices ----

        public static Dictionary<string, object> ParseNoticesDecl(object raw)
        {
            if (!IsPlainObj(raw)) return Fail("NOTICES_BAD_SHAPE", "notices must be an object: { announcement?, credits? }");
            var d = (Dictionary<string, object>)raw;
            foreach (var key in d.Keys)
                if (!NOTICES_FIELDS.Contains(key))
                    return Fail("NOTICES_UNKNOWN_FIELD", "notices: \"" + key + "\" is not a declared field (announcement, credits)");
            if (!d.ContainsKey("announcement") && !d.ContainsKey("credits"))
                return Fail("NOTICES_EMPTY", "notices must declare at least one of: announcement, credits — an empty object says nothing and is refused rather than ignored");
            var decl = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var field in NOTICES_FIELDS)
            {
                if (!d.ContainsKey(field)) continue;
                var rel = d[field];
                if (!WorkshopPaths.IsSafeRelativePath(rel) || !((string)rel).EndsWith(".json", StringComparison.Ordinal)
                    || ((string)rel).Length <= ".json".Length)
                {
                    return Fail("NOTICES_BAD_PATH", "notices." + field + " must be a pack-relative \".json\" path (e.g. \"notice/" + field + ".json\") — the file is hashed into the pack's identity and served inside the merged notice body");
                }
                decl[field] = rel;
            }
            return KitShared.M("ok", true, "decl", decl);
        }

        // ---- dependencies / conflicts ----

        public static Dictionary<string, object> ParseModRefsDecl(object raw, string what)
        {
            var up = what.ToUpperInvariant();
            if (!(raw is List<object> list))
                return Fail(up + "_BAD_SHAPE", what + " must be a list of { id, range? } entries (a pack id of another workshop pack)");
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                var where = what + "[" + i + "]";
                if (!IsPlainObj(list[i]))
                    return Fail(up + "_BAD_ENTRY", where + " must be an object: { id, range? }");
                var row = (Dictionary<string, object>)list[i];
                foreach (var key in row.Keys)
                    if (key != "id" && key != "range")
                        return Fail(up + "_UNKNOWN_FIELD", where + ": \"" + key + "\" is not a declared field (id, range)");
                var idObj = Get(row, "id");
                if (!(idObj is string id) || !WorkshopDecls.PACK_ID_RE.IsMatch(id))
                    return Fail(up + "_BAD_ID", where + ".id " + (row.ContainsKey("id") ? RecordDiff.Stringify(idObj) : "null") + " is not a pack id");
                if (row.ContainsKey("range") && (!(row["range"] is string range) || !Manifests.IsVersionRange(range)))
                    return Fail(up + "_BAD_RANGE", where + ".range: " + (row.ContainsKey("range") ? RecordDiff.Stringify(row["range"]) : "null")
                        + " is not a version range (\">=1.0.0\", \"1.x\" …)");
                var key2 = id + "@" + (row.ContainsKey("range") ? Get(row, "range") : "*");
                if (seen.Contains(key2)) continue;
                seen.Add(key2);
                outp.Add(row.ContainsKey("range") ? KitShared.M("id", id, "range", row["range"]) : KitShared.M("id", id));
            }
            var byId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var e in outp)
            {
                var id = (string)Get(e, "id");
                if (!byId.TryGetValue(id, out var ranges)) { ranges = new List<string>(); byId[id] = ranges; }
                ranges.Add(Get(e, "range") is string r ? r : "*");
            }
            foreach (var kv in byId)
            {
                if (kv.Value.Distinct().Count() > 1)
                    return Fail(up + "_CONFLICTING_RANGES", what + ": \"" + kv.Key + "\" is listed with different ranges ("
                        + string.Join(" vs ", kv.Value) + ") — one entry per dependency");
            }
            outp = outp.OrderBy(e => (string)Get(e, "id"), StringComparer.Ordinal)
                .ThenBy(e => Get(e, "range") is string r ? r : "", StringComparer.Ordinal)
                .ToList();
            return KitShared.M("ok", true, "decl", outp);
        }

        // ---- matchKinds ----

        public static Dictionary<string, object> ParseMatchKindsDecl(object raw)
        {
            if (!(raw is List<object> list))
                return Fail("MATCHKINDS_BAD_SHAPE", "matchKinds must be an array of { id, seats?: { min, max }, label? }");
            if (list.Count == 0)
                return Fail("MATCHKINDS_EMPTY", "matchKinds must declare at least one kind (drop the key instead of sending [])");
            if (list.Count > WorkshopDecls.MAX_PACK_MATCH_KINDS)
                return Fail("MATCHKINDS_TOO_MANY", "matchKinds: at most " + WorkshopDecls.MAX_PACK_MATCH_KINDS + " kinds per pack (got " + list.Count + ")");
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                if (!IsPlainObj(list[i]))
                    return Fail("MATCHKINDS_BAD_SHAPE", "matchKinds[" + i + "] must be an object: { id, seats?: { min, max }, label? }");
                var kind = (Dictionary<string, object>)list[i];
                foreach (var key in kind.Keys)
                    if (!WorkshopDecls.MATCH_KIND_FIELDS.Contains(key))
                        return Fail("MATCHKINDS_UNKNOWN_FIELD", "matchKinds[" + i + "]: \"" + key + "\" is not a kind field (id, seats, label)");
                var idObj = Get(kind, "id");
                if (!(idObj is string id) || !WorkshopDecls.MATCH_KIND_ID_RE.IsMatch(id))
                    return Fail("MATCHKINDS_BAD_ID", "matchKinds[" + i + "].id: \"" + Str(idObj) + "\" is not a valid kind id (^[a-z][a-z0-9_-]{0,63}$ — the same shape pack channels use)");
                if (!seen.Add(id))
                    return Fail("MATCHKINDS_DUPLICATE_ID", "matchKinds: \"" + id + "\" is declared twice (one id, one kind)");
                var clean = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = id };
                if (kind.ContainsKey("seats"))
                {
                    if (!IsPlainObj(kind["seats"]))
                        return Fail("MATCHKINDS_BAD_SEATS", "matchKinds[\"" + id + "\"].seats must be { min, max } (integers from 1 to " + WorkshopDecls.MATCH_KIND_SEATS_MAX + ")");
                    var seats = (Dictionary<string, object>)kind["seats"];
                    foreach (var key in seats.Keys)
                        if (key != "min" && key != "max")
                            return Fail("MATCHKINDS_BAD_SEATS", "matchKinds[\"" + id + "\"].seats: \"" + key + "\" is not a seat bound (min, max)");
                    foreach (var name in new[] { "min", "max" })
                    {
                        var v = Get(seats, name);
                        if (!IsInt(v) || (double)v < 1 || (double)v > WorkshopDecls.MATCH_KIND_SEATS_MAX)
                            return Fail("MATCHKINDS_BAD_SEATS", "matchKinds[\"" + id + "\"].seats." + name + " must be an integer from 1 to "
                                + WorkshopDecls.MATCH_KIND_SEATS_MAX + ", got " + Str(v));
                    }
                    if ((double)Get(seats, "min") > (double)Get(seats, "max"))
                        return Fail("MATCHKINDS_BAD_SEATS", "matchKinds[\"" + id + "\"].seats: min " + Str(Get(seats, "min"))
                            + " is larger than max " + Str(Get(seats, "max")));
                    clean["seats"] = KitShared.M("min", Get(seats, "min"), "max", Get(seats, "max"));
                }
                if (kind.ContainsKey("label"))
                {
                    var label = StrField(kind["label"], 60);
                    if (label == null)
                        return Fail("MATCHKINDS_BAD_LABEL", "matchKinds[\"" + id + "\"].label must be a non-empty string of at most 60 characters (author-facing text, not a player-visible string — so it takes no i18n entry)");
                    clean["label"] = label;
                }
                outp.Add(clean);
            }
            outp = outp.OrderBy(k => (string)Get(k, "id"), StringComparer.Ordinal).ToList();
            return KitShared.M("ok", true, "decl", outp);
        }

        // ---- forms ----

        public static Dictionary<string, object> ParseFormsDecl(object raw)
        {
            if (!IsPlainObj(raw))
                return Fail("FORMS_BAD_SHAPE", "forms must be an object: { " + string.Join("|", PackForms.FORM_TABLES) + ": { \"<spine id>\": { \"<form name>\": { roles } } } }");
            var decl = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var tableKv in (Dictionary<string, object>)raw)
            {
                var table = tableKv.Key;
                if (!PackForms.FORM_TABLES.Contains(table))
                    return Fail("FORMS_UNKNOWN_TABLE", "forms: \"" + table + "\" is not a form table (one of: "
                        + string.Join(", ", PackForms.FORM_TABLES) + " — the three tables that carry a spine model)");
                if (!IsPlainObj(tableKv.Value))
                    return Fail("FORMS_BAD_SHAPE", "forms." + table + " must be an object: { \"<spine id>\": { \"<form name>\": { roles } } }");
                foreach (var idKv in (Dictionary<string, object>)tableKv.Value)
                {
                    var id = idKv.Key;
                    if (!WorkshopExtras.RECORD_ID_RE.IsMatch(id))
                        return Fail("FORMS_BAD_ID", "forms." + table + ": \"" + id + "\" is not a valid spine id (the key is the spine id / defId the view looks the form up by)");
                    if (!IsPlainObj(idKv.Value))
                        return Fail("FORMS_BAD_SHAPE", "forms." + table + "[\"" + id + "\"] must be an object of { \"<form name>\": { change?, end?, leave?, next?, roles } }");
                    var official = FormNames.FirstPartyFormNames(id);
                    foreach (var kindKv in (Dictionary<string, object>)idKv.Value)
                    {
                        var kind = kindKv.Key;
                        var where = "forms." + table + "[\"" + id + "\"]." + kind;
                        if (!PackForms.FORM_KIND_RE.IsMatch(kind))
                            return Fail("FORMS_BAD_KIND", where + ": the form name must be a plain name (letters, digits, \"_\", starting with a letter) — it becomes a key of the form table and the value of an fx \"form\"");
                        if (official.Contains(kind))
                            return Fail("FORMS_FIRST_PARTY_OVERLAP", where + ": the first-party FORMS table already has the form \"" + kind + "\" on \"" + id + "\" and it wins (DESIGN §28.29) — pick a form name of your own; a declaration that cannot take effect is refused rather than dropped");
                        if (!IsPlainObj(kindKv.Value))
                            return Fail("FORMS_BAD_SHAPE", where + " must be an object: { change?, end?, leave?, next?, roles }");
                        var form = (Dictionary<string, object>)kindKv.Value;
                        foreach (var key in form.Keys)
                            if (!PackForms.FORM_SPEC_KEYS.Contains(key))
                                return Fail("FORMS_SPEC_UNKNOWN_FIELD", where + ": \"" + key + "\" is not a field of a form (change, end, leave, next, roles) — the renderer reads change / end / leave / next / roles");
                        foreach (var clip in new[] { "change", "end", "leave" })
                        {
                            var v = Get(form, clip);
                            if (v == null) continue;
                            if (!(v is string cs) || cs.Length == 0)
                                return Fail("FORMS_BAD_CLIP", where + "." + clip + " must be a non-empty clip name string (or null: no such clip)");
                        }
                        if (form.ContainsKey("next") && form["next"] != null)
                        {
                            if (!(form["next"] is string next) || !PackForms.FORM_KIND_RE.IsMatch(next))
                                return Fail("FORMS_BAD_NEXT", where + ".next must be the name of another form on \"" + id + "\"");
                        }
                        if (!form.ContainsKey("roles") || form["roles"] == null)
                            return Fail("FORMS_MISSING_ROLES", where + " has no \"roles\" — every form states its clip set (use \"roles\": {} for a form that draws nothing of its own)");
                        var roles = PackForms.CheckFormRoles(form["roles"]);
                        if (!(roles["ok"] is bool rok && rok))
                            return Fail("FORMS_BAD_ROLES", where + "." + (roles["reason"] as string));
                        if (!decl.TryGetValue(table, out var byIdObj))
                        {
                            byIdObj = new Dictionary<string, object>(StringComparer.Ordinal);
                            decl[table] = byIdObj;
                        }
                        var byId = (Dictionary<string, object>)byIdObj;
                        if (!byId.TryGetValue(id, out var byKindObj))
                        {
                            byKindObj = new Dictionary<string, object>(StringComparer.Ordinal);
                            byId[id] = byKindObj;
                        }
                        var clean = new Dictionary<string, object>(StringComparer.Ordinal);
                        foreach (var clip in new[] { "change", "end", "leave", "next" })
                            if (form.ContainsKey(clip) && form[clip] != null) clean[clip] = form[clip];
                        clean["roles"] = roles["value"];
                        ((Dictionary<string, object>)byKindObj)[kind] = clean;
                    }
                }
            }
            return KitShared.M("ok", true, "decl", decl);
        }

        // ---- fx ----

        public static Dictionary<string, object> ParseFxDecl(object raw)
        {
            if (!IsPlainObj(raw))
                return Fail("FX_BAD_SHAPE", "fx must be an object: { silentPhases: [\"<phase kind>\", …], manifest: \"<path inside assets/>\" }");
            var d = (Dictionary<string, object>)raw;
            foreach (var key in d.Keys)
                if (!FX_FIELDS.Contains(key))
                    return Fail("FX_UNKNOWN_FIELD", "fx: \"" + key + "\" is not a declared field (silentPhases, manifest)");
            if (!d.ContainsKey("silentPhases") && !d.ContainsKey("manifest"))
                return Fail("FX_BAD_SHAPE", "fx must declare at least one of: silentPhases, manifest — an empty object says nothing and is refused rather than ignored");
            var silentPhases = new List<object>();
            if (d.ContainsKey("silentPhases"))
            {
                if (!(d["silentPhases"] is List<object> phases))
                    return Fail("FX_BAD_SHAPE", "fx.silentPhases must be an array of phase kinds (e.g. [\"bombed\", \"warning\"])");
                foreach (var kind in phases)
                {
                    if (!(kind is string ks) || ks.Length == 0)
                        return Fail("FX_BAD_SILENT_PHASE", "fx.silentPhases: " + RecordDiff.Stringify(kind) + " must be a non-empty string (the \"kind\" of a 'phase' fx)");
                    if (!silentPhases.Contains(kind)) silentPhases.Add(kind);
                }
                silentPhases = silentPhases.OrderBy(x => (string)x, StringComparer.Ordinal).ToList();
            }
            string manifest = null;
            if (d.ContainsKey("manifest") && d["manifest"] != null)
            {
                if (!(d["manifest"] is string rawManifest) || rawManifest.Trim().Length == 0)
                    return Fail("FX_BAD_MANIFEST", "fx.manifest must be a non-empty string — the path of the manifest inside the pack's own assets/ folder (e.g. \"fx/manifest.json\")");
                manifest = rawManifest.Trim();
                if (!WorkshopPaths.IsSafeAssetPath(manifest))
                    return Fail("FX_BAD_MANIFEST", "fx.manifest \"" + manifest + "\" must be a relative path inside the pack's assets/ folder (no leading \"/\", no \"..\", no URL, no \"\\\")");
                if (!manifest.EndsWith(FX_MANIFEST_EXT, StringComparison.Ordinal) || manifest.Length <= FX_MANIFEST_EXT.Length)
                    return Fail("FX_BAD_MANIFEST", "fx.manifest \"" + manifest + "\" must name a \"" + FX_MANIFEST_EXT + "\" file — it is the file table the client reads");
            }
            return KitShared.M("ok", true, "decl", manifest != null
                ? KitShared.M("silentPhases", silentPhases, "manifest", manifest)
                : KitShared.M("silentPhases", silentPhases));
        }

        // ---- art ----

        /// <summary>`pack.json.art` 的整份形状（表名闭集 → 每条记录 → 逐表清洗）。</summary>
        public static Dictionary<string, object> ParseArtDecl(object raw, bool hasAssets)
        {
            if (!IsPlainObj(raw))
                return Fail("ART_BAD_SHAPE", "art must be an object: { chars|enemies|tokens: { \"<id>\": { … } } }");
            var art = (Dictionary<string, object>)raw;
            foreach (var table in art.Keys)
            {
                if (!WorkshopDecls.ART_TABLES.ContainsKey(table))
                    return Fail("ART_UNKNOWN_TABLE", "\"" + table + "\" is not an art table (one of: "
                        + string.Join(", ", WorkshopDecls.ART_TABLES.Keys) + ")");
            }
            if (art.Count > 0 && !hasAssets)
                return Fail("ART_NEEDS_ASSETS", "a pack that declares art must put the files in its assets/ folder (e.g. assets/art/…)");
            var artEntries = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var tableKv in art)
            {
                var shape = WorkshopDecls.ART_TABLES[tableKv.Key] as Dictionary<string, object>;
                if (shape == null)
                    return Fail("ART_UNKNOWN_TABLE", "\"" + tableKv.Key + "\" is not an art table (one of: "
                        + string.Join(", ", WorkshopDecls.ART_TABLES.Keys) + ")");
                if (!IsPlainObj(tableKv.Value))
                    return Fail("ART_BAD_SHAPE", "art." + tableKv.Key + " must be an object: { \"<id>\": { … } }");
                var clean = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var entryKv in (Dictionary<string, object>)tableKv.Value)
                {
                    var id = entryKv.Key;
                    if (!WorkshopExtras.RECORD_ID_RE.IsMatch(id))
                        return Fail("ART_BAD_ID", "art." + tableKv.Key + ": \"" + id + "\" is not a valid id");
                    if (Json.Truthy(Get(shape, "flat")))
                    {
                        if (!WorkshopPaths.IsSafeAssetPath(entryKv.Value))
                            return Fail("ART_PATH_UNSAFE", "art." + tableKv.Key + "[\"" + id + "\"]: \"" + Str(entryKv.Value)
                                + "\" must be a relative path inside assets/");
                        clean[id] = entryKv.Value;
                        continue;
                    }
                    var parsed = ParseArtEntry(entryKv.Value, "art." + tableKv.Key + "[\"" + id + "\"]", shape);
                    if (parsed["error"] != null) return Fail((string)parsed["error"], (string)parsed["detail"]);
                    if (parsed["entry"] is Dictionary<string, object> pe && pe.Count > 0) clean[id] = parsed["entry"];
                }
                if (clean.Count > 0) artEntries[tableKv.Key] = clean;
            }
            return KitShared.M("ok", true, "decl", artEntries);
        }

        // ---- operators ----

        /// <summary>`pack.json.operators`：每个干员的 `powers` / `bonds` 字符串列表（按键排序写回）。</summary>
        public static Dictionary<string, object> ParseOperatorsDecl(object raw)
        {
            if (!IsPlainObj(raw))
                return Fail("OPERATOR_BAD_SHAPE", "operators must be an object: { \"<charId>\": { bonds: [\"<bondId>\"], powers: [\"<powerId>\"] } }");
            var decls = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in (Dictionary<string, object>)raw)
            {
                var charId = kv.Key;
                if (!WorkshopExtras.RECORD_ID_RE.IsMatch(charId))
                    return Fail("OPERATOR_BAD_SHAPE", "operators: \"" + charId + "\" is not a valid operator id");
                if (!IsPlainObj(kv.Value))
                    return Fail("OPERATOR_BAD_SHAPE", "operators[\"" + charId + "\"] must be an object: { bonds, powers }");
                var parsed = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var field in OPERATOR_LIST_FIELDS)
                {
                    var list = ParseStringList(Get(kv.Value, field), "operators[\"" + charId + "\"]." + field);
                    if (!(list["ok"] is bool lok && lok)) return Fail("OPERATOR_BAD_SHAPE", (string)list["detail"]);
                    parsed[field] = list["list"];
                }
                decls[charId] = parsed;
            }
            var ordered = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var key in decls.Keys.OrderBy(k => k, StringComparer.Ordinal)) ordered[key] = decls[key];
            return KitShared.M("ok", true, "decl", ordered);
        }

        public static Dictionary<string, object> ParseArtSpine(object spine, string where)
        {
            if (!IsPlainObj(spine))
                return KitShared.M("error", "ART_BAD_SHAPE", "detail", where + " must be a spine object { skel, atlas, … }");
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in (Dictionary<string, object>)spine)
            {
                var key = kv.Key;
                var value = kv.Value;
                if (!(WorkshopExtras.ART_SPINE_URLS.Contains(key) || WorkshopExtras.ART_SPINE_LISTS.Contains(key)
                    || WorkshopExtras.ART_SPINE_PASSTHROUGH.ContainsKey(key)))
                {
                    var fields = WorkshopExtras.ART_SPINE_URLS.Concat(WorkshopExtras.ART_SPINE_LISTS)
                        .Concat(WorkshopExtras.ART_SPINE_PASSTHROUGH.Keys);
                    return KitShared.M("error", "ART_UNKNOWN_FIELD", "detail", where + ": \"" + key + "\" is not a spine field ("
                        + string.Join(", ", fields) + ")");
                }
                if (WorkshopExtras.ART_SPINE_URLS.Contains(key))
                {
                    if (!WorkshopPaths.IsSafeAssetPath(value))
                        return KitShared.M("error", "ART_PATH_UNSAFE", "detail", where + "." + key + ": \"" + Str(value) + "\" must be a relative path inside assets/");
                    outp[key] = value;
                    continue;
                }
                if (WorkshopExtras.ART_SPINE_LISTS.Contains(key))
                {
                    if (!(value is List<object> paths) || paths.Count == 0)
                        return KitShared.M("error", "ART_BAD_SHAPE", "detail", where + "." + key + " must be a non-empty array of paths");
                    foreach (var p in paths)
                        if (!WorkshopPaths.IsSafeAssetPath(p))
                            return KitShared.M("error", "ART_PATH_UNSAFE", "detail", where + "." + key + ": \"" + Str(p) + "\" must be a relative path inside assets/");
                    outp[key] = paths.Distinct().ToList();
                    continue;
                }
                var got = value is List<object> ? "array" : IsPlainObj(value) ? "object" : JsTypeof(value);
                var allowed = WorkshopExtras.ART_SPINE_PASSTHROUGH[key] as List<object> ?? new List<object>();
                if (!allowed.Contains(got))
                    return KitShared.M("error", "ART_BAD_SHAPE", "detail", where + "." + key + " must be a " + string.Join(" or ", allowed));
                outp[key] = value;
            }
            foreach (var need in WorkshopExtras.ART_SPINE_URLS)
                if (!Json.Truthy(Get(outp, need)))
                    return KitShared.M("error", "ART_SPINE_INCOMPLETE", "detail", where + " needs both \"skel\" and \"atlas\"");
            return KitShared.M("spine", outp, "error", null);
        }

        public static Dictionary<string, object> ParseArtEntry(object entry, string where, Dictionary<string, object> shape)
        {
            if (Json.Truthy(Get(shape, "flat"))) return KitShared.M("entry", entry, "error", null);
            if (!IsPlainObj(entry))
                return KitShared.M("error", "ART_BAD_SHAPE", "detail", where + " must be an object");
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var urls = Get(shape, "urls") as List<object> ?? new List<object>();
            var strings = Get(shape, "strings") as List<object> ?? new List<object>();
            var maps = Get(shape, "maps") as List<object> ?? new List<object>();
            var objects = Get(shape, "objects") as List<object> ?? new List<object>();
            foreach (var kv in (Dictionary<string, object>)entry)
            {
                var key = kv.Key;
                var value = kv.Value;
                if (urls.Contains(key))
                {
                    if (!WorkshopPaths.IsSafeAssetPath(value))
                        return KitShared.M("error", "ART_PATH_UNSAFE", "detail", where + "." + key + ": \"" + Str(value) + "\" must be a relative path inside assets/");
                    outp[key] = value;
                    continue;
                }
                if (strings.Contains(key))
                {
                    if (!(value is string s) || s.Length == 0)
                        return KitShared.M("error", "ART_BAD_SHAPE", "detail", where + "." + key + " must be a non-empty string");
                    outp[key] = value;
                    continue;
                }
                if (maps.Contains(key))
                {
                    if (!IsPlainObj(value))
                        return KitShared.M("error", "ART_BAD_SHAPE", "detail", where + "." + key + " must map skill indexes to a path inside assets/ ({ \"<index>\": \"<path>\" })");
                    var map = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var m in (Dictionary<string, object>)value)
                    {
                        if (!DIGITS_RE.IsMatch(m.Key))
                            return KitShared.M("error", "ART_BAD_SHAPE", "detail", where + "." + key + ": \"" + m.Key + "\" must be a skill index (a non-negative integer)");
                        if (!WorkshopPaths.IsSafeAssetPath(m.Value))
                            return KitShared.M("error", "ART_PATH_UNSAFE", "detail", where + "." + key + "[\"" + m.Key + "\"]: \"" + Str(m.Value) + "\" must be a relative path inside assets/");
                        map[m.Key] = m.Value;
                    }
                    if (map.Count > 0) outp[key] = map;
                    continue;
                }
                if (objects.Contains(key))
                {
                    if (!IsPlainObj(value))
                        return KitShared.M("error", "ART_BAD_SHAPE", "detail", where + "." + key + " must be an object (the official sound bank's chance / volume)");
                    outp[key] = value;
                    continue;
                }
                if (key == "spine")
                {
                    if (Equals(Get(shape, "spine"), "flat"))
                    {
                        var parsed = ParseArtSpine(value, where + ".spine");
                        if (parsed["error"] != null) return parsed;
                        outp["spine"] = parsed["spine"];
                        continue;
                    }
                    if (!IsPlainObj(value))
                        return KitShared.M("error", "ART_BAD_SHAPE", "detail", where + ".spine must map sides to a spine object ({ front: {…}, back: {…} })");
                    var sides = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var sideKv in (Dictionary<string, object>)value)
                    {
                        if (sideKv.Key != "front" && sideKv.Key != "back")
                            return KitShared.M("error", "ART_UNKNOWN_FIELD", "detail", where + ".spine: \"" + sideKv.Key + "\" is not a side (front, back)");
                        var parsed = ParseArtSpine(sideKv.Value, where + ".spine." + sideKv.Key);
                        if (parsed["error"] != null) return parsed;
                        sides[sideKv.Key] = parsed["spine"];
                    }
                    if (sides.Count > 0) outp["spine"] = sides;
                    continue;
                }
                var fields = urls.Concat(strings).Concat(maps).Concat(objects).Concat(new object[] { "spine" });
                return KitShared.M("error", "ART_UNKNOWN_FIELD", "detail", where + ": \"" + key + "\" is not a field of this art entry ("
                    + string.Join(", ", fields) + ")");
            }
            return KitShared.M("entry", outp, "error", null);
        }

        // ---- operators 的字符串列表 ----

        public static Dictionary<string, object> ParseStringList(object value, string where)
        {
            var list = value == null ? new List<object>() : value;
            if (!(list is List<object> items)) return KitShared.M("ok", false, "detail", where + " must be an array of ids");
            var outp = new List<object>();
            foreach (var id in items)
            {
                if (!(id is string s) || s.Trim().Length == 0)
                    return KitShared.M("ok", false, "detail", where + ": \"" + Str(id) + "\" is not a valid id");
                var clean = s.Trim();
                if (!outp.Contains(clean)) outp.Add(clean);
            }
            outp = outp.OrderBy(x => (string)x, StringComparer.Ordinal).ToList();
            return KitShared.M("ok", true, "list", outp);
        }

        static string JsTypeof(object v)
        {
            if (v == null) return "object";
            if (v is bool) return "boolean";
            if (v is double) return "number";
            if (v is string) return "string";
            return "object";
        }
    }
}
