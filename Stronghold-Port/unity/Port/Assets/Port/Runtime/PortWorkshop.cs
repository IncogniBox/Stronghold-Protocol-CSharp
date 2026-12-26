// unity/Port/Assets/Port/Runtime/PortWorkshop.cs
//
// 运行时工坊包装载：读取 StreamingAssets/stronghold-data/workshop/<pack>/，
// 用移植后的 normalizePackManifest + normalizeContentFile 校验，再走 applyWorkshop 合并进官方数据。
// 工坊包是纯数据（pack.json + 内容 JSON），所以 Unity 侧不需要 Node 也能装载。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stronghold.Sim;

namespace Stronghold.Port
{
    public static class PortWorkshop
    {
        public sealed class LoadResult
        {
            public Dictionary<string, object> Data;
            public List<object> Packs = new List<object>();
            public List<object> Errors = new List<object>();
            public List<string> Ids = new List<string>();
        }

        public static string WorkshopDir => Path.Combine(PortData.StreamingDir, "workshop");

        /// <summary>扫描、校验并合并所有工坊包；没有目录/没有包时原样返回官方表。</summary>
        public static LoadResult LoadAndApply(Dictionary<string, object> tables)
        {
            var res = new LoadResult { Data = tables };
            if (!Directory.Exists(WorkshopDir)) return res;
            foreach (var dir in Directory.GetDirectories(WorkshopDir)
                         .OrderBy(x => Path.GetFileName(x), StringComparer.Ordinal))
            {
                var dirName = Path.GetFileName(dir);
                var manifestPath = Path.Combine(dir, "pack.json");
                if (!File.Exists(manifestPath)) continue;
                object raw;
                try { raw = Json.Parse(File.ReadAllText(manifestPath)); }
                catch (Exception e)
                {
                    res.Errors.Add(KitShared.M("pack", dirName, "code", "BAD_JSON", "reason", e.Message));
                    continue;
                }
                var norm = WorkshopNormalize.NormalizePackManifest(raw, dirName);
                if (!(KitShared.Get(norm, "ok") is bool ok && ok))
                {
                    res.Errors.Add(KitShared.M("pack", dirName, "code", KitShared.Get(norm, "error"),
                        "reason", KitShared.Get(norm, "detail")));
                    continue;
                }
                var pack = (Dictionary<string, object>)KitShared.Get(norm, "pack");
                // Stardust 目标包与显式 enabled:false 的包不进这一层
                if (Equals(KitShared.Get(pack, "target"), "stardust")) continue;
                if (KitShared.Get(pack, "enabled") is bool enabled && !enabled) continue;
                var packId = Convert.ToString(KitShared.Get(pack, "id")) ?? dirName;
                var files = new Dictionary<string, object>(StringComparer.Ordinal);
                bool broke = false;
                foreach (var fileObj in KitShared.Get(pack, "content") as List<object> ?? new List<object>())
                {
                    if (!(fileObj is string file) || file.Length == 0) continue;
                    var path = Path.Combine(dir, file + ".json");
                    if (!File.Exists(path))
                    {
                        res.Errors.Add(KitShared.M("pack", packId, "file", file, "code", "MISSING_CONTENT",
                            "reason", "pack.json content declares \"" + file + "\", but " + file + ".json is not in the pack directory"));
                        broke = true;
                        break;
                    }
                    object parsed;
                    try { parsed = Json.Parse(File.ReadAllText(path)); }
                    catch (Exception e)
                    {
                        res.Errors.Add(KitShared.M("pack", packId, "file", file, "code", "BAD_JSON", "reason", e.Message));
                        broke = true;
                        break;
                    }
                    var content = WorkshopExtras.NormalizeContentFile(file, parsed);
                    if (!(KitShared.Get(content, "ok") is bool cok && cok))
                    {
                        res.Errors.Add(KitShared.M("pack", packId, "file", file, "code", KitShared.Get(content, "error"),
                            "reason", KitShared.Get(content, "detail")));
                        broke = true;
                        break;
                    }
                    files[file] = KitShared.Get(content, "records");
                }
                if (broke) continue;
                pack["files"] = files;
                res.Packs.Add(pack);
                res.Ids.Add(packId);
            }
            if (res.Packs.Count == 0) return res;
            // 依赖 / 互斥 / 级联 / 循环：被拒的包在这里点名，剩下的才进叠加层
            var graph = WorkshopGraph.AdjudicatePackGraph(res.Packs);
            var kept = KitShared.Get(graph, "kept") as List<object> ?? res.Packs;
            foreach (var r in KitShared.Get(graph, "refused") as List<object> ?? new List<object>())
                res.Errors.Add(KitShared.M("pack", KitShared.Get(r, "id"), "code", "PACK_REFUSED",
                    "reason", KitShared.Get(r, "reason")));
            res.Packs = kept;
            res.Ids = kept.Select(p => Convert.ToString(KitShared.Get(p, "id"))).Where(x => !string.IsNullOrEmpty(x)).ToList();
            if (res.Packs.Count == 0) return res;
            var applied = WorkshopApply.ApplyWorkshop(tables, res.Packs);
            res.Data = (Dictionary<string, object>)KitShared.Get(applied, "data");
            foreach (var e in KitShared.Get(KitShared.Get(applied, "report"), "errors") as List<object> ?? new List<object>())
                res.Errors.Add(e);
            return res;
        }
    }
}
