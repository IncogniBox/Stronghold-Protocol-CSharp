// Stronghold.Sim / PluginSettings.cs
//
// 逐行移植自 public/js/ui/pluginSettings.js 的纯助手：`settingsSelection`（每行显示的设置）、
// `settingValue`（控件输入 → 设置值）与 `validSetting`（规范化后的值与输入的 typeof / Object.is 一致）。
// 控件与表单留在宿主；normalizeSettings 走 Patch.NormalizeSettings。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class PluginSettings
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>`ids` 每行：`{ id, settings? }`（本次改动的那条优先，否则取插件自己的；空对象不写）。</summary>
        public static List<object> SettingsSelection(List<object> ids, List<object> plugins,
            Dictionary<string, object> change = null)
        {
            var outp = new List<object>();
            foreach (var id in ids ?? new List<object>())
            {
                object settings = null;
                bool byChange = change != null && Equals(Get(change, "id"), id);
                if (byChange) settings = Get(change, "settings");
                else
                {
                    foreach (var p in plugins ?? new List<object>())
                        if (p is Dictionary<string, object> pd && Equals(Get(pd, "id"), id))
                        {
                            settings = Get(pd, "settings");
                            break;
                        }
                }
                var row = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = id };
                if (settings is Dictionary<string, object> sd && sd.Count > 0) row["settings"] = settings;
                outp.Add(row);
            }
            return outp;
        }

        /// <summary>控件输入 → 设置值：boolean 取真值，enum 按下标，其余 Number()。</summary>
        public static object SettingValue(Dictionary<string, object> def, object input)
        {
            string type = Get(def, "type") as string;
            if (type == "boolean") return Json.Truthy(input);
            if (type == "enum")
            {
                var options = Get(def, "options") as List<object>;
                double idx = JsNumber(input);
                if (options == null || double.IsNaN(idx) || idx < 0 || idx >= options.Count
                    || Math.Floor(idx) != idx) return null;   // 非整数下标在 JS 里取不到（undefined）
                return options[(int)idx];
            }
            return JsNumber(input);
        }

        /// <summary>规范化后的值与输入同类型且同值（NaN 等于 NaN，+0 不等于 −0）。</summary>
        public static bool ValidSetting(Dictionary<string, object> def, object value)
        {
            var defs = new Dictionary<string, object>(StringComparer.Ordinal) { ["value"] = def };
            var input = new Dictionary<string, object>(StringComparer.Ordinal) { ["value"] = value };
            var norm = Patch.NormalizeSettings(defs, input);
            object got = Get(norm, "value");
            // 规范化失败时取 d.default；没有 default 在 JS 里是 undefined（typeof 'undefined'），不是 null
            bool gotUndefined = got == null && !(def != null && def.ContainsKey("default"));
            return JsTypeof(value) == (gotUndefined ? "undefined" : JsTypeof(got)) && ObjectIs(value, got);
        }

        static double JsNumber(object v) => v == null ? 0 : TestDock.JsNumber(v);

        static string JsTypeof(object v)
        {
            if (v == null) return "object";
            if (v is double) return "number";
            if (v is string) return "string";
            if (v is bool) return "boolean";
            return "object";
        }

        static bool ObjectIs(object a, object b)
        {
            if (a is double da && b is double db)
            {
                if (double.IsNaN(da) && double.IsNaN(db)) return true;
                if (da == 0 && db == 0)
                    return BitConverter.DoubleToInt64Bits(da) == BitConverter.DoubleToInt64Bits(db);
                return da == db;
            }
            if (a is string sa && b is string sb) return sa == sb;
            if (a is bool ba && b is bool bb) return ba == bb;
            if (a == null && b == null) return true;
            return ReferenceEquals(a, b);
        }
    }
}
