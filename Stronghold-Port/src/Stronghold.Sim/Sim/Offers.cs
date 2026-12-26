// Stronghold.Sim / Offers.cs
//
// 逐行移植自原工程 shared/plugins/offers.js：manifest 2 的 `offers` 部分（交互窗口声明）。
// 纯数据：只读取与校验文件，从不运行插件代码，也不接触对局。窗口的生命周期（open → collect → deadline → settle）
// 是引擎代码；这里只有轮次表达式、牌面与效果原语。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Offers
    {
        /// <summary>本部分对应的 manifest 字段与权限（manifest.js 的 PARTS / PERMISSIONS）。</summary>
        public const string OFFERS_PART = "offers";
        public const string OFFERS_PERMISSION = "offers";

        /// <summary>本实现读取的 `offer` 文件版本；文件的 `offer` 必须等于它。</summary>
        public const double OFFER_FILE_VERSION = 1;

        /// <summary>窗口可以打开的时机（相对对局流程），都是上游自己的时刻。</summary>
        public static readonly List<object> OFFER_WHEN = new List<object> { "battleCheck", "prep" };
        /// <summary>宿主关窗之前等谁。</summary>
        public static readonly List<object> OFFER_QUORUM = new List<object> { "all", "majority", "none" };
        /// <summary>截止时窗口仍开着，宿主做什么。</summary>
        public static readonly List<object> OFFER_TIMEOUT = new List<object> { "auto", "bot", "skip" };
        /// <summary>窗口可以扣住到关闭的批次。</summary>
        public static readonly List<object> OFFER_DEFER = new List<object> { "prepSettle" };
        /// <summary>一次选择施加的封闭效果原语集合（结算时不跑插件代码）：每项是单键对象。</summary>
        public static readonly List<object> OFFER_EFFECTS = new List<object>
        {
            "funds", "pendingFunds", "freeRefresh", "layers", "item", "chess",
        };
        /// <summary>[ASSUMED] 小而统一的 JSON 选项池与符号图标；没有脚本、URL、权重或动态来源。</summary>
        public static readonly List<object> OFFER_ICONS = new List<object> { "funds", "layers", "item", "chess", "refresh" };
        public const double OFFER_CARDS_MAX = 128;
        /// <summary>延迟批次里尽力而为的标记名，用于消息：绝不是路径，也绝不是代码。</summary>
        public static readonly List<object> OFFER_NAMES = new List<object> { "enemy", "player" };

        /// <summary>
        /// 轮次表达式的合理性上限。它不是某个模式的最后一轮（那是模式自己的数据，本模块从不读取），
        /// 只是让表达式有限，且远高于所有官方轮数。
        /// </summary>
        public const double OFFER_ROUND_MAX = 99;

        // shared/plugins/limits.js：这里用到的两个上限。
        const double MAX_WINDOW_SEC = PluginLimits.PLUGIN_OFFERS_MAX_WINDOW_SEC;
        const double OFFER_SLOTS_MAX = PluginLimits.PLUGIN_OFFER_SLOTS;

        static readonly Regex OFFER_ID = new Regex("^[a-z0-9][a-z0-9-]{0,31}$", RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;

        static bool IsInteger(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static bool Int(object v, double min, double max) => IsInteger(v) && (double)v >= min && (double)v <= max;

        static bool IsJsWs(char c)
            => c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\f' || c == '\v'
               || c == '\u00a0' || c == '\u1680' || (c >= '\u2000' && c <= '\u200a')
               || c == '\u2028' || c == '\u2029' || c == '\u202f' || c == '\u205f' || c == '\u3000' || c == '\ufeff';

        /// <summary>JS 的 String.prototype.trim（空白集合与 .NET 不同）。</summary>
        static string JsTrim(string s)
        {
            int a = 0, b = s.Length - 1;
            while (a <= b && IsJsWs(s[a])) a++;
            while (b >= a && IsJsWs(s[b])) b--;
            return s.Substring(a, b - a + 1);
        }

        static string Num(object v) => GameLogicShared.JsNum((double)v);

        /// <summary>模板里的 `${v}`（只出现数字、字符串与 null）。</summary>
        static string Str(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            if (v is bool b) return b ? "true" : "false";
            return "null";
        }

        /// <summary>JS 的 ToNumber（关系比较用；只用于窗口槽位数这类已验证的数值）。</summary>
        static double ToNum(object v)
        {
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v == null) return 0;
            if (v is string s)
                return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            return double.NaN;
        }

        /// <summary>JS 的 Object.keys（字符串按 UTF-16 下标）。</summary>
        static List<string> JsKeys(object v)
        {
            if (v is Dictionary<string, object> d) return d.Keys.ToList();
            if (v is List<object> l) return Enumerable.Range(0, l.Count).Select(i => i.ToString()).ToList();
            if (v is string s) return Enumerable.Range(0, s.Length).Select(i => i.ToString()).ToList();
            return new List<string>();
        }

        /// <summary>
        /// 检查 `when.rounds` 表达式（窗口打开的轮次集合）。缺省表示每一轮。
        /// 不是表达式时返回 null，否则返回宿主用 roundsMatch 求值的规范形式。
        /// </summary>
        public static Dictionary<string, object> ReadRounds(object v)
        {
            if (v is string s) return s == "any" ? KitShared.M("kind", "list", "rounds", new List<object>()) : null;
            if (v is List<object> arr)
            {
                if (arr.Count == 0 || arr.Count > 64) return null;
                var rounds = new List<object>();
                foreach (var r in arr)
                {
                    if (!Int(r, 1, OFFER_ROUND_MAX)) return null;
                    if (!rounds.Any(x => Equals(x, r))) rounds.Add(r);
                }
                var sorted = rounds.Select(x => (double)x).OrderBy(x => x).Cast<object>().ToList();
                return KitShared.M("kind", "list", "rounds", sorted);
            }
            if (IsObj(v))
            {
                var o = (Dictionary<string, object>)v;
                var keys = o.Keys.ToList();
                if (keys.Count == 1 && keys[0] == "every" && Int(Get(o, "every"), 1, 32))
                    return KitShared.M("kind", "every", "every", Get(o, "every"));
                if (keys.Count == 2 && o.ContainsKey("from") && o.ContainsKey("to")
                    && Int(Get(o, "from"), 1, OFFER_ROUND_MAX) && Int(Get(o, "to"), 1, OFFER_ROUND_MAX)
                    && (double)Get(o, "from") <= (double)Get(o, "to"))
                    return KitShared.M("kind", "range", "from", Get(o, "from"), "to", Get(o, "to"));
            }
            return null;
        }

        /// <summary>这个表达式在 `round` 轮是否打开？宿主每轮问一次；这里没有特殊对待的轮次。</summary>
        public static bool RoundsMatch(Dictionary<string, object> rounds, object round)
        {
            if (rounds == null || !IsInteger(round) || (double)round < 1) return false;
            var kind = Get(rounds, "kind") as string;
            if (kind == "every") return (double)round % (double)Get(rounds, "every") == 0;
            if (kind == "range")
                return (double)round >= (double)Get(rounds, "from") && (double)round <= (double)Get(rounds, "to");
            // 'list'：空列表就是 "any" 的写法，每一轮
            var list = Get(rounds, "rounds") as List<object> ?? new List<object>();
            return list.Count == 0 || list.Any(x => Equals(x, round));
        }

        /// <summary>表达式的可读形式（消息、目录行——从不解析回来）。</summary>
        public static string RoundsText(Dictionary<string, object> rounds)
        {
            if (rounds == null) return "";
            var kind = Get(rounds, "kind") as string;
            if (kind == "every") return "every " + Num(Get(rounds, "every"));
            if (kind == "range") return Num(Get(rounds, "from")) + "–" + Num(Get(rounds, "to"));
            var list = Get(rounds, "rounds") as List<object> ?? new List<object>();
            return list.Count > 0 ? string.Join(", ", list.Select(Num)) : "any";
        }

        /// <summary>一个效果原语的问题，或 null。纯函数：是否致命由调用方决定。</summary>
        public static string EffectProblem(object effect, string at)
        {
            if (!IsObj(effect)) return at + ": not an object";
            var e = (Dictionary<string, object>)effect;
            var keys = e.Keys.ToList();
            if (keys.Count != 1 || !OFFER_EFFECTS.Contains(keys[0]))
                return at + ": one of " + string.Join(", ", OFFER_EFFECTS);
            var kind = keys[0];
            var v = e[kind];
            var bad = at + "." + kind + ": wrong value";
            // [ASSUMED] 只给资源：每次选择最多 1000 资金、999 层、6 次刷新或一条记录。
            if (kind == "funds" || kind == "pendingFunds") return Int(v, 0, 1000) ? null : bad;
            if (kind == "freeRefresh") return Int(v, 1, OFFER_SLOTS_MAX) ? null : bad;
            if (kind == "layers")
            {
                if (!IsObj(v)) return bad;
                var lv = (Dictionary<string, object>)v;
                return lv.Count == 2 && Get(lv, "bond") is string bond && bond.Length <= 64
                       && Int(Get(lv, "count"), 1, 999)
                    ? null
                    : bad;
            }
            if (kind == "item" || kind == "chess")
                return v is string s && s.Length <= 64 && JsTrim(s).Length > 0 ? null : bad;
            return bad;
        }

        /// <summary>读一个 JSON 数组（或 {cards:[...]}）；每个渲染槽都必须有校验过的载荷与效果。</summary>
        public static Dictionary<string, object> ReadOfferCards(object raw, Dictionary<string, object> offer)
        {
            var cards = raw is List<object> direct ? direct : Get(raw, "cards") as List<object>;
            var problems = new List<object>();
            void Bad(string path, string message) => problems.Add(DataUtils.Problem("PLUGIN_OFFER_SHAPE", path, message));
            bool hasSlots = offer != null && offer.ContainsKey("slots");
            double slotsNum = hasSlots ? ToNum(offer["slots"]) : double.NaN;
            string slotsText = hasSlots ? Str(offer["slots"]) : "undefined";
            if (cards == null || cards.Count < slotsNum || cards.Count > OFFER_CARDS_MAX)
            {
                Bad("options.source", "expected " + slotsText + "–" + Num(OFFER_CARDS_MAX) + " cards");
                return KitShared.M("cards", new List<object>(), "problems", problems);
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var outp = new List<object>();
            for (int i = 0; i < cards.Count; i++)
            {
                var at = "cards[" + i + "]";
                if (!IsObj(cards[i]))
                {
                    Bad(at, "card must be an object");
                    outp.Add(null);
                    continue;
                }
                var c = (Dictionary<string, object>)cards[i];
                var cid = Get(c, "id");
                if (!(cid is string cidS) || !OFFER_ID.IsMatch(cidS) || ids.Contains(cidS))
                    Bad(at + ".id", "unique card id required");
                if (cid is string cidAdd) ids.Add(cidAdd);
                foreach (var pair in new[] { ("name", 80.0), ("desc", 240.0) })
                {
                    var val = Get(c, pair.Item1);
                    if (!(val is string text) || JsTrim(text).Length == 0 || text.Length > pair.Item2)
                        Bad(at + "." + pair.Item1,
                            "nonempty text, at most " + Num(pair.Item2) + " characters");
                }
                if (!OFFER_ICONS.Contains(Get(c, "icon")))
                    Bad(at + ".icon", "one of " + string.Join(", ", OFFER_ICONS));
                object effect = c.ContainsKey("apply") && c["apply"] != null ? c["apply"] : Get(offer, "apply");
                var err = EffectProblem(effect, at + ".apply");
                if (err != null) Bad(at + ".apply", err);
                outp.Add(KitShared.M(
                    "id", Get(c, "id"), "name", Get(c, "name"), "desc", Get(c, "desc"),
                    "icon", Get(c, "icon"), "effect", effect));
            }
            return KitShared.M("cards", problems.Count > 0 ? new List<object>() : outp, "problems", problems);
        }

        /// <summary>读取并校验一个 `offers/&lt;id&gt;.json` 文件。纯函数。</summary>
        public static Dictionary<string, object> ReadOfferFile(object raw, string pluginId = "", string rel = "")
        {
            var problems = new List<object>();
            var warnings = new List<object>();
            var rawObj = raw as Dictionary<string, object>;
            var id = rel.Length > 0 ? rel
                : rawObj != null && rawObj.TryGetValue("id", out var rid) && rid is string ridS ? ridS
                : "";
            var where = id.Length > 0 ? "\"" + id + "\"" : "offer";
            void P(string code, string path, string message)
                => problems.Add(KitShared.M("code", code, "path", path, "message", message));
            void W(string code, string path, string message)
                => warnings.Add(KitShared.M("code", code, "path", path, "message", message));
            Dictionary<string, object> Item(string code, string message)
            {
                P(code, where, message);
                return KitShared.M("offer", null, "problems", problems, "warnings", warnings);
            }

            if (!IsObj(raw)) return Item("PLUGIN_OFFER_SHAPE", where + ": not a JSON object");
            var o = (Dictionary<string, object>)raw;
            if (!(Get(o, "offer") is double ver) || ver != OFFER_FILE_VERSION)
                P("PLUGIN_OFFER_SHAPE", "offer",
                    "\"offer\": " + (o.ContainsKey("offer") ? Notices.Stringify(o["offer"]) : "undefined")
                    + " is not " + Num(OFFER_FILE_VERSION));
            var fileId = Get(o, "id") is string idRaw ? JsTrim(idRaw) : "";
            if (!OFFER_ID.IsMatch(fileId))
                P("PLUGIN_OFFER_SHAPE", "id",
                    "\"id\" is 1–32 lower-case letters, digits and - (it names the window in messages and messages of the room)");

            // `when`：时机与轮次。`at` 选一个上游时刻；`rounds` 是轮次号上的表达式。
            object at0 = null;
            Dictionary<string, object> rounds = null;
            if (!IsObj(Get(o, "when")))
                P("PLUGIN_OFFER_SHAPE", "when",
                    "\"when\" is { \"at\": [\"battleCheck\" | \"prep\", …], \"rounds\"?: … }");
            else
            {
                var when = (Dictionary<string, object>)Get(o, "when");
                List<object> list;
                var atRaw = Get(when, "at");
                if (atRaw is List<object> atList) list = atList;
                else if (!when.ContainsKey("at")) list = new List<object>();
                else list = new List<object> { atRaw };
                var bad = list.Where(x => !OFFER_WHEN.Contains(x)).ToList();
                bool dup = list.Distinct().Count() != list.Count;
                if (list.Count == 0 || bad.Count > 0 || dup)
                    P("PLUGIN_OFFER_SHAPE", "when.at",
                        "\"when.at\" is one or more of " + string.Join(", ", OFFER_WHEN.Select(x => "\"" + x + "\"")));
                else at0 = OFFER_WHEN.Where(x => list.Contains(x)).ToList();
                if (when.ContainsKey("rounds"))
                {
                    rounds = ReadRounds(Get(when, "rounds"));
                    if (rounds == null)
                        P("PLUGIN_OFFER_ROUNDS", "when.rounds",
                            "\"when.rounds\" is a list of rounds 1–" + Num(OFFER_ROUND_MAX)
                            + ", \"any\", { \"every\": N } or { \"from\": R, \"to\": R }");
                }
                else rounds = KitShared.M("kind", "list", "rounds", new List<object>());
                foreach (var k in when.Keys)
                    if (k != "at" && k != "rounds")
                        W("PLUGIN_OFFER_SHAPE", "when." + k,
                            "\"when." + k + "\" is not a field of \"when\" (ignored)");
            }
            var windowSec = o.ContainsKey("windowSec") ? o["windowSec"] : (object)0.0;
            if (!Int(windowSec, 0, MAX_WINDOW_SEC))
                P("PLUGIN_OFFER_SHAPE", "windowSec",
                    "\"windowSec\" is 0–" + Num(MAX_WINDOW_SEC)
                    + " whole seconds (0 opens no window and holds nothing back)");
            var quorum = o.ContainsKey("quorum") ? o["quorum"] : (object)"none";
            if (!OFFER_QUORUM.Contains(quorum))
                P("PLUGIN_OFFER_SHAPE", "quorum",
                    "\"quorum\" is one of " + string.Join(", ", OFFER_QUORUM.Select(x => "\"" + x + "\"")));
            var onTimeout = o.ContainsKey("onTimeout") ? o["onTimeout"] : (object)"auto";
            if (!OFFER_TIMEOUT.Contains(onTimeout))
                P("PLUGIN_OFFER_SHAPE", "onTimeout",
                    "\"onTimeout\" is one of " + string.Join(", ", OFFER_TIMEOUT.Select(x => "\"" + x + "\"")));
            var defer = o.ContainsKey("defer") ? o["defer"] : new List<object>();
            if (!(defer is List<object> deferList) || deferList.Any(x => !OFFER_DEFER.Contains(x))
                || deferList.Distinct().Count() != deferList.Count)
                P("PLUGIN_OFFER_SHAPE", "defer",
                    "\"defer\" is a list of " + string.Join(", ", OFFER_DEFER.Select(x => "\"" + x + "\""))
                    + " (the batches the host holds back while the window is open)");
            var slots = o.ContainsKey("slots") ? o["slots"] : (object)1.0;
            if (!Int(slots, 1, OFFER_SLOTS_MAX))
                P("PLUGIN_OFFER_SHAPE", "slots",
                    "\"slots\" is 1–" + Num(OFFER_SLOTS_MAX)
                    + " (the same cap as the host's own pick-one offers)");
            object refresh = null;
            if (o.ContainsKey("refresh"))
            {
                var r = o["refresh"];
                bool ok = IsObj(r) && Int(Get(r, "perSlot"), 0, 2)
                          && ((Dictionary<string, object>)r).Keys.All(k => k == "perSlot");
                if (!ok)
                    P("PLUGIN_OFFER_SHAPE", "refresh",
                        "\"refresh\" is { \"perSlot\": 0–2 } (how many times a player may redraw one slot)");
                else refresh = KitShared.M("perSlot", Get(r, "perSlot"));
            }
            // [ASSUMED] 共享的敌人 / 玩家池还没有声明式效果语义；拒绝而不是忽略。
            object shared = null;
            if (o.ContainsKey("shared"))
                P("PLUGIN_OFFER_SHAPE", "shared", "shared option pools are not supported");
            // 只支持本地 JSON 牌池；注册表读取并哈希这个传递来源。
            object options = null;
            var optsRaw = Get(o, "options");
            if (!IsObj(optsRaw) || !(Get(optsRaw, "source") is string) || JsTrim((string)Get(optsRaw, "source")).Length == 0)
                P("PLUGIN_OFFER_SHAPE", "options",
                    "\"options\" is { \"source\": \"<file inside the plugin folder>\" }");
            else
            {
                var src = JsTrim((string)Get(optsRaw, "source"));
                if (src.Contains("..") || src.StartsWith("/", StringComparison.Ordinal)
                    || src.Contains("\\") || src.Contains(":"))
                    P("PLUGIN_OFFER_SHAPE", "options.source",
                        "\"options.source\": " + Notices.Stringify(src)
                        + " is not a path inside the plugin folder");
                else if (!src.EndsWith(".json", StringComparison.Ordinal))
                    P("PLUGIN_OFFER_SHAPE", "options.source",
                        "\"options.source\": " + src + " is not a .json file");
                else options = KitShared.M("source", src);
                foreach (var k in JsKeys(optsRaw))
                    if (k != "source" && k != "tiers")
                        W("PLUGIN_OFFER_SHAPE", "options." + k,
                            "\"options." + k + "\" is not a field of \"options\" (ignored)");
                if (IsObj(optsRaw) && ((Dictionary<string, object>)optsRaw).ContainsKey("tiers"))
                    W("PLUGIN_OFFER_SHAPE", "options.tiers",
                        "\"options.tiers\" is not read by this build (rounds pick the window: \"when.rounds\")");
            }
            // 没有自己 apply 原语的牌面的可选回退。绝不是脚本或 SDK 回调。
            if (o.ContainsKey("apply"))
            {
                var message = EffectProblem(o["apply"], "apply");
                if (message != null)
                    P("PLUGIN_OFFER_SHAPE", "apply",
                        "\"apply\": " + message + " (a pick applies one effect primitive, never code)");
            }
            var fields = new[]
            {
                "offer", "id", "when", "windowSec", "quorum", "onTimeout", "defer", "slots",
                "refresh", "shared", "options", "apply",
            };
            foreach (var k in o.Keys)
                if (!fields.Contains(k))
                    W("PLUGIN_OFFER_SHAPE", k, "\"" + k + "\" is not a field of an offer (ignored)");
            if (problems.Count > 0)
                return KitShared.M("offer", null, "problems", problems, "warnings", warnings);
            var offer = KitShared.M(
                "id", fileId, "rel", rel, "pluginId", pluginId,
                "when", KitShared.M("at", at0, "rounds", rounds),
                "rounds", rounds, "windowSec", windowSec, "quorum", quorum, "onTimeout", onTimeout,
                "defer", defer, "slots", slots, "refresh", refresh, "shared", shared, "options", options);
            if (o.ContainsKey("apply")) offer["apply"] = o["apply"];
            return KitShared.M("offer", offer, "problems", problems, "warnings", warnings);
        }

        /// <summary>这个 offer 在 `at` 时刻、`round` 轮是否打开？宿主对每个（offer, 时刻, 轮次）只问这一个问题。</summary>
        public static bool OfferAt(Dictionary<string, object> offer, Dictionary<string, object> q)
        {
            if (offer == null) return false;
            var when = Get(offer, "when");
            if (when == null) return false;
            var list = Get(when, "at") as List<object>;
            if (list == null || !list.Contains(Get(q, "at"))) return false;
            return RoundsMatch(Get(offer, "rounds") as Dictionary<string, object>, Get(q, "round"));
        }

        /// <summary>
        /// 一组插件里在某个时刻与轮次打开的 offer，按集合自身顺序。条目要么是一个插件自己的窗口
        /// （`{ id, offers: [...] }`），要么是内容集合里被标上声明插件的一个窗口（`{ pluginId, id, … }`）。
        /// </summary>
        public static List<object> OffersAt(List<object> plugins, Dictionary<string, object> q)
        {
            var outp = new List<object>();
            foreach (var p in plugins ?? new List<object>())
            {
                if (!(p is Dictionary<string, object> pd)) continue;
                if (Get(pd, "offers") is List<object> offers)
                {
                    var owner = Get(pd, "pluginId") is string pid ? pid : Get(pd, "id");
                    foreach (var o in offers)
                        if (OfferAt(o as Dictionary<string, object>, q))
                            outp.Add(KitShared.M("pluginId", owner, "offer", o));
                }
                else if (Get(pd, "pluginId") is string pid2 && OfferAt(pd, q))
                    outp.Add(KitShared.M("pluginId", pid2, "offer", pd));
            }
            return outp;
        }

        /// <summary>与 problem() 相同的 { code, path, message } 形状，给抛错而不是收集的调用方。</summary>
        public static Dictionary<string, object> OfferProblem(string code, string path, string message)
            => DataUtils.Problem(code, path, message);
    }
}
