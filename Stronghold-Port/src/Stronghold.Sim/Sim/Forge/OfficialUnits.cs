// Stronghold.Sim / Forge/OfficialUnits.cs
//
// 逐行移植自原工程 server/plugins/officialUnits.js：`localOfficialUnits(dataDir)` 只读本地
// `.cache/gamedata/excel` 的官方表，版本是这些文件 sha256 的可复现指纹；工作台的字节从不进入这些表。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Stronghold.Sim
{
    public static class OfficialUnits
    {
        /// <summary>`localOfficialUnits(dataDir)`：返回 (charId, statuses) → { unit, version }；表只加载一次。</summary>
        public static Func<string, List<object>, Dictionary<string, object>> LocalOfficialUnits(string dataDir)
        {
            Dictionary<string, object> loaded = null;
            return (charId, statuses) =>
            {
                if (loaded == null) loaded = Load(dataDir);
                if (loaded.TryGetValue("error", out var err))
                    throw new Exception(err as string ?? "Local official tables unavailable");
                var tables = (Dictionary<string, object>)loaded["tables"];
                var unit = OfficialUnitBuilder.DeriveOfficialUnit(tables, charId, statuses);
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["unit"] = unit,
                    ["version"] = loaded["version"],
                };
            };
        }

        static Dictionary<string, object> Load(string dataDir)
        {
            try
            {
                string root = Path.GetFullPath(Path.Combine(dataDir, "..", ".cache", "gamedata"));
                var tables = new Dictionary<string, object>(StringComparer.Ordinal);
                var hashes = new List<string>();
                foreach (var pair in new[]
                {
                    (key: "charTable", name: "character_table"),
                    (key: "skillTable", name: "skill_table"),
                    (key: "rangeTable", name: "range_table"),
                })
                {
                    byte[] bytes = File.ReadAllBytes(Path.Combine(root, "excel", pair.name + ".json"));
                    tables[pair.key] = Json.Parse(Encoding.UTF8.GetString(bytes));
                    hashes.Add(Sha256.Sha256Hex(bytes));
                }
                foreach (var pair in new[]
                {
                    (key: "uniequip", name: "uniequip_table"),
                    (key: "battleEquip", name: "battle_equip_table"),
                })
                {
                    try
                    {
                        byte[] bytes = File.ReadAllBytes(Path.Combine(root, "excel", pair.name + ".json"));
                        tables[pair.key] = Json.Parse(Encoding.UTF8.GetString(bytes));
                        hashes.Add(Sha256.Sha256Hex(bytes));
                    }
                    catch { /* no selected module */ }
                }
                try
                {
                    byte[] bytes = File.ReadAllBytes(Path.Combine(root, "excel", "activity_table.json"));
                    var act = Json.Parse(Encoding.UTF8.GetString(bytes));
                    tables["ac"] = act is Dictionary<string, object> ad && ad.TryGetValue("autoChessData", out var acd) ? acd : null;
                    hashes.Add(Sha256.Sha256Hex(bytes));
                }
                catch { /* builder's default trigger */ }
                string version = "sha256:" + Sha256.Sha256Hex(string.Join("\n", hashes));
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tables"] = tables,
                    ["version"] = version,
                };
            }
            catch (Exception e)
            {
                string code = e is FileNotFoundException || e is DirectoryNotFoundException ? "ENOENT"
                    : e is UnauthorizedAccessException ? "EACCES" : e.Message;
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["error"] = "Local official character/skill/range tables unavailable: " + code,
                };
            }
        }
    }
}
