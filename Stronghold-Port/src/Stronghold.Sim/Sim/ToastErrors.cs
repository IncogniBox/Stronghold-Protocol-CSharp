// Stronghold.Sim / ToastErrors.cs
//
// 逐行移植自 public/js/ui/toasts.js 的 describeError / toastError：把 NetError / {code,msg} / Error / 字符串
// 变成当前语言的一段话；PLUGIN_RULE_CONFLICT 带上插件名与规则名。错误码表见 ErrText.ALL。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class ToastErrors
    {
        const string UNKNOWN = "发生未知错误";
        const string RULE_CONFLICT = "「{a}」和「{b}」的规则开关「{rule}」选项冲突";

        static readonly Dictionary<string, string> RULE_LABELS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["shopBias"] = "商店装备偏向",
            ["prepLoadout"] = "休整期调配",
            ["morphPairing"] = "变形同构体配对",
            ["unequip"] = "卸下装备",
        };

        static readonly Regex RULE_DETAIL = new Regex(
            "^PLUGIN_RULE_CONFLICT ([A-Za-z0-9_]+): ([a-z0-9-]{2,32}) and ([a-z0-9-]{2,32}) set ");

        static bool JsFalsy(object v)
        {
            if (v == null) return true;
            if (v is bool b) return !b;
            if (v is string s) return s.Length == 0;
            if (v is double d) return d == 0 || double.IsNaN(d);
            return false;
        }

        static string Str(Dictionary<string, object> o, string k)
            => o.TryGetValue(k, out var v) && v is string s ? s : null;

        static string T(Func<object, object, string> t, object id, object prms = null) => (t ?? I18n.T)(id, prms);

        /// <summary>错误值 → 提示文案。`pluginNameById` 返回本地化插件名（找不到返回 null → 显示 id）。</summary>
        public static string DescribeError(object err, Func<string, string> pluginNameById = null,
            Func<object, object, string> t = null)
        {
            if (JsFalsy(err)) return T(t, UNKNOWN);
            if (err is string se) return T(t, ErrText.ALL.TryGetValue(se, out var txt) ? txt : se);
            if (!(err is Dictionary<string, object> o)) return T(t, UNKNOWN);

            string code = Str(o, "code");
            string detail = Str(o, "detail");
            if (code == "PLUGIN_RULE_CONFLICT" && detail != null)
            {
                var m = RULE_DETAIL.Match(detail);
                if (m.Success && RULE_LABELS.TryGetValue(m.Groups[1].Value, out var label))
                {
                    string Name(string id) => pluginNameById?.Invoke(id) ?? id;
                    return T(t, RULE_CONFLICT, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["a"] = Name(m.Groups[2].Value),
                        ["b"] = Name(m.Groups[3].Value),
                        ["rule"] = T(t, label),
                    });
                }
            }
            if (!string.IsNullOrEmpty(code) && ErrText.ALL.TryGetValue(code, out var codeText)) return T(t, codeText);
            string message = Str(o, "message");
            if (!string.IsNullOrEmpty(message)) return T(t, message);
            string msg = Str(o, "msg");
            if (!string.IsNullOrEmpty(msg)) return T(t, msg);
            return T(t, UNKNOWN);
        }

        /// <summary>上报后弹一条 error 提示；返回提示 id。</summary>
        public static double ToastError(ToastStore store, object err, Action<string, object> recordError,
            Func<string, string> pluginNameById = null)
        {
            recordError?.Invoke("request", err);
            return store.Show(DescribeError(err, pluginNameById), "error");
        }
    }
}
