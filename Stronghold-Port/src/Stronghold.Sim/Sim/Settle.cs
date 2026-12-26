// Stronghold.Sim / Settle.cs
//
// 逐行移植自 public/js/screens/settle.js 的纯逻辑：等级里程碑、每日防卫目标的「日」与分数、本局的等级结算、
// 干员的精英阶段 / 等级、阵容王牌、时长与日期文案。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Settle
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static string T(Func<object, object, string> t, object id, object prms = null) => (t ?? I18n.T)(id, prms);

        /// <summary>`Math.max(0, Math.round(Number(v) || 0))`。</summary>
        static double Int(object v)
        {
            double n = TestDock.JsNumber(v);
            if (double.IsNaN(n)) n = 0;
            return Math.Max(0, Math.Floor(n + 0.5));
        }

        static string Pad2(double n)
        {
            double v = double.IsNaN(n) ? 0 : Math.Max(0, Math.Truncate(n));
            string s = GameLogicShared.JsNum(v);
            return s.Length >= 2 ? s : new string('0', 2 - s.Length) + s;
        }

        /// <summary>累计点数 → `{ lv, into, need, max }`；`milestones` 是 `[{tokens, level}]`。</summary>
        public static Dictionary<string, object> LevelOf(object total, object milestones)
        {
            double n = Int(total);
            double lv = 0, prev = 0;
            if (milestones is List<object> list)
                foreach (var mRaw in list)
                {
                    if (!(mRaw is Dictionary<string, object> m)) continue;
                    object tokens = Get(m, "tokens");
                    if (!(tokens is double tok) || double.IsNaN(tok) || double.IsInfinity(tok)) continue;
                    if (n < tok)
                        return new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["lv"] = lv, ["into"] = n - prev, ["need"] = tok - prev, ["max"] = false,
                        };
                    object level = Get(m, "level");
                    lv = level is double ld && !double.IsNaN(ld) && !double.IsInfinity(ld) ? ld : lv + 1;
                    prev = tok;
                }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["lv"] = lv, ["into"] = 0d, ["need"] = 0d, ["max"] = true,
            };
        }

        /// <summary>时间落到哪个「每日」：本地时间、在 `resetHour` 点换日。</summary>
        public static string DayKey(double ts, double resetHour = 4)
        {
            var d = DateTimeOffset.FromUnixTimeMilliseconds((long)(ts - resetHour * 3600000)).ToLocalTime();
            return d.Year + "-" + (d.Month) + "-" + d.Day;
        }

        /// <summary>本局通过的轮数对应的每日分数（表里 `r.round <= n` 的最后一行）。</summary>
        public static double DailyPointsFor(object roundsPassed, object table)
        {
            double n = TestDock.JsNumber(roundsPassed);
            if (double.IsNaN(n)) n = 0;
            object row = null;
            if (table is List<object> rows)
                foreach (var rRaw in rows)
                    if (rRaw is Dictionary<string, object> r
                        && TestDock.JsNumber(Get(r, "round")) <= n) row = r;
            return Int(Get(row as Dictionary<string, object>, "dailyPoint"));
        }

        /// <summary>
        /// 本局等级结算：历史记录的 `reward` / `trophies` / 每日目标 + 本局的 gain / bonus。
        /// `opts`：`{ id, gain, rounds, trophies, at, counted, rewards, season }`（0.4 按 `season` 只算这一期的记录）。
        /// </summary>
        public static Dictionary<string, object> LevelProgress(List<object> records, Dictionary<string, object> opts)
        {
            records = Stats.RecordsOfSeason(records, Get(opts, "season") as string);
            var rewards = Get(opts, "rewards") as Dictionary<string, object>;
            var dailyRaw = Get(rewards, "daily") as Dictionary<string, object>;
            var daily = dailyRaw != null && TestDock.JsNumber(Get(dailyRaw, "need")) > 0 ? dailyRaw : null;
            object table = Get(rewards, "baseByRoundsPassed");
            object resetRaw = Get(daily, "resetHour");
            double reset = resetRaw is double rd && !double.IsNaN(rd) && !double.IsInfinity(rd) ? rd : 4;
            double now = TestDock.JsNumber(Get(opts, "at"));
            if (double.IsNaN(now)) now = 0;
            object id = Get(opts, "id");
            var days = new Dictionary<string, double>(StringComparer.Ordinal);
            double total = 0, cups = 0;
            foreach (var recRaw in records ?? new List<object>())
            {
                if (!(recRaw is Dictionary<string, object> rec)) continue;
                object t = Get(rec, "t");
                if (Equals(Get(rec, "id"), id) || !(t is double td) || double.IsNaN(td) || double.IsInfinity(td)
                    || td > now || Equals(Get(rec, "end"), "quit") || Equals(Get(rec, "test"), true)
                    || Stats.IsModdedRecord(rec)) continue;
                var row = Stats.SelfRowOf(rec);
                total += Int(Get(row, "reward"));
                cups += Int(Get(row, "trophies"));
                if (daily != null)
                {
                    string k = DayKey(td, reset);
                    days[k] = (days.TryGetValue(k, out var have) ? have : 0) + DailyPointsFor(Get(row, "roundsPassed"), table);
                }
            }
            if (daily != null)
                foreach (var pts in days.Values)
                    if (pts >= TestDock.JsNumber(Get(daily, "need"))) total += Int(Get(daily, "bonus"));
            double today = daily == null ? 0 : (days.TryGetValue(DayKey(now, reset), out var td0) ? td0 : 0);
            bool counted = !(Get(opts, "counted") is bool cb) || cb;
            double ptsNow = counted && daily != null ? DailyPointsFor(Get(opts, "rounds"), table) : 0;
            double need = TestDock.JsNumber(Get(daily, "need"));
            double bonus = daily != null && today < need && today + ptsNow >= need ? Int(Get(daily, "bonus")) : 0;
            double g = counted ? Int(Get(opts, "gain")) : 0;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["gain"] = g,
                ["bonus"] = bonus,
                ["before"] = total,
                ["after"] = total + g + bonus,
                ["trophies"] = cups + (counted ? Int(Get(opts, "trophies")) : 0),
                ["counted"] = counted,
                ["daily"] = daily == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = Get(daily, "name"),
                    ["need"] = Get(daily, "need"),
                    ["today"] = Math.Min(need, today + ptsNow),
                },
            };
        }

        /// <summary>结算卡上的干员形态（0.4）：记录里已解析的 `status.phase` 与 `status.level`（缺省 `—`）。</summary>
        public static Dictionary<string, object> OpLevel(object rec)
        {
            object status = Get(rec as Dictionary<string, object>, "status");
            object level = Get(status as Dictionary<string, object>, "level");
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["phase"] = Get(status as Dictionary<string, object>, "phase"),
                ["level"] = level ?? "—",
            };
        }

        /// <summary>阵容的王牌：星级最高、精英优先、同分取最先的（召唤物不算）。</summary>
        public static Dictionary<string, object> AceOf(object lineup)
        {
            Dictionary<string, object> best = null;
            double bestScore = 0;
            if (lineup is List<object> list)
                foreach (var uRaw in list)
                {
                    if (!(uRaw is Dictionary<string, object> u)) continue;
                    if (Equals(Get(u, "kind"), "token")) continue;
                    double tier = TestDock.JsNumber(Get(u, "tier"));
                    if (double.IsNaN(tier)) tier = 0;
                    double score = tier * 2 + (Equals(Get(u, "golden"), true) ? 1 : 0);
                    if (best == null || score > bestScore) { best = u; bestScore = score; }
                }
            return best;
        }

        /// <summary>结算卡开场动画的时长（毫秒）。</summary>
        public const double INTRO_MS = 1500;

        static bool Truthy(object v) => Json.Truthy(v);

        /// <summary>这一行算不算「完成」：原始记录带布尔 victory 就以它为准，否则看整局胜负与该行是否还在场。</summary>
        public static bool RowCleared(object raw, object row, bool victory)
        {
            if (Get(raw as Dictionary<string, object>, "victory") is bool v) return v;
            var r = row as Dictionary<string, object>;
            return victory && !Equals(Get(r, "alive"), false) && !Truthy(Get(r, "left"));
        }

        /// <summary>`00时42分24秒`；非有限 / 负数给 `—`。</summary>
        public static string FmtDuration(object ms, Func<object, object, string> t = null)
        {
            if (!(ms is double m) || double.IsNaN(m) || double.IsInfinity(m) || m < 0) return "—";
            double s = Math.Floor(m / 1000);
            return T(t, "{h}时{m}分{s}秒", new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["h"] = Pad2(s / 3600), ["m"] = Pad2((s % 3600) / 60), ["s"] = Pad2(s % 60),
            });
        }

        /// <summary>`2025/12/11 07:51`（本地时间）；无效时间给 `—`。</summary>
        public static string FmtDate(object ts)
        {
            double n;
            if (ts == null) n = 0;                                  // new Date(null) = epoch
            else if (ts is double d) n = d;
            else if (ts is bool b) n = b ? 1 : 0;
            else if (ts is string s)
            {
                if (!DateTimeOffset.TryParse(s, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal, out var parsed)) return "—";
                n = parsed.ToUnixTimeMilliseconds();
            }
            else return "—";
            if (double.IsNaN(n) || double.IsInfinity(n)
                || n < -62135596800000d || n > 253402300799999d) return "—";
            var dt = DateTimeOffset.FromUnixTimeMilliseconds((long)n).ToLocalTime();
            return Pad2(dt.Year) + "/" + Pad2(dt.Month) + "/" + Pad2(dt.Day) + " " + Pad2(dt.Hour) + ":" + Pad2(dt.Minute);
        }
    }
}
