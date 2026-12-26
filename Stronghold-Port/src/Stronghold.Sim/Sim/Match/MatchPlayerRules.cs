// Stronghold.Sim / Match/MatchPlayerRules.cs
//
// 0.4 `server/match/player/diy.js poolOf(baseId)`：自选槽位走玩家自己的库存，其余走共享池。
// 0.3.1 的 100 席变体（自有池 / mainPool / 小队判据）在 0.4 已整体移除。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class MatchPlayerState
    {
        /// <summary>抽取来源（0.4 就是共享池；测试钩子可替换）。</summary>
        public MatchPool.SharedPool MainPool()
            => MainPoolHook != null ? MainPoolHook() : m.MainPool;

        /// <summary>`poolOf(baseId)`：自选槽位走自己的自选库存，其余走共享池。</summary>
        public IPiecePool PoolOf(string baseId)
        {
            if (PoolOfHook != null) return PoolOfHook(baseId);
            if (diyStock != null && diyStock.Has(baseId)) return diyStock;
            if (DiyStockHasHook != null && DiyStockHasHook(baseId))
                return DiyStockPoolHook != null ? DiyStockPoolHook(baseId) : null;
            return m.MainPool;
        }
    }
}
