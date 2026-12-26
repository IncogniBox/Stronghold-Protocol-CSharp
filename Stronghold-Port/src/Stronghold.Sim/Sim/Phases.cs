// Stronghold.Sim / Phases.cs
//
// 逐行移植自 public/js/ui/gameLogic/phases.js 的纯逻辑：阶段家族、横幅、回合结算框与战斗结束音、
// 回合开始的部署回放顺序、倒计时状态、阶段标称时长；外加 ui/matchStatus.js 的 bossLevelSeconds。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class Phase
    {
        public const string LOBBY = "LOBBY";
        public const string INFO_CHECK = "INFO_CHECK";
        public const string BAND_DRAFT = "BAND_DRAFT";
        public const string CUSTOM_CHECK = "CUSTOM_CHECK";
        public const string BATTLE_CHECK = "BATTLE_CHECK";
        public const string ROUND_START = "ROUND_START";
        public const string SP_DRAFT = "SP_DRAFT";
        public const string PREP = "PREP";
        public const string COMBAT = "COMBAT";
        public const string UNITE = "UNITE";
        public const string SETTLE = "SETTLE";
        public const string FINAL_ASSAULT = "FINAL_ASSAULT";
        public const string HIDDEN_CORE = "HIDDEN_CORE";
        public const string RESULT = "RESULT";
    }

    public static class Phases
    {
        public static readonly HashSet<string> COMBAT_PHASES = new HashSet<string>(StringComparer.Ordinal)
        {
            Phase.COMBAT, Phase.UNITE, Phase.FINAL_ASSAULT, Phase.HIDDEN_CORE,
        };
        public static readonly HashSet<string> PREP_PHASES = new HashSet<string>(StringComparer.Ordinal)
        {
            Phase.PREP, Phase.SP_DRAFT, Phase.ROUND_START,
        };
        public static readonly HashSet<string> BOSS_PHASES = new HashSet<string>(StringComparer.Ordinal)
        {
            Phase.FINAL_ASSAULT, Phase.HIDDEN_CORE,
        };
        /// <summary>config 没说时的 boss 关卡时长（研究 01 §3：120 s）。</summary>
        public const double BOSS_LEVEL_SECONDS = 120;
        /// <summary>回合结算框停留时长（ms）。</summary>
        public const double RESULT_BOX_MS = 2800;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static bool IsFinite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>玩家 id 的键（JS Map 的键：字符串原样，数字按 JS 数字串）。</summary>
        static string PidKey(object v)
            => v is string s ? s : v is double d ? GameLogicShared.JsNum(d) : null;

        static double Num(object v, double def = 0)
            => v is double d && IsFinite(d) ? d : def;

        static Dictionary<string, object> D(params (string k, object v)[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (k, v) in kv) d[k] = v;
            return d;
        }

        /// <summary>阶段属于哪一屏。</summary>
        public static string PhaseMode(string phase)
        {
            if (string.IsNullOrEmpty(phase)) return "loading";
            if (phase == Phase.INFO_CHECK) return "briefing";
            if (phase == Phase.BAND_DRAFT) return "draft";
            if (phase == Phase.CUSTOM_CHECK) return "diy";
            if (phase == Phase.BATTLE_CHECK) return "boot";
            if (phase == Phase.RESULT) return "result";
            if (phase == Phase.SETTLE) return "settle";
            if (COMBAT_PHASES.Contains(phase)) return "combat";
            if (PREP_PHASES.Contains(phase)) return "prep";
            return "prep";
        }

        public static bool IsCombatPhase(string phase) => phase != null && COMBAT_PHASES.Contains(phase);

        /// <summary>被淘汰玩家的 HUD 提示（战斗与结算里不显示）。</summary>
        public static bool ShowDeadPill(bool alive, string phase)
            => !alive && !(phase != null && COMBAT_PHASES.Contains(phase)) && phase != Phase.SETTLE;

        public static bool IsBossPhase(string phase) => phase == Phase.FINAL_ASSAULT || phase == Phase.HIDDEN_CORE;

        /// <summary>阶段开始的横幅；没有横幅返回 null。</summary>
        public static Dictionary<string, object> PhaseBanner(string phase, Dictionary<string, object> pub,
            bool alive = true, bool spectator = false)
        {
            double r = Num(Get(pub, "round"), 0);
            switch (phase)
            {
                case Phase.BATTLE_CHECK:
                    return D(("title", "协议启动"), ("micro", "PROTOCOL START"), ("tone", "mint"),
                        ("sub", "模拟即将开始"), ("duration", 2600.0));
                case Phase.ROUND_START:
                    return D(("title", "第 " + GameLogicShared.JsNum(r) + " 回合"),
                        ("micro", "ROUND " + ((int)r).ToString("D2")), ("tone", "mint"),
                        ("sub", spectator || !alive ? "观战中" : "资金已到账"));
                case Phase.SP_DRAFT:
                case Phase.PREP:
                case Phase.COMBAT: return null;
                case Phase.UNITE:
                {
                    var names = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var p in GameLogicShared.SortedPlayers(pub))
                    {
                        var pid = Get(p, "playerId");
                        var key = PidKey(pid);
                        if (key == null) continue;
                        names[key] = Truthy(Get(p, "name")) ? Get(p, "name") : "博士";
                    }
                    var helpers = new List<string>();
                    foreach (var h in Get(Get(pub, "unite") as Dictionary<string, object>, "helpers") as List<object> ?? new List<object>())
                    {
                        var key = PidKey(h);
                        if (key == null) continue;
                        if (names.TryGetValue(key, out var nm) && Truthy(nm)) helpers.Add((string)nm);
                    }
                    return D(("title", "联防阶段"), ("micro", "JOINT DEFENSE"), ("tone", "orange"),
                        ("sub", helpers.Count > 0 ? "联防：" + string.Join("、", helpers) : "完美作战的博士迎战突破防线的敌人"));
                }
                case Phase.FINAL_ASSAULT:
                    return D(("title", "最终攻势"), ("micro", "FINAL ASSAULT"), ("tone", "red"), ("sub", "击败敌方领袖"));
                case Phase.HIDDEN_CORE:
                    return D(("title", "隐秘核心"), ("micro", "HIDDEN CORE"), ("tone", "red"), ("sub", "被源石侵蚀的假想敌"));
                case Phase.SETTLE: return null;
                default: return null;
            }
        }

        /// <summary>本回合自己这一战造成的 LP 损失（min(cap, leaks)），没看过战斗返回 null。</summary>
        public static double? OwnRoundLoss(Dictionary<string, object> cost)
        {
            if (cost == null) return null;
            var leaksV = Get(cost, "leaks");
            if (!(leaksV is double leaksD) || !IsFinite(leaksD)) return null;
            double leaks = Math.Max(0, Math.Truncate(leaksD));
            var capV = Get(cost, "cap");
            double cap = capV is double capD && IsFinite(capD) && capD > 0 ? Math.Truncate(capD) : 10;
            return Math.Min(cap, leaks);
        }

        /// <summary>战斗结束音：扣血 / 联防无伤 / 普通；没看过战斗返回 null。</summary>
        public static string BattleOverSfx(Dictionary<string, object> cost, double? uniteLoss = null)
        {
            if (cost == null) return null;
            double authority = uniteLoss.HasValue ? uniteLoss.Value : double.NaN;
            double? loss = IsFinite(authority) ? Math.Max(0, Math.Truncate(authority)) : OwnRoundLoss(cost);
            if (!loss.HasValue) return null;
            if (loss.Value > 0) return "battleOverReduce";
            return Truthy(Get(cost, "unite")) ? "battleOverNoReduce" : "battleOverNormal";
        }

        /// <summary>官方回合结算框（完美作战 / 生命值减少）。</summary>
        public static Dictionary<string, object> RoundResultBox(double loss)
        {
            double n = Math.Max(0, Math.Truncate(loss));
            if (n == 0)
                return D(("title", "作战结束"), ("micro", "BATTLE OVER"), ("tone", "mint"), ("sub", "完美作战！"),
                    ("duration", RESULT_BOX_MS));
            return D(("title", "作战结束"), ("micro", "BATTLE OVER"), ("tone", "red"),
                ("sub", "生命值减少 −" + GameLogicShared.JsNum(n)), ("duration", RESULT_BOX_MS));
        }

        /// <summary>联防结算框；没有联防 / 不在本回合返回 null。</summary>
        public static Dictionary<string, object> UniteResultBox(Dictionary<string, object> res, string selfId)
        {
            if (res == null) return null;
            double through = JsNumber(Get(res, "through"));
            if (!IsFinite(through) || through < 0) return null;
            var losses = Get(res, "losses") as Dictionary<string, object>;
            if (losses != null && (selfId == null || !losses.ContainsKey(selfId))) return null;
            double raw = losses != null && selfId != null && losses.TryGetValue(selfId, out var lv) ? JsNumber(lv) : double.NaN;
            double? loss = IsFinite(raw) ? Math.Max(0, Math.Truncate(raw)) : (double?)null;
            if (loss.HasValue && loss.Value > 0) return RoundResultBox(loss.Value);
            if (loss.HasValue && through == 0) return RoundResultBox(0);
            return D(("title", "作战结束"), ("micro", "BATTLE OVER"), ("tone", "orange"), ("sub", ""),
                ("duration", RESULT_BOX_MS));
        }

        /// <summary>JS 的 Number(v)（null → 0、布尔 1/0、数字原样、数字串解析、其余 NaN）。</summary>
        static double JsNumber(object v)
        {
            switch (v)
            {
                case null: return 0;
                case bool b: return b ? 1 : 0;
                case double d: return d;
                case string s:
                    return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var p) ? p
                        : (s.Trim().Length == 0 ? 0 : double.NaN);
                default: return double.NaN;
            }
        }

        /// <summary>没有联防时的结算框。</summary>
        public static Dictionary<string, object> BattleResultBox(Dictionary<string, object> cost)
        {
            var loss = OwnRoundLoss(cost);
            return loss.HasValue ? RoundResultBox(loss.Value) : null;
        }

        /// <summary>准备阶段胶囊标签。</summary>
        public static string PrepCapsuleLabel(string phase)
        {
            if (phase == Phase.SP_DRAFT) return "机变阶段";
            if (phase == Phase.ROUND_START) return "回合开始";
            if (phase == Phase.BATTLE_CHECK) return "协议启动";
            if (phase == Phase.SETTLE) return "回合结算";
            return "休息一下";
        }

        /// <summary>自己棋盘上的棋子按部署顺序（干员在前，再召唤物；列升序、行降序、uid 升序）。</summary>
        public static List<double> DeployOrder(List<object> board)
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var pRaw in board ?? new List<object>())
            {
                if (!(pRaw is Dictionary<string, object> p)) continue;
                if (!IsInt(Get(p, "uid")) || !IsInt(Get(p, "row")) || !IsInt(Get(p, "col"))) continue;
                var kind = Get(p, "kind");
                if (!Equals(kind, "chess") && !Equals(kind, "token")) continue;
                list.Add(p);
            }
            return list
                .OrderBy(p => Equals(Get(p, "kind"), "chess") ? 0 : 1)
                .ThenBy(p => (double)Get(p, "col"))
                .ThenByDescending(p => (double)Get(p, "row"))
                .ThenBy(p => (double)Get(p, "uid"))
                .Select(p => (double)Get(p, "uid"))
                .ToList();
        }

        /// <summary>回合开始的部署回放（每回合一次、自己的棋盘）。</summary>
        public static Dictionary<string, object> RoundStartReplay(string phase = null, double? round = null,
            double? replayed = null, bool ownBoard = false, List<object> board = null)
        {
            if (phase != Phase.ROUND_START || !round.HasValue || !IsInt(round.Value)
                || (replayed.HasValue && replayed.Value == round.Value) || !ownBoard) return null;
            var uids = DeployOrder(board);
            if (uids.Count == 0) return null;
            return D(("round", round.Value), ("uids", uids.Cast<object>().ToList()));
        }

        /// <summary>倒计时显示状态。</summary>
        public static Dictionary<string, object> CountdownState(double? deadline, double now, double? total = null,
            double warnAt = 10)
        {
            if (!deadline.HasValue || !IsFinite(deadline.Value) || !(deadline.Value > 0) || !IsFinite(now))
                return D(("remain", null), ("warn", false), ("bars", 0.0), ("text", "--"), ("frac", 0.0));
            double remain = Math.Max(0, Math.Ceiling((deadline.Value - now) / 1000));
            double? t = total.HasValue && IsFinite(total.Value) && total.Value > 0 ? (double?)total.Value : null;
            double frac = t.HasValue ? GameLogicShared.Clamp(remain / t.Value, 0, 1) : 1;
            double bars = remain == 0 ? 0 : t.HasValue ? GameLogicShared.Clamp(Math.Ceiling(frac * 5), 0, 5) : 5;
            string text = Math.Min(999, remain).ToString("0").PadLeft(2, '0');
            return D(("remain", remain), ("warn", remain <= warnAt), ("bars", bars), ("text", text), ("frac", frac));
        }

        /// <summary>boss 关卡倒计时长度（s）；非 boss 回合返回 null。</summary>
        public static double? BossLevelSeconds(Dictionary<string, object> pub, Dictionary<string, object> config)
        {
            if (pub == null || !(Get(pub, "phase") is string ph) || !BOSS_PHASES.Contains(ph)) return null;
            var mode = Get(Get(config, "modes") as Dictionary<string, object>, Get(pub, "modeId") as string) as Dictionary<string, object>;
            var rounds = Get(mode, "rounds") as Dictionary<string, object>;
            var roundKey = GameLogicShared.JsNum(Num(Get(pub, "round"), 0));
            var v = Get(rounds != null && rounds.TryGetValue(roundKey, out var rv) ? rv as Dictionary<string, object> : null,
                "levelMaxPlayTime");
            return v is double d && IsFinite(d) && d > 0 ? d : BOSS_LEVEL_SECONDS;
        }

        /// <summary>当前计时阶段的标称时长（s）；未知 / 不计时返回 null。</summary>
        public static double? PhaseTotalSeconds(Dictionary<string, object> pub, Dictionary<string, object> config,
            string myId = null)
        {
            if (pub == null) return null;
            var timers = Get(config, "timers") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var modes = Get(config, "modes") as Dictionary<string, object>;
            var mode = modes != null && Get(pub, "modeId") is string mid && modes.TryGetValue(mid, out var mv)
                ? mv as Dictionary<string, object> : null;
            double? NumOf(object v) => v is double d && IsFinite(d) && d > 0 ? d : (double?)null;
            var rounds = Get(mode, "rounds") as Dictionary<string, object>;
            var roundRec = rounds != null && rounds.TryGetValue(GameLogicShared.JsNum(Num(Get(pub, "round"), 0)), out var rv)
                ? rv as Dictionary<string, object> : null;
            switch (Get(pub, "phase") as string)
            {
                case Phase.INFO_CHECK: return NumOf(Get(timers, "infoCheck")) ?? 25;
                case Phase.BAND_DRAFT:
                {
                    var draft = Get(pub, "draft") as Dictionary<string, object>;
                    return NumOf(Get(draft, "turnSeconds")) ?? NumOf(Get(timers, "bandTurn")) ?? 30;
                }
                case Phase.BATTLE_CHECK: return NumOf(Get(timers, "battleCheck")) ?? 3;
                case Phase.CUSTOM_CHECK:
                {
                    var steps = Get(timers, "enterSteps") as List<object>;
                    var step = steps?.OfType<Dictionary<string, object>>()
                        .FirstOrDefault(s => Equals(Get(s, "step"), "CUSTOM_CHECK"));
                    return NumOf(Get(step, "time")) ?? 30;
                }
                case Phase.SP_DRAFT:
                {
                    var sp = Draft.NormalizeSp(Get(pub, "sp"), Get(pub, "players") as List<object>);
                    bool first = sp == null || sp.pickedCount == 0;
                    return first ? (NumOf(Get(timers, "spFirst")) ?? 30) : (NumOf(Get(timers, "spTurn")) ?? 16);
                }
                case Phase.PREP: return NumOf(Get(roundRec, "prepTime"));
                case Phase.COMBAT:
                case Phase.UNITE: return NumOf(Get(roundRec, "combatTimeLimit"));
                case Phase.FINAL_ASSAULT:
                case Phase.HIDDEN_CORE: return BossLevelSeconds(pub, config);
                default: return null;
            }
        }
    }
}
