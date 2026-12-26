// Stronghold.Sim / ServerData.cs
//
// 逐行移植自原工程 server/data.js 的**索引读取面**（文件加载与深冻结是宿主的事）：
//   * `DATA_FILES` / `UNLOADED_DATA` / `INDEXED_FILES` 三张表；
//   * `ownRecord(map, id)` —— 只认**自有属性**（客户端 id 永远碰不到 Object.prototype 上的成员）、只认对象；
//   * `lookup(file, id, data)` / `getConfig(data)` / `getMode(modeId, data)`。
// 数据包读数：getConfig / getMode。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class ServerData
    {
        /// <summary>游戏期望的数据文件（基名，不含 `.json`）。</summary>
        public static readonly List<string> DATA_FILES = new List<string>
        {
            "config", "chess", "bonds", "garrisons", "items", "bands", "effects", "choices",
            "enemies", "factions", "waves", "stages", "bosses", "tokens", "assets", "backups",
        };

        /// <summary>`data/*.json` 里服务端从不读的文件（官方特效的清单，只有浏览器取）。</summary>
        public static readonly List<string> UNLOADED_DATA = new List<string> { "local-fx.json" };

        /// <summary>按 id 取记录的文件的索引名（与 `public/js/data.js` 的 getter 同名）。</summary>
        public static readonly Dictionary<string, string> INDEXED_FILES = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["chess"] = "getChess", ["bonds"] = "getBond", ["garrisons"] = "getGarrison",
            ["items"] = "getItem", ["bands"] = "getBand", ["effects"] = "getEffect",
            ["enemies"] = "getEnemy", ["waves"] = "getWave", ["stages"] = "getStage",
            ["bosses"] = "getBoss", ["tokens"] = "getToken",
        };

        /// <summary>`ownRecord(map, id)`：自有键、值必须是对象。</summary>
        public static object OwnRecord(object map, object id)
        {
            if (!(id is string key) || key.Length == 0) return null;
            if (!(map is Dictionary<string, object> dict)) return null;
            if (!dict.TryGetValue(key, out var rec)) return null;
            return rec as Dictionary<string, object> ?? (object)(rec as List<object>);
        }

        /// <summary>`lookup(file, id, data)`：数据对象里没有这个文件 / 不是自有键 ⇒ null。</summary>
        public static object Lookup(Dictionary<string, object> data, string file, object id)
        {
            if (data == null || string.IsNullOrEmpty(file)) return null;
            if (!data.TryGetValue(file, out var map)) return null;
            return OwnRecord(map, id);
        }

        /// <summary>`getConfig(data)`。</summary>
        public static Dictionary<string, object> GetConfig(Dictionary<string, object> data)
            => data != null && data.TryGetValue("config", out var cfg) ? cfg as Dictionary<string, object> : null;

        /// <summary>`getMode(modeId, data)`：`config.modes[modeId]`。</summary>
        public static object GetMode(object modeId, Dictionary<string, object> data)
        {
            var cfg = GetConfig(data);
            if (cfg == null) return null;
            var modes = cfg.TryGetValue("modes", out var m) ? m as Dictionary<string, object> : null;
            return OwnRecord(modes, modeId as string);
        }

        /// <summary>`containerDigestBytes(digest)`：摘要本身的 UTF-8 字节（下载清单里那一行的载荷）。</summary>
        public static byte[] ContainerDigestBytes(string digest)
            => System.Text.Encoding.UTF8.GetBytes(digest ?? "");
    }
}
