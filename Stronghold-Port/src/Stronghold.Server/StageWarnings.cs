using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/plugins/stageWarnings.js`：插件作者诊断，只报警告，绝不改放置或战斗数据（DESIGN §36.21）。
    ///   * `BossCentreWarnings(data)`：Boss 模式的中央列 10 在 1..5 行可部署 —— 双方映射到同一格，战斗只放第一个单位；
    ///   * `PluginStageWarnings(plugin, dataDir)`：只读、不跑脚本，用与 C1 相同的补丁 / 记录展开器看这个文件夹的关卡切片。
    /// </summary>
    internal static class StageWarnings
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        public static List<object> BossCentreWarnings(Dictionary<string, object> data)
        {
            var used = new List<string>();
            foreach (var mRaw in (Get(Get(data, "config"), "modes") as Dictionary<string, object> ?? new()).Values)
            {
                if (!(mRaw is Dictionary<string, object> mode) || Equals(Get(mode, "type"), "SINGLE")) continue;
                string modeId = Get(mode, "modeId") as string ?? "";
                if (modeId.StartsWith("mode_single_", StringComparison.Ordinal)) continue;
                bool boss = (Get(mode, "rounds") as Dictionary<string, object> ?? new()).Values
                    .Any(r => Truthy(Get(r, "isBoss")) || Truthy(Get(r, "isHidden")));
                if (!boss) continue;
                foreach (var id in Get(mode, "stages") as List<object> ?? new List<object>())
                    if (id is string sid && !used.Contains(sid)) used.Add(sid);
            }
            var issues = new List<object>();
            foreach (var id in used)
            {
                var stage = Get(Get(data, "stages"), id) as Dictionary<string, object>;
                if (stage == null || !(Get(stage, "rows") is List<object> rows)) continue;
                var badRows = new List<double>();
                for (int row = 1; row <= 5; row++)
                {
                    string rowText = row < rows.Count ? rows[row] as string : null;
                    if (rowText == null || rowText.Length <= 10) continue;
                    string glyph = rowText.Substring(10, 1);
                    var tile = Get(Get(stage, "tiles") ?? Get(stage, "legend"), glyph) as Dictionary<string, object>;
                    var buildable = Get(tile, "buildable") as string;
                    bool deployable = buildable == "ALL" || buildable == "MELEE" || buildable == "RANGED";
                    if (!deployable && Get(stage, "devices") is List<object> devices)
                        deployable = devices.Any(d => Truthy(Get(d, "active"))
                            && (Equals(Get(d, "role"), "platform") || Equals(Get(d, "role"), "waterPlatform"))
                            && Get(d, "pos") is List<object> pos && pos.Count >= 2
                            && KitShared.Num(pos[0]) == row && KitShared.Num(pos[1]) == 10);
                    if (deployable) badRows.Add(row);
                }
                if (badRows.Count == 0) continue;
                // [ASSUMED] 一个关卡一条发现，受影响的行升序。
                string name = Get(stage, "name") as string;
                string stageName = !string.IsNullOrEmpty(name) ? name + " (" + id + ")" : id;
                string rowText2 = string.Join(", ", badRows.Select(r => GameLogicShared.JsNum(r)));
                string detail = "stage " + stageName + ": boss centre column 10 is deployable at field rows " + rowText2
                    + "; both players map to the same tile and battle deploys only the first unit";
                issues.Add(KitShared.M("level", "warning", "code", "PLUGIN_BOSS_CENTRE_DEPLOYABLE", "text", detail,
                    "params", KitShared.M("stage", stageName, "rows", rowText2), "at", new List<object> { "stages", id }));
            }
            return issues;
        }

        /// <summary>只读：这个插件的 data/stages/modes 切片合并到官方的 config/stages 上，再看 Boss 中列。</summary>
        public static List<object> PluginStageWarnings(string pluginId, Dictionary<string, object> manifest,
            ContentData.Snapshot content, string dataDir)
        {
            var parts = new List<(List<object> ops, List<object> records)>();
            var documents = content?.Documents;
            if (documents == null) return new List<object>();
            foreach (var part in new[] { "data", "stages", "modes" })
            {
                foreach (var relObj in PartFiles(manifest, part))
                {
                    if (!(relObj is string rel) || !documents.TryGetValue(rel, out var doc)) continue;
                    List<object> entries = part == "data"
                        ? Get(doc, "entries") as List<object>
                        : (doc is List<object> list ? list : new List<object> { doc })
                            .Select(v => { var copy = v is Dictionary<string, object> d ? new Dictionary<string, object>(d, StringComparer.Ordinal) : new Dictionary<string, object>(StringComparer.Ordinal); copy["file"] = part; return (object)copy; }).ToList();
                    List<object> ops = part == "data" && Equals(Get(doc, "patch"), 1.0)
                        ? (Get(doc, "ops") as List<object> ?? new List<object>()).Where(op => Equals(Get(op, "file"), "stages") || Equals(Get(op, "file"), "config")).ToList()
                        : null;
                    var records = entries?.Where(r => Equals(Get(r, "file"), "stages") || Equals(Get(r, "file"), "modes")).ToList();
                    if ((ops != null && ops.Count > 0) || (records != null && records.Count > 0)) parts.Add((ops, records));
                }
            }
            if (parts.Count == 0) return new List<object>();
            Dictionary<string, object> data;
            try
            {
                data = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["config"] = Json.Parse(File.ReadAllText(Path.Combine(dataDir, "config.json"))),
                    ["stages"] = Json.Parse(File.ReadAllText(Path.Combine(dataDir, "stages.json"))),
                };
            }
            catch { return new List<object>(); }
            var settings = Patch.NormalizeSettings(manifest.TryGetValue("settings", out var s) ? s as Dictionary<string, object> : null);
            foreach (var (ops, records) in parts)
            {
                foreach (var op in ops ?? new List<object>())
                    data = (Dictionary<string, object>)Patch.ApplyPatches(data, new List<object> { op },
                        KitShared.M("pluginId", pluginId, "settings", settings))["data"];
                foreach (var record in records ?? new List<object>())
                    data = (Dictionary<string, object>)Records.ExpandRecords(data, new List<object> { record }, pluginId)["data"];
            }
            return BossCentreWarnings(data);
        }

        static List<object> PartFiles(Dictionary<string, object> manifest, string part)
            => KitShared.Get(KitShared.Get(KitShared.Get(manifest, "parts"), part), "files") as List<object> ?? new List<object>();
    }
}
