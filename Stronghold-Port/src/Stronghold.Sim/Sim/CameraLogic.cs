// Stronghold.Sim / Camera.cs
//
// 逐行移植自 public/js/ui/gameLogic/camera.js 的纯逻辑：准备阶段取景（普通棋盘 / boss 半场）、
// 团队绿框、商店收起 / 部署临时收起的相机决策、部署场地、棋盘 ↔ 地图格映射、队友策略 id。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    // 取名 CameraLogic 而不是 Camera：Unity 侧 using Stronghold.Sim + UnityEngine 时避免与 UnityEngine.Camera 冲突。
    public static class CameraLogic
    {
        // render/prepfield.js 的 BOSS_ROW_SHIFT / MAX_COL
        const int BOSS_ROW_SHIFT = -7;
        const int MAX_COL = 20;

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

        static Dictionary<string, object> D(params (string k, object v)[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (k, v) in kv) d[k] = v;
            return d;
        }

        static Dictionary<string, object> RectDict(Rect r)
            => D(("r0", (double)r.r0), ("r1", (double)r.r1), ("c0", (double)r.c0), ("c1", (double)r.c1));

        /// <summary>服务端给的随机配对（老服务端没有该字段时按座位推断）。</summary>
        static List<object> PrepPair(Dictionary<string, object> pub, object myId)
        {
            var alive = (Get(pub, "players") as List<object> ?? new List<object>())
                .Where(p => IsObj(p) && !Equals(Get(p as Dictionary<string, object>, "alive"), false))
                .Select(p => (Dictionary<string, object>)p)
                .ToList();
            if (!alive.Any(p => Equals(Get(p, "playerId"), myId))) return new List<object>();
            if (pub != null && pub.ContainsKey("bossPairs"))
            {
                foreach (var g in Get(pub, "bossPairs") as List<object> ?? new List<object>())
                    if (g is List<object> gl && gl.Any(x => Equals(x, myId))) return gl;
                return new List<object>();
            }
            var ids = alive
                .OrderBy(p => GameLogicShared.Int(Get(p, "seat"), 99))
                .Select(p => Get(p, "playerId"))
                .ToList();
            int i = ids.FindIndex(x => Equals(x, myId));
            if (i < 0) return new List<object>();
            int start = i - i % 2;
            return ids.Skip(start).Take(2).ToList();
        }

        /// <summary>自己准备棋盘的取景请求。</summary>
        public static Dictionary<string, object> PrepCamera(Dictionary<string, object> pub, object myId)
        {
            var normal = D(("kind", "prep"),
                ("opts", D(("rect", RectDict(Geo.NORMAL_RECT)), ("side", "L"))));
            var rv = Get(pub, "round");
            if (!IsInt(rv) || (double)rv <= 0) return normal;
            double r = (double)rv;
            bool bossRound = (Get(pub, "bossRound") is double br && br == r)
                || (Get(pub, "hiddenRound") is double hr && hr == r);
            if (!bossRound) return normal;
            var pair = PrepPair(pub, myId);
            int idx = pair.FindIndex(x => Equals(x, myId));
            if (idx < 0) return normal; // 已被淘汰 / 不在配对里：在 boss 场上没有自己的棋盘
            return D(("kind", "bossPrep"), ("opts", D(("side", idx % 2 == 1 ? "R" : "L"))));
        }

        static readonly HashSet<string> BOSS_PREP_PHASES = new HashSet<string>(StringComparer.Ordinal)
        {
            Phase.ROUND_START, Phase.SP_DRAFT, Phase.PREP,
        };

        /// <summary>团队面板上用绿框圈出的玩家（boss 回合里的自己与搭档）。</summary>
        public static HashSet<string> TeamFrameIds(Dictionary<string, object> pub, object myId)
        {
            var none = new HashSet<string>(StringComparer.Ordinal);
            if (pub == null || myId == null) return none;
            var players = (Get(pub, "players") as List<object> ?? new List<object>())
                .Where(p => IsObj(p)).Select(p => (Dictionary<string, object>)p).ToList();
            var me = players.FirstOrDefault(p => Equals(Get(p, "playerId"), myId));
            if (me == null || Equals(Get(me, "alive"), false)) return none;
            var ph = Get(pub, "phase") as string;
            if (ph == Phase.FINAL_ASSAULT || ph == Phase.HIDDEN_CORE)
            {
                foreach (var xRaw in Get(pub, "fields") as List<object> ?? new List<object>())
                {
                    if (!(xRaw is Dictionary<string, object> x)) continue;
                    var kind = Get(x, "kind");
                    if (!Equals(kind, "boss") && !Equals(kind, "hidden")) continue;
                    var fp = Get(x, "players") as List<object>;
                    if (fp != null && fp.Any(p => Equals(p, myId)))
                        return fp.Count > 1 ? new HashSet<string>(fp.OfType<string>(), StringComparer.Ordinal) : none;
                }
                return none;
            }
            var r = Get(pub, "round");
            bool bossRound = IsInt(r) && (double)r > 0
                && ((Get(pub, "bossRound") is double br && br == (double)r)
                    || (Get(pub, "hiddenRound") is double hr && hr == (double)r));
            if (!bossRound || ph == null || !BOSS_PREP_PHASES.Contains(ph)) return none;
            var pair = PrepPair(pub, myId);
            return pair.Count > 1 ? new HashSet<string>(pair.OfType<string>(), StringComparer.Ordinal) : none;
        }

        /// <summary>带商店状态（收起 = shop false）的取景请求。</summary>
        public static Dictionary<string, object> PrepCameraFor(Dictionary<string, object> pub, object myId,
            bool folded = false)
        {
            var c = PrepCamera(pub, myId);
            var src = (Dictionary<string, object>)c["opts"];
            var opts = new Dictionary<string, object>(src, StringComparer.Ordinal) { ["shop"] = !folded };
            return D(("kind", c["kind"]), ("opts", opts));
        }

        /// <summary>商店收起 / 展开这一刻需要的相机（否则 null）。</summary>
        public static Dictionary<string, object> FoldCamera(Dictionary<string, object> s)
        {
            if (s == null || !Truthy(Get(s, "ownPrep")) || Truthy(Get(s, "pen")) || Truthy(Get(s, "busy"))) return null;
            var want = PrepCameraFor(Get(s, "pub") as Dictionary<string, object>, Get(s, "myId"),
                Truthy(Get(s, "folded")));
            var cur = Get(s, "current") as Dictionary<string, object>;
            if (cur != null && Equals(cur["kind"], want["kind"]))
            {
                var curOpts = Get(cur, "opts") as Dictionary<string, object>;
                bool curShop = !Equals(Get(curOpts, "shop"), false);
                if (curShop == (bool)Get((Dictionary<string, object>)want["opts"], "shop")) return null;
            }
            return want;
        }

        /// <summary>部署交互是否临时收起商店并拉近棋盘。</summary>
        public static bool DeployFoldsShop(Dictionary<string, object> o)
        {
            if (o == null || Equals(Get(o, "enabled"), false)) return false;
            return Truthy(Get(o, "ownPrep")) && Truthy(Get(o, "editable")) && !Truthy(Get(o, "pen"))
                && (Truthy(Get(o, "drag")) || Truthy(Get(o, "facing")));
        }

        /// <summary>这一帧的部署缩放（是否归还 / 是否仍应缩放）。</summary>
        public static (bool release, bool zoomed) DeployZoomStep(bool zoomed, bool deployFold)
            => (zoomed && !deployFold, deployFold);

        /// <summary>这一帧之后部署缩放是否仍欠着。</summary>
        public static bool DeployZoomRemember(Dictionary<string, object> step, Dictionary<string, object> frame)
        {
            if (step != null && Truthy(Get(step, "zoomed"))) return true;
            return step != null && Truthy(Get(step, "release"))
                && (frame == null || Get(frame, "next") == null) && frame != null && Truthy(Get(frame, "pen"));
        }

        /// <summary>这一帧的准备相机：部署缩放优先，否则商店收起的相机。</summary>
        public static Dictionary<string, object> PrepDeployCamera(Dictionary<string, object> s)
        {
            if (s == null) return null;
            if (Truthy(Get(s, "deployFold")))
            {
                var full = PrepCameraFor(Get(s, "pub") as Dictionary<string, object>, Get(s, "myId"), true);
                var src = (Dictionary<string, object>)full["opts"];
                var opts = new Dictionary<string, object>(src, StringComparer.Ordinal)
                {
                    ["shop"] = Truthy(Get(s, "partial")) ? "partial" : (object)false,
                };
                var want = D(("kind", full["kind"]), ("opts", opts));
                var cur = Get(s, "current") as Dictionary<string, object>;
                if (cur != null && Equals(cur["kind"], want["kind"]))
                {
                    var curOpts = Get(cur, "opts") as Dictionary<string, object>;
                    if (Equals(Get(curOpts, "shop"), opts["shop"])) return null;
                }
                return want;
            }
            return FoldCamera(D(
                ("pub", Get(s, "pub")), ("myId", Get(s, "myId")), ("folded", Get(s, "folded")),
                ("ownPrep", Get(s, "ownPrep")), ("pen", Get(s, "pen")),
                ("busy", Truthy(Get(s, "busy")) && !Truthy(Get(s, "releaseDeploy"))),
                ("current", Get(s, "current"))));
        }

        /// <summary>自己棋子部署在哪个场：normal / bossL / bossR。</summary>
        public static string DeployFieldOf(Dictionary<string, object> pub, object myId)
        {
            var cam = PrepCamera(pub, myId);
            var opts = (Dictionary<string, object>)cam["opts"];
            if (Equals(cam["kind"], "bossPrep"))
                return Equals(Get(opts, "side"), "R") ? "bossR" : "bossL";
            return "normal";
        }

        /// <summary>棋盘格 → 地图格（server fieldTile）。</summary>
        public static int[] FieldTile(string field, int r, int c)
        {
            if (field != "bossL" && field != "bossR") return new[] { r, c };
            return new[] { r + BOSS_ROW_SHIFT, field == "bossR" ? MAX_COL - c : c };
        }

        /// <summary>地图格 → 棋盘格（server boardTileOf）。</summary>
        public static int[] BoardTileOf(string field, int r, int c)
        {
            if (field != "bossL" && field != "bossR") return new[] { r, c };
            return new[] { r - BOSS_ROW_SHIFT, field == "bossR" ? MAX_COL - c : c };
        }

        /// <summary>玩家选中的策略 id（m.public.players[].bandId）。</summary>
        public static string OwnerBandId(Dictionary<string, object> pub, object ownerId)
        {
            foreach (var x in Get(pub, "players") as List<object> ?? new List<object>())
            {
                if (!(x is Dictionary<string, object> p) || !Equals(Get(p, "playerId"), ownerId)) continue;
                return Get(p, "bandId") is string b && b.Length > 0 ? b : null;
            }
            return null;
        }
    }
}
