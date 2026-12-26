// Stronghold.Sim / SummonPlacement.cs
//
// 逐行移植自 shared/summonPlacement.js：与召唤师攻击范围无关的固定放置格（涤火杰西卡的盾只能站在她身边四格）。
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class SummonPlacement
    {
        /// <summary>固定放置格；null 表示按 token 自身的旗标。</summary>
        public static List<object> SummonPlacementGrid(object tokenId)
            => Equals(tokenId, "token_10032_jesca2_jckshd")
                ? new List<object>
                {
                    new List<object> { 0.0, 1.0 },
                    new List<object> { 1.0, 0.0 },
                    new List<object> { 0.0, -1.0 },
                    new List<object> { -1.0, 0.0 },
                }
                : null;
    }
}
