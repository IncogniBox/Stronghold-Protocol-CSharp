// Stronghold.Sim / Content/Extensions.cs
//
// 逐行移植自原工程 server/sim/content/extensions.js（C2 / API v1 的可信脚本注册表）：
//   EXTENSIONS（kit 覆盖表）/ enemies / content / meta 四张注册表、owners、sealed、scriptGuard（动作预算 + 错误隔离）、
//   registerKit / registerEnemy / registerMeta / registerContent / installExtensions / registerExtensionMeta /
//   resetExtensions / sealExtensions / extensionRegistrations。
//
// 与 JS 的差异只在“怎么包装”：JS 用 Proxy 把 battle 的每个方法都套上预算检查；C# 没有 Proxy，改为在 kit / installer
// 交回来的委托边界上检查（与 JS 的 guard.wrap 同一口径：每次调用先 charge，抛错记 plugin:<id>）。battle 方法级
// 的 Proxy 语义（含 off 句柄改写）不在这里模拟。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>注册一个扩展的插件描述（extensions.js 的 plugin 参数）。</summary>
    public sealed class ExtPlugin
    {
        public string id;
        public double budget = double.NaN;
        public List<object> overrides = new List<object>();
    }

    public static class Extensions
    {
        static readonly Regex ID_RE = new Regex("^[A-Za-z0-9_:.#-]{1,128}$", RegexOptions.Compiled);

        /// <summary>插件 kit 覆盖表（kitKeyOf 的键 → builder）。</summary>
        public static readonly Dictionary<string, object> EXTENSIONS = new Dictionary<string, object>(StringComparer.Ordinal);

        sealed class EnemyReg
        {
            public ExtPlugin plugin;
            public Func<Dictionary<string, object>, Dictionary<string, object>> builder;
            public ScriptGuard guard;
        }

        sealed class ContentReg
        {
            public ExtPlugin plugin;
            public Action<Battle> install;
        }

        static readonly Dictionary<string, EnemyReg> enemies = new Dictionary<string, EnemyReg>(StringComparer.Ordinal);
        static readonly Dictionary<string, ContentReg> content = new Dictionary<string, ContentReg>(StringComparer.Ordinal);
        static readonly Dictionary<string, Dictionary<string, object>> meta = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> owners = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>注册表里那份 meta 处理器副本 → 插件 id（JS 的 `metaOwners` WeakMap）。</summary>
        sealed class MetaRefComparer : IEqualityComparer<Dictionary<string, object>>
        {
            public bool Equals(Dictionary<string, object> a, Dictionary<string, object> b) => ReferenceEquals(a, b);
            public int GetHashCode(Dictionary<string, object> o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }
        static readonly Dictionary<Dictionary<string, object>, string> metaOwners =
            new Dictionary<Dictionary<string, object>, string>(new MetaRefComparer());
        static bool sealedFlag;

        static object G(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> O(object o, string k) => KitShared.Obj(o, k);

        static DslException Fail(string code, string message) => new DslException(message, code);

        static string Canon(string id)
            => id != null && id.StartsWith("chess_", StringComparison.Ordinal) ? Regex.Replace(id, "_[ab]$", "") : id;

        static readonly HashSet<string> official = new HashSet<string>(
            Content.KITS.Keys.Select(Canon), StringComparer.Ordinal);

        /// <summary>这个 id 是不是官方 kit（`registerKit` 的覆盖闸门用；按 canon 比较）。</summary>
        public static bool IsOfficialKit(string id) => id != null && official.Contains(Canon(id));

        /// <summary>`plugin.overrides` 是否点名了这个官方 kit（原版 `some(x => canon(x) === canon(id))`）。</summary>
        public static bool OverridesDeclared(IEnumerable<string> overrides, string id)
            => overrides != null && overrides.Any(x => x != null && Canon(x) == Canon(id));

        static void Reserve(string kind, ExtPlugin plugin, string id)
        {
            if (sealedFlag) throw Fail("PLUGIN_SCRIPT_CONFLICT", "registration is closed after setup");
            if (id == null || !ID_RE.IsMatch(id)) throw Fail("PLUGIN_SCRIPT_CONFLICT", "invalid registration id");
            string key = kind + ":" + (kind == "kit" ? Canon(id) : id);
            if (owners.TryGetValue(key, out var prev))
                throw Fail("PLUGIN_SCRIPT_CONFLICT", id + ": " + prev + " and " + plugin.id + " both register this id");
            // [ASSUMED] 显式 manifest overrides 允许替换官方 kit，绝不替换另一个插件的 kit。
            if (kind == "kit" && official.Contains(Canon(id))
                && !(plugin.overrides ?? new List<object>()).Any(x => Canon(Convert.ToString(x)) == Canon(id)))
                throw Fail("PLUGIN_SCRIPT_OVERRIDE", plugin.id + " must declare overrides for official kit " + id);
            owners[key] = plugin.id;
        }

        // =============================================================================================================
        // scriptGuard（动作预算 + 错误隔离）

        /// <summary>一个插件的脚本守卫：每次包装过的委托调用先 charge，抛错记 `plugin:&lt;id&gt;`。</summary>
        public sealed class ScriptGuard
        {
            public readonly string pluginId;
            public readonly double limit;

            public ScriptGuard(string pluginId, double limit)
            {
                this.pluginId = pluginId;
                this.limit = limit;
            }

            bool Disabled(Battle battle) => DslBudget.Disabled(battle, pluginId);

            /// <summary>charge 通过才执行；JS 的 `if (!charge(...)) return;`。</summary>
            public bool Invoke(Battle battle, Unit unit, Action fn)
            {
                if (battle == null) { fn(); return true; }
                if (Disabled(battle)) return false;
                if (!DslBudget.Charge(battle, unit, pluginId, limit)) return false;
                try { fn(); }
                catch (Exception e) { battle.HandlerError("plugin:" + pluginId, unit, e); }
                return true;
            }

            public bool Invoke(Battle battle, Unit unit, Func<object> fn)
            {
                if (battle == null) { fn(); return true; }
                if (Disabled(battle)) return false;
                if (!DslBudget.Charge(battle, unit, pluginId, limit)) return false;
                try { fn(); }
                catch (Exception e) { battle.HandlerError("plugin:" + pluginId, unit, e); }
                return true;
            }

            /// <summary>深度包装一个 kit / 模块值：委托逐个套上 charge；普通对象/数组递归。</summary>
            public object Wrap(object value)
            {
                switch (value)
                {
                    case Action<Battle, Unit> au:
                        return (Action<Battle, Unit>)((b, u) => Invoke(b, u, () => au(b, u)));
                    case Action<Battle> ab:
                        return (Action<Battle>)(b => Invoke(b, null, () => ab(b)));
                    case Func<SkillCtx, object> sc:
                        return (Func<SkillCtx, object>)(ctx => Invoke(ctx?.battle as Battle, ctx?.unit, () => sc(ctx)));
                    case Func<SkillHitCtx, object> sh:
                        return (Func<SkillHitCtx, object>)(ctx => Invoke(ctx?.battle as Battle, ctx?.unit, () => sh(ctx)));
                    case Func<IAiBattle, Unit, Unit, AfterHitCtx, object> ah:
                        return (Func<IAiBattle, Unit, Unit, AfterHitCtx, object>)((b, u, t, c) => Invoke(b as Battle, u, () => ah(b, u, t, c)));
                    case Func<IAiBattle, Unit, Unit, AttackHitCtx, object> eh:
                        return (Func<IAiBattle, Unit, Unit, AttackHitCtx, object>)((b, u, t, c) => Invoke(b as Battle, u, () => eh(b, u, t, c)));
                    case Func<IAiBattle, Unit, AttackInfo, double> hf:
                        return (Func<IAiBattle, Unit, AttackInfo, double>)((b, u, info) =>
                        {
                            double n = 0;
                            Invoke(b as Battle, u, () => { n = hf(b, u, info); return null; });
                            return n;
                        });
                    case SkillSpec spec:
                        return WrapSpec(spec);
                    case Dictionary<string, object> d:
                    {
                        var outp = new Dictionary<string, object>(d.Count, StringComparer.Ordinal);
                        foreach (var kv in d) outp[kv.Key] = Wrap(kv.Value);
                        return outp;
                    }
                    case List<object> l:
                        return l.Select(Wrap).ToList();
                    default:
                        return value;
                }
            }

            /// <summary>SkillSpec 的委托字段包装（JS 里 spec 是普通对象，guard.wrap 会遍历到）。</summary>
            SkillSpec WrapSpec(SkillSpec s)
            {
                if (s == null) return null;
                var o = new SkillSpec
                {
                    id = s.id, name = s.name, kind = s.kind, spType = s.spType,
                    duration = s.duration, ammo = s.ammo, spCost = s.spCost, initSp = s.initSp,
                    charges = s.charges, maxCharges = s.maxCharges, trigger = s.trigger,
                    mods = s.mods, flags = s.flags, targeting = s.targeting,
                    attack = Wrap(s.attack) as Dictionary<string, object>,
                    heal = s.heal, allyTargets = s.allyTargets, activateOnDeploy = s.activateOnDeploy,
                    onStart = Wrap(s.onStart) as Func<SkillCtx, object>,
                    onEnd = Wrap(s.onEnd) as Func<SkillCtx, object>,
                    onTick = Wrap(s.onTick) as Func<SkillCtx, object>,
                    onHit = Wrap(s.onHit) as Func<SkillCtx, object>,
                    onAttack = Wrap(s.onAttack) as Func<SkillCtx, object>,
                    counter = s.counter,
                };
                return o;
            }
        }

        // =============================================================================================================
        // 注册

        public static void RegisterKit(ExtPlugin plugin, string id, Content.KitBuilder builder)
        {
            if (builder == null) throw Fail("PLUGIN_SCRIPT_CONFLICT", "kit builder must be a function");
            Reserve("kit", plugin, id);
            var guard = new ScriptGuard(plugin.id, plugin.budget);
            Content.KitBuilder fn = (bb, chess, def) => guard.Wrap(builder(bb, chess, def)) as Dictionary<string, object>;
            EXTENSIONS[id] = fn;
            if (id.StartsWith("chess_", StringComparison.Ordinal))
                foreach (var key in new[] { Canon(id), Canon(id) + "_a", Canon(id) + "_b" })
                    EXTENSIONS[key] = fn;
        }

        /// <summary>敌人 builder：`def => { install(battle, enemy) }`，在官方 enemySpawn 处理器之前安装。</summary>
        public static void RegisterEnemy(ExtPlugin plugin, string id,
            Func<Dictionary<string, object>, Dictionary<string, object>> builder)
        {
            if (builder == null) throw Fail("PLUGIN_SCRIPT_CONFLICT", "enemy builder must be a function");
            Reserve("enemy", plugin, id);
            enemies[id] = new EnemyReg { plugin = plugin, builder = builder, guard = new ScriptGuard(plugin.id, plugin.budget) };
        }

        public static void RegisterMeta(ExtPlugin plugin, string id, Dictionary<string, object> handler)
        {
            if (handler == null) throw Fail("PLUGIN_SCRIPT_CONFLICT", "meta handler required");
            Reserve("meta", plugin, id);
            // JS 浅拷贝一份再存（owner 记在副本上），原对象不受注册影响
            var h = new Dictionary<string, object>(handler, StringComparer.Ordinal);
            meta[id] = h;
            metaOwners[h] = plugin.id;
        }

        /// <summary>`extensionMetaOwner(handler)`：注册表里那份（副本）处理器属于哪个插件；官方 / 未知 ⇒ null。</summary>
        public static string ExtensionMetaOwner(Dictionary<string, object> handler)
            => handler != null && metaOwners.TryGetValue(handler, out var pid) ? pid : null;

        /// <summary>插件 meta 处理器（注册表收到的**那一份副本**；没有 ⇒ null）。</summary>
        public static Dictionary<string, object> MetaHandler(string id)
            => id != null && meta.TryGetValue(id, out var h) ? h : null;

        public static void RegisterContent(ExtPlugin plugin, Dictionary<string, object> module)
        {
            string id = (G(module, "id") as string) ?? plugin.id;
            Reserve("content", plugin, id);
            var guard = new ScriptGuard(plugin.id, plugin.budget);
            var install = G(module, "install") as Action<Battle>;
            content[id] = new ContentReg
            {
                plugin = plugin,
                install = install == null ? null : (Action<Battle>)(b => guard.Invoke(b, null, () => install(b))),
            };
            // 现在就解析注册，让冲突在组装期失败，而不是第一次匹配时。
            if (G(module, "registerMeta") is Action<Dictionary<string, object>> rm)
            {
                var reg = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["register"] = (Action<string, Dictionary<string, object>>)((key, h) => RegisterMeta(plugin, key, h)),
                };
                rm(reg);
            }
        }

        // =============================================================================================================
        // 安装

        public static void Install(Battle battle)
        {
            foreach (var r in content.Values)
            {
                try { r.install?.Invoke(battle); }
                catch (Exception e) { battle.HandlerError("plugin:" + r.plugin.id, null, e); }
            }
            if (enemies.Count > 0)
                battle.On("enemySpawn", (ctx, _) =>
                {
                    var enemy = G(ctx, "enemy") as Unit;
                    if (enemy == null) return;
                    EnemyReg r = null;
                    string defId = G(enemy.def, "id") as string ?? enemy.defId;
                    if (defId == null || !enemies.TryGetValue(defId, out r))
                    {
                        string key = G(enemy.def, "key") as string;
                        if (key == null || !enemies.TryGetValue(key, out r))
                        {
                            string id = G(enemy.def, "id") as string;
                            if (id == null || !enemies.TryGetValue(id, out r)) r = null;
                        }
                    }
                    if (r == null) return;
                    r.guard.Invoke(battle, enemy, () =>
                    {
                        var kit = r.guard.Wrap(r.builder(enemy.def)) as Dictionary<string, object>;
                        if (G(kit, "install") is Action<Battle, Unit> install) install(battle, enemy);
                    });
                }, 1000);
        }

        public static void RegisterExtensionMeta(Dictionary<string, object> registry)
        {
            var register = G(registry, "register") as Action<string, Dictionary<string, object>>;
            if (register == null) return;
            foreach (var kv in meta) register(kv.Key, kv.Value);
        }

        public static void Reset()
        {
            EXTENSIONS.Clear();
            enemies.Clear();
            content.Clear();
            meta.Clear();
            owners.Clear();
            metaOwners.Clear();
            sealedFlag = false;
        }

        public static void Seal() => sealedFlag = true;

        /// <summary>注册清单（键 → 插件 id），供元数据/诊断读取。</summary>
        public static List<Dictionary<string, object>> Registrations()
            => owners.Select(kv => KitShared.M("key", kv.Key, "pluginId", kv.Value)).ToList();
    }
}
