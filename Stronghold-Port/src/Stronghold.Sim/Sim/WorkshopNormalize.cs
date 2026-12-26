// Stronghold.Sim / WorkshopNormalize.cs
//
// 逐行移植自原工程 shared/workshop.js 的 `normalizePackManifest`：一个包的 pack.json 的形状层归一化 —— 顶层键闭集、
// 贡献项、语音/图标/外观/时装的形状、四组中间层声明、版本与层、以及所有 `combat: true` 闸门。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class WorkshopNormalize
    {
        public const int MAX_KEY_SHOWN = 60;
        public const int MOD_API_VERSION = 1;

        static readonly Regex CHAR_ID_RE = new Regex("^[A-Za-z0-9_\\-]{1,64}$", RegexOptions.CultureInvariant);
        static readonly Regex BOND_ID_RE = new Regex("^[A-Za-z0-9_\\-.:]{1,64}$", RegexOptions.CultureInvariant);
        static readonly Regex STARD_CAP_RE = new Regex("^[a-z][A-Za-z0-9_.-]{0,63}$", RegexOptions.CultureInvariant);
        /// <summary>Forge 工坊的基础配音仍是 jp（与 0.3.1 一致，不随 0.4 客户端设置默认值变化）。</summary>
        const string WORKSHOP_DEFAULT_VOICE_LANG = "jp";

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;
        static bool Has(Dictionary<string, object> d, string k) => d.ContainsKey(k);

        static Dictionary<string, object> Fail(string error, string detail)
            => KitShared.M("ok", false, "error", error, "detail", detail);

        static string Str(object v) => v == null ? "undefined" : DataUtils.JsString(v);
        static string Tpl(object v) => v == null ? "null" : DataUtils.JsString(v);
        static string JsonOf(Dictionary<string, object> d, string key)
            => d == null || !d.ContainsKey(key) ? "undefined" : RecordDiff.Stringify(d[key]);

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

        static string Shown(object v)
            => v is List<object> ? "an array" : v is string ? "string" : v is double ? "number" : v is bool ? "boolean"
               : v is Dictionary<string, object> ? "object" : v == null ? "object" : "object";

        static string Trunc(string key) => key.Length > MAX_KEY_SHOWN ? key.Substring(0, MAX_KEY_SHOWN) + "…" : key;

        public static Dictionary<string, object> NormalizePackManifest(object rawObj, string dirName = "",
            Dictionary<string, object> opts = null)
        {
            if (!IsPlainObj(rawObj)) return Fail("BAD_MANIFEST", "pack.json must be a JSON object");
            var raw = (Dictionary<string, object>)rawObj;
            bool hasAssets = opts != null && Get(opts, "hasAssets") is bool ha && ha;

            // 顶层键闭集（stardust 例外）
            bool starTargetRaw = Equals(Get(raw, "target"), "stardust");
            var starClaimed = new HashSet<string>(StringComparer.Ordinal);
            if (starTargetRaw && Get(raw, "capabilities") is List<object> caps0)
                foreach (var cap in caps0)
                    if (cap is string cs0 && WorkshopDecls.STARDUST_CAPABILITY_FIELDS.TryGetValue(cs0, out var claimed))
                        foreach (var name in (List<object>)claimed) starClaimed.Add((string)name);
            foreach (var key in raw.Keys)
            {
                if (WorkshopDecls.PACK_FIELDS.Contains(key)) continue;
                if (starTargetRaw && WorkshopDecls.STARDUST_TARGET_FIELDS.Contains(key)) continue;
                if (starClaimed.Contains(key)) continue;
                var starSuffix = starTargetRaw
                    ? ", plus " + string.Join(", ", WorkshopDecls.STARDUST_TARGET_FIELDS) + " (and the fields a declared Stardust capability claims) for target \"stardust\""
                    : "";
                return Fail(WorkshopExtras.PACK_UNKNOWN_FIELD_CODE,
                    "pack.json: \"" + Trunc(key) + "\" is not a field of this pack format (" + string.Join(", ", WorkshopDecls.PACK_FIELDS)
                    + starSuffix + "). A key this loader does not know is never read: write it as one of the fields above, or drop it — a declaration that is ignored is worse than a refusal");
            }

            var idObj = Get(raw, "id");
            var id = idObj is string ids && ids.Length > 0 ? ids : dirName;
            if (!WorkshopDecls.PACK_ID_RE.IsMatch(id ?? ""))
                return Fail("BAD_PACK_ID", "\"" + Tpl(id) + "\" is not a valid pack id (letters, digits, _ and - only)");
            if (dirName.Length > 0 && idObj is string rid && rid.Length > 0 && rid != dirName)
                return Fail("PACK_ID_MISMATCH", "pack.json id \"" + rid + "\" does not match its directory \"" + dirName + "\"");

            if (Has(raw, "content") && !(raw["content"] is List<object>))
                return Fail("BAD_CONTENT_LIST", "\"content\" must be an array of file names (an empty array is a pack that brings no data file)");
            foreach (var f in raw.ContainsKey("content") ? (List<object>)raw["content"] : new List<object>())
            {
                if (f is string fs && WorkshopExtras.WORKSHOP_CONTENT_FILES.Contains(fs)) continue;
                var shown = f is string s2 ? (s2.Length > MAX_KEY_SHOWN ? s2.Substring(0, MAX_KEY_SHOWN) + "…" : s2)
                    : f is List<object> ? "an array" : Shown(f);
                return Fail("UNKNOWN_CONTENT_FILE",
                    "content: \"" + shown + "\" is not a data file of this pack format (" + string.Join(", ", WorkshopExtras.WORKSHOP_CONTENT_FILES)
                    + "). A name this loader does not know is never read: a pack that wrote it would ship a file nothing merges — \"config\" in particular has NO content channel (see docs/WORKSHOP.md §1.1), and a 口径 is declared as pack.json.variants (its VALUES go in the \"variants\" content file, DESIGN §28.51)");
            }
            var content = raw.ContainsKey("content") && raw["content"] is List<object> cl
                ? cl.Where(f => f is string fs && WorkshopExtras.WORKSHOP_CONTENT_FILES.Contains(fs)).Distinct()
                    .OrderBy(x => (string)x, StringComparer.Ordinal).ToList()
                : new List<object>();
            var overrides = raw.ContainsKey("overrides") && raw["overrides"] is List<object> ol
                ? ol.Where(o => o is string os && WorkshopDecls.OVERRIDE_ENTRY_RE.IsMatch(os)).Distinct()
                    .OrderBy(x => (string)x, StringComparer.Ordinal).ToList()
                : new List<object>();
            var license = raw.ContainsKey("license") && raw["license"] is string ls && ls.Length > 0 ? ls : null;
            if (hasAssets && license == null)
                return Fail("ASSETS_NEED_LICENSE", "this pack has an assets/ folder, so pack.json must declare a license (e.g. \"CC0-1.0\", \"CC-BY-4.0\", or \"see assets/LICENSE.txt\")");

            // voices / voiceLangs / CDN
            var voices = raw.ContainsKey("voices") ? raw["voices"] : new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsPlainObj(voices))
                return Fail("VOICE_BAD_SHAPE", "voices must be an object: { \"<charId>\": { \"<slot>\": [\"<path>\"] } }");
            bool hasLocalVoice = WorkshopVoices.AnyLocalVoicePath(voices);
            if (!hasLocalVoice && raw.ContainsKey("voiceLangs") && raw["voiceLangs"] is Dictionary<string, object> vld)
                hasLocalVoice = vld.Values.Any(WorkshopVoices.AnyLocalVoicePath);
            if (((Dictionary<string, object>)voices).Count > 0 && !hasAssets && hasLocalVoice)
                return Fail("VOICE_NEEDS_ASSETS", "a pack that declares voices must put the files in its assets/ folder (e.g. assets/voice/…)");
            var voiceCdn = new List<object>();
            var parsedVoices = WorkshopVoices.ParseVoiceTable(voices, "voices", null, voiceCdn);
            if (!(parsedVoices["ok"] is bool pv && pv)) return parsedVoices;
            var voiceLines = (Dictionary<string, object>)parsedVoices["table"];

            var voiceLangs = raw.ContainsKey("voiceLangs") ? raw["voiceLangs"] : new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsPlainObj(voiceLangs))
                return Fail("VOICE_LANG_BAD_SHAPE", "voiceLangs must be an object: { \"<lang>\": { \"<charId>\": { \"<slot>\": [\"<path>\"] } } }");
            if (((Dictionary<string, object>)voiceLangs).Count > 0 && !hasAssets && hasLocalVoice)
                return Fail("VOICE_NEEDS_ASSETS", "a pack that declares voices must put the files in its assets/ folder (e.g. assets/voice/…)");
            var voiceLangLines = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in (Dictionary<string, object>)voiceLangs)
            {
                var lang = kv.Key;
                if (Array.IndexOf(UiSettings.VOICE_LANGS, lang) < 0)
                    return Fail("VOICE_LANG_UNKNOWN", "\"" + lang + "\" is not a dub (one of: " + string.Join(", ", UiSettings.VOICE_LANGS) + ")");
                if (lang == WORKSHOP_DEFAULT_VOICE_LANG)
                    return Fail("VOICE_LANG_DEFAULT", "\"" + lang + "\" is the default dub — declare its lines in \"voices\", not in \"voiceLangs\"");
                var parsed = WorkshopVoices.ParseVoiceTable(kv.Value, "voiceLangs[\"" + lang + "\"]", null, voiceCdn);
                if (!(parsed["ok"] is bool pok && pok)) return parsed;
                var table = (Dictionary<string, object>)parsed["table"];
                if (table.Count == 0)
                    return Fail("VOICE_LANG_EMPTY", "voiceLangs[\"" + lang + "\"] declares no operator");
                voiceLangLines[lang] = table;
            }
            var orderedLangLines = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var lang in UiSettings.VOICE_LANGS)
                if (voiceLangLines.ContainsKey(lang)) orderedLangLines[lang] = voiceLangLines[lang];
            var orderedVoiceCdn = voiceCdn.OrderBy(v =>
            {
                var lang = Get(v, "lang") as string;
                return (lang ?? "") + "\u0000" + Str(Get(v, "charId")) + "\u0000" + Str(Get(v, "slot")) + "\u0000" + Str(Get(v, "file"));
            }, StringComparer.Ordinal).ToList();
            if (orderedVoiceCdn.Count > 0 && license == null)
                return Fail("VOICE_CDN_NEEDS_LICENSE", "a pack that fetches voice lines from a CDN must declare a license (e.g. \"CC0-1.0\", \"CC-BY-4.0\", or \"see assets/LICENSE.txt\") — the pack redistributes those bytes, so the manifest has to say under what terms");

            // bondIcons
            var bondIcons = raw.ContainsKey("bondIcons") ? raw["bondIcons"] : new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsPlainObj(bondIcons))
                return Fail("BOND_ICON_BAD_SHAPE", "bondIcons must be an object: { \"<bondId>\": \"<path inside assets/>\" }");
            if (((Dictionary<string, object>)bondIcons).Count > 0 && !hasAssets)
                return Fail("BOND_ICON_NEEDS_ASSETS", "a pack that declares bondIcons must put the image in its assets/ folder");
            var bondIconFiles = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in (Dictionary<string, object>)bondIcons)
            {
                if (!BOND_ID_RE.IsMatch(kv.Key)) return Fail("BOND_ICON_BAD_ID", "\"" + kv.Key + "\" is not a valid bond id");
                if (!(kv.Value is string file) || file.Length == 0)
                    return Fail("BOND_ICON_BAD_SHAPE", "bondIcons[\"" + kv.Key + "\"] must be a path inside assets/");
                if (Unsafe(file))
                    return Fail("BOND_ICON_PATH_UNSAFE", "\"" + file + "\" must be a relative path inside assets/ (no absolute paths, no \"..\")");
                bondIconFiles[kv.Key] = file;
            }

            // itemIcons
            var itemIcons = raw.ContainsKey("itemIcons") ? raw["itemIcons"] : new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsPlainObj(itemIcons))
                return Fail("ITEM_ICON_BAD_SHAPE", "itemIcons must be an object: { \"<itemId>\": \"<path inside assets/>\" }");
            if (((Dictionary<string, object>)itemIcons).Count > 0 && !hasAssets)
                return Fail("ITEM_ICON_NEEDS_ASSETS", "a pack that declares itemIcons must put the image in its assets/ folder");
            var itemIconFiles = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in (Dictionary<string, object>)itemIcons)
            {
                if (!WorkshopExtras.RECORD_ID_RE.IsMatch(kv.Key)) return Fail("ITEM_ICON_BAD_ID", "\"" + kv.Key + "\" is not a valid item id");
                if (!(kv.Value is string file) || file.Length == 0)
                    return Fail("ITEM_ICON_BAD_SHAPE", "itemIcons[\"" + kv.Key + "\"] must be a path inside assets/");
                if (Unsafe(file))
                    return Fail("ITEM_ICON_PATH_UNSAFE", "\"" + file + "\" must be a relative path inside assets/ (no absolute paths, no \"..\")");
                itemIconFiles[kv.Key] = file;
            }

            // art
            var artRaw = raw.ContainsKey("art") ? raw["art"] : new Dictionary<string, object>(StringComparer.Ordinal);
            var artParsed = WorkshopParsers.ParseArtDecl(artRaw, hasAssets);
            if (!(artParsed["ok"] is bool ap && ap)) return artParsed;
            var artEntries = (Dictionary<string, object>)artParsed["decl"];
            if (artEntries.ContainsKey("bonds") && IsPlainObj(bondIcons))
            {
                foreach (var bondId in ((Dictionary<string, object>)artEntries["bonds"]).Keys)
                {
                    if (!((Dictionary<string, object>)bondIcons).ContainsKey(bondId)) continue;
                    return Fail("BOND_ICON_CONFLICT",
                        "\"" + bondId + "\" is declared in both pack.json.bondIcons and pack.json.art.bonds — both write assets.bonds[\"" + bondId + "\"], so only one of them can be the icon. Keep exactly one: drop it from art.bonds, or drop it from bondIcons");
                }
            }

            // skins
            var skinsRaw = raw.ContainsKey("skins") ? raw["skins"] : new List<object>();
            if (!(skinsRaw is List<object> skinsList))
                return Fail("SKIN_BAD_SHAPE", "skins must be an array of { id, charId, name, art } entries (one entry per outfit)");
            var skinEntries = new List<object>();
            var skinIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < skinsList.Count; i++)
            {
                var where = "skins[" + i + "]";
                if (!IsPlainObj(skinsList[i])) return Fail("SKIN_BAD_SHAPE", where + " must be an object");
                var entry = (Dictionary<string, object>)skinsList[i];
                foreach (var key in entry.Keys)
                    if (!WorkshopDecls.SKIN_FIELDS.Contains(key))
                        return Fail("SKIN_UNKNOWN_FIELD", where + ": \"" + key + "\" is not a declared field (" + string.Join(", ", WorkshopDecls.SKIN_FIELDS) + ")");
                if (!(Get(entry, "id") is string sid) || !WorkshopDecls.SKIN_ID_RE.IsMatch(sid))
                    return Fail("SKIN_BAD_ID", where + ".id must be a short id matching /" + WorkshopDecls.SKIN_ID_RE + "/ (letters/digits/underscore/dash, ≤32)");
                if (!skinIds.Add(sid))
                    return Fail("SKIN_DUPLICATE_ID", where + ".id \"" + sid + "\" appears twice — one id per outfit");
                if (!(Get(entry, "charId") is string charId) || !WorkshopExtras.RECORD_ID_RE.IsMatch(charId))
                    return Fail("SKIN_BAD_CHAR_ID", where + ".charId must name the official operator this outfit belongs to (an existing charId)");
                if (!(Get(entry, "name") is string name) || JsTrim(name).Length == 0)
                    return Fail("SKIN_BAD_SHAPE", where + ".name must be a non-empty string (the player sees it in the picker)");
                foreach (var opt in new[] { "series", "desc" })
                {
                    if (!entry.ContainsKey(opt)) continue;
                    if (!(entry[opt] is string ov) || JsTrim(ov).Length == 0)
                        return Fail("SKIN_BAD_SHAPE", where + "." + opt + " must be a non-empty string when present");
                }
                object artOut = null;
                if (entry.ContainsKey("art"))
                {
                    if (!IsPlainObj(entry["art"])) return Fail("SKIN_BAD_SHAPE", where + ".art must be an object shaped like art.chars");
                    var parsed = WorkshopParsers.ParseArtEntry(entry["art"], where + ".art",
                        (Dictionary<string, object>)WorkshopDecls.ART_TABLES["chars"]);
                    if (parsed["error"] != null) return Fail((string)parsed["error"], (string)parsed["detail"]);
                    var pe = (Dictionary<string, object>)parsed["entry"];
                    if (pe.Count == 0) return Fail("SKIN_BAD_SHAPE", where + ".art is empty — an outfit must bring at least one of avatar / portrait / spine");
                    artOut = pe;
                }
                Dictionary<string, object> voicesOut = null;
                if (entry.ContainsKey("voices"))
                {
                    if (!IsPlainObj(entry["voices"])) return Fail("SKIN_BAD_SHAPE", where + ".voices must be { \"<slot>\": [\"<path>\"] }");
                    voicesOut = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var vkv in (Dictionary<string, object>)entry["voices"])
                    {
                        if (!(vkv.Value is List<object> vlist) || vlist.Count == 0)
                            return Fail("SKIN_BAD_SHAPE", where + ".voices[\"" + vkv.Key + "\"] must be a non-empty array of paths");
                        foreach (var p in vlist)
                            if (!WorkshopPaths.IsSafeAssetPath(p))
                                return Fail("SKIN_PATH_UNSAFE", where + ".voices[\"" + vkv.Key + "\"]: \"" + Str(p) + "\" must be a relative path inside assets/");
                        voicesOut[vkv.Key] = new List<object>(vlist);
                    }
                }
                object sfxOut = null;
                if (entry.ContainsKey("sfx"))
                {
                    if (!IsPlainObj(entry["sfx"])) return Fail("SKIN_BAD_SHAPE", where + ".sfx must be an object shaped like art.units' sfx entry");
                    var parsed = WorkshopParsers.ParseArtEntry(entry["sfx"], where + ".sfx",
                        (Dictionary<string, object>)WorkshopDecls.ART_TABLES["sfxUnits"]);
                    if (parsed["error"] != null) return Fail((string)parsed["error"], (string)parsed["detail"]);
                    var pe = (Dictionary<string, object>)parsed["entry"];
                    if (pe.Count == 0) return Fail("SKIN_BAD_SHAPE", where + ".sfx is empty — an outfit that declares sounds must bring at least one");
                    sfxOut = pe;
                }
                var cleanSkin = new Dictionary<string, object>(StringComparer.Ordinal)
                    { ["id"] = sid, ["charId"] = charId, ["name"] = name };
                if (entry.ContainsKey("series")) cleanSkin["series"] = entry["series"];
                if (entry.ContainsKey("desc")) cleanSkin["desc"] = entry["desc"];
                if (artOut != null) cleanSkin["art"] = artOut;
                if (voicesOut != null) cleanSkin["voices"] = voicesOut;
                if (sfxOut != null) cleanSkin["sfx"] = sfxOut;
                skinEntries.Add(cleanSkin);
            }

            // support
            var supportRaw = raw.ContainsKey("support") ? raw["support"] : new List<object>();
            if (!(supportRaw is List<object> supportList))
                return Fail("SUPPORT_BAD_SHAPE", "support must be an array of operator ids this pack adds, e.g. [\"chess_char_ws_my_op_a\"]");
            var supportIds = new List<object>();
            foreach (var idv in supportList)
            {
                if (!(idv is string sv) || !WorkshopExtras.RECORD_ID_RE.IsMatch(sv))
                    return Fail("SUPPORT_BAD_ID", "\"" + Str(idv) + "\" is not a valid operator id");
                if (!supportIds.Contains(sv)) supportIds.Add(sv);
            }

            // operators
            var operatorsRaw = raw.ContainsKey("operators") ? raw["operators"] : new Dictionary<string, object>(StringComparer.Ordinal);
            var opsParsed = WorkshopParsers.ParseOperatorsDecl(operatorsRaw);
            if (!(opsParsed["ok"] is bool opok && opok)) return opsParsed;
            var orderedOperators = (Dictionary<string, object>)opsParsed["decl"];

            // playtest
            var playtestRaw = raw.ContainsKey("playtest") ? raw["playtest"] : new Dictionary<string, object>(StringComparer.Ordinal);
            if (!IsPlainObj(playtestRaw))
                return Fail("PLAYTEST_BAD_SHAPE", "playtest must be an object: { \"directToHand\": [\"<chessId>\", …] }");
            var directToHand = new List<object>();
            if (((Dictionary<string, object>)playtestRaw).ContainsKey("directToHand"))
            {
                if (!(((Dictionary<string, object>)playtestRaw)["directToHand"] is List<object> dth))
                    return Fail("PLAYTEST_BAD_SHAPE", "playtest.directToHand must be an array of chess ids this pack ships (or declares in overrides)");
                foreach (var idv in dth)
                {
                    if (!(idv is string sv) || !WorkshopExtras.RECORD_ID_RE.IsMatch(sv))
                        return Fail("PLAYTEST_BAD_SHAPE", "playtest.directToHand: \"" + Str(idv) + "\" is not a valid chess id");
                    if (!directToHand.Contains(sv)) directToHand.Add(sv);
                }
                directToHand = directToHand.OrderBy(x => (string)x, StringComparer.Ordinal).ToList();
            }

            if (raw.ContainsKey("stripDiyOverlaps") && !(raw["stripDiyOverlaps"] is bool))
                return Fail("STRIP_DIY_BAD_SHAPE", "\"stripDiyOverlaps\" must be true or false (may this pack remove its own operators from the 自选 pool?)");

            // 四组中间层 + i18n/notices/合同/forms/fx/…
            var assetsParsed = raw.ContainsKey("assets") ? WorkshopPaths.ParseAssetsDecl(raw["assets"]) : null;
            if (assetsParsed != null && !(assetsParsed["ok"] is bool aph && aph)) return assetsParsed;
            if (assetsParsed != null && IsPlainObj(assetsParsed["decl"])
                && ((Dictionary<string, object>)assetsParsed["decl"]).ContainsKey("mirrors") && license == null)
                return Fail("ASSETS_MIRROR_NEEDS_LICENSE", "assets.mirrors makes this pack the redistributor of its own container, so pack.json must declare a license (e.g. \"CC0-1.0\", \"CC-BY-4.0\", or \"see assets/LICENSE.txt\")");
            var clientParsed = raw.ContainsKey("client") ? WorkshopClient.ParseClientDecl(raw["client"]) : null;
            if (clientParsed != null && !(clientParsed["ok"] is bool cph && cph)) return clientParsed;
            var serverParsed = raw.ContainsKey("server") ? WorkshopServer.ParseServerDecl(raw["server"]) : null;
            if (serverParsed != null && !(serverParsed["ok"] is bool sph && sph)) return serverParsed;
            if (serverParsed != null)
            {
                var panelChannels = new HashSet<string>(StringComparer.Ordinal);
                if (clientParsed != null)
                {
                    var cdecl = (Dictionary<string, object>)clientParsed["decl"];
                    var panelsAll = new List<object>();
                    panelsAll.AddRange(Get(cdecl, "panels") as List<object> ?? new List<object>());
                    if (cdecl.ContainsKey("screens")) panelsAll.AddRange(Get(cdecl, "screens") as List<object> ?? new List<object>());
                    foreach (var panel in panelsAll)
                        foreach (var ch in Get(panel, "messages") as List<object> ?? new List<object>())
                            if (ch is string chs) panelChannels.Add(chs);
                }
                foreach (var m in Get(serverParsed["decl"], "modules") as List<object> ?? new List<object>())
                {
                    foreach (var ch in Get(m, "channels") as List<object> ?? new List<object>())
                    {
                        if (ch is string chs && !panelChannels.Contains(chs))
                            return Fail("MODULES_UNKNOWN_CHANNEL", "server.modules[\"" + Tpl(Get(m, "id")) + "\"].channels: \"" + chs
                                + "\" is not declared by any of this pack's client.panels[].messages or client.screens[].messages — the engine only lets a pack send declared channels, so this one could never arrive (add it to a panel or screen \"messages\", or drop it here)");
                    }
                }
            }
            var routesParsed = raw.ContainsKey("routes") ? WorkshopParsers.ParseRoutesDecl(raw["routes"]) : null;
            if (routesParsed != null && !(routesParsed["ok"] is bool rph && rph)) return routesParsed;
            var i18nParsed = raw.ContainsKey("i18n") ? WorkshopParsers.ParseI18nDecl(raw["i18n"]) : null;
            if (i18nParsed != null && !(i18nParsed["ok"] is bool iph && iph)) return i18nParsed;
            var noticesParsed = raw.ContainsKey("notices") ? WorkshopParsers.ParseNoticesDecl(raw["notices"]) : null;
            if (noticesParsed != null && !(noticesParsed["ok"] is bool nph && nph)) return noticesParsed;
            var depsParsed = raw.ContainsKey("dependencies") ? WorkshopParsers.ParseModRefsDecl(raw["dependencies"], "dependencies") : null;
            if (depsParsed != null && !(depsParsed["ok"] is bool dph && dph)) return depsParsed;
            var conflictsParsed = raw.ContainsKey("conflicts") ? WorkshopParsers.ParseModRefsDecl(raw["conflicts"], "conflicts") : null;
            if (conflictsParsed != null && !(conflictsParsed["ok"] is bool cfph && cfph)) return conflictsParsed;
            var formsParsed = raw.ContainsKey("forms") ? WorkshopParsers.ParseFormsDecl(raw["forms"]) : null;
            if (formsParsed != null && !(formsParsed["ok"] is bool fph && fph)) return formsParsed;
            if (formsParsed != null)
            {
                var dead = WorkshopExtras.FormNextDeadLink(formsParsed["decl"]);
                if (dead != null)
                    return Fail("FORMS_NEXT_UNKNOWN", "forms." + Tpl(Get(dead, "table")) + "[\"" + Tpl(Get(dead, "id")) + "\"]." + Tpl(Get(dead, "kind"))
                        + ".next points at \"" + Tpl(Get(dead, "next")) + "\", which is not a form of \"" + Tpl(Get(dead, "id"))
                        + "\" (declare it in this pack, or name a first-party form of that spine) — the renderer would fall through on that link");
            }
            var fxParsed = raw.ContainsKey("fx") ? WorkshopParsers.ParseFxDecl(raw["fx"]) : null;
            if (fxParsed != null && !(fxParsed["ok"] is bool xph && xph)) return fxParsed;
            var matchKindsParsed = raw.ContainsKey("matchKinds") ? WorkshopParsers.ParseMatchKindsDecl(raw["matchKinds"]) : null;
            if (matchKindsParsed != null && !(matchKindsParsed["ok"] is bool mph && mph)) return matchKindsParsed;
            var enabledParsed = raw.ContainsKey("enabled") ? Enabled.ParseEnabledDecl(raw["enabled"]) : null;
            if (enabledParsed != null && !(enabledParsed["ok"] is bool eph && eph)) return enabledParsed;
            var callBudgetParsed = raw.ContainsKey("callBudget") ? CallBudgetDecl.ParseCallBudgetDecl(raw["callBudget"]) : null;
            if (callBudgetParsed != null && !(callBudgetParsed["ok"] is bool cbph && cbph)) return callBudgetParsed;

            // target / Stardust
            object target = raw.ContainsKey("target") ? raw["target"] : "forge";
            if (!WorkshopDecls.PACK_TARGETS.Contains(target))
                return Fail("PACK_TARGET_UNKNOWN", "target: " + (raw.ContainsKey("target") ? RecordDiff.Stringify(raw["target"]) : "undefined")
                    + " is not one of " + string.Join(" / ", WorkshopDecls.PACK_TARGETS));
            Dictionary<string, object> starProfile = null;
            if (Equals(target, "stardust"))
            {
                if (!Equals(Get(raw, "type"), "mod"))
                    return Fail("STARDUST_TARGET_BAD_TYPE", "target \"stardust\" needs \"type\": \"mod\" (got "
                        + (raw.ContainsKey("type") ? RecordDiff.Stringify(raw["type"]) : "null") + ") — it is the type the Stardust host loads");
                var caps = raw.ContainsKey("capabilities") ? raw["capabilities"] : new List<object>();
                if (!(caps is List<object> capList) || capList.Any(c => !(c is string css) || !STARD_CAP_RE.IsMatch(css)))
                    return Fail("STARDUST_TARGET_BAD_CAPABILITIES", "capabilities must be a list of capability ids (lowercase first, then letters/digits/._-)");
                starProfile = KitShared.M("capabilities", capList.Distinct().OrderBy(x => (string)x, StringComparer.Ordinal).ToList());
            }

            var declared = new List<object[]>();
            if (assetsParsed != null) declared.Add(new object[] { "assets", assetsParsed["decl"] });
            if (clientParsed != null) declared.Add(new object[] { "client", clientParsed["decl"] });
            if (serverParsed != null) declared.Add(new object[] { "server", serverParsed["decl"] });
            if (routesParsed != null) declared.Add(new object[] { "routes", routesParsed["decl"] });
            if (i18nParsed != null) declared.Add(new object[] { "i18n", i18nParsed["decl"] });
            if (noticesParsed != null) declared.Add(new object[] { "notices", noticesParsed["decl"] });
            if (depsParsed != null) declared.Add(new object[] { "dependencies", depsParsed["decl"] });
            if (conflictsParsed != null) declared.Add(new object[] { "conflicts", conflictsParsed["decl"] });
            if (formsParsed != null) declared.Add(new object[] { "forms", formsParsed["decl"] });
            if (fxParsed != null) declared.Add(new object[] { "fx", fxParsed["decl"] });
            if (enabledParsed != null && Equals(enabledParsed["value"], false)) declared.Add(new object[] { "enabled", false });

            Func<object, bool> contributes = v => v is List<object> l ? l.Count > 0 : IsPlainObj(v) && ((Dictionary<string, object>)v).Count > 0;
            Func<object[], bool> contributesDecl = pair =>
            {
                var name = (string)pair[0];
                var v = pair[1];
                if (name == "fx")
                {
                    var phases = Get(v, "silentPhases") as List<object>;
                    return (phases != null && phases.Count > 0) || Json.Truthy(Get(v, "manifest"));
                }
                return contributes(v);
            };

            if (!Equals(target, "stardust") && content.Count == 0 && voiceLines.Count == 0 && orderedLangLines.Count == 0
                && bondIconFiles.Count == 0 && itemIconFiles.Count == 0 && artEntries.Count == 0
                && skinEntries.Count == 0 && orderedOperators.Count == 0 && !declared.Any(contributesDecl))
            {
                var notContributions = new[] { "support", "playtest", "stripDiyOverlaps", "dependencies", "conflicts", "callBudget", "matchKinds" }
                    .Where(n => raw.ContainsKey(n)).ToList();
                var names = new List<string>();
                foreach (var x in WorkshopExtras.WORKSHOP_CONTENT_FILES) names.Add((string)x);
                names.AddRange(new[]
                {
                    "voices", "voiceLangs", "bondIcons", "itemIcons", "art", "skins", "operators",
                    "assets", "client", "server.preDispatch", "server.meta", "server.battle", "server.room", "server.modules",
                    "server.transport", "routes", "i18n", "notices", "forms", "fx",
                });
                var alsoNot = notContributions.Count > 0
                    ? " (note: " + string.Join(" and ", notContributions.Select(n => "\"" + n + "\"")) + " "
                        + (notContributions.Count == 1 ? "is" : "are") + " NOT a contribution — a pack that declares "
                        + (notContributions.Count == 1 ? "it" : "them") + " alone brings nothing into a match)"
                    : "";
                return Fail("EMPTY_PACK", "content must name at least one of: " + string.Join(", ", WorkshopExtras.WORKSHOP_CONTENT_FILES)
                    + " — or the pack must declare "
                    + string.Join(" / ", names.Where(n => !WorkshopExtras.WORKSHOP_CONTENT_FILES.Contains(n))) + alsoNot);
            }

            // 版本声明
            (string s, Dictionary<string, object> bad) DeclaredString(string key, object v, string code)
            {
                if (!raw.ContainsKey(key) || v == null) return (null, null);
                if (v is string sv) return (StrField(sv, 60), null);
                return (null, Fail(code, "\"" + key + "\" must be a string (a version range such as \">=1 <2\" or \"1.x\"), got "
                    + (v is List<object> ? "an array" : JsTypeof(v)) + " — a non-string declaration would be read as \"not declared\""));
            }
            var apiDecl = DeclaredString("api", Get(raw, "api"), "BAD_API_TYPE");
            if (apiDecl.bad != null) return apiDecl.bad;
            var gameDecl = DeclaredString("game", Get(raw, "game"), "BAD_GAME_TYPE");
            if (gameDecl.bad != null) return gameDecl.bad;
            var gameVersionDecl = DeclaredString("gameVersion", Get(raw, "gameVersion"), "BAD_GAME_TYPE");
            if (gameVersionDecl.bad != null) return gameVersionDecl.bad;
            var api = apiDecl.s;
            if (api != null && !Manifests.IsVersionRange(api))
                return Fail("BAD_API_RANGE", "\"api\": \"" + api + "\" is not a version range (\">=1 <2\", \"1.x\" …)");
            if (api != null && !Manifests.AppVersionMatches(api, MOD_API_VERSION + ".0.0"))
                return Fail("MOD_API_INCOMPATIBLE", "this pack declares \"api\": \"" + api + "\", which excludes the installed mod API "
                    + MOD_API_VERSION + " (DESIGN §28.5: write the range this pack was written against, or drop the field)");
            var game = gameDecl.s ?? gameVersionDecl.s;
            if (game != null && !Manifests.IsVersionRange(game))
                return Fail("BAD_GAME_RANGE", "\"game\": \"" + game + "\" is not a version range (\">=0.2.0\", \"0.2.x\" …)");
            string layer = null;
            if (raw.ContainsKey("layer") && raw["layer"] != null)
            {
                layer = JsTrim(Tpl(raw["layer"])).ToUpperInvariant();
                if (Array.IndexOf(ModIdentity.MOD_LAYERS, layer) < 0)
                    return Fail("BAD_LAYER", "\"layer\": \"" + Tpl(raw["layer"]) + "\" is not one of " + string.Join(" / ", ModIdentity.MOD_LAYERS));
            }
            if (raw.ContainsKey("combat") && !(raw["combat"] is bool))
                return Fail("BAD_COMBAT", "\"combat\" must be true or false (may this pack change a battle result?)");

            if (matchKindsParsed != null)
            {
                var modules = serverParsed != null ? Get(serverParsed["decl"], "modules") as List<object> ?? new List<object>() : new List<object>();
                var hasWrapper = modules.Any(m => (Get(m, "uses") as List<object> ?? new List<object>()).Contains("matchClass"));
                if (!hasWrapper)
                    return Fail("MATCHKINDS_NEED_MATCH_CLASS", "pack.json.matchKinds has no executor: only a server module whose uses includes \"matchClass\" can replace the match (server/index.js wraps MatchClass with it), so this pack must either mount one or drop the kind declarations — a kind nothing reads is the silent failure this layer keeps refusing");
            }
            bool combatTrue = raw.ContainsKey("combat") && Equals(raw["combat"], true);
            var serverDecl = serverParsed?["decl"] as Dictionary<string, object>;
            if (serverDecl != null && serverDecl.ContainsKey("meta") && !combatTrue)
                return Fail("META_NEEDS_COMBAT", "server.meta changes match results, so this pack must declare \"combat\": true — that is what puts it into the room digest gate and the golden corpus (DESIGN §29); a pack that cannot state that must not ship server-side match logic");
            if (serverDecl != null && serverDecl.ContainsKey("battle") && !combatTrue)
                return Fail("BATTLE_NEEDS_COMBAT", "server.battle runs inside every battle and can change its result, so this pack must declare \"combat\": true — that is what puts it into the room digest gate and the golden corpus (DESIGN §28.17); a pack that cannot state that must not ship battle logic");
            if (serverDecl != null && serverDecl.ContainsKey("modules") && !combatTrue)
            {
                var modules = Get(serverDecl, "modules") as List<object> ?? new List<object>();
                if (modules.Any(m => (Get(m, "uses") as List<object> ?? new List<object>()).Contains("matchClass")))
                    return Fail("MODULES_NEED_COMBAT", "a server module whose uses includes \"matchClass\" wraps the match itself, so this pack must declare \"combat\": true — that is what puts it into the room digest gate and the golden corpus (DESIGN §28.14); a module that only mounts boot / shutdown / healthz does not need it");
            }
            if (serverDecl != null)
            {
                var holdDecl = Get(Get(serverDecl, "room"), "hold") is bool hb && hb;
                if (holdDecl && !combatTrue)
                    return Fail("ROOM_HOLD_NEEDS_COMBAT", "server.room.hold lets this pack keep an emptied room alive, which decides whether a running match is reclaimed at all, so the pack must declare \"combat\": true — that is what puts it into the room digest gate and the golden corpus (DESIGN §28.57)");
                var lanePrefix = "/mod-ws/" + id;
                var modules = Get(serverDecl, "modules") as List<object> ?? new List<object>();
                foreach (var m in modules)
                {
                    if (!IsPlainObj(Get(m, "lane"))) continue;
                    var p = Get(Get(m, "lane"), "path") as string;
                    if (p != lanePrefix && !(p ?? "").StartsWith(lanePrefix + "/", StringComparison.Ordinal))
                        return Fail("MODULES_LANE_BAD_NAMESPACE", "server.modules[\"" + Tpl(Get(m, "id")) + "\"].lane.path \"" + Tpl(p)
                            + "\" must live under this pack's own namespace \"" + lanePrefix + "\" (one path per lane, the table is process-wide and exact-match — squatting outside your namespace would let this pack shadow another pack's or the engine's endpoint)");
                }
            }

            var pack = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id,
                ["name"] = raw.ContainsKey("name") && raw["name"] is string nm && nm.Length > 0 ? nm : id,
                ["version"] = raw.ContainsKey("version") && raw["version"] is string ver && ver.Length > 0 ? ver : "0.0.0",
                ["author"] = raw.ContainsKey("author") && raw["author"] is string au && au.Length > 0 ? au : null,
                ["license"] = license,
                ["hasAssets"] = hasAssets,
                ["description"] = raw.ContainsKey("description") && raw["description"] is string de && de.Length > 0 ? de : null,
                ["gameVersion"] = raw.ContainsKey("gameVersion") && raw["gameVersion"] is string gv && gv.Length > 0 ? gv : null,
                ["api"] = api,
                ["game"] = game,
                ["layer"] = layer,
                ["combat"] = raw.ContainsKey("combat") && raw["combat"] is bool cb ? cb : null,
                ["content"] = content,
                ["overrides"] = overrides,
                ["voices"] = voiceLines,
                ["voiceLangs"] = orderedLangLines,
            };
            if (orderedVoiceCdn.Count > 0) pack["voiceCdn"] = orderedVoiceCdn;
            pack["bondIcons"] = bondIconFiles;
            pack["itemIcons"] = itemIconFiles;
            pack["art"] = artEntries;
            if (skinEntries.Count > 0) pack["skins"] = skinEntries;
            pack["support"] = supportIds;
            pack["operators"] = orderedOperators;
            pack["playtest"] = KitShared.M("directToHand", directToHand);
            if (raw.ContainsKey("stripDiyOverlaps") && Equals(raw["stripDiyOverlaps"], true)) pack["stripDiyOverlaps"] = true;
            if (callBudgetParsed != null) pack["callBudget"] = callBudgetParsed["decl"];
            if (matchKindsParsed != null) pack["matchKinds"] = matchKindsParsed["decl"];
            foreach (var pair in declared) pack[(string)pair[0]] = pair[1];
            if (raw.ContainsKey("target")) pack["target"] = target;
            if (starProfile != null)
            {
                pack["type"] = "mod";
                pack["capabilities"] = starProfile["capabilities"];
            }
            return KitShared.M("ok", true, "pack", pack);
        }

        static bool Unsafe(string p)
            => p.StartsWith("/", StringComparison.Ordinal) || p.Contains("\\")
               || p.Split('/').Any(seg => seg == ".." || seg == ".")
               || Regex.IsMatch(p, "^[A-Za-z]:");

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
