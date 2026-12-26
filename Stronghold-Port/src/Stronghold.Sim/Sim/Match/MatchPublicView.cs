// Stronghold.Sim / Match/MatchPublicView.cs
//
// 逐行移植自原工程 server/match/match/views.js 的 `publicView()`（第 574 批）：m.public 整帧 —— 阶段 / 时限 /
// 房间设置 / 禁用的盟约与干员 / 首领与回合 / 每位棋手的行 / 每块场地的进度，外加可选的报价、队伍生命、超时时刻、
// 首领血池、策略起草、重构模拟、机变草稿、联防与测试房间的数据。
// 行与场地的单条视图此前已移植（MatchViews.PublicPlayerView / PublicFieldView，第 555 批前后）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>`publicView()` 要读的一局。</summary>
    public interface IMatchPublicViewHost
    {
        IMatchViewsHost Views { get; }
        IMatchPendingLpHost Lp { get; }
        IMatchGameData Gd { get; }
        string Phase { get; }
        int Round { get; }
        double Deadline { get; }
        double Now();
        string ModeId { get; }
        string Difficulty { get; }
        string StageId { get; }
        /// <summary>`this.version`（非默认官方版本的对局才有；默认对局的帧不多这个键）。</summary>
        string Version => null;
        double SetupRevision { get; }
        MatchSetupVoteView SetupVote { get; }
        List<string> Factions { get; }
        List<string> DisabledBonds { get; }
        List<string> StaticInactiveBonds { get; }
        List<string> BannedChess { get; }
        /// <summary>本局被整条禁用的联合盟约（没有时为空集）。</summary>
        HashSet<string> UnionBannedBonds() => new HashSet<string>(StringComparer.Ordinal);
        /// <summary>`this.bondChoice`（规程单人局的分组；没有时 null）。</summary>
        BondChoice BondChoice => null;
        string BossId { get; }
        string HiddenBossId { get; }
        /// <summary>`this.bossWaves`（`[{ players: [...] }]`；没有时 null）。</summary>
        List<List<string>> BossWaves { get; }
        /// <summary>`this.bossPairs`（`[[id, id]]`；没有时 null）。</summary>
        List<List<string>> BossPairs { get; }
        bool ClientCombat { get; }
        bool Paused { get; }
        List<MatchPlayerState> Order { get; }
        List<IMatchViewFieldProgress> PublicFields { get; }
        /// <summary>`this._fieldElapsed(f)`。</summary>
        double FieldElapsed(IMatchViewFieldProgress f);
        bool HasOffers { get; }
        List<object> OfferViews();
        double? TeamLp { get; }
        double? OvertimeAt { get; }
        /// <summary>`this.soloUntimed`（选择自编的 untimed 标记）。</summary>
        bool SoloUntimed { get; }
        /// <summary>`this.bossPool` → `{ hp, maxHp }`（没有时 null）。</summary>
        Dictionary<string, double> BossPool { get; }
        /// <summary>`this._leaderTopView()`：首领伤害前 3（没有首领血池 / ops 时 null）。</summary>
        List<Dictionary<string, object>> LeaderTop => null;
        /// <summary>`this.draft` → `{ order, picks, skipsLeft, turnDeadline, untimed }`（没有时 null）。</summary>
        Dictionary<string, object> Draft { get; }
        string DraftTurn();
        double BandTurnMs();
        /// <summary>`this.sp` → `{ family, name, desc, eventId, cards, order, picks, taken, untimed }`。</summary>
        Dictionary<string, object> Sp { get; }
        string SpTurn();
        bool ItemCanGain(string id);
        /// <summary>`this.unitePlan` → `{ helpers: [MatchPlayerState], leakers: [...] }`。</summary>
        Dictionary<string, object> UnitePlan { get; }
        /// <summary>`this.uniteResultView` → `{ through, helpers: [id], leakers: [id], losses: {} }`。</summary>
        Dictionary<string, object> UniteResultView { get; }
        bool Test { get; }
        /// <summary>「全量模拟」对局（公开视图带 `dev`，测试台据此显示开发者指令）。</summary>
        bool Dev { get; }
        int TestActions { get; }
        bool TestTimers { get; }
        List<Dictionary<string, object>> TestLog { get; }
        double StartedAt { get; }
    }

    public static class MatchPublicView
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static double NumOr0(object v)
        {
            double n = MatchBoard.JsNumber(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
        }
        static List<object> StrList(IEnumerable<string> xs)
            => (xs ?? Enumerable.Empty<string>()).Cast<object>().ToList();

        /// <summary>m.public 整帧（`publicView()`）。</summary>
        public static Dictionary<string, object> PublicView(IMatchPublicViewHost m)
        {
            var v = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["t"] = "m.public",
                ["phase"] = m.Phase,
                ["round"] = (double)m.Round,
                ["lastRound"] = (double)m.Gd.LastRound,
                ["deadline"] = m.Deadline,
                ["serverNow"] = m.Now(),
                ["modeId"] = m.ModeId,
                ["difficulty"] = m.Difficulty,
                ["stageId"] = m.StageId,
                ["setupRevision"] = m.SetupRevision,
                ["rerollVote"] = m.SetupVote == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = m.SetupVote.id,
                    ["proposerId"] = m.SetupVote.proposerId,
                    ["voters"] = StrList(m.SetupVote.voters),
                    ["agreed"] = StrList(m.SetupVote.agreed),
                },
                ["factions"] = StrList(m.Factions),
                // 本局禁用 = 抽出来的 ∪ 模式静态禁用（去重后按 id 排序）
                ["disabledBonds"] = StrList((m.DisabledBonds ?? new List<string>())
                    .Concat(m.StaticInactiveBonds ?? new List<string>())
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(x => x, StringComparer.Ordinal)),
                ["drawnDisabledBonds"] = StrList(m.DisabledBonds),
                ["bannedChess"] = StrList(m.BannedChess),
                ["bossId"] = m.BossId,
                ["hiddenBossId"] = m.HiddenBossId,
                ["bossRound"] = (double)m.Gd.BossRound,
                ["hiddenRound"] = m.Gd.HiddenRound is int hr ? (object)(double)hr : null,
                ["bossPairs"] = BossPairsOf(m),
                ["spRound"] = m.Gd.SpRounds().Contains((double)m.Round),
                // DESIGN §14：'client' = 战斗由浏览器模拟（b.start 规格），'server' = 旧的流式
                ["combatMode"] = m.ClientCombat ? "client" : "server",
                ["paused"] = m.Paused,
                ["players"] = m.Order.Select(ps => (object)PlayerRow(m, ps)).ToList(),
                ["fields"] = m.PublicFields.Select(f => (object)MatchViews.PublicFieldView(f, m.FieldElapsed(f))).ToList(),
            };
            // 非默认官方版本 / 规程抽签规则：默认对局的帧不多这两个键（`views.js publicView`）。
            if (m.Version != null) v["version"] = m.Version;
            if (m.Gd.RegulationBondDraw) v["bondDraw"] = "regulation";
            // 本局被整条禁用的联合盟约：仅在有联合盟约被禁的对局出现，客户端据此把词条从干员卡 / 商店卡上隐藏。
            var unionOff = m.UnionBannedBonds();
            if (unionOff != null && unionOff.Count > 0)
                v["unionDisabledBonds"] = StrList(unionOff.OrderBy(x => x, StringComparer.Ordinal));
            if (m.BondChoice != null)
                v["bondChoice"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["groups"] = m.BondChoice.groups
                        .Select(g => (object)(g ?? new List<string>()).Cast<object>().ToList()).ToList(),
                    ["picked"] = m.BondChoice.picked is int pk ? (object)(double)pk : null,
                };
            // 0.4：摘除盟约 / 开发者面板 / 重构块都不再进 m.public
            if (m.HasOffers) v["offers"] = m.OfferViews();
            if (m.TeamLp != null) v["teamLp"] = Math.Max(0, Math.Floor(m.TeamLp.Value + 0.5));
            // 最终攻势 / 隐秘核心：超时抽血开始的时刻
            if ((m.Phase == Phase.FINAL_ASSAULT || m.Phase == Phase.HIDDEN_CORE) && m.OvertimeAt is double oa && oa != 0)
                v["overtimeAt"] = oa;
            if (m.BossPool != null)
            {
                v["bossHp"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hp"] = Math.Max(0, Math.Floor(m.BossPool["hp"] + 0.5)),
                    ["max"] = Math.Floor(m.BossPool["maxHp"] + 0.5),
                };
                // 首领排行前 3（`bossPool.ops` 存在时；所有版本，规程从 §37.124 起）
                var leaderTop = m.LeaderTop;
                if (leaderTop != null) v["leaderTop"] = leaderTop;
            }
            if (m.Phase == Phase.CUSTOM_CHECK && m.Gd.DiyBringLimits != null)
            {
                var picks = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var ps in m.Order)
                    picks[ps.playerId] = ps.diyBring != null ? ps.diyBring.Cast<object>().ToList() : null;
                var limits = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in m.Gd.DiyBringLimits.OrderBy(kv2 => kv2.Key))
                    limits[kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture)] = kv.Value;
                v["diyCheck"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["limits"] = limits,
                    ["picks"] = picks,
                    ["untimed"] = m.SoloUntimed,
                };
            }
            if (m.Phase == Phase.BAND_DRAFT && m.Draft != null)
            {
                var d = m.Draft;
                v["draft"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["order"] = StrList((Get(d, "order") as List<object>)?.OfType<string>()),
                    ["turn"] = m.DraftTurn(),
                    ["picks"] = CopyDict(Get(d, "picks")),
                    ["skipsLeft"] = CopyDict(Get(d, "skipsLeft")),
                    ["turnDeadline"] = NumOr0(Get(d, "turnDeadline")),
                    ["turnSeconds"] = Json.Truthy(Get(d, "untimed")) ? 0.0 : m.BandTurnMs() / 1000,
                    ["untimed"] = Json.Truthy(Get(d, "untimed")),
                };
            }
            if (m.Phase == Phase.SP_DRAFT && m.Sp != null)
            {
                var s = m.Sp;
                var cards = new List<object>();
                foreach (var raw in Get(s, "cards") as List<object> ?? new List<object>())
                {
                    var c = raw as Dictionary<string, object>;
                    if (c == null) continue;
                    var cv = MatchChoices.CardView(c);
                    cv["soldOut"] = Equals(Get(c, "kind"), "item") && !m.ItemCanGain(Get(c, "id") as string);
                    cards.Add(cv);
                }
                v["sp"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["family"] = Get(s, "family"),
                    ["name"] = Get(s, "name"),
                    ["desc"] = Get(s, "desc"),
                    ["eventId"] = Get(s, "eventId"),
                    ["cards"] = cards,
                    ["order"] = StrList((Get(s, "order") as List<object>)?.OfType<string>()),
                    ["turn"] = m.SpTurn(),
                    ["picks"] = CopyDict(Get(s, "picks")),
                    ["taken"] = CopyDict(Get(s, "taken")),
                    ["untimed"] = Json.Truthy(Get(s, "untimed")),
                };
            }
            if (m.Phase == Phase.UNITE && m.UnitePlan != null)
                v["unite"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["helpers"] = PlayerIds(Get(m.UnitePlan, "helpers")),
                    ["leakers"] = PlayerIds(Get(m.UnitePlan, "leakers")),
                };
            // 联防结算的结果数据（SETTLE）：客户端的结果框读它
            if (m.Phase == Phase.SETTLE && m.UniteResultView != null)
            {
                var ur = m.UniteResultView;
                v["uniteResult"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["through"] = Get(ur, "through"),
                    ["helpers"] = StrList((Get(ur, "helpers") as List<object>)?.OfType<string>()),
                    ["leakers"] = StrList((Get(ur, "leakers") as List<object>)?.OfType<string>()),
                    ["losses"] = CopyDict(Get(ur, "losses")),
                };
            }
            // 测试房间（DESIGN §36.8）：关掉时整块不出现
            if (m.Test)
            {
                v["test"] = true;
                // 全量模拟：测试台据此显示「刷怪」这类开发者专用指令。
                if (m.Dev) v["dev"] = true;
                v["testActions"] = (double)m.TestActions;
                v["testTimers"] = m.TestTimers;
                var log = m.TestLog ?? new List<Dictionary<string, object>>();
                int keep = (int)TestMode.TEST_PUBLIC_LOG;
                var rows = new List<object>();
                foreach (var e in log.Skip(Math.Max(0, log.Count - keep)))
                {
                    var row = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["seq"] = Get(e, "seq"),
                        ["playerId"] = Get(e, "playerId"),
                        ["cmd"] = Get(e, "cmd"),
                        ["args"] = Get(e, "args"),
                        // 存下来的行是调度器的绝对时间；dock 的时钟是开局以来的毫秒
                        ["at"] = MatchViews.AuditClock(Get(e, "at"), m.StartedAt),
                        ["ok"] = Equals(Get(e, "ok"), true),
                    };
                    if (Json.Truthy(Get(e, "code"))) row["code"] = Get(e, "code");
                    if (Json.Truthy(Get(e, "detail"))) row["detail"] = Get(e, "detail");
                    rows.Add(row);
                }
                v["testLog"] = rows;
            }
            return v;
        }

        /// <summary>m.public.players[] 的一行：单条视图 + 重构队伍 / 皮肤（两者都只在有值时出现）。</summary>
        public static Dictionary<string, object> PlayerRow(IMatchPublicViewHost m, MatchPlayerState ps)
        {
            var row = MatchViews.PublicPlayerView(m.Views, m.Lp, m.Gd, ps);
            if (ps.skins != null && ps.skins.Count > 0) row["skins"] = ps.skins;
            return row;
        }

        static List<object> BossPairsOf(IMatchPublicViewHost m)
        {
            if (m.BossWaves != null)
                return m.BossWaves.Select(w => (object)StrList(w)).ToList();
            if (m.BossPairs != null)
                return m.BossPairs.Select(w => (object)StrList(w)).ToList();
            return null;
        }

        /// <summary>`{ ...obj }`（键值原样拷贝）。</summary>
        static Dictionary<string, object> CopyDict(object o)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (o is Dictionary<string, object> d) foreach (var kv in d) outp[kv.Key] = kv.Value;
            return outp;
        }

        /// <summary>`arr.map(p => p.playerId)`。</summary>
        static List<object> PlayerIds(object arr)
        {
            var outp = new List<object>();
            foreach (var raw in arr as List<object> ?? new List<object>())
                if (raw is MatchPlayerState ps) outp.Add(ps.playerId);
            return outp;
        }
    }
}
