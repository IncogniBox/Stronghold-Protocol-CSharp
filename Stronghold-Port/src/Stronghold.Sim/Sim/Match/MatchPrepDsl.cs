// Stronghold.Sim / Match/MatchPrepDsl.cs
//
// 逐行移植自原工程 server/match/host/entry.js 的 `installPrepDsl` / `grantPrepDsl`：
//   * 内容集的 `data.dsl`（`{ [插件 id]: [规格, …] }`）在开战前逐条注册到这一局的注册表上
//     （`registerDslMeta`：校验、编译、只接受 `effect:<本插件 id>:` 键；注册失败就整局起不来）；
//   * 注册出来的键去重后，给每位玩家的 `effects` 补一条 prep-only 的引用
//     `{ id: 'dsl:<key>', key, battle: false, hidden: true }` —— 已有同 key 的不重复加。
// 原版把注册表放在进程级单例上（宿主进程只服务一份内容集）；端口里对局是进程内跑的，所以注册表跟着这一局走。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class MatchPrepDsl
    {
        /// <summary>`MetaRegistry.register` 的最小写面：把强类型钩子表转成注册表认的 Delegate 字典。</summary>
        sealed class Sink : IMetaRegistrySink
        {
            readonly MatchMetaRegistry _registry;
            public Sink(MatchMetaRegistry registry) { _registry = registry; }
            public void Register(string key, object handler)
            {
                if (handler is Dictionary<string, Action<DslMetaCtx, Dictionary<string, object>>> typed)
                    _registry.Register(key, typed.ToDictionary(kv => kv.Key, kv => (object)kv.Value));
                else _registry.Register(key, handler);
            }
        }

        /// <summary>
        /// `installPrepDsl(data)`：注册每条备战规格，返回去重后的键（顺序即首次出现顺序）。
        /// 没有 `data.dsl` → 空表；条目不是数组 / 规格不是对象时抛（原版同样让宿主起动失败）。
        /// </summary>
        public static List<string> Install(MatchMetaRegistry registry, Dictionary<string, object> data)
        {
            var grants = new List<string>();
            if (!(KitShared.Get(data, "dsl") is Dictionary<string, object> table) || table.Count == 0) return grants;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in table)
            {
                if (!(kv.Value is List<object> specs))
                    throw new DslException("PLUGIN_DSL_SHAPE data.dsl: entries must be arrays", "PLUGIN_DSL_SHAPE");
                foreach (var specRaw in specs)
                {
                    if (!(specRaw is Dictionary<string, object> spec))
                        throw new DslException("PLUGIN_DSL_SHAPE data.dsl: entries must be objects", "PLUGIN_DSL_SHAPE");
                    MatchDslMeta.RegisterDslMeta(new Sink(registry), spec, new DslOpts { pluginId = kv.Key });
                    var key = KitShared.Get(KitShared.Obj(spec, "meta"), "key") as string;
                    if (key != null && seen.Add(key)) grants.Add(key);
                }
            }
            return grants;
        }

        /// <summary>`grantPrepDsl(match, grants)`：给每位玩家补一条 prep-only 引用（已有同 key 的不加）。</summary>
        public static void Grant(MatchSession m, List<string> keys)
        {
            if (m == null || keys == null || keys.Count == 0) return;
            foreach (var ps in m.players.Values)
            {
                if (ps?.effects == null) continue;
                foreach (var key in keys)
                {
                    if (ps.effects.Exists(e => Equals(KitShared.Get(e, "key"), key))) continue;
                    // battle: false 让这条引用不进战斗的 playerEffects（player/round.js）。
                    ps.effects.Add(KitShared.M("id", "dsl:" + key, "key", key, "battle", false, "hidden", true));
                }
            }
        }
    }
}
