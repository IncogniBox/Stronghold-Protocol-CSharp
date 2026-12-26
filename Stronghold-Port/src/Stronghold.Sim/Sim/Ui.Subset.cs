// Stronghold.Sim / Ui.Subset.cs
//
// 逐行移植自原工程 shared/plugins/ui.js 的第二面：可见子集、事件净化、战斗推送、iframe 地址与宿主消息构造。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static partial class Ui
    {
        /// <summary>JS 的 undefined（plainClone 用它表示「丢弃」）。</summary>
        static readonly object Undefined = new object();

        sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq Instance = new RefEq();
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        static readonly string[] EVENT_KEYS =
        {
            "t", "type", "kind", "amount", "dmg", "damage", "sourceId", "targetId", "unitId", "defId", "id",
        };

        static readonly Dictionary<string, (int idx, string name)[]> TUPLE_FIELDS =
            new Dictionary<string, (int idx, string name)[]>(StringComparer.Ordinal)
            {
                ["dmg"] = new[] { (1, "unitId"), (2, "amount") },
                ["heal"] = new[] { (1, "unitId"), (2, "amount") },
                ["atk"] = new[] { (1, "sourceId"), (2, "targetId") },
                ["skill"] = new[] { (1, "unitId") },
                ["deploy"] = new[] { (1, "unitId") },
                ["die"] = new[] { (1, "unitId") },
                ["leak"] = new[] { (1, "unitId") },
                ["engage"] = new[] { (1, "unitId") },
                ["cast"] = new[] { (1, "unitId"), (2, "slot") },
                ["status"] = new[] { (1, "unitId") },
            };

        static readonly string[] RESULT_STATS =
        {
            "dmgDealt", "bossDamage", "kills", "leaks", "lpLost", "merges", "itemsEquipped",
            "activatedLayers", "refreshes", "perfectRounds", "gold",
        };

        static readonly Regex FRAME_ENTRY = new Regex(
            "^/p/([a-z0-9][a-z0-9-]{1,31})/([0-9a-f]{8})/(.+\\.html)\\z", RegexOptions.CultureInvariant);
        static readonly Regex SHA8 = new Regex("^[0-9a-f]{8}", RegexOptions.CultureInvariant);
        static readonly Regex CS64 = new Regex("^[0-9a-f]{64}\\z", RegexOptions.CultureInvariant);
        static readonly Regex PREF_KEY = new Regex("^[A-Za-z0-9._-]{1,64}\\z", RegexOptions.CultureInvariant);
        static readonly Regex ANY_WS = new Regex(
            "[ \\t\\n\\u000B\\f\\r\\u00A0\\u1680\\u2000-\\u200A\\u2028\\u2029\\u202F\\u205F\\u3000\\uFEFF]",
            RegexOptions.CultureInvariant);

        static string Slice(string s, double max) => s.Length <= max ? s : s.Substring(0, (int)max);

        static double? Num(object v) => v is double d && Finite(d) ? d : (double?)null;

        static string StrN(object v, double max = 64) => v is string s ? Slice(s, max) : null;

        static Dictionary<string, object> Pick(object obj, params string[] keys)
        {
            if (!IsObj(obj)) return null;
            var d = (Dictionary<string, object>)obj;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in keys)
                if (d.ContainsKey(k)) outp[k] = d[k];
            return outp;
        }

        /// <summary>插件可以看到的 `m.public`。[ASSUMED] 允许清单——没有隐藏 boss、手牌与 token。</summary>
        public static Dictionary<string, object> SubsetPublic(object pub)
        {
            if (!IsObj(pub)) return null;
            var d = (Dictionary<string, object>)pub;
            var players = new List<object>();
            if (Get(d, "players") is List<object> pl)
                foreach (var p in pl.Take(8))
                    players.Add(Pick(p, "playerId", "seat", "name", "alive", "lp", "shopLevel")
                                ?? new Dictionary<string, object>(StringComparer.Ordinal));
            return KitShared.M(
                "phase", StrN(Get(d, "phase"), 32),
                "round", Num(Get(d, "round")),
                "lastRound", Num(Get(d, "lastRound")),
                "modeId", StrN(Get(d, "modeId"), 64),
                "difficulty", StrN(Get(d, "difficulty"), 32),
                "paused", Equals(Get(d, "paused"), true),
                "players", players);
        }

        static Dictionary<string, object> CardOf(object c)
            => Pick(c, "uid", "kind", "id", "chessId", "level")
               ?? new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>插件可以看到的玩家自己的 `m.private`。[ASSUMED] 允许清单。</summary>
        public static Dictionary<string, object> SubsetPrivate(object priv)
        {
            if (!IsObj(priv)) return null;
            var d = (Dictionary<string, object>)priv;
            object shop = null;
            if (Get(d, "shop") is Dictionary<string, object> shopIn)
            {
                var slots = new List<object>();
                if (Get(shopIn, "slots") is List<object> sl)
                    foreach (var s in sl.Take(16))
                        slots.Add(Pick(s, "kind", "id", "price", "sold")
                                  ?? new Dictionary<string, object>(StringComparer.Ordinal));
                shop = KitShared.M("level", Num(Get(shopIn, "level")), "slots", slots);
            }
            var hand = new List<object>();
            if (Get(d, "hand") is List<object> hl) foreach (var c in hl.Take(16)) hand.Add(CardOf(c));
            var board = new List<object>();
            if (Get(d, "board") is List<object> bl) foreach (var c in bl.Take(32)) board.Add(CardOf(c));
            var bonds = new List<object>();
            if (Get(d, "bonds") is List<object> bol)
                foreach (var b in bol.Take(32))
                    bonds.Add(Pick(b, "bondId", "count", "tier")
                              ?? new Dictionary<string, object>(StringComparer.Ordinal));
            return KitShared.M(
                "playerId", StrN(Get(d, "playerId")),
                "seat", Num(Get(d, "seat")),
                "alive", Equals(Get(d, "alive"), true),
                "lp", Num(Get(d, "lp")),
                "funds", Num(Get(d, "funds")),
                "bandId", StrN(Get(d, "bandId")),
                "ready", Equals(Get(d, "ready"), true),
                "shop", shop,
                "hand", hand,
                "board", board,
                "stats", Pick(Get(d, "stats"), "dmgDealt", "kills", "leaks", "gold"),
                "bonds", bonds);
        }

        static double? FiniteAt(List<object> arr, int i)
            => i < arr.Count && arr[i] is double d && Finite(d) ? d : (double?)null;

        /// <summary>战斗事件退化成纯字段。元组按位置映射（绝不「第一个数字」）。</summary>
        public static Dictionary<string, object> SanitizeEvent(object ev)
        {
            if (ev is List<object> arr)
            {
                var tag = arr.Count > 0 ? arr[0] : null;
                if (!(tag is string tagS) || tagS.Length == 0) return null;
                var t = Slice(tagS, 32);
                var o = new Dictionary<string, object>(StringComparer.Ordinal) { ["t"] = t };
                if (TUPLE_FIELDS.TryGetValue(t, out var spec))
                    foreach (var field in spec)
                    {
                        var n = FiniteAt(arr, field.idx);
                        if (n.HasValue) o[field.name] = n.Value;
                    }
                if ((t == "dmg" || t == "atk") && arr.Count > 3 && arr[3] is string kind)
                    o["kind"] = Slice(kind, 32);
                if (t == "dmg" && arr.Count > 4 && Equals(arr[4], "r")) o["crit"] = true;
                return o;
            }
            if (!IsObj(ev)) return null;
            var d = (Dictionary<string, object>)ev;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in EVENT_KEYS)
            {
                var v = Get(d, k);
                if (v is string vs) outp[k] = Slice(vs, 64);
                else if (v is double dv && Finite(dv)) outp[k] = dv;
                else if (v is bool b) outp[k] = b;
            }
            return outp.Count > 0 ? outp : null;
        }

        sealed class TruncFlag { public bool truncated; }

        /// <summary>纯数据克隆：字符串 120、数组 32、对象 24 键、深度 4；超限时把 truncated 置真。</summary>
        static object PlainClone(object v, int depth, HashSet<object> seen, TruncFlag flag)
        {
            if (v == null) return Undefined;
            if (depth > 4) { flag.truncated = true; return Undefined; }
            if (v is string s)
            {
                if (s.Length > 120) { flag.truncated = true; return s.Substring(0, 120); }
                return s;
            }
            if (v is double d) return Finite(d) ? d : Undefined;
            if (v is bool b) return b;
            if (!(v is Dictionary<string, object> || v is List<object>)) return Undefined;
            if (seen.Contains(v)) return Undefined;
            seen.Add(v);
            if (v is List<object> list)
            {
                if (list.Count > 32) flag.truncated = true;
                var a = new List<object>();
                foreach (var x in list.Take(32))
                {
                    var c = PlainClone(x, depth + 1, seen, flag);
                    if (!ReferenceEquals(c, Undefined)) a.Add(c);
                }
                return a;
            }
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            int kept = 0;
            foreach (var kv in (Dictionary<string, object>)v)
            {
                if (kv.Key == "__proto__" || kv.Key == "constructor" || kv.Key == "prototype") continue;
                kept++;
                if (kept > 24) { flag.truncated = true; break; }
                var c = PlainClone(kv.Value, depth + 1, seen, flag);
                if (!ReferenceEquals(c, Undefined)) o[kv.Key] = c;
            }
            return o;
        }

        /// <summary>战斗推送：事件净化 + 快照克隆（超过 48 KB 的文本省略，truncated 置真）。</summary>
        public static Dictionary<string, object> BattlePayload(Dictionary<string, object> part)
        {
            var list = new List<object>();
            if (Get(part, "events") is List<object> events)
                foreach (var e in events)
                {
                    var s = SanitizeEvent(e);
                    if (s != null) list.Add(s);
                }
            if (list.Count > (double)UI_LIMITS["battleBatch"])
                list = list.Skip(list.Count - (int)(double)UI_LIMITS["battleBatch"]).ToList();
            object snapOut = null;
            bool truncated = false;
            var snap = Get(part, "snap");
            if (snap != null && (snap is Dictionary<string, object> || snap is List<object>))
            {
                var flag = new TruncFlag();
                var cloned = PlainClone(snap, 0, new HashSet<object>(RefEq.Instance), flag);
                if (cloned is Dictionary<string, object> cd && Equals(Get(cd, "t"), "b.snap")) cd.Remove("t");
                string text;
                try { text = Notices.Stringify(cloned); }
                catch { text = ""; }
                if (text.Length > 0 && text.Length <= (double)UI_LIMITS["snapshotBytes"]) snapOut = cloned;
                else truncated = true;
                if (flag.truncated) truncated = true;
            }
            return KitShared.M(
                "v", UI_API, "t", "battle",
                "fieldId", StrN(Get(part, "fieldId")),
                "gt", Num(Get(part, "gt")),
                "events", list, "snap", snapOut, "truncated", truncated);
        }

        /// <summary>一个插件文件的 iframe `src`：`/p/<id>/<hash8>/<entry>`。</summary>
        public static string FramePageUrl(object id, object entry, object sha256)
        {
            if (!Manifests.IsPluginId(id) || !(entry is string es) || !Manifests.IsPackPath(es)
                || !(sha256 is string sha) || !SHA8.IsMatch(sha))
                return null;
            var path = "/p/" + (string)id + "/" + sha.Substring(0, 8) + "/" + es;
            return FrameEntryAllowed(id, path) ? path : null;
        }

        /// <summary>宿主对 iframe 第 N 次 `load`（从 1 起）的处理。</summary>
        public static string FrameLoadDecision(object loadCount)
            => loadCount is double d && d == 1 ? "entry" : "destroy";

        /// <summary>宿主可以加载的 frame 入口：同站路径、同 id、hash8、.html，没有 scheme / `..` / 第二个主机。</summary>
        public static bool FrameEntryAllowed(object id, object entry)
        {
            if (!Manifests.IsPluginId(id) || !(entry is string es)) return false;
            if (es.Contains("\\") || es.Contains("..") || es.Contains("?") || es.Contains("#")
                || es.Contains("//") || ANY_WS.IsMatch(es))
                return false;
            var m = FRAME_ENTRY.Match(es);
            return m.Success && m.Groups[1].Value == (string)id && Manifests.IsPackPath(m.Groups[3].Value);
        }

        /// <summary>房间座位、内容身份与插件 id。null 空洞保留，所以 4 座房间长度是 4。</summary>
        public static Dictionary<string, object> SubsetRoom(object room)
        {
            if (!IsObj(room)) return null;
            var d = (Dictionary<string, object>)room;
            bool hasSeats = Get(d, "seats") is List<object>;
            List<object> plugins = null;
            var content = Get(d, "content");
            var listed = IsObj(content) && Get(content, "plugins") is List<object> ? (List<object>)Get(content, "plugins") : null;
            if (listed != null)
            {
                plugins = new List<object>();
                foreach (var p in listed)
                {
                    if (plugins.Count >= 32) break;
                    var pid = IsObj(p) && Get(p, "id") is string pis ? pis : p is string ps ? ps : "";
                    if (pid.Length == 0 || IsIntentType(pid)) continue;
                    plugins.Add(Slice(pid, 64));
                }
            }
            if (!hasSeats && plugins == null) return null;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (IsObj(content) && Get(content, "cs") is string cs && CS64.IsMatch(cs)) outp["cs"] = cs;
            if (hasSeats)
            {
                var seats = new List<object>();
                foreach (var s in ((List<object>)Get(d, "seats")).Take(8))
                {
                    if (!IsObj(s)) { seats.Add(null); continue; }
                    var row = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (Get(s, "seat") is double seat && Finite(seat)) row["seat"] = seat;
                    if (Get(s, "playerId") is string playerId) row["playerId"] = Slice(playerId, 64);
                    if (Get(s, "name") is string name) row["name"] = Slice(name, 64);
                    if (Get(s, "isBot") is bool isBot) row["isBot"] = isBot;
                    if (Get(s, "ready") is bool ready) row["ready"] = ready;
                    if (Get(s, "connected") is bool connected) row["connected"] = connected;
                    seats.Add(row);
                }
                outp["seats"] = seats;
            }
            if (plugins != null) outp["plugins"] = plugins;
            return outp;
        }

        /// <summary>结算界面已经显示的统计。阵容、diy、seed 与隐藏 boss id 不复制。</summary>
        public static Dictionary<string, object> SubsetResult(object result)
        {
            if (!IsObj(result)) return null;
            var d = (Dictionary<string, object>)result;
            var players = new List<object>();
            if (Get(d, "players") is List<object> pl)
                foreach (var p in pl.Take(8))
                {
                    if (!IsObj(p)) { players.Add(new Dictionary<string, object>(StringComparer.Ordinal)); continue; }
                    var statsIn = Get(p, "stats") is Dictionary<string, object> si
                        ? si : new Dictionary<string, object>(StringComparer.Ordinal);
                    var stats = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var k in RESULT_STATS)
                    {
                        var n = Num(Get(statsIn, k));
                        if (n.HasValue) stats[k] = n.Value;
                    }
                    var row = KitShared.M(
                        "playerId", StrN(Get(p, "playerId")),
                        "seat", Num(Get(p, "seat")),
                        "name", StrN(Get(p, "name")),
                        "isBot", Equals(Get(p, "isBot"), true),
                        "left", Equals(Get(p, "left"), true),
                        "alive", Equals(Get(p, "alive"), true),
                        "victory", Equals(Get(p, "victory"), true),
                        "roundsPassed", Num(Get(p, "roundsPassed")),
                        "creditedKills", Num(Get(p, "creditedKills")),
                        "eliminatedRound", Num(Get(p, "eliminatedRound")),
                        "lp", Num(Get(p, "lp")),
                        "bandId", StrN(Get(p, "bandId")),
                        "stats", stats);
                    if (Get(p, "title") is string title) row["title"] = Slice(title, 64);
                    var trophies = Num(Get(p, "trophies"));
                    if (trophies.HasValue) row["trophies"] = trophies.Value;
                    var reward = Num(Get(p, "reward"));
                    if (reward.HasValue) row["reward"] = reward.Value;
                    players.Add(row);
                }
            return KitShared.M(
                "victory", Equals(Get(d, "victory"), true),
                "roundsPassed", Num(Get(d, "roundsPassed")),
                "hiddenReached", Equals(Get(d, "hiddenReached"), true),
                "hiddenCleared", Equals(Get(d, "hiddenCleared"), true),
                "reason", StrN(Get(d, "reason")),
                "teamLp", Num(Get(d, "teamLp")),
                "modeId", StrN(Get(d, "modeId")),
                "difficulty", StrN(Get(d, "difficulty"), 32),
                "stageId", StrN(Get(d, "stageId")),
                "bossId", StrN(Get(d, "bossId")),
                "durationMs", Num(Get(d, "durationMs")),
                "players", players);
        }

        /// <summary>第一次变化立即发送（lastAt 为 null）；之后间隔内的变化等剩下的时间。</summary>
        public static Dictionary<string, object> NetSlot(object lastAt, object now, object intervalMs)
        {
            double interval = intervalMs is double iv && iv > 0 ? iv : 1000;
            if (lastAt == null || !(now is double n) || !Finite(n))
                return KitShared.M("send", true, "wait", 0.0);
            double elapsed = n - (double)lastAt;
            if (elapsed >= interval) return KitShared.M("send", true, "wait", 0.0);
            return KitShared.M("send", false, "wait", Math.Max(0, interval - elapsed));
        }

        static object ScalarPref(object v)
        {
            if (v is string s) return Slice(s, 4096);
            if (v is double d && Finite(d)) return d;
            if (v is bool b) return b;
            return Undefined;
        }

        public static Dictionary<string, object> HostWelcome(object id, List<object> slots, object info)
        {
            var msg = KitShared.M("v", UI_API, "t", "welcome", "id", id, "slots", new List<object>(slots ?? new List<object>()));
            if (!IsObj(info)) return msg;
            var d = (Dictionary<string, object>)info;
            if (Get(d, "version") is double version && Finite(version)) msg["version"] = version;
            if (Get(d, "lang") is string lang && lang.Length > 0) msg["lang"] = Slice(lang, 16);
            if (Get(d, "cs") is string cs && CS64.IsMatch(cs)) msg["cs"] = cs;
            if (Get(d, "plugins") is List<object> plugins)
                msg["plugins"] = plugins.Where(x => x is string xs && !IsIntentType(xs)).Take(32)
                    .Select(x => (object)Slice((string)x, 64)).ToList();
            if (Get(d, "prefs") is Dictionary<string, object> prefsIn)
            {
                var prefs = new Dictionary<string, object>(StringComparer.Ordinal);
                int n = 0;
                foreach (var kv in prefsIn)
                {
                    if (n >= 32) break;
                    var k = kv.Key;
                    if (k == "__proto__" || k == "constructor" || k == "prototype" || k.Contains("..") || IsIntentType(k))
                        continue;
                    if (!PREF_KEY.IsMatch(k)) continue;
                    var v = ScalarPref(kv.Value);
                    if (ReferenceEquals(v, Undefined)) continue;
                    prefs[k] = v;
                    n++;
                }
                msg["prefs"] = prefs;
            }
            return msg;
        }

        public static Dictionary<string, object> HostState(object pub, object priv)
        {
            return KitShared.M("v", UI_API, "t", "state", "public", SubsetPublic(pub), "private", SubsetPrivate(priv));
        }

        public static Dictionary<string, object> HostState(object pub, object priv, object room)
        {
            var msg = HostState(pub, priv);
            var sub = SubsetRoom(room);
            if (sub != null) msg["room"] = sub;
            else if (room == null) msg["room"] = null;
            return msg;
        }

        public static Dictionary<string, object> HostResult(object result)
            => KitShared.M("v", UI_API, "t", "result", "result", SubsetResult(result));

        /// <summary>连接快照。延迟字段是 `rtt`（store 里的 `ping` 是客户端意图，不采用）。</summary>
        public static Dictionary<string, object> HostNet(object conn)
        {
            var c = IsObj(conn) ? (Dictionary<string, object>)conn : new Dictionary<string, object>(StringComparer.Ordinal);
            object err = null;
            if (Get(c, "lastError") is Dictionary<string, object> le)
            {
                var code = Get(le, "code") is string cds ? Slice(cds, 64) : "";
                var textV = Get(le, "text") is string tds ? Slice(tds, 120) : "";
                err = KitShared.M("code", code, "text", textV);
            }
            var errOut = err as Dictionary<string, object>;
            bool keepErr = errOut != null
                           && (((string)errOut["code"]).Length > 0 || ((string)errOut["text"]).Length > 0);
            return KitShared.M(
                "v", UI_API,
                "t", "net",
                "status", StrN(Get(c, "status"), 32),
                "attempt", Get(c, "attempt") is double attempt && Finite(attempt) ? attempt : 0.0,
                "retryAt", Num(Get(c, "retryAt")),
                "rtt", Num(Get(c, "ping")),
                "lastError", keepErr ? err : null);
        }

        public static Dictionary<string, object> HostRejected(object reason)
            => KitShared.M("v", UI_API, "t", "rejected", "reason", reason);

        public static Dictionary<string, object> HostLimit(object reason, object text = null)
        {
            var msg = KitShared.M("v", UI_API, "t", "limit", "reason", reason);
            if (text is string s && s.Length > 0) msg["text"] = s;
            return msg;
        }
    }
}
