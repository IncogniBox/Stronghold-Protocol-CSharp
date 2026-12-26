// Stronghold.Sim / Ui.cs
//
// 逐行移植自原工程 shared/plugins/ui.js（接口插件桥）：消息校验、限额、限流、存储与槽位表。
// 一个 ui 插件的页面跑在沙箱 iframe 里，只能通过这套 postMessage API（v: 1）与宿主说话；它是只读的。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Ui
    {
        /// <summary>UI_SLOT_IDS 的再导出。</summary>
        public static List<object> UI_SLOTS => Manifests.UI_SLOT_IDS;

        /// <summary>postMessage API 版本。</summary>
        public const double UI_API = 1;

        /// <summary>ui 插件文件（/p/）上的 CSP（不在 cosmetic 素材上，也不是全站）。</summary>
        public const string UI_FRAME_CSP =
            "default-src 'none'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'none'; sandbox allow-scripts; frame-ancestors 'self'; base-uri 'none'; form-action 'none'";

        /// <summary>[ASSUMED] 见文件头。</summary>
        public static readonly Dictionary<string, object> UI_LIMITS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["rate"] = 20.0,
            ["burst"] = 40.0,
            ["battleHz"] = 4.0,
            ["battleBatch"] = 40.0,
            ["snapshotBytes"] = 48.0 * 1024,
            ["messageBytes"] = 8.0 * 1024,
            ["storageValueBytes"] = 4096.0,
            ["storageKeys"] = 32.0,
            ["storageBytes"] = 32.0 * 1024,
            ["heightMin"] = 48.0,
            ["heightMax"] = 480.0,
            ["noticeChars"] = 80.0,
            ["noticeIntervalMs"] = 2000.0,
            ["maxPlugins"] = 8.0,
            ["netHz"] = 1.0,
            ["api"] = UI_API,
        };

        /// <summary>本地错误码（C6）。还不是共享目录。</summary>
        public static readonly Dictionary<string, object> UI_ERRORS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["PLUGIN_SLOT"] = "PLUGIN_SLOT",
            ["PLUGIN_RATE"] = "PLUGIN_RATE",
            ["PLUGIN_STORAGE"] = "PLUGIN_STORAGE",
            ["PLUGIN_INTENT"] = "PLUGIN_INTENT",
            ["PLUGIN_SHAPE"] = "PLUGIN_SHAPE",
            ["PLUGIN_LIMIT"] = "PLUGIN_LIMIT",
        };

        /// <summary>插件 → 宿主，postMessage API v1。其他一律拒绝。</summary>
        public static readonly List<object> UI_PLUGIN_MESSAGES = new List<object>
        {
            "ready", "slot", "resize", "storage", "notice", "stats",
        };

        /// <summary>宿主 → 插件，postMessage API v1。</summary>
        public static readonly List<object> UI_HOST_MESSAGES = new List<object>
        {
            "welcome", "state", "battle", "stats", "storage", "limit", "slot", "rejected", "result", "net",
        };

        static readonly Regex INTENT_TYPE = new Regex(
            "^(?:hello|ping|room\\.[A-Za-z][A-Za-z0-9]*|plugins\\.[A-Za-z][A-Za-z0-9]*|g\\.[A-Za-z][A-Za-z0-9]*|b\\.[A-Za-z][A-Za-z0-9]*|p2p\\.[A-Za-z][A-Za-z0-9]*)\\z",
            RegexOptions.CultureInvariant);

        static readonly Regex STORAGE_KEY = new Regex("^[A-Za-z0-9._-]{1,64}\\z", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);
        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>客户端 → 服务端的类型（shared/protocol.js C2S）：hello、ping、room.*、g.*、b.*。</summary>
        public static bool IsIntentType(object s) => s is string str && INTENT_TYPE.IsMatch(str);

        /// <summary>`value` 是不是、或携带了一个对局意图。插件不得发送意图。</summary>
        public static bool IsMatchIntent(object value, int depth = 0)
        {
            if (depth > 8) return true;
            if (value == null || !(value is Dictionary<string, object> || value is List<object>)) return false;
            if (value is List<object> list) return list.Any(x => IsMatchIntent(x, depth + 1));
            foreach (var kv in (Dictionary<string, object>)value)
            {
                if (kv.Key == "__proto__" || kv.Key == "constructor" || kv.Key == "prototype") return true;
                if (IsIntentType(kv.Key)) return true;
                // `b.snap` 是宿主给战斗快照自己的标签（S2C），不是客户端意图。
                if (kv.Key == "t" && !Equals(kv.Value, "b.snap") && IsIntentType(kv.Value)) return true;
                if (IsMatchIntent(kv.Value, depth + 1)) return true;
            }
            return false;
        }

        static string Str(object v, double max)
            => v is string s ? (s.Length <= max ? s : s.Substring(0, (int)max)) : null;

        /// <summary>校验插件 → 宿主的消息；返回 { ok: true, msg } 或 { ok: false, reason }。</summary>
        public static Dictionary<string, object> ValidatePluginMessage(object raw)
        {
            Dictionary<string, object> Fail(string reason) => KitShared.M("ok", false, "reason", reason);
            if (!IsObj(raw)) return Fail("shape");
            var d = (Dictionary<string, object>)raw;
            int size = Notices.Stringify(raw).Length;
            if (size > (double)UI_LIMITS["messageBytes"]) return Fail("size");
            if (IsMatchIntent(raw)) return Fail("intent");
            if (!Equals(Get(d, "v"), UI_API)) return Fail("version");
            var t = Get(d, "t") as string;
            if (t == null || !UI_PLUGIN_MESSAGES.Contains(t)) return Fail("shape");
            var keys = d.Keys.ToList();
            bool Allow(params string[] allowed) => keys.All(allowed.Contains);
            if (t == "ready")
            {
                if (!Allow("v", "t")) return Fail("shape");
                return KitShared.M("ok", true, "msg", KitShared.M("v", 1.0, "t", t));
            }
            if (t == "slot")
            {
                if (!Allow("v", "t", "slot") || !(Get(d, "slot") is string slot)
                    || !Manifests.UI_SLOT_IDS.Contains(slot))
                    return Fail("shape");
                return KitShared.M("ok", true, "msg", KitShared.M("v", 1.0, "t", t, "slot", slot));
            }
            if (t == "resize")
            {
                if (!Allow("v", "t", "height") || !(Get(d, "height") is double h) || !Finite(h))
                    return Fail("shape");
                return KitShared.M("ok", true, "msg", KitShared.M("v", 1.0, "t", t, "height", h));
            }
            if (t == "notice")
            {
                if (!Allow("v", "t", "text") || !(Get(d, "text") is string text))
                    return Fail("shape");
                return KitShared.M("ok", true, "msg", KitShared.M("v", 1.0, "t", t, "text", text));
            }
            if (t == "stats")
            {
                if (!Allow("v", "t", "unitId", "fieldId")) return Fail("shape");
                if (!(Get(d, "unitId") is double uid && Finite(uid) && Math.Floor(uid) == uid)) return Fail("shape");
                var fieldId = Get(d, "fieldId");
                if (d.ContainsKey("fieldId") && !(fieldId is string)) return Fail("shape");
                return KitShared.M("ok", true, "msg", KitShared.M("v", 1.0, "t", t, "unitId", uid,
                    "fieldId", fieldId is string fs ? fs : null));
            }
            if (!Allow("v", "t", "op", "key", "value")) return Fail("shape");
            var op = Get(d, "op") as string;
            if (op != "get" && op != "set" && op != "delete" && op != "keys") return Fail("shape");
            var keyRaw = Get(d, "key");
            if (op != "keys" && d.ContainsKey("key") && !(keyRaw is string)) return Fail("shape");
            if ((op == "get" || op == "set" || op == "delete") && !(keyRaw is string)) return Fail("shape");
            if (op == "set" && !d.ContainsKey("value")) return Fail("shape");
            return KitShared.M("ok", true, "msg", KitShared.M("v", 1.0, "t", t, "op", op,
                "key", keyRaw, "value", op == "set" ? Get(d, "value") : null));
        }

        /// <summary>令牌桶：[ASSUMED] 每秒 `rate` 个令牌，容量 `burst`。</summary>
        public sealed class RateLimiter
        {
            readonly Dictionary<string, (double tokens, double t)> buckets = new Dictionary<string, (double, double)>(StringComparer.Ordinal);
            readonly double rate;
            readonly double burst;
            readonly Func<double> now;

            public RateLimiter(double rate, double burst, Func<double> now)
            {
                this.rate = rate;
                this.burst = burst;
                this.now = now;
            }

            public bool Allow(string id)
            {
                double t = now();
                if (!buckets.TryGetValue(id, out var b)) b = (burst, t);
                else
                {
                    b.tokens = Math.Min(burst, b.tokens + (Math.Max(0, t - b.t) / 1000) * rate);
                    b.t = t;
                }
                buckets[id] = b;
                if (b.tokens < 1) return false;
                buckets[id] = (b.tokens - 1, b.t);
                return true;
            }

            public void Reset(string id) => buckets.Remove(id);
        }

        public static RateLimiter CreateRateLimiter(double rate = 20, double burst = 40, Func<double> now = null)
            => new RateLimiter(rate, burst, now ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));

        /// <summary>不同的通知按 `noticeIntervalMs` 限速；相同文本直接放行（toast 宿主会合并）。</summary>
        public sealed class NoticeLimiter
        {
            readonly Dictionary<string, (double t, string text)> last = new Dictionary<string, (double, string)>(StringComparer.Ordinal);
            readonly double intervalMs;
            readonly Func<double> now;

            public NoticeLimiter(double intervalMs, Func<double> now)
            {
                this.intervalMs = intervalMs;
                this.now = now;
            }

            public bool Allow(string id, string text, double? at = null)
            {
                double when = at ?? now();
                if (last.TryGetValue(id, out var prev) && text != prev.text && when - prev.t < intervalMs) return false;
                if (!last.TryGetValue(id, out prev) || text != prev.text) last[id] = (when, text);
                return true;
            }

            public void Reset(string id) => last.Remove(id);
        }

        public static NoticeLimiter CreateNoticeLimiter(double intervalMs = 2000,
            Func<double> now = null)
            => new NoticeLimiter(intervalMs, now ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));

        public static bool StorageKeyOk(object key)
            => key is string s && STORAGE_KEY.IsMatch(s)
               && s != "__proto__" && s != "prototype" && s != "constructor" && !s.Contains("..");

        /// <summary>宿主使用的 localStorage 键；id 或 key 不允许时 null（插件从不选择前缀）。</summary>
        public static string NamespacedStorageKey(object id, object key)
        {
            if (!Manifests.IsPluginId(id) || !StorageKeyOk(key)) return null;
            return "sp.plugin." + (string)id + "." + (string)key;
        }

        /// <summary>`value` 是否可以存。`entries` 是 key → 已存的 JSON 文本。</summary>
        public static Dictionary<string, object> CheckStorageWrite(Dictionary<string, object> entries, string key, object value)
        {
            Dictionary<string, object> Fail(string error) => KitShared.M("ok", false, "error", error);
            if (!StorageKeyOk(key)) return Fail((string)UI_ERRORS["PLUGIN_STORAGE"]);
            if (IsMatchIntent(value)) return Fail((string)UI_ERRORS["PLUGIN_INTENT"]);
            string text = Notices.Stringify(value);
            if ((double)Sha256.Utf8(text).Length > (double)UI_LIMITS["storageValueBytes"])
                return Fail((string)UI_ERRORS["PLUGIN_STORAGE"]);
            var keys = new List<string>(entries.Keys.Where(k => StorageKeyOk(k) && k != key));
            if (!keys.Contains(key)) keys.Add(key);
            double bytes = 0;
            foreach (var k in keys)
                bytes += Sha256.Utf8(k).Length
                         + Sha256.Utf8(k == key ? text : DataUtils.JsString(Get(entries, k))).Length;
            if (keys.Count > (double)UI_LIMITS["storageKeys"] || bytes > (double)UI_LIMITS["storageBytes"])
                return Fail((string)UI_ERRORS["PLUGIN_STORAGE"]);
            return KitShared.M("ok", true, "text", text);
        }

        /// <summary>一个插件一个槽位，这张表里一个槽位一个持有者。</summary>
        public sealed class SlotTable
        {
            readonly Dictionary<string, string> byPlugin = new Dictionary<string, string>(StringComparer.Ordinal);
            readonly Dictionary<string, string> bySlot = new Dictionary<string, string>(StringComparer.Ordinal);

            public Dictionary<string, object> Request(string pluginId, object slot, List<object> allowed)
            {
                Dictionary<string, object> Fail() => KitShared.M("ok", false, "error", UI_ERRORS["PLUGIN_SLOT"]);
                if (!Manifests.UI_SLOT_IDS.Contains(slot) || allowed == null || !allowed.Contains(slot))
                    return Fail();
                var slotStr = (string)slot;
                byPlugin.TryGetValue(pluginId, out var cur);
                if (cur == slotStr) return KitShared.M("ok", true, "slot", slotStr);
                if (bySlot.TryGetValue(slotStr, out var holder) && holder != pluginId) return Fail();
                if (cur != null) bySlot.Remove(cur);
                byPlugin[pluginId] = slotStr;
                bySlot[slotStr] = pluginId;
                return KitShared.M("ok", true, "slot", slotStr);
            }

            public void Release(string pluginId)
            {
                if (byPlugin.TryGetValue(pluginId, out var cur)
                    && bySlot.TryGetValue(cur, out var holder) && holder == pluginId)
                    bySlot.Remove(cur);
                byPlugin.Remove(pluginId);
            }

            public string SlotOf(string pluginId) => byPlugin.TryGetValue(pluginId, out var s) ? s : null;

            public string Holder(string slot) => bySlot.TryGetValue(slot, out var id) ? id : null;
        }

        public static SlotTable CreateSlotTable() => new SlotTable();

        /// <summary>钳到 48–480 的整数；不是有限数时 null。</summary>
        public static double? ClampHeight(object n)
        {
            if (!(n is double d) || !Finite(d)) return null;
            return Math.Max((double)UI_LIMITS["heightMin"],
                Math.Min((double)UI_LIMITS["heightMax"], Math.Floor(d + 0.5)));
        }

        // JS 的 \s 集合（NEL / U+FEFF 与 .NET 不同）。
        static readonly Regex WS_RUN = new Regex(
            "[ \\t\\n\\u000B\\f\\r\\u00A0\\u1680\\u2000-\\u200A\\u2028\\u2029\\u202F\\u205F\\u3000\\uFEFF]+",
            RegexOptions.CultureInvariant);

        /// <summary>通知文本：折叠空白、trim，空或超过 80 个字符则 null。</summary>
        public static string ClampNotice(object notice)
        {
            if (!(notice is string s)) return null;
            var t = JsTrim(WS_RUN.Replace(s, " "));
            if (t.Length == 0 || t.Length > (double)UI_LIMITS["noticeChars"]) return null;
            return t;
        }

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

        /// <summary>校验宿主 → 插件的消息：{ ok: true } 或 { ok: false, reason }。</summary>
        public static Dictionary<string, object> ValidateHostMessage(object raw)
        {
            if (!IsObj(raw) || !Equals(Get(raw, "v"), UI_API)
                || !(Get(raw, "t") is string t) || !UI_HOST_MESSAGES.Contains(t))
                return KitShared.M("ok", false, "reason", "shape");
            if (IsMatchIntent(raw)) return KitShared.M("ok", false, "reason", "intent");
            return KitShared.M("ok", true);
        }
    }
}
