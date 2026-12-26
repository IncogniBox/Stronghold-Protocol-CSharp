// Stronghold.Sim / PanelTheme.cs
//
// 逐行移植自 public/js/ui/extensions.js 的 `applyTheme` 与 `dispose()` 里的主题恢复段：
//   * `applyTheme(theme)` —— `welcome.modTheme.vars` 的 CSS 自定义属性是**加法**写入：只写形状合法的
//     `--name`（`THEME_VAR_RE`）与非空字符串值，坏名字 / 坏值**跳过**（不写进去）；每个名字第一次被写时记下原值
//     （没有这个变量就记 `''`），`dispose()` 时按名字恢复 / 删除；
//   * `RestoreTheme` —— 有原值就写回，没有就 `removeProperty`；没有主题宿主时循环立刻停，但记录表**照样清空**。
// 主题宿主 / 属性读写以委托注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class PanelTheme
    {
        static void RefuseLog(Action<string, Exception> logError, string name, Exception err)
            => logError?.Invoke(name, err);

        /// <summary>
        /// `applyTheme(theme)`：返回 `{ applied }`。`hostReady` = 主题宿主存在、有 `style`、且 `style.setProperty`
        /// 可调用（三者缺一都直接 `applied: 0`）。
        /// </summary>
        public static Dictionary<string, object> ApplyTheme(bool disposed, object theme, bool hostReady,
            Func<string, string> getProperty, Action<string, string> setProperty, Dictionary<string, string> previous)
        {
            if (disposed) return new Dictionary<string, object>(StringComparer.Ordinal) { ["applied"] = 0.0 };
            var themeDict = theme as Dictionary<string, object>;
            var vars = themeDict != null && themeDict.TryGetValue("vars", out var v) ? v as Dictionary<string, object> : null;
            if (vars == null) return new Dictionary<string, object>(StringComparer.Ordinal) { ["applied"] = 0.0 };
            if (!hostReady || setProperty == null)
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["applied"] = 0.0 };
            double applied = 0;
            foreach (var kv in vars)
            {
                if (!UiPanelDecls.THEME_VAR_RE.IsMatch(kv.Key)) continue;
                if (!(kv.Value is string value) || value.Length == 0) continue;
                if (previous != null && !previous.ContainsKey(kv.Key))
                {
                    string before = getProperty != null ? getProperty(kv.Key) : null;
                    previous[kv.Key] = before ?? "";
                }
                setProperty(kv.Key, value);
                applied++;
            }
            return new Dictionary<string, object>(StringComparer.Ordinal) { ["applied"] = applied };
        }

        /// <summary>
        /// `dispose()` 的主题恢复：按记录顺序把原值写回（空串 = 原本没有这个变量 → 有 `removeProperty` 就删掉）。
        /// 任何一条抛错只记一行；记录表在最后**无条件清空**（与 JS 的 `break` + `clear()` 一致）。
        /// </summary>
        public static void RestoreTheme(bool hasThemeHost, Action<string, string> setProperty,
            Action<string> removeProperty, Dictionary<string, string> previous, Action<string, Exception> logError)
        {
            if (previous == null) return;
            foreach (var kv in previous)
            {
                if (!hasThemeHost) break;
                try
                {
                    if (kv.Value.Length > 0) setProperty?.Invoke(kv.Key, kv.Value);
                    else removeProperty?.Invoke(kv.Key);
                }
                catch (Exception err)
                {
                    RefuseLog(logError, kv.Key, err);
                }
            }
            previous.Clear();
        }
    }
}
