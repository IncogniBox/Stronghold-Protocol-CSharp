// Stronghold.Sim / PanelSessionWrites.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `panelContext` 里 `session` 门面的写口：
//   * `setName` —— 与标题屏 `enterSession` 同一条链（清洗 → 身份边界是否齐 → 落名）；
//   * `setAvatar` —— 头像形状清洗 → store 写 `me.avatar` → 偏好落盘 → 按协议再判一次后广播；
//   * `setPref` / `getPref` —— 面板偏好（键 1..64、值只收 string / number / boolean / null）；
//   * `setVoiceLang` —— 设置库里唯一一格面板能写的（逐干员配音覆盖，闭枚举 + 空值清除）。
// 纯逻辑：store / identity / net / 设置库全部以委托注入，函数本身只做判据与点名。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class PanelSessionWrites
    {
        static bool IsUndefined(object v) => ReferenceEquals(v, JsJson.Undefined);

        /// <summary>JS 的 `String(v)`（null → "null"，数组 → 逗号连接，对象 → [object Object]）。</summary>
        static string Str(object v) => v == null ? "null" : DataUtils.JsString(v);

        /// <summary>JS 的 `typeof v`（只用于拒绝文案里的那一格）。</summary>
        static string JsTypeOf(object v)
        {
            if (IsUndefined(v)) return "undefined";
            if (v == null) return "object";
            if (v is bool) return "boolean";
            if (v is double) return "number";
            if (v is string) return "string";
            return "object";
        }

        static string Json(object v) => IsUndefined(v) ? "undefined" : JsJson.Stringify(v);

        static void Refuse(List<object> rejected, string code, string detail)
        {
            rejected?.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["code"] = code, ["detail"] = detail });
        }

        /// <summary>
        /// `ctx.session.setName(rawName)`：清洗后为空 → `CLIENT_SESSION_BAD_NAME`；身份边界不齐 →
        /// `CLIENT_SESSION_NAME_UNAVAILABLE`；否则交给 <paramref name="commit"/>（落盘 + store + net.setName）。
        /// </summary>
        public static bool SetName(string recKey, object rawName, bool boundaryReady, Action<string> commit, List<object> rejected)
        {
            string name = UiPanelDecls.SanitizeModName(rawName);
            if (name.Length == 0)
            {
                Refuse(rejected, UiPanelDecls.CLIENT_SESSION_BAD_NAME,
                    "panel \"" + recKey + "\" setName(...) — the name is empty after stripping control codes and surrounding spaces (the same rule the title screen applies)");
                return false;
            }
            if (!boundaryReady)
            {
                Refuse(rejected, UiPanelDecls.CLIENT_SESSION_NAME_UNAVAILABLE,
                    "panel \"" + recKey + "\" setName(...) — the session boundary is unavailable on this page (no identity store / no net.setName), so the write is refused by name instead of silently doing nothing");
                return false;
            }
            commit?.Invoke(name);
            return true;
        }

        /// <summary>
        /// `ctx.session.setAvatar(rawSrc)`：坏形状 → `CLIENT_SESSION_BAD_AVATAR`；store 没有 `set` →
        /// `CLIENT_SESSION_AVATAR_UNAVAILABLE`；否则写 `me.avatar` 并落盘偏好。0.4 没有 `room.appearance`
        /// （外观走 `room.skins`），这里不再广播。
        /// </summary>
        public static bool SetAvatar(string recKey, object rawSrc, bool hasStoreSet, Action<object> setAvatar,
            Action<object> saveAvatarPref, List<object> rejected)
        {
            object src = UiPanelDecls.SanitizeModAvatar(rawSrc);
            if (src is string badSrc && badSrc.Length == 0)
            {
                Refuse(rejected, UiPanelDecls.CLIENT_SESSION_BAD_AVATAR,
                    "panel \"" + recKey + "\" setAvatar(...) — the value must be a data:image/…;base64,… URL or a root-relative path of at most " +
                    (double)ProtocolExtras.APPEARANCE_LIMITS["avatar"] + " characters (null or \"\" clears it)");
                return false;
            }
            if (!hasStoreSet)
            {
                Refuse(rejected, UiPanelDecls.CLIENT_SESSION_AVATAR_UNAVAILABLE,
                    "panel \"" + recKey + "\" setAvatar(...) — this page's store has no set(), so the write is refused by name instead of silently doing nothing");
                return false;
            }
            setAvatar?.Invoke(src);
            saveAvatarPref?.Invoke(src);
            return true;
        }

        /// <summary>
        /// `ctx.session.setPref(key, value)`：键 1..64；值只收 string / number / boolean / null，字符串 ≤ 512。
        /// 越界一律点名 + `false`，不静默。
        /// </summary>
        public static bool SetPref(string recKey, string pack, object key, object value, Action<string, object> write, List<object> rejected)
        {
            if (!(key is string ks) || ks.Length == 0 || ks.Length > UiPanelDecls.PREFS_MAX_KEY)
            {
                string shown = Str(key);
                if (shown.Length > 40) shown = shown.Substring(0, 40);
                Refuse(rejected, "CLIENT_PREF_BAD_KEY",
                    "panel \"" + recKey + "\" setPref(\"" + shown + "\") — the key must be a non-empty string of at most " +
                    UiPanelDecls.PREFS_MAX_KEY + " characters");
                return false;
            }
            bool ok = value == null || value is string || value is double || value is bool;
            if (!ok)
            {
                Refuse(rejected, "CLIENT_PREF_BAD_VALUE",
                    "panel \"" + recKey + "\" setPref(\"" + ks + "\", " + JsTypeOf(value) +
                    ") — the value must be a string, number, boolean or null (serialise anything larger yourself)");
                return false;
            }
            if (value is string sv && sv.Length > UiPanelDecls.PREFS_MAX_VALUE)
            {
                Refuse(rejected, "CLIENT_PREF_BAD_VALUE",
                    "panel \"" + recKey + "\" setPref(\"" + ks + "\") — a string value of at most " + UiPanelDecls.PREFS_MAX_VALUE + " characters");
                return false;
            }
            write?.Invoke(pack + "/" + ks, value);
            return true;
        }

        /// <summary>`ctx.session.getPref(key, dflt)`：只读回 <c>setPref</c> 写过的那一格（没有时是 dflt）。</summary>
        public static object GetPref(string pack, object key, object dflt, Func<string, object> read)
        {
            if (IsUndefined(dflt)) dflt = null;
            if (!(key is string ks) || ks.Length == 0) return dflt;
            object v = read != null ? read(pack + "/" + ks) : JsJson.Undefined;
            return IsUndefined(v) ? dflt : v;
        }

        /// <summary>
        /// `ctx.session.setVoiceLang(charId, lang)`：干员 id 形状 → 配音闭枚举（或 `''` / `null` 清除）→
        /// 设置库是否注入 → 设置库自己是否写成功；每一步都点名。
        /// </summary>
        public static bool SetVoiceLang(string recKey, object charId, object lang, bool hasSettings,
            Func<string, string, bool> setLang, List<object> rejected)
        {
            if (!(charId is string cid) || !UiPanelDecls.VOICE_CHAR_ID_RE.IsMatch(cid))
            {
                object shown = charId is string cs && cs.Length > 40 ? cs.Substring(0, 40) : charId;
                Refuse(rejected, "CLIENT_VOICE_BAD_CHAR",
                    "panel \"" + recKey + "\" setVoiceLang(" + Json(shown) +
                    ", …) — an operator id must be \"char_\" + 1..64 of A-Za-z0-9_ (the same shape a per-operator voice-override key may have)");
                return false;
            }
            bool clear = (lang is string ls && ls.Length == 0) || lang == null;
            if (!clear && !(lang is string langStr && Array.IndexOf(UiSettings.VOICE_LANGS, langStr) >= 0))
            {
                Refuse(rejected, "CLIENT_VOICE_BAD_LANG",
                    "panel \"" + recKey + "\" setVoiceLang(\"" + cid + "\", " + Json(lang) + ") — the dub must be one of " +
                    string.Join(", ", UiSettings.VOICE_LANGS) +
                    ", or \"\" / null to clear this operator's override. That is the whole list: a panel cannot invent a dub, and an omitted argument is not a clear (write \"\" instead)");
                return false;
            }
            if (!hasSettings)
            {
                Refuse(rejected, "CLIENT_VOICE_NO_SETTINGS",
                    "panel \"" + recKey + "\" setVoiceLang(\"" + cid +
                    "\", …) — this page injected no settings store, so the write is refused by name instead of silently doing nothing");
                return false;
            }
            bool ok;
            try
            {
                ok = setLang != null && setLang(cid, clear ? "" : (string)lang) == true;
            }
            catch (Exception err)
            {
                Refuse(rejected, "CLIENT_VOICE_WRITE_FAILED",
                    "panel \"" + recKey + "\" setVoiceLang(\"" + cid + "\") threw in the settings store: " + err.Message);
                return false;
            }
            if (!ok)
            {
                Refuse(rejected, "CLIENT_VOICE_REFUSED",
                    "panel \"" + recKey + "\" setVoiceLang(\"" + cid + "\", " + Json(lang) +
                    ") was refused by the settings store (the per-operator override table has a size limit of its own; nothing was written)");
                return false;
            }
            return true;
        }
    }
}
