// Stronghold.Sim / LangUi.cs
//
// 逐行移植自 public/js/ui/lang.js（与 shared/i18n.js 的 translateWire）的纯逻辑：
// htmlLang、语言菜单模型、wire 文本翻译、广播条文本（含 config.broadcasts 模板）。
// 多语言注册表本身仍不在战斗移植范围内：调用方传入当前语言、广播表与 t / tName。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class LangUi
    {
        /// <summary>不超过这个语言数时开关是一排按钮，更多就变成列表。</summary>
        public const int SEGMENTED_MAX = 4;

        const string MACHINE_TRANSLATION_NOTE = "当前语言的界面文字为机器翻译，可能不够准确，欢迎在 GitHub 上指正。";

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static string T(Func<object, object, string> t, object id, object prms = null) => (t ?? I18n.T)(id, prms);

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is string s) return s.Length > 0;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            return true;
        }

        static string JsStr(object v) => v == null ? "" : DataUtils.JsString(v);

        /// <summary>`<html lang>`：默认语言写 zh-CN，其余原样。</summary>
        public static object HtmlLang(object code)
            => code is string s && s == I18n.DEFAULT_LANG ? "zh-CN" : code;

        /// <summary>语言菜单：按钮（≤4）或下拉项；标题只在英文名与显示名不同时给。</summary>
        public static Dictionary<string, object> LangMenuModel(object langs, object current)
        {
            var items = new List<object>();
            if (langs is List<object> arr)
                foreach (var mRaw in arr)
                {
                    if (!Truthy(mRaw)) continue;
                    var m = mRaw as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    object code = Get(m, "code"), name = Get(m, "name"), en = Get(m, "englishName");
                    items.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = code,
                        ["label"] = Truthy(name) ? name : code,
                        ["title"] = Truthy(en) && !Equals(en, name) ? en : "",
                        ["htmlLang"] = HtmlLang(code),
                        ["on"] = Equals(code, current),
                    });
                }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["kind"] = items.Count > SEGMENTED_MAX ? "select" : "buttons",
                ["items"] = items,
            };
        }

        /// <summary>`m.ticker` / wire 文本：有 msgid 走 msgid + params，否则 text 当 msgid；不是对象 → 空串。</summary>
        public static string TranslateWire(object frame, Func<object, object, string> t = null)
        {
            if (!(frame is Dictionary<string, object> f)) return "";
            object p = Get(f, "params");
            object prms = p is Dictionary<string, object> || p is List<object> ? p : null;
            string msgid = Get(f, "msgid") as string;
            if (!string.IsNullOrEmpty(msgid)) return T(t, msgid, prms);
            string text = Get(f, "text") as string;
            return text != null ? T(t, text) : "";
        }

        /// <summary>
        /// 广播条一行的当前语言文本：非源语言且带 `id` + `args` 时按 config.broadcasts 的模板重建
        ///（`{0}` 是玩家名，不翻译；其余参数按游戏数据名字翻译），否则回到 translateWire。
        /// </summary>
        public static string TickerText(Dictionary<string, object> msg, string lang, List<object> broadcasts,
            Func<object, object, string> t = null, Func<string, string> tName = null)
        {
            object id = Get(msg, "id");
            object argsRaw = Get(msg, "args");
            if ((lang ?? I18n.DEFAULT_LANG) != I18n.DEFAULT_LANG && id is string sid && argsRaw is List<object> args)
            {
                var b = (broadcasts ?? new List<object>()).OfType<Dictionary<string, object>>()
                    .FirstOrDefault(x => Equals(Get(x, "id"), sid));
                if (b != null && Get(b, "text") is string text)
                {
                    var mapped = args.Select((a, i) =>
                    {
                        string s = JsStr(a);
                        return (object)(i == 0 ? s : (tName ?? (x => x))(s));
                    }).ToList();
                    return I18n.Format(text, mapped);
                }
            }
            return TranslateWire(msg, t);
        }

        /// <summary>语言包标成机器翻译时的那句提示（设置页）；其他情况 null。</summary>
        public static string MachineTranslationNote(bool machineTranslated, Func<object, object, string> t = null)
            => machineTranslated ? T(t, MACHINE_TRANSLATION_NOTE) : null;
    }
}
