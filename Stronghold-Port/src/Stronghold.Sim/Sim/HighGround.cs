// Stronghold.Sim / HighGround.cs
//
// 逐行移植自 shared/highGround.js：哪些近战棋子可以站上高台（远程位）。读记录自带的 `placeOnRanged`，
// 没有该标记时回退到中文特性文本「可以放置于远程位」。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class HighGround
    {
        /// <summary>允许近战站上远程位的特性行。</summary>
        public const string PLACE_ON_RANGED = "可以放置于远程位";

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        /// <summary>记录的「无模块」特性文本（没有则空串）。</summary>
        public static string BaseTraitText(Dictionary<string, object> rec)
        {
            var t = Truthy(Get(rec, "traitBase")) ? Get(rec, "traitBase") : Get(rec, "trait");
            return t is Dictionary<string, object> td && Get(td, "desc") is string desc ? desc : "";
        }

        /// <summary>近战记录能否同时站上高台（普通/精锐，任意模块）。</summary>
        public static bool MeleeOnHighGround(Dictionary<string, object> rec)
        {
            if (rec == null) return false;
            if (!Equals(Get(rec, "position"), "MELEE")) return false;
            if (Equals(Get(rec, "placeOnRanged"), true)) return true;
            return BaseTraitText(rec).Contains(PLACE_ON_RANGED);
        }
    }
}
