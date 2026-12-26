// Stronghold.Sim / Sim/Render/VfxPen.cs
//
// 逐行移植自 public/js/render/pen.js 的纯逻辑：怪潮预览的条目清洗/签名/抽稀/分区/落位（含 seeded jitter）。
// 画布绘制与 PIXI 留在渲染层。
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stronghold.Sim
{
    public static class VfxPen
    {
        public static readonly int[] PEN_RECT = { 14, 18, 7, 13 };
        public const int MAX_PREVIEW = 50;
        public const int PER_TILE = 3;

        /// <summary>1–6 个共享一格时的簇偏移（格；x = col, y = row）。</summary>
        public static readonly double[][][] CLUSTER =
        {
            new[] { new[] { 0.0, 0.0 } },
            new[] { new[] { -0.17, 0.13 }, new[] { 0.17, -0.13 } },
            new[] { new[] { -0.22, 0.16 }, new[] { 0.2, 0.18 }, new[] { -0.02, -0.2 } },
            new[] { new[] { -0.22, 0.2 }, new[] { 0.22, 0.2 }, new[] { -0.22, -0.2 }, new[] { 0.22, -0.2 } },
            new[] { new[] { -0.25, 0.22 }, new[] { 0.25, 0.22 }, new[] { 0.0, 0.0 }, new[] { -0.25, -0.22 }, new[] { 0.25, -0.22 } },
            new[] { new[] { -0.27, 0.22 }, new[] { 0.0, 0.26 }, new[] { 0.27, 0.22 }, new[] { -0.27, -0.22 }, new[] { 0.0, -0.26 }, new[] { 0.27, -0.22 } },
        };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static double Num(object v)
        {
            if (v == null) return double.NaN;
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s) return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : double.NaN;
            return double.NaN;
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        static double JsRound(double x)
        {
            var r = Math.Floor(x + 0.5);
            return r == 0 && x < 0 ? -0.0 : r;
        }

        static int JsTrunc(double x) => double.IsNaN(x) || double.IsInfinity(x) ? 0 : (int)Math.Truncate(x);

        static string Key(int r, int c) => r + "," + c;

        /// <summary>mulberry32。</summary>
        public sealed class Rng
        {
            uint _a;
            public Rng(uint seed) { _a = seed; }
            public double Next()
            {
                unchecked
                {
                    _a += 0x6d2b79f5u;
                    uint t = _a;
                    t = (uint)((t ^ (t >> 15)) * (t | 1u));
                    t ^= t + (uint)((t ^ (t >> 7)) * (t | 61u));
                    return (double)(t ^ (t >> 14)) / 4294967296.0;
                }
            }
        }

        static uint HashStr(string s)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char ch in s ?? "")
                {
                    h ^= ch;
                    h *= 16777619u;
                }
                return h;
            }
        }

        /// <summary>stage 的 pen 带（自定 enemy_place_rect 优先，否则固定的 PEN_RECT；0.4 不再分左右）。</summary>
        public static Rect PenRect(Dictionary<string, object> stage, string side = "L")
            => VfxTiles.ParsePenRect(Get(Get(stage, "config") as Dictionary<string, object>, "enemy_place_rect"))
               ?? VfxTiles.PEN_RECT;

        public sealed class Zone
        {
            public int[] Anchor;
            public List<int[]> Tiles = new List<int[]>();
        }

        public sealed class PenZonesResult
        {
            public Rect Rect;
            public Zone Lower, Upper;
            public List<Zone> Zones = new List<Zone>();
        }

        /// <summary>pen 的两个分区（下/上闸门各一），每区格子按行优先。</summary>
        public static PenZonesResult PenZones(Dictionary<string, object> stage, string side = "L")
        {
            var rect = PenRect(stage, side);
            var rows = Get(stage, "rows") as List<object>;
            var legend = Get(stage, "tiles") as Dictionary<string, object>;
            char? Glyph(int r, int c)
            {
                if (rows == null || r < 0 || r >= rows.Count || !(rows[r] is string line) || c < 0 || c >= line.Length) return null;
                return line[c];
            }
            var anchors = new List<int[]>();
            var cand = new List<int[]>();
            for (int r = rect.r0; r <= rect.r1; r++)
                for (int c = rect.c0; c <= rect.c1; c++)
                {
                    var g = Glyph(r, c);
                    var def = g.HasValue ? Get(legend, g.Value.ToString()) as Dictionary<string, object> : null;
                    if (rows != null)
                    {
                        if (def == null) continue;
                        if (Equals(Get(def, "tileKey"), "tile_start")) { anchors.Add(new[] { r, c }); continue; }
                        if (Truthy(Get(Get(def, "bb") as Dictionary<string, object>, "previewNotAlloed"))) continue;
                        var passable = Get(def, "passable");
                        if (Truthy(passable) && !Equals(passable, "ALL")) continue;
                        cand.Add(new[] { r, c });
                    }
                    else
                    {
                        // 无 stage：官方布局 ((14,7),(18,13))，锚点 (15,7)/(18,7)，行 16 不允许
                        if (c == rect.c0 && (r == rect.r0 + 1 || r == rect.r1)) { anchors.Add(new[] { r, c }); continue; }
                        if (r == rect.r0 + 2) continue;
                        cand.Add(new[] { r, c });
                    }
                }
            if (anchors.Count == 0)
            {
                anchors.Add(new[] { rect.r0 + 1, rect.c0 });
                anchors.Add(new[] { rect.r1, rect.c0 });
            }
            anchors.Sort((a, b) => a[0] != b[0] ? a[0] - b[0] : a[1] - b[1]);
            var zones = new List<Zone>();
            foreach (var a in anchors) zones.Add(new Zone { Anchor = a });
            var cells = new List<KeyValuePair<string, Zone>>();
            int Dist(int[] a, int[] t) => Math.Abs(a[0] - t[0]) + Math.Abs(a[1] - t[1]);
            Zone ZoneOf(int[] t)
            {
                Zone best = zones[0];
                int bd = int.MaxValue;
                foreach (var z in zones)
                {
                    int d = Dist(z.Anchor, t);
                    if (d < bd) { bd = d; best = z; }
                }
                return best;
            }
            foreach (var t in cand)
            {
                bool isAnchor = false;
                foreach (var a in anchors) if (a[0] == t[0] && a[1] == t[1]) { isAnchor = true; break; }
                if (isAnchor) continue;
                cells.Add(new KeyValuePair<string, Zone>(Key(t[0], t[1]), ZoneOf(t)));
            }
            foreach (var z in zones)
            {
                var tiles = new List<int[]>();
                foreach (var kv in cells)
                {
                    if (!ReferenceEquals(kv.Value, z)) continue;
                    var parts = kv.Key.Split(',');
                    tiles.Add(new[] { int.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture) });
                }
                tiles.Sort((p, q) => p[0] != q[0] ? p[0] - q[0] : p[1] - q[1]);
                z.Tiles = tiles;
            }
            return new PenZonesResult
            {
                Rect = rect, Zones = zones, Lower = zones[0], Upper = zones[zones.Count - 1],
            };
        }

        public sealed class PenEntry
        {
            public string EnemyKey, Gate;
            public int Count, I;
            public double T;
            public bool Fly, Boss, Elite;
        }

        /// <summary>m.private.nextEnemies 的清洗（按时间稳定排序）。</summary>
        public static List<PenEntry> PenEntries(object listRaw)
        {
            var outp = new List<PenEntry>();
            var list = listRaw as List<object>;
            if (list == null) return outp;
            for (int i = 0; i < list.Count; i++)
            {
                var e = Obj(list[i]);
                if (e == null || !(Get(e, "enemyKey") is string ek) || ek.Length == 0) continue;
                double cRaw = Num(Get(e, "count"));
                int count = Math.Max(1, Math.Min(200, JsTrunc(double.IsNaN(cRaw) || cRaw == 0 ? 1 : cRaw)));
                double tRaw = Num(Get(e, "t"));
                bool boss = Truthy(Get(e, "boss")) || Equals(Get(e, "tag"), "boss");
                outp.Add(new PenEntry
                {
                    EnemyKey = ek, Count = count,
                    Gate = Equals(Get(e, "gate"), "upper") ? "upper" : "lower",
                    T = Finite(tRaw) ? tRaw : 0,
                    Fly = Truthy(Get(e, "fly")),
                    Boss = boss,
                    Elite = Truthy(Get(e, "elite")) || boss || Equals(Get(e, "tag"), "boss"),
                    I = i,
                });
            }
            // JS Array.sort 稳定：t 相同按原序号
            var indexed = new List<PenEntry>(outp);
            indexed.Sort((a, b) => a.T != b.T ? a.T.CompareTo(b.T) : a.I.CompareTo(b.I));
            return indexed;
        }

        static string NumStr(double d)
        {
            if (Finite(d) && Math.Floor(d) == d && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
            return d.ToString("R", CultureInfo.InvariantCulture);
        }

        /// <summary>预览列表的签名（不变则 pen 保持原样）。</summary>
        public static string PenSignature(object listRaw)
            => string.Join("|", PenEntries(listRaw).ConvertAll(e =>
                e.EnemyKey + ":" + e.Count + ":" + e.Gate.Substring(0, 1) + ":" + NumStr(e.T) + ":"
                + (e.Fly ? 1 : 0) + (e.Elite ? 1 : 0) + (e.Boss ? 1 : 0)));

        public sealed class ThinPlan
        {
            public PenEntry Entry;
            public int N;
        }

        /// <summary>每个条目抽稀后显示几个（按生成顺序）。</summary>
        public static List<ThinPlan> ThinPreview(List<PenEntry> entries, int max = MAX_PREVIEW)
        {
            int total = 0;
            foreach (var e in entries) total += e.Count;
            double ratio = total > 0 ? Math.Min(1, (double)max / total) : 1;
            var plan = new List<ThinPlan>();
            foreach (var e in entries)
                plan.Add(new ThinPlan { Entry = e, N = e.Elite ? e.Count : Math.Max(1, (int)JsRound(e.Count * ratio)) });
            int shown = 0;
            foreach (var p in plan) shown += p.N;
            while (shown > max)
            {
                ThinPlan big = null;
                foreach (var p in plan)
                    if (!p.Entry.Elite && p.N > 1 && (big == null || p.N > big.N)) big = p;
                if (big == null) break;
                big.N--; shown--;
            }
            for (int i = plan.Count - 1; i >= 0 && shown > max; i--)
            {
                var p = plan[i];
                if (p.Entry.Elite || p.N == 0) continue;
                p.N--; shown--;
            }
            return plan.FindAll(p => p.N > 0);
        }

        public sealed class LayoutOpts
        {
            public Dictionary<string, object> stage;
            public string side;
            public int? max, perTile;
        }

        public sealed class Figure
        {
            public string Key, EnemyKey, Zone;
            public int Row, Col;
            public double X, Y, T;
            public bool Fly, Elite, Boss;
        }

        public sealed class LayoutResult
        {
            public List<Figure> Figures = new List<Figure>();
            public int Total, Shown;
            public string Sig;
        }

        /// <summary>把预览列表铺进 pen（官方算法 + 种子抖动）。</summary>
        public static LayoutResult LayoutPen(object listRaw, LayoutOpts opts = null)
        {
            opts = opts ?? new LayoutOpts();
            var entries = PenEntries(listRaw);
            string sig = PenSignature(listRaw);
            var Z = PenZones(opts.stage, opts.side == "R" ? "R" : "L");
            int max = opts.max.HasValue && opts.max.Value > 0 ? opts.max.Value : MAX_PREVIEW;
            int perTile = opts.perTile.HasValue && opts.perTile.Value > 0 ? opts.perTile.Value : PER_TILE;
            var plan = ThinPreview(entries, max);
            int shown = 0;
            foreach (var p in plan) shown += p.N;
            int total = 0;
            foreach (var e in entries) total += e.Count;
            int totalShowCnt = Math.Max(1, Math.Min(max, total));
            var rand = new Rng(HashStr(sig) is uint hs && hs != 0 ? hs : 1u);
            var load = new Dictionary<string, int>(StringComparer.Ordinal);
            int LoadOf(int[] t) => load.TryGetValue(Key(t[0], t[1]), out var v) ? v : 0;
            bool Has(int[] t) => LoadOf(t) < perTile;
            var allTiles = new List<int[]>();
            allTiles.AddRange(Z.Lower.Tiles);
            allTiles.AddRange(Z.Upper.Tiles);
            var placed = new List<(PenEntry entry, int[] tile, string zone)>();
            int kLower = 0, kUpper = 0;
            foreach (var p in plan)
            {
                var entry = p.Entry;
                string zoneName = entry.Gate == "upper" ? "upper" : "lower";
                var zone = zoneName == "upper" ? Z.Upper : Z.Lower;
                for (int j = 0; j < p.N; j++)
                {
                    int k = zoneName == "upper" ? kUpper++ : kLower++;
                    int len = zone.Tiles.Count;
                    int[] tile = null;
                    if (len > 0)
                    {
                        int jitter = rand.Next() < 0.5 ? 1 : 0;
                        double idxD = JsRound((double)k / totalShowCnt * len) - jitter;
                        int idx = Math.Max(0, Math.Min(len - 1, (int)idxD));
                        for (int d = 0; d < len && tile == null; d++)
                        {
                            var cands = d != 0 ? new[] { idx + d, idx - d } : new[] { idx };
                            foreach (var ii in cands)
                                if (ii >= 0 && ii < len && Has(zone.Tiles[ii])) { tile = zone.Tiles[ii]; break; }
                        }
                        if (tile == null)
                        {
                            double best = double.PositiveInfinity;
                            for (int ii = 0; ii < len; ii++)
                            {
                                double score = LoadOf(zone.Tiles[ii]) * len + Math.Abs(ii - idx);
                                if (score < best) { best = score; tile = zone.Tiles[ii]; }
                            }
                        }
                    }
                    if (tile == null)
                    {
                        foreach (var t in allTiles) if (Has(t)) { tile = t; break; }
                        if (tile == null && allTiles.Count > 0) tile = allTiles[0];
                        if (tile == null) tile = new[] { Z.Rect.r0, Z.Rect.c1 };
                    }
                    load[Key(tile[0], tile[1])] = LoadOf(tile) + 1;
                    placed.Add((entry, tile, zoneName));
                }
            }
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            var figures = new List<Figure>();
            for (int idx = 0; idx < placed.Count; idx++)
            {
                var (entry, tile, zoneName) = placed[idx];
                string kk = Key(tile[0], tile[1]);
                int cnt = Math.Min(CLUSTER.Length, load.TryGetValue(kk, out var lv) ? lv : 1);
                int slot = seen.TryGetValue(kk, out var sv) ? sv : 0;
                seen[kk] = slot + 1;
                var off = CLUSTER[cnt - 1][slot % cnt];
                double jx = (rand.Next() - 0.5) * 0.08, jy = (rand.Next() - 0.5) * 0.08;
                figures.Add(new Figure
                {
                    Key = idx + ":" + entry.EnemyKey, EnemyKey = entry.EnemyKey,
                    Row = tile[0], Col = tile[1],
                    X = tile[1] + off[0] + jx, Y = tile[0] + off[1] + jy,
                    Fly = entry.Fly, Elite = entry.Elite, Boss = entry.Boss, T = entry.T, Zone = zoneName,
                });
            }
            return new LayoutResult { Figures = figures, Total = total, Shown = shown, Sig = sig };
        }

        /// <summary>tile 是否在 pen 矩形内。</summary>
        public static bool InPen(double row, double col, int[] rect = null)
        {
            rect = rect ?? PEN_RECT;
            return row >= rect[0] && row <= rect[1] && col >= rect[2] && col <= rect[3];
        }
    }
}
