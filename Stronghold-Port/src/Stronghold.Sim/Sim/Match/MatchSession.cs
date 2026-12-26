// Stronghold.Sim / Match/MatchSession.cs
//
// 第 637 批：`server/match/Match.js` 构造器的**实例装配**（选项归一化之后的那一半）：
//   * 座位 → MatchPlayerState（`new PlayerState(m, seat)`，座位顺序 / 去重）；
//   * 观战席、loneHuman / participants / variant、布局与整备区容量（applyBenchSize）；
//   * 禁用盟约挂到每个玩家、助战供给、共享棋子池 / 共享装备库存、自选库存（initDiyStock）；
//   * 对局状态字段（phase / round / deadline / uidSeq / ended / disposed / startedAt …）。
//
// 第 638 批：接上调度器与 `m.public` 读面（`IMatchPublicViewHost` / `IMatchViewsHost` /
// `IMatchPendingLpHost`），以及错误通道（`reportError`）。阶段流转 / 网络 / 派发器仍属后面的批次：
// 这些宿主成员在 LOBBY 下的取值与 JS 一致（无场地、无草稿、无窗口、无最后战果）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchHost, IMatchPublicViewHost, IMatchViewsHost, IMatchPendingLpHost,
        IMatchMessagingHost, IMatchViewMateHost, IMatchOffersHost,
        IMatchPlatformHost, IMatchPhaseFlowHost, IMatchFinishHost, IMatchWatchHost, IMatchViewFieldMetaHost,
        IMatchSetupVoteHost, IMatchPauseHost, IMatchClientCombatHost, IMatchClientCombatSchedHost,
        IMatchClientCombatStopHost, IMatchClientCombatLostHost, IMatchClientCombatRunHost, IMatchIntentsHost
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>`sched` 收窄成消息面的两格接口。</summary>
        sealed class MessagingSched : IMessagingScheduler
        {
            readonly IMatchScheduler s;
            public MessagingSched(IMatchScheduler s) { this.s = s; }
            public double Now() => s.Now();
            public object SetTimeout(Action fn, double ms) => s.SetTimeout(fn, ms);
        }

        /// <summary>出怪预览（`nextEnemiesFor`）要的「地图面」：本批还没有波次，`wave` / `bossWaves` 均空。</summary>
        sealed class StageView : IMatchViewStageHost
        {
            readonly MatchSession s;
            public StageView(MatchSession s) { this.s = s; }
            public IMatchGameData Gd => s.boot.gd;
            public string StageId => s.stageId;
            public bool IsSolo => s.isSolo;
            public int Round => s.round;
            public List<MatchBossWaveGroup> BossWaves => s.bossWaves;
            public MatchWaves.WaveBuild Wave => s.wave;
            public List<object> DevExtraEnemies => s.devExtraEnemies;
            public List<IMatchViewSeatPlayer> AlivePlayers
                => s.order.Where(p => p.alive).Cast<IMatchViewSeatPlayer>().ToList();
        }

        /// <summary>共享装备库存要的「持有者」读面。</summary>
        sealed class SessionOwner : IMatchOwner
        {
            readonly MatchPlayerState ps;
            public SessionOwner(MatchPlayerState ps) { this.ps = ps; }
            public IEnumerable<Dictionary<string, object>> Hand => ps.hand;
            public IEnumerable<Dictionary<string, object>> Temp => ps.temp;
            public IEnumerable<Dictionary<string, object>> BoardPieces => ps.board.Values;
        }

        /// <summary>默认的真实时钟 / 定时器（宿主应注入自己的；Unity 会在主线程泵）。</summary>
        sealed class ThreadingTimerHost : ITimerHost
        {
            readonly Func<double> _now;
            readonly Action<Exception> _onError;
            public ThreadingTimerHost(Func<double> now, Action<Exception> onError)
            {
                _now = now ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                _onError = onError;
            }
            public double Now() => _now();
            public object SetTimeout(Action fn, double ms)
                => new System.Threading.Timer(_ => Run(fn), null, (long)Math.Max(0, ms), System.Threading.Timeout.Infinite);
            public void ClearTimeout(object handle) => (handle as System.Threading.Timer)?.Dispose();
            public object SetInterval(Action fn, double ms)
                => new System.Threading.Timer(_ => Run(fn), null, (long)Math.Max(1, ms), (long)Math.Max(1, ms));
            public void ClearInterval(object handle) => (handle as System.Threading.Timer)?.Dispose();
            void Run(Action fn)
            {
                try { fn(); }
                catch (Exception e) { _onError?.Invoke(e); }
            }
        }

        public readonly MatchBootstrap.State boot;
        public readonly Dictionary<string, object> opts;
        public readonly Dictionary<string, object> data;

        // ---- 对局面 -------------------------------------------------------------------------------------------------
        /// <summary>`this.players`（playerId → PlayerState，插入顺序）。</summary>
        public readonly Dictionary<string, MatchPlayerState> players = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        /// <summary>`this.order`（按座位排序的 players）。</summary>
        public readonly List<MatchPlayerState> order = new List<MatchPlayerState>();
        /// <summary>`this.spectators`（观战席的替身：alive=false、没有 PlayerState 的其余状态）。</summary>
        public readonly Dictionary<string, MatchPlayerState> spectators = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);

        public readonly string roomCode;
        public readonly string mode;
        public readonly string difficulty;
        public readonly string modeId;
        public readonly double seed;
        public readonly string cs, vs;
        public readonly bool requireCs;
        public readonly bool isSolo, aiPicksLast;
        public readonly double timerScale, gameSpeed, botRehearsal;
        public readonly string battlePrefix;
        public bool loneHuman;
        public string stageId;
        public Dictionary<string, object> stage;
        /// <summary>`this.layout`（开发者面板换图时跟着换）。</summary>
        public List<string> factions;
        public string bossId, hiddenBossId;

        // ---- 池与禁用 -----------------------------------------------------------------------------------------------
        public List<string> disabledBonds, staticInactiveBonds, bannedChess;
        public MatchPool.SharedPool pool;
        public readonly MatchPool.SharedItemPool itemPool;

        // ---- 随机流 -------------------------------------------------------------------------------------------------
        public readonly Rng rngSetup, rngShop, rngWaves, rngDraft, rngBots, rngMeta;

        // ---- 规则开关 / 自选 / 插件声明 ------------------------------------------------------------------------------
        public readonly List<string> diyKitted;
        public readonly Dictionary<string, object> rules;
        /// <summary>`this.offers`：内容集声明的交互窗口（`opts.offers`）。</summary>
        public readonly List<object> offers;
        /// <summary>`this.offerWin` / `_offerTimers` / `_offerResume` 的载体（`MatchOffers`）。</summary>
        public readonly MatchOffers offersMgr;

        /// <summary>`this.warnings`：本批只把 `log.warn` 收集起来（网络层由后面的批次接）。</summary>
        public readonly List<string> warnings = new List<string>();

        // ---- 调度 / 错误通道 -----------------------------------------------------------------------------------------
        public readonly IMatchScheduler sched;
        /// <summary>`this.sched` 的消息面视图。</summary>
        public readonly IMessagingScheduler msgSched;
        /// <summary>消息面的脏标记 / 节流状态（`MatchMessagingState`）。</summary>
        public readonly MatchMessagingState msg = new MatchMessagingState();

        // ---- 平台回调（JS 构造器要求 send / broadcast / onEnd） ------------------------------------------------------
        public readonly Func<string, Dictionary<string, object>, bool> sendFn;
        public readonly Action<Dictionary<string, object>> broadcastFn;
        public readonly Action<Dictionary<string, object>> onEndFn;
        /// <summary>`this.errors`（最多 50 条）与 `this.errorCount`。</summary>
        public readonly List<Dictionary<string, object>> errors = new List<Dictionary<string, object>>();
        public int errorCount;

        // ---- m.public 读面（第 638 批；阶段流转尚未移植，恒为 LOBBY 的空半边） -------------------------------------
        public readonly bool clientCombat;
        /// <summary>`this.verifyMode`（SP_VERIFY：off / sample / all）。</summary>
        public readonly string verifyMode;
        /// <summary>`this.verifyStats`（复算 / 拒绝 / 接管的诊断计数）。</summary>
        public readonly MatchVerifyStats verifyStats = new MatchVerifyStats();
        public bool paused;
        public double setupRevision;
        public MatchSetupVoteView setupVote;
        /// <summary>`this._setupVoteSeq` / `this._rerollStartAt`（座位 → 上次发起重抽的时刻）。</summary>
        public int setupVoteSeq;
        public readonly Dictionary<string, double> rerollStartAt = new Dictionary<string, double>(StringComparer.Ordinal);
        /// <summary>`this._botPath`（按回合缓存的机器人路径；重抽时清空）。</summary>
        public object botPath;
        public List<MatchBossWaveGroup> bossWaves;
        public List<List<string>> bossPairs;
        public double? teamLp;
        /// <summary>`this.draft`（策略起草状态；不在起草阶段时 null）。</summary>
        public MatchBandDraftState draft;
        /// <summary>`this.bondChoice`（规程单人局的盟约分组选择；其余对局 null）。</summary>
        public BondChoice bondChoice;
        public Dictionary<string, object> uniteResultView;
        /// <summary>`this.sp`（机变草稿状态；不在 SP_DRAFT 时 null）。</summary>
        public MatchSpState sp;
        public Dictionary<string, Dictionary<string, object>> lastResults =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public bool test;
        /// <summary>「全量模拟」对局（开发者测试房）：跳过草拟、无限回合、波次只来自面板。</summary>
        public bool dev;
        public int testActions;
        public int testSeq;
        public bool testTimers = true;
        /// <summary>`this._testRate`（`g.test` 的限流窗口）。</summary>
        public readonly Dictionary<string, List<double>> testRate =
            new Dictionary<string, List<double>>(StringComparer.Ordinal);
        /// <summary>`this.hostId`（房间主人；`g.test` 只认这一个座位）。</summary>
        public string hostId;
        public readonly List<Dictionary<string, object>> testLog = new List<Dictionary<string, object>>();
        /// <summary>`this.wave` / `this.devExtraEnemies`（波次批次填）。</summary>
        public MatchWaves.WaveBuild wave;
        public List<object> devExtraEnemies = new List<object>();
        /// <summary>面板「刷怪」轮流选路线的计数。</summary>
        public int devSpawnSeq;
        /// <summary>`this.devEnemyOverrides`（开发者模式的数值覆盖；每回合清空）。</summary>
        public Dictionary<string, object> devEnemyOverrides = new Dictionary<string, object>(StringComparer.Ordinal);
        /// <summary>`this.fields` 的服务端节拍版（`FieldRunner` 的那一份）。</summary>
        public List<RunnerField> runtimeFields;
        StageView _stageView;

        // ---- 平台面 / 观战面 / 终局面（第 643 批） -------------------------------------------------------------------
        /// <summary>`this.watchers` / `this.watchPref`（watch.js 的两个人 → 人映射）。</summary>
        public readonly WatchMap watchers = new WatchMap();
        public readonly WatchMap watchPref = new WatchMap();
        /// <summary>`this.fields`（场地记录；`MatchClientCombat` 的那一份就是权威形状）。</summary>
        public List<Dictionary<string, object>> fields = new List<Dictionary<string, object>>();
        /// <summary>`this._rehearsalTasks` / `_rehearsalSeq` / `rehearsalStats`（rehearsal.js）。</summary>
        public readonly MatchRehearsalState rehearsalState = new MatchRehearsalState();
        /// <summary>`this.botRehearsalDelegate` / `this.botRehearsalDelegateMs`。</summary>
        public readonly bool botRehearsalDelegate;
        public readonly double botRehearsalDelegateMs;
        /// <summary>`this.bot`（0.4 `getBotStrategy(opts.botStrategy ?? SP_BOT_STRATEGY)`）。</summary>
        public readonly BotStrategy bot;
        /// <summary>`this.seatBots`（按座位的策略覆盖；空表 = 全部用 `bot`）。</summary>
        public readonly Dictionary<int, BotStrategy> seatBots;
        /// <summary>`botFor(ps)`：座位覆盖优先。</summary>
        public BotStrategy BotFor(MatchPlayerState ps)
            => ps != null && seatBots.TryGetValue(ps.seat, out var s) ? s : bot;
        /// <summary>`this.runner` / `this.lastResultMsg` / `this._testOutcome`。</summary>
        public object runner;
        public Dictionary<string, object> lastResultMsg;
        public bool testApplying;
        public Dictionary<string, object> testOutcome;
        public bool hiddenReached;
        public bool? testReplayable;
        public MatchResults.MatchOutcome outcome;
        /// <summary>`this.pausedMs` / `this._pausedAt` / `this._finalEnding`（pause.js）。</summary>
        public double pausedMs;
        public double pausedAt;
        /// <summary>`this._finalEnding`：null / "cleared" / "forced"（最终攻势的收尾条件先到者决定胜负）。</summary>
        public string finalEnding;
        /// <summary>`this.bossPool`（最终攻势 / 隐秘核心的共享血池）。</summary>
        public IMatchBossPool bossPool;
        /// <summary>`this._bossPubAt` / `this.overtimeApplied` / `this.bossOvertimeStartReal`。</summary>
        public double bossPubAt;
        public double overtimeApplied;
        public double bossOvertimeStartReal;
        /// <summary>`this._lastPoolAt` / `this._lastPoolKey`。</summary>
        public double lastPoolAt;
        public string lastPoolKey;
        /// <summary>`this.devBossOverrides`（0.4 已删开发者面板；保持空表，纯助手仍可读）。</summary>
        public Dictionary<string, object> devBossOverrides = new Dictionary<string, object>(StringComparer.Ordinal);
        /// <summary>`this._bossStartAt` / `this._bossClock` / `this._bossClockOn`。</summary>
        public double? bossStartAt;
        public object bossClock;
        public bool bossClockOn;
        /// <summary>`this._battleSeq` / `this._progressTimer` / `this._bossPubTimer` / `this._poolTimer` / `this.pacer`。</summary>
        public int battleSeq;
        public object progressTimer, bossPubTimer, poolTimer, pacer;
        /// <summary>`this.battleContent` / 工坊战斗模块 / `this.headlessSliceMs`（clientCombat.js）。</summary>
        public readonly string battleContent;
        public readonly List<object> workshopKitModules, workshopBattleModules;
        public readonly double headlessSliceMs;
        /// <summary>`fields.js HEADLESS_SLICE_MS`（服务端跑场地时的墙钟分片）。</summary>
        public const double HEADLESS_SLICE_MS = 8;
        /// <summary>`this.ownsScheduler`（`opts.scheduler` 缺省时自己建的）。</summary>
        public readonly bool ownsScheduler;
        /// <summary>`this._turnTimer` / `this._infoAdvanceTimer` / `this._turnToken`。</summary>
        object _turnTimer;
        object _infoAdvanceTimer;
        int _turnToken;
        /// <summary>`this._prepEndQueued`（休整期收尾已排队）。</summary>
        public bool prepEndQueued;
        MatchPlatformFlow _platform;
        MatchWatch _watch;

        /// <summary>`new MatchPlatformFlow(this)`（宿主 = 本局）。</summary>
        public MatchPlatformFlow Platform => _platform ??= new MatchPlatformFlow(this);
        /// <summary>`new MatchWatch(this)`（宿主 = 本局）。</summary>
        public MatchWatch Watch => _watch ??= new MatchWatch(this);

        // ---- 状态字段 -----------------------------------------------------------------------------------------------
        public string phase = "LOBBY";
        public int round;
        public double deadline;
        public double overtimeAt;
        public int uidSeq;
        public bool ended;
        public bool disposed;
        public double startedAt;

        public MatchSession(Dictionary<string, object> opts, Dictionary<string, object> data = null)
        {
            this.opts = opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            this.data = data ?? Get(this.opts, "data") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            boot = MatchBootstrap.Build(this.opts, this.data);

            roomCode = boot.roomCode;
            mode = boot.mode;
            difficulty = boot.rawDifficulty ?? boot.gd.DifficultyName;
            modeId = boot.modeId;
            seed = boot.seed;
            cs = boot.cs;
            vs = boot.vs;
            requireCs = boot.requireCs;
            isSolo = boot.isSolo;
            aiPicksLast = boot.aiPicksLast;
            timerScale = boot.timerScale;
            gameSpeed = boot.gameSpeed;
            botRehearsal = boot.botRehearsal;
            battlePrefix = boot.battlePrefix;
            stageId = boot.stageId;
            stage = boot.stage;
            stage = boot.stage;
            factions = boot.setup.factions;
            WavesSetup = boot.setup;
            bossId = boot.setup.bossId;
            hiddenBossId = boot.setup.hiddenBossId;

            disabledBonds = boot.bans.drawn;
            staticInactiveBonds = boot.bans.staticOff;
            bannedChess = boot.bans.banned;
            bondChoice = boot.bans.choice;
            pool = boot.pool;

            rngSetup = boot.rngs["setup"];
            rngShop = boot.rngs["shop"];
            rngWaves = boot.rngs["waves"];
            rngDraft = boot.rngs["draft"];
            rngBots = boot.rngs["bots"];
            rngMeta = boot.rngs["meta"];

            diyKitted = Get(this.opts, "kitted") is List<object> kitted
                ? kitted.OfType<string>().ToList() : null;
            rules = Get(this.opts, "rules") is Dictionary<string, object> rulesRaw && rulesRaw != null
                ? new Dictionary<string, object>(rulesRaw, StringComparer.Ordinal) : null;
            offers = Get(this.opts, "offers") is List<object> offerList ? offerList : new List<object>();

            sched = Get(this.opts, "scheduler") as IMatchScheduler
                ?? new RealScheduler(new ThreadingTimerHost(Get(this.opts, "now") as Func<double>, e => ReportError("timer", e)));
            ownsScheduler = Get(this.opts, "scheduler") == null;
            msgSched = new MessagingSched(sched);
            offersMgr = new MatchOffers(this);
            registry = Get(this.opts, "registry") as MatchMetaRegistry ?? MatchDefaultRegistry.Create(this.data);
            dispatcher = new MatchEffectDispatcher(this, registry);
            sendFn = Get(this.opts, "send") as Func<string, Dictionary<string, object>, bool>;
            broadcastFn = Get(this.opts, "broadcast") as Action<Dictionary<string, object>>;
            onEndFn = Get(this.opts, "onEnd") as Action<Dictionary<string, object>>;
            if (sendFn == null || broadcastFn == null || onEndFn == null)
                throw new ArgumentException("Match: send/broadcast/onEnd callbacks required");
            // 原版 `Match.js`：`opts.clientCombat` 优先，否则读 `SP_COMBAT`（只有字面 `server` 关掉客户端战斗）。
            clientCombat = Get(this.opts, "clientCombat") != null
                ? Truthy(Get(this.opts, "clientCombat"))
                : !string.Equals(Environment.GetEnvironmentVariable("SP_COMBAT") ?? "", "server", StringComparison.OrdinalIgnoreCase);
            object verifyOpt = Get(this.opts, "verify");
            verifyMode = ParseVerify(verifyOpt != null
                ? Convert.ToString(verifyOpt, System.Globalization.CultureInfo.InvariantCulture)
                : Environment.GetEnvironmentVariable("SP_VERIFY"));
            test = Truthy(Get(this.opts, "test"));
            dev = Truthy(Get(this.opts, "dev"));
            hostId = Get(this.opts, "hostId") as string;
            object delegateOpt = Get(this.opts, "botRehearsalDelegate");
            botRehearsalDelegate = delegateOpt != null ? Truthy(delegateOpt)
                : string.Equals((Environment.GetEnvironmentVariable("SP_BOT_REHEARSAL") ?? "").Trim(), "host",
                    StringComparison.OrdinalIgnoreCase);
            double delegateMs = KitShared.Num(Get(this.opts, "botRehearsalDelegateMs"), double.NaN);
            botRehearsalDelegateMs = !double.IsNaN(delegateMs) && !double.IsInfinity(delegateMs) && delegateMs > 0
                ? delegateMs : MatchRehearsalLimits.ANSWER_MS;
            battleContent = Get(this.opts, "battleContent") as string ?? "full";
            // 0.4 Match 构造器：策略选择（opts 优先，其次环境变量；未知 id 直接抛错）
            bot = BotStrategies.GetBotStrategy(Get(this.opts, "botStrategy")
                ?? Environment.GetEnvironmentVariable("SP_BOT_STRATEGY"));
            seatBots = BotStrategies.GetBotStrategySeats(Get(this.opts, "botStrategySeats")
                ?? Environment.GetEnvironmentVariable("SP_BOT_STRATEGY_SEATS"));            workshopKitModules = Get(this.opts, "workshopKitModules") as List<object> ?? new List<object>();
            workshopBattleModules = Get(this.opts, "workshopBattleModules") as List<object> ?? new List<object>();
            double slice = KitShared.Num(Get(this.opts, "headlessSliceMs"), double.NaN);
            headlessSliceMs = !double.IsNaN(slice) && !double.IsInfinity(slice) && slice > 0
                ? slice : (sched.Virtual ? double.PositiveInfinity : HEADLESS_SLICE_MS);

            // 座位 → PlayerState（playerId 去重；玩家顺序按座位排）
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var raw in boot.seats)
            {
                if (!(raw is Dictionary<string, object> s)) continue;
                if (!(Get(s, "playerId") is string pid) || !seen.Add(pid)) continue;
                var ps = new MatchPlayerState();
                ps.InitFromSeat(this, s);
                // `ps.m.tickerFor(type, args, { playerId, param })`（升级 / 精锐化的通告）
                ps.TickerForHook = (type, args, extra) => MatchMessaging.TickerFor(this, type, args,
                    Get(extra, "playerId") as string, Get(extra, "to") as string, Get(extra, "param"));
                players[pid] = ps;
            }
            if (players.Count == 0) throw new InvalidOperationException("Match: seats required");
            order.AddRange(players.Values.OrderBy(p => p.seat));

            loneHuman = order.Count(p => !p.isBot) == 1;

            // 观战席：每个都是「已淘汰人类」的替身（不占座位，没有 PlayerState）
            foreach (var raw in Get(this.opts, "spectators") as List<object> ?? new List<object>())
                if (raw is string id && id.Length > 0) AddSpectator(id);

            // 整备区容量固定 HAND_SIZE / TEMP_SIZE（0.4 没有按图换容量的 applyBenchSize）

            itemPool = new MatchPool.SharedItemPool(boot.gd, () => order.Select(p => (IMatchOwner)new SessionOwner(p)).ToList());


            // 自选库存（禁用抽签之后；无随机消耗）
            var off = new HashSet<string>(disabledBonds.Concat(staticInactiveBonds), StringComparer.Ordinal);
            foreach (var ps in order) ps.InitDiyStock(off);

            startedAt = sched.Now();
        }

        /// <summary>`_spectator(id)`：注册观战席（幂等）。</summary>
        void AddSpectator(string id)
        {
            if (spectators.ContainsKey(id)) return;
            spectators[id] = new MatchPlayerState
            {
                m = this, gd = boot.gd, playerId = id, seat = -1, isBot = false,
                connected = true, left = false, alive = false, spectator = true,
            };
        }

        // ---- IMatchHost ----------------------------------------------------------------------------------------------
        public int NextUid() => ++uidSeq;
        public int Round { get => round; set => round = value; }
        public string Phase { get => phase; set => phase = value; }
        public bool Ended { get => ended; set => ended = value; }
        public string RoomCode => roomCode;
        public object Rules => rules;
        public IItemPool ItemPool => itemPool;
        public Rng ShopRng => rngShop;
        public MatchPool.SharedPool MainPool => pool;
        public MatchPool.SharedPool Pool => pool;
        public MatchPool.SharedItemPool RawItemPool => itemPool;
        public IMatchGameData GData => boot.gd;
        public Rng MetaRng => rngMeta;
        int IMatchHost.TriggerGarrisons(MatchPlayerState ps, Dictionary<string, object> piece, string eventType)
            => TriggerGarrisons(ps, piece, eventType, null);
        public MatchBenchView BenchSize => null;
        public string DeployFieldOf(MatchPlayerState ps)
            => MatchViewEnemies.DeployFieldOf(bossWaves, ps);
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => MatchBoard.BuildDeployMap(stage, new DeployMapOpts
            {
                deviceOverrides = ps?.deviceOverrides,
                tileOverrides = ps?.tileOverrides,
                field = string.IsNullOrEmpty(field) ? DeployFieldOf(ps) : field,
            });
        /// <summary>0.4：100 席变体随大战场一起退场，〈联防〉恒走官方四人规则。</summary>
        public bool Variant => false;
        public IEnumerable<string> BannedChess => bannedChess;
        public IEnumerable<MatchPlayerState> OrderPlayers => order;
        public IEnumerable<MatchPlayerState> AllPlayers => order;
        public IEnumerable<string> FieldIds => Array.Empty<string>();
        public bool IsKittedChar(string charId)
            => diyKitted == null || (charId != null && diyKitted.Contains(charId));
        public bool IsCurrentPlayer(MatchPlayerState ps)
            => ps != null && players.TryGetValue(ps.playerId, out var cur) && ReferenceEquals(cur, ps);
        public void Warn(string message) { if (message != null) warnings.Add(message); }
        public void MarkPrivate(MatchPlayerState ps) => MatchMessaging.MarkPrivate(this, msg, ps);
        public void Toast(MatchPlayerState ps, string kind, object text) => MatchMessaging.Toast(this, ps, kind, text);
        public void SendTo(string playerId, Dictionary<string, object> payload) => TrySendTo(playerId, payload);
        /// <summary>`sendTo(playerId, msg)` 的返回值版（JS 返回布尔）。</summary>
        public bool TrySendTo(string playerId, Dictionary<string, object> payload)
            => MatchMessaging.SendTo(this, playerId, payload);

        // ---- IMatchMessagingHost（第 639 批） -----------------------------------------------------------------------
        public bool Disposed { get => disposed; set => disposed = value; }
        public MatchPlayerState PlayerOrSpectator(string playerId)
        {
            if (playerId == null) return null;
            if (players.TryGetValue(playerId, out var ps)) return ps;
            return spectators.TryGetValue(playerId, out var sp) ? sp : null;
        }
        public bool SendFn(string playerId, Dictionary<string, object> message) => sendFn(playerId, message);
        public void BroadcastFn(Dictionary<string, object> message) => broadcastFn(message);
        public IMessagingScheduler Sched => msgSched;
        public Dictionary<string, object> GdConfig => boot.gd.Config;
        public MatchPlayerState BossMateOf(MatchPlayerState ps)
            => MatchViewPrep.BossMateOf(this, ps)?.Mate;
        /// <summary>`_notifyPrepScouts(ps)`：观战面（`watchers` / `prepFieldMeta`）随 watch 批次移植；
        /// 目前没有 `g.watch`，JS 也会在 `watchers` 为空处提前返回。</summary>
        public void NotifyPrepScouts(MatchPlayerState ps) { }
        public Dictionary<string, object> PrivateView(MatchPlayerState ps) => ps?.PrivateView();
        public string LastPrivOf(MatchPlayerState ps) => ps?._lastPriv;
        public void SetLastPriv(MatchPlayerState ps, string json) { if (ps != null) ps._lastPriv = json; }

        /// <summary>`this.flush(force)`：先发 m.private，再发（节流的）m.public。</summary>
        public void Flush(bool forcePublic = false) => MatchMessaging.Flush(this, msg, forcePublic);

        // ---- IMatchViewMateHost（`_bossMateOf` 的读面） -------------------------------------------------------------
        public Dictionary<string, object> Stage => stage;
        public bool HasFields => fields.Count > 0;
        public List<MatchPlayerState> AlivePlayers => order.Where(p => p.alive).ToList();
        public MatchPlayerState PlayerById(string id)
            => id != null && players.TryGetValue(id, out var ps) ? ps : null;
        public bool IsSolo => isSolo;
        public bool TeamMedicGranted()
            => order.Any(p => (KitShared.Get(boot.gd.Band(p.bandId), "effectRef") as string ?? p.bandId) == "band_amedic");

        // ---- 私有视图的两格（`prepMapChars` / `nextEnemiesFor`） -----------------------------------------------------
        public List<object> PrepMapChars(MatchPlayerState ps) => MatchViewPrep.PrepMapChars(this, ps);
        public List<object> NextEnemiesFor(MatchPlayerState ps)
            => MatchViewEnemies.NextEnemiesFor(_stageView ??= new StageView(this), ps);

        // ---- 错误通道（infra.js `reportError`） ---------------------------------------------------------------------
        public void ReportError(string label, Exception e)
        {
            errorCount++;
            string msg = e != null ? e.Message : "";
            if (errors.Count < 50)
                errors.Add(KitShared.M(
                    "label", label,
                    "message", msg,
                    "stack", e?.StackTrace != null
                        ? string.Join("\n", e.StackTrace.Split('\n').Take(6)) : null));
            warnings.Add("[match " + roomCode + "] " + label + ": " + msg);
        }

        // ---- m.public 读面：IMatchPublicViewHost / IMatchViewsHost / IMatchPendingLpHost ---------------------------
        public IMatchViewsHost Views => this;
        public IMatchPendingLpHost Lp => this;
        public IMatchGameData Gd => boot.gd;
        /// <summary>「全量模拟」对局。</summary>
        public bool Dev => dev;
        /// <summary>`setupMatchWaves` 的排程（`this.factions.schedule.picks` 的那一份；重抽后整份替换）。</summary>
        public MatchWaves.MatchWavesSetup WavesSetup { get; set; }
        public double Now() => sched.Now();
        public string ModeId => modeId;
        /// <summary>`this.version`（`opts.version`；默认版本的对局为 null）。</summary>
        public string Version => KitShared.Get(boot.opts, "version") as string;
        public string Difficulty => difficulty;
        public double Deadline { get => deadline; set => deadline = value; }
        public double? TeamLp { get => teamLp; set => teamLp = value; }
        public List<MatchPlayerState> Order => order;
        public List<string> Factions => factions;
        public string StageId => stageId;
        public double SetupRevision => setupRevision;
        public MatchSetupVoteView SetupVote { get => setupVote; set => setupVote = value; }
        public List<string> DisabledBonds => disabledBonds;
        public List<string> StaticInactiveBonds => staticInactiveBonds;
        public string BossId => bossId;
        public string HiddenBossId => hiddenBossId;
        public List<MatchBossWaveGroup> BossWaves => bossWaves;
        List<List<string>> IMatchPublicViewHost.BossWaves
            => bossWaves?.Select(w => w.Players?.ToList() ?? new List<string>()).ToList();
        public List<List<string>> BossPairs => bossPairs;
        public bool ClientCombat => clientCombat;
        public bool Paused { get => paused; set => paused = value; }
        public List<IMatchViewFieldProgress> PublicFields
            => fields.Select(f => (IMatchViewFieldProgress)new MatchFieldView(f)).ToList();
        public double FieldElapsed(IMatchViewFieldProgress f)
            => f is MatchFieldView view ? MatchClientCombat.FieldElapsed(this, view.raw) : 0;
        public bool HasOffers => offers.Count > 0;
        /// <summary>`offerViews()`：只列开着的窗口。</summary>
        public List<object> OfferViews() => offersMgr.OfferViews().Cast<object>().ToList();
        public double? OvertimeAt { get => overtimeAt; set => overtimeAt = value ?? 0; }
        /// <summary>`this.draft`（IMatchBandDraftHost / IMatchBandDraftFlowHost 的读写面）。</summary>
        public MatchBandDraftState Draft { get => draft; set => draft = value; }
        /// <summary>`this.draft` → `{ order, picks, skipsLeft, turnDeadline, untimed }`（公开视图的那一份）。</summary>
        Dictionary<string, object> IMatchPublicViewHost.Draft => DraftView();
        public string DraftTurn() => MatchBandDraft.DraftTurn(this);
        public double BandTurnMs() => MatchBandDraft.BandTurnMs(this);
        public MatchSpState Sp { get => sp; set => sp = value; }
        /// <summary>`this.sp` 的公开投影（publicView 的 sp 块按 JS 形状读）。</summary>
        Dictionary<string, object> IMatchPublicViewHost.Sp => SpView();
        public string SpTurn() => MatchSpDraft.SpTurn(sp);
        public bool ItemCanGain(string id) => itemPool.CanGain(id);
        public Dictionary<string, object> UnitePlan => unitePlanObj == null ? null : KitShared.M(
            "helpers", unitePlanObj.helpers.Select(p => (object)p.playerId).ToList(),
            "leakers", unitePlanObj.leakers.Select(p => (object)p.playerId).ToList());
        public Dictionary<string, object> UniteResultView => uniteResultView;
        public bool Test => test;
        public int TestActions => testActions;
        public bool TestTimers => testTimers;
        public List<Dictionary<string, object>> TestLog => testLog;
        public double StartedAt => startedAt;

        // IMatchHost.BossPool 与 IMatchPublicViewHost.BossPool 同名不同类型：显式实现后者。
        Dictionary<string, double> IMatchPublicViewHost.BossPool
        {
            get
            {
                if (bossPool == null) return null;
                return new Dictionary<string, double>(StringComparer.Ordinal)
                {
                    ["hp"] = Math.Max(0, Math.Floor(bossPool.Hp + 0.5)),
                    ["maxHp"] = Math.Floor(bossPool.MaxHp + 0.5),
                };
            }
        }
        // 字段类型是 List<string>，而 IMatchHost 上的是 IEnumerable<string>：显式实现 List 版本。
        List<string> IMatchPublicViewHost.BannedChess => bannedChess;

        // 首领伤害前 3（`bossPool.ops` 存在时）：座位号用于并列。
        List<Dictionary<string, object>> IMatchPublicViewHost.LeaderTop
            => bossPool == null || bossPool.Ops == null
                ? null : MatchBossRounds.LeaderTopView(bossPool, players.Values);

        // IMatchViewsHost
        public bool DraftHasPick(string playerId)
            => draft != null && playerId != null && draft.picks.ContainsKey(playerId);
        public bool HasDraft => draft != null;
        public bool SpHasPick(string playerId)
            => sp != null && playerId != null && sp.picks.ContainsKey(playerId);
        public bool HasSp => sp != null;
        List<IMatchViewField> IMatchViewsHost.Fields
            => fields.Select(f => (IMatchViewField)new MatchFieldView(f)).ToList();
        public bool IsUniteHelper(IMatchViewPlayer ps)
            => unitePlanObj != null && ps is MatchPlayerState p && unitePlanObj.helpers.Contains(p);

        // IMatchPendingLpHost
        public double LpCapPerRound => boot.gd.LpCapPerRound;
        public bool HasLastResult(string playerId) => lastResults.ContainsKey(playerId);
        public object LastResult(string playerId)
            => lastResults.TryGetValue(playerId, out var r) ? r : null;
        public double? UniteLeft(IMatchViewPlayer ps) => null;
        List<IMatchPendingLpField> IMatchPendingLpHost.Fields
            => fields.Select(f => (IMatchPendingLpField)new MatchFieldView(f)).ToList();

        /// <summary>m.public 整帧。</summary>
        public Dictionary<string, object> PublicView() => MatchPublicView.PublicView(this);
    }
}
