// Stronghold.Sim / LoadoutStats.cs
//
// 逐行移植自 public/js/ui/loadoutStats.js 的纯逻辑 `statsPreview`：干员调配页「局内数值」选中的棋子
// （普通 / 精锐）在已存配置下的实际记录 —— 技能与模组按 chessLoadout 解析，特性与天赋取实际战斗记录。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class LoadoutStats
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>
        /// 局内数值的预览：精锐 = `level === 'elite'` 且确实有精锐记录；没有棋子记录 → null。
        /// `ops` 是潜能 / 练度配置，`effects` 是 effects.json（练度倍率需要）。
        /// </summary>
        public static Dictionary<string, object> StatsPreview(
            Dictionary<string, object> baseChess, Dictionary<string, object> golden,
            Dictionary<string, object> entries, string level, Func<object, object> getChess,
            object ops = null, object effects = null)
        {
            bool elite = level == "elite" && golden != null;
            var chess = elite ? golden : baseChess;
            if (chess == null) return null;
            var opts = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ops"] = ops,
                ["effects"] = effects,
            };
            var lo = UiLoadout.ChessLoadout(chess, entries, getChess, opts);
            var record = (lo != null ? Get(lo, "record") as Dictionary<string, object> : null) ?? chess;
            var trait = Get(chess, "trait") as Dictionary<string, object>;
            bool hasTrait = trait != null && Json.Truthy(Get(trait, "desc"));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["elite"] = elite,
                ["chess"] = chess,
                ["lo"] = lo,
                ["record"] = record,
                ["trait"] = hasTrait
                    ? DetailPanel.TraitText(chess, Json.Truthy(Get(chess, "isGolden")), lo) ?? ""
                    : "",
                ["talents"] = DetailPanel.ChessTalents(record),
            };
        }
    }
}
