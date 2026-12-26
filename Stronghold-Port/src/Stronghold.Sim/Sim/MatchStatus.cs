// Stronghold.Sim / MatchStatus.cs
//
// 逐行移植自 public/js/ui/matchStatus.js：boss 回合时钟、加时预警、单人暂停。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class MatchStatus
    {
        /// <summary>boss 回合的建议时长（config 没说时 120 s）。</summary>
        public const double BOSS_LEVEL_SECONDS = Phases.BOSS_LEVEL_SECONDS;
        /// <summary>加时预警在开始前多少秒出现。</summary>
        public const double OVERTIME_WARN_BEFORE = 30;

        static readonly HashSet<string> PAUSE_PHASES = new HashSet<string>(StringComparer.Ordinal)
        {
            Phase.COMBAT, Phase.FINAL_ASSAULT, Phase.HIDDEN_CORE,
        };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => GameLogicShared.IsObj(v);

        /// <summary>JS 的 Number(v)（无效 → NaN）。</summary>
        static double ToNum(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1 : 0;
            if (v == null) return 0;
            if (v is string s && double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var r)) return r;
            return double.NaN;
        }

        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        static bool RawFinite(object v) => v is double d && Finite(d);

        /// <summary>boss 回合倒计时总长（s）；非 boss 回合 null。</summary>
        public static double? BossLevelSeconds(Dictionary<string, object> pub, Dictionary<string, object> config)
            => Phases.BossLevelSeconds(pub, config);

        /// <summary>加时每秒扣的目标生命（config.bossOvertimeDrainPerSec，默认 1）。</summary>
        public static double OvertimeDrainPerSec(Dictionary<string, object> config)
        {
            var v = Get(config, "bossOvertimeDrainPerSec");
            return RawFinite(v) && (double)v >= 0 ? (double)v : 1;
        }

        /// <summary>boss 回合的加时（红点）警告此刻显示什么。</summary>
        public static Dictionary<string, object> OvertimeState(Dictionary<string, object> pub, object now,
            double perSec = 1, double warnBefore = OVERTIME_WARN_BEFORE)
        {
            if (!IsObj(pub) || !(Get(pub, "phase") is string ph) || !Phases.BOSS_PHASES.Contains(ph) || !RawFinite(now))
                return null;
            double nowD = (double)now;
            double at = ToNum(Get(pub, "overtimeAt"));
            if (!(Finite(at) && at > 0)) return null;
            if (nowD < at)
            {
                double secs = Math.Ceiling((at - nowD) / 1000);
                var deadline = Get(pub, "deadline");
                bool levelOver = RawFinite(deadline) && (double)deadline > 0 && nowD >= (double)deadline;
                if (!levelOver && secs > warnBefore) return null;
                return new Dictionary<string, object>(StringComparer.Ordinal) { ["state"] = "pending", ["secs"] = secs };
            }
            double drained = Math.Floor((nowD - at) / 1000);
            double rate = Finite(perSec) && perSec >= 0 ? perSec : 1;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["state"] = "drain", ["secs"] = drained, ["lost"] = drained * rate, ["perSec"] = rate,
            };
        }

        /// <summary>是否提供单人暂停控件。</summary>
        public static bool PauseAvailable(Dictionary<string, object> pub, bool solo = false, bool alive = true, bool done = false)
        {
            if (!solo || !IsObj(pub) || !alive) return false;
            if (done && !Json.Truthy(Get(pub, "paused"))) return false;
            return Get(pub, "phase") is string ph && PAUSE_PHASES.Contains(ph);
        }

        /// <summary>m.public 是否说（单人）对局已暂停。</summary>
        public static bool IsPaused(Dictionary<string, object> pub) => IsObj(pub) && Json.Truthy(Get(pub, "paused"));

        /// <summary>暂停意图（C2S g.pause {on}）。</summary>
        public static Dictionary<string, object> PauseIntent(object on) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["t"] = "g.pause",
            ["fields"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["on"] = Json.Truthy(on) },
        };

        /// <summary>HUD 所有倒计时读的时钟：暂停时冻结在暂停那一刻。</summary>
        public static double FrozenNow(Dictionary<string, object> pub, double now, object seenAt = null)
        {
            if (!IsPaused(pub)) return now;
            var at = ToNum(Get(pub, "pausedAt"));
            if (Finite(at) && at > 0) return Math.Min(now, at);
            return RawFinite(seenAt) ? Math.Min(now, (double)seenAt) : now;
        }

        /// <summary>距 deadline 还有多少秒（向上取整，≥ 0）；没有 deadline 时 null。</summary>
        public static double? RemainAt(object deadline, object now)
        {
            if (!(RawFinite(deadline) && (double)deadline > 0) || !RawFinite(now)) return null;
            return Math.Max(0, Math.Ceiling(((double)deadline - (double)now) / 1000));
        }
    }
}
