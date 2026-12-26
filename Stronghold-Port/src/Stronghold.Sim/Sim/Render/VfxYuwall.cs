// Stronghold.Sim / Render/VfxYuwall.cs
//
// 逐行移植自 public/js/render/vfx/yuwall.js 的纯逻辑：余 S3 火墙控制器的识别、有限战场矩形，
// 以及逐格 root + 偏移可见片 + 端头盖帽的排布。YuWall 实例类依赖 wiring / FxLibrary 的装载回调，等那些接好后再搬。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class VfxYuWall
    {
        public const string YU_WALL_SOURCE = "yu_skill3_range_01_source";

        static string Lc(object key) => key is string s ? s.ToLowerInvariant() : null;

        /// <summary>这个 key 是不是火墙控制器（0.4 只认默认 prefab 的精确匹配，无时装变体）。</summary>
        public static bool IsYuWallSource(object key) => Lc(key) == YU_WALL_SOURCE;

        /// <summary>有限战场矩形；[ASSUMED] 当前活动战场就是官方控制器的地图。</summary>
        public static Dictionary<string, object> WallRect(Dictionary<string, object> rect)
        {
            double F(string k) => rect != null && rect.TryGetValue(k, out var v) && v is double d ? d : double.NaN;
            double r0 = F("r0"), r1 = F("r1"), c0 = F("c0"), c1 = F("c1");
            if (double.IsNaN(r0) || double.IsNaN(r1) || double.IsNaN(c0) || double.IsNaN(c1)
                || double.IsInfinity(r0) || double.IsInfinity(r1) || double.IsInfinity(c0) || double.IsInfinity(c1)) return null;
            var r = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["r0"] = Math.Max(0, Math.Ceiling(r0)),
                ["r1"] = Math.Min(18, Math.Floor(r1)),
                ["c0"] = Math.Max(0, Math.Ceiling(c0)),
                ["c1"] = Math.Min(20, Math.Floor(c1)),
            };
            return (double)r["r0"] <= (double)r["r1"] && (double)r["c0"] <= (double)r["c1"] ? r : null;
        }

        /// <summary>逐格 root 加偏移的可见片；盖帽位置跟官方邻格。</summary>
        public static List<object> YuWallLayout(Dictionary<string, object> v, Dictionary<string, object> rect,
            Dictionary<string, object> cfg, double cameraX = 10)
        {
            var pieces = new List<object>();
            var r = WallRect(rect);
            double vx = v != null && v.TryGetValue("x", out var xv) && xv is double xd ? xd : 0;
            double vy = v != null && v.TryGetValue("y", out var yv) && yv is double yd ? yd : 0;
            double x = Math.Floor(vx + 0.5), y = Math.Floor(vy + 0.5);
            if (r == null) return pieces;
            double r0 = (double)r["r0"], r1 = (double)r["r1"], c0 = (double)r["c0"], c1 = (double)r["c1"];
            if (x < c0 || x > c1 || y < r0 || y > r1) return pieces;
            string dir = v != null && v.TryGetValue("dir", out var dv) && dv is string ds && ds.Length > 0 ? ds : "RIGHT";
            bool horizontal = dir == "UP" || dir == "DOWN";
            double offset = cfg != null && cfg.TryGetValue("_offset", out var ov) && ov is double od
                            && !double.IsNaN(od) && !double.IsInfinity(od) ? od : 0;
            double dx = horizontal ? 0 : dir == "LEFT" ? -offset : offset;
            double dy = horizontal ? (dir == "DOWN" ? -offset : offset) : 0;
            string side = x + dx > cameraX ? "Right" : "Left";
            object key = Lc(Get(cfg, horizontal ? "_effectWhenHorizontal" : "_effectVerticalWhenAtWorld" + side));
            for (int i = (int)(horizontal ? c0 : r0); i <= (int)(horizontal ? c1 : r1); i++)
            {
                double cx = horizontal ? i : x, cy = horizontal ? y : i;
                pieces.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["root"] = true, ["x"] = cx, ["y"] = cy,
                });
                pieces.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = key, ["x"] = cx + dx, ["y"] = cy + dy,
                });
            }
            var ends = horizontal
                ? new[]
                {
                    new object[] { Get(cfg, "_effectEdgeWhenHorizontalLeft"), c0 - 1, y },
                    new object[] { Get(cfg, "_effectEdgeWhenHorizontalRight"), c1 + 1, y },
                }
                : new[]
                {
                    new object[] { Get(cfg, "_effectEdgeWhenVerticalWorld" + side + "Down"), x, r0 - 1 },
                    new object[] { Get(cfg, "_effectEdgeWhenVerticalWorld" + side + "Up"), x, r1 + 1 },
                };
            foreach (var e in ends)
            {
                double cx = (double)e[1], cy = (double)e[2];
                pieces.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = Lc(e[0]), ["x"] = cx + dx, ["y"] = cy + dy, ["edge"] = true,
                });
            }
            return pieces;
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;
    }

    /// <summary>YuWall 实例需要的接线面（wiring / 官方特效系统）。</summary>
    public interface IYuWallWiring
    {
        bool Active { get; }
        double Time { get; }
        bool Lite { get; }
        Dictionary<string, object> FieldRect();
        double? CamX();
        double? HeightAt(int row, int col);
        object LibDef(string key);
        bool LibHas(string key);
        IWiringHandle Spawn(string key, double x, double y, double z, Dictionary<string, object> owner,
            bool loop, bool important, object data);
    }

    /// <summary>public/js/render/vfx/yuwall.js 的 YuWall：技能持续期间的复合句柄（异步装载 + owner 移除）。</summary>
    public sealed class VfxYuWallInstance : IWiringWall
    {
        public sealed class Part
        {
            public bool Root, Edge;
            public string Key;
            public double X, Y;
            public IWiringHandle H;
        }

        readonly IYuWallWiring _w;
        readonly Dictionary<string, object> _owner;
        public string Key { get; }
        public bool Alive { get; private set; } = true;
        public bool Started { get; private set; }
        public double At { get; }
        public double Next { get; private set; }
        public Dictionary<string, object> Rect { get; }
        public List<Part> Parts { get; private set; } = new List<Part>();
        public object Data { get; private set; }
        readonly double _ox, _oy;
        readonly object _odir;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static string Lc(object k) => k is string s && s.Length > 0 ? s.ToLowerInvariant() : null;

        static string JsStr(object v) => VfxSkills.StrKey(v);

        static double JsNum(object v)
        {
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                var t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var x) ? x : double.NaN;
            }
            return double.NaN;
        }

        static double NumOr0(object v)
        {
            double n = JsNum(v);
            return double.IsNaN(n) || double.IsInfinity(n) ? 0 : n;
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static Dictionary<string, object> Fields(Dictionary<string, object> def, string name)
        {
            foreach (var nRaw in Arr(Get(def, "nodes")))
            {
                var n = Obj(nRaw);
                if (n == null) continue;
                foreach (var bRaw in Arr(Get(n, "behaviours")))
                {
                    var b = Obj(bRaw);
                    if (b == null || JsStr(Get(b, "class")) != name || Equals(Get(b, "enabled"), false)) continue;
                    return Get(b, "fields") as Dictionary<string, object>;
                }
            }
            return null;
        }

        public VfxYuWallInstance(IYuWallWiring w, Dictionary<string, object> owner)
        {
            _w = w;
            _owner = owner;
            Key = VfxYuWall.YU_WALL_SOURCE;
            At = w.Time;
            Next = At;
            _ox = JsNum(Get(owner, "x"));
            _oy = JsNum(Get(owner, "y"));
            _odir = Get(owner, "dir");
            Rect = VfxYuWall.WallRect(w.FieldRect());
            Update();
        }

        static string KeyOf(object key) => Lc(key);

        public void Update()
        {
            if (!Alive) return;
            if (!_w.Active || Truthy(Get(_owner, "destroyed")) || Equals(Get(_owner, "alive"), false)) { Stop(); return; }
            var def = _w.LibDef(Key) as Dictionary<string, object>;
            if (def == null) return;
            var source = Fields(def, "YuS3EffectBehaviour");
            var rootKey = KeyOf(Get(source, "_effectEachGrid"));
            if (rootKey == null) return;
            var rootDef = _w.LibDef(rootKey) as Dictionary<string, object>;
            if (rootDef == null) return;
            var cfg = Fields(rootDef, "YuS3EffectWithEdgeBehaviour");
            if (cfg == null || Rect == null) return;
            if (!Started)
            {
                Started = true;
                var r = Rect;
                double cameraX = _w.CamX() ?? 10;
                Data = null;
                var origin = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["x"] = _ox, ["y"] = _oy, ["dir"] = _odir,
                };
                var parts = new List<Part>();
                foreach (var pRaw in VfxYuWall.YuWallLayout(origin, r, cfg, cameraX))
                {
                    var p = Obj(pRaw);
                    bool root = Truthy(Get(p, "root"));
                    parts.Add(new Part
                    {
                        Root = root, Edge = Truthy(Get(p, "edge")),
                        Key = KeyOf(root ? rootKey : Get(p, "key")),
                        X = JsNum(Get(p, "x")), Y = JsNum(Get(p, "y")),
                    });
                }
                Parts = parts;
                Next = At + Math.Max(0, NumOr0(Get(cfg, "_edgeEffectIntervalFirstTick")));
            }
            foreach (var p in Parts)
            {
                if ((p.H != null && p.H.Alive) || (p.Edge && _w.Time < Next) || p.Key == null || !_w.LibHas(p.Key)) continue;
                var r = Rect;
                double row = Math.Max(JsNum(Get(r, "r0")), Math.Min(JsNum(Get(r, "r1")), JsRound(p.Y)));
                double col = Math.Max(JsNum(Get(r, "c0")), Math.Min(JsNum(Get(r, "c1")), JsRound(p.X)));
                double z = _w.HeightAt((int)row, (int)col) ?? 0;
                p.H = _w.Spawn(p.Key, p.X, p.Y, z, _owner, true, true, Data);
            }
            if (_w.Time >= Next) Next = _w.Time + Math.Max(0.05, NumOr0(Get(cfg, "_edgeEffectInterval")) == 0
                ? 2 : NumOr0(Get(cfg, "_edgeEffectInterval")));
        }

        static double JsRound(double x)
        {
            var r = Math.Floor(x + 0.5);
            return r == 0 && x < 0 ? -0.0 : r;
        }

        public void Stop()
        {
            Alive = false;
            foreach (var p in Parts) p.H?.Stop();
        }

        public void Kill()
        {
            Alive = false;
            foreach (var p in Parts) p.H?.Kill();
        }
    }
}
