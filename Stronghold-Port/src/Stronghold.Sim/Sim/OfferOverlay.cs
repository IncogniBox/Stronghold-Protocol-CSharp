// Stronghold.Sim / OfferOverlay.cs
//
// 逐行移植自 public/js/ui/offerOverlay.js 的纯逻辑：我的席位、能否挑选、是否挡住休整期，以及开着时该显示哪一条。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class OfferOverlay
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool StrictEq(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is double da && b is double db) return da == db;
            if (a is string sa && b is string sb) return string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is bool ba && b is bool bb) return ba == bb;
            return false;
        }

        /// <summary>这一条 offer 里我的席位（没有 → null）。</summary>
        public static Dictionary<string, object> OfferSeat(Dictionary<string, object> offer, object myId)
        {
            var seats = Get(offer, "seats") as List<object>;
            if (seats == null) return null;
            foreach (var raw in seats)
                if (raw is Dictionary<string, object> s && StrictEq(Get(s, "playerId"), myId)) return s;
            return null;
        }

        /// <summary>我能不能挑：不是只读、没有在忙、我的席位明确还没挑。</summary>
        public static bool OfferPickable(Dictionary<string, object> offer, object myId, object readOnly, object busy)
        {
            if (Json.Truthy(readOnly) || busy != null) return false;
            return Equals(Get(OfferSeat(offer, myId), "picked"), false);
        }

        /// <summary>有需要全员表态的 offer 时，休整期被挡住。</summary>
        public static bool OfferBlocksPrep(List<object> offers)
        {
            if (offers == null) return false;
            foreach (var raw in offers)
                if (raw is Dictionary<string, object> o && !Equals(Get(o, "quorum"), "none")) return true;
            return false;
        }

        /// <summary>现在该显示哪一条：选中的那条 → 需要全员表态的 → 第一条没被我关掉且没挑过的 → null。</summary>
        public static Dictionary<string, object> OfferVisible(List<object> offers, object myId, List<object> dismissed = null,
            Dictionary<string, object> selected = null)
        {
            if (offers == null) return null;
            object selSeq = Get(selected, "seq");
            object selPicked = Get(selected, "picked");
            foreach (var raw in offers)
            {
                if (!(raw is Dictionary<string, object> o)) continue;
                if (StrictEq(Get(o, "seq"), selSeq) && StrictEq(Get(OfferSeat(o, myId), "picked"), selPicked)) return o;
            }
            foreach (var raw in offers)
                if (raw is Dictionary<string, object> o && !Equals(Get(o, "quorum"), "none")) return o;
            var dis = dismissed ?? new List<object>();
            foreach (var raw in offers)
            {
                if (!(raw is Dictionary<string, object> o)) continue;
                if (dis.Any(x => StrictEq(x, Get(o, "seq")))) continue;
                if (!Json.Truthy(Get(OfferSeat(o, myId), "picked"))) return o;
            }
            return null;
        }
    }
}
