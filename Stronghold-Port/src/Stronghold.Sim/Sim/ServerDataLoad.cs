// Stronghold.Sim / ServerDataLoad.cs
//
// 逐行移植自原工程 server/data.js `loadData(dir, opts)` 的**装载判据**（不含深冻结 —— 那是 JS 的可变性问题）：
//   * 目录里的 `*.json`（小写后缀、排除 `UNLOADED_DATA`）按名字排序，一个文件一个顶层键（去 `.json`）；
//   * 目录不可读 ⇒ 一行 warn，随后照常返回（「没有游戏数据也能起」）；
//   * 单个文件解析失败 ⇒ 一行 error，**跳过该文件**（其余照旧）；
//   * `expected` 里缺的就点一行 warn；
//   * 创意工坊覆盖层：由宿主给出「合并后的表」，这里逐键写回（`null` = 这一层跳过）。
// 文件系统与 JSON 解析都注入。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class ServerDataLoad
    {
        /// <summary>`loadData(dir, { expected })`。</summary>
        public static Dictionary<string, object> LoadData(string dir, IWorkshopAssetsFs fs, Func<string, object> parseJson,
            List<string> expected, Action<string> warn, Action<string> error,
            Func<Dictionary<string, object>, Dictionary<string, object>> overlay = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            var names = new List<string>();
            var entries = fs != null ? fs.ListDirectory(dir) : null;
            if (entries == null)
            {
                warn?.Invoke("[data] cannot read " + dir + ": ENOENT — running without game data");
            }
            else
            {
                foreach (var name in entries)
                {
                    if (string.IsNullOrEmpty(name)) continue;
                    if (!fs.IsFile(dir + "/" + name)) continue;
                    string lower = name.ToLowerInvariant();
                    if (!lower.EndsWith(".json", StringComparison.Ordinal)) continue;
                    if (ServerData.UNLOADED_DATA.Contains(lower)) continue;
                    names.Add(name);
                }
                names.Sort(StringComparer.Ordinal);
            }

            foreach (var file in names)
            {
                string key = file.Substring(0, file.Length - ".json".Length);
                string text = fs.ReadText(dir + "/" + file);
                try
                {
                    if (text == null) throw new Exception("ENOENT");
                    if (parseJson == null) throw new Exception("no JSON parser injected");
                    outp[key] = parseJson(text);
                }
                catch (Exception err)
                {
                    error?.Invoke("[data] skipping " + file + ": " + err.Message);
                }
            }

            if (expected != null)
            {
                var missing = new List<string>();
                foreach (var k in expected) if (!outp.ContainsKey(k)) missing.Add(k + ".json");
                if (missing.Count > 0)
                    warn?.Invoke("[data] missing data files: " + string.Join(", ", missing));
            }

            if (overlay != null)
            {
                var merged = overlay(outp);
                if (merged != null)
                    foreach (var kv in merged) outp[kv.Key] = kv.Value;
            }
            return outp;
        }
    }
}
