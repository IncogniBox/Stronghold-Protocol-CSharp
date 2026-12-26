// Stronghold.Sim / Match/MatchBattleOpts.cs
//
// 逐行移植自原工程 server/match/match/battleOpts.js —— Match 交给 Battle 的唯一一份选项装配
// （真跑 combat.js 与复算 clientCombat.js 两条路共用）。
// KEY DISCIPLINE：每个可选键只在 Match 真的有它时才写，显式传入的 opts 优先。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class MatchBattleOpts
    {
        /// <summary>基础选项：Match 自己的数据源 / 内容模式 / logger，调用方的 opts 覆盖在上面。</summary>
        public static Dictionary<string, object> BaseBattleOpts(Dictionary<string, object> owner, Dictionary<string, object> opts = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["data"] = Get(owner, "ds"),
                ["content"] = Get(owner, "battleContent"),
                ["logger"] = Get(owner, "log"),
            };
            if (opts != null) foreach (var kv in opts) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>Match 自己那一份附加项（工坊 kits / tokenKits / owners / budgets / 安装器 / 限伤 / morphPairing）。</summary>
        public static Dictionary<string, object> BattleOptsFromMatch(Dictionary<string, object> owner, Dictionary<string, object> opts = null)
        {
            var full = BaseBattleOpts(owner, opts);
            // owner 上的键名与 battle opts 上的键名不同（workshopKits → kits 等）
            void Copy(string from, string to)
            {
                var v = Get(owner, from);
                if (!Truthy(v)) return;
                if (full.TryGetValue(to, out var cur) && Truthy(cur)) return;
                full[to] = v;
            }
            Copy("workshopKits", "kits");
            Copy("workshopTokenKits", "tokenKits");
            Copy("workshopKitOwners", "kitOwners");
            Copy("workshopTokenKitOwners", "tokenKitOwners");
            Copy("workshopKitBudgets", "kitBudgets");
            var installers = Get(owner, "battleInstallers") as List<object>;
            if (installers != null && installers.Count > 0
                && !(full.TryGetValue("battleInstallers", out var bi) && Truthy(bi)))
                full["battleInstallers"] = installers;
            return full;
        }

        /// <summary>
        /// `createBattleFromSpec` 的选项（复算路径）：同一份 match 附加项 + `recordEvents: false`。
        /// </summary>
        public static Dictionary<string, object> SpecBattleOpts(Dictionary<string, object> owner, object sharedBoss = null)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["BattleClass"] = Get(owner, "BattleClass"),
                ["sharedBoss"] = sharedBoss,
                ["logger"] = Get(owner, "log"),
                ["recordEvents"] = false,
            };
            foreach (var kv in BattleOptsFromMatch(owner)) outp[kv.Key] = kv.Value;
            return outp;
        }

        static object Get(Dictionary<string, object> o, string k)
            => o != null && o.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return !double.IsNaN(d) && d != 0;
            if (v is int i) return i != 0;
            if (v is string s) return s.Length > 0;
            if (v is List<object> l) return l.Count > 0;
            return true;
        }
    }
}
