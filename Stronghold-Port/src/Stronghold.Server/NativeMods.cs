// Stronghold.Server / NativeMods.cs
//
// 工坊脚本插件在 C# 服务端的承载：**原生 mod 包**住在 `<app>/mods/<pluginId>/`（不是插件目录里 ——
// 插件目录的文件类型白名单与 JS 保持一致，`.dll` 不进 `plugins/`）。
//
// 纪律与 JS 的 trusted 运行时一致：
//   · 只有插件信任闸门放行（`SP_PLUGIN_SCRIPTS` + 本地监听地址 + `plugins/config.json` 的 pin）才会加载；
//   · dll 必须被 `mods/<id>/mod.lock.json` 的 `files` 逐字节 sha256 覆盖；
//   · 每个插件一个可卸载的 AssemblyLoadContext；`Stronghold.Sim` 从默认上下文解析（不重复加载引擎类型）；
//   · 只收 `ISimMod.Register` 登记的 kit builder，注册结果注入到该内容集的对局（`battle.opts["kits"]`）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Stronghold.Sim;
using Stronghold.Sim.Mods;

namespace Stronghold.Server
{
    /// <summary>原生 mod 经 `sp.meta.register` 登记的一条备战期处理器（键、处理器对象、属主插件）。</summary>
    internal sealed class NativeMeta
    {
        public string PluginId;
        public string Key;
        public object Handler;
    }

    internal static class NativeMods
    {
        internal sealed class Loaded
        {
            public string Error;
            public AssemblyLoadContext Context;
            public Dictionary<string, object> Kits = new Dictionary<string, object>(StringComparer.Ordinal);
            /// <summary>`sp.content.register` / `sp.enemies.register` 折成的战场安装器（`battleInstallers` 的形状）。</summary>
            public List<object> Installers = new List<object>();
            /// <summary>`sp.meta.register` 的登记（`kind:id` → 处理器对象）。</summary>
            public List<NativeMeta> Metas = new List<NativeMeta>();
            public string Entry;
        }

        static object Get(object o, string k) => KitShared.Get(o, k);

        /// <summary>原生 mod 包的目录（`<app>/mods/<pluginId>`）；不存在时返回 null。</summary>
        public static string DirOf(string appDir, string pluginId)
        {
            if (string.IsNullOrEmpty(appDir) || string.IsNullOrEmpty(pluginId)) return null;
            string dir = Path.Combine(appDir, "mods", pluginId);
            return Directory.Exists(dir) ? dir : null;
        }

        /// <summary>`mod.json` 的 `entry`（缺省 `mod/` 或根目录下的第一个 dll）。</summary>
        static string EntryOf(string dir)
        {
            try
            {
                string rel = null;
                string manifestFile = Path.Combine(dir, "mod.json");
                if (File.Exists(manifestFile))
                {
                    var m = Json.Parse(File.ReadAllText(manifestFile)) as Dictionary<string, object>;
                    rel = Get(m, "entry") as string;
                }
                if (!string.IsNullOrEmpty(rel)) return rel.Replace('\\', '/');
                var dlls = Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories)
                    .OrderBy(x => x, StringComparer.Ordinal).ToList();
                return dlls.Count == 0 ? null : Path.GetRelativePath(dir, dlls[0]).Replace('\\', '/');
            }
            catch { return null; }
        }

        /// <summary>
        /// 加载一个插件的原生 mod（`<app>/mods/<pluginId>`）。返回 `Kits`（id → <see cref="Content.KitBuilder"/>）或 `Error`；
        /// 没有 mod 目录时两者都为空（不是错误）。
        /// </summary>
        public static Loaded Load(string appDir, string pluginId, Dictionary<string, object> settings,
            IReadOnlyList<string> manifestOverrides = null)
        {
            var outp = new Loaded();
            string dir = DirOf(appDir, pluginId);
            if (dir == null) return outp;
            string rel = EntryOf(dir);
            if (rel == null) return outp;
            outp.Entry = rel;
            string full = Path.Combine(new[] { dir }.Concat(rel.Split('/')).ToArray());
            byte[] bytes;
            try { bytes = File.ReadAllBytes(full); }
            catch (Exception e) { outp.Error = "MOD_ENTRY_UNREADABLE: " + e.Message; return outp; }

            // 锁必须覆盖这个 dll（`mods/<id>/mod.lock.json` 的 files 表，只认 sha256）。
            var locked = new Dictionary<string, object>(StringComparer.Ordinal);
            try
            {
                var lockObj = Json.Parse(File.ReadAllText(Path.Combine(dir, "mod.lock.json"))) as Dictionary<string, object>;
                locked = Get(lockObj, "files") as Dictionary<string, object> ?? locked;
            }
            catch { /* 锁缺失：按未覆盖拒绝 */ }
            string sha = Sha256.Sha256Hex(bytes);
            if (!(locked.TryGetValue(rel, out var raw) && raw is Dictionary<string, object> lf
                  && Equals(Get(lf, "sha256"), sha)))
            {
                outp.Error = "MOD_LOCK: " + rel + " is not covered by mod.lock.json";
                return outp;
            }

            AssemblyLoadContext ctx = null;
            try
            {
                ctx = new AssemblyLoadContext("sp-mod-" + pluginId, isCollectible: true);
                ctx.Resolving += (context, name) =>
                {
                    // 引擎类型只从默认上下文拿：mod 与服务器共享同一份 Stronghold.Sim。
                    foreach (var asm in AssemblyLoadContext.Default.Assemblies)
                        if (string.Equals(asm.GetName().Name, name.Name, StringComparison.Ordinal)) return asm;
                    return null;
                };
                using var stream = new MemoryStream(bytes);
                var assembly = ctx.LoadFromStream(stream);
                List<string> permissions = new List<string>();
                var overrides = new List<string>(manifestOverrides ?? Array.Empty<string>());
                try
                {
                    var pm = Json.Parse(File.ReadAllText(Path.Combine(dir, "mod.json"))) as Dictionary<string, object>;
                    permissions = (Get(pm, "permissions") as List<object>)?.OfType<string>().ToList() ?? permissions;
                    // `mod.json` 也可以点名（原生包自己的声明）；与 `plugin.json` 的 `overrides` 取并集。
                    foreach (var o in (Get(pm, "overrides") as List<object>)?.OfType<string>() ?? Enumerable.Empty<string>())
                        if (!overrides.Contains(o)) overrides.Add(o);
                }
                catch { /* 没有 mod.json：不改权限 / 覆盖表 */ }
                var ctxObj = new SimModContext(pluginId, permissions,
                    settings as IReadOnlyDictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal),
                    overrides);
                var types = assembly.GetExportedTypes()
                    .Where(t => t.IsClass && !t.IsAbstract && typeof(ISimMod).IsAssignableFrom(t)
                                && t.GetConstructor(Type.EmptyTypes) != null)
                    .OrderBy(t => t.FullName, StringComparer.Ordinal)
                    .ToList();
                if (types.Count == 0)
                {
                    outp.Error = "MOD_ENTRY: no ISimMod implementation in " + rel;
                    return outp;
                }
                foreach (var t in types) ((ISimMod)Activator.CreateInstance(t)).Register(ctxObj);
                // 与 JS `extensions.js registerKit` 同一条：builder 的结果整份 `guard.wrap`（委托逐个套上动作预算 +
                // 错误归因），再放进注入表。预算额度沿用原版未声明时的默认值（`DslBudget.DEFAULT_BUDGET`）。
                var guard = new Extensions.ScriptGuard(pluginId, double.NaN);
                foreach (var kv in ctxObj.Kits)
                {
                    if (outp.Kits.ContainsKey(kv.Key))
                    {
                        outp.Error = "MOD_CONFLICT: " + pluginId + " registers kit " + kv.Key + " twice";
                        return outp;
                    }
                    var build = kv.Value;
                    outp.Kits[kv.Key] = (Content.KitBuilder)((bb, chess, def) =>
                        guard.Wrap(build(bb, chess, def)) as Dictionary<string, object>);
                }
                // meta：同一次装配里重复键在装配期失败（原版 reserve('meta', …) 的 PLUGIN_SCRIPT_CONFLICT）。
                foreach (var kv in ctxObj.Metas)
                {
                    foreach (var prev in outp.Metas)
                        if (string.Equals(prev.Key, kv.Key, StringComparison.Ordinal))
                        {
                            outp.Error = "MOD_CONFLICT: " + pluginId + " registers meta " + kv.Key + " twice";
                            return outp;
                        }
                    outp.Metas.Add(new NativeMeta { PluginId = pluginId, Key = kv.Key, Handler = kv.Value });
                }
                // content / enemy 注册折成「战场安装器」，走 `battleInstallers` 这条既有的每场注入路径（房间隔离）。
                foreach (var kv in ctxObj.Contents)
                {
                    var install = kv.Value;
                    outp.Installers.Add(KitShared.M("id", kv.Key,
                        "install", (Action<Battle>)(battle => guard.Invoke(battle, null, () => install(battle)))));
                }
                foreach (var kv in ctxObj.Enemies)
                {
                    string enemyId = kv.Key;
                    var builder = kv.Value;
                    outp.Installers.Add(KitShared.M("id", "enemy:" + enemyId,
                        "install", (Action<Battle>)(battle => battle.On("enemySpawn", (ctx, _) =>
                        {
                            var enemy = KitShared.Get(ctx, "enemy") as Unit;
                            if (enemy == null) return;
                            string defId = KitShared.Get(enemy.def, "id") as string ?? enemy.defId;
                            string key = KitShared.Get(enemy.def, "key") as string;
                            if (!string.Equals(defId, enemyId, StringComparison.Ordinal)
                                && !string.Equals(key, enemyId, StringComparison.Ordinal)) return;
                            guard.Invoke(battle, enemy, () =>
                            {
                                var kit = builder(enemy.def);
                                if (KitShared.Get(kit, "install") is Action<Battle, Unit> inst) inst(battle, enemy);
                            });
                        }, 1000))));
                }
                outp.Context = ctx;
                return outp;
            }
            catch (DslException e)
            {
                // 装配期拒绝带着原版的错误码（PLUGIN_PERMISSION_MISSING / PLUGIN_SCRIPT_CONFLICT …）。
                outp.Error = "MOD_LOAD: " + (e.code ?? "DSL") + ": " + e.Message;
                try { ctx?.Unload(); } catch { /* 卸载失败不影响服务 */ }
                return outp;
            }
            catch (Exception e)
            {
                outp.Error = "MOD_LOAD: " + e.GetType().Name + ": " + e.Message;
                try { ctx?.Unload(); } catch { /* 卸载失败不影响服务 */ }
                return outp;
            }
        }

        /// <summary>
        /// `--native-mod-selftest &lt;mod dir&gt;`：不开服务器，只跑「读锁 → 加载 → 打印登记的 kit」。
        /// 给冒烟 / 作者自检用；退出码 0 表示至少登记了一个 kit。
        /// </summary>
        public static int SelfTest(string dir)
        {
            try
            {
                string appDir = Path.GetDirectoryName(Path.GetFullPath(
                    dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
                // dir 是 `<app>/mods/<id>`：剥掉 `mods/<id>` 两层拿到 app 根。
                appDir = Path.GetDirectoryName(appDir);
                string id = Path.GetFileName(Path.GetFullPath(
                    dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
                var loaded = Load(appDir, id, null);
                var kits = loaded.Kits.Keys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();
                var metas = loaded.Metas.Select(m => (object)m.Key)
                    .OrderBy(x => (string)x, StringComparer.Ordinal).ToList();
                bool ok = loaded.Error == null && (kits.Count > 0 || metas.Count > 0 || loaded.Installers.Count > 0);
                Console.WriteLine(JsJson.Stringify(KitShared.M(
                    "ok", ok, "id", id, "entry", loaded.Entry, "kits", kits, "metas", metas,
                    "installers", (double)loaded.Installers.Count, "error", loaded.Error)));
                return ok ? 0 : 1;
            }
            catch (Exception e)
            {
                Console.WriteLine(JsJson.Stringify(KitShared.M(
                    "ok", false, "error", "SELFTEST: " + e.GetType().Name + ": " + e.Message)));
                return 1;
            }
        }
    }
}
