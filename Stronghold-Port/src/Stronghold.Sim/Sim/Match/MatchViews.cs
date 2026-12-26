// Stronghold.Sim / Match/MatchViews.cs
//
// 逐行移植自原工程 server/match/match/views.js 的**纯前置**（模块私有助手 + 两个状态读者）：
//   * `auditClock(at, startedAt)` —— 对局开始后的毫秒数（坏时间戳 ⇒ 0）；
//   * `finiteOrNull(v, cap)` —— 报上来的胶囊分子：缺失 ⇒ null（绝不伪装成 0），非有限 ⇒ null，其余截断到 [0, cap]；
//   * `cultivationInfo(lo)` —— 侦察干员的潜能（<6 才给）与练度；
//   * `statusOf(ps)` / `fieldOf(ps)` —— m.public 里每位棋手的状态与所在场地；
//   * `_fieldProgress(f)` / `publicFieldView(f)` —— m.public.fields[] 那一行（胶囊的 killed / resolved / total）。
// 以及 server/match/fields.js 的 `timelineAt(timeline, gt)`（时间线的二分查找）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>状态读者要读的一名棋手。</summary>
    public interface IMatchViewPlayer
    {
        string PlayerId { get; }
        int Seat { get; }
        bool Left { get; }
        bool Alive { get; }
        bool InfoReady { get; }
        bool Ready { get; }
        /// <summary>`ps.diyBring != null`（选择自编已确认）。</summary>
        bool DiyBringSet => false;
        /// <summary>`ps.commandMarks`（“模拟宝藏”的只读备战单位读它）。</summary>
        IEnumerable<Dictionary<string, object>> CommandMarks => null;
    }

    /// <summary>状态读者要读的一块场地。</summary>
    public interface IMatchViewField
    {
        string FieldId { get; }
        string Kind { get; }
        List<string> Players { get; }
        bool Live { get; }
    }

    /// <summary>`_fieldProgress` / `publicFieldView` 要读的场地（JS 的 `f`）：战斗计数、结果与进度。</summary>
    public interface IMatchViewFieldProgress : IMatchViewField
    {
        /// <summary>客户端跑的战斗（`f.cc`）：结果由 `f.result` 给出，而不是服务端战斗的计数器。</summary>
        bool Cc { get; }
        /// <summary>`f.battle`（服务端 / 机器人场地）：`{ total, killed, resolved }`。</summary>
        object Battle { get; }
        bool Done { get; }
        /// <summary>`f.result`：`{ perPlayer, resolved, synthetic, time }`。</summary>
        object Result { get; }
        /// <summary>`f.progress`：`{ killed, total, resolved }`。</summary>
        object Progress { get; }
        /// <summary>`f.mode`（`'server'` 才读时间线）。</summary>
        string Mode { get; }
        /// <summary>`f.timeline`：`[[gt, killed, total, resolved], …]`。</summary>
        List<object> Timeline { get; }
    }

    /// <summary>`_pendingLpView` 要读的一块场地（本回合普通战斗的进度 / 结果）。</summary>
    public interface IMatchPendingLpField
    {
        string Kind { get; }
        List<string> Players { get; }
        bool Cc { get; }
        bool Done { get; }
        /// <summary>`f.result`：`{ leaked, perPlayer }`。</summary>
        object Result { get; }
        /// <summary>`f.progress`：`{ leaks }`。</summary>
        object Progress { get; }
        /// <summary>有服务端战斗时 `battleProgress(f.battle).leaks`；没有战斗 ⇒ null。</summary>
        double? BattleLeaks { get; }
    }

    /// <summary>`_pendingLpView` 要读的一局。</summary>
    public interface IMatchPendingLpHost
    {
        string Phase { get; }
        /// <summary>`this.gd.lpCapPerRound`。</summary>
        double LpCapPerRound { get; }
        /// <summary>`this.lastResults.has(playerId)`。</summary>
        bool HasLastResult(string playerId);
        /// <summary>`this.lastResults.get(playerId)`。</summary>
        object LastResult(string playerId);
        /// <summary>`this._uniteLeft(ps)`：不是联防的漏怪者 ⇒ null。</summary>
        double? UniteLeft(IMatchViewPlayer ps);
        List<IMatchPendingLpField> Fields { get; }
    }

    /// <summary>状态读者需要的一局（JS 的 `m`）。</summary>
    public interface IMatchViewsHost
    {
        string Phase { get; }
        /// <summary>`this.draft && this.draft.picks[playerId]`（有草稿且已选）。</summary>
        bool DraftHasPick(string playerId);
        bool HasDraft { get; }
        /// <summary>`this.draftTurn()`。</summary>
        string DraftTurn();
        /// <summary>`this.sp && this.sp.picks[playerId] != null`。</summary>
        bool SpHasPick(string playerId);
        bool HasSp { get; }
        /// <summary>`this.spTurn()`。</summary>
        string SpTurn();
        List<IMatchViewField> Fields { get; }
        /// <summary>`!!(this.unitePlan && this.unitePlan.helpers.includes(ps))`。</summary>
        bool IsUniteHelper(IMatchViewPlayer ps);
    }

    public static class MatchViews
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static double NumOrNaN(object v)
            => v == null ? double.NaN : (v is double d ? d : Json.Num(v, double.NaN));

        /// <summary>对局开始后的毫秒数：早于开始 / 坏时间戳 ⇒ 0（存下来的日志仍保留绝对时间）。</summary>
        public static double AuditClock(object at, object startedAt)
        {
            double stamp = JsNumber(at);
            double start = JsNumber(startedAt);
            if (double.IsNaN(stamp) || double.IsInfinity(stamp) || double.IsNaN(start) || double.IsInfinity(start)) return 0;
            return Math.Max(0, stamp - start);
        }

        /// <summary>JS `Number(v)`（null ⇒ 0，bool ⇒ 0/1，非数字文本 ⇒ NaN）。</summary>
        static double JsNumber(object v)
        {
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s) return Json.Num(s, double.NaN);
            return double.NaN;
        }

        /// <summary>报上来的胶囊分子：缺失 ⇒ null；非有限 ⇒ null；其余截断到 [0, cap]。</summary>
        public static double? FiniteOrNull(object v, double cap = double.PositiveInfinity)
        {
            if (v == null) return null;
            double n = NumOrNaN(v);
            if (double.IsNaN(n) || double.IsInfinity(n)) return null;
            double hi = double.IsNaN(cap) || double.IsInfinity(cap) ? double.PositiveInfinity : cap;
            return Math.Max(0, Math.Min(hi, Math.Truncate(n)));
        }

        /// <summary>侦察干员的潜能（&lt;6 才给）与练度，形状与 sim 的 UnitInfo 一致。</summary>
        public static Dictionary<string, object> CultivationInfo(object lo)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            object potential = Get(lo, "potential");
            if (potential is double p && !double.IsNaN(p) && !double.IsInfinity(p) && Math.Floor(p) == p && p < 6)
                outp["potential"] = p;
            object cultivate = Get(lo, "cultivate");
            if (cultivate is double c && !double.IsNaN(c) && !double.IsInfinity(c) && Math.Floor(c) == c)
                outp["cultivate"] = c;
            return outp;
        }

        /// <summary>一位棋手在 m.public 里的状态。</summary>
        public static string StatusOf(IMatchViewsHost m, IMatchViewPlayer ps)
        {
            if (ps.Left) return "left";
            if (!ps.Alive) return "dead";
            switch (m.Phase)
            {
                case "INFO_CHECK":
                    return ps.InfoReady ? "ready" : "deciding";
                case "CUSTOM_CHECK":
                    return ps.DiyBringSet ? "ready" : "deciding";
                case "BAND_DRAFT":
                    if (m.HasDraft && m.DraftHasPick(ps.PlayerId)) return "ready";
                    return m.HasDraft && m.DraftTurn() == ps.PlayerId ? "deciding" : "acting";
                case "SP_DRAFT":
                    if (m.HasSp && m.SpHasPick(ps.PlayerId)) return "ready";
                    return m.HasSp && m.SpTurn() == ps.PlayerId ? "deciding" : "acting";
                case "PREP":
                    return ps.Ready ? "ready" : "acting";
                case "COMBAT":
                case "FINAL_ASSAULT":
                case "HIDDEN_CORE":
                {
                    var f = m.Fields.FirstOrDefault(x => x.Players != null && x.Players.Contains(ps.PlayerId));
                    return f != null && f.Live ? "combat" : "done";
                }
                case "UNITE":
                    return m.IsUniteHelper(ps) ? "helping" : "done";
                case "ROUND_START":
                    return "acting";
                default:
                    return "done";
            }
        }

        /// <summary>这位棋手所在的场地 id（没有则 null）。</summary>
        public static string FieldOf(IMatchViewsHost m, IMatchViewPlayer ps)
        {
            var f = m.Fields.FirstOrDefault(x => x.Players != null && x.Players.Contains(ps.PlayerId));
            return f?.FieldId;
        }

        /// <summary>JS 的 `Number(v) || 0`：NaN / ±0 ⇒ 0，其余（含 ±Infinity）保持。</summary>
        static double NumOrZero(object v)
        {
            double n = JsNumber(v);
            if (double.IsNaN(n) || n == 0) return 0;
            return n;
        }

        /// <summary>`finiteOrNull(v, cap)` 的原始值版本：cap 不是有限数（缺失 / 非数）⇒ 不设上限。</summary>
        static double? FiniteOrNullOf(object v, object cap)
        {
            if (v == null) return null;
            double n = JsNumber(v);
            if (double.IsNaN(n) || double.IsInfinity(n)) return null;
            double hi = double.PositiveInfinity;
            if (cap is double cd && !double.IsNaN(cd) && !double.IsInfinity(cd)) hi = cd;
            return Math.Max(0, Math.Min(hi, Math.Truncate(n)));
        }

        static Dictionary<string, object> ProgressRow(object killed, double? resolved, object total, bool done)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["killed"] = killed,
                ["resolved"] = resolved.HasValue ? (object)resolved.Value : null,
                ["total"] = total,
                ["done"] = done,
            };

        /// <summary>
        /// m.public.fields[].progress：`{ killed, resolved, total, done }`。
        /// `resolved` 是 HUD 胶囊的分子（本场排定的敌人被击杀或漏掉的数量），未知时是 null（绝不是 0）；
        /// `total` 是分母：只算这一回合排定的敌人（运行时分身 / 召唤不计）。
        /// `elapsed` 是 `_fieldElapsed(f)`，只有服务端场地的时间线分支会用到。
        /// </summary>
        public static Dictionary<string, object> FieldProgress(IMatchViewFieldProgress f, double elapsed)
        {
            if (f == null) return null;
            if (!f.Cc)
            {
                var b = f.Battle as Dictionary<string, object>;
                if (b == null) return null;
                double total = NumOrZero(Get(b, "total"));
                return ProgressRow(NumOrZero(Get(b, "killed")), FiniteOrNull(Get(b, "resolved"), total), total, !f.Live);
            }
            var result = f.Result as Dictionary<string, object>;
            if (f.Done && result != null)
            {
                double killed = 0, total = 0, own = 0;
                bool ownKnown = true;
                var perPlayer = Get(result, "perPlayer") as Dictionary<string, object>;
                if (perPlayer != null)
                {
                    foreach (var pp in perPlayer.Values)
                    {
                        killed += NumOrZero(Get(pp, "killed"));
                        total += NumOrZero(Get(pp, "total"));
                        object ownV = Get(pp, "resolved");
                        if (ownV is double od && !double.IsNaN(od) && !double.IsInfinity(od)) own += od;
                        else ownKnown = false;
                    }
                }
                // 场地的分子（校验过的客户端结果 / Battle.result()）——不是各玩家自己的和：一方的漏怪在另一方那里会被
                // 各自的 min(total, …) 夹成 0
                double? resolved = FiniteOrNull(Get(result, "resolved"), total);
                if (resolved == null && ownKnown) resolved = Math.Min(total, own);
                object killedOut = killed, totalOut = (object)total;
                if (JsTruthy(Get(result, "synthetic")))
                {
                    var pr = f.Progress as Dictionary<string, object>;
                    killedOut = Get(pr, "killed");
                    totalOut = Get(pr, "total");
                    resolved = FiniteOrNullOf(Get(pr, "resolved"), totalOut);
                }
                return ProgressRow(killedOut, resolved, totalOut, true);
            }
            if (f.Mode == "server" && f.Timeline != null)
            {
                // 服务端跑 / 机器人场地：胶囊读战斗自己的计数器（时间线样本里的 `resolved`）
                var row = MatchFieldsTimeline.TimelineAt(f.Timeline, elapsed);
                object total = row[2];
                return ProgressRow(row[1], FiniteOrNullOf(row[3], total), total, false);
            }
            var prog = f.Progress as Dictionary<string, object>;
            object pTotal = Get(prog, "total");
            return ProgressRow(Get(prog, "killed"), FiniteOrNullOf(Get(prog, "resolved"), pTotal), pTotal, false);
        }

        /// <summary>m.public.fields[] 的一行：`{ fieldId, kind, players, live }`，有进度时带 `progress`。</summary>
        public static Dictionary<string, object> PublicFieldView(IMatchViewFieldProgress f, double elapsed)
        {
            var v = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fieldId"] = f.FieldId,
                ["kind"] = f.Kind,
                ["players"] = f.Players != null ? f.Players.Cast<object>().ToList() : new List<object>(),
                ["live"] = f.Live,
            };
            var pr = FieldProgress(f, elapsed);
            if (pr != null) v["progress"] = pr;
            return v;
        }

        /// <summary>`r.leaked` 里 `counted !== false` 的条数（结算会记到这一位的漏怪）。</summary>
        static double CountedLeaks(object r)
        {
            var leaked = Get(r, "leaked") as List<object>;
            if (leaked == null) return 0;
            int c = 0;
            foreach (var l in leaked)
            {
                if (l == null) continue;
                object cv = l is Dictionary<string, object> ld ? Get(ld, "counted") : null;
                if (!(cv is bool b && !b)) c++;
            }
            return c;
        }

        /// <summary>
        /// 这位棋手本回合自己的战斗在结算时要扣的 LP（队友的实时 LP：`m.public.players[].pendingLp`）；
        /// 只在 COMBAT / UNITE 且大于 0 时带键（联防另有未设上限的 `uniteLeft`）。
        /// </summary>
        public static Dictionary<string, object> PendingLpView(IMatchPendingLpHost m, IMatchViewPlayer ps)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (ps == null || !ps.Alive || (m.Phase != "COMBAT" && m.Phase != "UNITE")) return outp;
            // 联防：漏怪者还站在联防场地上的敌人（未设上限），损失像 settle() 一样封顶
            double? left = m.UniteLeft(ps);
            if (left != null)
            {
                double loss0 = Math.Min(m.LpCapPerRound, left.Value);
                outp["uniteLeft"] = left.Value;
                if (loss0 > 0) outp["pendingLp"] = loss0;
                return outp;
            }
            double n = 0;
            if (m.HasLastResult(ps.PlayerId)) n = CountedLeaks(m.LastResult(ps.PlayerId));
            else if (m.Phase == "COMBAT")
            {
                var f = m.Fields?.FirstOrDefault(x => x != null && x.Kind == "normal"
                    && x.Players != null && x.Players.Contains(ps.PlayerId));
                if (f != null && f.Cc)
                    n = f.Done && f.Result != null
                        ? CountedLeaks(Get(Get(f.Result, "perPlayer"), ps.PlayerId))
                        : NumOrZero(Get(f.Progress, "leaks"));
                else if (f != null && f.BattleLeaks != null) n = f.BattleLeaks.Value;
            }
            double loss = Math.Min(m.LpCapPerRound, Math.Max(0, Math.Truncate(NumOrZero(n))));
            if (loss > 0) outp["pendingLp"] = loss;
            return outp;
        }

        /// <summary>
        /// m.public.players[] 的一整行（`publicPlayerView`）：身份 / 生命 / 盟约条 / 所在场地与状态 / 实时扣分。
        /// `gd` 是 `this.gd`，`lp` 是同一局（`_pendingLpView` 的宿主）；实际读盟约时用这位棋手自己的 `ps.gd`（若有）。
        /// </summary>
        public static Dictionary<string, object> PublicPlayerView(IMatchViewsHost m, IMatchPendingLpHost lp,
            IMatchGameData gd, MatchPlayerState ps)
        {
            var v = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = ps.playerId,
                ["seat"] = (double)ps.seat,
                ["name"] = ps.name,
                ["isBot"] = ps.isBot,
                ["connected"] = ps.isBot || (ps.connected && !ps.left),
                ["alive"] = ps.alive,
                ["lp"] = Math.Max(0, ps.lp),
                ["bandId"] = ps.bandId,
                ["shopLevel"] = Get(ps.shop, "level"),
                ["boardCount"] = (double)ps.DeployCount,
                ["ready"] = m.Phase == "INFO_CHECK" ? ps.infoReady
                    : m.Phase == "CUSTOM_CHECK" ? ps.diyBring != null : ps.ready,
                // 观战队友看到的盟约条：有成员 / 层数 / 激活的（= 自己 m.private 的列表去掉阈值与 countsHand）；
                // 已淘汰的给空（没人能观战已淘汰的棋手）
                ["bonds"] = ps.alive
                    ? MatchBondsMeta.BondList(gd, ps.BondsView(), false, MatchBondsMeta.OffBondCounts(ps.gd ?? gd, ps),
                        ps.tempLayers)
                    : new List<object>(),
                ["fieldId"] = FieldOf(m, ps),
                ["status"] = StatusOf(m, ps),
                ["autoplay"] = ps.autoplay,
            };
            foreach (var kv in PendingLpView(lp, ps)) v[kv.Key] = kv.Value;
            // 0.4：观战者接管的座位 —— 这一回合起算作这名玩家的（结算不计个人称号 / 奖杯 / 奖励）。
            if (ps.AiTakeoverRound is int takeoverRound) v["aiTakeoverRound"] = (double)takeoverRound;
            return v;
        }

        /// <summary>JS 的真值判断（只用到结果里的 `synthetic`）。</summary>
        static bool JsTruthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return !(d == 0 || double.IsNaN(d));
            if (v is string s) return s.Length > 0;
            return true;
        }
    }

    public static class MatchFieldsTimeline
    {
        /// <summary>`timelineAt(timeline, gt)`：空时间线 ⇒ `[0, 0, 0, null]`；否则二分找最后一个 `t ≤ gt` 的条目。</summary>
        public static List<object> TimelineAt(List<object> timeline, double gt)
        {
            if (timeline == null || timeline.Count == 0)
                return new List<object> { 0.0, 0.0, 0.0, null };
            int lo = 0, hi = timeline.Count - 1;
            if (gt >= Json.Num(((List<object>)timeline[hi])[0])) return (List<object>)timeline[hi];
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (Json.Num(((List<object>)timeline[mid])[0]) <= gt) lo = mid;
                else hi = mid - 1;
            }
            return (List<object>)timeline[lo];
        }
    }
}
