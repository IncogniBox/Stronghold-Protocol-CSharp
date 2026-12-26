// Stronghold.Sim / PanelScreenActions.cs
//
// 逐行移植自 public/js/ui/extensions.js 的整屏三面：
//   * `screenActions.request(type, fields)` —— 只有**活跃**的整屏能发；类型必须同时落在五个前缀与共享 C2S 表里；
//     字段必须是普通对象、不许自己带 `t` / `rid` / 私钥；形状先按共享判据过一遍，再交给宿主 `net.request`；
//   * `screenActions.enter(rawName)` —— 只有活跃的 title 屏能进入，清洗与落地复用 `sanitizeModName` / commit；
//   * `screenUi.render(vnode)` / `screenUi.clear()` —— 只往自己的宿主画；抛错点名 `CLIENT_SCREEN_RENDER_FAILED`。
// 路由 / 活跃态 / 宿主 / 渲染器全部以参数或委托注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelScreenActions
    {
        /// <summary>被拒绝的整屏动作（对应 JS 里 `Promise.reject(new Error(code))` 的那一份）。</summary>
        public sealed class ScreenReject
        {
            public string Code;
        }

        static void Refuse(List<object> rejected, string code, string detail)
        {
            rejected?.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["detail"] = detail });
        }

        static object Reject(List<object> rejected, string recKey, string code, string detail)
        {
            Refuse(rejected, code, "screen \"" + recKey + "\" " + detail);
            return new ScreenReject { Code = code };
        }

        static readonly string[] ALLOWED_PREFIX = { "room.", "g.", "support.", "loadout.", "records." };

        /// <summary>
        /// `ctx.actions.request(type, fields)`：返回宿主 `net.request` 的结果，或一个 <see cref="ScreenReject"/>。
        /// </summary>
        public static object Request(string recKey, string screenRoute, bool isThisActive, bool isClosed, string currentRoute,
            object type, object fields, bool hasNet, Func<object, string> validateC2S,
            Func<string, object, object> request, List<object> rejected)
        {
            if (!isThisActive || isClosed || currentRoute != screenRoute)
                return Reject(rejected, recKey, "CLIENT_SCREEN_ACTION_INACTIVE", "tried a request while inactive");
            bool prefixOk = type is string typeStr && Array.Exists(ALLOWED_PREFIX, p => typeStr.StartsWith(p, StringComparison.Ordinal));
            bool known = type is string knownType && ProtocolC2S.C2S.ContainsKey(knownType);
            if (!prefixOk || !known)
                return Reject(rejected, recKey, "CLIENT_SCREEN_ACTION_NOT_ALLOWED",
                    "message type " + (ReferenceEquals(type, JsJson.Undefined) ? "undefined" : JsJson.Stringify(type)) +
                    " is not in the screen action allowlist");
            if (!(fields is Dictionary<string, object> fd))
                return Reject(rejected, recKey, "CLIENT_SCREEN_ACTION_BAD_FIELDS", "request fields must be a plain object");
            foreach (var kv in fd)
            {
                if (kv.Key == "t" || kv.Key == "rid" || UiPanelDecls.IsScreenPrivateKey(kv.Key))
                    return Reject(rejected, recKey, "CLIENT_SCREEN_ACTION_BAD_FIELDS",
                        "request attempted to supply reserved field \"" + kv.Key + "\"");
            }
            var msg = new Dictionary<string, object>(StringComparer.Ordinal) { ["t"] = (string)type };
            foreach (var kv in fd) msg[kv.Key] = kv.Value;
            string bad = validateC2S != null ? validateC2S(msg) : null;
            if (!string.IsNullOrEmpty(bad))
                return Reject(rejected, recKey, "CLIENT_SCREEN_ACTION_BAD_SHAPE",
                    "request \"" + (string)type + "\" failed the shared C2S validator: " + bad);
            if (!hasNet)
                return Reject(rejected, recKey, "CLIENT_SCREEN_ACTION_NO_NET", "the host did not provide request()");
            var copy = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in fd) copy[kv.Key] = kv.Value;
            try
            {
                return request != null ? request((string)type, copy) : null;
            }
            catch (Exception err)
            {
                return Reject(rejected, recKey, "CLIENT_SCREEN_ACTION_FAILED",
                    "request \"" + (string)type + "\" failed: " + err.Message);
            }
        }

        /// <summary>
        /// `ctx.actions.enter(rawName)`：只允许活跃的 title 屏；清洗后为空 / 身份边界不齐各自点名。
        /// </summary>
        public static bool Enter(string recKey, string screenRoute, bool isThisActive, bool isClosed, object rawName,
            bool boundaryReady, Action<string> commit, List<object> rejected)
        {
            if (screenRoute != "title" || !isThisActive || isClosed)
            {
                Refuse(rejected, "CLIENT_SCREEN_ENTER_NOT_ALLOWED",
                    "screen \"" + recKey + "\" may enter only on the active title route");
                return false;
            }
            string name = UiPanelDecls.SanitizeModName(rawName);
            if (name.Length == 0)
            {
                Refuse(rejected, "CLIENT_SCREEN_ENTER_BAD_NAME", "screen \"" + recKey + "\" tried to enter with an empty nickname");
                return false;
            }
            if (!boundaryReady)
            {
                Refuse(rejected, "CLIENT_SCREEN_ENTER_UNAVAILABLE",
                    "screen \"" + recKey + "\" cannot enter: the session boundary is unavailable");
                return false;
            }
            commit?.Invoke(name);
            return true;
        }

        /// <summary>`ctx.ui.render(vnode)`：没有宿主 / 不活跃 → false；渲染器抛错 → 点名 + false。</summary>
        public static bool UiRender(string recKey, bool hasHost, bool isThisActive, bool isClosed,
            Action<object> render, object vnode, List<object> rejected)
        {
            if (!hasHost || !isThisActive || isClosed) return false;
            try { render?.Invoke(vnode); return true; }
            catch (Exception err)
            {
                Refuse(rejected, "CLIENT_SCREEN_RENDER_FAILED", "screen \"" + recKey + "\" render failed: " + err.Message);
                return false;
            }
        }

        /// <summary>`ctx.ui.clear()`：只看有没有宿主（不要求活跃）；渲染器抛错 → 点名 + false。</summary>
        public static bool UiClear(string recKey, bool hasHost, Action<object> render, List<object> rejected)
        {
            if (!hasHost) return false;
            try { render?.Invoke(null); return true; }
            catch (Exception err)
            {
                Refuse(rejected, "CLIENT_SCREEN_RENDER_FAILED", "screen \"" + recKey + "\" clear failed: " + err.Message);
                return false;
            }
        }
    }
}
