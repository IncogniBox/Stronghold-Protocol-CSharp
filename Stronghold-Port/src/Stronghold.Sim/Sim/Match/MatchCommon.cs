// Stronghold.Sim / Match/MatchCommon.cs
//
// 逐行移植自原工程 server/match/match/common.js —— Match 各方法模块共用的小常量与 helper。
// （类名用 MatchCommon：`MatchFlow` 已被别的移植模块占用。）
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class MatchCommon
    {
        /// <summary>重制版对局流程提示的 ticker 优先级（在领袖伤害线之下）。</summary>
        public const int FLOW_TICKER_PRIORITY = 25;

        /// <summary>Boss 时钟周期（超时抽血、结束判定、静默看门狗）—— 真实毫秒。</summary>
        public const double BOSS_CLOCK_MS = 250;

        /// <summary>`OK`（冻结的 `{ ok: true }`）。</summary>
        public static Dictionary<string, object> Ok() => new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = true };

        /// <summary>`fail(error, detail)`：没有 detail 时不带该键。</summary>
        public static Dictionary<string, object> Fail(string error, string detail = null)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["error"] = error };
            if (!string.IsNullOrEmpty(detail)) d["detail"] = detail;
            return d;
        }

        /// <summary>固定的表现延迟（真实毫秒，× timerScale）。</summary>
        public static readonly Dictionary<string, object> DELAYS = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["ROUND_START"] = 2000.0,
            ["COMBAT_END"] = 1500.0,
            ["SETTLE"] = 3000.0,
            ["BOT_ACTION"] = 900.0,
            ["BOT_STAGGER"] = 350.0,
            ["PUBLIC_THROTTLE"] = 100.0,
        };

        /// <summary>联防策略起草每回合的秒数（× timerScale）。</summary>
        public const double BAND_TURN_SECONDS = 50;

        /// <summary>`applyTempLayers(gd, ps, result)`：把本回合临时层数（自家战场结果）保存成独立、有限额的副本。</summary>
        public static void ApplyTempLayers(IMatchGameData gd, MatchPlayerState ps, Dictionary<string, object> result)
        {
            var gains = KitShared.Get(result, "tempLayerGains") as Dictionary<string, object>;
            var balance = new Dictionary<string, double>(StringComparer.Ordinal);
            if (gains != null)
                foreach (var kv in gains)
                {
                    double amount = KitShared.Num(kv.Value);
                    if (gd.Bond(kv.Key) == null || (gd.RegulationLayers && MatchBoard.Truthy(KitShared.Get(gd.Bond(kv.Key), "noStack")))
                        || double.IsNaN(amount) || double.IsInfinity(amount) || amount < 1) continue;
                    balance[kv.Key] = Math.Min(10000, Math.Floor(amount));
                }
            if (balance.Count > 0) ps.tempLayers = balance;
            else ps.tempLayers = null;
        }

        /// <summary>`commitBattleLayerGains(gd, ps, layerGains, dispatch)`：一场战斗的永久 IN_BATTLE 增益写回。</summary>
        public static void CommitBattleLayerGains(IMatchGameData gd, MatchPlayerState ps,
            Dictionary<string, object> layerGains, Action<MatchPlayerState, string, Dictionary<string, object>> dispatch)
        {
            if (layerGains == null) return;
            foreach (var kv in layerGains)
            {
                double n = KitShared.Num(kv.Value);
                if (gd.Bond(kv.Key) == null || (gd.RegulationLayers && MatchBoard.Truthy(KitShared.Get(gd.Bond(kv.Key), "noStack")))
                    || !(n > 0)) continue;
                double before = ps.layers.TryGetValue(kv.Key, out var bv) ? bv : 0;
                double add = Constants.LayerGainRoom(before, Math.Floor(n));
                if (!(add > 0)) continue;
                ps.layers[kv.Key] = before + add;
                dispatch(ps, "onLayers", KitShared.M("bondId", kv.Key, "from", before, "to", ps.layers[kv.Key], "reason", "battle"));
            }
        }
    }
}
