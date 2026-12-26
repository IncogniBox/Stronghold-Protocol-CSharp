// Stronghold.Sim / UiStandIn.cs
//
// 逐行移植自 public/js/ui/gameLogic/standIn.js 的纯逻辑：补位（替补）在界面上的记录选择
// （棋盘 / 手牌 / 详情卡 / 羁绊弹窗 / 队友侦察），以及补位参战时的记录与模组。
// 展示用的「替补」标记文本也在这里（i18n 缺省返回原文）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class UiStandIn
    {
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

        /// <summary>本局该玩家以补位上场的棋子基础 id（m.private.standIns，缺省 []）。</summary>
        public static List<string> StandInIds(Dictionary<string, object> priv)
        {
            var list = Get(priv, "standIns") as List<object> ?? new List<object>();
            return list.OfType<string>().ToList();
        }

        /// <summary>玩家的这件棋子 / 卡片是否用补位展示。</summary>
        public static bool FieldsStandIn(Dictionary<string, object> priv, Dictionary<string, object> chess)
        {
            if (chess == null || !(Get(chess, "chessId") is string)) return false;
            var ids = StandInIds(priv);
            object baseId = Truthy(Get(chess, "baseId")) ? Get(chess, "baseId") : Get(chess, "chessId");
            return ids.Count > 0 && baseId is string bs && ids.Contains(bs);
        }

        /// <summary>棋子的补位合成记录（同一条合成记录保持幂等）；预置 / 自选 / 缺数据返回 null。</summary>
        public static Dictionary<string, object> StandInOf(Dictionary<string, object> chess, Dictionary<string, object> backups)
        {
            if (chess == null) return null;
            if (Get(chess, "standInFor") is string sif && sif.Length > 0) return chess;
            if (backups == null) return null;
            try { return StandIn.StandInRecord(chess, backups); }
            catch { return null; }
        }

        /// <summary>玩家自己的卡片 / 棋子展示的补位记录，或 null。</summary>
        public static Dictionary<string, object> OwnStandIn(Dictionary<string, object> chess,
            Dictionary<string, object> priv, Dictionary<string, object> backups)
            => FieldsStandIn(priv, chess) ? StandInOf(chess, backups) : null;

        /// <summary>这个观察者看到的卡片补位记录（别人的单位自带 standInFor，否则看自己的 standIns）。</summary>
        public static Dictionary<string, object> CardStandIn(Dictionary<string, object> chess,
            Dictionary<string, object> priv = null, Dictionary<string, object> unit = null,
            Dictionary<string, object> backups = null)
        {
            if (chess == null) return null;
            bool mine = unit != null
                ? Get(unit, "standInFor") is string us && us.Length > 0
                : FieldsStandIn(priv, chess);
            return mine ? StandInOf(chess, backups) : null;
        }

        /// <summary>羁绊弹窗成员行的补位记录（自己的 standIns，或队友棋盘上标了 standInFor 的棋子）。</summary>
        public static Dictionary<string, object> MemberStandIn(Dictionary<string, object> priv,
            Dictionary<string, object> chess, Dictionary<string, object> backups, Func<object, object> getChess = null)
        {
            if (chess == null || !(Get(chess, "chessId") is string)) return null;
            if (FieldsStandIn(priv, chess)) return StandInOf(chess, backups);
            object baseId = Truthy(Get(chess, "baseId")) ? Get(chess, "baseId") : Get(chess, "chessId");
            object BaseOf(object id)
            {
                var rec = getChess?.Invoke(id) as Dictionary<string, object>;
                if (Truthy(Get(rec, "baseId"))) return Get(rec, "baseId");
                return id is string s ? Regex.Replace(s, "_b$", "_a") : id;
            }
            foreach (var key in new[] { "board", "hand", "temp" })
            {
                var list = Get(priv, key) as List<object>;
                if (list == null) continue;
                foreach (var pRaw in list)
                {
                    if (!(pRaw is Dictionary<string, object> p)) continue;
                    if (Get(p, "standInFor") is string sf && sf.Length > 0 && Equals(BaseOf(Get(p, "id")), baseId))
                        return StandInOf(chess, backups);
                }
            }
            return null;
        }

        /// <summary>id → 补位记录（否则原记录）：补位的技能 / 选项解析用。</summary>
        public static Func<object, object> StandInGetter(Func<object, object> getChess, Dictionary<string, object> backups)
            => id =>
            {
                var c = getChess?.Invoke(id) as Dictionary<string, object>;
                return StandInOf(c, backups) ?? (object)c;
            };

        /// <summary>补位实际参战的技能 / 模组 / 记录（不可改配置）。</summary>
        public static Dictionary<string, object> StandInLoadout(Dictionary<string, object> rec,
            Func<object, object> getChess, Dictionary<string, object> backups)
            => rec == null ? null : UiLoadout.ChessLoadout(rec, null, StandInGetter(getChess, backups));

        /// <summary>玩家这件棋子部署时用的记录（补位 → 补位记录，否则玩家配置后的记录）。</summary>
        public static Dictionary<string, object> DeployedRecord(Dictionary<string, object> chess,
            Dictionary<string, object> priv, Func<object, object> getChess, Dictionary<string, object> backups)
        {
            if (chess == null) return null;
            if (FieldsStandIn(priv, chess))
            {
                var si = StandInOf(chess, backups);
                if (si != null)
                    return Get(StandInLoadout(si, getChess, backups), "record") as Dictionary<string, object> ?? si;
            }
            var lo = Get(priv, "loadout") as Dictionary<string, object>;
            return Get(UiLoadout.ChessLoadout(chess, lo, getChess), "record") as Dictionary<string, object> ?? chess;
        }

        /// <summary>部署棋子携带的模组 id（补位 → 备份模组，否则玩家配置）。</summary>
        public static string DeployedModuleId(Dictionary<string, object> chess, Dictionary<string, object> priv,
            Func<object, object> getChess, Dictionary<string, object> backups)
        {
            if (chess == null) return null;
            try
            {
                if (FieldsStandIn(priv, chess))
                {
                    var si = StandInOf(chess, backups);
                    if (si != null)
                        return ProtocolLoadout.Resolve(null, si, StandInGetter(getChess, backups)).moduleId;
                }
                return ProtocolLoadout.Resolve(Get(priv, "loadout") as Dictionary<string, object>, chess, getChess).moduleId;
            }
            catch { return null; }
        }

        /// <summary>补位记录的小「替补」标记（没有则 null）。</summary>
        public static string StandInLabel(Dictionary<string, object> rec)
            => IsObj(rec) && Truthy(Get(rec, "standInFor")) ? "替补" : null;

        /// <summary>补位详情卡上「X的替补」。</summary>
        public static string StandInForText(string chessName) => (chessName ?? "") + "的替补";

        /// <summary>「替补」标记的标题（没有补位则空串）。</summary>
        public static string StandInTip(Dictionary<string, object> rec, string chessName)
        {
            if (!(IsObj(rec) && Truthy(Get(rec, "standInFor")))) return "";
            string name = chessName ?? "";
            object standIn = Truthy(Get(rec, "name")) ? Get(rec, "name") : "";
            return "未持有" + name + "：由替补干员 " + standIn + " 上场（盟约、特质、阶级与价格不变）";
        }
    }
}
