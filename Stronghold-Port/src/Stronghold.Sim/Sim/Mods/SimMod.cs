// Stronghold.Sim / Mods/SimMod.cs
//
// **C# 原生 mod 契约**：工坊脚本插件（`class: "script"` / `trusted`，`sim.code`）在 C# 服务端的落地形式。
//
// 原版脚本插件的入口是 `export default function setup(sp)`，用 `sp.kits.register(id, bb => kit)` 把一套
// skills / talents 挂到某个 chessId 上（见 app/plugins/_template/script/sim/index.js）。C# 里没有 JS 对象模型，
// 所以作者把同样的注册写成实现 `ISimMod` 的类，编译成 DLL 放进 `<app>/plugins/<id>/mod/`；服务器在受信任判定
// 通过后加载它，并把注册出来的 kit 注入到该内容集的对局（`battle.opts["kits"]`，与内建 kit 同一条解析路径）。
//
// 这里只放**契约**：不引入 IO、时钟或随机源 —— mod 的确定性与内建 kit 一样由 battle.rng / battle.time 提供。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim.Mods
{
    /// <summary>原生 mod 入口（每个 DLL 可以有多个实现类，按类型名排序后依次 `Register`）。</summary>
    public interface ISimMod
    {
        void Register(SimModContext ctx);
    }

    /// <summary>
    /// 注册上下文：插件身份、权限、设置，以及 `sp.kits.register` 的对应物。
    /// 生命周期是「装配期」：`Register` 只登记 builder，不在里面跑战斗逻辑。
    /// </summary>
    public sealed class SimModContext
    {
        readonly List<KeyValuePair<string, Content.KitBuilder>> _kits =
            new List<KeyValuePair<string, Content.KitBuilder>>();
        readonly List<KeyValuePair<string, Func<Dictionary<string, object>, Dictionary<string, object>>>> _enemies =
            new List<KeyValuePair<string, Func<Dictionary<string, object>, Dictionary<string, object>>>>();
        readonly List<KeyValuePair<string, Action<Battle>>> _contents =
            new List<KeyValuePair<string, Action<Battle>>>();
        readonly List<KeyValuePair<string, object>> _metas =
            new List<KeyValuePair<string, object>>();

        public SimModContext(string pluginId, IReadOnlyList<string> permissions = null,
            IReadOnlyDictionary<string, object> settings = null, IReadOnlyList<string> overrides = null)
        {
            PluginId = pluginId ?? "";
            Permissions = permissions ?? Array.Empty<string>();
            Settings = settings ?? new Dictionary<string, object>(StringComparer.Ordinal);
            Overrides = overrides ?? Array.Empty<string>();
        }

        /// <summary>插件 id（插件目录名，等于 JS SDK 里的 `plugin.id`）。</summary>
        public string PluginId { get; }

        /// <summary>`plugin.json` 的 `permissions`（例：`sim.code`、`data.add`）。</summary>
        public IReadOnlyList<string> Permissions { get; }

        /// <summary>`plugin.json` 的 `settings` 归一化后的值（只读）。</summary>
        public IReadOnlyDictionary<string, object> Settings { get; }

        /// <summary>
        /// 原生包的 `overrides`（`mod.json` 的数组）：点名后才允许替换官方 kit。
        /// 与 JS 的 `plugin.overrides` 同一条闸门（`PLUGIN_SCRIPT_OVERRIDE`）。
        /// </summary>
        public IReadOnlyList<string> Overrides { get; }

        /// <summary>已经登记的 kit（id → builder），加载器会把它并进该内容集的注入表。</summary>
        public IReadOnlyList<KeyValuePair<string, Content.KitBuilder>> Kits => _kits;

        /// <summary>`sp.enemies.register` 的登记（敌人 def id → builder；builder 返回 `{ install }`）。</summary>
        public IReadOnlyList<KeyValuePair<string, Func<Dictionary<string, object>, Dictionary<string, object>>>> Enemies
            => _enemies;

        /// <summary>`sp.content.register` 的登记（模块 id → 战场安装器）。</summary>
        public IReadOnlyList<KeyValuePair<string, Action<Battle>>> Contents => _contents;

        /// <summary>`sp.meta.register` 的登记（`kind:id` → 处理器对象；函数登记已折成 `{ run }`）。</summary>
        public IReadOnlyList<KeyValuePair<string, object>> Metas => _metas;

        /// <summary>
        /// 对应 JS `sp.kits.register(id, fn)`：`builder(bb, chess, def)` 返回一份 kit 定义
        /// （`skills` / `skill` / `talents` / `install`，与内建 kit 同形）。
        /// 同一 id 重复注册会抛 <see cref="DslException"/>（与原版一样在装配期失败）。
        /// </summary>
        public void RegisterKit(string id, Content.KitBuilder builder)
        {
            Require("sim.code");
            if (string.IsNullOrEmpty(id) || id.Trim().Length == 0)
                throw new DslException("kit id must be a non-empty string", "PLUGIN_SCRIPT_CONFLICT");
            if (builder == null)
                throw new DslException("kit builder must be a function", "PLUGIN_SCRIPT_CONFLICT");
            // 官方 kit 只允许清单点名过 `overrides` 的包替换（原版 extensions.js 的同一条）。
            if (Extensions.IsOfficialKit(id) && !Extensions.OverridesDeclared(Overrides, id))
                throw new DslException(PluginId + " must declare overrides for official kit " + id,
                    "PLUGIN_SCRIPT_OVERRIDE");
            foreach (var kv in _kits)
                if (string.Equals(kv.Key, id, StringComparison.Ordinal))
                    throw new DslException(PluginId + " registers kit " + id + " twice", "PLUGIN_SCRIPT_CONFLICT");
            _kits.Add(new KeyValuePair<string, Content.KitBuilder>(id, builder));
        }

        /// <summary>
        /// 对应 JS `sp.enemies.register(id, def => ({ install(battle, enemy) }))`：在官方 `enemySpawn` 处理器之前安装
        /// （与 `extensions.js` 的优先级 1000 同一条）。
        /// </summary>
        public void RegisterEnemy(string id, Func<Dictionary<string, object>, Dictionary<string, object>> builder)
        {
            Require("sim.code");
            if (string.IsNullOrEmpty(id)) throw new DslException("enemy id must be a non-empty string", "PLUGIN_SCRIPT_CONFLICT");
            if (builder == null) throw new DslException("enemy builder must be a function", "PLUGIN_SCRIPT_CONFLICT");
            foreach (var kv in _enemies)
                if (string.Equals(kv.Key, id, StringComparison.Ordinal))
                    throw new DslException(PluginId + " registers enemy " + id + " twice", "PLUGIN_SCRIPT_CONFLICT");
            _enemies.Add(new KeyValuePair<string, Func<Dictionary<string, object>, Dictionary<string, object>>>(id, builder));
        }

        /// <summary>
        /// 对应 JS `sp.content.register({ id, install })`：每个战场构造时调用一次 `install(battle)`。
        /// </summary>
        public void RegisterContent(string id, Action<Battle> install)
            => RegisterContent(id, install, null);

        /// <summary>
        /// `sp.content.register({ id, install, registerMeta })`：`registerMeta` 在**装配期**用注册器解析
        /// （`register(key, handler)` → 与 `sp.meta.register` 同一条，含 `meta.code` 权限门）。
        /// </summary>
        public void RegisterContent(string id, Action<Battle> install,
            Action<Action<string, object>> registerMeta)
        {
            Require("sim.code");
            if (string.IsNullOrEmpty(id)) throw new DslException("content id must be a non-empty string", "PLUGIN_SCRIPT_CONFLICT");
            if (install == null) throw new DslException("content install must be a function", "PLUGIN_SCRIPT_CONFLICT");
            foreach (var kv in _contents)
                if (string.Equals(kv.Key, id, StringComparison.Ordinal))
                    throw new DslException(PluginId + " registers content " + id + " twice", "PLUGIN_SCRIPT_CONFLICT");
            _contents.Add(new KeyValuePair<string, Action<Battle>>(id, install));
            // 原版 `module.registerMeta?.({ register: (key, h) => registerMeta(plugin, key, h) })`：现在就解析。
            registerMeta?.Invoke((key, handler) => RegisterMeta(key, handler));
        }

        /// <summary>
        /// 对应 JS `sp.meta.register(id, handler)`（需要 `meta.code`）：把一条备战期元处理器登记进该内容集的注册表。
        /// `id` 是带前缀的键（`global:` / `item:` / `garrison:` / `bond:` / `band:` / `choice:` / `effect:`）；
        /// `handler` 可以是钩子委托表（钩子名 → 委托，形状与内建处理器相同；`IBuiltinMetaCtx` 是能力最全的一种），
        /// 也可以是单个委托（按原版折成 `{ run }`）。
        /// </summary>
        public void RegisterMeta(string key, object handler)
        {
            Require("meta.code");
            if (string.IsNullOrEmpty(key) || key.Trim().Length == 0)
                throw new DslException("meta key must be a non-empty string", "PLUGIN_SCRIPT_CONFLICT");
            if (!MatchMetaRegistry.ValidKey(key))
                throw new DslException("MetaRegistry.register: bad key " + key, "PLUGIN_SCRIPT_CONFLICT");
            Dictionary<string, object> h;
            if (handler is Delegate d) h = new Dictionary<string, object>(StringComparer.Ordinal) { ["run"] = d };
            else h = handler as Dictionary<string, object>;
            if (h == null)
                throw new DslException("meta handler must be an object or function", "PLUGIN_SCRIPT_CONFLICT");
            foreach (var kv in _metas)
                if (string.Equals(kv.Key, key, StringComparison.Ordinal))
                    throw new DslException(PluginId + " registers meta " + key + " twice", "PLUGIN_SCRIPT_CONFLICT");
            // 原版浅拷贝一份再存（注册表拿到的是副本）；登记表里的对象即注册表里的对象（归还属主用）。
            _metas.Add(new KeyValuePair<string, object>(key, new Dictionary<string, object>(h, StringComparer.Ordinal)));
        }

        int _logLines;

        /// <summary>
        /// `sp.log(...args)`：每次装配最多 20 行，每个参数按 JS `String(x)` 截到 500 字符（原版 SDK 的同一口径）。
        /// </summary>
        public void Log(params object[] args)
        {
            if (_logLines >= 20) return;
            _logLines++;
            var parts = new List<string> { "[plugin:" + PluginId + "]" };
            foreach (var a in args ?? Array.Empty<object>()) parts.Add(LogText(a));
            Console.WriteLine(string.Join(" ", parts));
        }

        static string LogText(object v)
        {
            string s;
            switch (v)
            {
                case null: s = "null"; break;
                case string str: s = str; break;
                case bool b: s = b ? "true" : "false"; break;
                case double d: s = GameLogicShared.JsNum(d); break;
                default: s = v.ToString(); break;
            }
            return s.Length > 500 ? s.Substring(0, 500) : s;
        }

        /// <summary>`sp.kits.register` 的权限门（原版 `need('sim.code')`）。</summary>
        void Require(string permission)
        {
            if (Permissions.Count == 0) return; // 未声明权限表 = 不设门（原生 mod 由服务端信任闸门把关）
            foreach (var p in Permissions)
                if (string.Equals(p, permission, StringComparison.Ordinal)) return;
            throw new DslException(PluginId + ": " + permission + " required", "PLUGIN_PERMISSION_MISSING");
        }
    }

    /// <summary>
    /// `sp.kit` 的同名 façade：只转发到已移植的 helper，签名与 `shared/plugins/sdk.js` 一致。
    /// mod 也可以直接用 <see cref="KitShared"/> 等公共类，这一层只是给作者一个稳定的、与 JS 同名的入口。
    /// </summary>
    public static class SimModKit
    {
        public static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);
        public static List<object> L(params object[] items) => KitShared.L(items);

        public static double Num(object v, double fallback = 0) => KitShared.Num(v, fallback);
        public static Dictionary<string, object> TalentBb(Dictionary<string, object> chess, int i = 0)
            => KitShared.TalentBb(chess, i);
        public static object TalentGrid(Dictionary<string, object> chess, int i = 0) => KitShared.TalentGrid(chess, i);
        public static Dictionary<string, object> ModuleBb(Dictionary<string, object> chess) => KitShared.ModuleBb(chess);
        public static Dictionary<string, object> TraitBb(Dictionary<string, object> chess) => KitShared.TraitBb(chess);
        public static bool ModuleOn(Dictionary<string, object> chess) => KitShared.ModuleOn(chess);
        public static bool Up(Unit u) => KitShared.Up(u);
        public static double Cheb(Unit a, Unit b) => KitShared.Cheb(a, b);
        public static bool IsMainHit(DamageInfo dmg) => KitShared.IsMainHit(dmg);
        public static bool ByEnemyAttack(DamagedCtx ctx) => KitShared.ByEnemyAttack(ctx);
        public static bool SkillBusy(Unit u) => KitShared.SkillBusy(u);
        public static double GiveSp(Unit u, double n, string reason = "talent") => KitShared.GiveSp(u, n, reason);
        public static Hook OnHitBy(Battle battle, Unit unit, Action<HitCtx> fn, double priority = 0)
            => KitShared.OnHitBy(battle, unit, fn, priority);
        public static Hook OnHitOn(Battle battle, Unit unit, Action<HitCtx> fn, double priority = 0)
            => KitShared.OnHitOn(battle, unit, fn, priority);
        public static Hook OnDamagedOn(Battle battle, Unit unit, Action<DamagedCtx> fn, double priority = 0)
            => KitShared.OnDamagedOn(battle, unit, fn, priority);
        public static List<Unit> EnemiesInGrid(Battle battle, Unit unit, object grid,
            int n = 0, string priority = null, bool canHitFly = true, bool groundOnly = false)
            => KitShared.EnemiesInGrid(battle, unit, grid, n, priority, canHitFly, groundOnly);
        public static List<Unit> AlliesInGridOf(Battle battle, Unit unit, object grid = null)
            => KitShared.AlliesInGridOf(battle, unit, grid);
        public static bool EnemyInRange(Battle battle, Unit unit) => KitShared.EnemyInRange(battle, unit);
        public static void StatBuff(Battle battle, Unit unit, string key, params (string key, double v)[] mods)
            => KitShared.StatBuff(battle, unit, key, mods);
        public static void ToggleBuff(Battle battle, Unit unit, string key, Func<bool> cond,
            Dictionary<string, object> mods, Dictionary<string, object> extra = null)
            => KitShared.ToggleBuff(battle, unit, key, cond, mods, extra);
    }
}
