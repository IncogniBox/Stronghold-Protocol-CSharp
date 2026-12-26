// Stronghold.Sim / BattleSimLoad.cs
//
// 逐行移植自 public/js/battle/ 的三块装载判据：
//   simLoader.js — 模拟数据文件清单、缺文件判定、干员特性运行时的哈希钉（不一致就拒绝）；
//   simHost.js   — 两种模拟宿主的超时；
//   rehearsal.js — 彩排 Worker 的常量与「这份 spec 是不是官方数据」。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class BattleSimLoad
    {
        /// <summary>浏览器要加载的模拟数据文件（顺序即清单）。</summary>
        public static readonly List<object> SIM_DATA_FILES = new List<object>
        {
            "chess", "enemies", "tokens", "stages", "waves", "bonds", "items", "garrisons", "bands", "effects", "backups",
        };

        /// <summary>[ASSUMED] 每次 RPC 2 秒（含构造与 forceEnd）。</summary>
        public const double WORKER_TIMEOUT_MS = 2000;
        /// <summary>[ASSUMED] Worker 冷加载的上限。</summary>
        public const double WORKER_LOAD_TIMEOUT_MS = 15000;

        /// <summary>彩排 Worker 的模块（public/ 挂在根上）。</summary>
        public const string WORKER_URL = "/js/battle/rehearsalWorker.js";
        /// <summary>单个 Worker 忙时最多积压的任务数；再多一条总能跑。</summary>
        public const double MAX_PENDING_TASKS = 3;

        static readonly Regex HASH64 = new Regex("^[a-f0-9]{64}$", RegexOptions.CultureInvariant);

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>缺了哪些模拟数据文件（不完整的模拟会算出看起来合理的结果，所以一律不跑）。</summary>
        public static List<object> MissingDataIds(Dictionary<string, object> files)
        {
            var outp = new List<object>();
            foreach (var name in SIM_DATA_FILES)
            {
                object v = files != null && files.TryGetValue((string)name, out var got) ? got : null;
                if (!(v is Dictionary<string, object> || v is List<object>)) outp.Add(name);
            }
            return outp;
        }

        /// <summary>
        /// 干员特性运行时的哈希钉：garrisons 里带 `operatorTrait` 的那些记录的 `runtime` 必须全都相同且是 64 位小写 hex；
        /// 否则抛错（两端必须跑同一段代码）。没有任何钉 → null。
        /// </summary>
        public static string TraitRuntimeHash(Dictionary<string, object> raw)
        {
            var hashes = new List<object>();
            if (Get(raw, "garrisons") is Dictionary<string, object> garrisons)
                foreach (var kv in garrisons)
                {
                    if (!(kv.Value is Dictionary<string, object> g) || !Json.Truthy(Get(g, "operatorTrait"))) continue;
                    hashes.Add(Get(Get(g, "operatorTrait") as Dictionary<string, object>, "runtime"));
                }
            if (hashes.Count == 0) return null;
            string first = hashes[0] as string;
            foreach (var h in hashes)
                if (!(h is string s) || !HASH64.IsMatch(s) || !string.Equals(s, first, StringComparison.Ordinal))
                    throw new InvalidOperationException("operator trait runtime pins differ");
            return first;
        }

        /// <summary>带内容集的 spec 不是这个 Worker 的活（它只有页面的官方 `/data/`）。</summary>
        public static bool RehearsalSpecsAreOfficial(object specs)
        {
            if (!(specs is List<object> list)) return true;
            foreach (var s in list)
                if (s is Dictionary<string, object> d && Get(d, "cs") is string cs && cs.Length > 0) return false;
            return true;
        }

        /// <summary>`run` 包一层：把抛错变成 `THROW`，便于上层比较；没有钉仍是 null。</summary>
        public static string TraitRuntimeHashOrThrow(Dictionary<string, object> raw)
        {
            try { return TraitRuntimeHash(raw); }
            catch (InvalidOperationException) { return "THROW"; }
        }
    }
}
