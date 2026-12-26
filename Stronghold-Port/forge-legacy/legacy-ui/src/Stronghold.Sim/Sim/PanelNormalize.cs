// Stronghold.Sim / PanelNormalize.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `createPanelRegistry` 内 `normalize(raw)` —— 线上面板声明的**复判**
// （服务端是第一读者，客户端是第二读者）。纯逻辑：不碰 DOM、不 import、不订阅，只把一个声明判成
//   * 一条规范化记录（key / id / pack / slot / url / wraps / order / gate / requires / styles / data / messages），或
//   * 一条具名拒绝（code + detail）并返回 null —— 声明不能用时绝不半落地。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class PanelNormalize
    {
        /// <summary>一次点名拒绝（与 JS `rejected.push({ code, detail })` 同形）。</summary>
        public sealed class Refusal
        {
            public string Code;
            public string Detail;
        }

        // JS `\s` 的字符集（`isPanelId` 的 `/[\s\u0000-\u001f]/`）：ASCII 空白 + Unicode 空白 + C0 控制码。
        static readonly Regex JS_SPACE = new Regex(
            "[\\t\\n\\v\\f\\r \\u00a0\\u1680\\u2000-\\u200a\\u2028\\u2029\\u202f\\u205f\\u3000\\ufeff\\u0000-\\u001f]",
            RegexOptions.CultureInvariant);

        static readonly string[] SCREEN_ROUTES = { "title", "lobby", "room", "game" };
        static readonly string[] WRAP_MODES = { "wrap", "replace" };
        const string MOD_PANEL_PREFIX = "/workshop-panels/";

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : JsJson.Undefined;

        static bool Has(Dictionary<string, object> d, string k) => d != null && d.ContainsKey(k);

        static bool IsUndefined(object v) => ReferenceEquals(v, JsJson.Undefined);

        /// <summary>JS 的 `JSON.stringify(v)`（undefined 本身没有文本形式，调用方按模板字面量补 "undefined"）。</summary>
        static string Json(object v)
            => IsUndefined(v) ? "undefined" : JsJson.Stringify(v);

        /// <summary>JS 的 `String(v)`（null → "null"，数组 → 逗号连接，对象 → [object Object]）。</summary>
        static string Str(object v) => v == null ? "null" : DataUtils.JsString(v);

        static bool IsInteger(object v)
        {
            if (!(v is double d)) return false;
            return !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);
        }

        static bool IsPanelId(object v)
            => v is string s && s.Length > 0 && s.Length <= 64 && !JS_SPACE.IsMatch(s);

        static bool IsPlainObj(object v) => v is Dictionary<string, object>;

        /// <summary>`url.split('?')[0].endsWith(ext)`（大小写敏感，与 JS 一致）。</summary>
        static bool UrlEndsWith(string url, string ext)
        {
            int q = url.IndexOf('?');
            string head = q < 0 ? url : url.Substring(0, q);
            return head.EndsWith(ext, StringComparison.Ordinal);
        }

        /// <summary>
        /// 复判一条线上声明。成功返回规范化记录；失败把具名拒绝追加到 <paramref name="rejected"/> 并返回 null。
        /// </summary>
        public static Dictionary<string, object> Normalize(object raw, List<object> rejected)
        {
            if (!IsPlainObj(raw))
            {
                Refuse(rejected, "CLIENT_BAD_PANEL", "panel declaration is not an object: " + Json(raw));
                return null;
            }
            var d = (Dictionary<string, object>)raw;
            object id = Get(d, "id");
            object pack = Get(d, "pack");
            if (!IsPanelId(id))
            {
                Refuse(rejected, "CLIENT_BAD_PANEL_ID", "panel id " + Json(id) + " is not a usable id");
                return null;
            }
            if (!(pack is string packId) || packId.Length == 0)
            {
                Refuse(rejected, "CLIENT_BAD_PANEL_ID", "panel \"" + id + "\" has no pack id");
                return null;
            }
            string key = packId + "/" + (string)id;
            object kind = Get(d, "kind");
            bool isScreen = kind is string ks && ks == "screen";
            if (!IsUndefined(kind) && !isScreen)
            {
                Refuse(rejected, "CLIENT_BAD_DECL_KIND", "declaration \"" + key + "\" has unknown kind " + Json(kind));
                return null;
            }
            if (isScreen)
            {
                object route = Get(d, "route");
                if (!(route is string rs) || Array.IndexOf(SCREEN_ROUTES, rs) < 0)
                {
                    Refuse(rejected, "CLIENT_BAD_SCREEN_ROUTE",
                        "screen \"" + key + "\" declares route " + Json(route) + " — not one of " + string.Join(", ", SCREEN_ROUTES));
                    return null;
                }
            }
            else
            {
                object slot = Get(d, "slot");
                if (!(slot is string ss) || !SlotList().Contains(ss))
                {
                    Refuse(rejected, "CLIENT_BAD_PANEL_SLOT",
                        "panel \"" + key + "\" declares slot " + Json(slot) + " — not one of " + JoinSlots());
                    return null;
                }
            }
            object urlRaw = Get(d, "url");
            string url = urlRaw is string us ? us : "";
            if (!url.StartsWith(MOD_PANEL_PREFIX, StringComparison.Ordinal) || !UrlEndsWith(url, ".js"))
            {
                Refuse(rejected, "CLIENT_BAD_PANEL_MODULE",
                    "panel \"" + key + "\" declares " + Json(urlRaw) + " — only " + MOD_PANEL_PREFIX + "<pack>/<module>.js is importable");
                return null;
            }
            if (Has(d, "order") && !IsInteger(d["order"]))
            {
                Refuse(rejected, "CLIENT_BAD_PANEL_ORDER",
                    "panel \"" + key + "\" declares order " + Json(d["order"]) + " — an integer or nothing");
                return null;
            }
            if (Has(d, "gate") && d["gate"] != null && (!(d["gate"] is string gs) || gs.Length == 0))
            {
                Refuse(rejected, "CLIENT_BAD_PANEL_GATE",
                    "panel \"" + key + "\" declares gate " + Json(d["gate"]) + " — a store path or nothing");
                return null;
            }
            if (Has(d, "requires") && !(d["requires"] is List<object>))
            {
                Refuse(rejected, "CLIENT_UNKNOWN_REQUIRE",
                    "panel \"" + key + "\" declares requires " + Json(d["requires"]) + " — a list or nothing");
                return null;
            }

            // 面板自带的样式表：与模块走同一条复判 —— 只认登记过的前缀 + `.css`，坏 URL 点名拒绝整个面板。
            var styles = new List<object>();
            if (Get(d, "styles") is List<object> styleList)
            {
                foreach (var style in styleList)
                {
                    var sd = style as Dictionary<string, object>;
                    object uRaw = sd != null ? Get(sd, "url") : JsJson.Undefined;
                    object pRaw = sd != null ? Get(sd, "path") : JsJson.Undefined;
                    string styleUrl = uRaw is string su ? su : "";
                    string stylePath = pRaw is string sp ? sp : "";
                    if (!styleUrl.StartsWith(MOD_PANEL_PREFIX, StringComparison.Ordinal) || !UrlEndsWith(styleUrl, ".css") || stylePath.Length == 0)
                    {
                        Refuse(rejected, "CLIENT_BAD_PANEL_STYLE",
                            "panel \"" + key + "\" declares stylesheet " + Json(styleUrl) + " — only " + MOD_PANEL_PREFIX + "<pack>/<file>.css is injectable");
                        return null;
                    }
                    styles.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["path"] = stylePath, ["url"] = styleUrl });
                }
            }

            // 组件级改写（`wraps`）：同一批拒绝码、同一个出口 —— 点名 + 整个面板不落地。
            var wraps = new List<object>();
            if (Has(d, "wraps"))
            {
                object wrapsRaw = d["wraps"];
                if (!(wrapsRaw is List<object> wrapList) || wrapList.Count == 0)
                {
                    Refuse(rejected, "CLIENT_WRAP_BAD_SHAPE",
                        "panel \"" + key + "\" declares wraps " + Json(wrapsRaw) + " — a non-empty array of { component, mode }");
                    return null;
                }
                if (wrapList.Count > ModComponents.MOD_COMPONENT_IDS.Count)
                {
                    Refuse(rejected, "CLIENT_WRAP_BAD_SHAPE",
                        "panel \"" + key + "\" declares " + wrapList.Count + " wraps — at most " + ModComponents.MOD_COMPONENT_IDS.Count +
                        " components per panel (one link per component)");
                    return null;
                }
                foreach (var entry in wrapList)
                {
                    var ed = entry as Dictionary<string, object>;
                    object compRaw = ed != null ? Get(ed, "component") : JsJson.Undefined;
                    if (ed == null || !(compRaw is string comp) || comp.Length == 0)
                    {
                        Refuse(rejected, "CLIENT_WRAP_BAD_SHAPE",
                            "panel \"" + key + "\" declares the wrap " + Json(entry) +
                            " — every entry is { component, mode } and component names an engine component");
                        return null;
                    }
                    if (!ModComponents.MOD_COMPONENT_IDS.Contains(comp))
                    {
                        Refuse(rejected, "CLIENT_WRAP_UNKNOWN_COMPONENT",
                            "panel \"" + key + "\" wraps " + Json(compRaw) + ", which is not an engine component this build renders — one of " +
                            string.Join(", ", ModComponents.MOD_COMPONENT_IDS));
                        return null;
                    }
                    object modeRaw = Get(ed, "mode");
                    if (!(modeRaw is string mode) || Array.IndexOf(WRAP_MODES, mode) < 0)
                    {
                        Refuse(rejected, "CLIENT_WRAP_BAD_MODE",
                            "panel \"" + key + "\" wraps \"" + comp + "\" with mode " + Json(modeRaw) +
                            " — \"wrap\" (compose with the engine's own component) or \"replace\" (supply the whole subtree)");
                        return null;
                    }
                    bool dup = false;
                    foreach (var w in wraps)
                        if ((string)((Dictionary<string, object>)w)["component"] == comp) dup = true;
                    if (dup)
                    {
                        Refuse(rejected, "CLIENT_WRAP_BAD_SHAPE",
                            "panel \"" + key + "\" wraps \"" + comp +
                            "\" twice — one component, one link (two links would be two wrappers nobody can tell apart)");
                        return null;
                    }
                    wraps.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["component"] = comp, ["mode"] = mode });
                }
            }

            var rec = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = key,
                ["id"] = id,
                ["pack"] = packId,
                ["slot"] = isScreen ? "root.overlays" : d["slot"],
                ["url"] = url,
            };
            if (isScreen)
            {
                rec["kind"] = "screen";
                rec["screenRoute"] = d["route"];
            }
            rec["wraps"] = wraps;
            rec["order"] = IsInteger(Get(d, "order")) ? d["order"] : (object)0.0;
            rec["gate"] = Get(d, "gate") is string gateStr && gateStr.Length > 0 ? gateStr : null;
            rec["requires"] = MapStrings(d, "requires");
            rec["styles"] = styles;
            rec["data"] = MapStrings(d, "data");
            rec["messages"] = MapStrings(d, "messages");
            return rec;
        }

        static List<object> MapStrings(Dictionary<string, object> d, string key)
        {
            var outList = new List<object>();
            if (Get(d, key) is List<object> arr)
                foreach (var v in arr) outList.Add(Str(v));
            return outList;
        }

        static void Refuse(List<object> rejected, string code, string detail)
        {
            rejected?.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["detail"] = detail });
        }

        static List<string> SlotList()
        {
            var list = new List<string>();
            foreach (var s in UiPanelDecls.MOD_PANEL_SLOTS) list.Add(DataUtils.JsString(s));
            return list;
        }

        static string JoinSlots() => string.Join(", ", SlotList());
    }
}
