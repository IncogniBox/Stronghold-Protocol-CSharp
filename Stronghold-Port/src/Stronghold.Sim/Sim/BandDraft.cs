// Stronghold.Sim / BandDraft.cs
//
// 逐行移植自 public/js/screens/bandDraft.js 的纯逻辑：可选策略（按 sortId）、超时兜底（官方默认「华法琳」或
// 第一个空闲策略）、队友已选、详情面板选中的策略、超时自动选择、草稿倒计时，以及提示与「本局信息」状态行。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class BandDraft
    {
        /// <summary>自动分配的官方默认策略（config.json bandDraft.timeoutBandId）。</summary>
        public const string DEFAULT_TIMEOUT_BAND = "band_bldsk";

        static object Get(object o, string k) => KitShared.Get(o, k);

        static bool Truthy(object v) => Json.Truthy(v);

        static bool IsObj(object v) => v is Dictionary<string, object>;

        static string BandId(object b) => Get(b, "bandId") as string;

        static double Sid(object b)
        {
            object v = Get(b, "sortId");
            return v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : 99;
        }

        /// <summary>某模式可选的策略（modeTypeList 含该模式），按 sortId、再按 bandId 排。</summary>
        public static List<object> AllowedBands(List<object> bands, string modeType)
        {
            var list = new List<object>();
            if (bands != null)
            {
                foreach (var b in bands)
                {
                    if (!Truthy(b)) continue;
                    object modeList = Get(b, "modeTypeList");
                    if (!string.IsNullOrEmpty(modeType) && modeList is List<object> ml && !ml.Contains(modeType)) continue;
                    list.Add(b);
                }
            }
            return list
                .Select((b, i) => (b, i))
                .OrderBy(x => Sid(x.b)).ThenBy(x => BandId(x.b) ?? "", StringComparer.Ordinal)
                .ThenBy(x => x.i)
                .Select(x => x.b)
                .ToList();
        }

        static bool TakenHas(ISet<string> taken, string id) => taken != null && id != null && taken.Contains(id);

        static bool AnyBand(List<object> bands, string id)
            => id != null && bands.Any(b => BandId(b) == id);

        /// <summary>
        /// 超时分配给我的策略：官方默认「华法琳」在没有队友拿、且列表为空或列表里有它时优先；
        /// 否则取按 sortId 排的第一个空闲策略；都没有就退回 defaultId / null。
        /// </summary>
        public static string TimeoutBand(List<object> bands, ISet<string> taken, string defaultId = DEFAULT_TIMEOUT_BAND)
        {
            var list = bands ?? new List<object>();
            bool has(string id) => TakenHas(taken, id);
            if (!string.IsNullOrEmpty(defaultId) && !has(defaultId) && (list.Count == 0 || AnyBand(list, defaultId)))
                return defaultId;
            foreach (var b in list)
            {
                string id = BandId(b);
                if (TakenHas(taken, id)) continue;
                return string.IsNullOrEmpty(id) ? (string.IsNullOrEmpty(defaultId) ? null : defaultId) : id;
            }
            return string.IsNullOrEmpty(defaultId) ? null : defaultId;
        }

        /// <summary>队友已选：bandId → 选它的玩家（不含自己）。</summary>
        public static Dictionary<string, object> TeammateBands(Dictionary<string, object> picks, object myId)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (picks == null) return outp;
            foreach (var kv in picks)
            {
                if (JsStrictEquals(kv.Key, myId)) continue;
                if (!(kv.Value is string bid)) continue;
                if (!outp.TryGetValue(bid, out var list))
                {
                    list = new List<object>();
                    outp[bid] = list;
                }
                ((List<object>)list).Add(kv.Key);
            }
            return outp;
        }

        static bool JsStrictEquals(object a, object b)
        {
            if (a is string sa && b is string sb) return string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is double da && b is double db) return da == db;
            return false;
        }

        /// <summary>详情面板该显示的策略：当前选中，否则我的选择，否则超时兜底；轮到我且选中已被拿走时改用兜底。</summary>
        public static string DraftSelection(string sel, List<object> bands, ISet<string> taken, string myPick,
            bool myTurn, string defaultId = DEFAULT_TIMEOUT_BAND)
        {
            if (bands == null || bands.Count == 0) return sel;
            string free = TimeoutBand(bands, taken, defaultId);
            if (string.IsNullOrEmpty(free)) free = BandId(bands[0]);
            if (string.IsNullOrEmpty(sel)) return !string.IsNullOrEmpty(myPick) ? myPick : free;
            if (string.IsNullOrEmpty(myPick) && myTurn && TakenHas(taken, sel)) return free;
            return sel;
        }

        /// <summary>超时自动选择的策略：已选过就是 null；选中仍属于本模式且没人拿就走选中，否则走兜底。</summary>
        public static string AutoPickBand(string sel, List<object> bands, ISet<string> taken, string myPick = null,
            string defaultId = DEFAULT_TIMEOUT_BAND)
        {
            if (!string.IsNullOrEmpty(myPick)) return null;
            var list = bands ?? new List<object>();
            if (!string.IsNullOrEmpty(sel) && !TakenHas(taken, sel) && AnyBand(list, sel)) return sel;
            return TimeoutBand(list, taken, defaultId);
        }

        /// <summary>草稿倒计时：current deadline 与按一回合长度作量程的总量；不限时为 null。</summary>
        public static Dictionary<string, object> DraftClock(Dictionary<string, object> pub)
        {
            var d = Get(pub, "draft") as Dictionary<string, object>;
            if (d == null || Truthy(Get(d, "untimed"))) return null;
            double pubDeadline = TestDock.JsNumber(Get(pub, "deadline"));
            double deadline = pubDeadline > 0 ? pubDeadline : NumOr0(Get(d, "turnDeadline"));
            if (!(deadline > 0)) return null;
            double turnSeconds = TestDock.JsNumber(Get(d, "turnSeconds"));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["deadline"] = deadline,
                ["total"] = turnSeconds > 0 ? (object)turnSeconds : null,
            };
        }

        static double NumOr0(object v)
        {
            double n = TestDock.JsNumber(v);
            return double.IsNaN(n) ? 0 : n;
        }

        /// <summary>「本局信息」的状态行：我的选择（+ 是否还在等队友）/ 轮到谁与剩余秒数（≤10 秒转 warn）。</summary>
        public static Dictionary<string, object> DraftInfoStatus(string myPick, string pickName, bool myTurn,
            string turnName, object secs, bool waiting)
        {
            if (!string.IsNullOrEmpty(myPick))
                return Info(I18n.T("已选择「{name}」", M("name", pickName ?? "")) + (waiting ? I18n.T("，等待其他博士") : ""),
                    null, "mint");
            double? s = secs is double d && !double.IsNaN(d) && !double.IsInfinity(d)
                ? (double?)Math.Max(0, Math.Round(d, MidpointRounding.AwayFromZero)) : null;
            string tone = s != null && s <= 10 ? "warn" : "gold";
            if (myTurn) return Info(I18n.T("轮到你决策"), s, tone);
            return Info(!string.IsNullOrEmpty(turnName) ? I18n.T("{turnName} 决策中", M("turnName", turnName)) : I18n.T("等待轮到你"),
                s, s != null ? tone : "dim");
        }

        static Dictionary<string, object> Info(string text, double? secs, string tone)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["text"] = text, ["secs"] = secs.HasValue ? (object)secs.Value : null, ["tone"] = tone,
            };

        static Dictionary<string, object> M(string k, object v)
            => new Dictionary<string, object>(StringComparer.Ordinal) { [k] = v };

        /// <summary>协作草稿顺序下的提示：一次跳过 / 每回合限时 / 超时会自动选哪一个。</summary>
        public static string DraftTip(bool timed, object turnSeconds, string autoName, bool selected)
        {
            string skip = I18n.T("联合模拟在选择策略时可以进行一次跳过");
            if (!timed) return I18n.T("{skip}；本局不限时", M("skip", skip));
            double ts = TestDock.JsNumber(turnSeconds);
            string clock = ts > 0
                ? I18n.T("每位博士有 {n} 秒", M("n", Math.Floor(ts + 0.5)))
                : I18n.T("每位博士限时决策");
            if (string.IsNullOrEmpty(autoName)) return I18n.T("{skip}；{clock}", P("skip", skip, "clock", clock));
            if (selected)
                return I18n.T("{skip}；{clock}，超时将自动选择当前选中的「{autoName}」",
                    P("skip", skip, "clock", clock, "autoName", autoName));
            return I18n.T("{skip}；{clock}，超时将自动选择「{autoName}」",
                P("skip", skip, "clock", clock, "autoName", autoName));
        }

        static Dictionary<string, object> P(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
    }
}
