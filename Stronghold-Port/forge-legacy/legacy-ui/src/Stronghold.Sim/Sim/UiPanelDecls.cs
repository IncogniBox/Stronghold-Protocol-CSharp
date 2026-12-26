// Stronghold.Sim / UiPanelDecls.cs
//
// 逐行移植自 public/js/ui/extensions.js 的**声明与门禁纯层**（DESIGN §28.8 / §28.13 / §28.19 的判据那一半）：
// 挂载点闭集、槽位选择器、宿主键、只读快照（含整屏快照的私钥剥离）、头像 / 昵称清洗、能力缺口、
// 门禁路径读取、挂载排序与面板 id 形状。注册点本体（加载模块 / 造 DOM / 订阅 store）不在这一层。
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class UiPanelDecls
    {
        /// <summary>挂载点闭集（与 shared/workshop.js CLIENT_PANEL_SLOTS 同一份）。</summary>
        public static List<object> MOD_PANEL_SLOTS => WorkshopDecls.CLIENT_PANEL_SLOTS;
        /// <summary>可重复宿主（每张商店卡 / 每张自选卡各一份）。</summary>
        public static List<object> MOD_PANEL_REPEATABLE => WorkshopDecls.CLIENT_PANEL_REPEATABLE;
        /// <summary>整屏可替换的路由闭枚举。</summary>
        public static List<object> MOD_SCREEN_ROUTES => WorkshopDecls.CLIENT_SCREEN_ROUTES;
        /// <summary>面板模块的服务前缀。</summary>
        public const string MOD_PANEL_PREFIX = WorkshopDecls.WORKSHOP_PANEL_PREFIX;
        /// <summary>包可以要求的三项浏览器能力。</summary>
        public static List<object> MOD_PANEL_REQUIRES => WorkshopDecls.CLIENT_REQUIRES;

        /// <summary>注册点**按需创建**容器的四个浮层宿主。</summary>
        public static readonly List<object> MOD_PANEL_CREATED = new List<object>
        {
            "root.overlays", "root.guide", "screen.game.aside", "screen.result.footer",
        };

        /// <summary>宿主容器告诉面板「你是哪一份」的属性名。</summary>
        public const string SLOT_KEY_ATTR = "data-mod-slot-key";

        /// <summary>面板偏好的容量上限（`ctx.session.setPref` / `getPref`）。</summary>
        public const int PREFS_MAX_KEY = 64;
        public const int PREFS_MAX_VALUE = 512;

        /// <summary>
        /// 面板能主动发的引擎消息闭枚举。**0.4 为空**：上游 `shared/plugins/ui.js` 的桥是只读的
        /// （「nothing here is a match intent」），任何像客户端意图的消息都被拒。
        /// 保留空表与 `PanelSessionSend` 的形状，宿主仍可按同一接口装配；将来的插件面再往里补条目。
        /// </summary>
        public static readonly List<object> PANEL_SEND_TYPES = new List<object>();

        /// <summary>面板能写的那一格设置（逐干员配音覆盖）接受的 id 形状。</summary>
        public static readonly Regex VOICE_CHAR_ID_RE =
            new Regex("^char_[A-Za-z0-9_]{1,64}$", RegexOptions.CultureInvariant);

        public const string CLIENT_SESSION_BAD_NAME = "CLIENT_SESSION_BAD_NAME";
        public const string CLIENT_SESSION_NAME_UNAVAILABLE = "CLIENT_SESSION_NAME_UNAVAILABLE";
        public const string CLIENT_CLOUD_UNAVAILABLE = "CLIENT_CLOUD_UNAVAILABLE";
        public const string CLIENT_SESSION_BAD_AVATAR = "CLIENT_SESSION_BAD_AVATAR";
        public const string CLIENT_SESSION_AVATAR_UNAVAILABLE = "CLIENT_SESSION_AVATAR_UNAVAILABLE";

        /// <summary>主题变量的名字（与 shared/workshop.js CLIENT_THEME_VAR_RE 逐字相同）。</summary>
        public static readonly Regex THEME_VAR_RE = new Regex("^--[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant);

        /// <summary>槽位容器的选择器。</summary>
        public static string SlotSelector(object slot) => "[data-mod-slot=\"" + DataUtils.JsString(slot) + "\"]";

        /// <summary>宿主容器自带的键（空 / 缺失都是 null）。</summary>
        public static string HostKeyOf(Dictionary<string, object> attrs)
        {
            if (attrs == null) return null;
            string k = attrs.TryGetValue(SLOT_KEY_ATTR, out var v) ? v as string : null;
            return !string.IsNullOrEmpty(k) ? k : null;
        }

        /// <summary>一份只读深拷贝（同一份原始对象只造一次快照）。</summary>
        public static object ReadonlySnapshot(object value) => ReadonlySnapshot(value, new Dictionary<object, object>(RefCmp.Instance));

        sealed class RefCmp : IEqualityComparer<object>
        {
            public static readonly RefCmp Instance = new RefCmp();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        static object ReadonlySnapshot(object value, Dictionary<object, object> cache)
        {
            if (value == null || value is string || value is double || value is bool || value is int) return value;
            if (value is List<object> || value is Dictionary<string, object>)
            {
                if (cache.TryGetValue(value, out var had)) return had;
                if (value is List<object> src)
                {
                    var copy = new List<object>();
                    cache[value] = copy;
                    foreach (var item in src) copy.Add(ReadonlySnapshot(item, cache));
                    return copy;
                }
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                cache[value] = dict;
                foreach (var kv in (Dictionary<string, object>)value) dict[kv.Key] = ReadonlySnapshot(kv.Value, cache);
                return dict;
            }
            return value;
        }

        static readonly HashSet<string> SCREEN_PRIVATE_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            "token", "accesstoken", "refreshtoken", "sessiontoken", "playertoken",
            "auth", "authorization", "password", "secret", "credential", "credentials", "csrf", "csrftoken",
        };

        /// <summary>整屏请求里不许面板自己提供的保留键（`t` / `rid` 之外的那一份私钥名单）。</summary>
        public static bool IsScreenPrivateKey(string key)
            => key != null && SCREEN_PRIVATE_KEYS.Contains(Regex.Replace(key, "[-_]", "").ToLowerInvariant());

        static object ScreenSafeCopy(object value, HashSet<object> seen)
        {
            if (value == null || value is string || value is double || value is bool || value is int) return value;
            if (!(value is List<object>) && !(value is Dictionary<string, object>)) return value;
            if (!seen.Add(value)) return null;
            object copy;
            if (value is List<object> src)
            {
                var list = new List<object>();
                foreach (var item in src) list.Add(ScreenSafeCopy(item, seen));
                copy = list;
            }
            else
            {
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in (Dictionary<string, object>)value)
                {
                    string normalized = Regex.Replace(kv.Key, "[-_]", "").ToLowerInvariant();
                    if (SCREEN_PRIVATE_KEYS.Contains(normalized)) continue;
                    dict[kv.Key] = ScreenSafeCopy(kv.Value, seen);
                }
                copy = dict;
            }
            seen.Remove(value);
            return copy;
        }

        /// <summary>整屏声明的快照：先剥掉私钥（token / 密码这一类），再冻一份深拷贝。</summary>
        public static object ScreenSnapshot(object value)
            => ReadonlySnapshot(ScreenSafeCopy(value, new HashSet<object>(RefCmp.Instance)));

        static readonly Regex CONTROL_ONLY = new Regex("[\\u0000-\\u001f\\u007f-\\u009f]", RegexOptions.CultureInvariant);
        static readonly Regex PANEL_ID_BAD = new Regex(
            "[ \\t\\n\\r\\f\\v\\u00a0\\u1680\\u2000-\\u200a\\u2028\\u2029\\u202f\\u205f\\u3000\\ufeff\\u0000-\\u001f]",
            RegexOptions.CultureInvariant);

        static bool IsJsWs(char c)
            => c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\f' || c == '\v'
               || c == '\u00a0' || c == '\u1680' || (c >= '\u2000' && c <= '\u200a')
               || c == '\u2028' || c == '\u2029' || c == '\u202f' || c == '\u205f' || c == '\u3000' || c == '\ufeff';

        static string JsTrim(string s)
        {
            int a = 0, b = s.Length - 1;
            while (a <= b && IsJsWs(s[a])) a++;
            while (b >= a && IsJsWs(s[b])) b--;
            return s.Substring(a, b - a + 1);
        }

        /// <summary>头像值清洗：字符串 = 就画这一枚，null = 清除，`''` = 坏值。</summary>
        public static object SanitizeModAvatar(object rawSrc)
        {
            if (rawSrc == null || (rawSrc is string e && e.Length == 0)) return null;
            if (!(rawSrc is string s)) return "";
            string src = JsTrim(s);
            if (src.Length == 0) return null;
            if (src.Length > (double)ProtocolExtras.APPEARANCE_LIMITS["avatar"]) return "";
            return ProtocolExtras.AVATAR_DATA_RE.IsMatch(src) || ProtocolExtras.AVATAR_PATH_RE.IsMatch(src) ? src : "";
        }

        /// <summary>昵称清洗：剥控制码、trim、截到 NAME_MAX_LEN 个 UTF-16 码元。</summary>
        public static string SanitizeModName(object rawName)
        {
            string s = rawName == null || ReferenceEquals(rawName, JsJson.Undefined) ? "" : DataUtils.JsString(rawName);
            s = CONTROL_ONLY.Replace(s, "");
            s = JsTrim(s);
            return s.Length > PlayerName.NAME_MAX_LEN ? s.Substring(0, PlayerName.NAME_MAX_LEN) : s;
        }

        /// <summary>这一套环境满足不了哪些 `requires`（闭清单之外的也照报）。</summary>
        public static List<object> CapabilityIssues(object requires, Dictionary<string, object> env)
        {
            var outp = new List<object>();
            if (requires is List<object> list)
            {
                foreach (var name in list)
                {
                    object got = null;
                    if (env != null && name is string key) env.TryGetValue(key, out got);
                    if (!Json.Truthy(got)) outp.Add(DataUtils.JsString(name));
                }
            }
            return outp;
        }

        /// <summary>读一条门禁路径（只读）；`ok:false` = 这条路径根本不在这个 store 上。</summary>
        public static Dictionary<string, object> ReadGate(object state, object path)
        {
            if (!(path is string p) || p.Length == 0)
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = false, ["value"] = null };
            object cur = state;
            foreach (var seg in p.Split('.'))
            {
                if (!(cur is Dictionary<string, object> || cur is List<object>))
                    return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = false, ["value"] = null };
                if (cur is Dictionary<string, object> d)
                {
                    if (!d.ContainsKey(seg))
                        return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = false, ["value"] = null };
                    cur = d[seg];
                }
                else
                {
                    var arr = (List<object>)cur;
                    if (seg == "length") { cur = (double)arr.Count; continue; }
                    if (!Regex.IsMatch(seg, "^(0|[1-9][0-9]*)$", RegexOptions.CultureInvariant)
                        || !int.TryParse(seg, out var idx) || idx >= arr.Count)
                        return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = false, ["value"] = null };
                    cur = arr[idx];
                }
            }
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = true, ["value"] = cur };
        }

        /// <summary>挂载顺序：order → 包 id → 面板 id（绝不是到达顺序）。</summary>
        public static int ComparePanels(Dictionary<string, object> a, Dictionary<string, object> b)
        {
            double Order(Dictionary<string, object> x)
                => x != null && x.TryGetValue("order", out var v) && v is double d ? d : 0;
            string Str(Dictionary<string, object> x, string k)
                => x != null && x.TryGetValue(k, out var v) && v is string s ? s : "";
            double ao = Order(a), bo = Order(b);
            if (ao != bo) return (int)(ao - bo);
            int c = string.CompareOrdinal(Str(a, "pack"), Str(b, "pack"));
            if (c != 0) return c < 0 ? -1 : 1;
            c = string.CompareOrdinal(Str(a, "id"), Str(b, "id"));
            return c < 0 ? -1 : c > 0 ? 1 : 0;
        }

        /// <summary>面板 id 的形状：1–64 个码元，没有空白与控制码。</summary>
        public static bool IsPanelId(object v)
            => v is string s && s.Length > 0 && s.Length <= 64 && !PANEL_ID_BAD.IsMatch(s);
    }
}
