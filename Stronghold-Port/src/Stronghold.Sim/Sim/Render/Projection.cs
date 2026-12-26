// Stronghold.Sim / Render/Projection.cs
//
// 逐行移植自原工程 public/js/render/projection.js：战场相机（透视投影 / 反投影 / 官方取景 / 适配取景 / 拾取）。
// 世界坐标（DESIGN §3）：x = 列，y = 行（row 0 = 最下行，靠近相机），z = 以格为单位的高度。
// 相机是 three.js 风格的透视相机：针孔在目标点南侧（−y）dist 格、俯角 tilt 度，屏幕主点 (cx, cy)。
//   C = T + dist·(0, −sin tilt, cos tilt)
//   depth = (P−C)·f；screen = (cx, cy) + scale·dist·((P−C)·r, −(P−C)·u) / depth
// 纯数学，无 Unity 依赖，可与 JS 逐位对拍。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>投影结果：屏幕像素坐标、该点的每世界单位像素数、深度。</summary>
    public sealed class ProjPoint
    {
        public double x, y, s, depth;
        public ProjPoint Clone() => new ProjPoint { x = x, y = y, s = s, depth = depth };
    }

    /// <summary>projection.js 的 Camera（可变；改字段后调用 Update()）。</summary>
    public sealed class ProjCamera
    {
        public double tx = 5, ty = 10, tz = 0, tilt = 30, dist = 16, scale = 64, cx = 0, cy = 0;
        public int version;

        double _s, _c, _px, _py, _pz, _k;

        public ProjCamera(Dictionary<string, object> o = null)
        {
            o = o ?? new Dictionary<string, object>();
            tx = Projection.Fin(o, "tx", 5);
            ty = Projection.Fin(o, "ty", 10);
            tz = Projection.Fin(o, "tz", 0);
            tilt = Projection.Clamp(Projection.Fin(o, "tilt", Projection.DEFAULT_TILT), 0, 80);
            dist = Math.Max(1, Projection.Fin(o, "dist", 16));
            scale = Math.Max(1e-6, Projection.Fin(o, "scale", 64));
            cx = Projection.Fin(o, "cx", 0);
            cy = Projection.Fin(o, "cy", 0);
            Update();
        }

        /// <summary>重算派生量（相机位置、基向量）。</summary>
        public ProjCamera Update()
        {
            double t = tilt * Projection.DEG;
            _s = Math.Sin(t);
            _c = Math.Cos(t);
            _px = tx;
            _py = ty - dist * _s;
            _pz = tz + dist * _c;
            _k = scale * dist;
            version++;
            return this;
        }

        public ProjCamera Copy(ProjCamera o)
        {
            tx = o.tx; ty = o.ty; tz = o.tz; tilt = o.tilt; dist = o.dist;
            scale = o.scale; cx = o.cx; cy = o.cy;
            return Update();
        }

        public ProjCamera Clone() => new ProjCamera(Params());

        public Dictionary<string, object> Params() => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["tx"] = tx, ["ty"] = ty, ["tz"] = tz, ["tilt"] = tilt,
            ["dist"] = dist, ["scale"] = scale, ["cx"] = cx, ["cy"] = cy,
        };

        public (double x, double y, double z) Position() => (_px, _py, _pz);

        /// <summary>焦距（CSS 像素）。</summary>
        public double Focal() => _k;

        public double DepthOf(double x, double y, double z = 0)
        {
            double d = (y - _py) * _s - (z - _pz) * _c;
            return d > 0.05 ? d : 0.05;
        }

        /// <summary>投影一个世界点。</summary>
        public ProjPoint Project(double x, double y, double z = 0, ProjPoint outp = null)
        {
            var o = outp ?? new ProjPoint();
            double vx = x - _px, vy = y - _py, vz = z - _pz;
            double depth = vy * _s - vz * _c;
            if (!(depth > 0.05)) depth = 0.05;
            double up = vy * _c + vz * _s;
            double k = _k / depth;
            o.x = cx + vx * k;
            o.y = cy - up * k;
            o.s = k;
            o.depth = depth;
            return o;
        }

        public double ScaleAt(double x, double y, double z = 0) => _k / DepthOf(x, y, z);

        /// <summary>在 (x,y,z) 之上抬多高，投影正好上移 px 像素（30° 俯角下竖直高度约显示一半）。</summary>
        public double LiftFor(double x, double y, double z, double px)
        {
            double vy = y - _py, vz = z - _pz;
            double depth = vy * _s - vz * _c;
            if (!(depth > 0.05)) depth = 0.05;
            double up = vy * _c + vz * _s;
            double ratio = up / depth + px / _k;
            double den = _s + ratio * _c;
            if (!(den > 1e-6)) return px / Math.Max(1e-6, (_k / depth) * Math.Max(_s, 0.1));
            return (ratio * depth - up) / den;
        }

        /// <summary>屏幕点投回高度 z 的水平面；射线不朝前时返回 null。</summary>
        public (double x, double y)? Unproject(double sx, double sy, double z = 0)
        {
            double a = (sx - cx) / _k;
            double bb = -(sy - cy) / _k;
            double dx = a;
            double dy = _s + bb * _c;
            double dz = -_c + bb * _s;
            if (Math.Abs(dz) < 1e-6) return null;
            double t = (z - _pz) / dz;
            if (!(t > 0) || double.IsNaN(t) || double.IsInfinity(t)) return null;
            return (_px + t * dx, _py + t * dy);
        }

        public Dictionary<string, object> ThreeParams(double width, double height, Dictionary<string, object> opts = null)
            => Projection.ThreeCameraParams(this, width, height, opts);
    }

    public static class Projection
    {
        public const double DEG = Math.PI / 180;
        /// <summary>官方标准战斗相机参数。</summary>
        public static readonly double[] OFFICIAL_BASE = { 0, -4.81, -7.76 };
        public const double OFFICIAL_PITCH = 30;
        public const double OFFICIAL_FOVY = 40;
        public static readonly double[] OFFICIAL_CENTER = { 10, 9 };
        public static readonly double[] OFFICIAL_ASPECT_ADJUST = { 0, -1.4, -2.8 };

        public const double DEFAULT_TILT = OFFICIAL_PITCH;
        public const double DEFAULT_DIST = 16;

        /// <summary>configBlackBoard 的相机参数（11 张自走棋图相同；stage.config 可覆盖）。</summary>
        public static readonly Dictionary<string, string> OFFICIAL_PARAMS = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["left_prepare_camera_param"] = "(-4.67,0.3,-2.46,1)",
            ["left_shop_camera_param"] = "(-4.83,-1.75,-3.77,1)",
            ["left_battle_camera_param"] = "(-4,1.91,-0.6,1)",
            ["right_battle_camera_param"] = "(4,1.91,-0.6,1)",
            ["mid_battle_camera_param"] = "(0,0,-4.22,1)",
            ["left_boss_prepare_camera_param"] = "(-4.67,-6.68,-2.46,1)",
            ["left_boss_shop_camera_param"] = "(-4.83,-8.73,-3.77,1)",
            ["left_boss_battle_camera_param"] = "(-4,-5.54,-0.6,1)",
            ["right_boss_battle_camera_param"] = "(4,-5.54,-0.6,1)",
            ["mid_boss_battle_camera_param"] = "(0,-7.95,-4.22,1)",
            ["right_boss_prepare_camera_param"] = "(5.93,-6.68,-2.46,1)",
            ["right_boss_shop_camera_param"] = "(5.83,-8.73,-3.77,1)",
            ["enemy_camera_param"] = "(0,7.86,0.9,1)",
        };

        const double KEEP_Z_BENCH = 0.16, KEEP_Z_HIGH = 0.42;
        const double EPS = 1e-6, MIN_DEPTH = 0.05;

        /// <summary>各相机 kind 的取景矩形 / 兜底拟合参数 / 官方参数键。</summary>
        public sealed class CameraPreset
        {
            public Rect rect;
            public double margin, headroom, tilt, dist;
            public Dictionary<string, string> official, officialNoShop, half;
            public Dictionary<string, object> keep;
        }

        static Dictionary<string, string> Off(string l, string r) => new Dictionary<string, string>(StringComparer.Ordinal) { ["L"] = l, ["R"] = r };

        static Dictionary<string, object> Keep(double near, double zNear, double far, double zFar) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["near"] = near, ["zNear"] = zNear, ["far"] = far, ["zFar"] = zFar,
        };

        public static readonly Dictionary<string, CameraPreset> CAMERA_PRESETS = new Dictionary<string, CameraPreset>(StringComparer.Ordinal)
        {
            ["prep"] = new CameraPreset
            {
                rect = new Rect(7, 12, 0, 10), margin = 0.35, headroom = 1.25, tilt = 30, dist = 13,
                official = Off("left_shop_camera_param", "left_shop_camera_param"),
                officialNoShop = Off("left_prepare_camera_param", "left_prepare_camera_param"),
                keep = Keep(6.5, KEEP_Z_BENCH, 12.5, KEEP_Z_HIGH),
            },
            ["normal"] = new CameraPreset
            {
                rect = new Rect(9, 12, 0, 10), margin = 0.45, headroom = 1.35, tilt = 30, dist = 13,
                official = Off("left_battle_camera_param", "right_battle_camera_param"),
            },
            ["unite"] = new CameraPreset
            {
                rect = new Rect(9, 12, 0, 20), margin = 0.25, headroom = 1.35, tilt = 30, dist = 18,
                official = Off("mid_battle_camera_param", "mid_battle_camera_param"),
                half = Off("left_battle_camera_param", "right_battle_camera_param"),
            },
            ["boss"] = new CameraPreset
            {
                rect = new Rect(0, 5, 0, 20), margin = 0.2, headroom = 1.5, tilt = 30, dist = 18,
                official = Off("mid_boss_battle_camera_param", "mid_boss_battle_camera_param"),
                half = Off("left_boss_battle_camera_param", "right_boss_battle_camera_param"),
            },
            ["bossPrep"] = new CameraPreset
            {
                rect = new Rect(0, 5, 0, 10), margin = 0.35, headroom = 1.25, tilt = 30, dist = 13,
                official = Off("left_boss_shop_camera_param", "right_boss_shop_camera_param"),
                officialNoShop = Off("left_boss_prepare_camera_param", "right_boss_prepare_camera_param"),
                keep = Keep(-0.5, KEEP_Z_BENCH, 5.5, KEEP_Z_HIGH),
            },
            ["pen"] = new CameraPreset
            {
                rect = new Rect(14, 18, 7, 13), margin = 0.3, headroom = 1.2, tilt = 30, dist = 11,
                official = Off("enemy_camera_param", "enemy_camera_param"),
            },
        };

        public static double Fin(Dictionary<string, object> o, string k, double d)
            => o != null && o.TryGetValue(k, out var v) && v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : d;

        public static double Fin(object v, double d)
            => v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : d;

        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>JS Math.round（.5 向 +∞）。</summary>
        public static double JsRound(double v) => Math.Floor(v + 0.5);

        /// <summary>矩形归一化：取整、修正写反的上下界、夹到 rows×cols 窗口。</summary>
        public static Rect NormRect(Dictionary<string, object> rect, int rows = 19, int cols = 21)
        {
            rect = rect ?? new Dictionary<string, object>();
            int r0 = (int)JsRound(Fin(rect, "r0", 0)), r1 = (int)JsRound(Fin(rect, "r1", rows - 1));
            int c0 = (int)JsRound(Fin(rect, "c0", 0)), c1 = (int)JsRound(Fin(rect, "c1", cols - 1));
            if (r0 > r1) { int t = r0; r0 = r1; r1 = t; }
            if (c0 > c1) { int t = c0; c0 = c1; c1 = t; }
            return new Rect(
                (int)Clamp(r0, 0, rows - 1), (int)Clamp(r1, 0, rows - 1),
                (int)Clamp(c0, 0, cols - 1), (int)Clamp(c1, 0, cols - 1));
        }

        /// <summary>"(x,y,z,w)" 或 [x,y,z] → [x,y,z,w]；格式不对返回 null。</summary>
        public static double[] ParseCameraParam(object v)
        {
            if (v is List<object> list)
            {
                var a = new List<double>();
                foreach (var x in list) a.Add(ToNumber(x));
                if (a.Count < 3 || double.IsNaN(a[0]) || double.IsNaN(a[1]) || double.IsNaN(a[2])) return null;
                return new[] { a[0], a[1], a[2], a.Count > 3 && !double.IsNaN(a[3]) ? a[3] : 1.0 };
            }
            if (!(v is string s)) return null;
            var cleaned = s.Replace("(", "").Replace(")", "").Replace(" ", "");
            var parts = cleaned.Split(',');
            var nums = new List<double>();
            foreach (var p in parts) nums.Add(ToNumber(p));
            if (nums.Count < 3 || double.IsNaN(nums[0]) || double.IsNaN(nums[1]) || double.IsNaN(nums[2])) return null;
            return new[] { nums[0], nums[1], nums[2], nums.Count > 3 && !double.IsNaN(nums[3]) ? nums[3] : 1.0 };
        }

        static double ToNumber(object v)
        {
            if (v is double d) return d;
            if (v is string s) return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var x) ? x : double.NaN;
            return v == null ? 0 : double.NaN;
        }

        /// <summary>官方相机：position = OFFICIAL.base + param（窄屏再叠加 aspectAdjust），俯角 30°，竖直 FOV 40°。</summary>
        public static ProjCamera OfficialCamera(object param, double width, double height, Dictionary<string, object> opts = null)
        {
            opts = opts ?? new Dictionary<string, object>();
            var p = ParseCameraParam(param) ?? new[] { 0.0, 0.0, 0.0, 1.0 };
            double W = Math.Max(1, width > 0 ? width : 1920);
            double H = Math.Max(1, height > 0 ? height : 1080);
            double pitch = Fin(opts, "pitch", OFFICIAL_PITCH), fovY = Fin(opts, "fovY", OFFICIAL_FOVY);
            var basev = opts.TryGetValue("base", out var bv) && bv is List<object> bl && bl.Count >= 3
                ? new[] { Fin(bl[0], 0), Fin(bl[1], 0), Fin(bl[2], 0) } : OFFICIAL_BASE;
            double ratio = H / W;
            double k = Clamp((9.0 / 16 - ratio) / (9.0 / 16 - 3.0 / 4), 0, 1);
            var adj = OFFICIAL_ASPECT_ADJUST;
            double ux = p[0] + basev[0] + adj[0] * k;
            double uy = p[1] + basev[1] + adj[1] * k;
            double uz = p[2] + basev[2] + adj[2] * k;
            double cx = ux + OFFICIAL_CENTER[0], cy = uy + OFFICIAL_CENTER[1];
            double hgt = Math.Max(0.5, -uz);
            double t = Clamp(pitch, 1, 80) * DEG;
            double dist = hgt / Math.Cos(t);
            double focal = (H / 2) / Math.Tan((Clamp(fovY, 5, 150) * DEG) / 2);
            return new ProjCamera(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tx"] = cx, ["ty"] = cy + hgt * Math.Tan(t), ["tz"] = 0.0,
                ["tilt"] = pitch, ["dist"] = dist, ["scale"] = focal / dist,
                ["cx"] = W / 2, ["cy"] = H / 2,
            });
        }

        /// <summary>把 rect 装进视口的相机（margin 格留边，headroom 格给单位头顶留空间）。</summary>
        public static ProjCamera FitCamera(Rect rect, double W, double H, Dictionary<string, object> padding = null,
            Dictionary<string, object> options = null)
        {
            var opts = options ?? new Dictionary<string, object>();
            var R = NormRect(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["r0"] = (double)rect.r0, ["r1"] = (double)rect.r1, ["c0"] = (double)rect.c0, ["c1"] = (double)rect.c1,
            }, (int)Fin(opts, "rows", 19), (int)Fin(opts, "cols", 21));
            W = Math.Max(1, W);
            H = Math.Max(1, H);
            var pad = padding ?? new Dictionary<string, object>();
            double pt = Math.Max(0, Fin(pad, "top", 0)), pr = Math.Max(0, Fin(pad, "right", 0));
            double pb = Math.Max(0, Fin(pad, "bottom", 0)), pl = Math.Max(0, Fin(pad, "left", 0));
            double availW = Math.Max(16, W - pl - pr), availH = Math.Max(16, H - pt - pb);
            double margin = Math.Max(0, Fin(opts, "margin", 0.35));
            double headroom = Math.Max(0, Fin(opts, "headroom", 1.2));
            var cam = new ProjCamera(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tx"] = (R.c0 + R.c1) / 2.0, ["ty"] = (R.r0 + R.r1) / 2.0, ["tz"] = 0.0,
                ["tilt"] = Fin(opts, "tilt", DEFAULT_TILT), ["dist"] = Fin(opts, "dist", DEFAULT_DIST),
                ["scale"] = 1.0, ["cx"] = 0.0, ["cy"] = 0.0,
            });
            double x0 = R.c0 - 0.5 - margin, x1 = R.c1 + 0.5 + margin;
            double y0 = R.r0 - 0.5 - margin, y1 = R.r1 + 0.5 + margin;
            double minX = double.PositiveInfinity, maxX = double.NegativeInfinity;
            double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
            var p = new ProjPoint();
            foreach (double x in new[] { x0, x1 })
                foreach (double y in new[] { y0, y1 })
                    foreach (double z in new[] { 0.0, headroom })
                    {
                        cam.Project(x, y, z, p);
                        if (p.x < minX) minX = p.x;
                        if (p.x > maxX) maxX = p.x;
                        if (p.y < minY) minY = p.y;
                        if (p.y > maxY) maxY = p.y;
                    }
            double bw = Math.Max(EPS, maxX - minX), bh = Math.Max(EPS, maxY - minY);
            double s = Math.Min(availW / bw, availH / bh);
            double maxTile = Fin(opts, "maxTilePx", 360), minTile = Fin(opts, "minTilePx", 4);
            s = Clamp(s, minTile, maxTile);
            cam.scale = s;
            cam.cx = pl + availW / 2 - s * (minX + maxX) / 2;
            cam.cy = pt + availH / 2 - s * (minY + maxY) / 2;
            return cam.Update();
        }

        /// <summary>three.js PerspectiveCamera 等价参数（fov 竖直角度、aspect、位置/朝向、setViewOffset）。</summary>
        public static Dictionary<string, object> ThreeCameraParams(ProjCamera cam, double width, double height,
            Dictionary<string, object> opts = null)
        {
            var o = opts ?? new Dictionary<string, object>();
            double W = Math.Max(1, Fin(width, 1)), H = Math.Max(1, Fin(height, 1));
            double t = cam.tilt * DEG, s = Math.Sin(t), c = Math.Cos(t);
            double fovY = 2 * Math.Atan(H / 2 / Math.Max(EPS, cam.scale * cam.dist)) / DEG;
            var pos = new List<object> { cam.tx, cam.ty - cam.dist * s, cam.tz + cam.dist * c };
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fov"] = fovY, ["aspect"] = W / H,
                ["near"] = Math.Max(0.01, Fin(o, "near", cam.dist * 0.05)),
                ["far"] = Math.Max(1, Fin(o, "far", cam.dist + 80)),
                ["position"] = pos,
                ["up"] = new List<object> { 0.0, c, s },
                ["target"] = new List<object> { cam.tx, cam.ty, cam.tz },
                ["view"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["fullWidth"] = W, ["fullHeight"] = H,
                    ["offsetX"] = W / 2 - cam.cx, ["offsetY"] = H / 2 - cam.cy,
                    ["width"] = W, ["height"] = H,
                },
            };
        }

        public static double EaseInOutCubic(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
        public static double EaseOutCubic(double t) => t <= 0 ? 0 : t >= 1 ? 1 : 1 - Math.Pow(1 - t, 3);

        /// <summary>两相机插值（scale 取对数空间，缩放感觉线性）。</summary>
        public static ProjCamera LerpCamera(ProjCamera a, ProjCamera b, double t, ProjCamera outp = null)
        {
            var o = outp ?? new ProjCamera();
            double u = t <= 0 ? 0 : t >= 1 ? 1 : t;
            double L(double p, double q) => p + (q - p) * u;
            o.tx = L(a.tx, b.tx); o.ty = L(a.ty, b.ty); o.tz = L(a.tz, b.tz);
            o.tilt = L(a.tilt, b.tilt); o.dist = L(a.dist, b.dist);
            o.scale = Math.Exp(L(Math.Log(Math.Max(EPS, a.scale)), Math.Log(Math.Max(EPS, b.scale))));
            o.cx = L(a.cx, b.cx); o.cy = L(a.cy, b.cy);
            return o.Update();
        }

        const double HUD_TOLERANCE = 0.5;
        const double HUD_GAP = 1;

        /// <summary>让一块区域避开 HUD（必要时平移，空间不足时整体缩小）。</summary>
        public static ProjCamera ClearHud(ProjCamera cam, Dictionary<string, object> hud, Dictionary<string, object> keep,
            double W, double H)
        {
            if (cam == null || hud == null || keep == null) return cam;
            W = Math.Max(1, W);
            H = Math.Max(1, H);
            double top = Math.Max(0, Fin(hud, "top", 0)), bottom = H - Math.Max(0, Fin(hud, "bottom", 0));
            if (!(bottom - top > 16)) return cam;
            double yNear = cam.Project(cam.tx, Fin(keep, "near", 0), Fin(keep, "zNear", 0)).y;
            double yFar = cam.Project(cam.tx, Fin(keep, "far", 0), Fin(keep, "zFar", 0)).y;
            if (double.IsNaN(yNear) || double.IsNaN(yFar) || !(yNear > yFar)) return cam;
            if (yNear <= bottom + HUD_TOLERANCE && yFar >= top - HUD_TOLERANCE) return cam;
            double spare = bottom - top - (yNear - yFar);
            double gap = spare >= 0 ? Math.Min(HUD_GAP, spare / 2) : HUD_GAP;
            double lo = top + gap, hi = bottom - gap;
            double f = spare >= 0 ? 1 : (hi - lo) / (yNear - yFar);
            var o = cam.Clone();
            o.scale = cam.scale * f;
            o.cx = W / 2 + f * (cam.cx - W / 2);
            o.cy = f < 1 ? lo + f * (cam.cy - yFar) : cam.cy + Math.Min(Math.Max(0, lo - yFar), hi - yNear);
            return o.Update();
        }

        static bool SameRect(Rect a, Rect b) => a != null && b != null && a.r0 == b.r0 && a.r1 == b.r1 && a.c0 == b.c0 && a.c1 == b.c1;

        /// <summary>字段类型预设相机：官方取景（configBlackBoard）优先，竖屏 / 自定义矩形走 fitCamera。</summary>
        public static ProjCamera PresetCamera(string kind, double W, double H, Dictionary<string, object> options = null)
        {
            var opts = options ?? new Dictionary<string, object>();
            string k = kind == "hidden" ? "boss" : kind;
            if (!CAMERA_PRESETS.ContainsKey(k)) k = "normal";
            Rect rect = opts.TryGetValue("rect", out var rv) && rv is Dictionary<string, object> rd
                ? NormRect(rd) : null;
            if (k == "prep" && rect != null && rect.r1 <= 6) k = "bossPrep";
            var preset = CAMERA_PRESETS[k];
            string side = opts.TryGetValue("side", out var sv) && Convert.ToString(sv) == "R" ? "R" : "L";
            W = Math.Max(1, W);
            H = Math.Max(1, H);
            bool knownRect = rect == null || SameRect(rect, preset.rect)
                || (k == "prep" && rect.r0 >= 6 && rect.r1 <= 12 && rect.c1 <= 10)
                || (k == "normal" && rect.r0 >= 6 && rect.r1 <= 13)
                || (k == "unite" && rect.r0 >= 6 && rect.r1 <= 13)
                || (k == "boss" && rect.r1 <= 6) || k == "bossPrep" || k == "pen";
            bool fit = opts.TryGetValue("fit", out var fv) && Json.Truthy(fv);
            bool useOfficial = !fit && knownRect && W / H >= 4.0 / 3 - 1e-6;
            if (useOfficial)
            {
                bool half = opts.TryGetValue("half", out var hv) && Json.Truthy(hv);
                bool shopOff = opts.TryGetValue("shop", out var shv) && shv is bool sb && !sb;
                var table = half && preset.half != null ? preset.half
                    : shopOff && preset.officialNoShop != null ? preset.officialNoShop : preset.official;
                string key = table[side];
                Dictionary<string, object> cfg = opts.TryGetValue("config", out var cv) && cv is Dictionary<string, object> cd ? cd : null;
                object param = cfg != null && ParseCameraParam(cfg.TryGetValue(key, out var cval) ? cval : null) != null
                    ? cfg[key] : (object)OFFICIAL_PARAMS[key];
                if (opts.TryGetValue("shop", out var shopv) && Equals(shopv, "partial") && preset.officialNoShop != null)
                {
                    string closedKey = preset.officialNoShop[side];
                    var open = ParseCameraParam(param) ?? ParseCameraParam(OFFICIAL_PARAMS[key]);
                    var closed = (cfg != null && ParseCameraParam(cfg.TryGetValue(closedKey, out var ccv) ? ccv : null) != null
                        ? ParseCameraParam(cfg[closedKey]) : null) ?? ParseCameraParam(OFFICIAL_PARAMS[closedKey]);
                    if (open != null && closed != null)
                    {
                        var mid = new List<object>();
                        for (int i = 0; i < open.Length; i++) mid.Add((open[i] + closed[i]) / 2);
                        param = mid;
                    }
                }
                var cam = OfficialCamera(param, W, H, opts);
                bool hasHud = opts.TryGetValue("hud", out var hudv) && hudv is Dictionary<string, object>;
                return preset.keep != null && hasHud
                    ? ClearHud(cam, (Dictionary<string, object>)opts["hud"], preset.keep, W, H)
                    : cam;
            }
            if (rect == null)
            {
                rect = new Rect(preset.rect.r0, preset.rect.r1, preset.rect.c0, preset.rect.c1);
                if (k == "bossPrep" && side == "R")
                    rect = new Rect(rect.r0, rect.r1, 20 - preset.rect.c1, 20 - preset.rect.c0);
            }
            if (k == "prep") rect = new Rect(Math.Min(rect.r0, 7), rect.r1, rect.c0, rect.c1);
            bool halfView = opts.TryGetValue("half", out var hv2) && Json.Truthy(hv2);
            if (halfView && (k == "boss" || k == "unite"))
            {
                int mid = (int)Math.Floor((rect.c0 + rect.c1) / 2.0);
                rect = side == "R" ? new Rect(rect.r0, rect.r1, mid, rect.c1) : new Rect(rect.r0, rect.r1, rect.c0, mid);
            }
            bool wide = rect.c1 - rect.c0 >= 14;
            var baseP = wide ? preset : CAMERA_PRESETS[k == "prep" || k == "bossPrep" ? "prep" : "normal"];
            var fitOpts = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tilt"] = Fin(opts, "tilt", baseP.tilt),
                ["dist"] = Fin(opts, "dist", baseP.dist),
                ["margin"] = Fin(opts, "margin", preset.margin),
                ["headroom"] = Fin(opts, "headroom", preset.headroom),
                ["rows"] = 19.0, ["cols"] = 21.0,
            };
            if (opts.ContainsKey("maxTilePx")) fitOpts["maxTilePx"] = opts["maxTilePx"];
            if (opts.ContainsKey("minTilePx")) fitOpts["minTilePx"] = opts["minTilePx"];
            var cam2 = FitCamera(rect, W, H, null, fitOpts);
            bool hasHud2 = opts.TryGetValue("hud", out var hud2) && hud2 is Dictionary<string, object>;
            if (preset.keep != null && hasHud2)
                return ClearHud(cam2, (Dictionary<string, object>)opts["hud"], preset.keep, W, H);
            return cam2;
        }

        /// <summary>屏幕点命中哪一格（考虑高台高度：从最高平台往下试）。</summary>
        public static Dictionary<string, object> PickTile(ProjCamera cam, double sx, double sy,
            Func<int, int, double> heightAt, double[] levels = null, int rows = 19, int cols = 21)
        {
            var hs = new List<double>(levels ?? new[] { 0.0 });
            hs.Sort((a, b) => b.CompareTo(a));
            if (!hs.Contains(0)) hs.Add(0);
            foreach (double h in hs)
            {
                var hit = cam.Unproject(sx, sy, h);
                if (hit == null) continue;
                int col = (int)JsRound(hit.Value.x), row = (int)JsRound(hit.Value.y);
                if (row < 0 || row >= rows || col < 0 || col >= cols)
                {
                    if (h == 0) return null;
                    continue;
                }
                double th = heightAt != null ? Fin(heightAt(row, col), 0) : 0;
                if (h == 0 || Math.Abs(th - h) < 1e-3)
                    return new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["row"] = (double)row, ["col"] = (double)col, ["x"] = hit.Value.x, ["y"] = hit.Value.y,
                    };
            }
            return null;
        }

        /// <summary>一格顶面在屏幕上的四边形（从近左逆时针）。</summary>
        public static List<ProjPoint> TileQuad(ProjCamera cam, double row, double col, double z = 0, double inset = 0)
        {
            double a = 0.5 - inset;
            return new List<ProjPoint>
            {
                cam.Project(col - a, row - a, z),
                cam.Project(col + a, row - a, z),
                cam.Project(col + a, row + a, z),
                cam.Project(col - a, row + a, z),
            };
        }
    }
}
