// Stronghold.Sim / Match/MatchBot.cs
//
// 逐行移植自原工程 server/match/bot.js 的纯函数：
//   * `botPickBand(m, ps)`——AI 席位在策略起草里挑哪条策略（第 600 批）；
//   * 暴露模型（第 604 批）：`rangeTiles` / `rangeRec` / `airflowAtkMul` / `effDps`（含 dpsOf / dpsVs）。
// 其余 bot.js（战场路线模型 / 布局规划 / 备战动作，110 KB）另批移植。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>`botPickBand` 要读的一局。</summary>
    public interface IMatchBotPickHost
    {
        IMatchGameData Gd { get; }
        bool IsSolo { get; }
        /// <summary>`m.difficulty`（0.4 botBandWeights 的 `bandStrength` 只在 ABYSS 生效）。</summary>
        string Difficulty { get; }
        /// <summary>`m.order`（`departedWeight` 看别的座位拿了哪条策略）。</summary>
        IEnumerable<MatchPlayerState> OrderPlayers { get; }
        /// <summary>`m.draft.picks[playerId] != null`（`teamMedicBoost` 只在还没起草时生效）。</summary>
        bool BandPicked(string playerId);
        List<MatchPlayerState> AlivePlayers();
        /// <summary>`m.rngBots()`（0..1）。</summary>
        double RngBots();
        /// <summary>`m.bondPlayable(id)`（规程下被抽灰的核心盟约不可用）。</summary>
        bool BondPlayable(string bondId) => true;
        /// <summary>`m.bandTaken(id, playerId)`（其他座位是否已选这条策略）。</summary>
        bool BandTaken(string bandId, string playerId) => false;
        /// <summary>`poolFor(m, ps).entries` 的 id → copies left（`bondReach` 用）。</summary>
        IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps)
            => Array.Empty<KeyValuePair<string, int>>();
    }

    /// <summary>战场模型里的一条路线（`fieldModel().routes[i]`）。</summary>
    public sealed class MatchBotRoute
    {
        public double n;
        public bool fly;
        public List<string> tiles = new List<string>();
        public double tileTime;
        public double hp;
        public double dwell;
        /// <summary>`rt.lead`（§37.74：这是首领自己走的那条路线）。</summary>
        public bool lead;
    }

    /// <summary>`fieldModel(...).lead`（§37.61 自缚首领的身体 / §37.64 十字打击范围）。</summary>
    public sealed class BotLead
    {
        public HashSet<string> tiles;
        public HashSet<string> strike;
    }

    /// <summary>`fieldModel().armor[i]`：这一回合敌人的 DEF / RES 及按血量加权的份额。</summary>
    public sealed class MatchBotArmor
    {
        public double def, res, w;
    }

    /// <summary>`fieldModel(m, ps)` 的返回值（本批只用其中暴露模型读得到的几项）。</summary>
    public sealed class MatchBotModel
    {
        public List<MatchBotRoute> routes = new List<MatchBotRoute>();
        public Dictionary<string, List<int[]>> index = new Dictionary<string, List<int[]>>(StringComparer.Ordinal);
        public Dictionary<string, (double flow, double prog)> ground =
            new Dictionary<string, (double, double)>(StringComparer.Ordinal);
        public double flyTotal;
        public Dictionary<string, (string dir, Dictionary<string, object> bb)> airflow =
            new Dictionary<string, (string, Dictionary<string, object>)>(StringComparer.Ordinal);
        public List<MatchBotArmor> armor = new List<MatchBotArmor>();
        public Dictionary<string, double> dps = new Dictionary<string, double>(StringComparer.Ordinal);
        /// <summary>§37.61 / §37.64：自缚首领的身体格与十字打击范围（身体模型才有）。</summary>
        public BotLead lead;
    }

    /// <summary>`bossGroupOf(ps)` 的结果：这一组的首领波次与半场。</summary>
    public sealed class MatchBotBossWave
    {
        public MatchWaves.WaveBuild wave;
        public string side;
    }

    /// <summary>`ps._botFocus`：这一回合围着哪些盟约建（`focus` / `second`，key 是缓存键）。</summary>
    public sealed class BotBondPlan
    {
        public string key;
        public string focus;
        public string second;
    }

    /// <summary>
    /// `ps._botSelf`（0.4 §37.75）：机器人每回合自报的核心盟约计划。aiPlan 的 `advisorPlan` 在外部 AI 缺席时
    /// 用它当计划，让 legacy 采购 / 布阵 / 出售也吃到计划权重。
    /// </summary>
    public sealed class BotSelfPlan
    {
        public int round;
        public Dictionary<string, object> plan;
        /// <summary>合并缓存：`own.from` / `own.merged`（与外部计划合并时用）。</summary>
        public Dictionary<string, object> from;
        public Dictionary<string, object> merged;
    }

    /// <summary>`ownedBonds(m, ps)`：按基础干员去重的持有盟约计数与已持有的基础 id。</summary>
    public sealed class BotOwned
    {
        public Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
        public HashSet<string> bases = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>`ownedBonds` 的 `ps`（bondValue 的调和特例读它）。</summary>
        public MatchPlayerState ps;
    }

    /// <summary>`bondPoolStats`：每个盟约还能摸到的成员数与总存量。</summary>
    public sealed class BotPoolStats
    {
        public Dictionary<string, int> reach = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> supply = new Dictionary<string, int>(StringComparer.Ordinal);
    }

    /// <summary>`bondPlan` 要读的一局。</summary>
    public interface IMatchBotBondHost
    {
        IMatchGameData Gd { get; }
        int Round { get; }
        List<MatchPlayerState> AlivePlayers();
        /// <summary>`poolFor(m, ps).entries` 的 id → copies left（AI 只读存量）。</summary>
        IEnumerable<KeyValuePair<string, int>> PoolLefts(MatchPlayerState ps);
        /// <summary>`m.isSolo` / `m.difficulty`（0.4 `pagerEligible` 的判据）。</summary>
        bool IsSolo => false;
        string Difficulty => "NORMAL";
        /// <summary>`m.bondPlayable(id)`（规程下被抽灰的核心盟约不可用）。</summary>
        bool BondPlayable(string bondId) => true;
        /// <summary>`m.disabledBonds`（本局抽灰的盟约）。</summary>
        HashSet<string> DisabledBonds => new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>`traitsOf` 的计数（每回合 / 获得时 / 经济）。</summary>
    public sealed class BotTraits
    {
        public int recurring, gain, econ;
    }

    /// <summary>`roles(m, ps)`：拥有的阻挡 / 对空 / 治疗数。</summary>
    public sealed class BotRoles
    {
        public int blockers, antiAir, healers, total;
    }

    /// <summary>`context(m, ps)` 的读数（买 / 卖 / 排序共用）。</summary>
    public sealed class BotBuyContext
    {
        public MatchPlayerState ps;
        public BotOwned owned;
        public string focus, second;
        public HashSet<string> keep = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, int> copies = new Dictionary<string, int>(StringComparer.Ordinal);
        public int pairs;
        public BotRoles roles;
        public double fly;
        public MatchBotModel model;
        /// <summary>`teammateBonds(m, ps)`：队友需要的盟约（共享干员的软让位罚分用）。</summary>
        public HashSet<string> mateBonds;
        /// <summary>`ctx.faDps`（0.4 §37.62：最终攻势的伤害阵容权重；默认 0）。</summary>
        public double faDps;
        /// <summary>`ctx.coopDps`（0.4 §37.63：合作局备选阵容的伤害权重；默认 0）。</summary>
        public double coopDps;
        /// <summary>`context(m, ps, policy)` 带上的经济策略（默认 null = legacy）。</summary>
        public IBotPolicy policy;
    }

    /// <summary>`unitOf`：一个上场单位的暴露模型读数。</summary>
    public sealed class BotUnit
    {
        public Dictionary<string, object> rec;
        public string key;
        public string dir;
        /// <summary>`u.uid` / `u.kind`（布阵候选的同一性判定）。</summary>
        public double uid;
        public string kind;
        public double dps;
        public double atkMul;
        public bool air;
        public bool ground;
        public double block;
        public bool heal;
        public HashSet<string> cover = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>`u.vs`（对这只悬赏敌人的 DPS）。</summary>
        public double vs;
    }

    /// <summary>`buyScoreOf` 要读的一局（盟约 + 战场 + 池的 `has` + 特质缓存）。</summary>
    public interface IMatchBotBuyHost : IMatchBotBondHost, IMatchBotFieldHost
    {
        new IMatchGameData Gd { get; }
        new int Round { get; }
        /// <summary>`m._botTraits`（每局的特质计数缓存）。</summary>
        Dictionary<string, BotTraits> TraitsCache { get; }
        /// <summary>`poolFor(m, ps).has(baseId)`。</summary>
        bool PoolHas(MatchPlayerState ps, string baseId);
    }

    /// <summary>`refreshValue` 要读的一局（买分 + 本局池的 `left` / `tier`）。</summary>
    public interface IMatchBotRefreshHost : IMatchBotBuyHost
    {
        /// <summary>`poolFor(m, ps).entries`（按商店可摸到的阶级过滤前）。</summary>
        IEnumerable<KeyValuePair<string, (int left, int tier)>> PoolEntries(MatchPlayerState ps);
    }

    /// <summary>`botPickCard` 要读的一局（买分 + 元处理器注册表 + 机器人抽签）。</summary>
    public interface IMatchBotCardHost : IMatchBotBuyHost
    {
        /// <summary>`m.isSolo`（0.4：多人悬赏按敌人血量取最轻的一张）。</summary>
        bool IsSolo => false;
        /// <summary>`m.registry.has('item:…')`。</summary>
        bool RegistryHas(string id);
        /// <summary>`m.rngBots()`（0..1）。</summary>
        double RngBots();
    }

    /// <summary>`fieldModel(m, ps)` 要读的一局。</summary>
    public interface IMatchBotFieldHost
    {
        IMatchGameData Gd { get; }
        /// <summary>`m.wave`（普通回合的出怪表；首领回合为 null）。</summary>
        MatchWaves.WaveBuild Wave { get; }
        /// <summary>`m.stage`（原始地图记录）。</summary>
        Dictionary<string, object> Stage { get; }
        int Round { get; }
        string StageId { get; }
        /// <summary>`m._botPath`（按回合缓存）。</summary>
        MatchBotModel CachedPath { get; set; }
        /// <summary>`m._botPath.key`（缓存键）。</summary>
        string CachedPathKey { get; set; }
        /// <summary>`m._botPathBody`（§37.61 身体模型的缓存槽；没有缓存时为 null）。</summary>
        MatchBotModel CachedPathBody { get => null; set { } }
        /// <summary>`m._botPathBody.key`。</summary>
        string CachedPathBodyKey { get => null; set { } }
        /// <summary>`m.bossGroupOf(ps)`（没有为 null）。</summary>
        MatchBotBossWave BossGroupOf(MatchPlayerState ps);
        /// <summary>`m.deployFieldOf(ps)`。</summary>
        string DeployFieldOf(MatchPlayerState ps);
        /// <summary>`stageRoutesOf(gd, m.stageId)`（地图没自绘路线为 null）。</summary>
        List<object> StageRoutes { get; }
    }

    public static partial class MatchBot
    {
        /// <summary>活着的队友的开局策略对同一盟约的软保留（权重降到四分之一）。</summary>
        public const double SOFT_BAND_RESERVE = 0.25;
        /// <summary>鸭爵「神秘顾客」等会拖累队友的策略，有队友在世时只留十分之一权重（0.4 `MATE_BURDEN`）。</summary>
        public const double MATE_BURDEN = 0.1;
        const string TEAM_MEDIC = "band_amedic";
        const string TEAM_ANCHOR = "band_sarkazb";
        /// <summary>0.4 `TEAM_MEDIC_BOOST`：队友已有歌利亚（或版本无歌利亚）时，AI 座位优先拿外勤医疗。</summary>
        const double TEAM_MEDIC_BOOST = 1000;

        /// <summary>0.4 `BAND_STRENGTH`：终极难度的机器人各策略完成率（%）。</summary>
        static readonly Dictionary<string, double> BAND_STRENGTH = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["band_amiya"] = 51.8, ["band_bldsk"] = 51.2, ["band_sciurus"] = 48.1, ["band_quintus"] = 47.7,
            ["band_ermengard"] = 47.2, ["band_qalaisa"] = 47.2, ["band_sarkazb"] = 47.1, ["band_mlyss"] = 46.5,
            ["band_cannot"] = 45.1, ["band_amedic"] = 44.6, ["band_ioleta"] = 43.0, ["band_harold"] = 42.9,
            ["band_chen"] = 42.3, ["band_makiri"] = 42.2, ["band_emperor"] = 41.6, ["band_dusk"] = 40.5,
            ["band_ducklord"] = 40.2, ["band_kirara"] = 39.9, ["band_yu"] = 39.9, ["band_jesica"] = 39.3,
            ["band_doberm"] = 39.2, ["band_orchid"] = 39.2, ["band_cathy"] = 38.8, ["band_chiave"] = 38.2,
            ["band_duyaoy"] = 35.8, ["band_mberry"] = 35.6, ["band_damaztic"] = 34.2, ["band_paganini"] = 33.8,
            ["band_humus"] = 32.0, ["band_malkie"] = 31.9, ["band_fang"] = 31.4, ["band_narant"] = 31.4,
            ["band_lisa"] = 31.3, ["band_pepe"] = 30.6, ["band_vodfox"] = 29.5, ["band_lmlee"] = 29.2,
            ["band_pith"] = 28.5, ["band_justin"] = 28.3, ["band_mlynar"] = 25.1, ["band_clementia"] = 18.6,
        };
        static readonly double BAND_STRENGTH_MEAN = BAND_STRENGTH.Values.Sum() / BAND_STRENGTH.Count;
        const double BAND_STRENGTH_SHRINK = 0.7;
        const double BAND_STRENGTH_POWER = 6;

        /// <summary>0.4 `bandStrength`：终极难度下按机器人实测强度调权（其它难度恒 1）。</summary>
        static double BandStrength(IMatchBotPickHost m, string id)
        {
            if (m.Difficulty != "ABYSS") return 1;
            double s = BAND_STRENGTH.TryGetValue(id, out var v) ? v : BAND_STRENGTH_MEAN;
            return Math.Pow((BAND_STRENGTH_MEAN + BAND_STRENGTH_SHRINK * (s - BAND_STRENGTH_MEAN)) / 50, BAND_STRENGTH_POWER);
        }

        /// <summary>0.4 `departedWeight`：起草前就离席的座位（无场地）只按团队性策略计权。</summary>
        static Func<string, double> DepartedWeight(IMatchBotPickHost m, MatchPlayerState ps, List<string> ids,
            Func<string, bool> inactive)
        {
            string Effect(string id) => KitShared.Get(m.Gd.Band(id), "effectRef") as string ?? id;
            bool medicFree = ids.Any(id => Effect(id) == TEAM_MEDIC && !inactive(id))
                && !(m.OrderPlayers ?? Enumerable.Empty<MatchPlayerState>())
                    .Any(p => !ReferenceEquals(p, ps) && !string.IsNullOrEmpty(p.bandId) && Effect(p.bandId) == TEAM_MEDIC);
            return id =>
            {
                if (inactive(id) || Effect(id) == TEAM_ANCHOR) return 0;
                return !medicFree || Effect(id) == TEAM_MEDIC ? 1 : 0;
            };
        }

        /// <summary>
        /// 0.4 `teamMedicBoost`：co-op 终极里，AI 座位在自己还没起草、队友尚无外勤医疗、且有人先拿了歌利亚时，
        /// 外勤医疗的权重 × 1000（歌利亚还没有时先拿歌利亚；有座位离席待起草时让给离席座位）。其它情形返回 1。
        /// </summary>
        static double TeamMedicBoost(IMatchBotPickHost m, MatchPlayerState ps, List<string> ids)
        {
            if (m.IsSolo || m.Difficulty != "ABYSS" || ps == null || m.BandPicked(ps.playerId)
                || !ids.Contains(TEAM_MEDIC)) return 1;
            var gd = m.Gd;
            string Effect(string id) => KitShared.Get(gd.Band(id), "effectRef") as string ?? id;
            var order = (m.OrderPlayers ?? Enumerable.Empty<MatchPlayerState>()).ToList();
            var others = order.Where(p => !ReferenceEquals(p, ps) && !string.IsNullOrEmpty(p.bandId)).ToList();
            if (order.Count < 2 || others.Any(p => Effect(p.bandId) == TEAM_MEDIC)) return 1;
            bool Departed(MatchPlayerState p) => !m.IsSolo && p != null && !p.alive;
            if (order.Any(p => !ReferenceEquals(p, ps) && Departed(p) && !m.BandPicked(p.playerId))) return 1;
            return !ids.Contains(TEAM_ANCHOR) || others.Any(p => Effect(p.bandId) == TEAM_ANCHOR)
                ? TEAM_MEDIC_BOOST : 1;
        }

        /// <summary>
        /// 0.4 `botBandWeights` + `botPickBand`：按开局生命加权（越结实越优先）、队友已占软保留、鸭爵类拖累减权、
        /// 终极按实测强度、离席座位按 departedWeight；一次调用一次抽签。
        /// §37.69：solo 终极的杰西卡席位改成强制杰西卡（同样抽一次签）。
        /// </summary>
        public static string PickBand(IMatchBotPickHost m, MatchPlayerState ps)
        {
            var gd = m.Gd;
            var ids = gd.BandIds();
            if (ids.Count == 0) return gd.DefaultBandId;
            bool LateFunds(string id)
                => (KitShared.Get(gd.Band(id), "desc") as string ?? "").Contains("暂存");
            bool BurdensMates(string id)
                => (KitShared.Get(gd.Band(id), "desc") as string ?? "").Contains("队友遭遇");
            var mates = ps != null
                ? (m.AlivePlayers() ?? new List<MatchPlayerState>()).Where(p => !ReferenceEquals(p, ps)).ToList()
                : new List<MatchPlayerState>();
            var reserved = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in mates)
                foreach (var b in gd.BandBondIds(p.bandId)) reserved.Add(b);
            bool Inactive(string id) => gd.BandBondIds(id).Any(b => gd.ModeInactiveBonds.Contains(b));
            // §37.69：杰西卡 → 谢拉格（solo 终极）。强制策略同样消耗一次抽签。
            var pager = PagerPick(m, ps, ids, Inactive);
            if (pager != null) { m.RngBots(); return pager; }
            bool departed = !m.IsSolo && ps != null && !ps.alive;
            var gone = departed ? DepartedWeight(m, ps, ids, Inactive) : null;
            double medic = TeamMedicBoost(m, ps, ids);
            int power = m.Difficulty == "ABYSS" ? 3 : 2;
            var pairs = new List<KeyValuePair<string, double>>();
            foreach (var id in ids)
            {
                if (gone != null)
                {
                    pairs.Add(new KeyValuePair<string, double>(id, gone(id)));
                    continue;
                }
                if (Inactive(id)) { pairs.Add(new KeyValuePair<string, double>(id, 0)); continue; }
                double w = Math.Max(1, Math.Pow(gd.StartLp(id) - 18, power))
                    * (m.IsSolo && LateFunds(id) ? 0.02 : 1)
                    * (mates.Count > 0 && BurdensMates(id) ? MATE_BURDEN : 1)
                    * BandStrength(m, id)
                    * (id == TEAM_MEDIC ? medic : 1);
                bool hit = gd.BandBondIds(id).Any(b => reserved.Contains(b));
                pairs.Add(new KeyValuePair<string, double>(id, hit ? w * SOFT_BAND_RESERVE : w));
            }
            double total = 0;
            foreach (var kv in pairs) total += kv.Value;
            double r = m.RngBots() * total;
            if (!(total > 0)) return gd.DefaultBandId;
            string last = null;
            foreach (var kv in pairs)
            {
                if (!(kv.Value > 0)) continue;
                last = kv.Key;
                r -= kv.Value;
                if (r < 0) return kv.Key;
            }
            return last;
        }

        // ---- §37.69 杰西卡 → 谢拉格（pagerPick / pagerSeat / bandMain） ----------------------------------------------

        const int BOT_MAX_LEVEL = 5;
        const string PAGER_BAND = "band_jesica";
        const string PAGER_BOND = "kjeragShip";

        /// <summary>`botBondUnavailable(m, id)`：模式禁用的盟约，或规程下被抽灰的核心盟约。</summary>
        static bool BondUnavailable(IMatchGameData gd, Func<string, bool> playable, string id)
            => gd.ModeInactiveBonds.Contains(id) || (gd.RegulationBondDraw && !playable(id));

        /// <summary>`topThreshold(gd, bond)`：盟约最后一档阈值（没有 = 无穷大）。</summary>
        static double TopThreshold(IMatchGameData gd, string bond)
        {
            var th = KitShared.Get(gd.Bond(bond), "thresholds") as List<object>;
            return th != null && th.Count > 0 ? Num(th[th.Count - 1], double.PositiveInfinity) : double.PositiveInfinity;
        }

        /// <summary>`bondReach`：已持有 + 池里还能摸到的（≤ BOT_MAX_LEVEL 的不同基础干员）。</summary>
        static int BondReach(IMatchGameData gd, MatchPlayerState ps, string bond,
            IEnumerable<KeyValuePair<string, int>> pool, BotOwned owned)
        {
            int n = owned != null && owned.counts.TryGetValue(bond, out var c) ? c : 0;
            foreach (var kv in pool ?? Enumerable.Empty<KeyValuePair<string, int>>())
            {
                if (!(kv.Value > 0)) continue;
                var chess = gd.Chess(kv.Key);
                if (chess == null) continue;
                if (Num(Get(chess, "tier"), 99) > BOT_MAX_LEVEL) continue;
                if (owned != null && owned.bases.Contains(gd.BaseIdOf(kv.Key))) continue;
                if ((KitShared.Get(chess, "bonds") as List<object> ?? new List<object>()).Contains(bond)) n++;
            }
            return n;
        }

        /// <summary>`pagerEligible(m, ps)`：solo 终极的 AI 杰西卡座位，且谢拉格没有被本局禁用。</summary>
        static bool PagerEligible(IMatchBotBondHost m, MatchPlayerState ps)
        {
            if (ps == null || !m.IsSolo || m.Difficulty != "ABYSS" || !ps.isBot || ps.autoplay || !(m.Round >= 1))
                return false;
            var gd = ps.gd ?? m.Gd;
            string effect = KitShared.Get(gd.Band(ps.bandId), "effectRef") as string ?? ps.bandId;
            return effect == PAGER_BAND && !BondUnavailable(m.Gd, m.BondPlayable, PAGER_BOND);
        }

        /// <summary>`pagerSeat(m, ps)`：这个杰西卡座位从 R1 起把谢拉格当主盟约（计划点了别的主盟约时为 false）。</summary>
        static bool PagerSeat(IMatchBotBondHost m, MatchPlayerState ps)
        {
            if (!PagerEligible(m, ps)) return false;
            string main = AiPlan.PlanMainFor(m.Round, ps, m.Gd, m.BondPlayable);
            if (main != null && main != PAGER_BOND) return false;
            return PagerSeatPeek(m, ps);
        }

        /// <summary>`pagerSeatPeek(m, ps)`：不看计划的杰西卡座位读数（`botIntent` 用）。</summary>
        static bool PagerSeatPeek(IMatchBotBondHost m, MatchPlayerState ps)
        {
            if (!PagerEligible(m, ps)) return false;
            if (ps.BotPager == null)
                ps.BotPager = BondReach(ps.gd ?? m.Gd, ps, PAGER_BOND, m.PoolLefts(ps), OwnedBonds(m, ps))
                    >= TopThreshold(ps.gd ?? m.Gd, PAGER_BOND);
            return ps.BotPager == true;
        }

        /// <summary>`pagerPick(m, ps, ids, inactive)`：solo 终极的 AI 席位该强制抽哪条策略（null = 按权重）。</summary>
        static string PagerPick(IMatchBotPickHost m, MatchPlayerState ps, List<string> ids, Func<string, bool> inactive)
        {
            if (!m.IsSolo || m.Difficulty != "ABYSS" || ps == null || !ps.isBot || ps.autoplay) return null;
            var gd = ps.gd ?? m.Gd;
            if (BondUnavailable(gd, m.BondPlayable, PAGER_BOND)) return null;
            string id = ids.FirstOrDefault(b =>
                (KitShared.Get(gd.Band(b), "effectRef") as string ?? b) == PAGER_BAND && !inactive(b));
            return id != null && BondReach(gd, ps, PAGER_BOND, m.PoolLefts(ps), null) >= TopThreshold(gd, PAGER_BOND)
                ? id : null;
        }

        /// <summary>`botBandWeights(m, ps).forced` 的 C# 面（对拍用）：pager 强制的策略，null = 按权重。</summary>
        public static string ForcedBand(IMatchBotPickHost m, MatchPlayerState ps)
        {
            var gd = m.Gd;
            bool Inactive(string id) => gd.BandBondIds(id).Any(b => gd.ModeInactiveBonds.Contains(b));
            return PagerPick(m, ps, gd.BandIds(), Inactive);
        }

        /// <summary>`bandMain(m, ps)`：这条策略自带的职业队核心盟约；杰西卡座位补上谢拉格。</summary>
        public static string BandMain(IMatchBotBondHost m, MatchPlayerState ps)
        {
            var gd = ps?.gd ?? m.Gd;
            if (ps != null)
            {
                foreach (var id in gd.BandBondIds(ps.bandId))
                    if (Truthy(Get(gd.Bond(id), "isCore")) && !BondUnavailable(gd, m.BondPlayable, id))
                        return id;
            }
            return PagerSeat(m, ps) ? PAGER_BOND : null;
        }

        // ---- 盟约计划（bot.js 311–411） -----------------------------------------------------------------------------

        /// <summary>持有的盟约（按基础干员去重：棋盘 + 手牌 + 临时区）。</summary>
        public static BotOwned OwnedBonds(IMatchBotBondHost m, MatchPlayerState ps, double? excludeUid = null)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in ps.AllChess())
            {
                if (excludeUid != null && Num(Get(p, "uid"), double.NaN) == excludeUid.Value) continue;
                string id = Get(p, "id") as string;
                string baseId = m.Gd.BaseIdOf(id);
                if (baseId == null || !seen.Add(baseId)) continue;
                var c = m.Gd.Chess(id);
                foreach (var bo in Get(c, "bonds") as List<object> ?? new List<object>())
                {
                    if (!(bo is string b)) continue;
                    counts[b] = (counts.TryGetValue(b, out var n) ? n : 0) + 1;
                }
            }
            return new BotOwned { counts = counts, bases = seen, ps = ps };
        }

        /// <summary>队友的主核心盟约（公开盟约条上成员最多、至少 2 的那个）。</summary>
        public static string MainCoreBond(IMatchBotBondHost m, MatchPlayerState p)
        {
            string top = null;
            int topN = 1;
            foreach (var id in m.Gd.BondIds)
            {
                var b = Get(p.bonds, id) as Dictionary<string, object>;
                int n = (int)Num(Get(b, "count"));
                if (n > topN && Truthy(Get(m.Gd.Bond(id), "isCore"))) { topN = n; top = id; }
            }
            return top;
        }

        /// <summary>每个盟约还能摸到的成员数（≤ 商店等级 + 1）与总存量。</summary>
        public static BotPoolStats BondPoolStats(IMatchBotBondHost m, MatchPlayerState ps, BotOwned owned)
        {
            var reach = new Dictionary<string, int>(StringComparer.Ordinal);
            var supply = new Dictionary<string, int>(StringComparer.Ordinal);
            int maxTier = (int)Math.Min(6, Num(Get(ps.shop, "level")) + 1);
            foreach (var kv in m.PoolLefts(ps) ?? Enumerable.Empty<KeyValuePair<string, int>>())
            {
                if (!(kv.Value > 0)) continue;
                var c = m.Gd.Chess(kv.Key);
                var bonds = Get(c, "bonds") as List<object>;
                if (c == null || bonds == null) continue;
                bool reachable = Num(Get(c, "tier")) <= maxTier && !owned.bases.Contains(m.Gd.BaseIdOf(kv.Key));
                foreach (var bo in bonds)
                {
                    if (!(bo is string b)) continue;
                    supply[b] = (supply.TryGetValue(b, out var s) ? s : 0) + kv.Value;
                    if (reachable) reach[b] = (reach.TryGetValue(b, out var r) ? r : 0) + 1;
                }
            }
            return new BotPoolStats { reach = reach, supply = supply };
        }

        /// <summary>0.4 `CORE_LOCK`：已建立的（≥3 成员）上回合 focus 更难被队友的公开主盟约抢走。</summary>
        const double CORE_LOCK = 16;
        /// <summary>0.4 `CORE_MEMBER`：在通往顶层阈值路上每多一名 focus 成员的价值。</summary>
        const double CORE_MEMBER = 10;
        /// <summary>0.4 `CORE_HIT`：一次刷新可能刷出 focus 成员时的期望价值权重。</summary>
        const double CORE_HIT = 20;
        /// <summary>0.4 `FOCUS_PRIOR`：单人对局里按实测给出的核心盟约先验权重。</summary>
        static readonly Dictionary<string, double> FOCUS_PRIOR = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["sargonShip"] = 7, ["kjeragShip"] = 5, ["lateranoShip"] = 0.8, ["victoriaShip"] = 0.6,
            ["kazimierzShip"] = -1.2, ["egirShip"] = -3, ["siracusaShip"] = -3.4, ["yanShip"] = -6,
        };

        /// <summary>
        /// `teammateBonds(m, ps)`：活着的队友需要、自己不需要的盟约（各自开局策略 + 公开主核心盟约），排掉本局禁用。
        /// </summary>
        public static HashSet<string> TeammateBonds(IMatchBotBondHost m, MatchPlayerState ps)
        {
            var outp = new HashSet<string>(StringComparer.Ordinal);
            if (ps == null) return outp;
            var gd = ps.gd ?? m.Gd;
            var own = new HashSet<string>(gd.BandBondIds(ps.bandId), StringComparer.Ordinal);
            foreach (var p in m.AlivePlayers())
            {
                if (ReferenceEquals(p, ps)) continue;
                var ids = gd.BandBondIds(p.bandId).ToList();
                ids.Add(MainCoreBond(m, p));
                foreach (var id in ids)
                    if (id != null && !own.Contains(id) && !BondUnavailable(gd, m.BondPlayable, id)) outp.Add(id);
            }
            return outp;
        }

        /// <summary>
        /// 这一回合围着哪些盟约建：`focus` = 拥有成员 × 10 + 可摸到（≤4）+ 已存层数（≤6）+ 上回合 focus（CORE_LOCK / 6）
        /// − 队友已在建（30）+ 存量（≤0.9）+ 单人先验最大的核心盟约；计划 / 职业队点名的核心主盟约直接决定 focus。
        /// </summary>
        public static BotBondPlan BondPlan(IMatchBotBondHost m, MatchPlayerState ps, BotOwned owned = null)
        {
            owned = owned ?? OwnedBonds(m, ps);
            var mateSet = TeammateBonds(m, ps);
            string reservations = string.Join(",", mateSet.OrderBy(x => x, StringComparer.Ordinal));
            // §37.35 / §37.69：计划或策略自带的职业队主盟约（杰西卡座位是谢拉格）直接决定 focus。
            string main = AiPlan.PlanMainFor(m.Round, ps, m.Gd, m.BondPlayable) ?? BandMain(m, ps);
            string key = m.Round + "|" + (int)Num(Get(ps.shop, "level")) + "|"
                + string.Join(",", owned.counts.Select(kv => kv.Key + kv.Value)) + "|" + reservations
                + "|" + (main ?? "null");
            if (ps.BotFocus != null && ps.BotFocus.key == key) return ps.BotFocus;
            string focus = FocusBond(m, ps, owned, mateSet, BondPoolStats(m, ps, owned));
            if (main != null) focus = main;
            string second = SecondBond(m, owned, focus);
            if (focus != null) ps.BotFocusId = focus;
            ps.BotFocus = new BotBondPlan { key = key, focus = focus, second = second };
            return ps.BotFocus;
        }

        /// <summary>
        /// `focusBond(m, ps, owned, mates, pool)`：拥有成员最多的核心盟约；`pool == null` 时不看共享池的可摸到 / 存量
        /// （`botIntent` 的公开读数）。
        /// </summary>
        static string FocusBond(IMatchBotBondHost m, MatchPlayerState ps, BotOwned owned,
            HashSet<string> mates, BotPoolStats pool)
        {
            string prev = ps.BotFocusId;
            string focus = null;
            double bestS = 0;
            foreach (var id in m.Gd.BondIds)
            {
                var b = m.Gd.Bond(id);
                if (b == null || !Truthy(Get(b, "isCore")) || BondUnavailable(m.Gd, m.BondPlayable, id)) continue;
                int k = owned.counts.TryGetValue(id, out var kv) ? kv : 0;
                if (k == 0) continue;
                double s = k * 10
                    + (pool != null ? Math.Min(4, pool.reach.TryGetValue(id, out var r) ? r : 0) : 0)
                    + Math.Min(6, (ps.layers.TryGetValue(id, out var lv) ? lv : 0) / 10.0)
                    + (id == prev ? (k >= 3 ? CORE_LOCK : 6) : 0)
                    - (mates.Contains(id) ? 30 : 0)
                    + (pool != null ? Math.Min(0.9, (pool.supply.TryGetValue(id, out var sp) ? sp : 0) / 100.0) : 0)
                    + (m.IsSolo ? (FOCUS_PRIOR.TryGetValue(id, out var prior) ? prior : 0) : 0);
                if (s > bestS) { bestS = s; focus = id; }
            }
            return focus;
        }

        /// <summary>`secondBond(m, owned, focus)`：另一个拥有成员最多、下一档够得着的盟约。</summary>
        static string SecondBond(IMatchBotBondHost m, BotOwned owned, string focus)
        {
            string second = null;
            double bestK = 0;
            foreach (var id in m.Gd.BondIds)
            {
                if (id == focus || BondUnavailable(m.Gd, m.BondPlayable, id)) continue;
                var b = m.Gd.Bond(id);
                if (b == null || (Get(b, "thresholdTemplate") as string) == "count_threshold_downward"
                    || !(Get(b, "thresholds") is List<object> thresholds) || thresholds.Count == 0) continue;
                int k = owned.counts.TryGetValue(id, out var kv) ? kv : 0;
                if (k == 0) continue;
                double? next = null;
                foreach (var t in thresholds)
                {
                    double tv = Num(t, double.NaN);
                    if (!double.IsNaN(tv) && tv > k) { next = tv; break; }
                }
                double s = k * 10 + (next.HasValue && next.Value - k <= 1 ? 5 : 0)
                    + (Truthy(Get(b, "isCore")) ? 0 : 2);
                if (s > bestK) { bestK = s; second = id; }
            }
            return second;
        }

        /// <summary>
        /// `botIntent(m, ps, 'prep')`（0.4 §37.71）：机器人自报的 focus / second / 目标等级 / 杰西卡路线。
        /// `selfPlan` 取它的 focus 作为本回合计划。
        /// </summary>
        public static Dictionary<string, object> BotIntentPrep(IMatchBotBondHost m, MatchPlayerState ps)
        {
            var owned = OwnedBonds(m, ps);
            bool pager = PagerSeatPeek(m, ps);
            string main = BandMain(m, ps) ?? (pager ? PAGER_BOND : null);
            string focus = main ?? FocusBond(m, ps, owned, TeammateBonds(m, ps), null);
            int r = Math.Max(0, m.Round);
            double levelTarget = Math.Min(LEVEL_TARGET[Math.Min(LEVEL_TARGET.Length - 1, r)], BOT_MAX_LEVEL);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["focus"] = focus,
                ["second"] = SecondBond(m, owned, focus),
                ["levelTarget"] = levelTarget,
                ["route"] = pager ? "pager" : null,
            };
        }

        /// <summary>
        /// `selfPlan(m, ps)`（0.4 §37.75）：机器人（非托管）在备战开始时把本回合 focus 写进 `ps._botSelf`，
        /// 让 aiPlan / aiEconomy 的计划权重与保护在 legacy 采购路径上也生效。
        /// </summary>
        public static void SelfPlan(IMatchBotBondHost m, MatchPlayerState ps)
        {
            ps.BotSelf = null;
            if (!ps.isBot || ps.autoplay) return;
            string focus = BotIntentPrep(m, ps)["focus"] as string;
            if (focus == null) return;
            ps.BotSelf = new BotSelfPlan
            {
                round = m.Round,
                plan = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bonds"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["id"] = focus, ["priority"] = 5.0,
                        },
                    },
                },
            };
        }

        // ---- 买分（bot.js 111–515 / 1300–1319） ----------------------------------------------------------------------

        const double ARMOR_WEIGHT = 10;
        /// <summary>玩家自选槽位的干员买分加成（AI 托管；0.2.0）。</summary>
        public const double DIY_PIECE_BONUS = 12;
        /// <summary>刷新买到合成最后一份的价值（精锐 + 合成的免费下一阶）。</summary>
        public const double MERGE_HIT = 36;
        /// <summary>刷新买到 keeper 那对新对子的价值。</summary>
        public const double PAIR_HIT = 8;
        const int MAX_PAIRS = 4;
        static readonly double[] TIER_POWER = { 0, 10, 12.5, 15, 18, 21.5, 25 };
        static readonly HashSet<string> RECURRING_TRAIT_EVENTS = new HashSet<string>(StringComparer.Ordinal)
        { "SERVER_PREP_START", "SERVER_PREP_FIN", "SERVER_REFRESH_SHOP" };
        static readonly Regex LAYER_TRAIT_RE = new Regex("BOND|LAYER");
        static readonly Regex ECON_TRAIT_RE = new Regex("GOLD|REFRESH|COIN");

        static double MergeNeed(IMatchBotBondHost m, string baseId)
        {
            double n = m.Gd.MergeCount(baseId);
            return n > 0 ? n : 3;
        }

        static List<object> ThresholdsOf(Dictionary<string, object> bond)
        {
            if (Get(bond, "thresholds") is List<object> th && th.Count > 0) return th;
            return new List<object> { Or(Get(bond, "activeCount"), 2) };
        }

        /// <summary>值得合成的底（上场干员、focus / second 的成员、阶级 ≥ 商店等级 − 1）。</summary>
        public static HashSet<string> KeeperBases(IMatchBotBondHost m, MatchPlayerState ps, BotBondPlan plan)
        {
            var outp = new HashSet<string>(StringComparer.Ordinal);
            // §37.71：计划 keep 的精确 id（普通形态）也算 keeper
            foreach (var raw in KitShared.Get(AiPlan.AdvisorPlan(m.Round, ps, null), "keep") as List<object>
                ?? new List<object>())
                if (raw is string kid && !m.Gd.IsGolden(kid)) outp.Add(kid);
            foreach (var p in ps.board.Values)
                if (Equals(Get(p, "kind"), "chess")) outp.Add(m.Gd.BaseIdOf(Get(p, "id") as string));
            double shopLevel = Num(Get(ps.shop, "level"));
            foreach (var p in ps.AllChess())
            {
                var c = m.Gd.Chess(Get(p, "id") as string);
                if (c == null) continue;
                var bonds = Get(c, "bonds") as List<object> ?? new List<object>();
                bool hit = (plan.focus != null && bonds.Contains(plan.focus))
                    || (plan.second != null && bonds.Contains(plan.second))
                    || Num(Get(c, "tier")) >= shopLevel - 1;
                if (hit) outp.Add(m.Gd.BaseIdOf(Get(p, "id") as string));
            }
            return outp;
        }

        /// <summary>拥有的干员的角色普查。</summary>
        public static BotRoles Roles(IMatchBotBondHost m, MatchPlayerState ps)
        {
            var r = new BotRoles();
            foreach (var p in ps.AllChess())
            {
                var c = m.Gd.Chess(Get(p, "id") as string);
                if (c == null) continue;
                r.total++;
                if (IsBlocker(c)) r.blockers++;
                if (HitsFly(c)) r.antiAir++;
                if (IsHealer(c)) r.healers++;
            }
            return r;
        }

        /// <summary>把 `c` 加进已拥有集后的盟约价值（`owned.counts` 不含它）。</summary>
        public static double BondValue(IMatchBotBondHost m, Dictionary<string, object> c, BotOwned owned,
            string focus, string second = null)
        {
            double v = 0;
            bool committed = focus != null
                && (owned.counts.TryGetValue(focus, out var fc) ? fc : 0) >= 3;
            foreach (var bo in Get(c, "bonds") as List<object> ?? new List<object>())
            {
                if (!(bo is string b)) continue;
                var bond = m.Gd.Bond(b);
                if (bond == null || m.Gd.ModeInactiveBonds.Contains(b)) continue;
                int n = owned.counts.TryGetValue(b, out var k) ? k : 0;
                var th = ThresholdsOf(bond);
                double w = Truthy(Get(bond, "isCore")) ? 1.4 : 1;
                v += (2 + n * 2) * w;
                bool hits = th.Any(t => Num(t, double.NaN) == n + 1);
                if (hits) v += 10 * w;
                else if (th.Any(t =>
                {
                    double tv = Num(t, double.NaN);
                    return !double.IsNaN(tv) && tv > n + 1 && tv - (n + 1) <= 1;
                })) v += 3 * w;
                if ((Get(bond, "thresholdTemplate") as string) == "count_threshold_downward")
                    v -= n > 0 ? 12 : 0; // 独行：第二个成员就破了
                if (b == focus)
                    v += 10 + (Truthy(Get(bond, "isCore")) && n >= 2 && n < Num(th[th.Count - 1]) ? CORE_MEMBER : 0);
                else if (b == second) v += 4;
                else if (committed && Truthy(Get(bond, "isCore")) && !hits) v -= 4;
            }
            return v;
        }

        /// <summary>干员记录的强度（阶级权重 + 精锐 ×1.9）。</summary>
        public static double Power(Dictionary<string, object> c)
        {
            if (c == null) return 0;
            double tier = Math.Max(1, Math.Min(6, Num(Get(c, "tier"), 1)));
            double p = TIER_POWER[(int)tier];
            return Truthy(Get(c, "isGolden")) ? p * 1.9 : p;
        }

        /// <summary>特质普查（每回合 / 获得时的层数特质与经济特质），按干员缓存到这一局。</summary>
        public static BotTraits TraitsOf(IMatchBotBuyHost m, Dictionary<string, object> c)
        {
            string key = (Get(c, "chessId") as string) ?? "(null)";
            if (m.TraitsCache.TryGetValue(key, out var cached)) return cached;
            var t = new BotTraits();
            foreach (var gid in Get(c, "garrisonIds") as List<object> ?? new List<object>())
            {
                var g = m.Gd.Garrison(gid as string);
                string effectKey = Get(g, "effectKey") as string;
                if (g == null || effectKey == null) continue;
                string eventType = Get(g, "eventType") as string;
                if (LAYER_TRAIT_RE.IsMatch(effectKey) && RECURRING_TRAIT_EVENTS.Contains(eventType ?? "")) t.recurring++;
                else if (LAYER_TRAIT_RE.IsMatch(effectKey) && eventType == "SERVER_GAIN") t.gain++;
                else if (ECON_TRAIT_RE.IsMatch(effectKey) && eventType != "IN_BATTLE") t.econ++;
            }
            m.TraitsCache[key] = t;
            return t;
        }

        /// <summary>普通副本的持有数（按基础干员；精锐不算）。</summary>
        public static Dictionary<string, int> CopyCounts(IMatchGameData gd, MatchPlayerState ps)
        {
            var outp = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var p in ps.AllChess())
            {
                string id = Get(p, "id") as string;
                if (gd.IsGolden(id)) continue;
                string b = gd.BaseIdOf(id);
                if (b == null) continue;
                outp[b] = (outp.TryGetValue(b, out var n) ? n : 0) + 1;
            }
            return outp;
        }

        /// <summary>`context(m, ps, policy)`：盟约计划、可合成底、副本数、对数、角色、飞行总量与战场模型。</summary>
        public static BotBuyContext BuyContext(IMatchBotBuyHost m, MatchPlayerState ps, IBotPolicy policy = null)
        {
            var owned = OwnedBonds(m, ps);
            var model = Field(m, ps);
            var plan = BondPlan(m, ps, owned);
            var copies = CopyCounts(m.Gd, ps);
            int pairs = 0;
            foreach (var kv in copies) if (kv.Value + 1 >= MergeNeed(m, kv.Key)) pairs++;
            var keep = KeeperBases(m, ps, plan);
            if (policy != null)
                foreach (var p in ps.AllChess())
                    if (policy.Core(m, ps, KitShared.Get(p, "id") as string))
                        keep.Add(m.Gd.BaseIdOf(KitShared.Get(p, "id") as string));
            return new BotBuyContext
            {
                ps = ps, owned = owned, focus = plan.focus, second = plan.second,
                keep = keep, copies = copies, pairs = pairs,
                roles = Roles(m, ps), fly = model.flyTotal, model = model,
                mateBonds = TeammateBonds(m, ps), policy = policy,
            };
        }

        /// <summary>记录的 DPS 里有多少真的打穿这回合的护甲（无敌人 / 治疗为 1）。</summary>
        public static double ArmorFit(MatchBotModel model, Dictionary<string, object> rec)
        {
            double raw = DpsOf(rec);
            return raw > 0 ? EffDps(model, rec) / raw : 1;
        }

        /// <summary>商店 / 奖励里买一份这条干员的分数（0 = 不值得）。</summary>
        public static double BuyScoreOf(IMatchBotBuyHost m, MatchPlayerState ps, string id, IBotPolicy policy = null)
            => BuyScore(m, ps, id, BuyContext(m, ps, policy));

        static double BuyScore(IMatchBotBuyHost m, MatchPlayerState ps, string id, BotBuyContext ctx)
        {
            var gd = m.Gd;
            var c = gd.Chess(id);
            if (c == null) return 0;
            // 0.4：计划成员的加减分（legacy 无计划时恒 0）
            double s = Power(c) * 0.6 + AiPlan.PlanUnitWeight(m.Round, ps, id, true);
            var tr = TraitsOf(m, c);
            if (m.Round <= 11) s += tr.recurring * 3 + tr.gain * 2 + tr.econ * (m.Round <= 7 ? 2 : 0);
            // §37.36：层数引擎只在最终攻势之前有价值
            bool engine = m.Round < gd.BossRound && EngineFor(gd, c, ctx.focus);
            if (engine) s += ENGINE_BONUS;
            string baseId = gd.BaseIdOf(id);
            if (!Truthy(Get(c, "isGolden")))
            {
                int copies = ctx.copies.TryGetValue(baseId, out var n) ? n : 0;
                if (copies > 0)
                {
                    // 合成进度：精锐 + 合成的免费下一阶（MERGE_HIT）；新的一对只在这条能让板凳有余位时才拿
                    bool keep = ctx.keep.Contains(baseId);
                    if (copies + 1 >= MergeNeed(m, baseId)) s += keep ? 40 : 30;
                    else s += keep ? 14 : (ctx.pairs < MAX_PAIRS && Num(Get(c, "tier")) <= 3 ? 6 : 1);
                    // §37.37：精锐引擎在同一格翻倍层数，它的对子与合成更值钱
                    if (engine) s += copies + 1 >= MergeNeed(m, baseId) ? ENGINE_BONUS : ENGINE_BONUS / 2;
                }
            }
            if (!ctx.owned.bases.Contains(baseId))
                s += BondValue(m, c, ctx.owned, ctx.focus, ctx.second);
            // 角色需求
            if (IsBlocker(c) && ctx.roles.blockers < 2) s += 10;
            if (HitsFly(c) && ctx.fly > 0 && ctx.roles.antiAir < 2) s += 8;
            if (IsHealer(c))
                s += ctx.roles.healers == 0 && m.Round >= 3 ? 14
                    : ctx.roles.healers >= 2 ? -14
                    : ctx.roles.healers == 1 && m.Round >= 8 ? 4 : -3;
            if ((Get(c, "attackKind") as string) == "none" && !IsHealer(c)) s -= 4;
            if (ctx.model != null && !IsHealer(c)) s += ARMOR_WEIGHT * 0.6 * (ArmorFit(ctx.model, c) - 0.6);
            // 玩家自己的自选槽位（AI 托管）
            if (Truthy(Get(c, "diyFor"))) s += DIY_PIECE_BONUS;
            // [ASSUMED] 对共享干员的软让位：活着的队友需要这个盟约时 -18（5–6 阶）/ -12（1–4 阶）
            var bonds = Get(c, "bonds") as List<object> ?? new List<object>();
            if (!Truthy(Get(c, "isGolden")) && !Truthy(Get(c, "diyFor")) && m.PoolHas(ps, baseId)
                && ctx.mateBonds != null && bonds.Any(b => b is string bs && ctx.mateBonds.Contains(bs)))
                s -= Num(Get(c, "tier")) >= 5 ? 18 : 12;
            // 0.4：自定义策略的买分加成（legacy 无 policy ⇒ 不变）
            if (ctx.policy != null) s += ctx.policy.BuyBonus(m, ps, id, ctx);
            return s;
        }

        /// <summary>0.4 `ENGINE_BONUS`：层数引擎干员在最终攻势前的额外价值。</summary>
        const double ENGINE_BONUS = 10;
        /// <summary>0.4 `PLAN_UNIT_SHARE`：计划成员在板凳 / 阵容价值里的权重。</summary>
        const double PLAN_UNIT_SHARE = 0.25;
        static readonly Regex ENGINE_SELF_BOND_RE = new Regex("自身(所属|已激活)的?盟约", RegexOptions.Compiled);

        /// <summary>`engineFor(m, c, bond)`：这枚干员的特质给 `bond` 加层（「层数+」，非获得时）。</summary>
        static bool EngineFor(IMatchGameData gd, Dictionary<string, object> c, string bond)
        {
            if (c == null || bond == null) return false;
            string name = Get(gd.Bond(bond), "name") as string;
            var bonds = Get(c, "bonds") as List<object> ?? new List<object>();
            foreach (var gid in Get(c, "garrisonIds") as List<object> ?? new List<object>())
            {
                var g = gd.Garrison(gid as string);
                if (g == null || Equals(Get(g, "eventType"), "SERVER_GAIN")) continue;
                string text = Get(g, "desc") as string ?? "";
                if (!text.Contains("层数+")) continue;
                if ((name != null && text.Contains("【" + name + "】"))
                    || (ENGINE_SELF_BOND_RE.IsMatch(text) && bonds.Contains(bond)))
                    return true;
            }
            return false;
        }

        // ---- 机变挑牌（bot.js 189–297 / 1291） ---------------------------------------------------------------------

        /// <summary>悬赏击杀所需的暴露量（× HP），保守估计（它和波次一起打）。</summary>
        const double BOUNTY_KILL = 2;

        /// <summary>自家棋盘按当前阵型杀掉悬赏卡里一只敌人的概率（没有数据时 0.5）。</summary>
        public static double BountyKillChance(IMatchBotCardHost m, MatchPlayerState ps, Dictionary<string, object> card)
        {
            var gd = m.Gd;
            var e = card != null ? gd.Enemy(Get(card, "enemyKey") as string) : null;
            var stats = Get(e, "stats") as Dictionary<string, object>;
            if (e == null || stats == null) return 0.5;
            var model = Field(m, ps);
            var sc = gd.EnemyScale(m.Round);
            double hp = Math.Max(1, Or(Get(stats, "maxHp"), 1000) * Num(Get(sc, "hpMul"), 1));
            double def = Or(Get(stats, "def"), 0);
            double res = Or(Get(stats, "res"), 0);
            string enemyKey = Get(card, "enemyKey") as string;
            bool fly = MatchWaves.IsFlyKey(gd, enemyKey) || HOVER_KEYS.Contains(enemyKey);
            var same = model.routes.Where(r => r.fly == fly).ToList();
            var pool = same.Count > 0 ? same : model.routes;
            if (pool.Count == 0) return 0.5;
            var route = pool.Aggregate((a, b) => b.n > a.n ? b : a);
            double speed = Math.Max(0.05, Or(Get(stats, "moveSpeed"), 1) * Num(Get(sc, "speedMul"), 1));
            double tileTime = Math.Max(0.4, Math.Min(6, 1 / (speed * 0.5)));
            var units = new List<BotUnit>();
            foreach (var kv in ps.board.Entries)
            {
                var p = kv.Value;
                var rec = Equals(Get(p, "kind"), "token")
                    ? gd.Token(Get(p, "id") as string)
                    : RangeRec(ps, gd.Chess(Get(p, "id") as string));
                if (rec == null) continue;
                var rc = MatchBoard.ParseKey(kv.Key);
                var u = UnitOf(rec, kv.Key, rc[0], rc[1], MatchBoard.PieceDir(p), model);
                u.vs = DpsVs(rec, def, res) * u.atkMul;
                units.Add(u);
            }
            double exp = 0;
            bool held = false;
            foreach (var k in route.tiles)
            {
                double t = tileTime;
                if (!fly && !held && units.Any(u => u.block > 0 && u.key == k))
                {
                    t += LAYOUT_PARAMS["hold"];
                    held = true;
                }
                double dps = 0;
                foreach (var u in units)
                    if (u.cover.Contains(k) && (fly ? u.air : u.ground)) dps += u.vs;
                exp += t * dps;
            }
            return 1 - DetMath.Exp(-exp / (BOUNTY_KILL * hp));
        }

        /// <summary>`unitOf`：一个上场单位的暴露模型读数。</summary>
        static BotUnit UnitOf(Dictionary<string, object> rec, string key, double r, double c, string dir,
            MatchBotModel model)
        {
            double block = IsBlocker(rec) ? Math.Max(1, Or(Get(Get(rec, "stats"), "blockCnt"), 1)) : 0;
            double atkMul = AirflowAtkMul(model, key, dir);
            return new BotUnit
            {
                rec = rec, key = key, dir = dir, dps = EffDps(model, rec) * atkMul, atkMul = atkMul,
                air = HitsFly(rec),
                ground = (Get(rec, "attackKind") as string) != "heal" && !IsHealer(rec),
                block = block, heal = IsHealer(rec),
                cover = new HashSet<string>(RangeTiles(rec, r, c, dir), StringComparer.Ordinal),
            };
        }

        /// <summary>`bountyHp`：悬赏加入自方战斗的血量（敌人 maxHp × count）。</summary>
        static double BountyHp(IMatchGameData gd, Dictionary<string, object> card)
        {
            var st = Get(gd.Enemy(Get(card, "enemyKey") as string), "stats");
            return Or(Get(st, "maxHp"), 0) * Or(Get(card, "count"), 1);
        }

        /// <summary>悬赏卡的期望值：每场战斗的收益 − 预期漏怪 × 一点 LP 的价值。</summary>
        public static double BountyScore(IMatchBotCardHost m, MatchPlayerState ps, Dictionary<string, object> card)
        {
            double p = BountyKillChance(m, ps, card);
            double n = Math.Max(1, Or(Get(card, "count"), 1));
            double battles = Math.Max(1, Math.Min(3, Or(Get(card, "rounds"), 1)));
            double lpCost = 2 + 20 / Math.Max(1, ps.lp);
            double coin = Math.Max(0, Or(Get(card, "coin"), 0));
            double gain = (Get(card, "payout") as string) == "perfect"
                ? Math.Pow(p, n) * coin
                : p * n * coin;
            return battles * (gain - (1 - p) * n * lpCost);
        }

        /// <summary>机变战术卡按效果计的价值（队友也吃到的团队卡略高）。</summary>
        public static double TacticScore(IMatchBotCardHost m, MatchPlayerState ps, Dictionary<string, object> card)
        {
            var eff = m.Gd.Effect(Get(card, "id") as string);
            var buffs = Get(eff, "buffs") is List<object> raw
                ? raw.Where(b => b != null).ToList()
                : new List<object>();
            var owned = OwnedBonds(m, ps);
            var plan = BondPlan(m, ps, owned);
            double Rel(string id)
            {
                if (id == null) return 0.05;
                if (id == plan.focus) return 1;
                if (id == plan.second) return 0.7;
                if (Truthy(Get(Get(ps.bonds, id), "active"))) return 0.5;
                if (owned.counts.TryGetValue(id, out var cnt) && cnt > 0) return 0.25;
                return 0.05;
            }
            double s = 8;
            foreach (var bo in buffs)
            {
                var b = bo as Dictionary<string, object>;
                if (b == null) continue;
                var bb = Get(b, "bb") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var bs = Get(b, "bbStr") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
                double count = Get(bb, "count") is double cd ? cd : 1;
                switch (Get(b, "key") as string)
                {
                    case "global_special_choice_bond_addlayer":
                    {
                        double r = 0;
                        var list = (Get(bs, "bond_list") as string ?? "").Split(',')
                            .Select(x => x.Trim()).Where(x => x.Length > 0);
                        foreach (var id in list) r = Math.Max(r, Rel(id));
                        s = 4 + r * count * 1.2;
                        break;
                    }
                    case "single_special_choice_gain_bond_chess": s = 5 + Rel(Get(bs, "bond") as string) * 10; break;
                    case "single_special_choice_gloden_char_chess": s = 16; break;
                    case "single_special_choice_gloden_equip_chess": s = 9; break;
                    case "global_special_choice_gain_equip": s = 10; break;
                    case "global_special_choice_refresh_free": s = 7 + count * 0.5; break;
                    case "global_special_choice_gain_coin": s = 4 + count; break;
                    // 锐利需要备战结束时手牌为空 —— 机器人会留板凳
                    case "global_special_choice_prep_finish_bench_at_most": s = 3; break;
                    default: break;
                }
            }
            return s + (Truthy(Get(card, "team")) ? 3 : 0);
        }

        /// <summary>`canUseItem`：魔法 / 装备即消耗的道具要求元处理器注册过。</summary>
        public static bool CanUseItem(IMatchBotCardHost m, Dictionary<string, object> item)
        {
            string id = Get(item, "id") as string;
            var rec = m.Gd.Item(id);
            if (rec == null) return false;
            bool consume = (Get(rec, "itemType") as string) == "MAGIC"
                || (Get(rec, "kind") is string kind && kind.StartsWith("consume_on_equip", StringComparison.Ordinal));
            return !consume || m.RegistryHas("item:" + m.Gd.ItemKey(id));
        }

        /// <summary>机变里从未被拿的候选挑一张（道具 / 悬赏 / 战术里期望最高的，打平靠抽签）。</summary>
        public static object BotPickCard(IMatchBotCardHost m, MatchPlayerState ps,
            List<Dictionary<string, object>> cards, List<int> available)
        {
            object best = available.Count > 0 ? (object)(double)available[0] : null;
            double bestScore = double.NegativeInfinity;
            foreach (var i in available)
            {
                var c = i >= 0 && i < cards.Count ? cards[i] : null;
                if (c == null) continue;
                double s = 0;
                string kind = Get(c, "kind") as string;
                if (kind == "item") s = 8 + Or(Get(c, "tier"), 1) * 4 + (CanUseItem(m, c) ? 0 : -8);
                else if (kind == "bounty") s = m.IsSolo ? BountyScore(m, ps, c) : -BountyHp(m.Gd, c) / 1000;
                else if (kind == "tactic") s = TacticScore(m, ps, c);
                s += m.RngBots() * 0.5;
                if (s > bestScore) { bestScore = s; best = (double)i; }
            }
            return best;
        }

        /// <summary>
        /// §37.35 `bandRefreshGain`：这条策略会让一次刷新额外放进几条 `bond` 成员 —— 前两次刷新自带一名成员
        /// （band_first_self_refresh_present_char）、佩佩升级后的第一次刷新填满棋子位、贾维每 6 次刷新给一份。
        /// `sure`：只算肯定带成员的次数。
        /// </summary>
        public static double BandRefreshGain(IMatchGameData gd, int round, MatchPlayerState ps, string bond,
            bool sure = false)
        {
            var counters = ps.counters ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double n = 0;
            foreach (var raw in Get(gd.Band(ps.bandId), "buffs") as List<object> ?? new List<object>())
            {
                var b = raw as Dictionary<string, object>;
                if (b == null || !Equals(Get(Get(b, "bbStr"), "bond"), bond)) continue;
                var bb = Get(b, "bb") as Dictionary<string, object>;
                string key = Get(b, "key") as string;
                if (key == "band_first_self_refresh_present_char" && Or(Get(ps.roundStats, "refreshes"), 0) < 2)
                    n += Or(Get(bb, "count"), 1);
                else if (key == "up_shop_next_refresh_must_present_bond_char"
                    && Or(Get(counters, "band:pepe:special"), 0) > 0)
                    n += Or(Get(gd.ShopSlots((int)Num(Get(ps.shop, "level"), 1)), "chess"), 1);
                else if (!sure && key == "refresh_shop_count_gain_coin_bond_char_chess")
                {
                    double every = Or(Get(bb, "refresh_count"), 0);
                    double granted = Or(Get(counters, "band:chiave:r"), 0) == round
                        ? Or(Get(counters, "band:chiave"), 0) : 0;
                    double max = Get(bb, "max_count") == null ? double.PositiveInfinity : Num(Get(bb, "max_count"));
                    if (every > 0 && granted < max) n += 1 / every;
                }
            }
            return n;
        }

        /// <summary>
        /// 一次刷新的期望值：拥有集里差一份就精锐的底 × P(刷新出这份) × MERGE_HIT，
        /// 再加 keeper 的单张 × PAIR_HIT；P = 1 − (1 − left / 可摸副本)^棋子位数。
        /// </summary>
        public static double RefreshValue(IMatchBotRefreshHost m, MatchPlayerState ps, BotBuyContext ctx)
        {
            double L = Num(Get(ps.shop, "level"), 1);
            var entries = new Dictionary<string, (int left, int tier)>(StringComparer.Ordinal);
            foreach (var kv in m.PoolEntries(ps) ?? Enumerable.Empty<KeyValuePair<string, (int, int)>>())
                entries[kv.Key] = kv.Value;
            double total = 0;
            foreach (var e in entries.Values) if (e.left > 0 && e.tier <= L) total += e.left;
            if (!(total > 0)) return 0;
            double slots = Or(Get(m.Gd.ShopSlots((int)L), "chess"), 1);
            double v = 0;
            foreach (var kv in ctx.copies)
            {
                if (!entries.TryGetValue(kv.Key, out var e) || e.left <= 0 || e.tier > L) continue;
                double pShop = 1 - Math.Pow(1 - e.left / total, slots);
                // §37.37：引擎对子的第三份让层数翻倍
                bool engine = m.Round < m.Gd.BossRound && EngineFor(m.Gd, m.Gd.Chess(kv.Key), ctx.focus);
                if (kv.Value + 1 >= MergeNeed(m, kv.Key)) v += pShop * (MERGE_HIT + (engine ? 2 * ENGINE_BONUS : 0));
                else if (ctx.keep.Contains(kv.Key)) v += pShop * PAIR_HIT;
            }
            // §35.63：一次刷新也可能刷出 focus 核心盟约还缺的成员
            var gap = CoreGap(m, ctx.focus, ctx.owned, ps);
            if (gap != null)
            {
                double miss = 1, bondLeft = 0, missingLeft = 0;
                foreach (var kv in entries)
                {
                    if (kv.Value.left <= 0 || kv.Value.tier > L) continue;
                    var c = m.Gd.Chess(kv.Key);
                    if (c == null || !(Get(c, "bonds") as List<object> ?? new List<object>()).Contains(ctx.focus)) continue;
                    bondLeft += kv.Value.left;
                    if (ctx.owned.bases.Contains(kv.Key)) continue;
                    missingLeft += kv.Value.left;
                    miss *= Math.Pow(1 - kv.Value.left / total, slots);
                }
                // §37.35：开局策略放进这次刷新的成员按「缺失成员」的份额算
                double rigged = ctx.focus == BandMain(m, ps)
                    ? BandRefreshGain(m.Gd, m.Round, ps, ctx.focus) : 0;
                if (rigged > 0 && bondLeft > 0) miss *= Math.Pow(1 - missingLeft / bondLeft, rigged);
                v += (1 - miss) * CORE_HIT;
            }
            return v;
        }

        // ---- 板凳价值（bot.js 512–528） ---------------------------------------------------------------------------

        /// <summary>一块已拥有棋子的独立价值（不含盟约）：强度、装备、角色适配、层数引擎。</summary>
        public static double UnitBase(IMatchBotBuyHost m, Dictionary<string, object> piece, BotBuyContext ctx)
        {
            var c = m.Gd.Chess(Get(piece, "id") as string);
            if (c == null) return 0;
            double v = Power(c) + (Get(piece, "items") is List<object> its ? its.Count * 5 : 0)
                + PLAN_UNIT_SHARE * AiPlan.PlanUnitWeight(m.Round, ctx.ps, Get(piece, "id") as string);
            if (m.Round <= 11) v += TraitsOf(m, c).recurring * 4;
            // §37.36：层数引擎只在最终攻势之前有价值
            if (m.Round < m.Gd.BossRound && EngineFor(m.Gd, c, ctx.focus)) v += ENGINE_BONUS;
            if ((Get(c, "attackKind") as string) == "none" && !IsHealer(c)) v -= 6;
            if (ctx.fly > 0 && HitsFly(c)) v += 2;
            if (ctx.model != null && !IsHealer(c)) v += ARMOR_WEIGHT * (ArmorFit(ctx.model, c) - 0.6);
            // §37.62 最终攻势的伤害阵容 / §37.63 合作备选：+ W × 对战场护甲的 DPS / 100
            double dpsWeight = ctx.faDps > 0 ? ctx.faDps : ctx.coopDps;
            if (dpsWeight > 0 && ctx.model != null) v += dpsWeight * EffDps(ctx.model, RangeRec(ctx.ps, c)) / 100;
            return v;
        }

        /// <summary>板凳 / 出售判断里一块棋子的价值（它的盟约按其余已拥有棋子计）。</summary>
        public static double PieceValue(IMatchBotBuyHost m, MatchPlayerState ps,
            Dictionary<string, object> piece, BotBuyContext ctx)
        {
            var c = m.Gd.Chess(Get(piece, "id") as string);
            if (c == null) return 0;
            double? ex = Get(piece, "uid") is double u ? u : (double?)null;
            return UnitBase(m, piece, ctx)
                + BondValue(m, c, OwnedBonds(m, ps, ex), ctx.focus, ctx.second) * 0.8;
        }

        // ---- 备战出售（bot.js 1352–1377） ---------------------------------------------------------------------------

        /// <summary>`sellWeakestHand` 的选项。</summary>
        public sealed class SellWeakestOpts
        {
            public bool keepPairs = true;
            public double below = double.PositiveInfinity;
            public bool handOnly;
            public bool keepFresh;
            /// <summary>`keepCarriers`：不带装备的棋子优先（带装备的卖掉会把装备退回手牌、又占满格子）。</summary>
            public bool keepCarriers;
        }

        /// <summary>`itemEffect`：装备 / 法术记录的第一个 buff 键。</summary>
        public static string ItemEffect(Dictionary<string, object> rec)
            => Get(rec, "buffs") is List<object> bs && bs.Count > 0 && Get(bs[0], "key") is string k ? k : "";

        /// <summary>突变细胞（buff `char_chess_transformation_equip`）。</summary>
        public static bool IsMutationCell(IMatchGameData gd, string itemId)
            => ItemEffect(gd.Item(itemId)) == "char_chess_transformation_equip";

        /// <summary>记下这次备战结束时持有的 uid（下次备战里「新得到」的判据）。</summary>
        public static void RememberOwned(MatchPlayerState ps)
            => ps.BotSeenUids = new HashSet<double>(
                ps.AllChess().Select(p => Num(Get(p, "uid"), double.NaN)));

        static bool Unseen(MatchPlayerState ps, Dictionary<string, object> p)
            => ps.BotSeenUids != null && !ps.BotSeenUids.Contains(Num(Get(p, "uid"), double.NaN));

        static bool TryDo(Func<Dictionary<string, object>> fn)
        {
            try
            {
                var r = fn();
                return r != null && Truthy(Get(r, "ok"));
            }
            catch { return false; }
        }

        /// <summary>
        /// 卖掉板凳上最弱的一块（temp 与手牌；`handOnly` 只看手牌）：不拆还能合成的对子（`keepPairs` 为假则不管）、
        /// 不带突变细胞；`keepFresh` 时不动本备战买的 / 上次备战结束后新得到的。
        /// </summary>
        public static bool SellWeakestHand(IMatchBotBuyHost m, MatchPlayerState ps, SellWeakestOpts opts = null)
        {
            opts = opts ?? new SellWeakestOpts();
            var ctx = BuyContext(m, ps);
            Dictionary<string, object> worst = null;
            double worstV = double.PositiveInfinity;
            bool worstSold = false;
            bool faKept = ps.BotFaHunt == m.Round;
            var pool = opts.handOnly ? ps.hand : ps.temp.Concat(ps.hand).ToList();
            foreach (var p in pool)
            {
                if (p == null || !Equals(Get(p, "kind"), "chess")) continue;
                var items = Get(p, "items") as List<object> ?? new List<object>();
                if (items.Any(it => IsMutationCell(m.Gd, Get(it, "id") as string))) continue;
                if (faKept && FaKeeps(m, ps, p)) continue;
                if (PagerKeeps(m, ps, p)) continue;
                if (opts.keepCarriers && items.Count > 0) continue;
                string baseId = m.Gd.BaseIdOf(Get(p, "id") as string);
                if (opts.keepPairs && !Truthy(Get(p, "isGolden"))
                    && (ctx.copies.TryGetValue(baseId, out var cp) ? cp : 0) >= 2) continue;
                if (opts.keepFresh
                    && (Get(p, "boughtRound") is double br && br == m.Round || Unseen(ps, p))) continue;
                if (AiEconomy.PlanProtected(m.Gd, m.Round, ps, p)) continue;
                bool sold = AiPlan.PlanSells(m.Round, ps, Get(p, "id") as string);
                double v = PieceValue(m, ps, p, ctx);
                if ((sold && !worstSold) || (sold == worstSold && v < worstV))
                {
                    worstV = v;
                    worst = p;
                    worstSold = sold;
                }
            }
            if (worst == null || (!worstSold && worstV >= opts.below)) return false;
            return TryDo(() => ps.Sell(Num(Get(worst, "uid"), -1)));
        }

        // ---- 暴露模型（bot.js 824–1004） ---------------------------------------------------------------------------

        /// <summary>规划器的方向候选，按偏好顺序（打平时保持靠前的：RIGHT 朝闸门）。</summary>
        public static readonly string[] PLAN_DIRS = { "RIGHT", "UP", "DOWN", "LEFT" };

        /// <summary>没有 rangeGrid 的记录的默认近战范围。</summary>
        public static readonly List<double[]> DEFAULT_MELEE_RANGE = new List<double[]>
        {
            new[] { 0.0, 0.0 }, new[] { 0.0, 1.0 },
        };

        /// <summary>攻速下限（shared/constants.js ASPD_MIN）。</summary>
        public const double ASPD_MIN = 20;

        /// <summary>一次攻击同时打到的敌人数（对 DPS 的放大系数）。</summary>
        static readonly Dictionary<string, double> CROWD = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["phalanx"] = 2, ["blastcaster"] = 2, ["splashcaster"] = 1.3,
            ["aoesniper"] = 1.3, ["bombarder"] = 1.3, ["chain"] = 1.4,
        };

        /// <summary>暴露模型的调参（离线对着真实模拟扫出来）。</summary>
        public static readonly Dictionary<string, double> LAYOUT_PARAMS = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["hold"] = 4, ["kill"] = 1.5, ["secondHold"] = 0.5,
            ["healHold"] = 0.5, ["roadPenalty"] = 0.15, ["spread"] = 99,
        };

        static readonly Dictionary<string, string> OPPOSITE = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["UP"] = "DOWN", ["DOWN"] = "UP", ["LEFT"] = "RIGHT", ["RIGHT"] = "LEFT",
        };

        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);
        static double Num(object v, double dflt = 0) => KitShared.Num(v, dflt);
        /// <summary>JS `x || dflt`（0 / NaN / 空串都算假）。</summary>
        static double Or(object v, double dflt)
        {
            if (v == null) return dflt;
            if (v is double d) return d == 0 || double.IsNaN(d) ? dflt : d;
            if (v is string s) return s.Length == 0 ? dflt : Num(v, dflt);
            return Num(v, dflt);
        }

        public static bool IsHealer(Dictionary<string, object> rec)
            => rec != null && ((Get(rec, "dmgType") as string) == "heal" || (Get(rec, "attackKind") as string) == "heal");

        public static bool IsBlocker(Dictionary<string, object> rec)
            => rec != null && MatchBoard.BasePositionClass(rec) == "melee"
                && Or(Get(Get(rec, "stats"), "blockCnt"), 1) > 0
                && (Get(rec, "attackKind") as string) != "none";

        public static bool HitsFly(Dictionary<string, object> rec)
            => rec != null && Truthy(Get(rec, "canHitFly")) && !IsHealer(rec)
                && (Get(rec, "attackKind") as string) != "none";

        static double CrowdOf(Dictionary<string, object> rec)
        {
            string sub = Get(rec, "subProfessionId") as string;
            return sub != null && CROWD.TryGetValue(sub, out var v) ? v : 1;
        }

        /// <summary>攻击间隔（秒）：`max(0.2, bat × 100 / max(ASPD_MIN, aspd))`。</summary>
        static double IntervalOf(Dictionary<string, object> st)
            => Math.Max(0.2, Or(Get(st, "bat"), 1) * 100 / Math.Max(ASPD_MIN, Or(Get(st, "aspd"), 100)));

        /// <summary>记录的每秒伤害（治疗 / 不攻击为 0；不攻击的 0.4 系数）。</summary>
        public static double DpsOf(Dictionary<string, object> rec)
        {
            var st = Get(rec, "stats") as Dictionary<string, object>;
            if (st == null || IsHealer(rec)) return 0;
            double d = (Or(Get(st, "atk"), 0) / IntervalOf(st)) * CrowdOf(rec);
            return (Get(rec, "attackKind") as string) == "none" ? d * 0.4 : d;
        }

        /// <summary>记录对某个 DEF / RES 的每秒伤害（一次命中的减伤与模拟一致）。</summary>
        public static double DpsVs(Dictionary<string, object> rec, double def, double res)
        {
            var st = Get(rec, "stats") as Dictionary<string, object>;
            if (st == null || IsHealer(rec)) return 0;
            string type = (Get(rec, "dmgType") as string) == "arts" ? "arts" : "phys";
            double hit = Damage.Mitigate(Or(Get(st, "atk"), 0), type,
                new UnitStats { def = def, res = res }, 0);
            double d = (hit / IntervalOf(st)) * CrowdOf(rec);
            return (Get(rec, "attackKind") as string) == "none" ? d * 0.4 : d;
        }

        /// <summary>记录的每秒伤害对它这回合敌人的加权平均（按血量；没有模型 / 敌人时用原值）。</summary>
        public static double EffDps(MatchBotModel model, Dictionary<string, object> rec)
        {
            if (rec == null) return 0;
            if (model == null || model.armor == null || model.armor.Count == 0) return DpsOf(rec);
            // 自选记录按干员 + 技能缓存
            string id = Truthy(Get(rec, "diyFor"))
                ? (Get(rec, "chessId") as string) + "@" + Get(rec, "charId") + "#" + Get(Get(rec, "skill"), "index")
                : FirstNonEmpty(Get(rec, "chessId") as string, Get(rec, "tokenId") as string,
                    Get(rec, "id") as string, Get(rec, "name") as string);
            var cache = model.dps;
            if (cache != null && id != null && cache.TryGetValue(id, out var cached)) return cached;
            double v = 0;
            foreach (var a in model.armor) v += a.w * DpsVs(rec, a.def, a.res);
            if (cache != null && id != null) cache[id] = v;
            return v;
        }

        static string FirstNonEmpty(params string[] xs) => xs.FirstOrDefault(x => !string.IsNullOrEmpty(x));

        /// <summary>气流里这个格子、这个朝向的 ATK 系数（不在气流上为 1）。</summary>
        public static double AirflowAtkMul(MatchBotModel model, string key, string dir)
        {
            if (model == null || model.airflow == null || key == null
                || !model.airflow.TryGetValue(key, out var f)) return 1;
            string rel = dir == f.dir ? "equal"
                : dir == OppDir(f.dir) ? "opposite"
                : "vertical";
            object v = Get(f.bb, "blower_s_character[" + rel + "].atk");
            if (v == null) return 1;
            double n = Num(v, double.NaN);
            if (double.IsNaN(n)) return 1;
            return Math.Max(0, 1 + n);
        }

        static string OppDir(string d) => OPPOSITE.TryGetValue(Dir.Norm(d), out var v) ? v : "UP";

        /// <summary>记录站在 (r, c) 朝 `dir` 时覆盖的棋盘格（rangeGrid 按朝向旋转）。</summary>
        public static List<string> RangeTiles(Dictionary<string, object> rec, double r, double c, string dir = "RIGHT")
        {
            List<object> grid = Get(rec, "rangeGrid") as List<object>;
            if (grid == null || grid.Count == 0)
                grid = DEFAULT_MELEE_RANGE.Select(p => (object)p).ToList();
            var outp = new List<string>();
            foreach (var off in grid)
            {
                int dr = 0, dc = 0;
                if (off is List<object> pair)
                {
                    dr = (int)Num(pair.Count > 0 ? pair[0] : null, 0);
                    dc = (int)Num(pair.Count > 1 ? pair[1] : null, 0);
                }
                else if (off is double[] arr && arr.Length >= 2)
                {
                    dr = (int)Num(arr[0], 0);
                    dc = (int)Num(arr[1], 0);
                }
                var rot = Dir.RotateOffset(dr, dc, dir);
                outp.Add(MatchBoard.TileKey(r + rot.r, c + rot.c));
            }
            return outp;
        }

        /// <summary>范围用途上真正用的记录：rangeGrid 换成这副 loadout 下生效的那一张（缓存）。</summary>
        public static Dictionary<string, object> RangeRec(MatchPlayerState ps, Dictionary<string, object> rec)
        {
            if (!(Get(rec, "chessId") is string chessId)) return rec;
            var lo = ps.LoadoutFor(rec);
            string key = chessId + "|" + (lo == null ? ""
                : (Get(lo, "skill") ?? Get(lo, "skillIndex")) + ":" + (Get(lo, "module") ?? Get(lo, "moduleId")));
            ps.BotRangeRecs = ps.BotRangeRecs ?? new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            if (ps.BotRangeRecs.TryGetValue(key, out var cached)) return cached;
            var outp = rec;
            try
            {
                // 补位：真人的未持有干员（AI 托管时）以补位本体上场
                var body = ps.FieldRecord(rec) ?? rec;
                var g = LoadoutRecord.AttackRangeGrid(LoadoutRecord.Apply(body, LoadoutRecord.Resolve(body, lo)));
                if (g != null && g.Count > 0 && !GridEquals(g, Get(rec, "rangeGrid")))
                {
                    var copy = new Dictionary<string, object>(rec, StringComparer.Ordinal);
                    copy["rangeGrid"] = g.Select(cell => (object)new List<object> { (double)cell.r, (double)cell.c }).ToList();
                    outp = copy;
                }
            }
            catch { outp = rec; }
            ps.BotRangeRecs[key] = outp;
            return outp;
        }

        static bool GridEquals(List<Cell> g, object raw)
        {
            var list = raw as List<object>;
            if (list == null || list.Count != g.Count) return false;
            for (int i = 0; i < g.Count; i++)
            {
                var pair = list[i] as List<object>;
                if (pair == null || pair.Count < 2) return false;
                if (Num(pair[0], double.NaN) != g[i].r || Num(pair[1], double.NaN) != g[i].c) return false;
            }
            return true;
        }

        // ---- 战场路线模型（bot.js 643–820） --------------------------------------------------------------------------

        /// <summary>近地悬浮的敌人：走地面路线但算空中单位（content/enemies/archetypes.js HOVER_KEYS）。</summary>
        public static readonly HashSet<string> HOVER_KEYS = new HashSet<string>(StringComparer.Ordinal)
        {
            "enemy_2025_syufo", "enemy_10045_parrot",
        };

        /// <summary>规划器假设领袖在自家前几格停留的秒数。</summary>
        public const double BOSS_DWELL = 30;
        /// <summary>领袖按这么多个重量级敌人计。</summary>
        public const double LEADER_WEIGHT = 10;
        public const double LEADER_HP = 40000;
        /// <summary>§37.61 自缚首领（content/bosses.js SELF_BOUND）：站在出生格被任意位置命中。</summary>
        public static readonly HashSet<string> SELF_BOUND = new HashSet<string>(StringComparer.Ordinal)
        {
            "enemy_9013_acstmk", "enemy_9013_acstmk_2", "enemy_9021_acduml", "enemy_9021_acduml_2",
            "enemy_1521_dslily", "enemy_9032_aclionk", "enemy_9033_acdeer",
        };
        /// <summary>§37.64 十字范围打击的首领（阿利斯泰尔 · 王权号令）。</summary>
        public static readonly HashSet<string> PLUS_STRIKE = new HashSet<string>(StringComparer.Ordinal)
        {
            "enemy_9032_aclionk",
        };

        static double JsRound(double x) => Math.Floor(x + 0.5);

        static bool InRect(double r, double c)
            => r >= MatchBoard.FIELD.r0 && r <= MatchBoard.FIELD.r1 && c >= 0 && c <= MatchBoard.FIELD.c1;

        static List<int[]> Coords(object v)
        {
            var outp = new List<int[]>();
            foreach (var p in v as List<object> ?? new List<object>())
            {
                var pt = Point(p);
                if (pt != null) outp.Add(pt);
            }
            return outp;
        }

        /// <summary>一个 `[r, c]` 点（不是点列表）。</summary>
        static int[] Point(object v)
        {
            var arr = v as List<object>;
            if (arr == null || arr.Count < 2) return null;
            return new[] { (int)Num(arr[0], 0), (int)Num(arr[1], 0) };
        }

        /// <summary>折线上（含端点、去掉相邻重复）的整数格。</summary>
        static List<int[]> TraceLine(List<int[]> points)
        {
            var outp = new List<int[]>();
            for (int i = 0; i + 1 < points.Count; i++)
            {
                int r0 = points[i][0], c0 = points[i][1];
                int r1 = points[i + 1][0], c1 = points[i + 1][1];
                int n = Math.Max(1, Math.Max(Math.Abs(r1 - r0), Math.Abs(c1 - c0)));
                for (int k = 0; k <= n; k++)
                {
                    var t = new[]
                    {
                        (int)JsRound(r0 + (double)(r1 - r0) * k / n),
                        (int)JsRound(c0 + (double)(c1 - c0) * k / n),
                    };
                    var last = outp.Count > 0 ? outp[outp.Count - 1] : null;
                    if (last == null || last[0] != t[0] || last[1] != t[1]) outp.Add(t);
                }
            }
            return outp;
        }

        /// <summary>
        /// 这一回合敌人从自家棋盘上走过的路线（按回合缓存）：`[{ n, fly, tiles, tileTime, hp, dwell }]`、
        /// tile → [[route, index]]、地面流向、气流与护甲份额。首领回合（传 ps）把该玩家的首领场模板映射到自家棋盘。
        /// </summary>
        public static MatchBotModel Field(IMatchBotFieldHost m, MatchPlayerState ps = null, bool body = false)
        {
            var boss = m.Wave == null ? m.BossGroupOf(ps) : null;
            var wave = m.Wave ?? boss?.wave;
            string cacheKey = m.Round + "|" + m.StageId + "|" + (wave != null ? wave.templateId ?? "null" : "boss")
                + "|" + (boss != null ? boss.side : "");
            // §37.61 身体模型（只有首领场有）单独一个缓存槽，默认模型仍然缓存着
            body = body && boss != null;
            if (body ? (m.CachedPathBody != null && m.CachedPathBodyKey == cacheKey)
                     : (m.CachedPath != null && m.CachedPathKey == cacheKey))
                return body ? m.CachedPathBody : m.CachedPath;
            var gd = m.Gd;
            var st = m.Stage;
            double midCol = 10;
            var gpaths = (Get(st, "groundPathsWithDevices") ?? Get(st, "groundPaths")) as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var routesOut = new List<MatchBotRoute>();
            // 0.4：普通回合的路线不再经自绘地图重选（shared/layout.js 已退场），只有首领场映射回自家棋盘
            int[] ToBoard(int[] p) => boss != null
                ? MatchBoard.BoardTileOf(boss.side == "R" ? "bossR" : "bossL", p[0], p[1])
                : p;
            void PushRoute(List<int[]> tilesRC, double n, bool fly, double hp, double speed, double dwell = 0)
            {
                var own = new List<string>();
                foreach (var p in tilesRC)
                {
                    var b = ToBoard(p);
                    if (InRect(b[0], b[1])) own.Add(MatchBoard.TileKey(b[0], b[1]));
                }
                if (own.Count > 1) own.RemoveAt(own.Count - 1); // 终点（目标格）：到了就已经漏了
                if (own.Count == 0) return;
                double tileTime = Math.Max(0.4, Math.Min(6, 1 / Math.Max(0.05, speed * 0.5)));
                routesOut.Add(new MatchBotRoute
                {
                    n = n, fly = fly, tiles = own, tileTime = tileTime, hp = Math.Max(100, hp), dwell = dwell,
                });
            }
            var routes = wave != null && wave.routes != null ? wave.routes : new List<object>();
            var spawns = wave != null && wave.spawns != null ? wave.spawns : new List<object>();
            bool OwnRoute(Dictionary<string, object> rt)
            {
                if (boss == null) return true;
                var end = Point(Get(rt, "end"));
                if (end == null) return true;
                int endCol = end[1];
                return boss.side == "R" ? endCol > midCol : endCol <= midCol;
            }
            Dictionary<string, object> MirrorRoute(Dictionary<string, object> rt)
            {
                if (boss == null || boss.side != "R") return rt;
                var end = Point(Get(rt, "end"));
                if (end == null || end[1] > midCol) return rt;
                int Mirror(int c) => MatchBoard.BOSS_MIRROR_COL - c;
                var copy = new Dictionary<string, object>(rt, StringComparer.Ordinal);
                var start = Point(Get(rt, "start"));
                if (start != null) copy["start"] = new List<object> { (double)start[0], (double)Mirror(start[1]) };
                copy["end"] = new List<object> { (double)end[0], (double)Mirror(end[1]) };
                if (Get(rt, "checkpoints") is List<object> cps)
                    copy["checkpoints"] = cps.Select(p =>
                    {
                        var pt = Point(p);
                        return (object)new List<object>
                        {
                            (double)(pt != null ? pt[0] : 0), (double)Mirror(pt != null ? pt[1] : 0),
                        };
                    }).ToList();
                return copy;
            }
            // DEF|RES → 这一回合敌人按血量计的份额（effDps 用）
            var foeKeys = new List<string>();
            var foes = new Dictionary<string, double>(StringComparer.Ordinal);
            var leadTiles = new HashSet<string>(StringComparer.Ordinal);
            var strikeTiles = new HashSet<string>(StringComparer.Ordinal);
            if (routes.Count > 0 && spawns.Count > 0)
            {
                var perOrder = new List<string>();
                var per = new Dictionary<string, (int ri, bool boss, bool air, double n, double hp, double spd,
                    bool selfBound, double strike, HitArea? area)>(StringComparer.Ordinal);
                foreach (var so in spawns)
                {
                    var s = so as Dictionary<string, object>;
                    if (s == null) continue;
                    string enemyKey = Get(s, "enemyKey") as string;
                    var e = gd.Enemy(enemyKey);
                    double n = Math.Max(1, Or(Get(s, "count"), 1));
                    string tag = Get(s, "tag") as string;
                    bool isLeader = tag == "boss";
                    if (tag == "part") continue;
                    var est = Get(e, "stats") as Dictionary<string, object>;
                    if (est != null)
                    {
                        string k = (int)Num(Get(est, "def")) + "|" + (int)Num(Get(est, "res"));
                        double add = isLeader ? LEADER_HP * LEADER_WEIGHT : Or(Get(est, "maxHp"), 1000) * n;
                        if (!foes.ContainsKey(k)) foeKeys.Add(k);
                        foes[k] = (foes.TryGetValue(k, out var fv) ? fv : 0) + add;
                    }
                    double hp = isLeader ? LEADER_HP
                        : Or(est != null ? Get(est, "maxHp") : null, 1000)
                            * Or(Get(Get(s, "mods") as Dictionary<string, object>, "hpMul"), 1);
                    double spd = Or(est != null ? Get(est, "moveSpeed") : null, 1)
                        * Or(Get(Get(s, "mods") as Dictionary<string, object>, "speedMul"), 1);
                    bool air = HOVER_KEYS.Contains(enemyKey);
                    int ri = (int)Num(Get(s, "routeIndex"));
                    string key = ri + "|" + (isLeader ? "boss" : "") + "|" + (air ? "air" : "");
                    if (!per.TryGetValue(key, out var a))
                    {
                        perOrder.Add(key);
                        bool selfBound = isLeader && SELF_BOUND.Contains(enemyKey);
                        double strike = isLeader && PLUS_STRIKE.Contains(enemyKey)
                            ? Or(Get(est, "rangeRadius"), 0) : 0;
                        a = (ri, isLeader, air, 0, 0, 0, selfBound, strike,
                            isLeader && e != null ? Body.NormHitArea(Get(e, "hitArea")) : null);
                    }
                    a.n += isLeader ? LEADER_WEIGHT : n;
                    a.hp += hp * n;
                    a.spd += spd * n;
                    per[key] = a;
                }
                foreach (var key in perOrder)
                {
                    var a = per[key];
                    if (a.ri < 0 || a.ri >= routes.Count) continue;
                    var rt = routes[a.ri] as Dictionary<string, object>;
                    if (rt == null) continue;
                    var start = Point(Get(rt, "start"));
                    var end = Point(Get(rt, "end"));
                    if (start == null || end == null) continue;
                    if (boss != null && !a.boss && !OwnRoute(rt)) continue;
                    rt = MirrorRoute(rt);
                    start = Point(Get(rt, "start"));
                    end = Point(Get(rt, "end"));
                    double cnt = a.boss ? 1 : a.n;
                    double dwell = a.boss ? BOSS_DWELL : 0;
                    var cps = Coords(Get(rt, "checkpoints"));
                    // §37.61 身体模型：自缚首领站在出生格（路线起点）的身体格上，走路线
                    if (body && a.selfBound)
                    {
                        var leadBody = new LeadBody { x = start[1], y = start[0], hitArea = a.area, side = "enemy" };
                        foreach (var k in Body.BodyKeys(leadBody))
                        {
                            var b = ToBoard(new[]
                            {
                                (int)Math.Floor((double)k / Constants.COLS), k % Constants.COLS,
                            });
                            leadTiles.Add(MatchBoard.TileKey(b[0], b[1]));
                        }
                        // §37.64 十字打击可能选中的自家棋盘格：站在它 rangeRadius 以内
                        if (a.strike > 0)
                        {
                            var lr = ToBoard(start);
                            for (int rr = MatchBoard.FIELD.r0; rr <= MatchBoard.FIELD.r1; rr++)
                                for (int cc = MatchBoard.FIELD.c0; cc <= MatchBoard.FIELD.c1; cc++)
                                    if (Math.Pow(rr - lr[0], 2) + Math.Pow(cc - lr[1], 2) <= a.strike * a.strike + 1e-9)
                                        strikeTiles.Add(MatchBoard.TileKey(rr, cc));
                        }
                        continue;
                    }
                    if ((Get(rt, "motion") as string) == "FLY")
                    {
                        var pts = new List<int[]> { start };
                        pts.AddRange(cps);
                        pts.Add(end);
                        PushRoute(TraceLine(pts), a.n, true, a.hp / cnt, a.spd / cnt, dwell);
                    }
                    else
                    {
                        string gkey = start[0] + "," + start[1] + "->" + end[0] + "," + end[1];
                        // §37.74 会走的首领沿检查点走的是真实路径（bossGroundPath），不是直线
                        bool patrol = (Get(rt, "steps") as List<object> ?? new List<object>()).Any(
                            st => st is Dictionary<string, object> sm && (Get(sm, "t") as string) == "patrol");
                        List<int[]> real = null;
                        if (boss != null && a.boss && !a.selfBound && cps.Count > 0)
                        {
                            var bpts = new List<int[]> { start };
                            bpts.AddRange(cps);
                            bpts.Add(patrol ? cps[0] : end);
                            real = BossGroundPath(st, bpts);
                        }
                        List<int[]> path;
                        if (real != null) path = real;
                        else if (gpaths.TryGetValue(gkey, out var arr) && arr is List<object> list)
                            path = Coords(list);
                        else
                        {
                            var pts = new List<int[]> { start };
                            if (boss != null) pts.AddRange(cps);
                            pts.Add(end);
                            path = TraceLine(pts);
                        }
                        int before = routesOut.Count;
                        PushRoute(path, a.n, a.air, a.hp / cnt, a.spd / cnt, dwell); // 悬浮：地面格 + 空中单位
                        // 首领自己走的那条路线（§37.74 的停手方案读它）
                        if (a.boss && routesOut.Count > before) routesOut[before].lead = true;
                    }
                }
            }
            if (!routesOut.Any(r => !r.fly))
            {
                foreach (var kv in gpaths)
                {
                    if (!(kv.Value is List<object> arr) || arr.Count == 0) continue;
                    var seg = kv.Key.Split(new[] { "->" }, 2, StringSplitOptions.None)[0].Split(',');
                    int sr = (int)Num(seg.Length > 0 ? seg[0] : null);
                    int sc = (int)Num(seg.Length > 1 ? seg[1] : null);
                    if (!(sr >= MatchBoard.FIELD.r0 && sr <= MatchBoard.FIELD.r1 && sc <= MatchBoard.FIELD.c1)) continue;
                    // 地图地面路线本来就是普通场坐标：不做首领映射
                    var own = Coords(arr).Where(p => InRect(p[0], p[1]))
                        .Select(p => MatchBoard.TileKey(p[0], p[1])).ToList();
                    if (own.Count > 1) own.RemoveAt(own.Count - 1);
                    if (own.Count > 0)
                        routesOut.Add(new MatchBotRoute
                        { n = 3, fly = false, tiles = own, tileTime = 2, hp = 3000, dwell = 0 });
                }
            }
            var index = new Dictionary<string, List<int[]>>(StringComparer.Ordinal);
            var ground = new Dictionary<string, (double flow, double prog)>(StringComparer.Ordinal);
            for (int ri = 0; ri < routesOut.Count; ri++)
            {
                var rt = routesOut[ri];
                for (int i = 0; i < rt.tiles.Count; i++)
                {
                    string k = rt.tiles[i];
                    if (!index.TryGetValue(k, out var lst)) { lst = new List<int[]>(); index[k] = lst; }
                    lst.Add(new[] { ri, i });
                    if (!rt.fly)
                    {
                        ground.TryGetValue(k, out var e);
                        e.flow += rt.n;
                        e.prog = Math.Max(e.prog, rt.tiles.Count > 1 ? (double)i / (rt.tiles.Count - 1) : 1);
                        ground[k] = e;
                    }
                }
            }
            double flyTotal = routesOut.Where(r => r.fly).Sum(r => r.n);
            double wsum = 0;
            foreach (var k in foeKeys) wsum += foes[k];
            var armor = new List<MatchBotArmor>();
            foreach (var k in foeKeys)
            {
                var parts = k.Split('|');
                armor.Add(new MatchBotArmor
                {
                    def = Num(parts.Length > 0 ? parts[0] : null),
                    res = Num(parts.Length > 1 ? parts[1] : null),
                    w = foes[k] / wsum,
                });
            }
            var model = new MatchBotModel
            {
                routes = routesOut, index = index, ground = ground, flyTotal = flyTotal, armor = armor,
                airflow = AirflowOf(st, ToBoard, boss != null && boss.side == "R"),
                lead = leadTiles.Count > 0
                    ? new BotLead { tiles = leadTiles, strike = strikeTiles.Count > 0 ? strikeTiles : null }
                    : null,
            };
            if (body)
            {
                m.CachedPathBody = model;
                m.CachedPathBodyKey = cacheKey;
            }
            else
            {
                m.CachedPath = model;
                m.CachedPathKey = cacheKey;
            }
            return model;
        }

        /// <summary>`bodyKeys({ x, y, hitArea, side:'enemy' })` 要读的最小单位视图。</summary>
        sealed class LeadBody : IBodyUnit
        {
            public double x { get; set; }
            public double y { get; set; }
            public HitArea? hitArea { get; set; }
            public string side { get; set; }
        }

        /// <summary>
        /// §37.74 `bossGroundPath`：首领从检查点走到检查点时，模拟自己的流场路径（把地图上激活的箱子 / 平台 / 土堆当障碍）；
        /// 任何一段没有路就返回 null。缓存按地图（`m._botBossGrid`）——这里每回合只建一次，不再缓存。
        /// </summary>
        static List<int[]> BossGroundPath(Dictionary<string, object> st, List<int[]> pts)
        {
            if (st == null || !(Get(st, "rows") is List<object>) || pts.Count < 2) return null;
            Grid grid;
            try
            {
                grid = new Grid(st, Geo.BOSS_RECT.r0, Geo.BOSS_RECT.r1, Geo.BOSS_RECT.c0, Geo.BOSS_RECT.c1);
            }
            catch { return null; }
            foreach (var dobj in Get(st, "devices") as List<object> ?? new List<object>())
            {
                var d = dobj as Dictionary<string, object>;
                if (d == null || !Truthy(Get(d, "active"))) continue;
                string role = Get(d, "role") as string;
                if (role != "crate" && role != "platform" && role != "mound") continue;
                var pos = Point(Get(d, "pos"));
                if (pos == null) continue;
                grid.SetObstacle(pos[0], pos[1], true, role == "crate" ? "crate" : "block");
            }
            var outp = new List<int[]>();
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var p = grid.FindPath(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1]);
                if (p == null) return null;
                foreach (var cell in p)
                {
                    var last = outp.Count > 0 ? outp[outp.Count - 1] : null;
                    if (last == null || last[0] != cell.r || last[1] != cell.c)
                        outp.Add(new[] { cell.r, cell.c });
                }
            }
            return outp;
        }

        /// <summary>
        /// 气流（act2 m01 的吹风装置）：自家棋盘上被（数据里）激活的吹风覆盖的格 → { dir, bb }。站在这种格上
        /// 顺流 / 逆流 / 横穿的干员按 blower_s_character[equal/opposite/vertical].atk 缩放 DPS。
        /// </summary>
        static Dictionary<string, (string dir, Dictionary<string, object> bb)> AirflowOf(
            Dictionary<string, object> st, Func<int[], int[]> toBoard, bool mirrored)
        {
            var outp = new Dictionary<string, (string, Dictionary<string, object>)>(StringComparer.Ordinal);
            foreach (var dobj in Get(st, "devices") as List<object> ?? new List<object>())
            {
                var d = dobj as Dictionary<string, object>;
                if (d == null || (Get(d, "role") as string) != "blower") continue;
                if (Equals(Get(d, "active"), false) || Truthy(Get(d, "hidden"))) continue;
                var bb = Get(Get(d, "skill"), "bb") as Dictionary<string, object>
                    ?? new Dictionary<string, object>(StringComparer.Ordinal);
                string raw = Dir.Norm(Get(d, "dir") as string, "UP");
                string dir = mirrored ? Dir.Mirror(raw) : raw;
                foreach (var p in Get(d, "rangeTiles") as List<object> ?? new List<object>())
                {
                    var arr = p as List<object>;
                    if (arr == null || arr.Count < 2) continue;
                    var b = toBoard(new[] { (int)Num(arr[0]), (int)Num(arr[1]) });
                    if (InRect(b[0], b[1])) outp[MatchBoard.TileKey(b[0], b[1])] = (dir, bb);
                }
            }
            return outp;
        }
    }
}
