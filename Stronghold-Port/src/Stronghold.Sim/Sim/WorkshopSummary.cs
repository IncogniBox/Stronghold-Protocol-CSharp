// Stronghold.Sim / WorkshopSummary.cs
//
// 逐行移植自原工程 shared/workshop.js 的 `workshopSummary`：把一份 applyWorkshop 报告压成启动日志里的一句话。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class WorkshopSummary
    {
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;

        static object Member(object container, string key)
            => container is Dictionary<string, object> d ? Json.Get(d, key) : null;

        static string Tpl(object v) => v == null ? "null" : DataUtils.JsString(v);

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        /// <summary>报告的一句话摘要（没有包时是 `no workshop packs`）。</summary>
        public static string Line(object report)
        {
            if (!(report is Dictionary<string, object> rep) || !(Get(rep, "packs") is List<object> packs) || packs.Count == 0)
                return "no workshop packs";

            var parts = new List<string>();
            foreach (var packObj in packs)
            {
                if (!(packObj is Dictionary<string, object> p)) continue;
                var pid = Tpl(Get(p, "id"));
                var bits = new List<string>();

                var files = new List<string>();
                if (Get(p, "files") is Dictionary<string, object> filesMap)
                {
                    foreach (var kv in filesMap)
                    {
                        var n = kv.Value as Dictionary<string, object>;
                        if (n == null) continue;
                        if (Json.Truthy(Get(n, "added")) || Json.Truthy(Get(n, "overridden")))
                        {
                            var tail = Json.Truthy(Get(n, "overridden")) ? " ~" + Tpl(Get(n, "overridden")) : "";
                            files.Add(kv.Key + " +" + Tpl(Get(n, "added")) + tail);
                        }
                    }
                }
                if (files.Count > 0) bits.Add(string.Join(", ", files));

                var voices = Member(Member(report, "voices"), pid);
                var langVoices = Member(Member(report, "voiceLangs"), pid);
                if (Json.Truthy(voices) || Json.Truthy(langVoices))
                {
                    var perLang = langVoices is Dictionary<string, object> lv
                        ? string.Join(", ", lv.Select(kv => kv.Key + " " + Tpl(kv.Value)))
                        : "";
                    var head = Json.Truthy(voices)
                        ? Tpl(voices) + " voice line" + (voices is double vd && vd == 1 ? "" : "s")
                        : "voice lines";
                    bits.Add(perLang.Length > 0 ? head + " (" + perLang + ")" : head);
                }

                var icons = Member(Member(report, "bondIcons"), pid);
                if (Json.Truthy(icons))
                {
                    var count = Arr(icons).Count;
                    bits.Add(count + " bond icon" + (count == 1 ? "" : "s"));
                }
                var itemIcons = Member(Member(report, "itemIcons"), pid);
                if (Json.Truthy(itemIcons))
                {
                    var count = Arr(itemIcons).Count;
                    bits.Add(count + " item icon" + (count == 1 ? "" : "s"));
                }
                var art = Member(Member(report, "art"), pid);
                if (Json.Truthy(art))
                {
                    var list = Arr(art);
                    bits.Add(list.Count + " art entr" + (list.Count == 1 ? "y" : "ies") + " ("
                        + string.Join(", ", list.Select(Tpl)) + ")");
                }
                var skins = Member(Member(report, "skinsByPack"), pid);
                if (Json.Truthy(skins))
                    bits.Add(Tpl(skins) + " outfit" + (skins is double sd && sd == 1 ? "" : "s"));

                var flatArt = Member(Member(report, "flatArt"), pid);
                if (Json.Truthy(flatArt))
                {
                    var groups = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                    foreach (var keyObj in Arr(flatArt))
                    {
                        var key = Tpl(keyObj);
                        var i = key.IndexOf('.');
                        var table = i >= 0 ? key.Substring(0, i) : key.Substring(0, Math.Max(0, key.Length - 1));
                        if (!groups.TryGetValue(table, out var list))
                        {
                            list = new List<string>();
                            groups[table] = list;
                        }
                        list.Add(key);
                    }
                    foreach (var table in groups.Keys.OrderBy(k => k, StringComparer.Ordinal))
                    {
                        var keys = groups[table];
                        bits.Add(table + " +" + keys.Count + " (" + string.Join(", ", keys) + ")");
                    }
                }

                var support = Member(Member(report, "support"), pid);
                if (Json.Truthy(support)) bits.Add("助战 +" + Arr(support).Count);
                var operators = Member(Member(report, "operators"), pid);
                if (Json.Truthy(operators)) bits.Add("自选池 +" + Arr(operators).Count);

                var looks = Arr(Get(report, "looks"))
                    .Where(l => l is Dictionary<string, object> ld && Equals(Get(ld, "pack"), Get(p, "id")))
                    .ToList();
                var lookOperators = looks.Count(l => !Equals(Get(l, "kind"), "enemy"));
                var lookEnemies = looks.Count - lookOperators;
                if (lookOperators > 0) bits.Add(lookOperators + " 个干员没有模型（会画成贴图）");
                if (lookEnemies > 0) bits.Add(lookEnemies + " 个怪物没有模型（会画成贴图）");

                parts.Add(Tpl(Get(p, "name")) + "(" + pid + "): " + (bits.Count > 0 ? string.Join(", ", bits) : "nothing"));
            }
            if (Json.Truthy(Get(report, "supportOff")))
                parts.Add("助战 pool contributions off (support.json \"workshop\": false)");
            var errors = Arr(Get(report, "errors"));
            if (errors.Count > 0) parts.Add(errors.Count + " rejected record(s)");
            return string.Join("; ", parts);
        }
    }
}
