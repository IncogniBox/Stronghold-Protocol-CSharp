// Stronghold.Sim / Match/MatchTestHost.cs
//
// 第 660 批：把 `testCommands.js`（`MatchTestCommands`，596 批的纯逻辑）接到一局上 ——
// `MatchSession : IMatchTestCommandsHost`：
//   * `g.test` 的门禁（test / 宿主 / 观战）、限流、审计与 16 条命令走已对拍的纯逻辑；
//   * 内容表 / 棋手 / 首领血池按最小接口适配（`IMatchTestData` / `IMatchTestPlayer` / `IMatchTestBossPool`）；
//   * 阶段跳转（round / battleCheck / prep / sp / combat / advance / timers）接已接通的
//     `MatchBandDraft` / `MatchPrep` / `MatchSpDraftFlow` / `MatchBossRounds`。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class MatchSession : IMatchTestCommandsHost
    {
        sealed class MatchTestDataRef : IMatchTestData
        {
            readonly MatchSession m;
            public MatchTestDataRef(MatchSession m) { this.m = m; }
            IMatchGameData Gd => m.boot.gd;
            public Dictionary<string, object> Chess(string id) => Gd.Chess(id);
            public Dictionary<string, object> Item(string id) => Gd.Item(id);
            public Dictionary<string, object> Bond(string id) => Gd.Bond(id);
            public Dictionary<string, object> Enemy(string key) => Gd.Enemy(key);
            public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
                => Gd.PlaceableTokens(chessId, loadout);
            public HashSet<string> ModeInactiveBonds => Gd.ModeInactiveBonds;
            public Dictionary<string, object> ShopSlots(double level) => Gd.ShopSlots((int)level);
            public bool BandAllowed(string id) => Gd.BandAllowed(id);
            public double StartLp(string id) => Gd.StartLp(id);
            public HashSet<string> InactiveEnemies => Gd.InactiveEnemies;
            public int LastRound => Gd.LastRound;
            public int HiddenRound => Gd.HiddenRound ?? 0;
            public int BossRound => Gd.BossRound;
            public List<int> SpRounds() => Gd.SpRounds().Select(x => (int)x).ToList();
            public string ModeId => Gd.ModeId;
        }

        sealed class MatchTestPlayerRef : IMatchTestPlayer
        {
            readonly MatchSession m;
            public readonly MatchPlayerState ps;
            public MatchTestPlayerRef(MatchSession m, MatchPlayerState ps) { this.m = m; this.ps = ps; }
            public string PlayerId => ps.playerId;
            public bool Spectator => ps.spectator;
            public bool Alive => ps.alive;
            public double Funds => ps.funds;
            public double Lp { get => ps.lp; set => ps.lp = value; }
            public string BandId { get => ps.bandId; set => ps.bandId = value; }
            public Dictionary<string, double> Layers => ps.layers;
            public Dictionary<string, double> BondCountBonus => ps.bondCountBonus;
            public Dictionary<string, object> Shop => ps.shop;
            public List<Dictionary<string, object>> Hand => ps.hand;
            public List<Dictionary<string, object>> Temp => ps.temp;
            public object TestShopNext
            {
                get => ps._testShopNext;
                set => ps._testShopNext = value as List<object>;
            }
            public IMatchTestData Data => m.TestDataRef;
            public double AddFunds(double n, string reason) => ps.AddFunds(n);
            public bool AcquireChess(string id, string source) => ps.AcquireChess(id, source) != null;
            public bool AcquireItem(string id, string source, bool displayed)
                => ps.AcquireItem(id, source, displayed: displayed) != null;
            public Dictionary<string, object> Find(double uid) => ps.Find(uid);
            public Dictionary<string, object> NewPiece(string kind, string id, double count, double ownerUid)
                => ps.NewPiece(kind, id, KitShared.M("count", count, "ownerUid", ownerUid));
            public void Stow(Dictionary<string, object> piece, bool allowTemp) => ps.Stow(piece, allowTemp);
            public void Dirty() => ps.Dirty();
            public double AddLayers(string bondId, double n, string reason) => ps.AddLayers(bondId, n, false, reason);
            public void Recompute() => ps.Recompute();
            public Dictionary<string, object> LevelUp() => ps.LevelUp();
            public Dictionary<string, object> LoadoutFor(Dictionary<string, object> rec) => ps.LoadoutFor(rec);
            public bool FieldsStandIn(Dictionary<string, object> rec) => ps.FieldsStandIn(rec);
        }

        sealed class MatchTestFieldRef : IMatchTestField
        {
            readonly Dictionary<string, object> f;
            public MatchTestFieldRef(Dictionary<string, object> f) { this.f = f; }
            public bool Live => Json.Truthy(KitShared.Get(f, "live"));
        }

        sealed class MatchTestBossPoolRef : IMatchTestBossPool
        {
            readonly IMatchBossPool pool;
            public MatchTestBossPoolRef(IMatchBossPool pool) { this.pool = pool; }
            public double MaxHp => pool.MaxHp;
            public double Hp
            {
                get => pool.Hp;
                set
                {
                    if (pool is MatchFinalAssault.SharedBossPool sb) sb.hp = value;
                }
            }
        }

        MatchTestDataRef _testDataRef;
        MatchTestDataRef TestDataRef => _testDataRef ??= new MatchTestDataRef(this);
        /// <summary>`this._testHeld` / `_testArmed` 的只读视图（对拍用）。</summary>
        public MatchTestHeldTimer TestHeldView => _testHeld;
        public MatchTestHeldTimer TestArmedView => _testArmed;

        static MatchPlayerState PlayerOf(IMatchTestPlayer ps)
            => ps is MatchTestPlayerRef r ? r.ps : null;

        // ---- IMatchTestCommandsHost ----------------------------------------------------------------------------------
        bool IMatchTestCommandsHost.Test => test;
        bool IMatchCombatHost.Dev => dev;
        bool IMatchTestCommandsHost.Dev => dev;
        void IMatchTestCommandsHost.AddDevSpawn(string enemyKey, int count, int routeIndex)
        {
            var w = wave;
            if (w == null) return;
            int routes = w.routes?.Count ?? 0;
            int ri = routeIndex >= 0
                ? Math.Min(routeIndex, Math.Max(0, routes - 1))
                : (routes > 0 ? devSpawnSeq % routes : 0);
            devSpawnSeq++;
            var spec = MatchWaves.DevSpawnSpec(boot.gd, enemyKey, count, ri, w.routes);
            w.spawns.Add(spec);
            // 服务端战斗已经在跑（全量模拟）：把这条出怪当场注入，客户端立刻看到并计入总数。
            if (runtimeFields == null) return;
            int injected = 0;
            foreach (var f in runtimeFields)
            {
                if (f == null || !f.live) continue;
                if (f.battle is Battle battle) { battle.QueueSpawn(spec, true); injected++; }
            }
            Console.WriteLine($"[dbg-spawn] injected into {injected} live field(s)");
        }
        bool IMatchTestCommandsHost.HasLiveServerBattle
            => runtimeFields != null && runtimeFields.Any(f => f != null && f.live && f.battle is Battle);
        IMatchTestData IMatchTestCommandsHost.GData => TestDataRef;
        bool IMatchTestCommandsHost.TestTimers { get => testTimers; set => testTimers = value; }
        MatchTestHeldTimer IMatchTestCommandsHost.TestHeld { get => _testHeld; set => _testHeld = value; }
        MatchTestHeldTimer IMatchTestCommandsHost.TestArmed { get => _testArmed; set => _testArmed = value; }
        string IMatchTestCommandsHost.HostId => hostId;
        double IMatchTestCommandsHost.Now => sched.Now();
        List<IMatchTestField> IMatchTestCommandsHost.Fields
            => fields.Select(f => (IMatchTestField)new MatchTestFieldRef(f)).ToList();
        object IMatchTestCommandsHost.PhaseTimer { get => _phaseTimer; set => _phaseTimer = value; }
        IMatchTestBossPool IMatchTestCommandsHost.BossPool
            => bossPool == null ? null : new MatchTestBossPoolRef(bossPool);
        List<IMatchTestPlayer> IMatchTestCommandsHost.AlivePlayers()
            => AlivePlayerList().Select(p => (IMatchTestPlayer)new MatchTestPlayerRef(this, p)).ToList();
        int IMatchTestCommandsHost.TestSeq { get => testSeq; set => testSeq = value; }
        int IMatchTestCommandsHost.TestActions { get => testActions; set => testActions = value; }
        Dictionary<string, List<double>> IMatchTestCommandsHost.TestRate => testRate;
        object IMatchTestCommandsHost.TestOutcome { get => testOutcome; set => testOutcome = value as Dictionary<string, object>; }
        void IMatchTestCommandsHost.MarkPrivate(IMatchTestPlayer ps) => MarkPrivate(PlayerOf(ps));
        void IMatchTestCommandsHost.Finish(object outcome)
            => Finish(outcome as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal));
        void IMatchTestCommandsHost.EliminateBroken() => MatchSettle.EliminateBroken(this);
        void IMatchTestCommandsHost.StartRound(int round, Action after) => MatchRoundStart.StartRound(this, round, after);
        void IMatchTestCommandsHost.OpenTeamLp() => MatchBossRounds.OpenTeamLp(this);
        void IMatchTestCommandsHost.FinishBandDraft() => MatchBandDraft.FinishBandDraft(this, false);
        void IMatchTestCommandsHost.EnterPrep() => MatchPrep.EnterPrep(this);
        void IMatchTestCommandsHost.FinishSpDraft() => MatchSpDraftFlow.FinishSpDraft(this);
        void IMatchTestCommandsHost.EnterSpDraft() => MatchSpDraftFlow.EnterSpDraft(this);
        void IMatchTestCommandsHost.PrepDeadline() => MatchPrep.PrepDeadline(this);
        List<string> IMatchTestCommandsHost.SpOrder => sp?.order ?? new List<string>();
        Dictionary<string, object> IMatchTestCommandsHost.SpPicks
        {
            get
            {
                var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                if (sp != null) foreach (var kv in sp.picks) outp[kv.Key] = (double)kv.Value;
                return outp;
            }
        }
        bool IMatchTestCommandsHost.HasDraft => draft != null;
        void IMatchTestCommandsHost.SetDraftPick(string playerId, string bandId)
        {
            if (draft != null && draft.picks != null) draft.picks[playerId] = bandId;
        }
        void IMatchTestCommandsHost.SetDraftTurnDeadline(double value)
        {
            if (draft != null) draft.turnDeadline = value;
        }
        Dictionary<string, object> IMatchTestCommandsHost.PickBand(IMatchTestPlayer ps, string id)
            => MatchBandDraft.PickBand(this, PlayerOf(ps), id);
        bool IMatchTestCommandsHost.BandTaken(string id, string playerId)
            => MatchBandDraft.BandTaken(this, id, playerId);
        object IMatchTestCommandsHost.TurnTimer { get => _turnTimer; set => _turnTimer = value; }
        void IMatchTestCommandsHost.BumpTurnToken() => _turnToken++;
        int IMatchTestCommandsHost.AddBounty(IMatchTestPlayer ps, Dictionary<string, object> src)
            => MatchSpDraft.AddBounty(this, PlayerOf(ps), src) == null ? 0 : 1;
        Dictionary<string, object> IMatchTestCommandsHost.PickPersonalChoice(IMatchTestPlayer ps, object idx, object choiceId)
            => MatchSpDraft.PickPersonalChoice(this, PlayerOf(ps), idx, choiceId as string);
        Dictionary<string, object> IMatchTestCommandsHost.PickCard(IMatchTestPlayer ps, object idx)
            => MatchSpDraft.PickCard(this, PlayerOf(ps), idx);
        List<object> IMatchTestCommandsHost.WaveRoutes => wave?.routes ?? new List<object>();
    }
}
