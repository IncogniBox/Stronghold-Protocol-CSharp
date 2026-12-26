// Stronghold.Sim / Match/MatchOperatorTraitsDispatch.cs
//
// 逐行移植自原工程 server/match/operatorTraits.js 的 `dispatchOperatorTraits`（第 630 批）：
// 干员自带的 operatorTrait 在八个备战钩子上派发——同一名干员只跑持有者那一份（精锐优先；出售时用被卖掉的那份）；
// onTraitGain / onTraitDeploy 只看事件里的那枚棋子；每份特质经 `OperatorTraits.OperatorTraitHandler` 编译成
// 该钩子的处理器，注册键 `trait:<garrisonId>`，source 是 garrison 形态（带 piece / garrison）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class MatchOperatorTraitsDispatch
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;
        static Dictionary<string, object> Obj(object o, string k) => Get(o, k) as Dictionary<string, object>;
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>调度员：售出时类特质按盟约层数重复触发 2 / 3 次。</summary>
        public static void Dispatch(MatchEffectDispatcher d, MatchPlayerState ps, string hook,
            Dictionary<string, object> ev)
        {
            var gd0 = ps?.gd ?? d.Host.Gd;
            int repeat = hook == "onSold" ? (int)Math.Max(1, MatchEffectsMeta.TraderRepeat(gd0, ps)) : 1;
            for (int i = 0; i < repeat; i++) DispatchOnce(d, ps, hook, ev);
        }

        static void DispatchOnce(MatchEffectDispatcher d, MatchPlayerState ps, string hook,
            Dictionary<string, object> ev)
        {
            if (hook == null || !OperatorTraits.TRAIT_EVENTS.ContainsKey(hook) || ps == null || !ps.alive) return;
            var gd = ps.gd ?? d.Host.Gd;
            var table = OperatorTraits.TraitTable(gd?.Raw as Dictionary<string, object>);
            if (table.Count == 0) return;

            // 获得 / 部署只看事件里的那一枚；其余钩子跑持有的每名干员
            List<Dictionary<string, object>> pieces;
            if (hook == "onTraitGain" || hook == "onTraitDeploy")
                pieces = new List<Dictionary<string, object>> { Obj(ev, "piece") };
            else pieces = ps.AllChess();

            var holders = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            var holderRecs = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var piece in pieces)
            {
                if (piece == null || !Equals(Get(piece, "kind"), "chess")) continue;
                var rec = gd.Chess(Get(piece, "id") as string);
                if (rec == null) continue;
                var charId = Get(rec, "charId") as string;
                if (charId == null) continue;
                if (!holders.ContainsKey(charId) || Truthy(Get(rec, "isGolden")))
                {
                    holders[charId] = piece;
                    holderRecs[charId] = rec;
                }
            }
            // 自售：用被卖掉的那份形态跑一次
            if (hook == "onSold" && Obj(ev, "piece") is Dictionary<string, object> sold
                && Equals(Get(sold, "kind"), "chess"))
            {
                var rec = gd.Chess(Get(sold, "id") as string);
                if (rec != null && Get(rec, "charId") is string cid)
                {
                    holders[cid] = sold;
                    holderRecs[cid] = rec;
                }
            }

            foreach (var g in table.OfType<Dictionary<string, object>>())
            {
                var tr = Obj(g, "operatorTrait");
                if (tr == null) continue;
                var charId = Get(tr, "charId") as string;
                if (charId == null || !holders.TryGetValue(charId, out var piece)) continue;
                var holderRec = holderRecs[charId];
                // `tr.elite !== !!holder.rec.isGolden`：没声明 elite 的特质两条都不跑（JS 的 undefined 比较）
                object elite = Get(tr, "elite");
                bool traitElite = elite is bool b && b;
                if (elite == null || traitElite != Truthy(Get(holderRec, "isGolden"))) continue;
                var key = "trait:" + (Get(g, "garrisonId") as string ?? "");
                var compiled = OperatorTraits.OperatorTraitHandler(tr, hook);
                var handler = compiled.ToDictionary(kv => kv.Key, kv => (object)kv.Value);
                d.Call(ps, key, handler, hook, KitShared.M("kind", "garrison", "key", key,
                    "piece", piece, "garrison", g), ev);
            }
        }
    }
}
