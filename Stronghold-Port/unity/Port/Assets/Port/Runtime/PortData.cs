// unity/Port/Assets/Port/Runtime/PortData.cs
//
// 运行时数据装载：StreamingAssets/stronghold-data/*.json（由 tools/sync-unity-data.mjs 同步）。
// 与 Node 侧 DataSource 的输入表一一对应（文件名 = 表名）。
using System;
using System.Collections.Generic;
using System.IO;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public static class PortData
    {
        public static string StreamingDir => Path.Combine(Application.streamingAssetsPath, "stronghold-data");

        public static Dictionary<string, object> LoadDir(string dir)
        {
            if (!Directory.Exists(dir)) throw new Exception("missing data dir: " + dir);
            var tables = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var path in Directory.GetFiles(dir, "*.json"))
                tables[Path.GetFileNameWithoutExtension(path)] = Json.Parse(File.ReadAllText(path));
            return tables;
        }

        /// <summary>
        /// 装载基础数据；指定版本（`data/versions/&lt;slug&gt;` 的目录名）时按文件覆盖同样的表，
        /// 与 Web 端「版本目录里的文件覆盖默认版本」的规则一致。版本目录不存在时保持基础数据。
        /// </summary>
        public static Dictionary<string, object> LoadStreaming(string version = null)
            => LoadVersioned(StreamingDir, version);

        public static Dictionary<string, object> LoadVersioned(string dir, string version)
        {
            var tables = LoadDir(dir);
            if (string.IsNullOrEmpty(version)) return tables;
            var vdir = Path.Combine(dir, "versions", version);
            if (!Directory.Exists(vdir)) return tables;
            foreach (var path in Directory.GetFiles(vdir, "*.json"))
                tables[Path.GetFileNameWithoutExtension(path)] = Json.Parse(File.ReadAllText(path));
            return tables;
        }

        /// <summary>按 id 取舞台对象。</summary>
        public static Dictionary<string, object> Stage(Dictionary<string, object> tables, string id)
            => (Dictionary<string, object>)((Dictionary<string, object>)tables["stages"])[id];

        /// <summary>最早（字典序）的舞台 id：冒烟固定用它。</summary>
        public static string FirstStage(Dictionary<string, object> tables)
        {
            var stages = (Dictionary<string, object>)tables["stages"];
            string id = null;
            foreach (var k in stages.Keys)
                if (id == null || string.CompareOrdinal(k, id) < 0) id = k;
            return id;
        }
    }
}
