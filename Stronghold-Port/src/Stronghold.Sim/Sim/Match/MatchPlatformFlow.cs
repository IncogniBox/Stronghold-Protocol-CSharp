// Stronghold.Sim / Match/MatchPlatformFlow.cs
//
// 逐行移植自原工程 server/match/match/platform.js 的**平台入口**（类本体中可对拍的那一段）：
//   * `start()` —— 开局：数据不可用则直接以 error 结束，否则进 INFO_CHECK（开发者「全量模拟」直接跳战斗）；
//   * `handle()` —— 一条 C2S：观战席只认 g.watch / g.publicFull（测试房的 g.test 例外）、终局后的陈旧战报静默、
//     形状层判据、`_handle` 的异常隔离与 flush；
//   * `setLoadout` / `setSupport` / `setSkins` —— 对局中的调配 / 助战 / 皮肤（相位门禁、休整期合并与召唤重算）；
//   * `onDisconnect` / `onReconnect` / `resendPublic` / `_resync` —— 断线、重连与整帧重发。
// `onLeave` / `_quit` / `dispose` 是另一簇（中途退出与清理），随下一批落地。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>平台面要读的内容表（`ps.gd.chess`）。</summary>
    public interface IMatchPlatformData
    {
        Dictionary<string, object> Chess(string id);
    }

    /// <summary>平台面要碰的一名棋手。</summary>
    public interface IMatchPlatformPlayer
    {
        string PlayerId { get; }
        string Name { get; }
        bool IsBot { get; }
        bool Left { get; set; }
        bool Connected { get; set; }
        bool Ready { get; }
        bool Spectator { get; }
        bool Autoplay { get; set; }
        bool Alive { get; }
        double Lp { get; set; }
        string BandId { get; set; }
        IMatchPlatformData Data { get; }
        /// <summary>`ps.setLoadout(loadout, ops, { merge })` → 是否接受。</summary>
        bool SetLoadout(Dictionary<string, object> loadout, object ops, bool merge);
        bool SetSkins(object skins);
        List<Dictionary<string, object>> AllChess();
        Dictionary<string, object> LoadoutFor(Dictionary<string, object> rec);
        void ReconcileTokensFor(Dictionary<string, object> owner);
        void Recompute();
        void ResetLastPriv();
        /// <summary>`ps.eliminate(passedRound)`。</summary>
        void Eliminate(int passedRound);
    }

    /// <summary>一块战斗场地（中途退出要收尾的那部分）。</summary>
    public interface IMatchPlatformField
    {
        string FieldId { get; }
        bool Live { get; }
        /// <summary>'normal' / 'boss' / 'hidden' / 'unite'。</summary>
        string Kind { get; }
        List<string> Players { get; }
        bool Cc { get; }
        Dictionary<string, object> Result { get; set; }
        void ForceEnd(string reason);
    }

    /// <summary>`this.runner`。</summary>
    public interface IMatchPlatformRunner { void Stop(); }


    /// <summary>平台入口需要的一局（JS 的 `m`）。</summary>
    public interface IMatchPlatformHost
    {
        bool Disposed { get; set; }
        bool Ended { get; }
        bool ClientCombat { get; }
        bool Test { get; }
        /// <summary>「全量模拟」对局。</summary>
        bool Dev { get; }
        IMatchGameData Gd { get; }
        string Phase { get; set; }
        string RoomCode { get; }
        object Rules { get; }
        bool HasVisibleChess { get; }
        int PoolSize { get; }
        IMatchPlatformPlayer Player(string playerId);
        IMatchPlatformPlayer SpectatorPlayer(string playerId);
        IMatchPlatformPlayer AnySeat(string playerId);
        List<IMatchPlatformPlayer> Players { get; }
        void LogError(string line);
        void MarkPublic();
        void MarkPrivate(IMatchPlatformPlayer ps);
        void Flush(bool full = false);
        void Finish(Dictionary<string, object> outcome);
        void EnterInfoCheck();
        void EnterBattleCheck();
        /// <summary>「全量模拟」跳过简报时关闭规程盟约分组选择，但不套用任何一组的禁用（两组核心盟约都保留）。</summary>
        void OpenAllBondGroupsForDev();
        void Guard(Action fn);
        void ReportError(string label, Exception e);
        /// <summary>`this._handle(ps, msg)`。</summary>
        Dictionary<string, object> HandleIntent(IMatchPlatformPlayer ps, Dictionary<string, object> msg);
        /// <summary>`this.applyTestCommand(ps, msg)`。</summary>
        Dictionary<string, object> ApplyTestCommand(IMatchPlatformPlayer ps, Dictionary<string, object> msg);
        void CancelSetupVote();
        void Resume();
        void AuthorityLost(IMatchPlatformPlayer ps, string reason);
        void RehearsalHostChanged();
        /// <summary>`this._rerollStartAt.delete(playerId)`：永久离席的座位带走它的重抽冷却。</summary>
        void ForgetRerollStart(string playerId);
        /// <summary>`this._peekForget(playerId)`：速查订阅不跨连接 / 离席存活。</summary>
        void PeekForget(string playerId) { }
        void SendPrivate(IMatchPlatformPlayer ps, bool full);
        /// <summary>`this.publicView()`（`_resync` 的整帧单播）。</summary>
        Dictionary<string, object> PublicView();
        void ResendBattle(IMatchPlatformPlayer ps);
        void SendTo(string playerId, Dictionary<string, object> payload);
        Dictionary<string, object> LastResultMsg { get; }
        // 观战面（MatchWatch）
        bool Follows(IMatchPlatformPlayer ps);
        void FollowScout(IMatchPlatformPlayer ps, bool keep);
        List<IMatchWatchField> WatchFields { get; }
        IMatchWatchField WatchTargetField(IMatchPlatformPlayer ps);
        void WatchSendField(string playerId, string fieldId);
        WatchMap Watchers { get; }

        // 中途退出 / 清理
        List<IMatchPlatformPlayer> Order { get; }
        List<IMatchPlatformPlayer> AlivePlayers();
        List<IMatchPlatformField> BattleFields { get; }
        double? TeamLp { get; }
        int Round { get; }
        bool HasDraft { get; }
        Dictionary<string, string> DraftPicks { get; }
        string DraftTurn();
        string DefaultBand(string playerId);
        void StartDraftTurn();
        bool HasBossWaves { get; }
        void PlanBossWaves();
        void MaybeEndInfo();
        void MaybeEndPrep();
        string SpTurn();
        void StartSpTurn();
        void OffersChanged();
        void TickerText(Dictionary<string, object> message, int priority);
        Dictionary<string, object> SyntheticResult(List<string> players);
        void FieldDone(IMatchPlatformField f);
        void SyncTeamLp();
        // dispose
        IMatchPlatformRunner Runner { get; }
        void StopClientCombat();
        void CancelRehearsal();
        void OffersDispose();
        HashSet<object> Timers { get; }
        object PubTimer { get; set; }
        void SchedClear(object handle);
        void SchedDispose();
        bool OwnsScheduler { get; }
        IEnumerable<IMatchPlatformPlayer> Spectators { get; }
    }

    public sealed class MatchPlatformFlow
    {
        readonly IMatchPlatformHost h;

        public MatchPlatformFlow(IMatchPlatformHost host) { h = host; }

        static object Get(object o, string k) => KitShared.Get(o, k);
        static Dictionary<string, object> Obj(object o) => o as Dictionary<string, object>;

        /// <summary>`GAME_TYPES`：C2S 表里所有以 g. / b. 开头的键。</summary>
        static readonly HashSet<string> GAME_TYPES = new HashSet<string>(
            ProtocolC2S.C2S.Keys.Where(t => t.StartsWith("g.", StringComparison.Ordinal) || t.StartsWith("b.", StringComparison.Ordinal)),
            StringComparer.Ordinal);

        public void Start()
        {
            if (h.Disposed || h.Ended || h.Phase != "LOBBY") return;
            h.Guard(() =>
            {
                if (!h.HasVisibleChess || h.PoolSize == 0)
                {
                    h.LogError("[" + "match " + h.RoomCode + "] game data unusable (no chess pool) — ending the match");
                    h.Phase = "INFO_CHECK";
                    h.MarkPublic();
                    h.Flush(true);
                    h.Finish(new Dictionary<string, object>(StringComparer.Ordinal) { ["victory"] = false, ["reason"] = "error" });
                    return;
                }
                // 「全量模拟」：跳过信息确认 / 策略起草，直接分配默认策略进战斗。
                if (h.Dev) SkipToBattle(h);
                else h.EnterInfoCheck();
            });
        }

        /// <summary>
        /// 「全量模拟」开局：按座位顺序分配默认策略与初始目标生命，标记信息已确认，然后进战斗检查（第 1 回合）。
        /// 与 Forge 的 `skipToBattle()` 同义；正常对局永远不走这里。
        /// </summary>
        public static void SkipToBattle(IMatchPlatformHost h)
        {
            // 规程单人局有「盟约分组」简报选择；跳过 INFO_CHECK 时必须把它关上，
            // 否则 bondChoice.picked 永远是 null（bondChoiceOpen = true），之后买人 / 发牌都会被拒绝。
            // 全量模拟不套用分组禁用，两组核心盟约都留在池子里，方便测任意 mod。
            h.OpenAllBondGroupsForDev();
            foreach (var ps in h.Order ?? new List<IMatchPlatformPlayer>())
            {
                if (ps == null || ps.IsBot || ps.Left) continue;
                string id = h.DefaultBand(ps.PlayerId);
                if (string.IsNullOrEmpty(id)) continue;
                ps.BandId = id;
                ps.Lp = h.Gd.StartLp(id);
                h.MarkPrivate(ps);
            }
            h.EnterBattleCheck();
        }

        /// <summary>一条已验证的 C2S：观战席 / 终局 / 形状门禁，然后是 `_handle` 的异常隔离与 flush。</summary>
        public Dictionary<string, object> Handle(string playerId, Dictionary<string, object> msg)
        {
            var ps = h.AnySeat(playerId);
            if (ps == null || ps.IsBot || ps.Left) return MatchCommon.Fail("NOT_IN_ROOM");
            string t = Get(msg, "t") as string;
            if (ps.Spectator && !(t == "g.watch"))
            {
                if (ps.Spectator && h.Test && t == "g.test")
                {
                    Dictionary<string, object> res;
                    try { res = h.ApplyTestCommand(ps, msg); }
                    catch (Exception e) { h.ReportError("handle g.test", e); res = MatchCommon.Fail("INTERNAL"); }
                    try { h.Flush(); } catch (Exception e) { h.ReportError("flush", e); }
                    return res != null && res.ContainsKey("error") ? res : MatchCommon.Ok();
                }
                return MatchCommon.Fail("SPECTATOR");
            }
            if (h.Disposed || h.Ended)
            {
                // 跨过对局结束的战报是陈旧的：静默忽略，绝不报错。
                if (t == "b.rehearsalResult") return MatchCommon.Ok();
                return h.ClientCombat && (t == "b.progress" || t == "b.result") ? MatchCommon.Ok() : MatchCommon.Fail("WRONG_PHASE");
            }
            if (msg == null || t == null || !GAME_TYPES.Contains(t)) return MatchCommon.Fail("BAD_MSG");
            Dictionary<string, object> res2;
            try { res2 = h.HandleIntent(ps, msg); }
            catch (Exception e) { h.ReportError("handle " + t, e); res2 = MatchCommon.Fail("INTERNAL"); }
            try { h.Flush(); } catch (Exception e) { h.ReportError("flush", e); }
            if (res2 != null && res2.ContainsKey("error")) return res2;
            return MatchCommon.Ok();
        }

        /// <summary>
        /// 宿主专属的异步输入，由 testTrace 记账，绝不走 C2S。发行包没有 externalAI（llmGate 的 release 闸门），
        /// 因此这里 guard 之后是无操作；接口与日志方法表仍与 0.4 一致。
        /// </summary>
        public void ExternalReply(double id, object reply, bool failed)
        {
            h.Guard(() => { });
        }

        /// <summary>对局中的 `room.loadout`：INFO_CHECK 整份替换；`prepLoadout: prep` 档在休整期再收一次浅合并。</summary>
        public Dictionary<string, object> SetLoadout(string playerId, Dictionary<string, object> loadout, object ops = null)
        {
            var ps = h.Player(playerId);
            if (ps == null || ps.IsBot || ps.Left) return MatchCommon.Fail("NOT_IN_ROOM");
            // 0.4：休整期再收一次只看房间规则 `prepLoadout === 'prep'`（内容声明不再参与）
            bool prep = h.Phase == "PREP" && Rules.RuleOption(h.Rules, "prepLoadout") == "prep";
            if (h.Disposed || h.Ended || (h.Phase != "INFO_CHECK" && !prep))
                return MatchCommon.Fail("WRONG_PHASE", "loadout locked for this match");
            if (prep && ps.Ready)
                return MatchCommon.Fail("WRONG_PHASE", "loadout locked for this match");
            var res = MatchCommon.Ok();
            h.Guard(() =>
            {
                var before = prep
                    ? ps.AllChess().Select(owner => new KeyValuePair<Dictionary<string, object>, Dictionary<string, object>>(
                        owner, ps.LoadoutFor(ps.Data.Chess(Get(owner, "id") as string)))).ToList()
                    : new List<KeyValuePair<Dictionary<string, object>, Dictionary<string, object>>>();
                if (!ps.SetLoadout(loadout, ops, prep))
                {
                    res = MatchCommon.Fail("BAD_TARGET", "loadout does not match the game data");
                    return;
                }
                if (prep)
                {
                    foreach (var pair in before)
                    {
                        var next = ps.LoadoutFor(ps.Data.Chess(Get(pair.Key, "id") as string));
                        if (new[] { "skillIndex", "moduleId", "potential", "cultivate" }
                            .Any(key => !Equals(Get(pair.Value, key), Get(next, key))))
                            ps.ReconcileTokensFor(pair.Key);
                    }
                    ps.Recompute();
                }
                else h.MarkPrivate(ps);
            });
            return res;
        }

        /// <summary>对局中的 `room.skins`：任何相位都收（只改外观）；空选择是合法的。</summary>
        public Dictionary<string, object> SetSkins(string playerId, object skins)
        {
            var ps = h.Player(playerId);
            if (ps == null || ps.IsBot || ps.Left) return MatchCommon.Fail("NOT_IN_ROOM");
            var res = MatchCommon.Ok();
            h.Guard(() =>
            {
                if (!ps.SetSkins(skins))
                {
                    res = MatchCommon.Fail("BAD_MSG", "bad skin selection");
                    return;
                }
                h.MarkPrivate(ps);
                h.MarkPublic();
            });
            return res;
        }

        public void OnDisconnect(string playerId)
        {
            var ps = h.Player(playerId);
            if (ps == null || ps.IsBot || h.Disposed) return;
            h.Guard(() =>
            {
                ps.Connected = false;
                // 掉线者的沉默绝不算同意重抽。
                h.CancelSetupVote();
                h.Resume();
                if (h.ClientCombat) h.AuthorityLost(ps, "disconnect");
                h.RehearsalHostChanged();
                // 速查订阅不跨连接存活（重连后由 g.peek 重新打开）
                h.PeekForget(playerId);
                h.MarkPublic();
            });
        }

        public void OnReconnect(string playerId)
        {
            var ps = h.Player(playerId);
            if (ps == null || ps.IsBot || ps.Left || h.Disposed) return;
            h.Guard(() =>
            {
                bool was = ps.Connected;
                ps.Connected = true;
                Resync(ps);
                if (!was) h.MarkPublic();
            });
        }

        /// <summary>某位真人的整份状态：m.public、m.private、所在 / 观看的场地；结束后是结算帧。</summary>
        public void Resync(IMatchPlatformPlayer ps)
        {
            string playerId = ps.PlayerId;
            h.SendTo(playerId, h.PublicView());
            if (!h.Ended)
            {
                if (!ps.Spectator)
                {
                    ps.ResetLastPriv();
                    h.SendPrivate(ps, true);
                }
                if (h.ClientCombat) h.ResendBattle(ps);
                else if (h.WatchFields.Count == 0 && h.Follows(ps)) h.FollowScout(ps, true);
                else
                {
                    var fid = h.Watchers.Get(playerId);
                    if (fid == null && ps.Spectator && h.WatchFields.Count > 0)
                    {
                        fid = (h.WatchTargetField(ps) ?? h.WatchFields[0]).FieldId;
                        h.Watchers.Set(playerId, fid);
                    }
                    if (fid != null) h.WatchSendField(playerId, fid);
                }
            }
            else if (h.LastResultMsg != null)
            {
                var payload = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in h.LastResultMsg) payload[kv.Key] = kv.Value;
                payload["playerId"] = playerId;
                h.SendTo(playerId, payload);
            }
        }

        /// <summary>一位真人离开房间：永久离席 → 中途退出（淘汰）。</summary>
        public void OnLeave(string playerId)
        {
            var ps = h.Player(playerId);
            if (ps == null || ps.IsBot || ps.Left || h.Disposed) return;
            h.Guard(() =>
            {
                ps.Left = true;
                h.CancelSetupVote();
                // 永久离席的座位带走它的重抽冷却（它再也发不起了）
                h.ForgetRerollStart(playerId);
                ps.Connected = false;
                ps.Autoplay = false;
                h.Watchers.Delete(playerId);
                h.PeekForget(playerId);
                if (h.Ended) return;
                h.Resume();
                if (h.ClientCombat) h.AuthorityLost(ps, "left");
                h.RehearsalHostChanged();
                h.MarkPublic();
                if (!h.Order.Any(p => !p.IsBot && !p.Left))
                {
                    h.Finish(new Dictionary<string, object>(StringComparer.Ordinal) { ["victory"] = false, ["reason"] = "abandoned" });
                    return;
                }
                Quit(ps);
            });
        }

        /// <summary>中途退出 = 被淘汰：手上所有副本立即回公共池，之后的回合 / 配对 / 首领池都没有这个座位。</summary>
        public void Quit(IMatchPlatformPlayer ps)
        {
            h.MaybeEndInfo();
            if (!ps.Alive) return;
            string phase = h.Phase;
            int passedRound = phase == "SETTLE" ? h.Round + 1 : Math.Max(1, h.Round);
            // 它自己的普通战斗已经没有人替它打了。
            foreach (var f in h.BattleFields)
            {
                if (f.Live && f.Kind == "normal" && f.Players.Count == 1 && f.Players[0] == ps.PlayerId)
                {
                    if (h.ClientCombat && f.Cc)
                    {
                        if (f.Result == null) f.Result = h.SyntheticResult(f.Players);
                        h.FieldDone(f);
                        continue;
                    }
                    try { f.ForceEnd("left"); }
                    catch (Exception e) { h.ReportError("quit forceEnd", e); }
                }
            }
            ps.Lp = 0;
            ps.Eliminate(passedRound);
            h.OffersChanged();
            h.TickerText(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["msgid"] = "{name}博士中途退出了模拟",
                ["params"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = ps.Name },
            }, 25);
            if (h.HasBossWaves && (phase == "ROUND_START" || phase == "SP_DRAFT" || phase == "PREP"))
            {
                // 首领战之前：还活着的重新配对（备战预览显示新队友 / 模板）。
                h.PlanBossWaves();
                foreach (var p in h.AlivePlayers()) p.Recompute();
            }
            // 侦察这位离席者棋盘的人跟着下一位还在的人。
            foreach (var v in ViewersOf(h))
                if (h.Watchers.Get(v.PlayerId) == "n:" + ps.PlayerId) h.FollowScout(v, false);
            h.MarkPublic();
            if (h.TeamLp != null) h.SyncTeamLp();
            if (h.AlivePlayers().Count == 0)
            {
                // 只剩被淘汰的观战者。
                h.Finish(new Dictionary<string, object>(StringComparer.Ordinal) { ["victory"] = false, ["reason"] = "eliminated" });
                return;
            }
            if (phase == "SP_DRAFT" && h.SpTurn() == ps.PlayerId) h.StartSpTurn();
            // 起草中离席的座位保留它在顺序里的位置：轮到它时由 AI 替它挑（botControlled → scheduleBandBot；
            // botPickBand 的 departedWeight）。这里只重新推进这一轮（0.4 `_quit`）。
            else if (phase == "BAND_DRAFT" && h.HasDraft && h.DraftTurn() == ps.PlayerId) h.StartDraftTurn();
            else if (phase == "PREP") h.MaybeEndPrep();
        }

        static bool Truthy(object v) => Json.Truthy(v);

        static IEnumerable<IMatchPlatformPlayer> ViewersOf(IMatchPlatformHost h)
        {
            foreach (var p in h.Order) if (!p.IsBot && !p.Left) yield return p;
            foreach (var p in h.Spectators) yield return p;
        }

        /// <summary>清理：先停跑批，再停客户端战斗 / 排练 / 窗口，然后清掉所有受跟踪的计时器。</summary>
        public void Dispose()
        {
            if (h.Disposed) return;
            h.Disposed = true;
            if (h.Runner != null) { try { h.Runner.Stop(); } catch { } }
            h.StopClientCombat();
            h.CancelRehearsal();
            try { h.OffersDispose(); } catch { }
            foreach (var handle in h.Timers) { try { h.SchedClear(handle); } catch { } }
            h.Timers.Clear();
            if (h.PubTimer != null) { try { h.SchedClear(h.PubTimer); } catch { } h.PubTimer = null; }
            if (h.OwnsScheduler) h.SchedDispose();
        }
    }
}
