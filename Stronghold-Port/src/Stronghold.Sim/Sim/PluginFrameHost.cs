// Stronghold.Sim / PluginFrameHost.cs
//
// 逐行移植自 ui/pluginFrame.js 的宿主纯助手：帧是否可喂、声明槽位的首选 / 自动授予、插件排序、
// localStorage 条目读取、welcome 的标量偏好、频率门的 2 秒节流、要挂载哪些插件、以及挂载计划。
// iframe / postMessage / MutationObserver 由表现层负责。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class PluginFrameHost
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>状态快照的去抖间隔（`scheduleState` 的 STATE_MS）。</summary>
        public const double STATE_MS = 250;
        /// <summary>限速提醒的最短间隔（`noteLimit` 的 LIMIT_MS）。</summary>
        public const double LIMIT_MS = 2000;
        /// <summary>welcome 里最多带多少个标量偏好。</summary>
        public const int WELCOME_PREFS_MAX = 32;
        /// <summary>单个字符串偏好的最大长度。</summary>
        public const int WELCOME_STRING_MAX = 4096;

        /// <summary>
        /// 私有数据只喂给「仍是当前记录、没关、已 ready、且加载计数还停在入口文档」的帧。
        /// </summary>
        public static bool Feeding(bool closed, bool stillCurrent, bool ready, object loads)
            => !closed && stillCurrent && ready && Ui.FrameLoadDecision(loads) == "entry";

        static List<string> Allowed(List<object> declared)
        {
            var outp = new List<string>();
            if (declared == null) return outp;
            foreach (var d in declared)
                if (d is string s && Ui.UI_SLOTS.Contains(s)) outp.Add(s);
            return outp;
        }

        /// <summary>声明槽位里第一个当前有元素可挂的。</summary>
        public static string PreferredSlot(List<object> declared, Func<string, bool> hasElement)
        {
            foreach (var s in Allowed(declared))
                if (hasElement != null && hasElement(s)) return s;
            return null;
        }

        /// <summary>
        /// 创建帧时先给的槽位：第一个「有元素且没被占」的，否则第一个「没被占」的；都没有 null。
        /// </summary>
        public static string AutoGrantPick(List<object> declared, Func<string, bool> hasElement, Func<string, bool> isHeld)
        {
            var allowed = Allowed(declared);
            foreach (var s in allowed)
                if ((hasElement == null || hasElement(s)) && (isHeld == null || !isHeld(s))) return s;
            foreach (var s in allowed)
                if (isHeld == null || !isHeld(s)) return s;
            return null;
        }

        /// <summary>
        /// 同名插件按名字排；名字相同再按 id（`localeCompare` 用不变文化近似，ASCII 名字与 ICU 一致）。
        /// </summary>
        public static int CompareByPluginName(object aName, object bName, object aId, object bId)
        {
            string an = aName is string s1 && s1.Length > 0 ? s1 : DataUtils.JsString(aId);
            string bn = bName is string s2 && s2.Length > 0 ? s2 : DataUtils.JsString(bId);
            int cmp = string.Compare(an, bn, StringComparison.InvariantCulture);
            if (cmp != 0) return cmp;
            string aid = DataUtils.JsString(aId), bid = DataUtils.JsString(bId);
            return string.CompareOrdinal(aid, bid) < 0 ? -1 : string.CompareOrdinal(aid, bid) > 0 ? 1 : 0;
        }

        /// <summary>
        /// 读取某插件在宿主 localStorage 里的条目：键必须带 `sp.plugin.&lt;id&gt;.` 前缀、且通过命名空间校验；
        /// 值为 null 的跳过。
        /// </summary>
        public static Dictionary<string, object> LoadEntries(string id, IEnumerable<KeyValuePair<string, string>> storage)
        {
            var entries = new Dictionary<string, object>(StringComparer.Ordinal);
            string prefix = "sp.plugin." + id + ".";
            if (storage == null) return entries;
            foreach (var kv in storage)
            {
                string full = kv.Key;
                if (full == null || !full.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string key = full.Substring(prefix.Length);
                if (Ui.NamespacedStorageKey(id, key) == null) continue;
                if (kv.Value != null) entries[key] = kv.Value;
            }
            return entries;
        }

        /// <summary>`JSON.parse` 的标量：字符串 ≤ 4096、有限数、布尔；其它（含 null / 数组 / 对象）都不发。</summary>
        static bool TryScalar(string text, out object value)
        {
            value = null;
            object parsed;
            try { parsed = Json.Parse(text); }
            catch { return false; }
            if (parsed is string s)
            {
                if (s.Length > WELCOME_STRING_MAX) return false;
                value = s;
                return true;
            }
            if (parsed is double d)
            {
                if (double.IsNaN(d) || double.IsInfinity(d)) return false;
                value = d;
                return true;
            }
            if (parsed is bool b)
            {
                value = b;
                return true;
            }
            return false;
        }

        /// <summary>
        /// `welcomeInfo` 里的 `prefs`：最多 32 条，跳过意图键，值只发标量（对象 / 数组 / null 不发）。
        /// </summary>
        public static Dictionary<string, object> WelcomePrefs(Dictionary<string, object> entries)
        {
            var prefs = new Dictionary<string, object>(StringComparer.Ordinal);
            if (entries == null) return prefs;
            int n = 0;
            foreach (var kv in entries)
            {
                if (n >= WELCOME_PREFS_MAX) break;
                if (Ui.IsIntentType(kv.Key)) continue;
                if (!(kv.Value is string text)) continue;
                if (!TryScalar(text, out var value)) continue;
                prefs[kv.Key] = value;
                n += 1;
            }
            return prefs;
        }

        /// <summary>限速提醒的 2 秒门：`now - limitAt < LIMIT_MS` 时不提醒。</summary>
        public static bool LimitElapsed(double now, double limitAt) => !(now - limitAt < LIMIT_MS);

        /// <summary>
        /// `sync()` 要挂载的插件：按开关顺序、跳过 blocked、跳过清单里没有的；最多 8 个。
        /// </summary>
        public static List<object> SyncWant(List<object> ids, ISet<string> blocked, List<object> entryIds)
        {
            var want = new List<object>();
            if (ids == null) return want;
            int max = (int)UiPlugins.MAX_PLUGINS;
            foreach (var id in ids)
            {
                if (want.Count >= max) break;
                if (id is string sid && blocked != null && blocked.Contains(sid)) continue;
                bool listed = false;
                if (entryIds != null)
                    foreach (var e in entryIds)
                        if (Equals(e, id)) { listed = true; break; }
                if (listed) want.Add(id);
            }
            return want;
        }

        /// <summary>
        /// `mount()` 的前半段：已有同 id / 超过 8 个 / 没有入口文件 / 没有对应 sha 时 null；
        /// 否则给出 `{ id, rel, sha, src, declared }`（declared 只留字符串槽位）。
        /// </summary>
        public static Dictionary<string, object> MountPlan(Dictionary<string, object> entry, int mounted, bool alreadyMounted)
        {
            if (entry == null || alreadyMounted || mounted >= (int)UiPlugins.MAX_PLUGINS) return null;
            string rel = Get(entry, "entry") is string s ? s : null;
            string sha = null;
            if (rel != null && Get(entry, "frameFiles") is Dictionary<string, object> files
                && files.TryGetValue(rel, out var fv) && fv is string fs) sha = fs;
            string src = rel != null && sha != null ? Ui.FramePageUrl(Get(entry, "id"), rel, sha) : null;
            if (src == null) return null;
            var declared = new List<object>();
            if (Get(entry, "slots") is List<object> slots)
                foreach (var slot in slots)
                    if (slot is string str) declared.Add(str);
            return KitShared.M(
                "id", Get(entry, "id"), "rel", rel, "sha", sha, "src", src, "declared", declared);
        }

        /// <summary>`noteLimit` 里提醒文案的语言无关部分（返回是否写 `limitAt`）。</summary>
        public static bool TryNoteLimit(double now, ref double limitAt)
        {
            if (!LimitElapsed(now, limitAt)) return false;
            limitAt = now;
            return true;
        }
    }
}
