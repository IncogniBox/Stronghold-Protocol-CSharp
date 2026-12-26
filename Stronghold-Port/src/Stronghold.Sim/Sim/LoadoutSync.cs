// Stronghold.Sim / LoadoutSync.cs
//
// 逐行移植自 public/js/ui/loadoutSync.js（0.4）的读入口（DESIGN §35.23 的按干员设置）：
//   · `canSendSettings`：这一页现在能不能把设置发给服务器（页面内容集在载入、房间内容未就位都不发）；
//   · `importedEntries` / `importedNotOwned`：导入 payload（v2 的 byChar / notOwnedChars，v1 的 chess id）
//     换成当前数据的 chess id 视图；
//   · `ownChessOf`：v1 的 id 是不是这个干员在默认数据里的正身棋子（隐藏的可丢弃棋子不算）。
// store 接线（refreshViews / migrateSettings / installPrefSync）留在宿主。0.3.1 的档位面
//（LOADOUT_CLIENT_PHASES / setPrepLoadout / prepLoadoutAllowed / loadoutLockPhases）在 0.4 已删：
// 运行时只认房间规则 `prepLoadout`（见 MatchPlatformFlow）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class LoadoutSync
    {
        static object Get(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>`ownChessOf(map)`：v1 的 id 是这位干员在默认数据里的正身棋子。</summary>
        public static Func<string, bool> OwnChessOf(Dictionary<string, string> toChar, Dictionary<string, string> toChess)
            => id => !string.IsNullOrEmpty(id) && toChar != null && toChess != null
                && toChar.TryGetValue(id, out var c) && toChess.TryGetValue(c, out var back) && back == id;

        /// <summary>`needsContent(room)`：房间有玩法插件，或是另一个官方版本。</summary>
        public static bool NeedsContent(object room)
        {
            if (!(room is Dictionary<string, object> r)) return false;
            object content = Get(r, "content");
            bool modded = Json.Truthy(content) && Get(content, "vanilla") is bool v && !v;
            return modded || Get(r, "version") is string;
        }

        /// <summary>`serverDefaultVersion(s)`：welcome.versions 里标了 default 的那条，否则默认版本。</summary>
        public static string ServerDefaultVersion(object state, string defaultVersion)
        {
            if (!(Get(state, "versions") is List<object> list)) return defaultVersion;
            foreach (var e in list)
                if (Json.Truthy(Get(e, "default")) && Get(e, "id") is string id && id.Length > 0) return id;
            return defaultVersion;
        }

        /// <summary>`canSendSettings`：这一页现在能不能发设置。</summary>
        public static bool CanSendSettings(object appState, object content, Func<string> contentId, string defaultVersion)
        {
            bool hasContent = content != null;
            string status = Get(content, "status") as string;
            if (hasContent && status == "loading") return false;
            string cs = Get(content, "cs") as string;
            string cid = contentId != null ? contentId() : null;
            object room = Get(appState, "room");
            if (Json.Truthy(room) && NeedsContent(room))
            {
                if (!hasContent || status != "ready") return false;
                if (cs != (Get(Get(room, "content"), "cs") as string)) return false;
                return cid == cs;
            }
            if (!Json.Truthy(room))
            {
                // 服务器的默认是另一个版本时，局外设置按那个版本的数据校验。
                string def = ServerDefaultVersion(appState, defaultVersion);
                if (def != defaultVersion)
                {
                    object entry = null;
                    if (Get(appState, "versions") is List<object> list)
                        foreach (var e in list)
                            if (Get(e, "id") as string == def) { entry = e; break; }
                    if (entry == null || !hasContent || status != "ready") return false;
                    if (Get(content, "kind") as string != "version") return false;
                    if (Get(content, "version") as string != def) return false;
                    if (cs != (Get(entry, "cs") as string)) return false;
                    return cid == cs;
                }
            }
            return cid == null;
        }

        /// <summary>`importedEntries`：导入的选择（v2 byChar / v1 entries）换成当前数据的 chess id 视图。</summary>
        public static object ImportedEntries(object parsed,
            (Dictionary<string, string> toChar, Dictionary<string, string> toChess)? shown,
            (Dictionary<string, string> toChar, Dictionary<string, string> toChess)? def,
            string version, string defaultVersion)
        {
            object byChar = Get(parsed, "byChar");
            if (Json.Truthy(byChar))
                return shown != null
                    ? LoadoutModel.EntriesView(byChar, shown.Value.toChess)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
            object entries = Get(parsed, "entries") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (shown == null || def == null || version == defaultVersion) return entries;
            var d = def.Value;
            var mapped = LoadoutModel.EntriesToChar(entries,
                id => id != null && d.toChar.TryGetValue(id, out var c) ? c : null,
                OwnChessOf(d.toChar, d.toChess));
            return LoadoutModel.EntriesView(mapped, shown.Value.toChess);
        }

        /// <summary>`importedNotOwned`：导入的未持有清单（v2 notOwnedChars / v1 notOwned）换成当前数据的视图。</summary>
        public static object ImportedNotOwned(object parsed,
            (Dictionary<string, string> toChar, Dictionary<string, string> toChess)? shown,
            (Dictionary<string, string> toChar, Dictionary<string, string> toChess)? def,
            string version, string defaultVersion)
        {
            object chars = Get(parsed, "notOwnedChars");
            if (Json.Truthy(chars))
                return shown != null
                    ? (object)OwnershipModel.NotOwnedView(chars,
                        id => id != null && shown.Value.toChess.TryGetValue(id, out var c) ? c : null)
                    : new List<object>();
            var list = Get(parsed, "notOwned") as List<object> ?? new List<object>();
            List<object> filtered = list;
            if (def != null)
            {
                var d = def.Value;
                var own = OwnChessOf(d.toChar, d.toChess);
                // v1 里隐藏的可丢弃棋子（第二期上半的可见棋子）不算标记。
                filtered = list.Where(id => !(id is string s) || !d.toChar.ContainsKey(s) || own(s)).ToList();
            }
            if (shown == null || def == null || version == defaultVersion) return filtered;
            var mapped = filtered.OfType<string>()
                .Select(id => def.Value.toChar.TryGetValue(id, out var c) ? c : null)
                .Where(c => !string.IsNullOrEmpty(c)).Cast<object>().ToList();
            return OwnershipModel.NotOwnedView(mapped,
                id => id != null && shown.Value.toChess.TryGetValue(id, out var c) ? c : null);
        }
    }
}
