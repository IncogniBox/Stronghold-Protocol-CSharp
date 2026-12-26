// Stronghold.Sim / WorkshopTouchedFiles.cs
//
// 逐行移植自原工程 server/workshop.js `workshopTouchedFiles(loaded)`（1199–1245）：
// 已加载包**碰过的**数据文件之并集 —— 服务端必须把**合并后**的那一份发给浏览器，其余数据文件照旧走磁盘。
// 三类贡献：
//   * 内容文件（`p.files` 的键），`units` 例外地落到 `backups`（`data/` 里没有顶层 `units.json`）；
//   * 并进 `assets.json` 的那批声明（配音 / 盟约图标 / 装备图标 / 外观素材 / 时装 / 形态 / 静态相位）；
//   * 并进 `support`（助战）与 `backups`（自选池 / 自选池摘除）的那两条。
// 返回值是**插入顺序**的去重列表（与 JS `Set` 的迭代次序一致）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class WorkshopTouchedFiles
    {
        public static List<string> TouchedFiles(Dictionary<string, object> loaded)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var outp = new List<string>();
            void Add(string name)
            {
                if (seen.Add(name)) outp.Add(name);
            }

            var packs = loaded != null && loaded.TryGetValue("packs", out var pv) ? pv as List<object> : null;
            if (packs == null) return outp;
            foreach (var raw in packs)
            {
                var pack = raw as Dictionary<string, object>;
                if (pack == null) continue;

                if (pack.TryGetValue("files", out var fv) && fv is Dictionary<string, object> files)
                    foreach (var key in files.Keys) Add(key == "units" ? "backups" : key);

                if (KeyCount(Get(pack, "voices")) > 0 || KeyCount(Get(pack, "voiceLangs")) > 0) Add("assets");
                if (KeyCount(Get(pack, "bondIcons")) > 0) Add("assets");
                if (KeyCount(Get(pack, "itemIcons")) > 0) Add("assets");
                if (KeyCount(Get(pack, "art")) > 0) Add("assets");
                if (Get(pack, "skins") is List<object> skins && skins.Count > 0) Add("assets");
                if (KeyCount(Get(pack, "forms")) > 0) Add("assets");
                var fx = Get(pack, "fx") as Dictionary<string, object>;
                if (Get(fx, "silentPhases") is List<object> phases && phases.Count > 0) Add("assets");
                if (Get(pack, "support") is List<object> support && support.Count > 0) Add("support");
                if (KeyCount(Get(pack, "operators")) > 0) Add("backups");
                if (Get(pack, "stripDiyOverlaps") is bool strip && strip) Add("backups");
            }
            return outp;
        }

        static object Get(object o, string k) => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>`Object.keys(value).length` 的等价物（null → 0；数组 / 字符串按 JS 的键语义数）。</summary>
        static int KeyCount(object value)
        {
            if (value is Dictionary<string, object> d) return d.Count;
            if (value is List<object> l) return l.Count;
            if (value is string s) return s.Length;
            return 0;
        }
    }
}
