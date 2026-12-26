// Stronghold.Sim / Constants.cs
//
// 原工程 server/sim/constants.js 的**手写部分**（生成不了的函数），外加 shared/constants.js 里战斗层要用的两个小函数。
// 纯数据部分在 Constants.g.cs（由 tools/gen-constants.mjs 从原文件生成，逐位相同）。
namespace Stronghold.Sim
{
    public static partial class Constants
    {
        /// <summary>shared/constants.js BOND_LAYER_CAP（官方盟约层数上限）。</summary>
        public const double BOND_LAYER_CAP = 999;

        /// <summary>一次 +n 实际能加多少层（shared/constants.js layerGainRoom）；0.4 起上限固定为 BOND_LAYER_CAP。</summary>
        public static double LayerGainRoom(double before, double n)
        {
            if (!(n > 0)) return 0;
            double cap = BOND_LAYER_CAP > 0 ? BOND_LAYER_CAP : double.PositiveInfinity;
            double b = !double.IsNaN(before) && !double.IsInfinity(before) && before > 0 ? before : 0;
            return System.Math.Max(0, System.Math.Min(n, cap - b));
        }
    }
}
