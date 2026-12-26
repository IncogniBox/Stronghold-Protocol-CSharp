// Stronghold.Sim / ViewPlan.cs
//
// 逐行移植自 public/js/render/app/view.js 的纯部分：相机请求最终看哪块场、要建/画的 3D 区与 2D 行、
// 预览区与首领的可见性、以及"静止"与"飞行中"两套视图描述。DOM / Pixi 的 switchableBox 不在这一层。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class ViewPlan
    {
        static readonly HashSet<string> VIEW_KINDS = new HashSet<string>(StringComparer.Ordinal)
        {
            "prep", "normal", "unite", "boss", "bossPrep", "pen",
        };
        static readonly HashSet<string> PEN_VIEWS = new HashSet<string>(StringComparer.Ordinal) { "prep", "pen" };
        static readonly HashSet<string> BATTLE_VIEWS = new HashSet<string>(StringComparer.Ordinal) { "normal", "unite", "boss" };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>这个相机种类要不要画敌人预览区。</summary>
        public static bool ShowsPen(object vk) => vk is string s && PEN_VIEWS.Contains(s);

        /// <summary>相机请求最终看哪种场：`hidden` → `boss`、boss 行的 prep → `bossPrep`、不认识 → `normal`。</summary>
        public static string ViewKind(object kind, Dictionary<string, object> opts)
        {
            string k = Equals(kind, "hidden") ? "boss" : kind as string;
            if (k == null || !VIEW_KINDS.Contains(k)) k = "normal";
            object rect = Get(opts, "rect");
            if (k == "prep" && rect is Dictionary<string, object> rd)
            {
                var norm = Projection.NormRect(rd);
                if (norm.r1 <= 6) k = "bossPrep";
            }
            return k;
        }

        static List<Rect> AreaNoPen(string kind)
            => VfxBoardLayout.AreaFor(kind).Where(a => a.r1 <= 13).ToList();

        /// <summary>这种视图要建的 3D 区（预览区只属于 pen / prep 相机）。</summary>
        public static List<Rect> BoardArea(object vk)
        {
            string k = vk as string;
            if (k == "pen" || k == "prep") return VfxBoardLayout.AreaFor("normal");
            if (k == "normal")
            {
                var a = AreaNoPen("normal");
                return a.Count > 0 ? a : VfxBoardLayout.AreaFor("normal");
            }
            if (k == "unite")
            {
                var a = AreaNoPen("unite");
                return a.Count > 0 ? a : VfxBoardLayout.AreaFor("unite");
            }
            return VfxBoardLayout.AreaFor(k);
        }

        /// <summary>这种视图画哪两行带（boss 场带上方的墙）。</summary>
        public static List<object> BandFor(object kind)
        {
            bool boss = Equals(kind, "boss") || Equals(kind, "hidden") || Equals(kind, "bossPrep");
            if (boss) return RowPair(0, 13);
            bool pen = Equals(kind, "pen") || Equals(kind, "prep");
            return pen ? RowPair(6, 18) : RowPair(6, 13);
        }

        /// <summary>2D 棋盘的活动行 [r0, r1]。</summary>
        public static List<object> FieldRows(object kind)
        {
            bool boss = Equals(kind, "boss") || Equals(kind, "hidden") || Equals(kind, "bossPrep");
            if (boss) return RowPair(0, 6);
            bool pen = Equals(kind, "pen") || Equals(kind, "prep");
            return pen ? RowPair(6, 18) : RowPair(6, 13);
        }

        static List<object> RowPair(double a, double b) => new List<object> { a, b };

        /// <summary>预览区的棋子（含方块 / 行 / 门）在这个视图里画不画（飞行中按两端看）。</summary>
        public static bool PenShown(object vk, object prevVk = null)
            => ShowsPen(vk) || Equals(prevVk, "pen")
            || (Equals(prevVk, "prep") && !(vk is string s && BATTLE_VIEWS.Contains(s)));

        /// <summary>整备期的首领在这个视图里露不露（飞行中按两端看）。</summary>
        public static bool LeaderShown(object vk, object prevVk = null)
            => Equals(vk, "bossPrep") || Equals(prevVk, "bossPrep");

        static List<object> RectsOut(List<Rect> rects)
        {
            var outp = new List<object>();
            foreach (var r in rects)
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["r0"] = (double)r.r0, ["r1"] = (double)r.r1, ["c0"] = (double)r.c0, ["c1"] = (double)r.c1,
                });
            return outp;
        }

        /// <summary>相机停在某个视图上时建 / 画什么。</summary>
        public static Dictionary<string, object> RestView(object vk)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["area"] = RectsOut(BoardArea(vk)),
                ["band"] = BandFor(vk),
                ["field"] = FieldRows(vk),
                ["pen"] = ShowsPen(vk),
                ["leader"] = LeaderShown(vk),
            };

        /// <summary>相机从 `prevVk` 飞到 `vk` 时：两端的区与行都画，预览区只按 `PenShown` 说。</summary>
        public static Dictionary<string, object> FlightView(object prevVk, object vk)
        {
            bool pen = PenShown(vk, prevVk);
            var from = RestView(prevVk);
            var to = RestView(vk);
            List<object> NoPen(List<object> r) => new List<object> { r[0], Math.Min((double)r[1], 13.0) };

            var fromAreaRects = ((List<object>)from["area"]).Select(o =>
            {
                var d = (Dictionary<string, object>)o;
                return new Rect((int)(double)d["r0"], (int)(double)d["r1"], (int)(double)d["c0"], (int)(double)d["c1"]);
            }).ToList();
            if (!pen) fromAreaRects = fromAreaRects.Where(a => a.r1 <= 13).ToList();
            var toAreaRects = ((List<object>)to["area"]).Select(o =>
            {
                var d = (Dictionary<string, object>)o;
                return new Rect((int)(double)d["r0"], (int)(double)d["r1"], (int)(double)d["c0"], (int)(double)d["c1"]);
            }).ToList();

            var fb = pen ? (List<object>)from["band"] : NoPen((List<object>)from["band"]);
            var ff = pen ? (List<object>)from["field"] : NoPen((List<object>)from["field"]);
            var toBand = (List<object>)to["band"];
            var toField = (List<object>)to["field"];
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["area"] = RectsOut(VfxBoardLayout.UnionAreas(fromAreaRects, toAreaRects)),
                ["band"] = RowPair(Math.Min((double)fb[0], (double)toBand[0]), Math.Max((double)fb[1], (double)toBand[1])),
                ["field"] = RowPair(Math.Min((double)ff[0], (double)toField[0]), Math.Max((double)ff[1], (double)toField[1])),
                ["pen"] = pen,
                ["leader"] = LeaderShown(vk, prevVk),
            };
        }

        /// <summary>`?board=`（开发用）优先，其次视图选项；只认 `2d` / `3d`，其余 → `auto`。</summary>
        public static string BoardPreference(object queryValue, object opt)
        {
            object v = Json.Truthy(queryValue) ? queryValue : opt;
            return Equals(v, "2d") || Equals(v, "3d") ? (string)v : "auto";
        }
    }
}
