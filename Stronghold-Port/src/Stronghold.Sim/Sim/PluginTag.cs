// Stronghold.Sim / PluginTag.cs
//
// 逐行移植自 public/js/ui/pluginTag.js 的纯助手：插件体积文案、房间插件事实、规则行、是否非官方、
// 标签文案、目录条目的微行。文案经注入的 t（默认 I18n.T）翻译。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    public static class PluginTag
    {
        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is string s) return s.Length > 0;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            return true;
        }

        static object Get(Dictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> Dict(object v) => v as Dictionary<string, object>;

        static List<object> ListOf(object v) => v as List<object>;

        static string T(Func<object, object, string> t, object id, object prms = null) => (t ?? I18n.T)(id, prms);

        static string JsStr(object v) => DataUtils.JsString(v);

        /// <summary>体积文案：KB（≥1）/ MB（一位小数）；非有限数给空串。</summary>
        public static string SizeText(object n)
        {
            if (!(n is double d) || double.IsNaN(d) || double.IsInfinity(d)) return "";
            if (d >= 1048576) return Format.JsToFixed(d / 1048576, 1) + " MB";
            double kb = Math.Floor(d / 1024 + 0.5);
            return Math.Max(1, kb).ToString("0", CultureInfo.InvariantCulture) + " KB";
        }

        /// <summary>房间插件对这名玩家的样子：数量、开关表、可编辑性、告警、玩法集合标识等。</summary>
        public static Dictionary<string, object> RoomPluginFacts(Dictionary<string, object> room, object myId)
        {
            var c = Dict(Get(room, "content"));
            var list = new List<object>();
            if (ListOf(Get(c, "plugins")) is List<object> raw)
                list.AddRange(raw.Where(p => p is Dictionary<string, object> d && Get(d, "id") is string));
            var on = new HashSet<string>(StringComparer.Ordinal);
            var auto = new HashSet<string>(StringComparer.Ordinal);
            var chosen = new List<object>();
            foreach (var pRaw in list)
            {
                var p = Dict(pRaw);
                string id = (string)Get(p, "id");
                on.Add(id);
                if (Truthy(Get(p, "auto"))) auto.Add(id); else chosen.Add(id);
            }
            var warnings = new List<object>();
            if (ListOf(Get(c, "warnings")) is List<object> warn)
                warnings.AddRange(warn.Where(w => w is Dictionary<string, object> d && Get(d, "code") is string));
            var modes = new List<object>();
            if (ListOf(Get(c, "modes")) is List<object> modeList)
                modes.AddRange(modeList.Where(m => m is Dictionary<string, object> d && Get(d, "id") is string));

            object hostId = Get(room, "hostId");
            bool inMatch = Truthy(Get(room, "inMatch"));
            string vs = Get(c, "vs") as string;
            string cs = Get(c, "cs") as string;
            string modeId = Get(c, "modeId") as string;
            object dataBytes = Get(c, "dataBytes");
            object rules = Get(c, "rules");

            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["count"] = (double)list.Count,
                ["plugins"] = list,
                ["on"] = on,
                ["auto"] = auto,
                ["chosen"] = chosen,
                ["editable"] = hostId != null && Equals(hostId, myId) && !inMatch,
                ["inMatch"] = inMatch,
                ["warnings"] = warnings,
                ["vs"] = vs,
                ["modded"] = c != null && Get(c, "vanilla") is bool bv && !bv,
                ["cs"] = cs,
                ["modes"] = modes,
                ["modeId"] = modeId,
                ["dataBytes"] = dataBytes is double dd && !double.IsNaN(dd) && !double.IsInfinity(dd) ? dd : 0d,
                ["rules"] = rules is Dictionary<string, object> rd ? rd : null,
            };
        }

        /// <summary>房间是否在玩改变玩法的插件（自带内容集合 = 非官方）。</summary>
        public static bool IsModdedRoom(Dictionary<string, object> room)
        {
            var c = Dict(Get(room, "content"));
            return c != null && Get(c, "vanilla") is bool bv && !bv;
        }

        /// <summary>生效的非缺省规则（中文短句），没有就是空串。</summary>
        public static string RuleLine(object rules, Func<object, object, string> t = null)
        {
            var phrases = Rules.RulePhrases(rules);
            if (phrases.Count == 0) return "";
            string text = string.Join("；", phrases.Select(p => T(t, p)));
            return T(t, "规则：{text}", new Dictionary<string, object>(StringComparer.Ordinal) { ["text"] = text });
        }

        /// <summary>标签文案：「插件 ×N」或「原版」，有规则时再接一段。</summary>
        public static string PluginTagText(Dictionary<string, object> room, Func<object, object, string> t = null)
        {
            var f = RoomPluginFacts(room, null);
            string head = (double)f["count"] > 0
                ? T(t, "插件 ×{n}", new Dictionary<string, object>(StringComparer.Ordinal) { ["n"] = f["count"] })
                : T(t, "原版");
            string rules = RuleLine(f["rules"], t);
            return string.Join(" · ", new[] { head, rules }.Where(Truthy));
        }

        /// <summary>目录条目的微行：id · v版本 · 体积。</summary>
        public static string PluginMicro(object p)
        {
            var d = Dict(p);
            var parts = new List<string>();
            if (d != null)
            {
                object id = Get(d, "id");
                if (Truthy(id)) parts.Add(JsStr(id));
                object ver = Get(d, "version");
                if (Truthy(ver)) parts.Add("v" + JsStr(ver));
                object art = Get(d, "artBytes");
                if (art is double dd && !double.IsNaN(dd) && !double.IsInfinity(dd)) parts.Add(SizeText(dd));
            }
            return string.Join(" · ", parts);
        }
    }
}
