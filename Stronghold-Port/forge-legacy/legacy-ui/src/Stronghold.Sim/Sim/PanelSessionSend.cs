// Stronghold.Sim / PanelSessionSend.cs
//
// 移植自 public/js/ui/extensions.js 的 `panelContext` 里 `session.send(type, fields)`。0.4 的插件桥
// （shared/plugins/ui.js）是**只读**的，面板不能发起任何引擎消息，所以白名单 `PANEL_SEND_TYPES` 为空、
// 每次调用都按 `CLIENT_SEND_NOT_ALLOWED` 拒绝。保留「白名单 → 发送口 → 共享 C2S 形状判」这条链，
// 是为了将来的插件面补条目时不必重写宿主装配。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class PanelSessionSend
    {
        static bool IsUndefined(object v) => ReferenceEquals(v, JsJson.Undefined);

        /// <summary>JS 的 `String(v)`（null → "null"，数组 → 逗号连接，对象 → [object Object]）。</summary>
        static string Str(object v) => v == null ? "null" : DataUtils.JsString(v);

        static void Refuse(List<object> rejected, string code, string detail)
        {
            rejected?.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["detail"] = detail });
        }

        /// <summary>JS 的对象展开：字典按键序复制；数组变成 "0" / "1" … 的键；别的一律当作没有属性。</summary>
        static Dictionary<string, object> Spread(object fields)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            if (fields is Dictionary<string, object> src)
            {
                foreach (var kv in src) d[kv.Key] = kv.Value;
            }
            else if (fields is List<object> arr)
            {
                for (int i = 0; i < arr.Count; i++) d[i.ToString(CultureInfo.InvariantCulture)] = arr[i];
            }
            return d;
        }

        /// <summary>
        /// `ctx.session.send(type, fields)`：不在 `PANEL_SEND_TYPES` → `CLIENT_SEND_NOT_ALLOWED`；
        /// 没有发送口 → `false`（不点名，与 JS 一致）；形状判不过 → `CLIENT_SEND_BAD_SHAPE` 且**不发**。
        /// </summary>
        public static bool Send(string recKey, object type, object fields, bool hasSend,
            Func<object, string> validateC2S, Func<string, object, bool> send, List<object> rejected)
        {
            if (!(type is string typeStr) || !UiPanelDecls.PANEL_SEND_TYPES.Contains(typeStr))
            {
                string shown = Str(type);
                if (shown.Length > 40) shown = shown.Substring(0, 40);
                var quoted = new List<string>();
                foreach (var x in UiPanelDecls.PANEL_SEND_TYPES) quoted.Add("\"" + DataUtils.JsString(x) + "\"");
                Refuse(rejected, "CLIENT_SEND_NOT_ALLOWED",
                    "panel \"" + recKey + "\" send(\"" + shown + "\") — a panel may only send " + string.Join(", ", quoted) +
                    " (the closed list of engine messages a panel may originate; everything else is not a display action)");
                return false;
            }
            if (!hasSend) return false;
            // JS：`let out = fields && typeof fields === 'object' ? fields : {}` —— **原对象**（数组也算对象）。
            object outp = fields is Dictionary<string, object> || fields is List<object>
                ? fields
                : new Dictionary<string, object>(StringComparer.Ordinal);
            var msg = new Dictionary<string, object>(StringComparer.Ordinal) { ["t"] = typeStr };
            foreach (var kv in Spread(outp)) msg[kv.Key] = kv.Value;
            string bad = validateC2S != null ? validateC2S(msg) : null;
            if (!string.IsNullOrEmpty(bad))
            {
                Refuse(rejected, "CLIENT_SEND_BAD_SHAPE",
                    "panel \"" + recKey + "\" send(\"" + typeStr + "\") has a bad shape: " + bad);
                return false;
            }
            return send != null && send(typeStr, outp);
        }
    }
}
