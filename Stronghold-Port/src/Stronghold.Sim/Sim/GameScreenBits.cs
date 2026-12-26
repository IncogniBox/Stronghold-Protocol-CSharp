// Stronghold.Sim / GameScreenBits.cs
//
// 逐行移植自 public/js/screens/game/ 的三个小组件：
//   standInTags.js — 自己的补位 / 自选棋子的「替补」「自选」小标签要挂在哪些棋子下；
//   early.js       — 迟到进入某块场地时要回放哪些事件（以及声音只收 spawn）；
//   marks.js       — 对局屏传给视图的高亮样式与 HUD 刷新间隔。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class GameScreenBits
    {
        // ---- early.js ----------------------------------------------------------------------------------------------

        /// <summary>带状态的事件种类（迟到进入也要回放）。</summary>
        public static readonly List<object> STATE_EV = new List<object> { "spawn", "die", "deploy", "status", "skill" };

        /// <summary>迟到进入时要回放的事件：带状态的种类，加上会换敌人形态的 fx。</summary>
        public static bool KeepEarly(object e)
        {
            if (!(e is List<object> ev)) return false;
            if (ev.Count > 0 && ev[0] is string k && STATE_EV.Contains(k)) return true;
            return Interp.FxForm(ev) != null;
        }

        /// <summary>声音只收 spawn（教音频谁在场上），其余回放一次会炸出旧死亡 / 部署 / 技能音。</summary>
        public static List<object> AudioEarly(object early)
        {
            var outp = new List<object>();
            if (!(early is List<object> list)) return outp;
            foreach (var e in list)
                if (e is List<object> ev && ev.Count > 0 && ev[0] is string k && k == "spawn") outp.Add(ev);
            return outp;
        }

        // ---- standInTags.js ----------------------------------------------------------------------------------------

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsInt(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        /// <summary>自己的补位棋子：[{ uid, label, name, area, tip }]（按 hand → temp → board 的顺序）。</summary>
        public static List<object> StandInPieces(Dictionary<string, object> priv,
            Func<object, Dictionary<string, object>> getChess, Dictionary<string, object> backups)
        {
            var outp = new List<object>();
            if (priv == null || !(Get(priv, "standIns") is List<object> standIns) || standIns.Count == 0) return outp;
            var areas = new[] { "hand", "temp", "board" };
            var keys = new[] { "hand", "temp", "board" };
            for (int a = 0; a < keys.Length; a++)
            {
                if (!(Get(priv, keys[a]) is List<object> pieces)) continue;
                foreach (var pObj in pieces)
                {
                    var p = pObj as Dictionary<string, object>;
                    if (p == null || !(Get(p, "kind") is string kind && kind == "chess") || !IsInt(Get(p, "uid"))) continue;
                    var c = getChess?.Invoke(Get(p, "id"));
                    var si = UiStandIn.OwnStandIn(c, priv, backups);
                    if (si == null) continue;
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["uid"] = Get(p, "uid"),
                        ["label"] = UiStandIn.StandInLabel(si),
                        ["name"] = Get(si, "name"),
                        ["area"] = areas[a],
                        ["tip"] = UiStandIn.StandInTip(si, Get(c, "name") as string),
                    });
                }
            }
            return outp;
        }

        /// <summary>自己的自选编队棋子：[{ uid, label, name, area, diy: true }]。</summary>
        public static List<object> DiyPieces(Dictionary<string, object> priv,
            Func<object, Dictionary<string, object>> getChess, Dictionary<string, object> data)
        {
            var outp = new List<object>();
            if (priv == null || !(Get(priv, "diy") is Dictionary<string, object> diy) || diy.Count == 0) return outp;
            var areas = new[] { "hand", "temp", "board" };
            var keys = new[] { "hand", "temp", "board" };
            for (int a = 0; a < keys.Length; a++)
            {
                if (!(Get(priv, keys[a]) is List<object> pieces)) continue;
                foreach (var pObj in pieces)
                {
                    var p = pObj as Dictionary<string, object>;
                    if (p == null || !(Get(p, "kind") is string kind && kind == "chess") || !IsInt(Get(p, "uid"))) continue;
                    var rec = UiDiy.OwnDiyRecord(getChess?.Invoke(Get(p, "id")), priv, data);
                    if (rec == null) continue;
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["uid"] = Get(p, "uid"),
                        ["label"] = "自选",
                        ["name"] = Get(rec, "name"),
                        ["area"] = areas[a],
                        ["diy"] = true,
                    });
                }
            }
            return outp;
        }

        // ---- marks.js ----------------------------------------------------------------------------------------------

        /// <summary>HUD 数值的刷新间隔（毫秒）。</summary>
        public const double HUD_HZ_MS = 200;

        /// <summary>选中单位的射程格（自己的一组高亮）。</summary>
        public static readonly Dictionary<string, object> SEL_RANGE = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["group"] = "selRange", ["color"] = (double)0xff9c33, ["fill"] = 0.3, ["line"] = 0.95,
        };

        /// <summary>合并卡的精英将落到的格（自己的组，金色）。</summary>
        public static readonly Dictionary<string, object> MERGE_HL = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["group"] = "mergeTile", ["color"] = (double)0xffd45a, ["fill"] = 0.34, ["line"] = 1.0,
        };
    }
}
