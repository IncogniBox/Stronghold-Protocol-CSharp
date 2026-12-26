// Stronghold.Sim / Match/MatchClientCombat.cs
//
// 逐行移植自原工程 server/match/match/clientCombat.js 的**纯记录 / 时钟 / 授权 / 开战消息**部分（第 571 批）：
//   * `_ccField({ fieldId, kind, players, opts, boss })`——客户端战斗的场地记录（battleId + JSON BattleSpec + 授权 / 战果状态）；
//   * `_fieldElapsed(f)`——场地时钟（结束取 result.time；活着的按 startAt→now 的游戏秒，夹在 endGt / timeLimit 里）；
//   * `_authorityFor(f, exclude)`——连着的玩家里最低座位的授权人（层特质强制服务端）；
//   * `_startMsg(f, pid, { watch })`——b.start 的载荷；
//   * `_fieldByBattle(battleId)`——按 battleId 找客户端场地（reports.js 的入口）；
//   * 第 577 批：`_launch` / `_assignClient` / `_armDeadline` / `_armRelease` / `_clearFieldTimers` /
//     `_fieldDone` / `_maybeFieldsDone`——开场的授权分派、结果截止与释放的排期、场地完成后的阶段收尾。
// 其余（`_runOnServer` / `_armProgressTicker` / `_authorityLost` / `_stopClientCombat`）属于运行时管线。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`_ccField` / `_fieldElapsed` / `_authorityFor` / `_startMsg` 要读的一局。</summary>
    public interface IMatchClientCombatHost
    {
        IMatchGameData Gd { get; }
        /// <summary>`this.battlePrefix`（战斗 id 前缀）。</summary>
        string BattlePrefix { get; }
        int Round { get; }
        /// <summary>`++this._battleSeq`（战斗序号）。</summary>
        int NextBattleSeq();
        /// <summary>`this.battleContent`。</summary>
        string BattleContent { get; }
        /// <summary>`this.workshopKitModules`。</summary>
        List<object> WorkshopKitModules { get; }
        /// <summary>`this.workshopBattleModules`。</summary>
        List<object> WorkshopBattleModules { get; }
        /// <summary>`this.mods`。</summary>
        Dictionary<string, object> Mods { get; }
        /// <summary>`this.rules`（房间规则）。</summary>
        object Rules { get; }
        /// <summary>`this.cs` / `this.vs`（内容集摘要）。</summary>
        string Cs { get; }
        string Vs { get; }
        /// <summary>`this.sched.now()`。</summary>
        double Now();
        /// <summary>`this._clockNow()`（场地时钟的墙钟）。</summary>
        double ClockNow();
        /// <summary>`this.gameSpeed`。</summary>
        double GameSpeed { get; }
        /// <summary>`this.players`。</summary>
        Dictionary<string, MatchPlayerState> Players { get; }
        /// <summary>`this.spectators.has(pid)`。</summary>
        bool IsSpectator(string pid);
        /// <summary>`this._spectatorSpec(f)`。</summary>
        Dictionary<string, object> SpectatorSpec(Dictionary<string, object> f);
    }

    /// <summary>
    /// `_launch` / `_assignClient` / `_armDeadline` / `_armRelease` / `_fieldDone` / `_maybeFieldsDone` 要读的一局：
    /// 在记录 / 时钟之上补排期器（`later` / `cancel`）、暂停与瞬时调度、服务端接管与阶段收尾。
    /// </summary>
    public interface IMatchClientCombatSchedHost : IMatchClientCombatHost
    {
        /// <summary>`this.fields`（`_launch` 整列替换）。</summary>
        List<Dictionary<string, object>> Fields { get; set; }
        /// <summary>	his.phase。</summary>
        string Phase { get; set; }
        bool Paused { get; }
        /// <summary>`this.sched.instant`。</summary>
        bool InstantScheduler { get; }
        /// <summary>`this.later(delayMs, fn)`（真实毫秒；返回可取消的把手）。</summary>
        object Later(double delayMs, Action action);
        /// <summary>`this.cancel(timer)`。</summary>
        void Cancel(object timer);
        /// <summary>`this._progressTimer`（服务端场地进度刷新）。</summary>
        object ProgressTimer { get; set; }
        /// <summary>`this._runOnServer(f, reason)`（服务端接管那一批接上）。</summary>
        void RunOnServer(Dictionary<string, object> f, string reason);
        void MarkPublic();
        /// <summary>`this._finishCombat((f) =&gt; f.result)`。</summary>
        void FinishCombat(Func<Dictionary<string, object>, Dictionary<string, object>> resultOf);
        /// <summary>`this._finishUniteClient()`。</summary>
        void FinishUniteClient();
        /// <summary>`this._finishFinal(hidden, (f) =&gt; f.result)`。</summary>
        void FinishFinal(bool hidden, Func<Dictionary<string, object>, Dictionary<string, object>> resultOf);
    }

    /// <summary>`_stopClientCombat` 要读的一局：它自己的几个计时器、暂停标记与 pacer。</summary>
    public interface IMatchClientCombatStopHost : IMatchClientCombatSchedHost
    {
        /// <summary>`this._bossClock`。</summary>
        object BossClock { get; set; }
        /// <summary>`this._bossClockOn`。</summary>
        bool BossClockOn { get; set; }
        /// <summary>`this._bossPubTimer`。</summary>
        object BossPubTimer { get; set; }
        /// <summary>`this._poolTimer`。</summary>
        object PoolTimer { get; set; }
        /// <summary>`this.pacer.stop()`（没有 pacer 时什么都不做）。</summary>
        void StopPacer();
        /// <summary>`this._syncTeamLp()`。</summary>
        void SyncTeamLp();
        /// <summary>`this._clearPause()`。</summary>
        void ClearPause();
    }

    /// <summary>`_authorityLost` 要读的一局。</summary>
    public interface IMatchClientCombatLostHost : IMatchClientCombatSchedHost
    {
        /// <summary>`this._bossHandover(f, why)`。</summary>
        void BossHandover(Dictionary<string, object> f, string why);
    }

    /// <summary>`_specBattle` / `_sendStart` / `_runOnServer` 要读的一局。</summary>
    public interface IMatchClientCombatRunHost : IMatchClientCombatSchedHost
    {
        Dictionary<string, object> BattleOptsOwner { get; }
        Dictionary<string, MatchPlayerState> Spectators { get; }
        string RoomCode { get; }
        int Round { get; }
        /// <summary>`this.headlessSliceMs`（无穷 ⇒ 一口气跑完）。</summary>
        double HeadlessSliceMs { get; }
        /// <summary>`testSlice(this)`（非测试房间为 null）。</summary>
        MatchTestTrace.Slice TestSliceControl { get; }
        void CountTakeover();
        void LogInfo(string message);
        void ReportError(string label, Exception e);
        /// <summary>`this.sendTo(pid, payload)`；对方不在线返回 false。</summary>
        bool SendMessage(string playerId, Dictionary<string, object> payload);
        /// <summary>`this._bossServerRun(f)`（Boss 分支，下一批）。</summary>
        void BossServerRun(Dictionary<string, object> f);
    }

    public static class MatchClientCombat
    {
        static object Get(object o, string k) => KitShared.Get(o, k);

        static double NumOr0(object v)
        {
            double n = MatchBoard.JsNumber(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
        }

        /// <summary>
        /// 一个客户端战斗的场地记录：battleId（`&lt;prefix&gt;.&lt;round&gt;.&lt;seq&gt;[.tail]`，≤ 64 字符）+ 它的 JSON BattleSpec
        /// + 授权 / 战果状态；`progress.total` 是 spec 里排班的敌人总数（胶囊分母），`resolved` 从 null 起（只从真报告里采纳）。
        /// </summary>
        public static Dictionary<string, object> CcField(IMatchClientCombatHost m, string fieldId, string kind,
            List<string> players, Dictionary<string, object> opts, Dictionary<string, object> boss = null)
        {
            string seq = m.BattlePrefix + "." + m.Round.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + "." + m.NextBattleSeq().ToString(System.Globalization.CultureInfo.InvariantCulture);
            // 0.4：协议 id ≤ 64 字符，场地 id 原样作后缀（不再替换字符）
            string tail = fieldId ?? "";
            string battleId = seq.Length + 1 + tail.Length <= 64 ? seq + "." + tail : seq;
            var specIn = new Dictionary<string, object>(StringComparer.Ordinal);
            if (opts != null) foreach (var kv in opts) specIn[kv.Key] = kv.Value;
            specIn["battleId"] = battleId;
            specIn["fieldId"] = fieldId;
            specIn["kind"] = kind;
            specIn["content"] = m.BattleContent;
            specIn["boss"] = boss;
            specIn["workshopKits"] = m.WorkshopKitModules;
            specIn["workshopBattle"] = m.WorkshopBattleModules;
            // 0.4：`morphBattleOpt(this.rules)` 只从房间规则给 morphPairing（不再读 m.morphPairing）
            if (Rules.RuleOption(m.Rules, "morphPairing") == "plus") specIn["morphPairing"] = "plus";
            specIn["cs"] = m.Cs;
            specIn["vs"] = m.Vs;
            var spec = Spec.BuildBattleSpec(specIn);
            double total = 0;
            foreach (var x in Get(spec, "spawns") as List<object> ?? new List<object>())
            {
                var tag = Get(x, "tag") as string;
                if (tag == "boss" || tag == "part" || Equals(Get(x, "countInTotal"), false)) continue;
                double n = MatchBoard.JsNumber(Get(x, "count"));
                double c = double.IsNaN(n) || n == 0 ? 1 : n;
                total += Math.Max(1, Math.Floor(c));
            }
            double now = m.Now();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cc"] = true,
                ["fieldId"] = fieldId,
                ["kind"] = kind,
                ["players"] = players.Cast<object>().ToList(),
                ["battleId"] = battleId,
                ["spec"] = spec,
                ["battle"] = null,
                ["live"] = true,
                ["done"] = false,
                ["mode"] = null,
                ["authority"] = null,
                ["startAt"] = now,
                ["result"] = null,
                ["resultSource"] = null,
                ["timeline"] = null,
                ["endGt"] = null,
                ["progress"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["gt"] = 0.0, ["killed"] = 0.0, ["total"] = total, ["leaks"] = 0.0,
                    ["resolved"] = null, ["done"] = false,
                },
                ["lastProgressAt"] = now,
                ["bossAcked"] = 0.0,
                ["bossBy"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["lpAcked"] = 0.0,
                ["lpCum"] = 0.0,
                ["deadlineTimer"] = null,
                ["doneTimer"] = null,
                ["waitTimer"] = null,
                ["bossReported"] = null,
                ["lpReported"] = 0.0,
                ["credit"] = null,
                ["demoted"] = new HashSet<string>(StringComparer.Ordinal),
                ["heldResult"] = null,
                ["leaksBy"] = null,
            };
        }

        /// <summary>这块场地跑了多少游戏秒（结束的取 `result.time`；活着的按场地时钟，夹在 endGt / 时限里）。</summary>
        public static double FieldElapsed(IMatchClientCombatHost m, Dictionary<string, object> f)
        {
            var result = Get(f, "result") as Dictionary<string, object>;
            if (Json.Truthy(Get(f, "done")) && result != null && Get(result, "time") is double rt
                && !double.IsNaN(rt) && !double.IsInfinity(rt))
                return rt;
            double gt = Math.Max(0, ((m.ClockNow() - NumOr0(Get(f, "startAt"))) / 1000) * m.GameSpeed);
            var endGt = Get(f, "endGt");
            if (endGt != null) return Math.Min(gt, NumOr0(endGt));
            var spec = Get(f, "spec") as Dictionary<string, object>;
            double specLim = NumOr0(Get(spec, "timeLimit"));
            double lim = specLim > 0 ? specLim : MatchFields.HARD_CAP_SECONDS;
            return Math.Min(gt, lim);
        }

        /// <summary>谁负责模拟这块场地：连着的玩家里座位最低的那位（层特质强制服务端 ⇒ null）。</summary>
        public static string AuthorityFor(IMatchClientCombatHost m, Dictionary<string, object> f, string exclude = null)
        {
            if (OperatorTraits.RequiresTraitLayerAuthority(Get(f, "spec") as Dictionary<string, object>, m.Gd)) return null;
            MatchPlayerState best = null;
            var demoted = Get(f, "demoted") as HashSet<string>;
            foreach (var pid in Get(f, "players") as List<object> ?? new List<object>())
            {
                var id = pid as string;
                if (id == exclude || (demoted != null && demoted.Contains(id))) continue;
                if (!m.Players.TryGetValue(id ?? "", out var ps)) continue;
                if (ps.isBot || ps.left || !ps.connected) continue;
                if (best == null || ps.seat < best.seat) best = ps;
            }
            return best?.playerId;
        }

        /// <summary>`b.start` 的载荷（`watch`：这位不是场地的玩家，只是看）。</summary>
        public static Dictionary<string, object> StartMsg(IMatchClientCombatHost m, Dictionary<string, object> f,
            string pid, bool watch = false)
        {
            // 不是本场玩家的收件人（观战座、已淘汰者、在别处观战的队友）都拿去掉资金的 spec（PR #971）。
            var fPlayers = Get(f, "players") as List<object>;
            bool outsider = m.IsSpectator(pid) || !(fPlayers != null && fPlayers.Contains(pid));
            var spec = outsider ? m.SpectatorSpec(f) : Get(f, "spec");
            double elapsed = Math.Floor(FieldElapsed(m, f) * 1000 + 0.5) / 1000;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "b.start",
                ["battleId"] = Get(f, "battleId"),
                ["fieldId"] = Get(f, "fieldId"),
                ["kind"] = Get(f, "kind"),
                ["spec"] = spec,
                ["authoritative"] = !Json.Truthy(Get(f, "done")) && Get(f, "verifyJob") == null
                    && Equals(Get(f, "mode"), "client") && Equals(Get(f, "authority"), pid) && !watch,
                ["startAt"] = Get(f, "startAt"),
                ["serverNow"] = m.Now(),
                ["elapsed"] = elapsed,
                ["speed"] = m.GameSpeed,
                ["watch"] = watch,
                ["done"] = Json.Truthy(Get(f, "done")),
            };
        }

        /// <summary>按 battleId 找客户端场地（只认 `f.cc`；不是字符串 ⇒ null）。</summary>
        public static Dictionary<string, object> FieldByBattle(IEnumerable<Dictionary<string, object>> fields, string battleId)
        {
            if (battleId == null) return null;
            foreach (var f in fields ?? Enumerable.Empty<Dictionary<string, object>>())
                if (Json.Truthy(Get(f, "cc")) && Equals(Get(f, "battleId"), battleId)) return f;
            return null;
        }

        // ---- 开场的分派与计时器（clientCombat.js 16–166 / 219–249） -------------------------------------------------

        static void CancelKey(IMatchClientCombatSchedHost m, Dictionary<string, object> f, string key, bool assignNull)
        {
            var timer = Get(f, key);
            if (timer != null) m.Cancel(timer);
            if (assignNull) f[key] = null;
        }

        /// <summary>`_clearFieldTimers(f)`：取消五个排期把手并清掉复算作业（不是客户端场地就什么都不做）。</summary>
        public static void ClearFieldTimers(IMatchClientCombatSchedHost m, Dictionary<string, object> f)
        {
            if (f == null || !Json.Truthy(Get(f, "cc"))) return;
            foreach (var k in new[] { "deadlineTimer", "doneTimer", "waitTimer", "sliceTimer", "verifyTimer" })
                CancelKey(m, f, k, true);
            f["job"] = null;
            f["verifyJob"] = null;
        }

        /// <summary>给每块场地定授权人（连着的真人）或交给服务端跑。</summary>
        public static void Launch(IMatchClientCombatSchedHost m, List<Dictionary<string, object>> fields)
        {
            double now = m.Now();
            m.Fields = fields;
            foreach (var f in fields) { f["startAt"] = now; f["lastProgressAt"] = now; }
            foreach (var f in fields)
            {
                var auth = AuthorityFor(m, f);
                if (auth != null) AssignClient(m, f, auth);
                else m.RunOnServer(f, "no-human");
            }
        }

        /// <summary>把场地交给一位客户端：记授权、清旧截止；Boss / 隐秘核心场地不排截止（血池 / 队伍 LP / 静默看门狗收尾）。</summary>
        public static void AssignClient(IMatchClientCombatSchedHost m, Dictionary<string, object> f, string pid)
        {
            f["mode"] = "client";
            f["authority"] = pid;
            f["lastProgressAt"] = m.Now();
            CancelKey(m, f, "deadlineTimer", true);
            string kind = Get(f, "kind") as string;
            if (kind == "boss" || kind == "hidden") return;
            if (m.Paused) { f["rearmDeadline"] = true; return; }
            ArmDeadline(m, f);
        }

        /// <summary>客户端场地的结果截止：时限（场地时钟）+ `RESULT_GRACE_MS`，到点服务端接管。</summary>
        public static void ArmDeadline(IMatchClientCombatSchedHost m, Dictionary<string, object> f)
        {
            CancelKey(m, f, "deadlineTimer", true);
            if (Get(f, "verifyJob") != null) return;
            var spec = Get(f, "spec") as Dictionary<string, object>;
            double lim = NumOr0(Get(spec, "timeLimit"));
            if (!(lim > 0)) lim = 60;
            double at = NumOr0(Get(f, "startAt")) + Math.Floor((lim / m.GameSpeed) * 1000 + 0.5)
                + MatchFields.RESULT_GRACE_MS;
            f["deadlineTimer"] = m.Later(Math.Max(0, at - m.Now()), () =>
            {
                f["deadlineTimer"] = null;
                if (Json.Truthy(Get(f, "done")) || !Equals(Get(f, "mode"), "client")) return;
                m.RunOnServer(f, "timeout");
            });
        }

        /// <summary>服务端跑的普通 / 联防场地：在战斗自然结束（场地时钟）时释放战果。</summary>
        public static void ArmRelease(IMatchClientCombatSchedHost m, Dictionary<string, object> f)
        {
            CancelKey(m, f, "doneTimer", true);
            if (Json.Truthy(Get(f, "done")) || Get(f, "result") == null) return;
            if (m.Paused) { f["rearmRelease"] = true; return; }
            double doneAt = NumOr0(Get(f, "startAt"))
                + Math.Floor((NumOr0(Get(f, "endGt")) / m.GameSpeed) * 1000 + 0.5);
            double wait = m.InstantScheduler ? 0 : Math.Max(0, doneAt - m.Now());
            f["doneTimer"] = m.Later(wait, () => { f["doneTimer"] = null; FieldDone(m, f); });
        }

        /// <summary>一块场地有了最终战果：清计时器、缺战果时补合成结果、广播并看整阶段是否结束。</summary>
        public static void FieldDone(IMatchClientCombatSchedHost m, Dictionary<string, object> f)
        {
            if (f == null || Json.Truthy(Get(f, "done"))) return;
            f["done"] = true;
            f["live"] = false;
            ClearFieldTimers(m, f);
            if (Get(f, "result") == null)
            {
                var players = (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList();
                f["result"] = MatchFields.SyntheticResult(players, Get(f, "bossBy") as Dictionary<string, object>);
            }
            var progress = Get(f, "progress") as Dictionary<string, object>;
            if (progress != null) progress["done"] = true;
            m.MarkPublic();
            MaybeFieldsDone(m);
        }

        /// <summary>所有场地都完成（且全是客户端场地）时按阶段收尾：COMBAT / UNITE / 最终攻势 / 隐秘核心。</summary>
        public static void MaybeFieldsDone(IMatchClientCombatSchedHost m)
        {
            var fields = m.Fields ?? new List<Dictionary<string, object>>();
            if (fields.Count == 0) return;
            if (fields.Any(f => Json.Truthy(Get(f, "cc")) && !Json.Truthy(Get(f, "done")))) return;
            if (!fields.All(f => Json.Truthy(Get(f, "cc")))) return;
            if (m.Phase == Phase.COMBAT) m.FinishCombat(f => Get(f, "result") as Dictionary<string, object>);
            else if (m.Phase == Phase.UNITE) m.FinishUniteClient();
            else if (m.Phase == Phase.FINAL_ASSAULT || m.Phase == Phase.HIDDEN_CORE)
                m.FinishFinal(m.Phase == Phase.HIDDEN_CORE, f => Get(f, "result") as Dictionary<string, object>);
        }

        /// <summary>停掉客户端战斗的全部计时器与 headless pacer（阶段结束 / 收尾 / dispose）。</summary>
        public static void StopClientCombat(IMatchClientCombatStopHost m)
        {
            if (m.ProgressTimer != null) { m.Cancel(m.ProgressTimer); m.ProgressTimer = null; }
            if (m.BossClock != null) { m.Cancel(m.BossClock); m.BossClock = null; }
            m.BossClockOn = false;
            // 还没刷出去的 Boss 公共帧：合并后的队伍 LP 现在就写回（m.result / 结算要读它）
            if (m.BossPubTimer != null)
            {
                m.Cancel(m.BossPubTimer);
                m.BossPubTimer = null;
                m.SyncTeamLp();
                m.MarkPublic();
            }
            m.ClearPause();
            if (m.PoolTimer != null) { m.Cancel(m.PoolTimer); m.PoolTimer = null; }
            m.StopPacer();
            foreach (var f in m.Fields ?? new List<Dictionary<string, object>>()) ClearFieldTimers(m, f);
        }

        /// <summary>服务端跑的场地沿时间线推进时，按约 1 游戏秒刷一次 `m.public`。</summary>
        public static void ArmProgressTicker(IMatchClientCombatSchedHost m)
        {
            if (m.ProgressTimer != null || m.InstantScheduler) return;
            Action tick = null;
            tick = () =>
            {
                m.ProgressTimer = null;
                var fields = m.Fields ?? new List<Dictionary<string, object>>();
                if (!fields.Any(f => Json.Truthy(Get(f, "cc")) && Equals(Get(f, "mode"), "server")
                    && !Json.Truthy(Get(f, "done")) && Get(f, "timeline") != null)) return;
                m.MarkPublic();
                m.ProgressTimer = m.Later(1000, tick);
            };
            m.ProgressTimer = m.Later(1000, tick);
        }

        /// <summary>授权人掉线 / 退出：普通与联防场地交服务端接管，Boss 场地交给搭档或服务端。</summary>
        public static void AuthorityLost(IMatchClientCombatLostHost m, MatchPlayerState ps, string why)
        {
            foreach (var f in m.Fields ?? new List<Dictionary<string, object>>())
            {
                if (!Json.Truthy(Get(f, "cc")) || Json.Truthy(Get(f, "done")) || Get(f, "verifyJob") != null
                    || !Equals(Get(f, "mode"), "client") || !Equals(Get(f, "authority"), ps?.playerId)) continue;
                string kind = Get(f, "kind") as string;
                if (kind == "boss" || kind == "hidden") m.BossHandover(f, why);
                else m.RunOnServer(f, why);
            }
        }

        // ---- 复算战场 / 开战消息 / 服务端接管（clientCombat.js 66–80 / 117–217） -----------------------------------

        /// <summary>按 spec 在服务端造一场战斗（复算 / 接管 / 验证共用）；构造抛错时记错误并换 `DeadBattle`。</summary>
        public static IMatchSimBattle SpecBattle(IMatchClientCombatRunHost m, Dictionary<string, object> spec,
            object sharedBoss = null, Func<Dictionary<string, object>, IMatchSimBattle> createBattle = null)
        {
            try
            {
                if (createBattle != null) return createBattle(spec);
                var opts = MatchBattleOpts.SpecBattleOpts(m.BattleOptsOwner, sharedBoss);
                return Spec.CreateBattleFromSpec(spec, Get(m.BattleOptsOwner, "ds"), opts);
            }
            catch (Exception e)
            {
                string fid = spec == null ? "null"
                    : Get(spec, "fieldId") is object o ? o.ToString() : "undefined";
                m.ReportError("battle " + fid + " construct", e);
                return new MatchDeadBattle(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fieldId"] = Get(spec, "fieldId"),
                    ["kind"] = Get(spec, "kind"),
                    ["players"] = Get(spec, "players"),
                    ["rect"] = Get(spec, "rect"),
                    ["stageId"] = Get(spec, "stageId"),
                }, "forced");
            }
        }

        /// <summary>`b.start` 发给一位真人（机器人 / 已退 / 掉线不发给；观战座也算收件人）。</summary>
        public static bool SendStart(IMatchClientCombatRunHost m, string pid, Dictionary<string, object> f,
            bool watch = false)
        {
            MatchPlayerState ps = null;
            if (m.Players != null) m.Players.TryGetValue(pid ?? "", out ps);
            if (ps == null && m.Spectators != null) m.Spectators.TryGetValue(pid ?? "", out ps);
            if (ps == null || ps.isBot || ps.left || !ps.connected) return false;
            return m.SendMessage(pid, StartMsg(m, f, pid, watch));
        }

        /// <summary>
        /// 服务端跑一块场地：普通 / 联防场地用无头作业一口气（或有墙钟预算地分片）跑完，战果在战斗自然结束
        /// （场地时钟）时释放；Boss 场地走 `_bossServerRun`（共享血池实时推进）。
        /// </summary>
        public static void RunOnServer(IMatchClientCombatRunHost m, Dictionary<string, object> f, string reason,
            Func<Dictionary<string, object>, IMatchSimBattle> specBattle = null)
        {
            string prev = Equals(Get(f, "mode"), "client") ? Get(f, "authority") as string : null;
            if (prev != null)
            {
                m.CountTakeover();
                m.LogInfo("[match " + m.RoomCode + "] " + Get(f, "fieldId") + " R"
                    + m.Round.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + ": server takeover from " + prev + " (" + reason + ")");
            }
            f["mode"] = "server";
            f["authority"] = null;
            CancelKey(m, f, "deadlineTimer", true);
            // 原授权人（超时 / 战果不合规后仍在线）不再上报，但保留观战
            if (prev != null)
                m.SendMessage(prev, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["t"] = "b.end", ["battleId"] = Get(f, "battleId"), ["fieldId"] = Get(f, "fieldId"),
                    ["reason"] = "takeover",
                });
            string kind = Get(f, "kind") as string;
            if (kind == "boss" || kind == "hidden") { m.BossServerRun(f); return; }
            var players = (Get(f, "players") as List<object> ?? new List<object>()).OfType<string>().ToList();
            var job = new MatchHeadlessJob(
                SpecBattle(m, Get(f, "spec") as Dictionary<string, object>, null, specBattle),
                e => m.ReportError("field " + Get(f, "fieldId") + " step", e), players);
            f["job"] = job;
            f["battle"] = job.battle;
            f["timeline"] = job.timeline;   // 边跑边长（队友的进度界面按场地时钟读它）
            CancelKey(m, f, "sliceTimer", true);
            void Complete()
            {
                if (!ReferenceEquals(Get(f, "job"), job) || Json.Truthy(Get(f, "done"))) return;
                f["job"] = null;
                var run = job.Output();
                f["battle"] = run["battle"];
                f["result"] = run["result"];
                f["resultSource"] = "server";
                f["timeline"] = run["timeline"];
                var battle = run["battle"] as IMatchSimBattle;
                double t = battle != null ? MatchBoard.JsNumber(battle.Time) : 0;
                f["endGt"] = double.IsNaN(t) || double.IsInfinity(t) ? 0 : t;
                ArmRelease(m, f);
            }
            var control = m.TestSliceControl;
            if (double.IsNaN(m.HeadlessSliceMs) || double.IsInfinity(m.HeadlessSliceMs))
            {
                job.Run(double.PositiveInfinity, null, control);
                Complete();
            }
            else
            {
                // 真实宿主：把战斗切成墙钟预算内的小片，避免开战时卡住事件循环
                Action slice = null;
                slice = () =>
                {
                    f["sliceTimer"] = null;
                    if (!ReferenceEquals(Get(f, "job"), job) || Json.Truthy(Get(f, "done"))) return;
                    if (job.Run(m.HeadlessSliceMs, null, control)) Complete();
                    else f["sliceTimer"] = m.Later(0, slice);
                };
                f["sliceTimer"] = m.Later(0, slice);
            }
            ArmProgressTicker(m);
        }
    }
}


