// Stronghold.Sim / UiDiy.cs
//
// 逐行移植自 public/js/ui/gameLogic/diy.js：自选编队（DIY 槽位）在界面上的记录选择
// （玩家自己的 pick、别人的 UnitInfo.diy、合成记录、getter、被封禁的自选干员）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class UiDiy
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

        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>本局玩家的自选 picks（m.private.diy；缺省 {}）。</summary>
        public static Dictionary<string, object> DiyPicks(Dictionary<string, object> priv)
            => IsObj(priv) && Get(priv, "diy") is Dictionary<string, object> d
                ? d : new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>玩家自己的这件槽位棋子填的 pick（含玩家潜能覆盖），否则 null。</summary>
        public static Dictionary<string, object> OwnDiyPick(Dictionary<string, object> priv, Dictionary<string, object> chess)
        {
            if (chess == null || !Truthy(Get(chess, "isDiy"))) return null;
            object slotObj = Get(chess, "diyFor") is string ? Get(chess, "diyFor") : null;
            if (slotObj == null) slotObj = Truthy(Get(chess, "baseId")) ? Get(chess, "baseId") : Get(chess, "chessId");
            var picks = DiyPicks(priv);
            var p = slotObj != null && picks.TryGetValue(Convert.ToString(slotObj), out var pv)
                ? pv as Dictionary<string, object> : null;
            if (p == null || !(Get(p, "charId") is string charId)) return null;
            var ops = Get(priv, "ops") as Dictionary<string, object>;
            var op = ops != null && ops.TryGetValue(charId, out var ov) ? ov as Dictionary<string, object> : null;
            var pot = Get(op, "potential");
            if (IsInt(pot) && (double)pot >= 1 && (double)pot < 6)
            {
                var copy = new Dictionary<string, object>(p, StringComparer.Ordinal) { ["potential"] = pot };
                return copy;
            }
            return p;
        }

        /// <summary>槽位记录 + pick → 合成记录（同一条记录保持幂等）；非法 pick / 缺数据返回 null。</summary>
        public static Dictionary<string, object> DiyRecordFor(Dictionary<string, object> chess,
            Dictionary<string, object> pick, Dictionary<string, object> data)
        {
            if (chess == null || !Truthy(Get(chess, "isDiy"))) return null;
            if (Truthy(Get(chess, "diyFor"))) return chess;
            if (pick == null || data == null || !(Get(data, "backups") is Dictionary<string, object> backups)) return null;
            double? pot = IsInt(Get(pick, "potential")) ? (double)Get(pick, "potential") : (double?)null;
            try
            {
                return Diy.DiyRecordOf(chess, pick, new DiyData
                {
                    chess = Get(data, "chess") as Dictionary<string, object>, backups = backups,
                }, pot);
            }
            catch { return null; }
        }

        /// <summary>玩家自己的槽位棋子展示的合成记录，或 null。</summary>
        public static Dictionary<string, object> OwnDiyRecord(Dictionary<string, object> chess,
            Dictionary<string, object> priv, Dictionary<string, object> data)
        {
            var pick = OwnDiyPick(priv, chess);
            return pick != null ? DiyRecordFor(chess, pick, data) : null;
        }

        /// <summary>观察者看到的卡片合成记录（别人单位自带 diy，否则看自己的 picks）。</summary>
        public static Dictionary<string, object> CardDiy(Dictionary<string, object> chess,
            Dictionary<string, object> priv = null, Dictionary<string, object> unit = null,
            Dictionary<string, object> data = null)
        {
            if (chess == null || !Truthy(Get(chess, "isDiy"))) return null;
            if (unit != null)
                return IsObj(Get(unit, "diy")) ? DiyRecordFor(chess, UnitPick(unit), data) : null;
            return OwnDiyRecord(chess, priv, data);
        }

        /// <summary>单位的自选 pick（带上单位潜能）。</summary>
        public static Dictionary<string, object> UnitPick(Dictionary<string, object> unit)
        {
            if (unit == null || !(Get(unit, "diy") is Dictionary<string, object> diy)) return null;
            if (IsInt(Get(unit, "potential")))
                return new Dictionary<string, object>(diy, StringComparer.Ordinal)
                {
                    ["potential"] = Get(unit, "potential"),
                };
            return diy;
        }

        /// <summary>id → 玩家自己的自选合成记录（未填则原记录）。</summary>
        public static Func<object, object> DiyGetter(Func<object, object> getChess, object priv, object data)
        {
            object Resolve(object v) => v is Func<object> f ? f() : v;
            return id =>
            {
                var c = getChess?.Invoke(id) as Dictionary<string, object>;
                var rec = OwnDiyRecord(c, Resolve(priv) as Dictionary<string, object>,
                    Resolve(data) as Dictionary<string, object>);
                return rec ?? (object)c;
            };
        }

        /// <summary>id → 用给定 pick 填出来的自选记录（未填则原记录）。</summary>
        public static Func<object, object> PickGetter(Func<object, object> getChess, Dictionary<string, object> pick,
            Dictionary<string, object> data)
        {
            return id =>
            {
                var c = getChess?.Invoke(id) as Dictionary<string, object>;
                var rec = pick != null && c != null && Truthy(Get(c, "isDiy"))
                    ? DiyRecordFor(c, pick, data) : null;
                return rec ?? (object)c;
            };
        }

        /// <summary>是不是一条已合成的自选记录。</summary>
        public static bool IsDiyRecord(Dictionary<string, object> rec)
            => IsObj(rec) && Get(rec, "diyFor") is string;

        /// <summary>被本局封禁（所有盟约关闭）的自选干员：按槽位顺序 [{ slotId, charId, name }]。</summary>
        public static List<Dictionary<string, object>> DiyBannedPieces(Dictionary<string, object> priv,
            Func<object, object> getChess, Dictionary<string, object> data)
        {
            var ids = (Get(priv, "diyBanned") as List<object> ?? new List<object>()).OfType<string>().ToList();
            var picks = DiyPicks(priv);
            var outp = new List<Dictionary<string, object>>();
            foreach (var slotId in ids)
            {
                var pick = picks.TryGetValue(slotId, out var pv) ? pv as Dictionary<string, object> : null;
                if (pick == null || !(Get(pick, "charId") is string charId)) continue;
                var chess = getChess?.Invoke(slotId) as Dictionary<string, object>;
                var rec = chess != null ? DiyRecordFor(chess, pick, data) : null;
                object name = Truthy(Get(rec, "name")) ? Get(rec, "name") : charId;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["slotId"] = slotId, ["charId"] = charId, ["name"] = name,
                });
            }
            return outp;
        }
    }
}
