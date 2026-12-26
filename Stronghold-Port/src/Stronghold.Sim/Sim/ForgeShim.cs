// Stronghold.Sim / ForgeShim.cs
//
// 逐行移植自原工程 shared/plugins/forgePanel.js（Forge 面板的沙箱 ctx）。宿主侧 DOM / postMessage / 高度观察
// 不在移植范围；这里落地面板**看得到、判得出来**的那一层：
//   * `KeyOk` / `Scalar` / `Plain` —— 键名白名单、标量判定、数据深拷贝清洗（非有限数 → null、字符串 500 截断、
//     深度 > 8 截断、环 → null、数组 / 对象各 64 项、跳过 `__proto__` / `constructor` / `prototype`）；
//   * `Translate` —— 语言 → zh → msgid 的回退与 `{name}` 插值；
//   * `Create` —— 面板 ctx 的默认值与偏好过滤；`data.get` 只给声明过且是 chess / assets 的表；
//   * `Apply` —— welcome / state / result / net / storage 五个消息的状态迁移；
//   * `Replay` —— 重放 room.state 与 m.result。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ForgeShim
    {
        public const string REASON = "not available in this game";

        static readonly Regex KEY_RE = new Regex("^[A-Za-z0-9._-]{1,64}$", RegexOptions.CultureInvariant);
        static readonly Regex VARS_RE = new Regex("\\{(\\w+)\\}", RegexOptions.CultureInvariant);
        static readonly Regex CS_RE = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);

        static object Get(object d, string k)
            => d is Dictionary<string, object> m && m.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> Map(params (string, object)[] pairs)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (k, v) in pairs) outp[k] = v;
            return outp;
        }

        static string JsStr(object v)
        {
            if (v is string s) return s;
            if (v is double d) return double.IsNaN(d) ? "NaN" : double.IsInfinity(d) ? (d > 0 ? "Infinity" : "-Infinity")
                : GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return "";
        }

        /// <summary>每次都是新对象（一个面板改不到另一个面板读到的理由）。</summary>
        public static Dictionary<string, object> Unavailable() => Map(("available", false), ("reason", REASON));

        /// <summary>`keyOk(k)`：1–64 位 `[A-Za-z0-9._-]`，且不是原型键、不含 `..`。</summary>
        public static bool KeyOk(object k)
        {
            if (!(k is string s)) return false;
            if (s == "__proto__" || s == "constructor" || s == "prototype") return false;
            if (s.Contains("..")) return false;
            return KEY_RE.IsMatch(s);
        }

        /// <summary>`scalar(v)`：null / string / 有限或非有限数字 / boolean。</summary>
        public static bool Scalar(object v) => v == null || v is string || v is double || v is bool;

        /// <summary>`plain(v, d, seen)`：面板可读的深拷贝。</summary>
        public static object Plain(object v, int depth, HashSet<object> seen)
        {
            if (v == null) return null;
            if (v is double d) return double.IsNaN(d) || double.IsInfinity(d) ? (object)null : d;
            if (v is string s) return s.Length > 500 ? s.Substring(0, 500) : s;
            if (v is bool) return v;
            bool isObj = v is Dictionary<string, object> || v is List<object>;
            if (!isObj || depth > 8) return null;
            if (seen == null) seen = new HashSet<object>();
            if (!seen.Add(v)) return null;

            if (v is List<object> arr)
            {
                var outp = new List<object>();
                int n = Math.Min(arr.Count, 64);
                for (int i = 0; i < n; i++) outp.Add(Plain(arr[i], depth + 1, seen));
                return outp;
            }

            var src = (Dictionary<string, object>)v;
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            var keys = new List<string>(src.Keys);
            int count = Math.Min(keys.Count, 64);
            for (int i = 0; i < count; i++)
            {
                string k = keys[i];
                if (k == "__proto__" || k == "constructor" || k == "prototype") continue;
                o[k] = Plain(src[k], depth + 1, seen);
            }
            return o;
        }

        /// <summary>`translate(feed, msgid, vars)`。</summary>
        public static string Translate(ForgeFeed feed, object msgid, object vars)
        {
            string key = msgid == null ? "" : JsStr(msgid);
            var strings = feed.strings ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string lang = string.IsNullOrEmpty(feed.lang) ? "zh" : feed.lang;
            var primary = Get(strings, lang) as Dictionary<string, object>;
            var zh = Get(strings, "zh") as Dictionary<string, object>;
            string s = primary != null && Get(primary, key) is string p ? p
                : zh != null && Get(zh, key) is string z ? z : key;
            if (vars is Dictionary<string, object> vd)
            {
                s = VARS_RE.Replace(s, m =>
                {
                    string name = m.Groups[1].Value;
                    return vd.TryGetValue(name, out var val) && val != null ? JsStr(val) : m.Value;
                });
            }
            return s;
        }

        public sealed class ForgeFeed
        {
            public string id = "", pack = "", slot = "";
            public double order;
            public object gate, hostKey, host;
            public string lang = "zh";
            public Dictionary<string, object> strings = new Dictionary<string, object>(StringComparer.Ordinal);
            public List<object> declared = new List<object>();
            public Dictionary<string, object> tables = new Dictionary<string, object>(StringComparer.Ordinal);
            public Dictionary<string, object> prefs = new Dictionary<string, object>(StringComparer.Ordinal);
            public Action<object> post;
            public object version, plugins;
            public string cs;
            public Dictionary<string, object> room;
            public object result;
            public bool hasResult;
            public Dictionary<string, object> net;
            public string meId, meName;
            public Dictionary<string, List<Action<object>>> listeners = new Dictionary<string, List<Action<object>>>(StringComparer.Ordinal);
            public ForgeCtx ctx;
        }

        public sealed class ForgeCtx
        {
            readonly ForgeFeed _f;
            public ForgeCtx(ForgeFeed f) { _f = f; }

            public string id => _f.id;
            public string pack => _f.pack;
            public string slot => _f.slot;
            public double order => _f.order;
            public object gate => _f.gate;
            public object hostKey => _f.hostKey;
            public object host => _f.host;

            public string T(object msgid, object vars = null) => Translate(_f, msgid, vars);

            public object DataGet(object table)
            {
                if (!(table is string t)) return null;
                if (!_f.declared.Any(x => x is string s && s == t)) return null;
                if (t != "chess" && t != "assets") return null;
                if (!_f.tables.ContainsKey(t)) return null;
                return Plain(_f.tables[t], 0, new HashSet<object>());
            }

            public object GetPref(object key, object fallback)
            {
                if (!KeyOk(key) || !_f.prefs.ContainsKey((string)key)) return fallback;
                return _f.prefs[(string)key];
            }

            public bool SetPref(object key, object value)
            {
                if (!KeyOk(key) || !Scalar(value)) return false;
                if (value is string s && s.Length > 4096) return false;
                string k = (string)key;
                if (value == null) _f.prefs.Remove(k);
                else _f.prefs[k] = value;
                Emit(_f, Map(
                    ("v", 1.0), ("t", "storage"), ("op", value == null ? "delete" : "set"), ("key", k), ("value", value)));
                return true;
            }

            public Dictionary<string, object> NetStatus()
            {
                if (_f.net == null) return null;
                return Map(
                    ("status", Get(_f.net, "status")),
                    ("attempt", Get(_f.net, "attempt")),
                    ("retryAt", Get(_f.net, "retryAt")),
                    ("ping", Get(_f.net, "rtt")),
                    ("lastError", Get(_f.net, "lastError")));
            }

            public Dictionary<string, object> NetWelcome()
            {
                if (_f.version == null && _f.plugins == null) return null;
                var packs = _f.plugins is List<object> pl ? new List<object>(pl) : new List<object>();
                var mods = Map(("packs", packs));
                if (!string.IsNullOrEmpty(_f.cs)) mods["digest"] = _f.cs.Substring(0, Math.Min(8, _f.cs.Length));
                return Map(("version", _f.version == null ? "" : JsStr(_f.version)), ("mods", mods));
            }

            public Action NetOn(object type, Action<object> fn)
            {
                string name = type is string s ? s : "";
                if (fn == null || (name != "room.state" && name != "m.result")) return () => { };
                if (!_f.listeners.TryGetValue(name, out var list)) { list = new List<Action<object>>(); _f.listeners[name] = list; }
                list.Add(fn);
                return () =>
                {
                    if (_f.listeners.TryGetValue(name, out var l2)) l2.Remove(fn);
                };
            }

            public Dictionary<string, object> Me()
            {
                var mods = _f.plugins is List<object> pl ? new List<object>(pl) : null;
                return Map(
                    ("playerId", _f.meId),
                    ("name", _f.meName),
                    ("room", mods != null ? Map(("mods", mods)) : null));
            }

            public Dictionary<string, object> NetSend() => Unavailable();
            public Dictionary<string, object> SendResourceMessage() => Unavailable();
            public Dictionary<string, object> SetPreload() => Unavailable();
            public Dictionary<string, object> SessionSend() => Unavailable();
        }

        /// <summary>`create(opts)`。</summary>
        public static ForgeFeed Create(Dictionary<string, object> opts)
        {
            var o = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var f = new ForgeFeed
            {
                id = Get(o, "id") is string sid ? sid : "",
                pack = Get(o, "pack") is string sp ? sp : "",
                slot = Get(o, "slot") is string ss ? ss : "",
                order = Get(o, "order") is double od ? od : 0,
                gate = Get(o, "gate"),
                hostKey = Get(o, "hostKey"),
                host = Json.Truthy(Get(o, "host")) ? Get(o, "host") : null,
                lang = Get(o, "lang") is string sl ? sl : "zh",
                strings = Get(o, "strings") is Dictionary<string, object> st ? st : new Dictionary<string, object>(StringComparer.Ordinal),
                declared = Get(o, "declared") is List<object> dec ? dec : new List<object>(),
                tables = Get(o, "data") is Dictionary<string, object> tb ? tb : new Dictionary<string, object>(StringComparer.Ordinal),
                post = Get(o, "post") as Action<object>,
            };
            if (Get(o, "prefs") is Dictionary<string, object> pr)
                foreach (var kv in pr)
                    if (KeyOk(kv.Key) && Scalar(kv.Value)) f.prefs[kv.Key] = kv.Value;
            f.ctx = new ForgeCtx(f);
            return f;
        }

        static void Emit(ForgeFeed feed, object msg) => feed.post?.Invoke(msg);

        /// <summary>`dispatch(feed, type, payload)`：监听器异常吞掉。</summary>
        public static void Dispatch(ForgeFeed feed, string type, object payload)
        {
            if (feed == null || !feed.listeners.TryGetValue(type, out var list)) return;
            foreach (var fn in list.ToList())
            {
                try { fn(payload); } catch { /* 面板自己的错 */ }
            }
        }

        /// <summary>`apply(feed, msg)`：五个消息的状态迁移。</summary>
        public static void Apply(ForgeFeed feed, Dictionary<string, object> msg)
        {
            if (feed == null || msg == null) return;
            if (!(Get(msg, "v") is double v) || v != 1 || !(Get(msg, "t") is string t)) return;

            if (t == "welcome")
            {
                if (Get(msg, "lang") is string lang && lang.Length > 0) feed.lang = lang;
                var ver = Get(msg, "version");
                if (ver is double dv && !double.IsNaN(dv) && !double.IsInfinity(dv)) feed.version = dv;
                else if (ver is string sv && sv.Length > 0) feed.version = sv;
                if (Get(msg, "plugins") is List<object> pl)
                    feed.plugins = pl.Where(x => x is string).Take(32).ToList();
                feed.cs = Get(msg, "cs") is string cs && CS_RE.IsMatch(cs) ? cs : null;
                if (Get(msg, "prefs") is Dictionary<string, object> pr)
                    foreach (var kv in pr)
                        if (KeyOk(kv.Key) && Scalar(kv.Value)) feed.prefs[kv.Key] = kv.Value;
                return;
            }

            if (t == "state")
            {
                var priv = Get(msg, "private") as Dictionary<string, object>;
                var pub = Get(msg, "public") as Dictionary<string, object>;
                if (priv != null && Get(priv, "playerId") is string pid) feed.meId = pid;
                if (pub != null && feed.meId != null && Get(pub, "players") is List<object> players)
                {
                    foreach (var raw in players)
                    {
                        if (raw is Dictionary<string, object> row
                            && Get(row, "playerId") is string rid && rid == feed.meId
                            && Get(row, "name") is string nm)
                            feed.meName = nm;
                    }
                }
                if (msg.ContainsKey("room"))
                {
                    var room = Get(msg, "room") as Dictionary<string, object>;
                    feed.room = room != null && Get(room, "seats") is List<object> seats ? Map(("seats", seats)) : null;
                    feed.cs = room != null && Get(room, "cs") is string rcs && CS_RE.IsMatch(rcs) ? rcs : null;
                    feed.plugins = room != null && Get(room, "plugins") is List<object> rpl
                        ? rpl.Where(x => x is string).Take(32).ToList()
                        : new List<object>();
                    if (feed.room != null) Dispatch(feed, "room.state", feed.room);
                }
                return;
            }

            if (t == "result")
            {
                feed.hasResult = true;
                var r = Get(msg, "result");
                feed.result = r is Dictionary<string, object> || r is List<object> ? r : null;
                Dispatch(feed, "m.result", feed.result);
                return;
            }

            if (t == "net")
            {
                var err = Get(msg, "lastError");
                err = err is Dictionary<string, object> || err is List<object> ? err : null;
                feed.net = Map(
                    ("status", Get(msg, "status") is string st2 ? st2 : null),
                    ("attempt", Get(msg, "attempt") is double at && !double.IsNaN(at) && !double.IsInfinity(at) ? at : 0.0),
                    ("retryAt", Get(msg, "retryAt") is double ra && !double.IsNaN(ra) && !double.IsInfinity(ra) ? (object)ra : null),
                    ("rtt", Get(msg, "rtt") is double rt && !double.IsNaN(rt) && !double.IsInfinity(rt) ? (object)rt : null),
                    ("lastError", err));
                return;
            }

            if (t == "storage" && Get(msg, "ok") is bool ok && ok && KeyOk(Get(msg, "key")))
            {
                string key = (string)Get(msg, "key");
                string op = Get(msg, "op") as string;
                var value = Get(msg, "value");
                if (op == "delete") feed.prefs.Remove(key);
                else if ((op == "set" || op == "get") && Scalar(value)) feed.prefs[key] = value;
            }
        }

        /// <summary>`replay(feed)`：重放 room.state 与 m.result。</summary>
        public static void Replay(ForgeFeed feed)
        {
            if (feed == null) return;
            if (feed.room != null) Dispatch(feed, "room.state", feed.room);
            if (feed.hasResult) Dispatch(feed, "m.result", feed.result);
        }
    }
}
