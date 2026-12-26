// Stronghold.Sim / PluginFxRecords.cs
//
// 逐行移植自原工程 server/plugins/fxRecords.js：可选的展示元数据在 shared/ 与 sim/ 之外编译，旧的 content 身份
// 保持逐字节相同。
//   * `compilePluginFxDsl`：把插件专用的 `fx(kind:"plugin", id)` 改写成既有的 `fx(kind,{id,skill,dur})`；
//   * `expandFxRecords`：记录装载时先校验 `fx`，展开记录（去掉 fx 再放回干员的 chess / DIY 单位上）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class PluginFxRecords
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        public static object CompilePluginFxDsl(object doc, string pluginId) => Walk(doc, pluginId, 0);

        static object Walk(object v, string pluginId, int depth)
        {
            if (depth > 24) throw new PluginSpecError("PLUGIN_DSL_ACTION", "fx", "effect DSL nesting exceeds 24");
            if (v is List<object> arr) return arr.Select(x => Walk(x, pluginId, depth + 1)).ToList();
            if (!(v is Dictionary<string, object> obj)) return v;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in obj) outp[kv.Key] = Walk(kv.Value, pluginId, depth + 1);
            if (outp.TryGetValue("fx", out var fxRaw) && fxRaw is Dictionary<string, object> body
                && Equals(Get(body, "kind"), "plugin"))
            {
                if (!VfxPluginFormat.FxId(Get(body, "id")))
                    throw new PluginSpecError("PLUGIN_DSL_ACTION", "fx.id", "plugin fx requires a local effect id");
                if (body.ContainsKey("skill"))
                    throw new PluginSpecError("PLUGIN_DSL_ACTION", "fx.skill", "skill is reserved for the compiled effect address");
                outp["fx"] = new Dictionary<string, object>(body, StringComparer.Ordinal)
                {
                    ["id"] = true,
                    ["skill"] = VfxPluginFormat.FxNamespace(pluginId) + (string)Get(body, "id"),
                };
            }
            return outp;
        }

        public static Dictionary<string, object> ExpandFxRecords(object data, List<object> records, Dictionary<string, object> options,
            RecordExpander expand = null)
        {
            records = records ?? new List<object>();
            var problems = new List<object>();
            for (int i = 0; i < records.Count; i++)
            {
                var fx = Get(records[i], "fx") as Dictionary<string, object>;
                foreach (var s in VfxPluginFormat.OperatorFxProblems(fx))
                    problems.Add(DataUtils.Problem("PLUGIN_RECORD_TYPE", "records[" + i + "].fx", s));
            }
            if (problems.Count > 0) return KitShared.M("data", data, "problems", problems);
            var clean = records.Select(r =>
            {
                if (!(r is Dictionary<string, object> rec) || !rec.ContainsKey("fx")) return r;
                var rest = new Dictionary<string, object>(rec, StringComparer.Ordinal);
                rest.Remove("fx");
                return (object)rest;
            }).ToList();
            var result = (expand ?? PluginGameplayRecords.ExpandGameplayRecords)(data, clean, options);
            if (((List<object>)result["problems"]).Count > 0) return result;
            var outData = (Dictionary<string, object>)result["data"];
            foreach (var r in records)
            {
                if (!(Get(r, "op") is double op) || op != 1 || !(r is Dictionary<string, object> rec) || !rec.ContainsKey("fx")) continue;
                var fx = (Dictionary<string, object>)DataUtils.Clone(rec["fx"]);
                string charId = Get(rec, "charId") as string;
                var unit = Get(Get(Get(outData, "backups"), "units"), charId) as Dictionary<string, object>;
                if (unit != null) unit["fx"] = fx;
                foreach (var c in (Get(outData, "chess") as Dictionary<string, object> ?? new()).Values)
                    if (c is Dictionary<string, object> chess && Equals(Get(chess, "charId"), charId)) chess["fx"] = fx;
            }
            return result;
        }
    }
}
