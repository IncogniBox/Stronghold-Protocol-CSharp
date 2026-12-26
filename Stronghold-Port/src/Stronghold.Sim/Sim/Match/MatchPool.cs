// Stronghold.Sim / Match/MatchPool.cs
//
// 逐行移植自原工程 server/match/pool.js —— 共享棋子池（按基础干员计副本、跨玩家）、本局禁用、按副本加权的商店抽签，
// 以及共享装备库存（SharedItemPool）与 `shopBias: "bondBias"` 的谓词。
// `gamedata.js` 尚未移植，所以这里用 IMatchGameData 接口承接它（形状与原文件用到的那几项一一对应）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`server/match/gamedata.js` 里 pool.js 用到的那些读数。</summary>
    public interface IMatchGameData
    {
        int Difficulty { get; }
        /// <summary>`gd.bans(difficulty)` → { core, addon }。</summary>
        void Bans(out int core, out int addon);
        HashSet<string> ModeInactiveBonds { get; }
        List<string> BondIds { get; }
        Dictionary<string, object> Bond(string id);
        /// <summary>`gd.prepTime(round)`（休整期时限；缺省不表态）。</summary>
        double? PrepTime(int round) => null;
        /// <summary>`gd.timer(key)`（官方计时器，`infoCheck` 的兜底守卫读它）。</summary>
        double Timer(string key) => 0;
        /// <summary>`gd.bandDraft`（策略起草的时限默认值读它）。</summary>
        Dictionary<string, object> BandDraft => null;
        /// <summary>`gd.bandAllowed(id)`：这条策略在本模式里能不能选。</summary>
        bool BandAllowed(string bandId) => false;
        /// <summary>`gd.bandIds()`：按 sortId 排好的可选策略。</summary>
        List<string> BandIds() => new List<string>();
        /// <summary>`gd.startLp(bandId)`：选这条策略后的开局生命。</summary>
        int StartLp(string bandId) => 0;
        /// <summary>`gd.regulationBondDraw`：规程按核心盟约判定干员是否被禁。</summary>
        bool RegulationBondDraw => false;
        /// <summary>`gd.regulationLayers`（`config.version.family === 'regulation'`）：noStack 盟约不获得层数。</summary>
        bool RegulationLayers => false;
        /// <summary>`gd.fusedItemIds()`：二合一装备 id 集合（「同盟盟约速查」的 eq 标记）。</summary>
        HashSet<string> FusedItemIds() => new HashSet<string>();
        /// <summary>`bossLayerGainsEnabled(gd)`：`config.finalAssault.layerGainsEnabled === true`（规程）。</summary>
        bool FinalAssaultLayerGains => false;
        /// <summary>`gd.config.version?.rules?.benchEquip !== false`：规程可按版本禁止在整备区装备。</summary>
        bool BenchEquipAllowed => true;
        /// <summary>`gd.equipHand`（`config.version.rules.equipHand === true`）：规程的装备栏。</summary>
        bool EquipHand => false;
        /// <summary>`gd.diyBringLimits`：选择自编的每档上限（没有该步骤时为 null）。</summary>
        Dictionary<int, double> DiyBringLimits => null;
        /// <summary>`gd.customCheckSeconds()`：选择自编的官方秒数（规程 30）。</summary>
        double CustomCheckSeconds() => 30;
        /// <summary>`gd.bondsExclude(rec, off)`：这名干员的盟约是否全部被禁（规程看核心盟约）。</summary>
        bool BondsExclude(Dictionary<string, object> rec, HashSet<string> off) => false;
        List<string> VisibleChess { get; }
        Dictionary<string, object> Chess(string id);
        /// <summary>`gd.token(id)`：召唤物记录（placement.js 的 ownerRange / ownerRangeOutside 读它）。</summary>
        Dictionary<string, object> Token(string id) => null;
        int PoolCopies(string id);
        int TierOf(string id);
        /// <summary>`gd.shopItemsByTier`（缺的阶级按空表）。</summary>
        List<string> ShopItemsByTier(int tier);
        Dictionary<string, object> Item(string id);
        /// <summary>`gd.itemPoolCopies`：没有商店上限时返回 null（JS 的 `undefined`）。</summary>
        int? ItemPoolCopies(string id);
        bool IsGolden(string id);
        string BaseIdOf(string id);
        /// <summary>`gd.placeableTokens(chessId, loadout)` → `[{ tokenId, count }]`（可手动部署的召唤物）。</summary>
        List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout);
        /// <summary>`gd.deployCap`（基础部署上限）。</summary>
        int DeployCap { get; }
        /// <summary>`gd.benchSize`（常规手牌区容量）。</summary>
        int BenchSize => 10;
        /// <summary>`gd.tempSize`（临时整备区容量）。</summary>
        int TempSize => 5;
        /// <summary>`gd.raw`（原始数据表；补位 / 潜能 / 皮肤的判据读它）。</summary>
        object Raw { get; }
        /// <summary>`gd.standIn(chessId)`（补位记录；没有返回 null）。</summary>
        Dictionary<string, object> StandIn(string chessId);
        /// <summary>`gd.mergeCount(chessId)`：合成需要几个普通副本（风丸 2，其余 3）。</summary>
        int MergeCount(string chessId) => 3;
        /// <summary>`gd.goldenIdOf(chessId)`：精锐 id（没有返回 null）。</summary>
        string GoldenIdOf(string chessId) => null;
        /// <summary>`gd.goldenCopies`：精锐占用的副本数。</summary>
        int GoldenCopies => 3;
        /// <summary>`gd.itemMergeCount`：装备默认合成件数。</summary>
        int ItemMergeCount => 2;
        /// <summary>`gd.isUnlimitedGiftItem(id)`：固定赠礼家族（可以超拿、不记欠）。</summary>
        bool IsUnlimitedGiftItem(string itemId) => false;
        /// <summary>`gd.rewardOffer()`：奖励报价的数量 / 阶级偏移 / 价格。</summary>
        Dictionary<string, object> RewardOffer() => null;
        /// <summary>`gd.maxShopLevel`（官方 6）。</summary>
        int MaxShopLevel => 6;
        /// <summary>`gd.shopSlots(level)` → { chess, item }（每级商店位）。</summary>
        Dictionary<string, object> ShopSlots(int level) => null;
        /// <summary>`gd.chessPrice(id)`。</summary>
        double ChessPrice(string id) => 0;
        /// <summary>`gd.itemPrice(id)`。</summary>
        double ItemPrice(string id) => 0;
        /// <summary>`gd.sellPrice(id)`。</summary>
        double SellPrice(string id) => 1;
        /// <summary>`gd.refreshPrice`。</summary>
        double RefreshPrice => 1;
        /// <summary>`gd.upgradeBase(level)`；没有配置时 null（JS 的 undefined）。</summary>
        double? UpgradeBase(int level) => null;
        /// <summary>`gd.modeId`（层数上限判据）。</summary>
        string ModeId => null;
        /// <summary>`itemKey(id)`：去掉精锐后缀 `_a` / `_b`（非字符串为空串）。</summary>
        string ItemKey(string id)
        {
            if (id == null) return "";
            if (id.EndsWith("_a", StringComparison.Ordinal) || id.EndsWith("_b", StringComparison.Ordinal))
                return id.Substring(0, id.Length - 2);
            return id;
        }
        /// <summary>`gd.equipPerChess`（官方 2）。</summary>
        int EquipPerChess => 2;
        /// <summary>`gd.maxArtsPerRound`（官方 2）。</summary>
        int MaxArtsPerRound => 2;
        /// <summary>`gd.equipSlots(id)`：该形态自己的装备格数（`itemRules.equipmentCapacity`），否则 equipPerChess。</summary>
        double EquipSlots(string id) => ItemRules.EquipmentCapacity(Chess(id), EquipPerChess);
        /// <summary>`gd.income(round)`：第 r 回合的固定收入。</summary>
        double Income(int round) => 0;
        /// <summary>`gd.leftoverKeptBands`：休整期结束时保留余钱的盟约 id。</summary>
        List<string> LeftoverKeptBands => new List<string>();
        /// <summary>`gd.band(id)`：盟约 / 策略记录（效果栏的 band 行读它）。</summary>
        Dictionary<string, object> Band(string id) => null;
        /// <summary>`gd.defaultBandId`（官方 `band_bldsk`；botPickBand 的兜底）。</summary>
        string DefaultBandId => "band_bldsk";
        /// <summary>`gd.bandBondIds(id)`：这条策略围绕的盟约（只含真的存在的）。</summary>
        List<string> BandBondIds(string bandId) => new List<string>();
        /// <summary>`gd.garrison(id)`：特质记录（层允许 / 战斗侧读它）。</summary>
        Dictionary<string, object> Garrison(string id) => null;
        /// <summary>`gd.effect(id)`：效果记录（悬赏卡的官方富文本读它）。</summary>
        Dictionary<string, object> Effect(string id) => null;
        /// <summary>`gd.enemy(key)`：敌人**原始记录**（waves.js 的飞行判定 / 属性战力 / rank / tokenOnly 读它）。</summary>
        Dictionary<string, object> Enemy(string key) => null;
        /// <summary>`gd.wave(id)`：波次模板原始记录。</summary>
        Dictionary<string, object> Wave(string id) => null;
        /// <summary>`gd.stage(id)`：地图记录（自绘路线 / 布局）。</summary>
        Dictionary<string, object> Stage(string id) => null;
        /// <summary>`gd.factions`（templateSlots / types / entries / generation）。</summary>
        Dictionary<string, object> Factions => null;
        /// <summary>`gd.choices`（机变 / 决策的原始表）。</summary>
        Dictionary<string, object> Choices => new Dictionary<string, object>(StringComparer.Ordinal);
        /// <summary>`gd.unite`（maxHelpers / templates）。</summary>
        Dictionary<string, object> Unite => null;
        /// <summary>`gd.mode`：本局模式记录（stages / rounds / bossWeights / enemyScale / inactiveEnemyKeys…）。</summary>
        Dictionary<string, object> Mode => null;
        /// <summary>`gd.dp`（战场的 { dpInit, dpPerSec, dpMax }；battle 选项的 flags 读它）。</summary>
        Dictionary<string, object> Dp => new Dictionary<string, object>(StringComparer.Ordinal);
        /// <summary>`gd.boss(id)`：首领记录（bossWeights 的可用性判据）。</summary>
        Dictionary<string, object> Boss(string id) => null;
        /// <summary>`gd.inactiveEnemies`：本局停用的敌人键。</summary>
        HashSet<string> InactiveEnemies => new HashSet<string>(StringComparer.Ordinal);
        /// <summary>`gd.raw.stages` 的键（stage 抽不到时的兜底选择）。</summary>
        IEnumerable<string> StageIds => null;
        /// <summary>`gd.bossWeights(hidden)` → [id, weight] 对（只含存在的首领、权重大于 0）。</summary>
        List<KeyValuePair<string, object>> BossWeights(bool hidden) => new List<KeyValuePair<string, object>>();
        /// <summary>`gd.hiddenRound`（没有隐藏首领回合时为 null）。</summary>
        int? HiddenRound => null;
        /// <summary>`gd.bossRound`。</summary>
        int BossRound => 0;
        /// <summary>`gd.lastRound`（m.public 的最后一回合）。</summary>
        int LastRound => 15;
        /// <summary>`gd.spRounds()`（机变草稿的回合表）。</summary>
        List<double> SpRounds() => new List<double>();
        /// <summary>`gd.lpCapPerRound`（一回合最多扣多少生命）。</summary>
        int LpCapPerRound => 10;
        /// <summary>`gd.roundCfg(r)`：模式的回合条目（没有为 null）。</summary>
        Dictionary<string, object> RoundCfg(int round) => null;
        /// <summary>`gd.combatTimeLimit(r)`：战斗时限（游戏秒，= 数据里的真实秒 × 强制倍速）。</summary>
        double CombatTimeLimit(int round) => 60;
        /// <summary>`gd.enemyScale(r)` → { hpMul, atkMul, speedMul, supplyHpMul? }。</summary>
        Dictionary<string, object> EnemyScale(int round) => null;
        /// <summary>`gd.combatTimeScale`（数据里的真实秒 → 场地时钟秒的倍率）。</summary>
        double CombatTimeScale => 1;
        /// <summary>`gd.bossLevelTime(r)`：HUD 可见的首领倒计时（真实秒；没有时限为 null）。</summary>
        double? BossLevelTime(int round) => null;
        /// <summary>`gd.bossOvertimeAfterReal`：加时抽血从第几真实秒开始。</summary>
        double BossOvertimeAfterReal => 0;
        /// <summary>`gd.titles`（config.titles 叠加 tuning 覆盖后的评语表）。</summary>
        List<object> Titles => null;
        /// <summary>`gd.config`（trophies / rewards 等结算表）。</summary>
        Dictionary<string, object> Config => null;
        /// <summary>`gd.isSolo`：单人模式（奖杯不发）。</summary>
        bool IsSolo => false;
        /// <summary>`gd.difficulty`（难度**名字**：FUNNY / NORMAL / HARD / ABYSS）。</summary>
        string DifficultyName => null;
        /// <summary>`gd.bossHpMul(bossId)`：首领血池的调参倍率（官方恒 1）。</summary>
        double BossHpMul(string bossId) => 1;
        /// <summary>`gd.bossPoolShare(aliveCount)`：共享首领血池的份额。</summary>
        double BossPoolShare(double aliveCount) => MatchFinalAssault.BossPoolShareOf(
            Json.Get(Mode, "bossHpScale") as Dictionary<string, object>,
            Json.Get(Config, "bossHpScale") as Dictionary<string, object>, IsSolo, aliveCount);
        /// <summary>`gd.bossOvertimeDue(gt, afterReal)`：加时抽血到此刻累计该扣多少（真实秒）。</summary>
        double BossOvertimeDue(double gt, double? afterReal = null) => 0;
    }

    /// <summary>`drawDisabledBonds` 的结果。</summary>
    public sealed class DisabledBonds
    {
        public List<string> drawn = new List<string>();
        public List<string> staticOff = new List<string>();
        public List<string> banned = new List<string>();
        /// <summary>规程单人局的盟约分组选择（两组核心盟约；没选时 `picked` 为 null）。</summary>
        public BondChoice choice;
    }

    /// <summary>`bondChoice`：两组核心盟约 + 已选的那一组（null = 尚未选择）。</summary>
    public sealed class BondChoice
    {
        public List<List<string>> groups = new List<List<string>>();
        public int? picked;
    }

    /// <summary>商店装备槽的库存面（JS 的 `{ canGain, pick }`）。</summary>
    public interface IMatchItemStock
    {
        bool CanGain(string id);
        string Pick(Rng rng, List<string> list);
    }

    /// <summary>装备库存的最小面（JS 的 `SharedItemPool`）。</summary>
    public interface IItemPool
    {
        int Need(string id);
        double Left(string id);
        bool CanGain(string id);
        int Owe(string id, double copies);
        int Repay(string id, double copies);
    }

    /// <summary>棋子副本池的最小面（JS 的 `SharedPool`；百卫 / 自选的 per-player 池也实现它）。</summary>
    public interface IPiecePool
    {
        bool Has(string baseId);
        int Left(string baseId);
        int Take(string baseId, int n = 1, bool overdraw = false);
        int Give(string baseId, int n = 1);
    }

    /// <summary>棋子池要读的棋手面（JS 里直接读 `ps.hand` / `ps.temp` / `ps.board.values()`）。</summary>
    public interface IMatchOwner
    {
        IEnumerable<Dictionary<string, object>> Hand { get; }
        IEnumerable<Dictionary<string, object>> Temp { get; }
        IEnumerable<Dictionary<string, object>> BoardPieces { get; }
    }

    public static class MatchPool
    {
        /// <summary>
        /// 本局禁用的盟约（当面抽签）：核心抽 `core` 条、追加抽 `addon` 条，全身都是这些盟约的可见干员被禁。
        /// 联合盟约（`bondCategory: "UNION"`）不参与这两次抽签，另按「每局随机保留 3 条，其余整类禁用」处理。
        /// </summary>
        public static DisabledBonds DrawDisabledBonds(IMatchGameData gd, Rng rng)
        {
            gd.Bans(out int nCore, out int nAddon);
            var staticOff = gd.ModeInactiveBonds.Where(b => gd.Bond(b) != null).OrderBy(b => b, StringComparer.Ordinal).ToList();
            var eligible = gd.BondIds.Where(b =>
            {
                var bond = gd.Bond(b);
                return bond != null && KitShared.Num(KitShared.Get(bond, "weight")) > 0 && !gd.ModeInactiveBonds.Contains(b);
            }).ToList();
            bool Union(string b) => Equals(KitShared.Get(gd.Bond(b), "bondCategory"), "UNION");
            bool IsCore(string b) => KitShared.Get(gd.Bond(b), "isCore") is bool c && c;
            var core = eligible.Where(b => !Union(b) && IsCore(b)).ToList();
            var addon = eligible.Where(b => !Union(b) && !IsCore(b)).ToList();
            // 联合盟约全部参与「随机保留 3 条」的抽取（不看 weight：weight=0 的未成体系联合盟约同样会占名额 / 被禁）。
            // 成员表为空的联合盟约（如尚未有干员加入的黑钢国际）不参与禁选抽取，但仍保留在盟约报告中。
            bool HasMembers(string b)
            {
                var mem = KitShared.Get(gd.Bond(b), "members") as List<object>;
                return mem != null && mem.Count > 0;
            }
            var union = gd.BondIds.Where(b =>
            {
                var bond = gd.Bond(b);
                return bond != null && Union(b) && !gd.ModeInactiveBonds.Contains(b) && HasMembers(b);
            }).ToList();
            var drawn = new List<string>();
            BondChoice choice = null;
            if (gd.RegulationBondDraw)
            {
                // 规程：单人局把核心盟约洗成两组各一半（选一组，另一组变灰）；奇数剩下的一条保持激活。
                int half = core.Count / 2;
                var shuffled = Sample(core, core.Count, rng);
                if (gd.IsSolo)
                    choice = new BondChoice
                    {
                        groups = new List<List<string>>
                        {
                            shuffled.Take(half).ToList(),
                            shuffled.Skip(half).Take(half).ToList(),
                        },
                        picked = null,
                    };
                if (IsStardust(gd))
                {
                    // 星尘：核心盟约最多保留 6 个，其余全部禁用；附加盟约禁用数量 +1；
                    // 另外投资人与调度员必定二选一禁用（独立，不计入上面的附加盟约上限，也不进常规附加抽签）。
                    var coreOffSd = choice != null
                        ? shuffled.Where(id => !choice.groups.SelectMany(g => g).Contains(id)).ToList()
                        : shuffled.Take(Math.Max(0, shuffled.Count - 6)).ToList();
                    var addonPool = addon.Where(id => id != "investShip" && id != "traderShip").ToList();
                    var specialPool = new List<string>();
                    if (gd.Bond("investShip") != null) specialPool.Add("investShip");
                    if (gd.Bond("traderShip") != null) specialPool.Add("traderShip");
                    var specialOff = specialPool.Count > 0 ? Sample(specialPool, 1, rng) : new List<string>();
                    var seenReg = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var id in coreOffSd.Concat(Sample(addonPool, nAddon + 1, rng)).Concat(specialOff))
                        if (seenReg.Add(id)) drawn.Add(id);
                    drawn.Sort(StringComparer.Ordinal);
                }
                else
                {
                    var coreOff = choice != null
                        ? new List<string>()
                        : shuffled.Take(Math.Max(0, Math.Min(nCore, shuffled.Count))).ToList();
                    var seenReg = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var id in coreOff.Concat(Sample(addon, nAddon, rng)))
                        if (seenReg.Add(id)) drawn.Add(id);
                    drawn.Sort(StringComparer.Ordinal);
                }
            }
            else
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var id in Sample(core, nCore, rng).Concat(Sample(addon, nAddon, rng)))
                    if (seen.Add(id)) drawn.Add(id);
                drawn.Sort(StringComparer.Ordinal);
            }
            var banned = BannedChessForBonds(gd, drawn, staticOff);
            // 联合盟约：每局随机保留 3 条（不足 3 条则全保留），其余整类禁用（词条从干员身上移除）。
            if (union.Count > 3)
            {
                var keep = new HashSet<string>(Sample(union, 3, rng), StringComparer.Ordinal);
                var seen = new HashSet<string>(drawn, StringComparer.Ordinal);
                foreach (var id in union)
                    if (!keep.Contains(id) && seen.Add(id)) drawn.Add(id);
                drawn.Sort(StringComparer.Ordinal);
                banned = BannedChessForBonds(gd, drawn, staticOff);
            }
            return new DisabledBonds { drawn = drawn, staticOff = staticOff, banned = banned, choice = choice };
        }

        /// <summary>`bannedChessForBonds(gd, drawn, staticOff)`：全身盟约都被禁的可见干员（规程看核心盟约）。</summary>
        public static List<string> BannedChessForBonds(IMatchGameData gd,
            IEnumerable<string> drawn, IEnumerable<string> staticOff)
        {
            var off = new HashSet<string>(drawn ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            foreach (var b in staticOff ?? Enumerable.Empty<string>()) off.Add(b);
            var banned = new List<string>();
            foreach (var id in gd.VisibleChess)
            {
                var chess = gd.Chess(id);
                if (Excludes(gd, chess, off)) banned.Add(id);
            }
            return banned;
        }

        /// <summary>
        /// `gd.bondsExclude` 的兜底：规程走 GameData 的核心盟约判定，其余沿用「每条盟约都被禁」。
        /// 这样不依赖各对拍夹具实现新接口成员。
        /// </summary>
        public static bool Excludes(IMatchGameData gd, Dictionary<string, object> rec, HashSet<string> off)
        {
            if (gd.RegulationBondDraw) return gd.BondsExclude(rec, off);
            var bonds = KitShared.Get(rec, "bonds") as List<object> ?? new List<object>();
            return bonds.Count > 0 && bonds.All(b => b is string s && off != null && off.Contains(s));
        }

        static List<string> Sample(List<string> arr, int n, Rng rng)
        {
            var a = new List<string>(arr);
            rng.Shuffle(a);
            return a.Take(Math.Max(0, Math.Min(n, a.Count))).ToList();
        }

        /// <summary>「重返星尘」版本的额外抽签规则只在星尘数据上生效，官方规程版本保持原规则。</summary>
        static bool IsStardust(IMatchGameData gd)
            => Equals(KitShared.Get(KitShared.Get(gd?.Config, "version"), "id"), "act3autochess@V3_1_stardust");

        /// <summary>
        /// 共享棋子池。每个可见、未被禁、`poolCopies > 0` 的基础干员有 `cap` 份副本；
        /// 拥有棋子占用副本（普通 1、精锐 3），商店展示不占；`left` 是带符号容量。
        /// </summary>
        public sealed class SharedPool : IPiecePool
        {
            public sealed class Entry
            {
                public int cap, left, tier;
            }

            readonly List<string> _order = new List<string>();
            readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
            readonly IMatchGameData _gd;
            public readonly List<string> banned = new List<string>();

            public SharedPool(IMatchGameData gd, IEnumerable<string> bannedIds = null)
            {
                _gd = gd;
                var ban = new HashSet<string>(bannedIds ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
                foreach (var id in gd.VisibleChess)
                {
                    if (ban.Contains(id)) continue;
                    int cap = gd.PoolCopies(id);
                    if (cap <= 0) continue;
                    _entries[id] = new Entry { cap = cap, left = cap, tier = gd.TierOf(id) };
                    _order.Add(id);
                }
                banned = ban.OrderBy(x => x, StringComparer.Ordinal).ToList();
            }

            public bool Has(string baseId) => _entries.ContainsKey(baseId);
            public IEnumerable<KeyValuePair<string, Entry>> Entries => _entries;
            public int Cap(string baseId) => _entries.TryGetValue(baseId, out var e) ? e.cap : 0;
            public int Left(string baseId) => _entries.TryGetValue(baseId, out var e) ? Math.Max(0, e.left) : 0;

            /// <summary>取最多 n 份；返回真的取到的份数（不在池里 / 空 → 0）。</summary>
            public int Take(string baseId, int n = 1, bool overdraw = false)
            {
                if (!_entries.TryGetValue(baseId, out var e) || n <= 0) return 0;
                int k = overdraw ? n : Math.Min(Math.Max(0, e.left), n);
                e.left -= k;
                return k;
            }

            /// <summary>归还 n 份（被容量截断）；返回真的还回去的份数。</summary>
            public int Give(string baseId, int n = 1)
            {
                if (!_entries.TryGetValue(baseId, out var e) || n <= 0) return 0;
                int k = Math.Min(e.cap - e.left, n);
                e.left += k;
                return k;
            }

            public sealed class RollOpts
            {
                public int maxTier = 6;
                /// <summary>只抽这一阶（null = 按 maxTier 截断）。</summary>
                public int? tier;
                public Func<string, Entry, bool> filter;
                /// <summary>额外的 (id, entry) 对（玩家自己的自选库存）。</summary>
                public IEnumerable<KeyValuePair<string, Entry>> extra;
                public bool ignoreCounts;
            }

            List<KeyValuePair<string, int>> Eligible(RollOpts o)
            {
                var outp = new List<KeyValuePair<string, int>>();
                void Scan(IEnumerable<KeyValuePair<string, Entry>> list)
                {
                    foreach (var kv in list)
                    {
                        var e = kv.Value;
                        if (!o.ignoreCounts && e.left <= 0) continue;
                        if (o.tier != null ? e.tier != o.tier.Value : e.tier > o.maxTier) continue;
                        if (o.filter != null && !o.filter(kv.Key, e)) continue;
                        outp.Add(new KeyValuePair<string, int>(kv.Key, o.ignoreCounts ? 1 : e.left));
                    }
                }
                Scan(_order.Select(id => new KeyValuePair<string, Entry>(id, _entries[id])));
                if (o.extra != null) Scan(o.extra);
                return outp;
            }

            /// <summary>按副本加权抽一名基础干员；抽不到返回 null。</summary>
            public string Roll(Rng rng, RollOpts opts = null)
            {
                opts = opts ?? new RollOpts();
                var el = Eligible(opts);
                double total = 0;
                foreach (var kv in el) total += kv.Value;
                if (total <= 0) return null;
                double r = rng.Next() * total;
                foreach (var kv in el) { r -= kv.Value; if (r < 0) return kv.Key; }
                return el[el.Count - 1].Key;
            }

            /// <summary>按副本加权的阶级份额（当前剩余副本）。</summary>
            public Dictionary<int, double> TierShares(int maxTier)
            {
                var t = new Dictionary<int, int>();
                double total = 0;
                foreach (var id in _order)
                {
                    var e = _entries[id];
                    if (e.tier > maxTier || e.left <= 0) continue;
                    t.TryGetValue(e.tier, out var n);
                    t[e.tier] = n + e.left;
                    total += e.left;
                }
                var outp = new Dictionary<int, double>();
                foreach (var k in t.Keys.OrderBy(x => x))
                    outp[k] = total > 0 ? t[k] / total : 0;
                return outp;
            }

            /// <summary>
            /// 商店装备槽：先按棋子阶级份额抽一阶，再在该阶里均匀抽一件（空了就往下、再往上找）。
            /// `bias`（`shopBias: "bondBias"`）在这一阶里优先挑 `giveBondId` 命中的装备，挑不出来就照旧。
            /// </summary>
            public string RollItem(Rng rng, int maxTier, IMatchItemStock stock = null, HashSet<string> bias = null)
            {
                var shares = TierShares(maxTier);
                var tiers = shares.Keys.OrderBy(x => x).ToList();
                int? tier = null;
                if (tiers.Count > 0)
                {
                    double r = rng.Next();
                    foreach (var t in tiers) { r -= shares[t]; if (r < 0) { tier = t; break; } }
                    if (tier == null) tier = tiers[tiers.Count - 1];
                }
                else
                {
                    tier = 1 + (int)Math.Floor(rng.Next() * Math.Max(1, maxTier));
                }
                bool useBias = bias != null && bias.Count > 0;
                List<string> Gated(int t) => (gdShopItems(t)).Where(id => stock == null || stock.CanGain(id)).ToList();
                string PickOne(List<string> list)
                    => stock != null ? stock.Pick(rng, list) : list[(int)Math.Floor(rng.Next() * list.Count)];
                string Choose(int t)
                {
                    var list = Gated(t);
                    if (list.Count == 0) return null;
                    if (!useBias) return PickOne(list);
                    var biased = list.Where(id =>
                    {
                        var rec = _gd.Item(id);
                        return rec != null && KitShared.Get(rec, "giveBondId") is string gid && bias.Contains(gid);
                    }).ToList();
                    return PickOne(biased.Count > 0 ? biased : list);
                }
                for (int t = tier.Value; t >= 1; t--)
                {
                    var id = Choose(t);
                    if (id != null) return id;
                }
                for (int t = tier.Value + 1; t <= 6; t++)
                {
                    var id = Choose(t);
                    if (id != null) return id;
                }
                return null;
            }

            List<string> gdShopItems(int tier) => _gd.ShopItemsByTier(tier) ?? new List<string>();

            /// <summary>{ baseId: left } 快照（诊断 / 测试）。</summary>
            public Dictionary<string, int> Snapshot()
            {
                var o = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var id in _order) o[id] = Math.Max(0, _entries[id].left);
                return o;
            }

            public int TotalLeft() => _order.Sum(id => Math.Max(0, _entries[id].left));
        }

        /// <summary>共享装备库存，按实际持有推导（普通装备占 1、精锐占 2；商店展示不占，超拿记「欠」）。</summary>
        public sealed class SharedItemPool : IItemPool
        {
            readonly IMatchGameData _gd;
            readonly Func<IEnumerable<IMatchOwner>> _players;
            /// <summary>基础装备 id → 已展示卡片超出容量拿走的份数。</summary>
            readonly Dictionary<string, int> _debt = new Dictionary<string, int>(StringComparer.Ordinal);

            public SharedItemPool(IMatchGameData gd, Func<IEnumerable<IMatchOwner>> players)
            {
                _gd = gd;
                _players = players;
            }

            public int? Cap(string id) => _gd.ItemPoolCopies(id);
            public int Need(string id) => _gd.IsGolden(id) ? 2 : 1;

            public int Held(string id)
            {
                var baseId = _gd.BaseIdOf(id);
                int count = 0;
                void See(Dictionary<string, object> p)
                {
                    if (p == null) return;
                    if (Equals(KitShared.Get(p, "kind"), "item") && _gd.BaseIdOf(KitShared.Get(p, "id") as string) == baseId)
                        count += Need(KitShared.Get(p, "id") as string);
                    foreach (var raw in KitShared.Get(p, "items") as List<object> ?? new List<object>())
                        if (raw is Dictionary<string, object> item
                            && _gd.BaseIdOf(KitShared.Get(item, "id") as string) == baseId)
                            count += Need(KitShared.Get(item, "id") as string);
                }
                foreach (var ps in _players())
                {
                    foreach (var p in ps.Hand) See(p);
                    foreach (var p in ps.Temp) See(p);
                    foreach (var p in ps.BoardPieces) See(p);
                }
                return count;
            }

            /// <summary>带符号的 cap − held；没有上限时 +∞。</summary>
            public double RawLeft(string id)
            {
                var cap = Cap(id);
                return cap == null ? double.PositiveInfinity : cap.Value - Held(id);
            }

            public double Left(string id)
            {
                var raw = RawLeft(id);
                return double.IsPositiveInfinity(raw) ? double.PositiveInfinity : Math.Max(0, raw);
            }

            public bool CanGain(string id) => Left(id) >= Need(id);

            public int DebtOf(string id) => _debt.TryGetValue(_gd.BaseIdOf(id) ?? "", out var n) ? n : 0;

            /// <summary>在基础装备上记 `copies` 份欠账（无上限装备 / 非正数不记）。</summary>
            public int Owe(string id, double copies)
            {
                int n = (int)Math.Floor(copies);
                var baseId = _gd.BaseIdOf(id);
                if (n <= 0 || Cap(baseId) == null) return 0;
                _debt.TryGetValue(baseId, out var cur);
                _debt[baseId] = cur + n;
                return n;
            }

            /// <summary>偿还最多 `copies` 份欠账；返回真的还掉的份数。</summary>
            public int Repay(string id, double copies)
            {
                int n = (int)Math.Floor(copies);
                var baseId = _gd.BaseIdOf(id);
                if (baseId == null) return 0;
                int cur = _debt.TryGetValue(baseId, out var c) ? c : 0;
                if (n <= 0 || cur <= 0) return 0;
                int k = Math.Min(cur, n);
                if (cur == k) _debt.Remove(baseId);
                else _debt[baseId] = cur - k;
                return k;
            }

            /// <summary>库存只筛资格、不改概率：在可拿的装备里按（可选）权重抽一件。</summary>
            public string Pick(Rng rng, IEnumerable<string> ids, Dictionary<string, double> weights = null)
            {
                var list = new List<string>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var id in ids ?? Enumerable.Empty<string>())
                    if (id != null && seen.Add(id) && CanGain(id)) list.Add(id);
                var pairs = list.Select(id => new KeyValuePair<string, double>(id,
                    weights != null && weights.TryGetValue(id, out var w) ? Math.Max(0, w) : 1)).ToList();
                double total = pairs.Sum(p => Math.Max(0, p.Value));
                if (!(total > 0)) return null;
                double r = rng.Next() * total;
                foreach (var p in pairs) { r -= Math.Max(0, p.Value); if (r < 0) return p.Key; }
                return pairs.Count > 0 ? pairs[pairs.Count - 1].Key : null;
            }
        }
    }
}
