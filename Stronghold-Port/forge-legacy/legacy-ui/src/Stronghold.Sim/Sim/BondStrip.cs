// Stronghold.Sim / BondStrip.cs
//
// 逐行移植自 public/js/ui/bondStrip.js 的 `bondBoardKey`：盟约盘底图的键（N = 首层需要的人数，封顶 4；
// k = 场上的进度；激活即满盘 N_N；没有进度 1_0）。盘的绘制（BondDisc）留在宿主。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class BondStrip
    {
        /// <summary>盟约盘底图键：`N_K`（N 首层人数封顶 4，K 进度，激活满盘，没进度 `1_0`）。</summary>
        public static string BondBoardKey(object count, object thresholds, bool active)
        {
            object first = thresholds is List<object> l && l.Count > 0 ? l[0] : 1;
            double need = TestDock.JsNumber(first);
            if (double.IsNaN(need) || need == 0) need = 1;      // Number(x) || 1
            need = Math.Max(1, need);
            double n = Math.Min(4, need);
            if (active) return GameLogicShared.JsNum(n) + "_" + GameLogicShared.JsNum(n);
            double hv = TestDock.JsNumber(count);
            if (double.IsNaN(hv)) hv = 0;                        // Number(count) || 0
            double have = Math.Max(0, hv);
            double k = Math.Min(n - 1, need <= 4 ? have : Math.Floor((have * 4) / need));
            return n == 1 || k <= 0 ? "1_0" : GameLogicShared.JsNum(n) + "_" + GameLogicShared.JsNum(k);
        }
    }
}
