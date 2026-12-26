// Stronghold.Sim / Render/FxZones.cs
//
// 逐行移植自 public/js/render/fx/zones.js 的**持续地面区域**部分：zoneAlpha（持续区域按重叠数量 ÷√n 变暗）、
// zone（按 key 原地更新、最多 24 个）与 _updateZones（生长曲线、脉动、尾段淡出）。
// 爆炸/闪电/飘雪等粒子类表现不在此列。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一块持续地面区域（zones.js 的 zn，去掉精灵）。</summary>
    public sealed class ZoneRec
    {
        public double x, y, z, r, tint, dur, t;
        public bool warn;
        public string key;
        public bool alive = true;
        // 输出：圆盘 / 边缘环的屏幕参数
        public double discX, discY, discSX, discSY, discA;
        public double edgeX, edgeY, edgeSX, edgeSY, edgeA;
        /// <summary>输出：这一帧的半径（格），渲染地面圆盘用。</summary>
        public double rad;
    }

    public sealed class FxZones
    {
        /// <summary>超过这个时长（实时秒）就是持续区域（炼金单元 / 场地），比短爆暗。</summary>
        public const double ZONE_PERSIST = 3;

        /// <summary>圆盘 / 边缘透明度：短区域、持续区域（未计重叠衰减）、预警。</summary>
        public static readonly Dictionary<string, double[]> ZONE_ALPHA = new Dictionary<string, double[]>
        {
            ["short"] = new[] { 0.28, 0.6 },
            ["persist"] = new[] { 0.16, 0.4 },
            ["warn"] = new[] { 0.35, 0.75 },
        };

        /// <summary>边缘环贴图：区域用细的 'shock'，预警保持宽的 'ring'（GitHub #143）。</summary>
        public static readonly Dictionary<string, string> ZONE_EDGE = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["zone"] = "shock", ["warn"] = "ring",
        };

        public readonly List<ZoneRec> Zones = new List<ZoneRec>();

        /// <summary>国度那类格子领域的填充色（在边缘色之下）与淡入淡出时长（实时秒）。</summary>
        public const double DOMAIN_FILL = 0x160b22;
        public const double DOMAIN_FADE = 0.4;
        static readonly (double dx, double dy)[] DOMAIN_CORNERS =
            { (-0.47, 0.47), (0.47, 0.47), (0.47, -0.47), (-0.47, -0.47) };

        /// <summary>`domains`：国度那类被 sim 反复重发的格子领域（按 key 原地更新，最多 120 格）。</summary>
        public sealed class DomainRec
        {
            public string key;
            public List<(double r, double c)> tiles;
            public double tint, left, t, outT;
            // 输出：每格四角（8 个数）与线/填充透明度
            public readonly List<List<double>> quads = new List<List<double>>();
            public double lineA, fillA;
        }

        public readonly List<DomainRec> Domains = new List<DomainRec>();

        /// <summary>`domainField`：同一 key 的领域原地更新（格、颜色、时长取较大者）；空 tiles 忽略。</summary>
        public void DomainField(string key, object tiles, double tint, double dur)
        {
            var list = new List<(double r, double c)>();
            if (tiles is List<object> arr)
                foreach (var raw in arr)
                {
                    if (!(raw is List<object> pair) || pair.Count < 2) continue;
                    if (!(pair[0] is double r) || !(pair[1] is double c)) continue;
                    if (double.IsNaN(r) || double.IsInfinity(r) || double.IsNaN(c) || double.IsInfinity(c)) continue;
                    list.Add((r, c));
                    if (list.Count >= 120) break;
                }
            if (list.Count == 0) return;
            string k = key ?? "@" + Domains.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var d = Domains.Find(q => q.key == k);
            if (d != null) { d.tiles = list; d.tint = tint; d.left = Math.Max(d.left, dur); return; }
            Domains.Add(new DomainRec { key = k, tiles = list, tint = tint, left = dur });
        }

        /// <summary>
        /// 推进格子领域：先按 0.4 的次序清空上一帧的绘制，再逐领域累积时间 / 递减寿命；停止重发后 DOMAIN_FADE 秒内淡出。
        /// 每格四角由 `DOMAIN_CORNERS` 投影，线色 = 领域色、填充色 = `DOMAIN_FILL`（普通混合，不是发光）。
        /// </summary>
        public void UpdateDomains(double dt, ProjCamera cam, Func<int, int, double> heightAt)
        {
            foreach (var d in Domains) d.quads.Clear();
            if (Domains.Count == 0) return;
            var keep = new List<DomainRec>();
            foreach (var d in Domains)
            {
                d.t += dt;
                d.left -= dt;
                d.outT = d.left > 0 ? 0 : d.outT + dt;
                if (d.outT >= DOMAIN_FADE) continue;
                keep.Add(d);
                double a = Math.Min(1, d.t / DOMAIN_FADE) * (1 - d.outT / DOMAIN_FADE) * (0.85 + 0.15 * DetMath.Sin(d.t * 2.4));
                d.lineA = 0.8 * a;
                d.fillA = 0.52 * a;
                foreach (var (r, c) in d.tiles)
                {
                    double z = (heightAt != null ? heightAt((int)r, (int)c) : 0) + 0.012;
                    var quad = new List<double>(8);
                    foreach (var (dx, dy) in DOMAIN_CORNERS)
                    {
                        var p = cam.Project(c + dx, r + dy, z, new ProjPoint());
                        quad.Add(p.x); quad.Add(p.y);
                    }
                    d.quads.Add(quad);
                }
            }
            Domains.Clear();
            Domains.AddRange(keep);
        }

        /// <summary>
        /// [圆盘, 边缘] 透明度。持续区域更暗，且与重叠的持续区域分享亮度 —— ÷ √n（n 个中心距离小于两者半径和的 3/4），
        /// 免得叠起来的炼金单元糊成一片白。短爆与预警保持原强度。
        /// </summary>
        public static double[] ZoneAlpha(ZoneRec zn, List<ZoneRec> zones)
        {
            if (zn.warn) return ZONE_ALPHA["warn"];
            if (!(zn.dur > ZONE_PERSIST)) return ZONE_ALPHA["short"];
            int n = 1;
            foreach (var o in zones)
            {
                if (ReferenceEquals(o, zn) || o.warn || !(o.dur > ZONE_PERSIST)) continue;
                if (FxMath.Hypot(o.x - zn.x, o.y - zn.y) < 0.75 * (o.r + zn.r)) n++;
            }
            double k = 1 / Math.Sqrt(n);
            return new[] { ZONE_ALPHA["persist"][0] * k, ZONE_ALPHA["persist"][1] * k };
        }

        /// <summary>
        /// 持续地面区域：软圆盘 + 脉动边缘环，持续 dur 实时秒（预警脉动更快）。
        /// key 非空时同 key 的现存区域原地更新（移动、改半径、从当前时刻重新计时），不再叠一层。
        /// </summary>
        public ZoneRec Zone(double x, double y, double z, double r, double tint, double dur,
            bool warn = false, string key = null)
        {
            if (key != null)
            {
                var zn = Zones.Find(q => q.key == key && q.t < q.dur);
                if (zn != null)
                {
                    zn.x = x; zn.y = y; zn.z = z; zn.r = r; zn.tint = tint; zn.dur = zn.t + dur;
                    return zn;
                }
            }
            var rec = new ZoneRec { x = x, y = y, z = z, r = r, t = 0, dur = dur, warn = warn, key = key, tint = tint };
            Zones.Add(rec);
            if (Zones.Count > 24) Zones.RemoveAt(0);
            return rec;
        }

        /// <summary>推进所有区域：生长、脉动、最后 20% 淡出；到寿命的移除。</summary>
        public void UpdateZones(double dt, ProjCamera cam)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                var zn = Zones[i];
                zn.t += dt;
                if (zn.t >= zn.dur) Zones.RemoveAt(i);
            }
            foreach (var zn in Zones)
            {
                double k = zn.t / zn.dur;
                double grow = Math.Min(1, zn.t / 0.25);
                double rad = zn.r * (0.35 + 0.65 * FxLimits.EaseOut(grow));
                zn.rad = rad;
                var p = cam.Project(zn.x, zn.y, zn.z + 0.02, new ProjPoint());
                var q = cam.Project(zn.x, zn.y + rad, zn.z + 0.02, new ProjPoint());
                double rx = p.s * rad, ry = Math.Max(1, p.y - q.y);
                double fade = k > 0.8 ? (1 - k) / 0.2 : 1;
                double pulse = zn.warn ? 0.55 + 0.45 * Math.Abs(DetMath.Sin(zn.t * 7)) : 0.8 + 0.2 * DetMath.Sin(zn.t * 3);
                var za = ZoneAlpha(zn, Zones);
                zn.discX = p.x; zn.discY = p.y;
                zn.discSX = (rx * 2) / 128; zn.discSY = (ry * 2) / 128;
                zn.discA = za[0] * fade * pulse;
                zn.edgeX = p.x; zn.edgeY = p.y;
                zn.edgeSX = (rx * 2.1) / 128; zn.edgeSY = (ry * 2.1) / 128;
                zn.edgeA = za[1] * fade * pulse;
            }
        }

        // ---- 地面地块闪烁（预警框 / 火墙） ----------------------------------------------------------------------

        /// <summary>火墙（yanyou / 盟约类）：owner 的 skill 状态一没就收掉。</summary>
        public sealed class WallRef
        {
            public bool ownerDestroyed, ownerAlive = true, ownerHasSkill;
            public string axis, dir;
        }

        /// <summary>一组地块的地面闪烁。</summary>
        public sealed class TileFlashRec
        {
            public List<(int r, int c)> tiles;
            public double tint, dur, t;
            public bool warn;
            public WallRef wall;
            // 输出：每块地的四角（8 个数）与线/填充透明度（同一组里每块相同）
            public readonly List<List<double>> quads = new List<List<double>>();
            public double lineA, fillA;
        }

        public readonly List<TileFlashRec> TileFlashes = new List<TileFlashRec>();

        /// <summary>
        /// 闪烁一组地块（预警框 / 火墙）。0.4 去掉了 `steady` 常驻底色（水地形改走 `DomainField`）：
        /// 不再按 key 原地替换，直接入列，超过 12 组丢最早的。
        /// </summary>
        public TileFlashRec TileFlash(IEnumerable<(int r, int c)> tiles, double tint, double dur,
            bool warn = false, WallRef wall = null)
        {
            if (tiles == null) return null;
            var list = new List<(int r, int c)>();
            foreach (var t in tiles) { list.Add(t); if (list.Count >= 60) break; }
            if (list.Count == 0) return null;
            var entry = new TileFlashRec
            {
                tiles = list, tint = tint, dur = Math.Max(0.2, dur), t = 0, warn = warn, wall = wall,
            };
            TileFlashes.Add(entry);
            if (TileFlashes.Count > 12) TileFlashes.RemoveAt(0);
            return entry;
        }

        /// <summary>推进地块闪烁：火墙看 owner 的 skill，普通框按寿命淡出；产出每块地的四角与透明度。</summary>
        public void UpdateTileFlashes(double dt, ProjCamera cam, Func<int, int, double> heightAt)
        {
            for (int i = TileFlashes.Count - 1; i >= 0; i--) TileFlashes[i].quads.Clear();
            for (int i = TileFlashes.Count - 1; i >= 0; i--)
            {
                var f = TileFlashes[i];
                f.t += dt;
                var wall = f.wall;
                if (wall != null && (wall.ownerDestroyed || wall.ownerAlive == false || !wall.ownerHasSkill))
                {
                    TileFlashes.RemoveAt(i);
                    continue;
                }
                if (wall == null && f.t >= f.dur)
                {
                    TileFlashes.RemoveAt(i);
                    continue;
                }
                double k = wall != null ? 0 : f.t / f.dur;
                double a = (f.warn ? 0.35 + 0.35 * Math.Abs(DetMath.Sin(f.t * 7)) : 0.55 * (1 - k)) * (k > 0.85 ? (1 - k) / 0.15 : 1);
                bool horizontal = wall != null && wall.axis == "row";
                double off = wall != null ? (wall.dir == "LEFT" || wall.dir == "DOWN" ? -0.4 : 0.4) : 0;
                double hx = wall != null ? (horizontal ? 0.5 : 0.08) : 0.46;
                double hy = wall != null ? (horizontal ? 0.08 : 0.5) : 0.46;
                f.lineA = Math.Min(1, a * 1.6);
                f.fillA = a * 0.6;
                foreach (var (r, c) in f.tiles)
                {
                    double z = (heightAt != null ? heightAt(r, c) : 0) + 0.015;
                    var quad = new List<double>(8);
                    foreach (var (dx, dy) in new[] { (-hx, hy), (hx, hy), (hx, -hy), (-hx, -hy) })
                    {
                        var p = cam.Project(c + dx + (horizontal ? 0 : off), r + dy + (horizontal ? off : 0), z, new ProjPoint());
                        quad.Add(p.x); quad.Add(p.y);
                    }
                    f.quads.Add(quad);
                }
            }
        }
    }
}
