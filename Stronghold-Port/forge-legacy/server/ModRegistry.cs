using System;
using System.Collections.Generic;
using System.IO;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/modRegistry.js` 的**读**那一半：操作者的登记册（`mod-registry.json`，DESIGN §28.47）—— 记录这个
    /// 管理器装过什么，以及哪些包被**明确禁用**。写登记册的是 CLI / 编辑器，服务器只读；这里的判据与 JS 一样：
    ///
    ///   * 文件不在 = 空登记册（**不在登记册里的包 = 启用**：装一个包就该立刻能用，禁用是操作者的一次明确动作）；
    ///   * 一条坏登记项按**名字丢掉**并记一条日志（手改过的文件永远不会半生效）；
    ///   * 不认识的包 id（不是 `PACK_ID_RE`）同样点名丢掉。
    ///
    /// 只把 `id → state` 交给装载层：被禁用的包必须和一个装载失败的包**彻底一样**（没有内容、没有面板、没有素材、
    /// 没有身份），文件仍留在磁盘上。
    /// </summary>
    internal static class ModRegistry
    {
        public const string FileName = "mod-registry.json";
        const int RegistryVersion = 1;

        /// <summary>`readModRegistry`：包 id → `"enabled"` / `"disabled"`（只收形状合格的条目）。</summary>
        public static Dictionary<string, string> ReadStates(string stateRoot)
        {
            var states = new Dictionary<string, string>(StringComparer.Ordinal);
            string file = Path.Combine(stateRoot, FileName);
            if (!File.Exists(file)) return states;
            object parsed;
            try { parsed = Stronghold.Sim.Json.Parse(File.ReadAllText(file)); }
            catch (Exception e)
            {
                Console.Error.WriteLine($"[mod-registry] {FileName} unreadable ({e.Message}) — starting from an empty registry");
                return states;
            }
            if (!(parsed is Dictionary<string, object> root))
            {
                Console.Error.WriteLine($"[mod-registry] the registry file is not a JSON object");
                return states;
            }
            if (root.TryGetValue("version", out var rawVersion) && !(rawVersion is double version && version == RegistryVersion))
                Console.Error.WriteLine($"[mod-registry] \"version\": {Wire.Stringify(rawVersion)} is not {RegistryVersion} (read anyway)");
            if (root.TryGetValue("packs", out var rawPacks) && !(rawPacks is Dictionary<string, object>))
                Console.Error.WriteLine("[mod-registry] \"packs\" is not a JSON object (read as empty)");
            if (!(rawPacks is Dictionary<string, object> packs)) return states;

            foreach (var kv in packs)
            {
                if (!ModSets.IsModId(kv.Key))
                {
                    Console.Error.WriteLine($"[mod-registry] \"{kv.Key}\" is not a pack id (dropped)");
                    continue;
                }
                if (!(kv.Value is Dictionary<string, object> entry))
                {
                    Console.Error.WriteLine($"[mod-registry] {kv.Key}: the entry is not a JSON object");
                    continue;
                }
                string state = "enabled";
                if (entry.TryGetValue("state", out var rawState))
                {
                    if (!(rawState is string text) || (text != "enabled" && text != "disabled"))
                    {
                        Console.Error.WriteLine($"[mod-registry] {kv.Key}: \"state\": {Wire.Stringify(rawState)} is not one of enabled / disabled");
                        continue;
                    }
                    state = text;
                }
                states[kv.Key] = state;
            }
            return states;
        }
    }
}
