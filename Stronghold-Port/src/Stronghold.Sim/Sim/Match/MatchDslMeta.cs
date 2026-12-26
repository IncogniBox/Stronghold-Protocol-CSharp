// Stronghold.Sim / Match/MatchDslMeta.cs
//
// 逐行移植自原工程 server/match/dslMeta.js —— P2 DSL 规格的**备战期最小面**（DESIGN §34.7）：
// roundStart / income / buy / sell / refresh / merge / levelUp / battleResult 映射到对局元钩子；
// 动作只有 funds / layers / gainItem，经 ctx 的 addFunds / addLayers / grantItem 落地。
//
// 本模块不注册到任何进程级注册表：`CompileDslMeta` 只编译，`RegisterDslMeta` 由调用方给它自己的注册表。
// 备战期的动作预算不适用（每次钩子一次派发，已由 EffectDispatcher 封顶）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>备战期处理器拿到的上下文（JS 的 `ctx`；每个能力都是可缺省的，缺席时那一步静默跳过）。</summary>
    public sealed class DslMetaCtx
    {
        public double round;
        public Rng rng;
        public Func<string, Dictionary<string, object>> bond;
        public Dictionary<string, object> bonds;
        public Func<string, bool> bondActive;
        public Action<double> addFunds;
        public Action<string, double, Dictionary<string, object>> addLayers;
        public Action<string, Dictionary<string, object>> grantItem;
    }

    /// <summary>注册表写面（`MetaRegistry.register(key, handler)` 的最小形状）。</summary>
    public interface IMetaRegistrySink
    {
        void Register(string key, object handler);
    }

    public static class MatchDslMeta
    {
        public static readonly Dictionary<string, string> HOOK = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["roundStart"] = "onRoundStart", ["income"] = "onIncome", ["buy"] = "onBuy", ["sell"] = "onSold",
            ["refresh"] = "onRefresh", ["merge"] = "onMerge", ["levelUp"] = "onLevelUp", ["battleResult"] = "onBattleResult",
        };

        static readonly Regex EFFECT_KEY_RE = new Regex("^effect:[A-Za-z0-9_-]{1,64}:[A-Za-z0-9_\\-.:#]+$",
            RegexOptions.CultureInvariant);

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static List<object> Arr(object o, string k) => Get(o, k) as List<object>;
        static bool Truthy(object v) => Json.Truthy(v);

        static DslException Fail(string code, string path, string zh)
            => new DslException(code + " " + path + ": " + zh, code);

        static double AsNum(object v, double dflt = 0)
        {
            double n = Json.Num(v, double.NaN);
            return double.IsNaN(n) || double.IsInfinity(n) ? dflt : n;
        }

        /// <summary>[ASSUMED] 备战的 `bondActive` 读备战 ctx（这里没有单位）。</summary>
        static bool PrepBondActive(object value, DslMetaCtx ctx, DslEnv env)
        {
            string id = value as string ?? Get(value as Dictionary<string, object>, "id") as string;
            if (string.IsNullOrEmpty(id) || ctx == null) return false;
            double? tier = value is Dictionary<string, object> vd && vd.ContainsKey("tier") && vd["tier"] != null
                ? DslVocab.ResolveValue(vd["tier"], env, null) : (double?)null;
            Dictionary<string, object> rec = null;
            if (ctx.bond != null) rec = ctx.bond(id);
            if (rec == null && ctx.bonds != null && ctx.bonds.TryGetValue(id, out var br)) rec = br as Dictionary<string, object>;
            bool active;
            if (rec != null && rec.ContainsKey("active")) active = Truthy(rec["active"]);
            else active = ctx.bondActive != null && ctx.bondActive(id);
            if (!active) return false;
            if (tier == null) return true;
            return AsNum(Get(rec, "tier")) >= tier.Value;
        }

        static bool PrepCond(Dictionary<string, object> cond, DslMetaCtx ctx, DslEnv env)
        {
            if (cond == null) return true;
            var rest = new Dictionary<string, object>(cond, StringComparer.Ordinal);
            if (rest.TryGetValue("round", out var roundV))
            {
                if (!Equals(roundV, ctx.round)) return false;
                rest.Remove("round");
            }
            if (rest.ContainsKey("bondActive"))
            {
                if (!PrepBondActive(rest["bondActive"], ctx, env)) return false;
                rest.Remove("bondActive");
            }
            if (rest.Count == 0) return true;
            // `chance` 在 evalCond 里最后判定；漏过校验的单位条件为 false 且不消耗 rng。
            foreach (var k in rest.Keys)
                if (k != "chance") return false;
            if (rest.TryGetValue("chance", out var ch))
            {
                double p = DslVocab.ResolveValue(ch, env, null);
                return ctx.rng != null && ctx.rng.Chance(p);
            }
            return true;
        }

        static void RunPrep(object nodeRaw, DslMetaCtx ctx, Dictionary<string, object> ev, DslEnv env)
        {
            var node = nodeRaw as Dictionary<string, object>;
            if (node == null) return;
            if (Get(node, "funds") is Dictionary<string, object> funds)
            {
                double n = Math.Truncate(DslVocab.ResolveValue(Get(funds, "amount"), env, null));
                if (Truthy(Get(funds, "setIncome")))
                {
                    if (ev != null) ev["income"] = Math.Max(0, n);
                    return;
                }
                ctx.addFunds?.Invoke(n);
                return;
            }
            if (Get(node, "layers") is Dictionary<string, object> layers)
            {
                double n = Math.Truncate(DslVocab.ResolveValue(Get(layers, "amount"), env, null));
                if (n != 0 && Get(layers, "bond") is string bond && ctx.addLayers != null)
                    ctx.addLayers(bond, n, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["reason"] = "plugin:" + env.pluginId,
                    });
                return;
            }
            if (Get(node, "gainItem") is Dictionary<string, object> gain)
            {
                var id = Get(gain, "item") as string;
                if (!string.IsNullOrEmpty(id) && ctx.grantItem != null)
                    ctx.grantItem(id, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["source"] = "plugin:" + env.pluginId,
                    });
            }
        }

        /// <summary>把 `spec.meta` 编译成钩子表（不注册任何东西；规格不合法时抛带 `PLUGIN_DSL_*` 码的异常）。</summary>
        public static Dictionary<string, Action<DslMetaCtx, Dictionary<string, object>>> CompileDslMeta(
            Dictionary<string, object> spec, DslOpts opts = null)
        {
            var (ok, problems) = DslValidate.Validate(spec);
            if (!ok) throw Fail(problems[0].code, problems[0].path, DslValidate.FormatProblems(problems));
            var host = DslCompile.HostPluginId(spec, opts);
            if (!host.ok) throw Fail("PLUGIN_DSL_PLUGIN_ID", "pluginId", host.zh);
            var meta = Obj(spec, "meta");
            if (meta == null || !(Get(meta, "on") is List<object>)) throw Fail("PLUGIN_DSL_META", "meta", "备战规格需要 meta.on");
            var env = new DslEnv
            {
                bb = new Dictionary<string, object>(StringComparer.Ordinal),
                chess = null,
                def = null,
                pluginId = host.pluginId,
                budget = spec.ContainsKey("budget") && spec["budget"] != null ? Json.Num(spec["budget"]) : 0,
                spec = spec,
            };
            var lists = new Dictionary<string, List<Dictionary<string, object>>>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var e in (List<object>)Get(meta, "on"))
            {
                if (!(e is Dictionary<string, object> entry)) continue;
                var when = Get(entry, "when") as string;
                if (when == null || !HOOK.TryGetValue(when, out var name)) continue;
                if (!lists.TryGetValue(name, out var list))
                {
                    lists[name] = list = new List<Dictionary<string, object>>();
                    order.Add(name);
                }
                list.Add(entry);
            }
            var handler = new Dictionary<string, Action<DslMetaCtx, Dictionary<string, object>>>(StringComparer.Ordinal);
            foreach (var name in order)
            {
                var entries = lists[name];
                handler[name] = (ctx, ev) =>
                {
                    foreach (var entry in entries)
                    {
                        if (!PrepCond(Obj(entry, "if"), ctx, env)) continue;
                        foreach (var action in Arr(entry, "do") ?? new List<object>())
                            RunPrep(action, ctx, ev, env);
                    }
                };
            }
            return handler;
        }

        /// <summary>校验、编译并注册；插件键只接受 `effect:&lt;本插件 id&gt;:`。</summary>
        public static Dictionary<string, Action<DslMetaCtx, Dictionary<string, object>>> RegisterDslMeta(
            IMetaRegistrySink registry, Dictionary<string, object> spec, DslOpts opts = null)
        {
            var (ok, problems) = DslValidate.Validate(spec);
            if (!ok) throw Fail(problems[0].code, problems[0].path, DslValidate.FormatProblems(problems));
            var host = DslCompile.HostPluginId(spec, opts);
            if (!host.ok) throw Fail("PLUGIN_DSL_PLUGIN_ID", "pluginId", host.zh);
            var key = Get(Obj(spec, "meta"), "key") as string;
            var prefix = "effect:" + host.pluginId + ":";
            if (key == null || !key.StartsWith(prefix, StringComparison.Ordinal) || !EFFECT_KEY_RE.IsMatch(key))
                throw Fail("PLUGIN_DSL_META", "meta.key", "插件键只接受 effect:<本插件 id>:");
            var handler = CompileDslMeta(spec, new DslOpts
            {
                bb = opts?.bb, chess = opts?.chess, def = opts?.def, pluginId = host.pluginId,
            });
            registry.Register(key, handler);
            return handler;
        }
    }
}
