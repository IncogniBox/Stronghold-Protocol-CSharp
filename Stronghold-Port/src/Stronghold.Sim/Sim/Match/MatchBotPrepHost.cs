// Stronghold.Sim / Match/MatchBotPrepHost.cs
//
// 第 653 批：把机器人备战（`bot.js` 的 `botPrepBegin` / `botPrepEnd`，621 批已对拍）接到一局上 ——
// `MatchSession : MatchBot.IMatchBotPrepHost`（= 布阵 / 买分 / 刷新 / 卡牌 / 装备 五张宿主合体）：
//   * 战场缓存（`_botPath` / 回合 + 图 + 波次的键）、首领分组、半场、部署场与地图自绘路线；
//   * 池的读面（`poolFor(ps)`：这一批先用共享池；重构配对池随预重构批次接上）；
//   * `rngBots` / 注册表 / 上一场战果 / 个人选择；
//   * `scheduleBotPrep`：`scaled(BOT_ACTION + i * BOT_STAGGER)` 后在条件仍成立时同步跑 `MatchBot.BotPrep`。
// 演练（`rehearse`）与分片（`botSliceMs`）仍是简化路径：虚拟调度下 JS 也是一口气跑完，状态一致。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : MatchBot.IMatchBotPrepHost
    {
        /// <summary>`this._botPath.key`。</summary>
        public string botPathKey;
        /// <summary>`this._botTraits`（每局的特质计数缓存）。</summary>
        public readonly Dictionary<string, BotTraits> botTraitsCache =
            new Dictionary<string, BotTraits>(StringComparer.Ordinal);

        /// <summary>`poolFor(m, ps)`：这一批（非重构）就是共享池。</summary>
        MatchPool.SharedPool PoolFor(MatchPlayerState ps) => pool;

        // ---- IMatchBotFieldHost --------------------------------------------------------------------------------------
        MatchBotModel IMatchBotFieldHost.CachedPath
        {
            get => botPath as MatchBotModel;
            set => botPath = value;
        }
        string IMatchBotFieldHost.CachedPathKey { get => botPathKey; set => botPathKey = value; }
        MatchBotBossWave IMatchBotFieldHost.BossGroupOf(MatchPlayerState ps)
        {
            var g = MatchViewEnemies.BossGroupOf(bossWaves, ps?.playerId);
            return g == null ? null : new MatchBotBossWave { wave = g.Wave, side = g.Side };
        }
        string IMatchBotFieldHost.DeployFieldOf(MatchPlayerState ps) => DeployFieldOf(ps);
        List<object> IMatchBotFieldHost.StageRoutes => null;

        // ---- IMatchBotBondHost ---------------------------------------------------------------------------------------
        string IMatchBotBondHost.Difficulty => difficulty;
        List<MatchPlayerState> IMatchBotBondHost.AlivePlayers() => AlivePlayerList();
        IEnumerable<KeyValuePair<string, int>> IMatchBotBondHost.PoolLefts(MatchPlayerState ps)
            => PoolFor(ps).Entries.Select(kv =>
                new KeyValuePair<string, int>(kv.Key, Math.Max(0, kv.Value.left)));
        HashSet<string> IMatchBotBondHost.DisabledBonds
            => new HashSet<string>(disabledBonds ?? new List<string>(), StringComparer.Ordinal);

        // ---- IMatchBotBuyHost ----------------------------------------------------------------------------------------
        Dictionary<string, BotTraits> IMatchBotBuyHost.TraitsCache => botTraitsCache;
        bool IMatchBotBuyHost.PoolHas(MatchPlayerState ps, string baseId) => PoolFor(ps).Has(baseId);

        // ---- IMatchBotRefreshHost ------------------------------------------------------------------------------------
        IEnumerable<KeyValuePair<string, (int left, int tier)>> IMatchBotRefreshHost.PoolEntries(MatchPlayerState ps)
            => PoolFor(ps).Entries.Select(kv =>
                new KeyValuePair<string, (int left, int tier)>(kv.Key, (kv.Value.left, kv.Value.tier)));

        // ---- IMatchBotCardHost ---------------------------------------------------------------------------------------
        bool IMatchBotCardHost.IsSolo => isSolo;
        bool IMatchBotCardHost.RegistryHas(string id) => registry.Has(id);
        double IMatchBotCardHost.RngBots() => rngBots.Next();

        // ---- IMatchBotPlanHost ---------------------------------------------------------------------------------------
        double IMatchBotPlanHost.RngBots() => rngBots.Next();

        // ---- MatchBot.IMatchBotArrangeHost ------------------------------------------------------------------------------------
        int MatchBot.IMatchBotArrangeHost.BotRehearsal => (int)botRehearsal;
        LayoutPlan MatchBot.IMatchBotArrangeHost.Rehearse(MatchPlayerState ps,
            List<Dictionary<string, object>> chosen, List<LayoutPlan> plans)
            => MatchBot.Rehearse(this, ps, chosen, plans);

        // ---- MatchBot.IMatchBotResultHost / MatchBot.IMatchBotItemsHost ----------------------------------------------------------------
        Dictionary<string, object> MatchBot.IMatchBotResultHost.LastResult(string playerId)
            => playerId != null && lastResults.TryGetValue(playerId, out var r) ? r : null;
        void MatchBot.IMatchBotItemsHost.AutoPickPersonalChoice(MatchPlayerState ps, string who)
            => MatchSpDraft.AutoPickPersonalChoice(this, ps, who);
    }
}

