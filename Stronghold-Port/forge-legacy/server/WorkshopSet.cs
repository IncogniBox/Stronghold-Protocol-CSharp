using System;
using System.Collections.Generic;
using System.IO;

namespace Stronghold.Server
{
    /// <summary>
    /// `shared/workshop.js adjudicatePackGraph` 的**装载期接线**（DESIGN §28.48）：把所有 `pack.json` 能解析的包按
    /// `id` / `version` / `dependencies` / `conflicts` 交给 `Stronghold.Sim.WorkshopGraph`，得出真正装载的 id 集合 ——
    /// 缺失依赖 / 版本不合 / 互斥 / 级联 / 循环全部具名拒绝。
    ///
    /// JS 在 `server/index.js` 用**同一个裁剪点**喂给数据叠加层、身份清单、kits、面板、素材表、音乐库、公告与
    /// Lobby/Network（`adjudicatePackGraph(registryApplied.packs)` → `loadedForPayloads.packs`）。这一层是同一份
    /// 集合：每个扫描器都先问 `KeptIds`，否则一个依赖链断裂的包仍会把内容并进游戏数据。
    ///
    /// 按 workshop 目录缓存（包集合在装载期固定，与 JS 同）；第一次解析时把拒绝理由打进启动日志。
    /// </summary>
    internal static class WorkshopSet
    {
        /// <summary>一个通过形状层 / 启用闸门 / 声明判据的包（归一化后的清单就是装载器读的那一份）。</summary>
        internal sealed class LoadedPack
        {
            public string Id;
            public string Dir;
            public Dictionary<string, object> Manifest;
            /// <summary>`assetsIssues` 核对过的容器 sha256（没声明 `assets` 时为 null）—— 服务面直接复用，不重算。</summary>
            public string Digest;
        }

        sealed class Verdict
        {
            public HashSet<string> Kept;
            public Dictionary<string, LoadedPack> Packs;
        }

        static readonly object Gate = new object();
        static readonly Dictionary<string, Verdict> Cache = new Dictionary<string, Verdict>(StringComparer.Ordinal);

        /// <summary>
        /// 状态根（`server/modModules.js stateRootFor` 的位置：`--state` / `SP_STATE_DIR` / 工作目录下的 `state`）。
        /// 登记册 `mod-registry.json` 在这里 —— **永远不在** `workshop/` 包根里（否则会被当成一个包）。
        /// 启动时由 `Program` 设置；和 JS 一样，登记册在依赖裁决**之前**生效（被禁用的包对依赖方来说就是「不在」）。
        /// </summary>
        public static string StateRoot = Path.Combine(Environment.CurrentDirectory, "state");

        /// <summary>裁决后真正装载的包 id 集合（没有任何包 / 没有依赖冲突时就是全部包的 id）。</summary>
        public static HashSet<string> KeptIds(string appDir) => Resolve(appDir).Kept;

        /// <summary>
        /// `server/index.js`：`SP_WORKSHOP` 覆盖工坊根（Forge 编辑器的「试玩」子进程用它读到编辑器启动时的那棵包根），
        /// 否则就是 `<app>/workshop`。**只此一处解析**：每个读包目录的地方都走这里，别各拼一遍。
        /// </summary>
        public static string DirFor(string appDir)
        {
            string env = Environment.GetEnvironmentVariable("SP_WORKSHOP");
            if (!string.IsNullOrWhiteSpace(env))
            {
                try { return Path.GetFullPath(env.Trim()); }
                catch { /* 写坏的值按没设处理（JS 的 path.resolve 不会抛，但落地到同样的「读默认根」） */ }
            }
            return Path.Combine(appDir, "workshop");
        }

        /// <summary>这一个包在这台机器上装载了吗（被依赖裁决拒绝的包不在集合里）。</summary>
        public static bool IsKept(string appDir, string id) => KeptIds(appDir).Contains(id);

        /// <summary>
        /// 真正装载的包（id → 归一化清单 + 目录），按 id 排序。装载器只该读这一份 —— `loadWorkshop` 交给
        /// `applyWorkshop` / 素材合并 / 身份清单的就是 `normalizePackManifest` 的输出，而不是磁盘上的原文
        /// （原文与归一化在排序 / 去重 / 缺省上不同）。
        /// </summary>
        internal static List<LoadedPack> LoadedPacks(string appDir)
        {
            var verdict = Resolve(appDir);
            var outp = new List<LoadedPack>();
            foreach (var kv in verdict.Packs)
                if (verdict.Kept.Contains(kv.Key)) outp.Add(kv.Value);
            outp.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return outp;
        }

        static Verdict Resolve(string appDir)
        {
            string workshopDir = DirFor(appDir);
            lock (Gate)
            {
                if (Cache.TryGetValue(workshopDir, out var hit)) return hit;
            }
            var verdict = Adjudicate(workshopDir);
            lock (Gate) { Cache[workshopDir] = verdict; }
            return verdict;
        }

        static Verdict Adjudicate(string workshopDir)
        {
            // 操作者登记册先生效（`applyModRegistry`）：被禁用的包不进下面这份集合，于是它的依赖方会像「缺依赖」
            // 一样被级联拒绝 —— 与 JS 的 `applyModRegistry` → `adjudicatePackGraph` 同一个顺序。
            var states = ModRegistry.ReadStates(StateRoot);
            var all = new HashSet<string>(StringComparer.Ordinal);
            var loadedById = new Dictionary<string, LoadedPack>(StringComparer.Ordinal);
            var rows = new List<object>();
            if (Directory.Exists(workshopDir))
            {
                // `loadWorkshop` 只枚举非点目录，且按目录名排序（报告与裁决的行序都从这里来）。
                var names = new List<string>();
                foreach (var dir in Directory.EnumerateDirectories(workshopDir))
                {
                    string name = Path.GetFileName(dir);
                    if (name.StartsWith(".", StringComparison.Ordinal)) continue;
                    names.Add(name);
                }
                names.Sort(StringComparer.Ordinal);
                foreach (var name in names)
                {
                    string dir = Path.Combine(workshopDir, name);
                    string manifestFile = Path.Combine(dir, "pack.json");
                    if (!File.Exists(manifestFile))
                    {
                        // 一个目录自己声明了 `plugin.json` 是插件示例，不是工坊包：静默跳过（JS 同）。
                        if (File.Exists(Path.Combine(dir, "plugin.json"))) continue;
                        Console.Error.WriteLine($"[workshop] {name}: pack.json is missing");
                        continue;
                    }
                    Dictionary<string, object> manifest;
                    try { manifest = Stronghold.Sim.Json.Parse(File.ReadAllText(manifestFile)) as Dictionary<string, object>; }
                    catch (Exception e)
                    {
                        Console.Error.WriteLine($"[workshop] {name}: pack.json is unreadable: {e.Message}");
                        continue;
                    }
                    if (manifest == null)
                    {
                        Console.Error.WriteLine($"[workshop] {name}: pack.json is unreadable: not a JSON object");
                        continue;
                    }
                    // 清单的**形状层**（`shared/workshop.js normalizePackManifest`）：顶层键闭集 / id / content 成员 /
                    // voices / art / skins / operators / 中间层声明 / `combat: true` 闸门。判据只有一份（Sim 里那份），
                    // 这里只负责把拒绝接进装载集合 —— 「写了一个装载器不认识的键」以前会静默装载。
                    var hasAssets = Directory.Exists(Path.Combine(dir, "assets"));
                    var opts = new Dictionary<string, object>(StringComparer.Ordinal) { ["hasAssets"] = hasAssets };
                    var normalized = Stronghold.Sim.WorkshopNormalize.NormalizePackManifest(manifest, name, opts);
                    if (!(normalized.TryGetValue("ok", out var okRaw) && okRaw is bool ok && ok))
                    {
                        string code = normalized.TryGetValue("error", out var rawCode) ? rawCode as string : "BAD_MANIFEST";
                        string detail = normalized.TryGetValue("detail", out var rawDetail) ? rawDetail as string : "";
                        Console.Error.WriteLine($"[workshop] {name}: {code}: {detail}");
                        continue;
                    }
                    var packManifest = normalized.TryGetValue("pack", out var rawPack) && rawPack is Dictionary<string, object> packDict
                        ? packDict : null;
                    if (packManifest == null)
                    {
                        Console.Error.WriteLine($"[workshop] {name}: BAD_MANIFEST: normalizePackManifest returned no pack");
                        continue;
                    }
                    // `target: "stardust"`：声明型包，本引擎只**认识**它 —— 不进装载集合（JS 把这类包放进 `foreign`）。
                    if (Equals(AccountUtil.S(packManifest, "target"), "stardust"))
                    {
                        Console.WriteLine($"[workshop] {name}: target \"stardust\" — declaration-only, loaded by the Stardust host (not by this engine)");
                        continue;
                    }
                    // 启用声明（`shared/enabled.js packEnabled`）：装载期读一次，被关掉的包连内容文件都不读。
                    var enabled = Stronghold.Sim.Enabled.PackEnabled(packManifest);
                    if (!(enabled.TryGetValue("enabled", out var rawEnabled) && rawEnabled is bool isEnabled && isEnabled))
                    {
                        string reason = enabled.TryGetValue("reason", out var rawReason) ? rawReason as string : null;
                        Console.Error.WriteLine($"[workshop] {name}: {reason}");
                        continue;
                    }
                    string id = AccountUtil.S(packManifest, "id") ?? name;
                    if (states.TryGetValue(id, out var state) && state == "disabled")
                    {
                        Console.Error.WriteLine($"[mod-registry] \"{id}\" disabled (workshop/{name}/) — not loaded");
                        continue;
                    }
                    // 装载期的**声明判据**（`server/workshop.js`）：`assets`（容器 / 清单 / 旁挂 sha256）排在最前，
                    // 其余一条用不了的声明（面板模块 / server.* 模块 / i18n / 公告 / fx 清单 / 试玩名单）同样拒绝
                    // 整个包 —— 与 JS「装载了但没生效」那条最坏形态同一条纪律。
                    var assetGate = PackGates.CheckAssets(packManifest, dir);
                    var preIssues = PackGates.CheckPreDispatch(packManifest, dir);
                    var gateIssues = PackGates.Check(packManifest, dir);
                    if (assetGate.Issues.Count > 0 || preIssues.Count > 0 || gateIssues.Count > 0)
                    {
                        var first = assetGate.Issues.Count > 0 ? assetGate.Issues[0]
                            : preIssues.Count > 0 ? preIssues[0] : gateIssues[0];
                        Console.Error.WriteLine($"[workshop] {name}: {first.Code}: {first.Reason}");
                        continue;
                    }
                    // `assets.mirrors[]`：摘要对不上的那条**只停用镜像**（不拒包），但必须响亮地点名。
                    foreach (var mirror in PackGates.MirrorIssues(packManifest, assetGate.Digest))
                        Console.Error.WriteLine($"[workshop] {name}: {mirror.Code}: {mirror.Reason}");
                    all.Add(id);
                    loadedById[id] = new LoadedPack { Id = id, Dir = dir, Manifest = packManifest, Digest = assetGate.Digest };
                    // 本端口**不执行**包代码（`server.battle` / `server.meta` / `server.room` / `server.modules` 的模块不跑）。
                    // 装载照旧（形状与源码判据都过），但必须点名 —— 否则作者会以为它生效了。浏览器侧同样拿不到这些模块的
                    // URL，所以两端结果仍然一致（不是「一端算出了另一端不认」那种更坏的失败）。
                    if (packManifest.TryGetValue("server", out var rawServerDecl) && rawServerDecl is Dictionary<string, object> serverDecl)
                    {
                        var declared = new List<string>();
                        foreach (var kind in new[] { "battle", "meta", "room" })
                            if (serverDecl.ContainsKey(kind)) declared.Add("server." + kind);
                        if (serverDecl.TryGetValue("modules", out var rawMods) && rawMods is List<object> mods && mods.Count > 0)
                            declared.Add("server.modules");
                        if (declared.Count > 0)
                            Console.Error.WriteLine($"[port] {id}: {string.Join(" / ", declared)} declared but this port does not"
                                + " execute pack code — the module is not applied (the engine's own lanes stay served)");
                    }
                    var row = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = id,
                        // `normalizePackManifest` 把没写 version 的包归一化成 `0.0.0`；裁决层把 `0.0.0` 当「未声明」。
                        ["version"] = AccountUtil.S(packManifest, "version") ?? "0.0.0",
                    };
                    if (packManifest.TryGetValue("dependencies", out var dependencies) && dependencies != null)
                        row["dependencies"] = dependencies;
                    if (packManifest.TryGetValue("conflicts", out var conflicts) && conflicts != null)
                        row["conflicts"] = conflicts;
                    rows.Add(row);
                }
            }
            if (rows.Count == 0) return new Verdict { Kept = all, Packs = loadedById };

            var result = Stronghold.Sim.WorkshopGraph.AdjudicatePackGraph(rows);
            var kept = new HashSet<string>(StringComparer.Ordinal);
            if (result.TryGetValue("kept", out var rawKept) && rawKept is List<object> keptList)
            {
                foreach (var item in keptList)
                {
                    if (item is Dictionary<string, object> pack && pack.TryGetValue("id", out var rawId) && rawId is string id)
                        kept.Add(id);
                }
            }
            if (result.TryGetValue("refused", out var rawRefused) && rawRefused is List<object> refusedList)
            {
                foreach (var item in refusedList)
                {
                    if (!(item is Dictionary<string, object> row)) continue;
                    string id = row.TryGetValue("id", out var rawId) && rawId is string s ? s : null;
                    if (id == null) continue;
                    string reason = row.TryGetValue("reason", out var rawReason) && rawReason is string r ? r : "";
                    // 与 `server/index.js` 同一行日志（前缀是 `[mod-registry]`：这一步是装载期的登记册 / 依赖裁决）。
                    Console.Error.WriteLine($"[mod-registry] \"{id}\" refused: {reason}");
                }
            }
            return new Verdict { Kept = kept, Packs = loadedById };
        }
    }
}
