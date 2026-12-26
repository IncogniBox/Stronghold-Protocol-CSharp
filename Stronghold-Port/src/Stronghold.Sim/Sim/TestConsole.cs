// Stronghold.Sim / TestConsole.cs
//
// 逐行移植自 public/js/ui/testConsole.js 的**纯**助手：命令输入框的整数解析（num）、
// `chess:id,item:id` → 商店位（shopSlots）、房主已有干员的可用召唤物（ownedTokenIds）。
// 面板与快捷键、drag、字号等 UI 部分不在移植范围内；data 由宿主注入。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class TestConsole
    {
        static readonly Regex INT_RE = new Regex(@"^-?\d+$", RegexOptions.CultureInvariant);

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>整数输入框：只有 `^-?\d+$` 的字符串才算数，别的一律 null（不是 0）。</summary>
        public static double? Num(object raw)
        {
            if (!(raw is string s)) return null;
            string t = s.Trim();
            if (!INT_RE.IsMatch(t)) return null;
            return double.Parse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        }

        /// <summary>`chess:id,item:id` → 商店位，文本不是这个形状时 null。</summary>
        public static List<object> ShopSlots(object raw)
        {
            object src = Json.Truthy(raw) ? raw : "";
            var parts = new List<string>();
            foreach (var piece in DataUtils.JsString(src).Split(','))
            {
                string t = piece.Trim();
                if (t.Length > 0) parts.Add(t);
            }
            if (parts.Count == 0) return null;
            var slots = new List<object>();
            foreach (var part in parts)
            {
                int i = part.IndexOf(':');
                if (i <= 0) return null;
                string kind = part.Substring(0, i);
                string id = part.Substring(i + 1).Trim();
                if ((kind != "chess" && kind != "item") || id.Length == 0) return null;
                slots.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = kind, ["id"] = id });
            }
            return slots;
        }

        /// <summary>房主已有干员的召唤物里可放置的那些（只做建议，服务端仍会校验）。</summary>
        public static List<object> OwnedTokenIds(List<object> owned, IDictionary<string, object> chess,
            IDictionary<string, object> tokens)
        {
            var ids = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in owned ?? new List<object>())
            {
                string pid = DataUtils.JsString(Get(p as Dictionary<string, object>, "id"));
                object rec = chess != null && chess.TryGetValue(pid, out var r) ? r : null;
                if (!(Get(rec as Dictionary<string, object>, "tokens") is List<object> list)) continue;
                foreach (var tid in list)
                {
                    string key = DataUtils.JsString(tid);
                    object tok = tokens != null && tokens.TryGetValue(key, out var tv) ? tv : null;
                    if (!(tok is Dictionary<string, object> td)) continue;
                    if (!(Get(td, "kind") is string kind) || kind != "summon") continue;
                    if (!(Get(td, "placeable") is bool ok && ok)) continue;
                    if (!seen.Add(key)) continue;
                    ids.Add(tid);
                }
            }
            return ids;
        }
    }
}
