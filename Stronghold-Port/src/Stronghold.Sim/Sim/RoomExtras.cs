// Stronghold.Sim / RoomExtras.cs
//
// 逐行移植自 screens/title.js 与 screens/room.js 的小纯逻辑：进入会话（改名 / 标记已进入 / 通知网络）、
// 在 assets.json 里找 UI 图、邀请链接、以及「房主能不能改房间插件」。副作用由宿主注入。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class RoomExtras
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        static bool StrictEq(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is string sa) return b is string sb && string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is double da) return b is double db && da == db;
            if (a is bool ba) return b is bool bb && ba == bb;
            return ReferenceEquals(a, b);
        }

        /// <summary>
        /// 标题屏「进入」：名字洗不干净就不进；否则存名 → 标记已进入 → 更新 store → 告诉网络。
        /// </summary>
        public static bool EnterSession(object rawName, Action<string> saveName, Action<bool> setEntered,
            Action<string> updateStore, Action<string> netSetName)
        {
            string name = PlayerName.SanitizeName(rawName);
            if (name.Length == 0) return false;
            saveName?.Invoke(name);
            setEntered?.Invoke(true);
            updateStore?.Invoke(name);
            netSetName?.Invoke(name);
            return true;
        }

        static string AsUrl(object v)
        {
            if (v is string s) return s;
            if (v is Dictionary<string, object> d)
            {
                foreach (var key in new[] { "url", "path", "src" })
                {
                    object u = Get(d, key);
                    if (Truthy(u)) return DataUtils.JsString(u);
                }
            }
            return null;
        }

        static bool AssetMatch(string url, string name)
        {
            if (url == null || !url.Contains("/ui/", StringComparison.Ordinal)) return false;
            int at = url.LastIndexOf('/');
            string last = at >= 0 ? url.Substring(at + 1) : url;
            return last.ToLowerInvariant().StartsWith(name.ToLowerInvariant(), StringComparison.Ordinal);
        }

        /// <summary>
        /// 在 data/assets.json 里找一张 UI 图（容忍几种形状）：先按 `ui[name]` 直查，再在 `ui` / `files`
        /// 数组里按文件名的 basename 前缀找。找不到 null。
        /// </summary>
        public static string FindUiAsset(object assets, IList<string> names)
        {
            if (!(assets is Dictionary<string, object> a) || names == null) return null;
            object ui = Get(a, "ui");
            if (ui is Dictionary<string, object> map)
            {
                foreach (var n in names)
                {
                    string u = AsUrl(Get(map, n));
                    if (!string.IsNullOrEmpty(u)) return u;
                }
            }
            var lists = new List<List<object>>();
            if (ui is List<object> uiList) lists.Add(uiList);
            if (Get(a, "files") is List<object> files) lists.Add(files);
            foreach (var list in lists)
            {
                foreach (var n in names)
                {
                    foreach (var v in list)
                    {
                        string u = AsUrl(v);
                        if (AssetMatch(u, n)) return u;
                    }
                }
            }
            return null;
        }

        /// <summary>JS 的 encodeURIComponent（EscapeDataString 会多转义 !'()*）。</summary>
        static string EncodeUriComponent(string s)
        {
            string enc = Uri.EscapeDataString(s);
            return enc.Replace("%21", "!").Replace("%27", "'").Replace("%28", "(")
                .Replace("%29", ")").Replace("%2A", "*");
        }

        /// <summary>邀请链接：`{origin}{pathname}?room=<code>`，联邦模式下再追 `&node=...`。</summary>
        public static string InviteLink(object origin, object pathname, object code, bool federation,
            Func<string> currentNode)
        {
            bool hasLoc = origin != null;
            string baseUrl = hasLoc ? DataUtils.JsString(origin) + DataUtils.JsString(pathname) : "";
            string c = code == null ? "null" : DataUtils.JsString(code);
            string link = baseUrl + "?room=" + EncodeUriComponent(c);
            if (federation) link += "&node=" + (currentNode?.Invoke() ?? "");
            return link;
        }

        /// <summary>房主在未开战、且没有真人已准备时可以改房间插件。</summary>
        public static bool CanEditRoomMods(Dictionary<string, object> room, object myId)
        {
            if (room == null || Truthy(Get(room, "inMatch"))) return false;
            object hostId = Get(room, "hostId");
            if (hostId == null || !StrictEq(hostId, myId)) return false;
            foreach (var s in RoomSeats.NormalizeSeats(room))
            {
                if (!(s is Dictionary<string, object> seat)) continue;
                if (Truthy(Get(seat, "isBot"))) continue;
                if (Equals(Get(seat, "ready"), true)) return false;
            }
            return true;
        }
    }
}
