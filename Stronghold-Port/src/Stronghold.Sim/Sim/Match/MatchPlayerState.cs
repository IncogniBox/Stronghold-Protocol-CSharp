// Stronghold.Sim / Match/MatchPlayerState.cs
//
// 逐行移植自原工程 server/match/PlayerState.js 的**构造器字段** + server/match/player/pieces.js（棋子记账）
// + server/match/player/placement.js 的 `_returnToken`（pieces 的 `_liftTokensOf` 依赖它）。
// （类名用 MatchPlayerState：`PlayerState` 已被 sim 战斗层占用。）
//
// 其余方法模块（basics / acquire / economy / placement / items / prep / round / views / diy / support / rules）
// 逐个批次补上；它们要用的挂点先以委托留在这里，后续批次填上：
//   FieldsStandInHook（补位）、LoadoutForHook（技能 / 模组）、PoolOfHook（自选 / 百卫的副本归属）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>MatchPlayerState 需要的对局面（JS 的 `this.m`）。</summary>
    public interface IMatchHost
    {
        int NextUid();
        int Round { get; }
        /// <summary>当前阶段（`PHASE.PREP` 等；player/basics.js `_tempDueNow` 读它）。</summary>
        string Phase { get; }
        /// <summary>`Match.deployFieldOf(ps)`：这位棋手现在的布阵场。</summary>
        string DeployFieldOf(MatchPlayerState ps) => "normal";
        /// <summary>`Match.deployMapFor(ps, field)`。</summary>
        Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => new Dictionary<string, string>(StringComparer.Ordinal);
        void MarkPrivate(MatchPlayerState ps) { }
        void MarkPublic() { }
        /// <summary>`m.toast(ps, kind, msg(...))`：`message` 是 i18n 的 `{ msgid, params }`。</summary>
        void Toast(MatchPlayerState ps, string kind, object message) { }
        void Warn(string message) { }
        string RoomCode => null;
        /// <summary>`m.dispatch(ps, hook, ctx)`：休整期特质 / 效果钩子。</summary>
        void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ctx) { }
        /// <summary>`m.itemPool`（共享装备库存）。</summary>
        IItemPool ItemPool => null;
        /// <summary>`m.onReadyChanged(ps)`（就绪状态变化后由对局广播）。</summary>
        void OnReadyChanged(MatchPlayerState ps) { }
        /// <summary>`m.bondChoice?.picked === null`（规程分组选择待确认时获得路径一律拒绝）。</summary>
        bool BondChoicePending => false;
        /// <summary>`m.bondChoiceOpen?.()`（简报期间分组仍可切换时获得路径一律拒绝）。</summary>
        bool BondChoiceOpen => false;
        /// <summary>`m.chessExcluded(rec)`：规程下本局盟约禁用判定。</summary>
        bool ChessExcluded(Dictionary<string, object> rec) => false;
        /// <summary>`m.rngShop`（商店抽签用的 rng）。</summary>
        Rng ShopRng => null;
        /// <summary>`m.pool`：共享棋子池（economy.js 的抽签 / 装备槽）。</summary>
        MatchPool.SharedPool MainPool => null;
        /// <summary>`m.sendTo(playerId, payload)`（层数变化提示）。</summary>
        void SendTo(string playerId, Dictionary<string, object> payload) { }
        /// <summary>`m.test`（测试房间）。</summary>
        bool Test => false;
        /// <summary>`m.rules`（房间规则）。</summary>
        object Rules => null;
        /// <summary>`m.registry.has('item:' + itemKey(id))`：内容层装备 / 法术效果是否可用。</summary>
        bool RegistryHas(string key) => false;
        /// <summary>`m.dispatchItem(ps, item, holder, hook, ev)`：装备 / 法术的内容钩子。</summary>
        void DispatchItem(MatchPlayerState ps, Dictionary<string, object> item,
            Dictionary<string, object> holder, string hook, Dictionary<string, object> ev) { }
        /// <summary>`m.players.get(ps.playerId) === ps`（onActiveBonds 只发给还在局里的这位）。</summary>
        bool IsCurrentPlayer(MatchPlayerState ps) => true;
        /// <summary>`m.prepMapChars(ps)`（外勤医疗等非可拖动单位）。</summary>
        List<object> PrepMapChars(MatchPlayerState ps) => null;
        /// <summary>`m.nextEnemiesFor(ps)`（下一波敌人预告）。</summary>
        List<object> NextEnemiesFor(MatchPlayerState ps) => null;
        /// <summary>`m.bossMateView(ps)`（boss 回合的配对队友棋盘）。</summary>
        Dictionary<string, object> BossMateView(MatchPlayerState ps) => null;
        /// <summary>`m.variant`：100 席变体（在场参与者 > 官方 4 人）。</summary>
        bool Variant => false;
        /// <summary>`m.bannedChess`：本局随机禁用的基础干员 id。</summary>
        IEnumerable<string> BannedChess => null;
        /// <summary>`m.order`：按座位顺序的棋手列表（squadPeers 读它）。</summary>
        IEnumerable<MatchPlayerState> OrderPlayers => null;
        /// <summary>`KITTED_CHARS.has(charId)`（自选只收有套件的干员；默认全收）。</summary>
        bool IsKittedChar(string charId) => true;
        /// <summary>`m.gd`（不变量检查器读它）。</summary>
        IMatchGameData GData => null;
        /// <summary>`m.teamLp`（没有队伍生命时为 null）。</summary>
        double? TeamLp => null;
        /// <summary>`m.bossPool`（`{ hp, maxHp }`；没有首领场时为 null）。</summary>
        MatchBossPoolView BossPool => null;
        /// <summary>`m.players.values()`。</summary>
        IEnumerable<MatchPlayerState> AllPlayers => null;
        /// <summary>`m.benchSize`（`{ hand, temp }`；null 时落 gd 的官方缺省）。</summary>
        MatchBenchView BenchSize => null;
        /// <summary>`m.pool`（共享棋子池）。</summary>
        MatchPool.SharedPool Pool => null;
        /// <summary>`m.itemPool`（共享装备库存的完整读面）。</summary>
        MatchPool.SharedItemPool RawItemPool => null;
        /// <summary>`m.fields` 的 fieldId 列表。</summary>
        IEnumerable<string> FieldIds => null;
        /// <summary>`m.stageId`（规程指令的地块目标读它）。</summary>
        string StageId => null;
        /// <summary>`m.rngMeta`（指令草稿 / 抽签用）。</summary>
        Rng MetaRng => null;
        /// <summary>`ctx.triggerGarrisons(uid, eventType)`（指令的额外事件）。</summary>
        int TriggerGarrisons(MatchPlayerState ps, Dictionary<string, object> piece, string eventType) => 0;
    }

    public sealed partial class MatchPlayerState : IPlaceClassSource, IMatchViewPlayer, IMatchViewSeatPlayer,
        IMatchPlatformPlayer, IMatchWatchPlayer, IMatchVotePlayer, IMatchIntentPlayer
    {
        // ---- views.js 的只读面（statusOf / fieldOf / _pendingLpView 读这五位）--------------------------------------
        string IMatchViewPlayer.PlayerId => playerId;
        int IMatchViewPlayer.Seat => seat;
        bool IMatchViewPlayer.Left => left;
        bool IMatchViewPlayer.Alive => alive;
        bool IMatchViewPlayer.InfoReady => infoReady;
        bool IMatchViewPlayer.Ready => ready;
        bool IMatchViewPlayer.DiyBringSet => diyBring != null;
        IEnumerable<Dictionary<string, object>> IMatchViewPlayer.CommandMarks => commandMarks;

        // 出怪预览（`nextEnemiesFor`）的座位面
        string IMatchViewSeatPlayer.PlayerId => playerId;
        int IMatchViewSeatPlayer.Seat => seat;
        bool IMatchViewSeatPlayer.Alive => alive;
        List<Dictionary<string, object>> IMatchViewSeatPlayer.Bounties => bounties;

        public IMatchHost m;
        public IMatchGameData gd;
        public string playerId;
        public int seat;
        public string name;
        public bool isBot;
        public bool connected;
        public bool left;
        public bool autoplay;
        /// <summary>`this.spectator`：观战席替身（不占座位、已淘汰的人类）。</summary>
        public bool spectator;
        public bool alive = true;
        public double lp;
        public string bandId;
        public double funds, pendingFunds;
        public bool ready, infoReady;
        public double lastEmoteAt = double.NegativeInfinity;
        public Dictionary<string, object> loadout = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> ops = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<string> standIns = new List<string>();
        public HashSet<string> _standInSet = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, object> diy = new Dictionary<string, object>(StringComparer.Ordinal);
        public JsMap<Dictionary<string, object>> _diyRecords = new JsMap<Dictionary<string, object>>();
        public List<string> diyBanned = new List<string>();
        /// <summary>`this.diyBring`：选择自编确认的槽位（null = 未确认，空表 = 禁用自选）。</summary>
        public List<string> diyBring;
        public Dictionary<string, object> skins = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> shop;
        public List<Dictionary<string, object>> offers = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> hand;
        public List<Dictionary<string, object>> temp;
        /// <summary>0.4：整备区固定 HAND_SIZE / TEMP_SIZE 格（没有按图换容量）；留 setter 给旧夹具。</summary>
        int _handSize = PlayerCommon.HAND_SIZE, _tempSize = PlayerCommon.TEMP_SIZE;
        public int handSize { get => _handSize; set => _handSize = value; }
        public int tempSize { get => _tempSize; set => _tempSize = value; }
        public int prepsEnded;
        /// <summary>temp 棋子 uid → 处理它的那个 prep 的序号（见 tempDue）。</summary>
        public readonly Dictionary<int, int> _tempDue = new Dictionary<int, int>();
        public readonly JsMap<Dictionary<string, object>> board = new JsMap<Dictionary<string, object>>();
        public Dictionary<string, double> layers = new Dictionary<string, double>(StringComparer.Ordinal);
        /// <summary>规程：刚结束战斗的临时盟约层数（仅 onBattleResult 派发期间存在）。</summary>
        public Dictionary<string, double> tempLayers;
        public Dictionary<string, object> bonds = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, double> pendingLayerGains;
        public Dictionary<string, double> bondCountBonus = new Dictionary<string, double>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> effects = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> bounties = new List<Dictionary<string, object>>();
        public Dictionary<string, object> personalChoice;
        public Dictionary<string, object> counters = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> marks;
        public Dictionary<string, object> roundStats = new Dictionary<string, object>(StringComparer.Ordinal);
        public int deployCapBonus, deployCapMin;
        public Dictionary<string, bool> deviceOverrides = new Dictionary<string, bool>(StringComparer.Ordinal);
        public Dictionary<string, string> tileOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
        public Dictionary<string, object> stats = new Dictionary<string, object>(StringComparer.Ordinal);
        /// <summary>规程 指令的拥有态（没有 skills 的策略为 null）。</summary>
        public MatchCommandState command;
        /// <summary>规程 指令在本回合留下的战斗标记（宝箱是 persistent）。</summary>
        public List<Dictionary<string, object>> commandMarks = new List<Dictionary<string, object>>();
        /// <summary>规程 指令的替换草稿队列。</summary>
        public List<CommandDraft> commandDrafts = new List<CommandDraft>();
        /// <summary>`skill_next_equip_buy_discount` 的未用折扣。</summary>
        public List<Dictionary<string, object>> commandDiscounts = new List<Dictionary<string, object>>();
        public int? eliminatedRound;
        public double creditedKills;
        public double? lpAtFinal;
        public Dictionary<string, object> lastResult;
        public Dictionary<string, string> _deployMap;
        public string _deployField;
        public bool _legalityStale;
        public int _botPrepToken;
        /// <summary>`ps.aiTakeoverRound`：观战者继承这个 AI 座位发生在第几回合（没接管过为 null）。</summary>
        public int? AiTakeoverRound;
        /// <summary>`ps._botRangeRecs`（bot.js rangeRec 的每玩家缓存）。</summary>
        public Dictionary<string, Dictionary<string, object>> BotRangeRecs;
        /// <summary>`ps._botFocusId`（上一回合的 focus 盟约）。</summary>
        public string BotFocusId;
        /// <summary>`ps.botStrategyState`（0.4 的策略记忆；目前只存 Ioleta 的计划）。</summary>
        public Dictionary<string, object> botStrategyState;
        /// <summary>`ps._botFocus`（按回合 / 拥有集缓存的盟约计划）。</summary>
        public BotBondPlan BotFocus;
        /// <summary>`ps._botPager`（§37.69：杰西卡座位能否从 R1 起建谢拉格；null = 还没看过）。</summary>
        public bool? BotPager;
        /// <summary>`ps._botPagerHunt`：这一回合杰西卡路线已经额外刷新的次数（`round` 变了就归零）。</summary>
        public int BotPagerHuntRound = -1;
        public int BotPagerRefreshes;
        /// <summary>`ps.itemCards()`（手牌 + 临时区里的装备）。</summary>
        public List<Dictionary<string, object>> ItemCards()
            => hand.Concat(temp).Where(p => p != null && Equals(KitShared.Get(p, "kind"), "item")).ToList();

        /// <summary>`ps._botSeenUids`（上次备战结束时机器人持有的 uid 集；null = 还没有记忆）。</summary>
        public HashSet<double> BotSeenUids;
        /// <summary>`ps._botSelf`（0.4 §37.75：机器人本回合自报的 focus 计划，供 aiPlan/aiEconomy 读）。</summary>
        public BotSelfPlan BotSelf;
        /// <summary>`ps._advisorBought`（0.4 §35.14：本回合计划明确买入、受保护的棋子 uid）。</summary>
        public int AdvisorBoughtRound = -1;
        public HashSet<double> AdvisorBoughtUids;
        /// <summary>`ps._advisorBought.refreshStart`（本备战第一次刷新前的计数）。</summary>
        public double AdvisorRefreshStart;
        /// <summary>`ps._botFaHunt`（0.4 §37.67：最终攻势的伤害装备狩猎已跑的回合；−1 = 还没跑过）。</summary>
        public int BotFaHunt = -1;
        /// <summary>`ps._botFaLead`（0.4 §37.67：这次排练里每块棋子对首领造成的伤害）。</summary>
        public BotFaLeadState BotFaLead;

        // ---- 后续批次填上的挂点 ---------------------------------------------------------------------------------------
        /// <summary>副本归属：`baseId` 的池（player/rules.js `poolOf`；见 MatchPlayerRules）。</summary>
        public Func<string, IPiecePool> PoolOfHook;
        /// <summary>布阵合法性的覆盖钩子（player/placement.js `_legal`）；未填时走真实规则 <see cref="Legal"/>。</summary>
        public Func<Dictionary<string, object>, int, int, bool> LegalHook;
        /// <summary>把召唤物放回整备区（player/placement.js `_returnToken`）；未填钩子时走这里。</summary>
        public Func<Dictionary<string, object>, Dictionary<string, object>, bool, bool> ReturnTokenHook;
        public bool ReturnToken(Dictionary<string, object> tok, Dictionary<string, object> preferLoc = null, bool allowTemp = true)
            => ReturnTokenHook != null ? ReturnTokenHook(tok, preferLoc, allowTemp) : ReturnTokenReal(tok, preferLoc, allowTemp);

        // ---- player/pieces.js ------------------------------------------------------------------------------------------
        /// <summary>JS 的 `p.count || 1`（null / 0 / 非数都算 1）。</summary>
        static double CountOf(Dictionary<string, object> p)
        {
            var c = KitShared.Get(p, "count");
            if (c == null) return 1;
            double n = MatchBoard.JsNumber(c);
            return double.IsNaN(n) || n == 0 ? 1 : n;
        }

        /// <summary>新棋子 / 召唤物（召唤物带 count、干员带 items）。</summary>
        public Dictionary<string, object> NewPiece(string kind, string id, Dictionary<string, object> extra = null)
        {
            var p = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["uid"] = (double)m.NextUid(),
                ["kind"] = kind,
                ["id"] = id,
                ["items"] = kind == "chess" ? new List<object>() : null,
                ["count"] = kind == "token" ? 1.0 : null,
                ["ownerUid"] = null,
                ["poolCopies"] = 0.0,
                ["boughtRound"] = (double)m.Round,
                ["meta"] = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            if (extra != null) foreach (var kv in extra) p[kv.Key] = kv.Value;
            return p;
        }

        /// <summary>按 uid 定位：{ piece, area: board|hand|temp|equipped, idx?, key?, holder? } 或 null。</summary>
        public Dictionary<string, object> Find(double uid)
        {
            if (!MatchBoard.IsInteger(uid)) return null;
            for (int i = 0; i < hand.Count; i++)
            {
                var p = hand[i];
                if (p == null) continue;
                if (KitShared.Num(KitShared.Get(p, "uid"), -1) == uid) return Loc(p, "hand", i);
                foreach (var it in KitShared.Get(p, "items") as List<object> ?? new List<object>())
                    if (it is Dictionary<string, object> item && KitShared.Num(KitShared.Get(item, "uid"), -1) == uid)
                        return EquipLoc(item, p);
            }
            for (int i = 0; i < temp.Count; i++)
            {
                var p = temp[i];
                if (p == null) continue;
                if (KitShared.Num(KitShared.Get(p, "uid"), -1) == uid) return Loc(p, "temp", i);
                foreach (var it in KitShared.Get(p, "items") as List<object> ?? new List<object>())
                    if (it is Dictionary<string, object> item && KitShared.Num(KitShared.Get(item, "uid"), -1) == uid)
                        return EquipLoc(item, p);
            }
            foreach (var kv in board.Entries)
            {
                var p = kv.Value;
                if (KitShared.Num(KitShared.Get(p, "uid"), -1) == uid)
                    return new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["piece"] = p, ["area"] = "board", ["key"] = kv.Key,
                    };
                foreach (var it in KitShared.Get(p, "items") as List<object> ?? new List<object>())
                    if (it is Dictionary<string, object> item && KitShared.Num(KitShared.Get(item, "uid"), -1) == uid)
                        return EquipLoc(item, p);
            }
            return null;

            static Dictionary<string, object> Loc(Dictionary<string, object> piece, string area, int idx)
                => new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["piece"] = piece, ["area"] = area, ["idx"] = (double)idx,
                };
            static Dictionary<string, object> EquipLoc(Dictionary<string, object> piece, Dictionary<string, object> holder)
                => new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["piece"] = piece, ["area"] = "equipped", ["holder"] = holder,
                };
        }

        /// <summary>全部持有的干员棋：棋盘（阅读顺序）→ 手牌 → 临时区。</summary>
        public List<Dictionary<string, object>> AllChess()
        {
            var outp = new List<Dictionary<string, object>>();
            foreach (var e in MatchBoard.BoardOrder(board.Entries))
                if (Equals(KitShared.Get(e.piece, "kind"), "chess")) outp.Add(e.piece);
            foreach (var p in hand) if (p != null && Equals(KitShared.Get(p, "kind"), "chess")) outp.Add(p);
            foreach (var p in temp) if (p != null && Equals(KitShared.Get(p, "kind"), "chess")) outp.Add(p);
            return outp;
        }

        /// <summary>持有的干员棋位置，按合成消耗偏好排序：temp → hand（左→右）→ board（阅读顺序）。</summary>
        public List<Dictionary<string, object>> ChessLocations()
        {
            var outp = new List<Dictionary<string, object>>();
            for (int i = 0; i < temp.Count; i++)
                if (temp[i] != null && Equals(KitShared.Get(temp[i], "kind"), "chess"))
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["piece"] = temp[i], ["area"] = "temp", ["idx"] = (double)i,
                    });
            for (int i = 0; i < hand.Count; i++)
                if (hand[i] != null && Equals(KitShared.Get(hand[i], "kind"), "chess"))
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["piece"] = hand[i], ["area"] = "hand", ["idx"] = (double)i,
                    });
            foreach (var e in MatchBoard.BoardOrder(board.Entries))
                if (Equals(KitShared.Get(e.piece, "kind"), "chess"))
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["piece"] = e.piece, ["area"] = "board", ["key"] = MatchBoard.TileKey(e.r, e.c),
                    });
            return outp;
        }

        /// <summary>把一个定位到的棋子从容器里摘掉（无副作用）。</summary>
        public void Detach(Dictionary<string, object> loc)
        {
            if (loc == null) return;
            var area = KitShared.Get(loc, "area") as string;
            int idx = (int)KitShared.Num(KitShared.Get(loc, "idx"), -1);
            if (area == "hand") hand[idx] = null;
            else if (area == "temp")
            {
                temp[idx] = null;
                _tempDue.Remove((int)KitShared.Num(KitShared.Get(KitShared.Get(loc, "piece"), "uid"), -1));
            }
            else if (area == "board") board.Delete(KitShared.Get(loc, "key") as string);
            else if (area == "equipped")
            {
                var holder = KitShared.Get(loc, "holder") as Dictionary<string, object>;
                var items = KitShared.Get(holder, "items") as List<object>;
                if (items != null) items.Remove(KitShared.Get(loc, "piece"));
            }
        }

        /// <summary>放进手牌（右→左），放不下时进可扩展的临时区；返回 'hand' | 'temp' | null。</summary>
        public string Stow(Dictionary<string, object> piece, bool allowTemp = true, bool toTemp = false, double? preferIdx = null)
        {
            if (EquipHand) return StowSplit(piece, allowTemp, preferIdx);
            if (!toTemp)
            {
                if (preferIdx != null && MatchBoard.IsInteger(preferIdx.Value)
                    && preferIdx.Value >= 0 && preferIdx.Value < hand.Count && hand[(int)preferIdx.Value] == null)
                {
                    hand[(int)preferIdx.Value] = piece;
                    return "hand";
                }
                int i = MatchBoard.FreeSlot(hand.Cast<object>().ToList());
                if (i >= 0) { hand[i] = piece; return "hand"; }
                if (!allowTemp) return null;
            }
            int j = temp.Count > tempSize ? -1 : MatchBoard.FreeSlot(temp.Cast<object>().ToList());
            PutTemp(j >= 0 ? j : temp.Count, piece);
            return "temp";
        }

        /// <summary>规程的分配：装备进整备区可见行（右→左），棋子 / 召唤物进手牌；都满则进隐藏暂存。</summary>
        string StowSplit(Dictionary<string, object> piece, bool allowTemp, double? preferIdx)
        {
            bool item = Equals(KitShared.Get(piece, "kind"), "item");
            var row = item ? temp : hand;
            int size = item ? PlayerCommon.TEMP_SIZE : row.Count;
            int i = -1;
            if (preferIdx != null && MatchBoard.IsInteger(preferIdx.Value)
                && preferIdx.Value >= 0 && preferIdx.Value < size && row[(int)preferIdx.Value] == null)
                i = (int)preferIdx.Value;
            else
                i = HandSlot(KitShared.Get(piece, "kind") as string);
            if (i >= 0)
            {
                if (item) PutTemp(i, piece);
                else
                {
                    row[i] = piece;
                    _tempDue.Remove((int)KitShared.Num(KitShared.Get(piece, "uid"), -1));
                }
                return item ? "temp" : "hand";
            }
            if (!allowTemp) return null;
            PutTemp(Math.Max(PlayerCommon.TEMP_SIZE, temp.Count), piece);
            return "temp";
        }

        /// <summary>每次写进临时区都走这里（记下它的到期 prep；规程的装备行不过期也不提示）。</summary>
        public void PutTemp(int idx, Dictionary<string, object> piece)
        {
            while (temp.Count <= idx) temp.Add(null);
            temp[idx] = piece;
            int uid = (int)KitShared.Num(KitShared.Get(piece, "uid"), -1);
            if (EquipHand && idx < PlayerCommon.TEMP_SIZE)
            {
                _tempDue.Remove(uid);
                return;
            }
            _tempDue[uid] = TempDueNow();
            if (EquipHand) NoticeStash(piece);
        }

        /// <summary>`_noticeStash`：进暂存的提示（手牌 / 装备区已满）。</summary>
        void NoticeStash(Dictionary<string, object> piece)
        {
            string kind = KitShared.Get(piece, "kind") as string;
            string id = KitShared.Get(piece, "id") as string;
            var rec = kind == "item" ? gd.Item(id)
                : kind == "token" ? gd.Token(id) : FieldRecord(gd.Chess(id));
            object name = KitShared.Get(rec, "name") ?? id;
            m.Toast(this, "warn", I18n.Msg(kind == "item" ? "装备区已满，{name}进入暂存" : "手牌已满，{name}进入暂存",
                KitShared.M("name", I18n.Dn(name))));
            m.Toast(this, "warn", I18n.Msg("有空位时自动移入；休整期结束时仍在暂存的单位将被销毁"));
        }

        /// <summary>一件棋子进临时区的到期 prep：能立刻处理的这次 PREP 算当次，Ready 之后算下一次。</summary>
        public int TempDueNow() => prepsEnded + (m.Phase == "PREP" && ready ? 1 : 0);

        /// <summary>`offerDue(offer)`：这份奖励报价会在哪个 prep 的最后期限作废（缺省视为当前 / 下一个 prep）。</summary>
        public int OfferDue(Dictionary<string, object> offer)
        {
            var d = offer != null ? KitShared.Get(offer, "due") : null;
            return d is double dd && !double.IsNaN(dd) && !double.IsInfinity(dd) && Math.Floor(dd) == dd
                ? (int)dd : prepsEnded;
        }

        /// <summary>这件临时区棋子会在哪个 prep 的最后期限被处理（与 `prepsEnded` 比较；装备行 = ∞）。</summary>
        public double TempDue(Dictionary<string, object> piece)
        {
            if (piece != null && EquipHand && temp.Take(PlayerCommon.TEMP_SIZE).Contains(piece))
                return double.PositiveInfinity;
            if (piece != null)
            {
                int uid = (int)KitShared.Num(KitShared.Get(piece, "uid"), -1);
                if (_tempDue.TryGetValue(uid, out var due)) return due;
            }
            return prepsEnded;
        }

        /// <summary>溢出回收顺序：规程只看隐藏暂存；否则可见行从右到左，然后是隐藏队列。</summary>
        public List<Dictionary<string, object>> TempPieces()
        {
            var outp = new List<Dictionary<string, object>>();
            if (EquipHand)
            {
                for (int i = PlayerCommon.TEMP_SIZE; i < temp.Count; i++)
                    if (temp[i] != null) outp.Add(temp[i]);
                return outp;
            }
            for (int i = Math.Min(tempSize, temp.Count) - 1; i >= 0; i--) if (temp[i] != null) outp.Add(temp[i]);
            for (int i = tempSize; i < temp.Count; i++) if (temp[i] != null) outp.Add(temp[i]);
            return outp;
        }

        /// <summary>手牌空位自动接走溢出（每次重算都跑）；返回移进常规手牌的数量。</summary>
        public int FillHandFromTemp()
        {
            if (EquipHand) return FillSplitHand();
            int moved = 0;
            var indices = new List<int>();
            for (int i = 0; i < tempSize; i++) indices.Add(tempSize - 1 - i);
            for (int i = 0; i < Math.Max(0, temp.Count - tempSize); i++) indices.Add(tempSize + i);
            foreach (var j in indices)
            {
                if (j < 0 || j >= temp.Count) continue;
                var p = temp[j];
                if (p == null) continue;
                int i = MatchBoard.FreeSlot(hand.Cast<object>().ToList());
                if (i < 0) break;
                Detach(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["piece"] = p, ["area"] = "temp", ["idx"] = (double)j,
                });
                hand[i] = p;
                moved++;
            }
            if (temp.Count > tempSize)
            {
                var pending = TempPieces();
                temp = Enumerable.Repeat<Dictionary<string, object>>(null, tempSize).ToList();
                for (int i = 0; i < pending.Count; i++)
                {
                    int at = i < tempSize ? tempSize - 1 - i : i;
                    while (temp.Count <= at) temp.Add(null);
                    temp[at] = pending[i];
                }
            }
            return moved;
        }

        /// <summary>规程的补位：暂存按到达顺序回到各自那一行，一行满不挡另一行（`_fillSplitHand`）。</summary>
        int FillSplitHand()
        {
            int moved = 0;
            for (int j = PlayerCommon.TEMP_SIZE; j < temp.Count; j++)
            {
                var p = temp[j];
                if (p == null) continue;
                string kind = KitShared.Get(p, "kind") as string;
                int i = HandSlot(kind);
                if (i < 0) continue;
                Detach(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["piece"] = p, ["area"] = "temp", ["idx"] = (double)j,
                });
                if (kind == "item") PutTemp(i, p);
                else hand[i] = p;
                moved++;
            }
            var head = temp.Take(Math.Min(PlayerCommon.TEMP_SIZE, temp.Count)).ToList();
            var tail = temp.Skip(PlayerCommon.TEMP_SIZE).Where(x => x != null).ToList();
            temp = head.Concat(tail).ToList();
            return moved;
        }

        /// <summary>棋子本回合的计数（piece.meta.round）。</summary>
        public double PieceRoundCount(Dictionary<string, object> piece, string key)
        {
            var meta = KitShared.Get(piece, "meta") as Dictionary<string, object>;
            var rc = KitShared.Get(meta, "round") as Dictionary<string, object>;
            if (rc == null || KitShared.Num(KitShared.Get(rc, "r"), double.NaN) != m.Round) return 0;
            var n = KitShared.Get(rc, "n") as Dictionary<string, object>;
            var v = n != null && n.TryGetValue(key, out var raw) ? raw : null;
            double num = MatchBoard.JsNumber(v);
            return double.IsNaN(num) || double.IsInfinity(num) ? 0 : num;
        }

        /// <summary>给棋子本回合的计数加 n；返回新值。</summary>
        public double BumpPieceRoundCount(Dictionary<string, object> piece, string key, double n = 1)
        {
            if (piece == null || key == null || double.IsNaN(n) || double.IsInfinity(n)) return 0;
            if (!(KitShared.Get(piece, "meta") is Dictionary<string, object> meta))
            {
                meta = new Dictionary<string, object>(StringComparer.Ordinal);
                piece["meta"] = meta;
            }
            double v = PieceRoundCount(piece, key) + n;
            var rc = KitShared.Get(meta, "round") as Dictionary<string, object>;
            if (rc == null || KitShared.Num(KitShared.Get(rc, "r"), double.NaN) != m.Round)
            {
                rc = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["r"] = (double)m.Round, ["n"] = new Dictionary<string, object>(StringComparer.Ordinal),
                };
                meta["round"] = rc;
            }
            ((Dictionary<string, object>)rc["n"])[key] = v;
            return v;
        }

        /// <summary>把棋子占用的副本还回池（自选的还回这位玩家自己的库存）。</summary>
        public void ReturnCopies(Dictionary<string, object> piece)
        {
            if (piece != null && Equals(KitShared.Get(piece, "kind"), "chess")
                && KitShared.Num(KitShared.Get(piece, "poolCopies"), 0) > 0)
            {
                var baseId = gd.BaseIdOf(KitShared.Get(piece, "id") as string);
                PoolOf(baseId)?.Give(baseId, (int)KitShared.Num(KitShared.Get(piece, "poolCopies"), 0));
                piece["poolCopies"] = 0.0;
            }
        }

        /// <summary>移除某个干员持有的全部召唤物（棋盘 / 手牌 / 临时区）。</summary>
        public void RemoveTokensOf(double ownerUid)
        {
            foreach (var key in board.Keys.ToList())
            {
                var p = board.Get(key);
                if (Equals(KitShared.Get(p, "kind"), "token") && KitShared.Num(KitShared.Get(p, "ownerUid"), -1) == ownerUid)
                    board.Delete(key);
            }
            for (int i = 0; i < hand.Count; i++)
                if (hand[i] != null && Equals(KitShared.Get(hand[i], "kind"), "token")
                    && KitShared.Num(KitShared.Get(hand[i], "ownerUid"), -1) == ownerUid) hand[i] = null;
            for (int i = 0; i < temp.Count; i++)
                if (temp[i] != null && Equals(KitShared.Get(temp[i], "kind"), "token")
                    && KitShared.Num(KitShared.Get(temp[i], "ownerUid"), -1) == ownerUid) temp[i] = null;
        }

        /// <summary>某干员持有的某种召唤物份数（场上的 + 手牌 / 临时区的堆叠）。</summary>
        public double TokenCountOf(double ownerUid, string tokenId)
        {
            bool Mine(Dictionary<string, object> p) => p != null
                && Equals(KitShared.Get(p, "kind"), "token")
                && KitShared.Num(KitShared.Get(p, "ownerUid"), -1) == ownerUid
                && Equals(KitShared.Get(p, "id"), tokenId);
            double n = 0;
            foreach (var p in board.Values) if (Mine(p)) n += CountOf(p);
            foreach (var p in hand) if (Mine(p)) n += CountOf(p);
            foreach (var p in temp) if (Mine(p)) n += CountOf(p);
            return n;
        }

        /// <summary>只对受影响的干员核对棋盘 / 手牌 / 临时区的召唤物（§36.15）。</summary>
        public void ReconcileTokensFor(Dictionary<string, object> owner)
        {
            var rec = gd.Chess(KitShared.Get(owner, "id") as string);
            bool deployed = board.Values.Any(p => ReferenceEquals(p, owner));
            var stock = deployed && rec != null && !FieldsStandIn(rec)
                ? gd.PlaceableTokens(KitShared.Get(owner, "id") as string, LoadoutFor(rec)) : new List<Dictionary<string, object>>();
            var remaining = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var s in stock)
                remaining[(string)KitShared.Get(s, "tokenId")] = KitShared.Num(KitShared.Get(s, "count"));
            var locations = new List<Dictionary<string, object>>();
            foreach (var e in MatchBoard.BoardOrder(board.Entries))
                locations.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["piece"] = e.piece, ["area"] = "board", ["key"] = MatchBoard.TileKey(e.r, e.c),
                });
            for (int i = 0; i < hand.Count; i++)
                locations.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["piece"] = hand[i], ["area"] = "hand", ["idx"] = (double)i,
                });
            for (int i = 0; i < temp.Count; i++)
                locations.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["piece"] = temp[i], ["area"] = "temp", ["idx"] = (double)i,
                });
            double ownerUid = KitShared.Num(KitShared.Get(owner, "uid"), -1);
            foreach (var loc in locations)
            {
                var p = KitShared.Get(loc, "piece") as Dictionary<string, object>;
                if (p == null || !Equals(KitShared.Get(p, "kind"), "token")
                    || KitShared.Num(KitShared.Get(p, "ownerUid"), -1) != ownerUid) continue;
                string id = KitShared.Get(p, "id") as string;
                remaining.TryGetValue(id, out var left);
                double keep = Math.Min(CountOf(p), left);
                if (keep > 0)
                {
                    p["count"] = keep;
                    remaining[id] = left - keep;
                }
                else Detach(loc);
            }
            if (deployed) GrantTokensFor(owner);
        }

        /// <summary>干员在场：把可部署的召唤物送进手牌（每种一份堆叠，补到部署上限）。</summary>
        public void GrantTokensFor(Dictionary<string, object> owner)
        {
            var rec = owner != null && Equals(KitShared.Get(owner, "kind"), "chess")
                ? gd.Chess(KitShared.Get(owner, "id") as string) : null;
            if (rec == null) return;
            if (FieldsStandIn(rec)) return;
            double ownerUid = KitShared.Num(KitShared.Get(owner, "uid"), -1);
            foreach (var s in gd.PlaceableTokens(KitShared.Get(owner, "id") as string, LoadoutFor(rec)))
            {
                string tokenId = KitShared.Get(s, "tokenId") as string;
                double count = KitShared.Num(KitShared.Get(s, "count"));
                double missing = count - TokenCountOf(ownerUid, tokenId);
                if (missing <= 0) continue;
                var stack = hand.Concat(temp).FirstOrDefault(p => p != null
                    && Equals(KitShared.Get(p, "kind"), "token")
                    && KitShared.Num(KitShared.Get(p, "ownerUid"), -1) == ownerUid
                    && Equals(KitShared.Get(p, "id"), tokenId));
                if (stack != null) { stack["count"] = CountOf(stack) + missing; continue; }
                var t = NewPiece("token", tokenId, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["count"] = missing, ["ownerUid"] = ownerUid,
                });
                Stow(t, allowTemp: true);
            }
        }

        // ---- player/basics.js ----------------------------------------------------------------------------------------
        public bool IsHumanActive => !isBot && !left;
        /// <summary>引擎替这个座位行动（AI 队友 / AI 托管 / 离开的人类已被淘汰）。</summary>
        public bool BotControlled => isBot || left || autoplay;

        public int DeployCap => Math.Max(1, Math.Max(gd.DeployCap + deployCapBonus, deployCapMin));
        public int DeployCount => board.Values.Count(p => Equals(KitShared.Get(p, "kind"), "chess"));
        /// <summary>`equipHand`（规程）：手牌只放棋子 / 召唤物，整备区可见行只放装备。</summary>
        public bool EquipHand => gd != null && gd.EquipHand;
        public bool TempEmpty => temp.Select((x, i) => (EquipHand && i < PlayerCommon.TEMP_SIZE) || x == null)
            .All(v => v);
        /// <summary>规程（官方截图 2026-11-27）：暂存溢出不再阻止「准备就绪」。</summary>
        public bool TempBlocksReady => !TempEmpty && !(gd != null && gd.RegulationLayers);

        /// <summary>这件牌该去的常规空位：规程下装备看整备区可见行，其余看手牌（`player/pieces.js handSlot`）。</summary>
        public int HandSlot(string kind)
        {
            if (EquipHand && kind == "item")
                return MatchBoard.FreeSlot(temp.Take(PlayerCommon.TEMP_SIZE).Cast<object>().ToList());
            return MatchBoard.FreeSlot(hand.Cast<object>().ToList());
        }

        /// <summary>
        /// 替换干员调试（DESIGN §16）与逐干员的潜能 / 练度（0.2.2；`hasOps=false` = 不改）。
        /// 检查不过返回 false（什么都不改）；bot 恒 false。
        /// </summary>
        public bool SetLoadout(Dictionary<string, object> loadout, object ops = null, bool hasOps = false, bool merge = false)
        {
            if (isBot) return false;
            Dictionary<string, object> opsRes = null;
            if (hasOps)
            {
                var raw = new Dictionary<string, object>(StringComparer.Ordinal);
                if (ops is Dictionary<string, object> od)
                {
                    foreach (var kv in od)
                    {
                        if (!(kv.Value is Dictionary<string, object> e)) continue;
                        var x = new Dictionary<string, object>(StringComparer.Ordinal);
                        if (MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(e, "potential"))))
                            x["potential"] = KitShared.Get(e, "potential");
                        if (MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(e, "cultivate"))))
                            x["cultivate"] = KitShared.Get(e, "cultivate");
                        if (x.Count > 0) raw[kv.Key] = x;
                    }
                }
                var rawGd = gd.Raw as Dictionary<string, object>;
                var ids = ProtocolExtras.CultivationCharIds(KitShared.Get(rawGd, "chess"), KitShared.Get(rawGd, "backups"));
                opsRes = LoadoutModel.CheckLoadoutOps(raw, id => ids.Contains(id),
                    id => ProtocolExtras.CharPotentialChanges(gd.Raw, id));
                if (!(opsRes != null && KitShared.Get(opsRes, "ok") is bool ok && ok))
                {
                    m.Warn("[match " + m.RoomCode + "] operator settings of " + playerId + " ignored: "
                        + (opsRes == null ? "null" : Convert.ToString(KitShared.Get(opsRes, "detail"))));
                    return false;
                }
            }
            var entries = new Dictionary<string, object>(StringComparer.Ordinal);
            if (loadout != null)
            {
                foreach (var kv in loadout)
                {
                    if (!(kv.Value is Dictionary<string, object> e)) continue;
                    var x = new Dictionary<string, object>(StringComparer.Ordinal);
                    if (MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(e, "skill"))))
                        x["skill"] = KitShared.Get(e, "skill");
                    if (KitShared.Get(e, "module") is string mod) x["module"] = mod;
                    if (x.Count == 0) continue;
                    entries[kv.Key] = x;
                }
            }
            var res = LoadoutModel.CheckLoadout(entries, id => gd.Chess(id));
            if (!(res != null && KitShared.Get(res, "ok") is bool rok && rok))
            {
                m.Warn("[match " + m.RoomCode + "] loadout of " + playerId + " ignored: "
                    + (res == null ? "null" : Convert.ToString(KitShared.Get(res, "detail"))));
                return false;
            }
            var outLoadout = merge ? new Dictionary<string, object>(this.loadout, StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            if (merge) foreach (var id in entries.Keys) outLoadout.Remove(id);
            foreach (var kv in KitShared.Get(res, "loadout") as Dictionary<string, object> ?? new Dictionary<string, object>())
            {
                var e = kv.Value as Dictionary<string, object>;
                outLoadout[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skill"] = KitShared.Get(e, "skill"),
                    ["module"] = KitShared.Get(e, "module"),
                };
            }
            this.loadout = outLoadout;
            if (opsRes != null)
            {
                var o = merge ? new Dictionary<string, object>(this.ops, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                if (merge && ops is Dictionary<string, object> mergeOps)
                    foreach (var id in mergeOps.Keys) o.Remove(id);
                foreach (var kv in KitShared.Get(opsRes, "ops") as Dictionary<string, object> ?? new Dictionary<string, object>())
                {
                    var e = kv.Value as Dictionary<string, object>;
                    o[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["potential"] = KitShared.Get(e, "potential"),
                        ["cultivate"] = KitShared.Get(e, "cultivate"),
                    };
                }
                this.ops = o;
            }
            return true;
        }

        /// <summary>这条记录的外观键：有效本体的 charId，否则 null（docs/SKINS.md）。</summary>
        public string SkinCharIdOf(object rec)
        {
            var r = FieldRecord(rec is string id ? gd.Chess(id) : rec as Dictionary<string, object>);
            return KitShared.Get(r, "charId") is string c && c.Length > 0 ? c : null;
        }

        /// <summary>这位玩家对这条记录使用的外观（docs/SKINS.md）；`charId` 优先。</summary>
        public string SkinFor(Dictionary<string, object> rec, string charId = null)
        {
            var skins = this.skins;
            if (skins == null) return null;
            string key = !string.IsNullOrEmpty(charId) ? charId : SkinCharIdOf(rec);
            if (key == null) return null;
            var v = KitShared.Get(skins, key) as string;
            return string.IsNullOrEmpty(v) ? null : v;
        }

        /// <summary>替换皮肤选择 `{ charId: skinId }`；不合法整份拒绝（什么都不改）。</summary>
        public bool SetSkins(Dictionary<string, object> skins)
        {
            if (isBot) return false;
            var ids = ProtocolExtras.OperatorCharIds(gd.Raw);
            var res = ProtocolExtras.CheckSkinSelection(skins, id => ids.Contains(id));
            if (!(KitShared.Get(res, "ok") is bool ok && ok)) return false;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in KitShared.Get(res, "skins") as Dictionary<string, object> ?? new Dictionary<string, object>())
                outp[kv.Key] = kv.Value;
            this.skins = outp;
            return true;
        }

        /// <summary>这条记录在玩家潜能 / 练度下的取值（补位 / 原型自选为 null）。</summary>
        public (double potential, double cultivate)? CultivationFor(Dictionary<string, object> chessRecord)
        {
            if (chessRecord == null || FieldsStandIn(chessRecord)) return null;
            var rec = Truthy(KitShared.Get(chessRecord, "isDiy")) && KitShared.Get(chessRecord, "chessId") is string cid
                ? gd.Chess(cid) ?? chessRecord : chessRecord;
            return Potential.CultivationOf(rec, ops);
        }

        /// <summary>这条记录在这位玩家的 loadout 下使用的技能 / 模组（补位用补位记录，自选用挑中记录）。</summary>
        public Func<Dictionary<string, object>, Dictionary<string, object>> LoadoutForHook;
        public Dictionary<string, object> LoadoutFor(Dictionary<string, object> chessRecord)
        {
            if (LoadoutForHook != null) return LoadoutForHook(chessRecord);
            if (FieldsStandIn(chessRecord))
            {
                var stand = gd.StandIn(KitShared.Get(chessRecord, "chessId") as string);
                var (sk0, mod0) = ProtocolLoadout.Resolve(null, stand,
                    id => (object)(gd.StandIn(id as string) ?? gd.Chess(id as string)));
                return KitShared.M("skillIndex", sk0, "moduleId", mod0, "potential", null, "cultivate", null);
            }
            var rec = Truthy(KitShared.Get(chessRecord, "isDiy")) && KitShared.Get(chessRecord, "chessId") is string cid
                ? gd.Chess(cid) ?? chessRecord : chessRecord;
            var cv = CultivationFor(chessRecord);
            var (sk, mod) = ProtocolLoadout.Resolve(loadout, rec, id => (object)gd.Chess(id as string));
            return KitShared.M("skillIndex", sk, "moduleId", mod,
                "potential", cv?.potential, "cultivate", cv?.cultivate);
        }

        /// <summary>替换「未持有」清单（补位）；格式不对返回 false（什么都不改）。</summary>
        public bool SetNotOwned(object list)
        {
            if (isBot) return false;
            var res = OwnershipModel.CheckNotOwned(list, id => gd.Chess(id));
            if (!(res != null && KitShared.Get(res, "ok") is bool ok && ok))
            {
                m.Warn("[match " + m.RoomCode + "] not-owned list of " + playerId + " ignored: "
                    + (res == null ? "null" : Convert.ToString(KitShared.Get(res, "detail"))));
                return false;
            }
            var ids = new List<string>();
            foreach (var raw in KitShared.Get(res, "notOwned") as List<object> ?? new List<object>())
                if (raw is string id && gd.StandIn(id) != null) ids.Add(id);
            standIns = ids;
            _standInSet = new HashSet<string>(ids, StringComparer.Ordinal);
            return true;
        }

        /// <summary>这位玩家对这一条记录是不是以补位身份上场（普通 / 精锐都一样）。</summary>
        public bool FieldsStandIn(Dictionary<string, object> rec)
        {
            if (_standInSet == null || _standInSet.Count == 0 || rec == null) return false;
            var r = rec;
            if (!(KitShared.Get(r, "chessId") is string chessId)) return false;
            var baseOrChess = KitShared.Get(r, "baseId") as string ?? chessId;
            return _standInSet.Contains(baseOrChess) && gd.StandIn(chessId) != null;
        }

        /// <summary>这条记录实际上场的本体（补位记录 / 自选记录 / 它自己）。</summary>
        public Dictionary<string, object> FieldRecord(Dictionary<string, object> rec)
        {
            if (rec != null && FieldsStandIn(rec))
                return gd.StandIn(KitShared.Get(rec, "chessId") as string) ?? rec;
            if (rec != null && Truthy(KitShared.Get(rec, "isDiy")) && !Truthy(KitShared.Get(rec, "diyFor"))
                && KitShared.Get(rec, "chessId") is string cid)
                return gd.Chess(cid) ?? rec;
            return rec;
        }

        /// <summary>这位棋手现在布阵的那块场地的每格部署类别（缓存到场地变了为止）。</summary>
        public Dictionary<string, string> DeployMap()
        {
            string field = m.DeployFieldOf(this);
            if (_deployMap != null && _deployField != null && _deployField != field)
            {
                _deployMap = null;
                _legalityStale = true;
            }
            if (_deployMap == null) _deployMap = m.DeployMapFor(this, field);
            _deployField = field;
            return _deployMap;
        }

        /// <summary>棋盘地形变了：合法性的重判推迟到下一次重算（一张卡改多格时不会中途搬家）。</summary>
        public void InvalidateDeployMap()
        {
            _deployMap = null;
            _legalityStale = true;
        }

        /// <summary>地形 / 场地变化后，站在已不合法格上的棋子像撤退一样撤回整备区；返回搬动的数量。</summary>
        public int EvictIllegal()
        {
            _legalityStale = false;
            var names = new List<string>();
            int moved = 0;
            foreach (var kind in new[] { "chess", "token" })
            {
                foreach (var e in MatchBoard.BoardOrder(board.Entries))
                {
                    if (!Equals(KitShared.Get(e.piece, "kind"), kind)) continue;
                    if (Legal(e.piece, (int)e.r, (int)e.c)) continue;
                    var key = MatchBoard.TileKey(e.r, e.c);
                    board.Delete(key);
                    bool ok = kind == "chess" ? Stow(e.piece, allowTemp: true) != null : ReturnToken(e.piece);
                    if (!ok) { board.Set(key, e.piece); continue; }
                    moved++;
                    if (kind == "chess")
                    {
                        RemoveTokensOf(KitShared.Num(KitShared.Get(e.piece, "uid"), -1));
                        var rec = gd.Chess(KitShared.Get(e.piece, "id") as string);
                        names.Add(KitShared.Get(rec, "name") is string nm ? nm : KitShared.Get(e.piece, "id") as string);
                    }
                }
            }
            if (names.Count > 0)
                m.Toast(this, "warn", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["msgid"] = "地形变化：{names}无法停留在原位置，已撤回整备区",
                    ["params"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["names"] = names.Select(n => (object)KitShared.M("dn", n)).ToList(),
                    },
                });
            return moved;
        }

        public void Dirty() => m.MarkPrivate(this);

        /// <summary>`this.recompute()`（player/round.js）：合法性、越界召唤物、临时区补位与盟约重算；钩子可覆盖。</summary>
        public Action RecomputeHook;
        public void Recompute()
        {
            if (RecomputeHook != null) { RecomputeHook(); return; }
            RecomputeReal();
        }

        // 棋子获得 / 合成要用的挂点（后续批次填上）
        /// <summary>`hasTraitFor(gd, charId)`：这个干员有没有「获得时」特质（effectsMeta 的移植）。</summary>
        public Func<string, bool> HasTraitForHook;
        /// <summary>`this.mainPool().roll(rngShop, opts)`（player/rules.js）。</summary>
        public Func<MatchPool.SharedPool.RollOpts, string> RollMainPoolHook;
        /// <summary>`this.diyStockEntries()`（player/diy.js）。</summary>
        public Func<List<KeyValuePair<string, MatchPool.SharedPool.Entry>>> DiyStockEntriesHook;
        /// <summary>`m.rngShop`。</summary>
        public Rng ShopRng;
        /// <summary>`m.tickerFor(kind, args, extra)`。</summary>
        public Action<string, List<object>, Dictionary<string, object>> TickerForHook;
        /// <summary>`onMerge(m, ps, info)`（botEmotes.js）。</summary>
        public Action<MatchPlayerState, Dictionary<string, object>> BotEmoteOnMergeHook;
        /// <summary>`this.mainPool()`（player/rules.js）；未填时用 `m.MainPool`。</summary>
        public Func<MatchPool.SharedPool> MainPoolHook;
        /// <summary>`this.diyRollEntries()`（player/diy.js）；未填时没有自选库存。</summary>
        public Func<List<KeyValuePair<string, MatchPool.SharedPool.Entry>>> DiyRollEntriesHook;
        /// <summary>`computeBonds(gd, ps)`（bondsMeta.js）；未填时读 `bonds` 现有状态。</summary>
        public Func<Dictionary<string, object>> ComputeBondsHook;
        /// <summary>`this.diyPickOf(id)`（player/diy.js）；未填 = 没有自选编队。</summary>
        public Func<string, Dictionary<string, object>> DiyPickOfHook;
        /// <summary>`this.diyStock.has(id)`（player/diy.js）。</summary>
        public Func<string, bool> DiyStockHasHook;
        /// <summary>`this.diyStock`（player/diy.js 的自选库存池）。</summary>
        public Func<string, IPiecePool> DiyStockPoolHook;
        /// <summary>测试房间排队的下一份商店（`g.test shop`）。</summary>
        public List<object> _testShopNext;
        /// <summary>`_activeBondIds` 的缓存键（`bonds` 对象身份）。</summary>
        public object _biasBondsAt;
        public HashSet<string> _biasBonds;
        /// <summary>`_deferItemMerge`：休整期结束时获得的装备先压着不合（effectsMeta 的 onPrepEnd）。</summary>
        public int _deferItemMerge;
        /// <summary>`ps._lastPriv`：上一次发出去的 m.private（JSON 文本，去重用）。</summary>
        public string _lastPriv;
        /// <summary>`ps._prepScoutSig`（watch.js：备战期侦察推送的去重签名）。</summary>
        public string _prepScoutSig;
        PlatformDataView _platformData;

        // ---- IMatchWatchPlayer（watch.js 的读面） ---------------------------------------------------------------------
        string IMatchWatchPlayer.PlayerId => playerId;
        bool IMatchWatchPlayer.IsBot => isBot;
        bool IMatchWatchPlayer.Left => left;
        bool IMatchWatchPlayer.Alive => alive;
        bool IMatchWatchPlayer.Connected => connected;
        bool IMatchWatchPlayer.Spectator => spectator;
        string IMatchWatchPlayer.PrepScoutSig { get => _prepScoutSig; set => _prepScoutSig = value; }

        // ---- IMatchPlatformPlayer（platform.js 的对局中调配 / 助战 / 皮肤） --------------------------------------------
        /// <summary>`ps.gd` 的内容表视图（`platform.js` 只读 `ps.gd.chess`）。</summary>
        sealed class PlatformDataView : IMatchPlatformData
        {
            readonly IMatchGameData gd;
            public PlatformDataView(IMatchGameData gd) { this.gd = gd; }
            public Dictionary<string, object> Chess(string id) => gd.Chess(id);
        }

        string IMatchPlatformPlayer.PlayerId => playerId;
        string IMatchPlatformPlayer.Name => name;
        bool IMatchPlatformPlayer.IsBot => isBot;
        bool IMatchPlatformPlayer.Left { get => left; set => left = value; }
        bool IMatchPlatformPlayer.Connected { get => connected; set => connected = value; }
        bool IMatchPlatformPlayer.Ready => ready;
        bool IMatchPlatformPlayer.Spectator => spectator;
        bool IMatchPlatformPlayer.Autoplay { get => autoplay; set => autoplay = value; }
        bool IMatchPlatformPlayer.Alive => alive;
        double IMatchPlatformPlayer.Lp { get => lp; set => lp = value; }
        string IMatchPlatformPlayer.BandId { get => bandId; set => bandId = value; }
        IMatchPlatformData IMatchPlatformPlayer.Data => _platformData ??= new PlatformDataView(gd);
        bool IMatchPlatformPlayer.SetLoadout(Dictionary<string, object> loadout, object ops, bool merge)
            => SetLoadout(loadout, ops, hasOps: ops != null, merge: merge);
        bool IMatchPlatformPlayer.SetSkins(object skins)
            => skins == null ? SetSkins((Dictionary<string, object>)null)
                : skins is Dictionary<string, object> map && SetSkins(map);
        List<Dictionary<string, object>> IMatchPlatformPlayer.AllChess() => AllChess();
        Dictionary<string, object> IMatchPlatformPlayer.LoadoutFor(Dictionary<string, object> rec) => LoadoutFor(rec);
        void IMatchPlatformPlayer.ReconcileTokensFor(Dictionary<string, object> owner) => ReconcileTokensFor(owner);
        void IMatchPlatformPlayer.Recompute() => Recompute();
        void IMatchPlatformPlayer.ResetLastPriv() => _lastPriv = null;
        void IMatchPlatformPlayer.Eliminate(int passedRound) => Eliminate(passedRound);

        // ---- IMatchVotePlayer（setupVote.js 的整局重抽） -------------------------------------------------------------
        string IMatchVotePlayer.PlayerId => playerId;
        bool IMatchVotePlayer.IsBot => isBot;
        bool IMatchVotePlayer.Left => left;
        bool IMatchVotePlayer.Connected => connected;
        bool IMatchVotePlayer.BotControlled => BotControlled;
        object IMatchVotePlayer.DiyStock { get => diyStock; set => diyStock = value as MatchDiyStock; }
        List<string> IMatchVotePlayer.DiyBanned { get => diyBanned; set => diyBanned = value; }
        bool IMatchVotePlayer.InfoReady { get => infoReady; set => infoReady = value; }
        void IMatchVotePlayer.InvalidateDeployMap() => InvalidateDeployMap();

        // ---- IMatchIntentPlayer（intents.js 的 g.* 备战意图） ---------------------------------------------------------
        static object IGet(object o, string k) => KitShared.Get(o, k);
        /// <summary>`Number(x)` 后取整（非整数 ⇒ −1，与 JS 的 `Number.isInteger` 门禁同向）。</summary>
        static int IInt(object v)
            => MatchBoard.IsInteger(MatchBoard.JsNumber(v)) ? (int)MatchBoard.JsNumber(v) : -1;
        static double INum(object v) => KitShared.Num(v, double.NaN);

        string IMatchIntentPlayer.PlayerId => playerId;
        bool IMatchIntentPlayer.Alive => alive;
        bool IMatchIntentPlayer.InfoReady { get => infoReady; set => infoReady = value; }
        Dictionary<string, object> IMatchIntentPlayer.Buy(object slot) => Buy(IInt(slot));
        Dictionary<string, object> IMatchIntentPlayer.UseCommand(object effectId, object target)
            => MatchBandCommands.UseCommand(this, effectId as string, target as Dictionary<string, object>);
        Dictionary<string, object> IMatchIntentPlayer.PickCommand(object choiceId, object idx)
            => MatchBandCommands.PickCommandDraft(this, choiceId as string, IInt(idx));

        /// <summary>0.4 `player/commands.js autoPickCommands`：排队的指令草稿用 rng 逐个选掉（最多 16 份）。</summary>
        public void AutoPickCommands()
        {
            int guard = 0;
            while (commandDrafts != null && commandDrafts.Count > 0 && guard++ < 16)
            {
                var draft = commandDrafts[0];
                int n = draft.cards != null ? draft.cards.Count : 0;
                var rng = m?.MetaRng;
                int idx = rng != null && n > 0 ? (int)rng.Int(n) : 0;
                var res = MatchBandCommands.PickCommandDraft(this, draft.id, idx);
                if (!Json.Truthy(KitShared.Get(res, "ok"))) break;
            }
        }
        Dictionary<string, object> IMatchIntentPlayer.Refresh() => Refresh();
        Dictionary<string, object> IMatchIntentPlayer.Freeze() => Freeze();
        Dictionary<string, object> IMatchIntentPlayer.LevelUp() => LevelUp();
        Dictionary<string, object> IMatchIntentPlayer.Sell(object uid) => Sell(INum(uid));
        Dictionary<string, object> IMatchIntentPlayer.Move(object uid, object to, object dir)
            => Move(INum(uid), to as Dictionary<string, object>, dir);
        Dictionary<string, object> IMatchIntentPlayer.Equip(object itemUid, object targetUid, object replaceUid)
            => Equip(INum(itemUid), INum(targetUid), replaceUid == null ? (double?)null : INum(replaceUid));
        Dictionary<string, object> IMatchIntentPlayer.UseArt(object itemUid, object row, object col, object dir)
            => UseArt(INum(itemUid), row, col, dir);
        Dictionary<string, object> IMatchIntentPlayer.Destroy(object uid) => Destroy(INum(uid));
        Dictionary<string, object> IMatchIntentPlayer.Unequip(object itemUid) => Unequip(INum(itemUid));
        Dictionary<string, object> IMatchIntentPlayer.PickReward(object idx) => PickReward(IInt(idx));
        Dictionary<string, object> IMatchIntentPlayer.SetReady(bool ready) => SetReady(ready);

        // ---- player/acquire.js（棋子侧）-------------------------------------------------------------------------------
        /// <summary>获得一名干员（购买 / 奖励 / 效果发放）；凑满一份就立刻合成。</summary>
        public Dictionary<string, object> AcquireChess(string chessId, string source = "grant",
            bool toTemp = false, bool fromPool = true, bool silent = false)
        {
            var rec = gd.Chess(chessId);
            if (rec == null || (Truthy(KitShared.Get(rec, "isDiy")) && !Truthy(KitShared.Get(rec, "diyFor")))
                || m.BondChoiceOpen || m.ChessExcluded(rec)) return null;
            var baseId = gd.BaseIdOf(chessId);
            int need = Truthy(KitShared.Get(rec, "isGolden")) ? gd.GoldenCopies : 1;
            int taken = fromPool ? (PoolOf(baseId)?.Take(baseId, need, true) ?? 0) : 0;
            var piece = NewPiece("chess", chessId, KitShared.M("poolCopies", (double)taken));
            roundStats.TryGetValue("gainedChess", out var gc);
            roundStats["gainedChess"] = KitShared.Num(gc) + 1;
            var owned = piece;
            if (!Truthy(KitShared.Get(rec, "isGolden")) && CompletesChessMerge(chessId))
            {
                owned = MergeChess(baseId, piece);
                if (owned == null) return null;
            }
            else
            {
                Stow(piece, allowTemp: true, toTemp: toTemp);
            }
            Recompute();
            if (HasTraitForHook != null && HasTraitForHook(KitShared.Get(rec, "charId") as string))
                m.Dispatch(this, "onTraitGain", KitShared.M("piece", piece, "kind", "chess", "source", source));
            if (!silent) m.Dispatch(this, "onGain", KitShared.M("piece", owned, "kind", "chess", "source", source));
            Recompute();
            return owned;
        }

        /// <summary>把 `need` 个普通副本合成精锐：落在被消耗副本的格子上（都没有就进手牌 / 临时区）。</summary>
        public Dictionary<string, object> MergeChess(string baseId, Dictionary<string, object> incoming)
        {
            var auditCap = Audit?.CaptureMerge(this, baseId);
            int need = MergeNeedFor(baseId, incoming);
            var goldenId = gd.GoldenIdOf(baseId);
            if (!(need > 1) || goldenId == null) return null;
            var locs = ChessLocations().Where(l =>
            {
                var p = KitShared.Get(l, "piece") as Dictionary<string, object>;
                return !gd.IsGolden(KitShared.Get(p, "id") as string) && gd.BaseIdOf(KitShared.Get(p, "id") as string) == baseId;
            }).ToList();
            var consumed = new List<Dictionary<string, object>>();
            if (incoming != null) consumed.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["piece"] = incoming, ["area"] = "new",
            });
            foreach (var l in locs)
            {
                if (consumed.Count >= need) break;
                consumed.Add(l);
            }
            if (consumed.Count < need) return null;
            double copies = 0;
            var items = new List<Dictionary<string, object>>();
            foreach (var l in consumed)
            {
                var p = KitShared.Get(l, "piece") as Dictionary<string, object>;
                copies += KitShared.Num(KitShared.Get(p, "poolCopies"), 0);
                if (!Equals(KitShared.Get(l, "area"), "new")) Detach(l);
                RemoveTokensOf(KitShared.Num(KitShared.Get(p, "uid"), -1));
                foreach (var raw in KitShared.Get(p, "items") as List<object> ?? new List<object>())
                    if (raw is Dictionary<string, object> it) items.Add(it);
                p["items"] = new List<object>();
            }
            copies += PoolOf(baseId)?.Take(baseId, (int)Math.Max(0, gd.GoldenCopies - copies), true) ?? 0;
            var elite = NewPiece("chess", goldenId, KitShared.M("poolCopies", copies));
            foreach (var l in consumed)
                if (!Equals(KitShared.Get(l, "area"), "new"))
                    ((Dictionary<string, object>)KitShared.Get(l, "piece"))["mergedInto"] = KitShared.Get(elite, "uid");
            var deployed = consumed
                .Where(l => KitShared.Get(l, "key") is string k && !board.Has(k))
                .Select(l => KitShared.M("key", KitShared.Get(l, "key"),
                    "dir", MatchBoard.PieceDir(KitShared.Get(l, "piece") as Dictionary<string, object>)))
                .ToList();
            DeployMap();   // JS: `this.deployMap() && this._deployField`
            var tile = MatchBoard.MergeTile(deployed, (r, c) => Legal(elite, r, c));
            string where;
            if (tile != null)
            {
                elite["dir"] = MatchBoard.ParseDir(KitShared.Get(tile, "dir")) ?? "RIGHT";
                board.Set((string)KitShared.Get(tile, "key"), elite);
                where = "board";
            }
            else where = Stow(elite, allowTemp: true);
            foreach (var it in items) Stow(it, allowTemp: true);
            CheckItemMerges();
            if (where == "board") GrantTokensFor(elite);
            stats.TryGetValue("merges", out var mg);
            stats["merges"] = KitShared.Num(mg) + 1;
            PushRewardOffer("merge");
            var rec = gd.Chess(goldenId);
            var shown = rec != null ? (FieldRecord(rec) ?? rec) : null;
            TickerForHook?.Invoke("GOLDEN_CHAR", new List<object>
            {
                name, KitShared.Get(shown, "name") is string nm ? nm : goldenId,
            }, KitShared.M("playerId", playerId));
            m.Dispatch(this, "onMerge", KitShared.M("kind", "chess", "piece", elite, "baseId", baseId,
                "consumed", consumed.Select(l => (object)KitShared.Num(KitShared.Get(KitShared.Get(l, "piece"), "uid"))).ToList(),
                "area", where));
            BotEmoteOnMergeHook?.Invoke(this, KitShared.M("kind", "chess"));
            if (auditCap != null) Audit.CheckMerge(this, baseId, auditCap, elite);
            return elite;
        }

        /// <summary>把一名普通干员原地晋升为精锐（升华 / 博士投影），缺的副本从池里补。</summary>
        public bool Promote(Dictionary<string, object> piece)
        {
            if (piece == null || !Equals(KitShared.Get(piece, "kind"), "chess") || gd.IsGolden(KitShared.Get(piece, "id") as string))
                return false;
            var goldenId = gd.GoldenIdOf(KitShared.Get(piece, "id") as string);
            if (goldenId == null) return false;
            var baseId = gd.BaseIdOf(KitShared.Get(piece, "id") as string);
            int extra = (int)Math.Max(0, gd.GoldenCopies - KitShared.Num(KitShared.Get(piece, "poolCopies"), 0));
            piece["poolCopies"] = KitShared.Num(KitShared.Get(piece, "poolCopies"), 0)
                + (PoolOf(baseId)?.Take(baseId, extra, true) ?? 0);
            piece["id"] = goldenId;
            Recompute();
            if (board.Values.Any(p => ReferenceEquals(p, piece))) GrantTokensFor(piece);
            return true;
        }

        /// <summary>变形（突变细胞）：原干员销毁（装备卸回整备区），原地获得 `newId`。</summary>
        public Dictionary<string, object> TransformChess(Dictionary<string, object> piece, string newId)
        {
            var loc = Find(KitShared.Num(KitShared.Get(piece, "uid"), -1));
            var target = gd.Chess(newId);
            if (loc == null || !Equals(KitShared.Get(KitShared.Get(loc, "piece"), "kind"), "chess")
                || target == null || m.ChessExcluded(target))
                return null;
            Detach(loc);
            RemoveTokensOf(KitShared.Num(KitShared.Get(piece, "uid"), -1));
            var items = KitShared.Get(piece, "items") as List<object> ?? new List<object>();
            piece["items"] = new List<object>();
            ReturnCopies(piece);
            foreach (var raw in items)
                if (raw is Dictionary<string, object> it) Stow(it, allowTemp: true);
            CheckItemMerges();
            var np = AcquireChess(newId, "transform");
            Recompute();
            return np;
        }

        /// <summary>普通装备原地升精锐（整备）：精锐占两份共享库存，这一件已占一份，没有第二份就等。</summary>
        public bool UpgradeItem(Dictionary<string, object> piece)
        {
            var rec = gd.Item(KitShared.Get(piece, "id") as string);
            if (rec == null || Truthy(KitShared.Get(rec, "isGolden"))) return false;
            var gid = KitShared.Get(rec, "upgradeChessId") as string ?? KitShared.Get(rec, "goldenId") as string;
            if (gid == null || gd.Item(gid) == null) return false;
            if ((m.ItemPool?.Left(KitShared.Get(piece, "id") as string) ?? 0) < 1) return false;
            piece["id"] = gid;
            Recompute();
            return true;
        }

        /// <summary>排队一份奖励报价（`count` 个不同干员，价格 0，三选一）。</summary>
        public Dictionary<string, object> PushRewardOffer(string source = "merge", int? tier = null,
            List<string> ids = null, string label = null, int? picks = null)
        {
            var ro = gd.RewardOffer();
            if (ro == null) return null;
            int t = tier != null ? tier.Value
                : (int)Math.Min(KitShared.Num(KitShared.Get(shop, "level"), 1)
                    + KitShared.Num(KitShared.Get(ro, "tierOffset"), 0), KitShared.Num(KitShared.Get(ro, "maxTier"), 6));
            List<string> list = null;
            if (ids != null)
                list = ids.Distinct().Where(id => gd.Chess(id) != null && !m.ChessExcluded(gd.Chess(id))).ToList();
            if (list == null)
            {
                list = new List<string>();
                bool Fresh(string id) => !list.Contains(id);
                int count = (int)KitShared.Num(KitShared.Get(ro, "count"));
                for (int i = 0; i < count; i++)
                {
                    string id = null;
                    for (int tt = t; tt >= 1 && id == null; tt--)
                    {
                        var opts = new MatchPool.SharedPool.RollOpts
                        {
                            tier = tt,
                            filter = (cid, e) => Fresh(cid),
                            extra = DiyStockEntriesHook != null ? DiyStockEntriesHook() : DiyStockEntries(),
                        };
                        id = RollMainPoolHook != null ? RollMainPoolHook(opts) : MainPool()?.Roll(m.ShopRng, opts);
                    }
                    if (id != null) list.Add(id);
                }
            }
            if (list.Count == 0) return null;
            var offer = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tier"] = (double)t,
                ["source"] = source,
                ["label"] = string.IsNullOrEmpty(label) ? null : label,
                ["slots"] = list.Take(PlayerCommon.MAX_OFFER_SLOTS).Select(id => (object)KitShared.M(
                    "kind", "chess", "id", id, "price", KitShared.Get(ro, "price"), "sold", false)).ToList(),
                ["due"] = (double)TempDueNow(),
            };
            if (picks != null && picks.Value > 1)
                offer["picks"] = (double)Math.Min(picks.Value, (offer["slots"] as List<object>).Count);
            offers.Add(offer);
            Dirty();
            return offer;
        }

        /// <summary>排队一份免费三选一的装备报价。</summary>
        public Dictionary<string, object> PushItemOffer(List<string> ids, string source = "effect",
            int? tier = null, string label = null, int? picks = null)
        {
            var pool = m.ItemPool;
            var list = (ids ?? new List<string>()).Distinct()
                .Where(id => gd.Item(id) != null && (pool == null || pool.CanGain(id)))
                .Take(PlayerCommon.MAX_OFFER_SLOTS).ToList();
            if (list.Count == 0) return null;
            var offer = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tier"] = tier != null ? (object)(double)tier.Value : null,
                ["source"] = source,
                ["label"] = string.IsNullOrEmpty(label) ? null : label,
                ["slots"] = list.Select(id => (object)KitShared.M(
                    "kind", "item", "id", id, "price", 0.0, "sold", false)).ToList(),
                ["due"] = (double)TempDueNow(),
            };
            if (picks != null && picks.Value > 1)
                offer["picks"] = (double)Math.Min(picks.Value, list.Count);
            offers.Add(offer);
            Dirty();
            return offer;
        }

        // ---- player/acquire.js（副本计数 + 装备侧）--------------------------------------------------------------------
        /// <summary>当前持有的这个基础干员的普通副本数（棋盘 / 手牌 / 临时区）。</summary>
        public int CountCopies(string baseId)
        {
            int n = 0;
            foreach (var loc in ChessLocations())
            {
                var p = KitShared.Get(loc, "piece") as Dictionary<string, object>;
                if (!gd.IsGolden(KitShared.Get(p, "id") as string)
                    && gd.BaseIdOf(KitShared.Get(p, "id") as string) == baseId) n++;
            }
            return n;
        }

        /// <summary>再获得一个普通副本会不会立刻合成。</summary>
        public bool CompletesChessMerge(string chessId)
        {
            var rec = gd.Chess(chessId);
            if (rec == null || Truthy(KitShared.Get(rec, "isGolden"))) return false;
            int need = MergeNeedFor(gd.BaseIdOf(chessId));
            if (!(need > 1) || gd.GoldenIdOf(chessId) == null) return false;
            return CountCopies(gd.BaseIdOf(chessId)) + 1 >= need;
        }

        /// <summary>
        /// 普通副本的实际合成数：干员身上的「两名即可合成精锐」（`mergeNum`，颂乐音符给的）优先于经济表。
        /// </summary>
        internal int MergeNeedFor(string baseId, Dictionary<string, object> incoming = null)
        {
            int need = gd.MergeCount(baseId);
            int best = need;
            if (incoming != null) best = Math.Min(best, PieceMergeNum(incoming));
            foreach (var loc in ChessLocations())
            {
                var p = KitShared.Get(loc, "piece") as Dictionary<string, object>;
                if (p == null || gd.IsGolden(KitShared.Get(p, "id") as string)) continue;
                if (gd.BaseIdOf(KitShared.Get(p, "id") as string) != baseId) continue;
                best = Math.Min(best, PieceMergeNum(p));
            }
            return best > 1 ? best : need;
        }

        static int PieceMergeNum(Dictionary<string, object> piece)
            => MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(piece, "mergeNum")))
                ? (int)KitShared.Num(KitShared.Get(piece, "mergeNum")) : 99;

        /// <summary>普通装备能不能合成（类型 EQUIP、可合成、有精锐版、件数 2…99）。</summary>
        public bool ItemMergeable(string id)
        {
            var rec = gd.Item(id);
            if (rec == null || Truthy(KitShared.Get(rec, "isGolden"))
                || !Equals(KitShared.Get(rec, "itemType"), "EQUIP")
                || !Truthy(KitShared.Get(rec, "mergeable"))) return false;
            int n = MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(rec, "upgradeNum")))
                ? (int)KitShared.Num(KitShared.Get(rec, "upgradeNum")) : gd.ItemMergeCount;
            if (!(n > 1 && n < 100)) return false;
            var gid = KitShared.Get(rec, "upgradeChessId") as string ?? KitShared.Get(rec, "goldenId") as string;
            return gid != null && gd.Item(gid) != null;
        }

        /// <summary>某件装备的所有位置：temp → hand → 已装备。</summary>
        public List<Dictionary<string, object>> ItemLocations(string id)
        {
            var outp = new List<Dictionary<string, object>>();
            for (int i = 0; i < temp.Count; i++)
                if (temp[i] != null && Equals(KitShared.Get(temp[i], "kind"), "item") && Equals(KitShared.Get(temp[i], "id"), id))
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["piece"] = temp[i], ["area"] = "temp", ["idx"] = (double)i,
                    });
            for (int i = 0; i < hand.Count; i++)
                if (hand[i] != null && Equals(KitShared.Get(hand[i], "kind"), "item") && Equals(KitShared.Get(hand[i], "id"), id))
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["piece"] = hand[i], ["area"] = "hand", ["idx"] = (double)i,
                    });
            foreach (var holder in AllChess())
                foreach (var raw in KitShared.Get(holder, "items") as List<object> ?? new List<object>())
                    if (raw is Dictionary<string, object> it && Equals(KitShared.Get(it, "id"), id))
                        outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["piece"] = it, ["area"] = "equipped", ["holder"] = holder,
                        });
            return outp;
        }

        public bool CompletesItemMerge(string id)
        {
            if (!ItemMergeable(id)) return false;
            var rec = gd.Item(id);
            int n = MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(rec, "upgradeNum")))
                ? (int)KitShared.Num(KitShared.Get(rec, "upgradeNum")) : gd.ItemMergeCount;
            return ItemLocations(id).Count + 1 >= n;
        }

        /// <summary>获得一件装备（购买 / 补给 / 发放）；合成同名的普通对 → 精锐装备。</summary>
        public Dictionary<string, object> AcquireItem(string itemId, string source = "grant", bool toTemp = false,
            bool silent = false, bool deferMerge = false, bool requirePool = true, bool displayed = false)
        {
            var rec = gd.Item(itemId);
            if (rec == null) return null;
            bool unlimitedGift = !requirePool && gd.IsUnlimitedGiftItem(itemId);
            var pool = m.ItemPool;
            double leftBefore = pool.Left(itemId);
            int need = pool.Need(itemId);
            if (!unlimitedGift && !displayed && !pool.CanGain(itemId))
            {
                m.Toast(this, "warn", "装备库存不足，未获得该装备");
                return null;
            }
            var piece = NewPiece("item", itemId);
            if (deferMerge) piece["deferMerge"] = true;
            if (!deferMerge && CompletesItemMerge(itemId))
            {
                piece = MergeItem(itemId, piece);
                if (piece == null) return null;
            }
            else
            {
                Stow(piece, allowTemp: true, toTemp: toTemp);
            }
            if (displayed && !unlimitedGift)
            {
                double shortfall = double.IsPositiveInfinity(leftBefore) ? 0 : Math.Max(0, need - leftBefore);
                if (shortfall > 0) pool.Owe(itemId, shortfall);
            }
            Recompute();
            if (!silent)
            {
                m.Dispatch(this, "onGain", KitShared.M("piece", piece, "kind", "item", "source", source));
            }
            return piece;
        }

        /// <summary>把 `need` 件同名普通装备合成精锐（incoming 是刚获得、还没装填的那一件）。</summary>
        public Dictionary<string, object> MergeItem(string itemId, Dictionary<string, object> incoming = null)
        {
            var rec = gd.Item(itemId);
            int need = MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(rec, "upgradeNum")))
                ? (int)KitShared.Num(KitShared.Get(rec, "upgradeNum")) : gd.ItemMergeCount;
            var locs = ItemLocations(itemId);
            var consumed = new List<Dictionary<string, object>>();
            if (incoming != null) consumed.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["piece"] = incoming, ["area"] = "new",
            });
            foreach (var l in locs)
            {
                if (consumed.Count >= need) break;
                consumed.Add(l);
            }
            if (consumed.Count < need) return null;
            foreach (var l in consumed)
                if (!Equals(KitShared.Get(l, "area"), "new")) Detach(l);
            var gid = KitShared.Get(rec, "upgradeChessId") as string ?? KitShared.Get(rec, "goldenId") as string;
            var golden = NewPiece("item", gid);
            Stow(golden, allowTemp: true);
            stats.TryGetValue("itemMerges", out var im);
            stats["itemMerges"] = KitShared.Num(im) + 1;
            m.Dispatch(this, "onMerge", KitShared.M("kind", "item", "piece", golden, "itemId", itemId,
                "consumed", consumed.Select(l => (object)KitShared.Num(KitShared.Get(KitShared.Get(l, "piece"), "uid"))).ToList()));
            return golden;
        }

        /// <summary>把当前持有的同名普通装备对全部合成掉（装备 / 返还装备之后）。</summary>
        public void CheckItemMerges()
        {
            int limit = hand.Count + temp.Count + AllChess().Sum(p => (KitShared.Get(p, "items") as List<object>)?.Count ?? 0);
            for (int guard = 0; guard < limit; guard++)
            {
                var counts = new Dictionary<string, int>(StringComparer.Ordinal);
                void Scan(Dictionary<string, object> p)
                {
                    if (p != null && Equals(KitShared.Get(p, "kind"), "item") && ItemMergeable(KitShared.Get(p, "id") as string))
                    {
                        var id = KitShared.Get(p, "id") as string;
                        counts.TryGetValue(id, out var n0);
                        counts[id] = n0 + 1;
                    }
                }
                foreach (var p in hand) Scan(p);
                foreach (var p in temp) Scan(p);
                foreach (var holder in AllChess())
                    foreach (var raw in KitShared.Get(holder, "items") as List<object> ?? new List<object>())
                        Scan(raw as Dictionary<string, object>);
                bool did = false;
                foreach (var kv in counts)
                {
                    var rec = gd.Item(kv.Key);
                    int need = MatchBoard.IsInteger(MatchBoard.JsNumber(KitShared.Get(rec, "upgradeNum")))
                        ? (int)KitShared.Num(KitShared.Get(rec, "upgradeNum")) : gd.ItemMergeCount;
                    if (kv.Value >= need)
                    {
                        if (MergeItem(kv.Key, null) != null) did = true;
                        break;
                    }
                }
                if (!did) return;
            }
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return !double.IsNaN(d) && d != 0;
            return true;
        }

        // ---- Match 构造器装配（第 637 批）--------------------------------------------------------------------------
        /// <summary>`new PlayerState(m, seat)`：座位字段 + 调配 / 潜能 / 助战 / 补位 / 自选 / 冲突 / 皮肤 + 容器。</summary>
        public void InitFromSeat(IMatchHost host, Dictionary<string, object> seatRaw)
        {
            seatRaw = seatRaw ?? new Dictionary<string, object>(StringComparer.Ordinal);
            m = host;
            gd = host.GData;
            playerId = KitShared.Get(seatRaw, "playerId") as string ?? "";
            seat = (int)KitShared.Num(KitShared.Get(seatRaw, "seat"));
            name = KitShared.Get(seatRaw, "name") as string;
            isBot = Truthy(KitShared.Get(seatRaw, "isBot"));
            connected = isBot || Truthy(KitShared.Get(seatRaw, "connected"));
            left = false;
            autoplay = false;
            alive = true;
            lp = 0;
            bandId = null;
            funds = 0;
            pendingFunds = 0;
            ready = false;
            infoReady = isBot;
            lastEmoteAt = double.NegativeInfinity;

            loadout = new Dictionary<string, object>(StringComparer.Ordinal);
            ops = new Dictionary<string, object>(StringComparer.Ordinal);
            var rawLoadout = KitShared.Get(seatRaw, "loadout");
            var rawOps = KitShared.Get(seatRaw, "ops");
            if (!isBot && (rawLoadout != null || rawOps != null))
                SetLoadout(rawLoadout as Dictionary<string, object>, rawOps, rawOps != null);

            standIns = new List<string>();
            _standInSet = new HashSet<string>(StringComparer.Ordinal);
            if (!isBot && KitShared.Get(seatRaw, "notOwned") != null) SetNotOwned(KitShared.Get(seatRaw, "notOwned"));

            diy = new Dictionary<string, object>(StringComparer.Ordinal);
            _diyRecords = new JsMap<Dictionary<string, object>>();
            diyStock = new MatchDiyStock();
            diyBanned = new List<string>();
            diyBring = null;
            if (!isBot && KitShared.Get(seatRaw, "diy") != null) SetDiy(KitShared.Get(seatRaw, "diy"));

            skins = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!isBot && KitShared.Get(seatRaw, "skins") is Dictionary<string, object> skinsRaw) SetSkins(skinsRaw);

            shop = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["level"] = 1.0,
                ["upgradePrice"] = (object)gd.UpgradeBase(1) ?? 0.0,
                ["slots"] = new List<object>(),
                ["frozen"] = false,
                ["freeRefreshes"] = 0.0,
                ["refreshSeq"] = 0.0,
                ["specialRefresh"] = false,
                ["specialRefreshCharges"] = 0.0,
            };
            offers = new List<Dictionary<string, object>>();
            hand = Enumerable.Repeat<Dictionary<string, object>>(null, PlayerCommon.HAND_SIZE).ToList();
            temp = Enumerable.Repeat<Dictionary<string, object>>(null, PlayerCommon.TEMP_SIZE).ToList();
            prepsEnded = 0;
            _tempDue.Clear();
            board.Clear();
            layers = new Dictionary<string, double>(StringComparer.Ordinal);
            bonds = new Dictionary<string, object>(StringComparer.Ordinal);
            pendingLayerGains = null;
            bondCountBonus = new Dictionary<string, double>(StringComparer.Ordinal);
            effects = new List<Dictionary<string, object>>();
            bounties = new List<Dictionary<string, object>>();
            personalChoice = null;
            counters = new Dictionary<string, object>(StringComparer.Ordinal);
            marks = null;
            command = null;
            commandMarks = new List<Dictionary<string, object>>();
            commandDrafts = new List<CommandDraft>();
            commandDiscounts = new List<Dictionary<string, object>>();
            roundStats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["refreshes"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0,
                ["spent"] = 0.0, ["gainedChess"] = 0.0, ["arts"] = 0.0,
            };
            deployCapBonus = 0;
            deployCapMin = 0;
            deviceOverrides = new Dictionary<string, bool>(StringComparer.Ordinal);
            tileOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
            stats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["dmgDealt"] = 0.0, ["kills"] = 0.0, ["leaks"] = 0.0, ["gold"] = 0.0,
                ["refreshes"] = 0.0, ["merges"] = 0.0, ["itemMerges"] = 0.0, ["itemsEquipped"] = 0.0,
                ["bossDamage"] = 0.0, ["lpLost"] = 0.0, ["buys"] = 0.0, ["sells"] = 0.0,
                ["perfectRounds"] = 0.0, ["fundsGained"] = 0.0, ["healing"] = 0.0, ["perfectStreak"] = 0.0,
                ["unitStats"] = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            eliminatedRound = null;
            creditedKills = 0;
            lpAtFinal = null;
            lastResult = null;
            _deployMap = null;
            _deployField = null;
            _legalityStale = false;
            _botPrepToken = 0;
            bonds = MatchBondsMeta.ComputeBonds(gd, this);
        }
    }
}
