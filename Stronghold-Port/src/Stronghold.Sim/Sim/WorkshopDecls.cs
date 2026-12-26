// Stronghold.Sim / WorkshopDecls.cs
//
// 逐行移植自原工程 shared/workshop.js 的声明表与记录合并：`pack.json` 每一个顶层键的闭集、各类声明字段的闭枚举与
// 上限、以及覆盖记录的字段级合并（`mergeRecord` / `unknownOverrideKeys` / `stripPackOperators`）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class WorkshopDecls
    {
        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static List<object> L(params string[] xs) => xs.Select(x => (object)x).ToList();

        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;
        static bool IsPlainObj(object v) => v is Dictionary<string, object>;

        // ---- pack.json 顶层键与目标 ----

        public static readonly Regex PACK_ID_RE = new Regex("^[A-Za-z0-9][A-Za-z0-9_-]{0,31}$", RegexOptions.CultureInvariant);

        public static readonly List<object> PACK_FIELDS = L(
            "id", "name", "version", "author", "license", "description", "gameVersion", "game", "api", "layer", "combat",
            "content", "overrides",
            "voices", "voiceLangs", "bondIcons", "itemIcons", "art", "skins", "support", "operators", "i18n",
            "forms", "fx",
            "notices",
            "playtest", "stripDiyOverlaps",
            "enabled",
            "callBudget",
            "variants",
            "behaviour",
            "assets", "client", "server", "routes",
            "matchKinds",
            "target",
            "dependencies", "conflicts");

        public static readonly List<object> PACK_TARGETS = L("forge", "stardust");

        public static readonly List<object> STARDUST_TARGET_FIELDS =
            L("type", "capabilities", "englishName", "authors", "app");

        public static readonly Dictionary<string, object> STARDUST_CAPABILITY_FIELDS = D(
            "announcements", L("announcements"));

        public static readonly Regex OVERRIDE_ENTRY_RE =
            new Regex("^([a-z]+):([A-Za-z0-9_\\-.:]{1,64})$", RegexOptions.CultureInvariant);

        // ---- 语音 CDN ----

        public static readonly List<object> VOICE_CDN_FIELDS = L("url", "sha256", "file");
        public static readonly List<object> VOICE_CDN_AUDIO_EXTS = L(".mp3", ".ogg", ".wav", ".m4a");

        public const string WORKSHOP_PANEL_PREFIX = "/workshop-panels/";

        // ---- assets ----

        public static readonly List<object> ASSETS_SERVER_POLICIES = L("serve", "cache-only");
        public static readonly List<object> ASSETS_VERIFY_ALGORITHMS = L("sha256");
        public static readonly List<object> ASSETS_MIRROR_FIELDS = L("id", "base", "sha256");
        public const int ASSETS_MIRROR_MAX = 4;
        public static readonly Regex ASSETS_MIRROR_ID_RE =
            new Regex("^[a-z][a-z0-9_-]{0,31}$", RegexOptions.CultureInvariant);

        // ---- client ----

        public static readonly List<object> CLIENT_PANEL_SLOTS = L(
            "root.overlays", "root.guide", "screen.game.aside", "screen.result.footer",
            "screen.game.shopCard", "screen.game.bondStrip", "screen.game.hud", "screen.game.overlay",
            "screen.loadout.detail", "screen.loadout.card", "screen.diy.card", "screen.room.aside",
            "screen.lobby.aside", "screen.room.chat", "screen.title.entry", "screen.stats.profile");

        public static readonly List<object> CLIENT_PANEL_REPEATABLE =
            L("screen.game.shopCard", "screen.diy.card");

        public static readonly List<object> CLIENT_WRAP_COMPONENTS = L(
            "game.bondStrip", "game.hud.topBar", "game.shopCard", "loadout.detail",
            "lobby.modPicker", "lobby.modManager", "room.modManager", "briefing.bonds", "briefing.banned",
            "sweep.bonds");

        public static readonly List<object> CLIENT_WRAP_MODES = L("wrap", "replace");

        public static readonly List<object> CLIENT_SCREEN_FIELDS =
            L("id", "route", "module", "order", "styles", "data", "messages");

        public static readonly List<object> CLIENT_SCREEN_ROUTES = L("title", "lobby", "room", "game");

        public static readonly List<object> CLIENT_PANEL_DATA_TABLES = L(
            "chess", "bonds", "items", "bands", "enemies", "bosses",
            "stages", "tokens", "choices", "config", "assets", "backups", "local", "notices");

        public static readonly List<object> CLIENT_REQUIRES = L("serviceWorker", "cacheStorage", "webCrypto");

        // ---- server ----

        public static readonly List<object> ROOM_FIELDS = L("module", "hold");

        public static readonly List<object> SERVER_MODULE_USES =
            L("boot", "shutdown", "matchClass", "healthz", "metrics", "route", "lane", "tickets");

        public const int MAX_SERVER_MODULES = 8;
        public const int MAX_SERVER_MODULE_CHANNELS = 8;

        public static readonly List<object> META_KEY_CLASSES =
            L("garrison", "band", "bond", "item", "choice", "effect", "global");

        public static readonly List<object> ROUTE_CACHE_POLICIES = L("no-cache", "no-store", "public");

        public static readonly List<object> SERVER_MEMBERS =
            L("preDispatch", "meta", "modules", "battle", "room", "transport");

        public static readonly List<object> TRANSPORT_FIELDS = L(
            "deflate", "threshold", "level", "memLevel", "concurrencyLimit",
            "serverNoContextTakeover", "clientNoContextTakeover", "serverMaxWindowBits", "clientMaxWindowBits");

        public static readonly Dictionary<string, object> TRANSPORT_BOUNDS = D(
            "threshold", new List<object> { 0.0, 1048576.0 },
            "level", new List<object> { 0.0, 9.0 },
            "memLevel", new List<object> { 1.0, 9.0 },
            "concurrencyLimit", new List<object> { 1.0, 1000.0 },
            "serverMaxWindowBits", new List<object> { 8.0, 15.0 },
            "clientMaxWindowBits", new List<object> { 8.0, 15.0 });

        // ---- matchKinds / skins ----

        public static readonly List<object> MATCH_KIND_FIELDS = L("id", "seats", "label");
        public static readonly Regex MATCH_KIND_ID_RE =
            new Regex("^[a-z][a-z0-9_-]{0,63}$", RegexOptions.CultureInvariant);
        public const int MAX_PACK_MATCH_KINDS = 4;
        public const int MATCH_KIND_SEATS_MAX = 12;

        public static readonly List<object> SKIN_FIELDS =
            L("id", "charId", "name", "series", "desc", "art", "voices", "sfx");
        public static readonly Regex SKIN_ID_RE =
            new Regex("^[A-Za-z0-9][A-Za-z0-9_-]{0,31}$", RegexOptions.CultureInvariant);

        // ---- art ----

        public static readonly Dictionary<string, object> ART_TABLES = D(
            "chars", D("urls", L("avatar", "avatarE2", "portrait", "portraitE2"), "strings", new List<object>(),
                "spine", "sides"),
            "enemies", D("urls", L("icon"), "strings", L("spineAliasOf"), "spine", "flat"),
            "tokens", D("urls", L("avatar", "portrait"), "strings", L("owner", "spineVariant"), "spine", "flat"),
            "skills", D("flat", true, "target", L("skills")),
            "profSub", D("flat", true, "target", L("prof", "sub")),
            "bonds", D("flat", true, "target", L("bonds")),
            "bands", D("flat", true, "target", L("bands")),
            "sfxUnits", D("flat", false, "target", L("audio", "sfx", "units"),
                "urls", L("attack", "hit", "skill", "die", "born"), "strings", new List<object>(),
                "maps", L("skills", "attacks", "hits"), "objects", L("mix", "attackMix", "hitMix")));

        // ---- 覆盖合并 ----

        public static readonly List<object> OVERRIDE_REPLACE_KEYS = L(
            "skill", "skills", "trait", "traitBase", "traitOverride", "modules",
            "rangeGrid", "attackRangeGrid", "assets", "diy", "bonds");

        public static readonly Dictionary<string, object> OVERRIDE_KEYED_LISTS = D(
            "talents", "index", "talentsBase", "index", "talentChanges", "talentIndex");

        public static readonly List<object> OVERRIDE_UNION_LISTS = L("members", "visibleMembers");

        /// <summary>覆盖记录：逐字段合并，数组与结构键整段替换（两张例外表见上）。</summary>
        public static object MergeRecord(object baseObj, object patch)
        {
            if (!IsPlainObj(baseObj) || !IsPlainObj(patch)) return patch;
            var b = (Dictionary<string, object>)baseObj;
            var p = (Dictionary<string, object>)patch;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in b) outp[kv.Key] = kv.Value;
            foreach (var kv in p)
            {
                var key = kv.Key;
                var value = kv.Value;
                if (OVERRIDE_KEYED_LISTS.TryGetValue(key, out var idKeyObj) && value is List<object> && Get(baseObj, key) is List<object>)
                {
                    outp[key] = MergeKeyedList((List<object>)Get(baseObj, key), (List<object>)value, (string)idKeyObj);
                    continue;
                }
                if (OVERRIDE_UNION_LISTS.Contains(key) && value is List<object> vl)
                {
                    var baseList = Get(baseObj, key) as List<object> ?? new List<object>();
                    outp[key] = UnionList(baseList, vl);
                    continue;
                }
                if (OVERRIDE_REPLACE_KEYS.Contains(key) || value is List<object>)
                {
                    outp[key] = value;
                    continue;
                }
                outp[key] = IsPlainObj(value) && IsPlainObj(Get(baseObj, key))
                    ? MergeRecord(Get(baseObj, key), value)
                    : value;
            }
            return outp;
        }

        /// <summary>`OVERRIDE_UNION_LISTS` 的合并体：base 在前、保持原序，patch 的新项按序追加，整体去重。</summary>
        static List<object> UnionList(List<object> baseList, List<object> patchList)
        {
            var outp = new List<object>();
            var seen = new HashSet<object>();
            foreach (var v in baseList.Concat(patchList))
            {
                if (seen.Add(v)) outp.Add(v);
            }
            return outp;
        }

        /// <summary>按身份键合并列表；任一侧键重复则整体退回「整段替换」。</summary>
        static List<object> MergeKeyedList(List<object> baseList, List<object> patchList, string idKey)
        {
            bool Dup(List<object> list)
            {
                var seen = new HashSet<double>();
                foreach (var entry in list)
                {
                    if (!IsPlainObj(entry)) continue;
                    var k = Get(entry, idKey);
                    if (!IsInt(k)) continue;
                    if (!seen.Add((double)k)) return true;
                }
                return false;
            }
            if (Dup(baseList) || Dup(patchList)) return patchList;

            var at = new Dictionary<double, int>();
            for (int i = 0; i < baseList.Count; i++)
            {
                var entry = baseList[i];
                if (!IsPlainObj(entry)) continue;
                var k = Get(entry, idKey);
                if (IsInt(k)) at[(double)k] = i;
            }
            var outList = new List<object>(baseList);
            var added = new List<object>();
            foreach (var entry in patchList)
            {
                var k = IsPlainObj(entry) ? Get(entry, idKey) : null;
                int idx;
                if (!IsInt(k) || !at.TryGetValue((double)k, out idx))
                {
                    added.Add(entry);
                    continue;
                }
                outList[idx] = MergeRecord(baseList[idx], entry);
            }
            outList.AddRange(added);
            return outList;
        }

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>patch 里 base 没有的键；base 不是对象时返回 null（没有可比的记录）。</summary>
        public static List<object> UnknownOverrideKeys(object baseObj, object patch)
        {
            if (!IsPlainObj(baseObj) || !IsPlainObj(patch)) return null;
            var b = (Dictionary<string, object>)baseObj;
            return ((Dictionary<string, object>)patch).Keys.Where(k => !b.ContainsKey(k)).Select(k => (object)k).ToList();
        }

        // ---- stripPackOperators ----

        /// <summary>
        /// 包把一名官方干员变成棋子时，他与自选池的重叠：逐条点名、可选摘除（本包声明 `stripDiyOverlaps` 或
        /// `behaviour: [{ switch: 'diyPoolOverlap', option: 'strip' }]`，或维护者总开关 `apply`）。
        /// </summary>
        public static Dictionary<string, object> StripPackOperators(object packs, Dictionary<string, object> data, bool apply = false)
        {
            var backups = IsPlainObj(Get(data, "backups")) ? (Dictionary<string, object>)Get(data, "backups")
                : new Dictionary<string, object>(StringComparer.Ordinal);
            var ownedPool = Get(Get(backups, "diy"), "ownedPool") as List<object> ?? new List<object>();
            var inPool = new HashSet<object>(ownedPool);
            var overlaps = new List<object>();
            var stripped = new List<object>();
            var declaredStripped = new List<object>();

            var list = (packs as List<object> ?? new List<object>())
                .Where(p => p is Dictionary<string, object> && Get(p, "id") is string sid && sid.Length > 0)
                .OrderBy(p => (string)Get(p, "id"), StringComparer.Ordinal)
                .ToList();
            foreach (var pack in list)
            {
                var packId = (string)Get(pack, "id");
                var optedIn = Get(pack, "stripDiyOverlaps") is bool b && b;
                var chessByChar = new Dictionary<string, string>(StringComparer.Ordinal);
                var chess = Get(Get(pack, "files"), "chess") as Dictionary<string, object>;
                if (chess != null)
                {
                    foreach (var kv in chess)
                    {
                        var rec = kv.Value;
                        var charId = IsPlainObj(rec) && Get(rec, "charId") is string cid && cid.Length > 0 ? cid : null;
                        if (charId != null && !chessByChar.ContainsKey(charId)) chessByChar[charId] = kv.Key;
                    }
                }
                var declared = Get(pack, "operators") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var charId in chessByChar.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
                {
                    var chessId = chessByChar[charId];
                    var inPoolBefore = inPool.Contains(charId);
                    var poolEntry = declared.ContainsKey(charId);
                    if (!inPoolBefore && !poolEntry) continue;
                    if (inPoolBefore) stripped.Add(charId);
                    var strips = optedIn;
                    var strip = inPoolBefore && (apply || strips);
                    if (inPoolBefore && strips) declaredStripped.Add(charId);
                    const string strippedTail = " Stripped from the pool (opt-in): the pool offers one fewer operator and the golden corpus moves with it";
                    const string keptTail = " Stripping him from the pool changes what the pool offers, so it is the maintainer's call — pass { apply: true } to do it, or let this pack declare behaviour \"diyPoolOverlap\": \"strip\" (see the loader report)";
                    const string declaredTail = " Stripped from the pool by this pack's OWN \"diyPoolOverlap\": \"strip\" declaration (pack.json behaviour): the pool offers one fewer operator and the golden corpus moves with it";
                    var tail = apply ? strippedTail : strips ? declaredTail : keptTail;
                    var note = inPoolBefore
                        ? "\"" + charId + "\" is in the 自选 pool (data/backups.json diy.ownedPool) AND this pack turns him into the chess piece \"" + chessId + "\" — he can be fielded twice, and the 自选 slot bypasses the piece's own bond." + tail
                        : "this pack puts \"" + charId + "\" into the 自选 pool through pack.json operators AND ships the chess piece \"" + chessId + "\" for the same operator — one operator with two ways in." + tail;
                    overlaps.Add(KitShared.M("pack", packId, "charId", charId, "inPoolBefore", inPoolBefore,
                        "poolEntry", poolEntry, "optedIn", optedIn, "entryFrom", chessId, "strip", strip, "note", note));
                }
            }
            var applied = false;
            if (IsPlainObj(Get(data, "backups")) && IsPlainObj(Get(backups, "diy")))
            {
                var drop = new HashSet<object>(apply ? stripped : declaredStripped);
                if (drop.Count > 0)
                {
                    var remaining = ownedPool.Where(id => !drop.Contains(id)).ToList();
                    if (remaining.Count != ownedPool.Count)
                    {
                        var newDiy = new Dictionary<string, object>(StringComparer.Ordinal);
                        foreach (var kv in (Dictionary<string, object>)Get(backups, "diy")) newDiy[kv.Key] = kv.Value;
                        newDiy["ownedPool"] = remaining;
                        var newBackups = new Dictionary<string, object>(StringComparer.Ordinal);
                        foreach (var kv in backups) newBackups[kv.Key] = kv.Value;
                        newBackups["diy"] = newDiy;
                        data["backups"] = newBackups;
                        applied = true;
                    }
                }
            }
            return KitShared.M("overlaps", overlaps, "stripped", stripped,
                "declaredStripped", declaredStripped, "applied", applied);
        }
    }
}
