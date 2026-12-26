// Stronghold.Sim / Content/ContentBondsCoreMeta.cs
//
// 逐行移植自原工程 server/sim/content/bonds/core.js 的准备侧：维多利亚的“维式重锤”里程碑。
//   payHammers：每 layer 层付 count 件 pool 里的装备（只在盟约激活时；counter 记已付里程碑）。
//   重构模拟的 rewardPerRound：每回合最多付这么多次（写在同一 buff 的 bb.rewardPerRound）。
//   registerMeta：保留既有 handler，在 9 个补账钩子上接上 payHammers（onLayers 只看维多利亚自己的层数事件）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>bonds/core.js registerMeta 的 ctx（比赛层提供）。</summary>
    public interface IVictoriaMetaCtx
    {
        Dictionary<string, object> data { get; }
        double round { get; }
        bool BondActive(string bondId);
        double Layers(string bondId);
        double Counter(string key);
        void SetCounter(string key, double value);
        Dictionary<string, object> BondRecord(string bondId);
        string RollItem(string pool);
        /// <summary>授予一件装备；失败返回 null。</summary>
        object GrantItem(string id, string source);
        void Toast(object message, string kind = "info");
    }

    public static class ContentBondsCoreMeta
    {
        const string VICTORIA_REWARD_KEY = "bond_layer_added_reward_equip";
        const string VICTORIA_COUNTER = "bond:victoria:hammers";
        const string KJERAG_ICE_COUNTER = "bond:kjerag:ice";

        static readonly string[] HAMMER_HOOKS =
        {
            "onLayers", "onActiveBonds", "onRoundStart", "onPrepStart", "onPrepEnd", "onBuy", "onGain", "onSold", "onMerge",
        };

        static object G(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;
        static double Num(object v, double d = 0) => ContentGarrisonsMeta.Num(v, d);

        /// <summary>维多利亚的锤子里程碑：每 layer 层付 count 件 pool 装备（激活时）。返回本次授予数。</summary>
        public static double PayHammers(IVictoriaMetaCtx ctx)
        {
            if (!ctx.BondActive("victoriaShip")) return 0;
            var rec = G(ctx.data, "bonds") is Dictionary<string, object> bonds && bonds.TryGetValue("victoriaShip", out var br)
                ? br as Dictionary<string, object> : ctx.BondRecord("victoriaShip");
            var p = ContentSupport.BuffParams(rec, VICTORIA_REWARD_KEY);
            double step = Math.Floor(Num(G(p, "layer"), 0));
            if (p == null || !(step > 0)) return 0;
            double due = Math.Floor(ctx.Layers("victoriaShip") / step);
            // [ASSUMED] DESIGN §34.5：每个里程碑最多付官方 count 上限（官方 count = 1）。
            double count = Math.Min(Limits.BbCap("count"), Math.Max(0, Math.Floor(Num(G(p, "count"), 1))));
            double granted = 0;
            // 每个里程碑都重读计数器：grantItem 会派发 onGain 重入本函数（嵌套付款不能被外层重复付）
            for (int guard = 0; guard < 100; guard++)
            {
                double paid = ctx.Counter(VICTORIA_COUNTER);
                if (paid >= due) break;
                ctx.SetCounter(VICTORIA_COUNTER, paid + 1);
                for (int i = 0; i < count; i++)
                {
                    string id = ctx.RollItem(G(p, "pool") as string);
                    // onPrepEnd：grantItem 会先收起来、下次准备开始时才合并
                    if (id != null && ctx.GrantItem(id, "bond:victoriaShip") != null) granted++;
                }
            }
            if (granted > 0)
                ctx.Toast(I18n.Msg("【维多利亚】获得{n}件维式重锤", KitShared.M("n", granted)));
            return granted;
        }

        /// <summary>谢拉格不融冰：每 layer 层付 count 件 pool 装备（只在盟约激活且记录带奖励键时）。</summary>
        public static double PayKjeragIce(IVictoriaMetaCtx ctx)
        {
            if (!ctx.BondActive("kjeragShip")) return 0;
            var rec = G(ctx.data, "bonds") is Dictionary<string, object> bonds && bonds.TryGetValue("kjeragShip", out var br)
                ? br as Dictionary<string, object> : ctx.BondRecord("kjeragShip");
            string effectId = G(rec, "effectId") as string;
            var p = ContentSupport.BuffParams(rec, VICTORIA_REWARD_KEY);
            if (p == null && effectId != null && G(ctx.data, "effects") is Dictionary<string, object> effects
                && effects.TryGetValue(effectId, out var er))
                p = ContentSupport.BuffParams(er as Dictionary<string, object>, VICTORIA_REWARD_KEY);
            double step = Math.Floor(Num(G(p, "layer"), 0));
            if (p == null || !(step > 0)) return 0;
            double due = Math.Floor(ctx.Layers("kjeragShip") / step);
            double count = Math.Min(Limits.BbCap("count"), Math.Max(0, Math.Floor(Num(G(p, "count"), 1))));
            double granted = 0;
            for (int guard = 0; guard < 100; guard++)
            {
                double paid = ctx.Counter(KJERAG_ICE_COUNTER);
                if (paid >= due) break;
                ctx.SetCounter(KJERAG_ICE_COUNTER, paid + 1);
                for (int i = 0; i < count; i++)
                {
                    string id = ctx.RollItem(G(p, "pool") as string);
                    if (id != null && ctx.GrantItem(id, "bond:kjeragShip") != null) granted++;
                }
            }
            if (granted > 0)
                ctx.Toast(I18n.Msg("【谢拉格】获得{n}件谢拉格不融冰", KitShared.M("n", granted)));
            return granted;
        }

        public static void RegisterMeta(MetaRegistry registry)
        {
            var prev = registry.Get("bond:victoriaShip") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var handler = new Dictionary<string, object>(prev, StringComparer.Ordinal);
            foreach (var hook in HAMMER_HOOKS)
            {
                var before = prev.TryGetValue(hook, out var bv) && bv is Delegate ? bv : null;
                var beforeAction = before as Action<IVictoriaMetaCtx, Dictionary<string, object>>;
                handler[hook] = (Action<IVictoriaMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    beforeAction?.Invoke(ctx, ev);
                    if (hook == "onLayers" && !(ev != null && G(ev, "bondId") as string == "victoriaShip")) return;
                    PayHammers(ctx);
                });
            }
            registry.Bond("victoriaShip", handler);

            // 谢拉格不融冰：同样的 9 个补账钩子；`payKjeragIce` 在没有奖励键时自动跳过。
            var prevIce = registry.Get("bond:kjeragShip") ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var ice = new Dictionary<string, object>(prevIce, StringComparer.Ordinal);
            foreach (var hook in HAMMER_HOOKS)
            {
                var before = prevIce.TryGetValue(hook, out var bv) && bv is Delegate ? bv : null;
                var beforeAction = before as Action<IVictoriaMetaCtx, Dictionary<string, object>>;
                ice[hook] = (Action<IVictoriaMetaCtx, Dictionary<string, object>>)((ctx, ev) =>
                {
                    beforeAction?.Invoke(ctx, ev);
                    if (hook == "onLayers" && !(ev != null && G(ev, "bondId") as string == "kjeragShip")) return;
                    PayKjeragIce(ctx);
                });
            }
            registry.Bond("kjeragShip", ice);
        }
    }
}
