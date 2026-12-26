// Stronghold.Sim / WorkshopExtras.cs
//
// 逐行移植自原工程 shared/workshop.js 的第一组纯函数与常量：素材 URL、形态死链、试玩直送 id、
// 口径数据文件（variants.json）与内容文件（{id: record}）的形状判据、可覆盖文件判定。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class WorkshopExtras
    {
        public const string PACK_UNKNOWN_FIELD_CODE = "PACK_UNKNOWN_FIELD";
        public const string WORKSHOP_RESOURCE_PREFIX = "/workshop-resources/";
        public const int MAX_KEY_SHOWN = 60;

        public static readonly Regex VOICE_CDN_SHA256_RE = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
        public static readonly Regex ASSETS_MIRROR_SHA256_RE = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
        public static readonly Regex PACK_CHANNEL_RE = new Regex("^[a-z][a-z0-9_-]{0,63}$", RegexOptions.CultureInvariant);
        public static readonly Regex RECORD_ID_RE = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.CultureInvariant);

        public static readonly Dictionary<string, object> ASSETS_FILE_CODES = KitShared.M(
            "CONTAINER", "ASSETS_BAD_CONTAINER", "MANIFEST", "ASSETS_BAD_MANIFEST",
            "VERIFY_FAILED", "ASSETS_VERIFY_FAILED", "VERIFY_UNAVAILABLE", "ASSETS_VERIFY_UNAVAILABLE");

        public static readonly List<string> WORKSHOP_CONTENT_FILES = new List<string>
        {
            "chess", "units", "items", "enemies", "stages", "waves", "tokens", "bosses", "factions", "garrisons",
            "bands", "bonds", "effects", "choices", "variants",
        };

        public static readonly Dictionary<string, object> ID_FIELD_BY_FILE = KitShared.M(
            "chess", "chessId", "units", "charId", "items", "id", "enemies", "key", "stages", "stageId", "waves", "templateId",
            "tokens", "tokenId", "bosses", "bossId", "factions", "factionId", "garrisons", "garrisonId",
            "bands", "bandId", "bonds", "bondId", "effects", "effectId", "choices", "id");

        public static readonly List<object> UNIT_REQUIRED_FIELDS = new List<object>
        {
            KitShared.M("key", "charId", "code", "UNIT_MISSING_CHAR_ID",
                "detail", "must be a non-empty string (it is how the client asks for this operator's data)"),
            KitShared.M("key", "name", "code", "UNIT_MISSING_NAME",
                "detail", "must be a non-empty string (the operator shows up nameless otherwise)"),
            KitShared.M("key", "rarity", "code", "UNIT_BAD_RARITY",
                "detail", "must be an integer (the star rating; the 自选池 screen draws it)"),
            KitShared.M("key", "profession", "code", "UNIT_MISSING_PROFESSION",
                "detail", "must be a non-empty string (WARRIOR / SNIPER / … — the project's own profession names, not DEFENDER/VANGUARD)"),
            KitShared.M("key", "subProfessionId", "code", "UNIT_MISSING_SUB_PROFESSION",
                "detail", "must be a non-empty string (the branch; `assets.prof.sub` carries its icon)"),
            KitShared.M("key", "forms", "code", "UNIT_BAD_FORMS",
                "detail", "must be a non-empty object of \"elite/level/skill/module\" ranks (the operator has no stats without one)"),
        };

        public static readonly List<string> VARIANT_AXIS_NAMES = new List<string> { "training", "form", "deploy" };

        public static readonly List<string> ART_SPINE_URLS = new List<string> { "skel", "atlas" };
        public static readonly List<string> ART_SPINE_LISTS = new List<string> { "textures" };
        public static readonly Dictionary<string, object> ART_SPINE_PASSTHROUGH = KitShared.M(
            "pma", KitShared.L("boolean"),
            "anims", KitShared.L("object"),
            "animations", KitShared.L("object"),
            "events", KitShared.L("array"),
            "hits", KitShared.L("object"),
            "bounds", KitShared.L("object", "array"));

        public const int CLIENT_MAX_PANEL_DATA_TABLES = 14;

        // ---- 小工具 ----

        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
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

        static Dictionary<string, object> Fail(string error, string detail)
            => KitShared.M("ok", false, "error", error, "detail", detail);

        /// <summary>JS 的 encodeURIComponent。</summary>
        public static string EncodeUriComponent(string s)
        {
            var sb = new StringBuilder();
            foreach (var b in Encoding.UTF8.GetBytes(s ?? ""))
            {
                char c = (char)b;
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')
                    || c == '-' || c == '_' || c == '.' || c == '!' || c == '~' || c == '*' || c == '\'' || c == '(' || c == ')')
                    sb.Append(c);
                else sb.Append('%').Append(b.ToString("X2"));
            }
            return sb.ToString();
        }

        /// <summary>包自带素材的 URL：`&lt;prefix&gt;&lt;包 id&gt;/&lt;包内相对路径&gt;`。</summary>
        public static string WorkshopAssetUrl(object packId, object rel, string prefix = "/workshop-assets/")
        {
            var rid = packId == null ? "null" : DataUtils.JsString(packId);
            var rrel = rel == null ? "null" : DataUtils.JsString(rel);
            return prefix + EncodeUriComponent(rid) + "/"
                + string.Join("/", rrel.Split('/').Select(EncodeUriComponent));
        }

        /// <summary>`forms` 的第一条死链（next 指向本 spine 上不存在的形态名）。</summary>
        public static Dictionary<string, object> FormNextDeadLink(object decl)
        {
            if (!IsPlainObj(decl)) return null;
            foreach (var tableKv in (Dictionary<string, object>)decl)
            {
                if (!(tableKv.Value is Dictionary<string, object> entries)) continue;
                foreach (var idKv in entries)
                {
                    if (!(idKv.Value is Dictionary<string, object> forms)) continue;
                    var known = FormNames.FirstPartyFormNames(idKv.Key);
                    foreach (var k in forms.Keys) known.Add(k);
                    foreach (var fKv in forms)
                    {
                        var next = Json.Get(fKv.Value as Dictionary<string, object>, "next");
                        if (next is string n && !known.Contains(n))
                            return KitShared.M("table", tableKv.Key, "id", idKv.Key, "kind", fKv.Key, "next", n);
                    }
                }
            }
            return null;
        }

        public static List<object> PlaytestUnknownIds(object declared, object overrides, object ownChessIds)
        {
            var own = new HashSet<string>(StringComparer.Ordinal);
            if (ownChessIds is HashSet<string> hs) foreach (var x in hs) own.Add(x);
            else if (ownChessIds is List<object> ol) foreach (var x in ol) if (x is string s) own.Add(s);
            var ov = new HashSet<string>(StringComparer.Ordinal);
            if (overrides is List<object> olist) foreach (var x in olist) if (x is string s) ov.Add(s);
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (declared is List<object> dl)
                foreach (var id in dl)
                {
                    if (!(id is string sid) || sid.Length == 0) continue;
                    if (own.Contains(sid)) continue;
                    if (ov.Contains("chess:" + sid)) continue;
                    if (seen.Add(sid)) outp.Add(sid);
                }
            return outp;
        }

        static bool IsVariantAxis(string a) => VARIANT_AXIS_NAMES.Contains(a);

        static string Shown(string key)
            => key.Length > MAX_KEY_SHOWN ? key.Substring(0, MAX_KEY_SHOWN) + "…" : key;

        /// <summary>口径数据通道：`{ "&lt;axis&gt;": { "&lt;file&gt;": { "&lt;id&gt;": patch } } }`。</summary>
        public static Dictionary<string, object> NormalizeVariantDataFile(object json)
        {
            if (!IsPlainObj(json))
                return Fail("VARIANTS_BAD_SHAPE", "variants.json must be a JSON object of { \"<axis>\": { \"<file>\": { \"<id>\": { …patch } } } } — it holds 口径 values, not records");
            var byAxis = (Dictionary<string, object>)json;
            if (byAxis.Count == 0)
                return Fail("EMPTY_CONTENT", "variants.json declares no 口径 axis — a file that patches nothing is exactly the failure mode this channel exists to prevent");
            var tables = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in byAxis)
            {
                var axis = kv.Key;
                if (!IsVariantAxis(axis))
                    return Fail("VARIANTS_UNKNOWN_AXIS", "variants.json[\"" + Shown(axis) + "\"] is not an axis of this 口径 format. Known axes: "
                        + string.Join(", ", VARIANT_AXIS_NAMES.Select(a => "\"" + a + "\""))
                        + " — a table the loader does not know is never applied, so it is refused instead of ignored (declare the axis in pack.json.variants and name it here, DESIGN §28.51)");
                if (!(kv.Value is Dictionary<string, object> byFile) || byFile.Count == 0)
                    return Fail("VARIANTS_BAD_SHAPE", "variants.json[\"" + axis + "\"] must be an object of { \"<file>\": { \"<id>\": patch } } with at least one data file");
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var fkv in byFile)
                {
                    var file = fkv.Key;
                    if (!IsOverridableContentFile(file))
                        return Fail("VARIANTS_UNKNOWN_FILE", "variants.json[\"" + axis + "\"][\"" + file
                            + "\"] is not a data file of this pack format (" + string.Join(", ", WORKSHOP_CONTENT_FILES.Where(IsOverridableContentFile))
                            + "). A patch can only target a record of a table this format really merges; a name the loader does not know would patch nothing");
                    if (!(fkv.Value is Dictionary<string, object> records) || records.Count == 0)
                        return Fail("VARIANTS_BAD_SHAPE", "variants.json[\"" + axis + "\"][\"" + file + "\"] must be an object of { \"<id>\": patch } with at least one record");
                    var outRecs = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var rkv in records)
                    {
                        var id = rkv.Key;
                        if (!RECORD_ID_RE.IsMatch(id))
                            return Fail("VARIANTS_BAD_SHAPE", "variants.json[\"" + axis + "\"][\"" + file + "\"] key \""
                                + Shown(id) + "\" is not a valid record id");
                        if (!(rkv.Value is Dictionary<string, object> patch) || patch.Count == 0)
                            return Fail("VARIANTS_BAD_SHAPE", "variants.json[\"" + axis + "\"][\"" + file + "\"][\"" + id
                                + "\"] must be a non-empty object of the fields to patch");
                        outRecs[id] = patch;
                    }
                    files[file] = outRecs;
                }
                tables[axis] = files;
            }
            return KitShared.M("ok", true, "records", tables);
        }

        /// <summary>一份内容文件：`{ [id]: record }`（`variants` 转发到口径那份判据）。</summary>
        public static Dictionary<string, object> NormalizeContentFile(string file, object json)
        {
            if (file == "variants") return NormalizeVariantDataFile(json);
            if (!IsPlainObj(json)) return Fail("BAD_CONTENT", file + ".json must be a JSON object of { id: record }");
            var field = Json.Get(ID_FIELD_BY_FILE, file) is string f ? f : null;
            var records = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in (Dictionary<string, object>)json)
            {
                var id = kv.Key;
                if (!RECORD_ID_RE.IsMatch(id)) return Fail("BAD_RECORD_ID", file + ".json key \"" + id + "\" is not a valid id");
                if (!(kv.Value is Dictionary<string, object> rec))
                    return Fail("BAD_RECORD", file + ".json[\"" + id + "\"] must be a JSON object");
                if (field != null && rec.ContainsKey(field) && !Equals(Json.Get(rec, field), id))
                    return Fail("ID_MISMATCH", file + ".json[\"" + id + "\"]." + field + " is \"" + DataUtils.JsString(Json.Get(rec, field)) + "\" — it must equal the key");
                if (file == "units")
                {
                    foreach (var needObj in UNIT_REQUIRED_FIELDS)
                    {
                        var need = (Dictionary<string, object>)needObj;
                        var key = (string)need["key"];
                        var v = rec.TryGetValue(key, out var vv) ? vv : null;
                        bool ok;
                        switch (key)
                        {
                            case "rarity":
                                ok = v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;
                                break;
                            case "forms":
                                ok = v is Dictionary<string, object> fd && fd.Count > 0;
                                break;
                            default:
                                ok = v is string vs && vs.Length > 0;
                                break;
                        }
                        if (ok) continue;
                        return Fail((string)need["code"], "units.json[\"" + id + "\"]." + key + " " + (string)need["detail"]);
                    }
                }
                records[id] = rec;
            }
            if (records.Count == 0) return Fail("EMPTY_CONTENT", file + ".json has no records");
            return KitShared.M("ok", true, "records", records);
        }

        /// <summary>`overrides` / 口径补丁能指向的数据文件（`variants` 自己不算）。</summary>
        public static bool IsOverridableContentFile(object file)
            => file is string s && s != "variants" && WORKSHOP_CONTENT_FILES.Contains(s);
    }
}
