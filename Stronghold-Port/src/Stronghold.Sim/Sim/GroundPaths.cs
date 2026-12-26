// Stronghold.Sim / GroundPaths.cs
//
// 逐行移植自原工程 server/sim/groundPaths.js（DATA §12 / DESIGN §34.5）：
//   computeGroundPaths（用真实 Grid 预计算地面路径：无装置 / 有装置两套；官方 12 对固定端点 + 插件波次的可走路线）
//   computeDeployTiles（由插件原始舞台推导部署格：近战 / 高台 / 被装置改变的格）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class GroundPaths
    {
        static readonly Cell[][] PAIRS =
        {
            new[] { new Cell(9, 10), new Cell(9, 2) }, new[] { new Cell(12, 10), new Cell(9, 2) },
            new[] { new Cell(9, 18), new Cell(9, 2) }, new[] { new Cell(12, 18), new Cell(9, 2) },
            new[] { new Cell(2, 10), new Cell(2, 2) }, new[] { new Cell(5, 10), new Cell(2, 2) },
            new[] { new Cell(2, 10), new Cell(1, 3) }, new[] { new Cell(5, 10), new Cell(1, 3) },
            new[] { new Cell(2, 10), new Cell(2, 18) }, new[] { new Cell(5, 10), new Cell(2, 18) },
            new[] { new Cell(2, 10), new Cell(1, 17) }, new[] { new Cell(5, 10), new Cell(1, 17) },
        };

        static readonly HashSet<string> OBSTACLE_ROLES = new HashSet<string>(StringComparer.Ordinal)
        { "crate", "platform", "mound" };

        static object G(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>`{ ...stage, legend: stage.tiles ?? stage.legend }`（Grid 读 legend 键）。</summary>
        static Dictionary<string, object> WithLegend(Dictionary<string, object> stage)
        {
            var outp = new Dictionary<string, object>(stage ?? new Dictionary<string, object>(), StringComparer.Ordinal);
            outp["legend"] = G(stage, "tiles") ?? G(stage, "legend");
            return outp;
        }

        static List<Cell> ToCells(object v)
        {
            if (!(v is List<object> l) || l.Count < 2) return null;
            return new List<Cell> { new Cell((int)KitShared.Num(l[0]), (int)KitShared.Num(l[1])) };
        }

        /// <summary>地面路径表（无装置 / 有装置）。额外 WALK 路线可来自插件波次，官方那 12 对的顺序不变。</summary>
        public static (Dictionary<string, List<Cell>> paths, Dictionary<string, List<Cell>> withDevices) Compute(
            Dictionary<string, object> stage, IEnumerable<Dictionary<string, object>> routes = null)
        {
            var normalized = WithLegend(stage);
            var empty = new Grid(normalized, 0, 18, 0, 20);
            var blocked = new Grid(normalized, 0, 18, 0, 20);
            if (G(stage, "devices") is List<object> devices)
                foreach (var o in devices)
                    if (o is Dictionary<string, object> d && Json.Truthy(G(d, "active")) && G(d, "pos") is List<object> pos && pos.Count >= 2)
                    {
                        string role = G(d, "role") as string;
                        if (role == null || !OBSTACLE_ROLES.Contains(role)) continue;
                        blocked.SetObstacle((int)KitShared.Num(pos[0]), (int)KitShared.Num(pos[1]), true,
                            role == "crate" ? "crate" : "block");
                    }

            var paths = new Dictionary<string, List<Cell>>(StringComparer.Ordinal);
            var withDevices = new Dictionary<string, List<Cell>>(StringComparer.Ordinal);
            var pairs = new List<Cell[]>(PAIRS);
            if (routes != null)
                foreach (var r in routes)
                {
                    string motion = G(r, "motion") as string;
                    if (motion == "FLY" || motion == "E_NUM") continue;
                    var a = ToCells(G(r, "start"));
                    var b = ToCells(G(r, "end"));
                    if (a == null || b == null) continue;
                    pairs.Add(new[] { a[0], b[0] });
                }

            foreach (var pair in pairs)
            {
                var a = pair[0];
                var b = pair[1];
                if (!empty.GroundPassable(a.r, a.c) || !empty.GroundPassable(b.r, b.c)) continue;
                string key = a.r + "," + a.c + "->" + b.r + "," + b.c;
                var p = empty.FindPath(a.r, a.c, b.r, b.c);
                var q = blocked.FindPath(a.r, a.c, b.r, b.c);
                if (p != null) paths[key] = p;
                if (q != null) withDevices[key] = q;
            }
            return (paths, withDevices);
        }

        /// <summary>由插件原始舞台推导部署格（官方构建保留自己的部署元数据）。</summary>
        public static Dictionary<string, object> ComputeDeployTiles(Dictionary<string, object> stage)
        {
            var grid = new Grid(WithLegend(stage), 0, 18, 0, 20);
            var devices = new Dictionary<string, string>(StringComparer.Ordinal);
            if (G(stage, "devices") is List<object> rawDevices)
                foreach (var o in rawDevices)
                    if (o is Dictionary<string, object> d && Json.Truthy(G(d, "active")) && G(d, "pos") is List<object> pos
                        && pos.Count >= 2 && G(d, "role") is string role && OBSTACLE_ROLES.Contains(role))
                        devices[(int)KitShared.Num(pos[0]) + "," + (int)KitShared.Num(pos[1])] = role;

            object Region(int r0, int r1, int c0, int c1)
            {
                var melee = new List<object>();
                var rangedOnly = new List<object>();
                var changed = new List<object>();
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                    {
                        var tile = grid.Tile(r, c);
                        var p = KitShared.L((double)r, (double)c);
                        if (devices.TryGetValue(r + "," + c, out var role))
                        {
                            if (tile.build != "NONE") changed.Add(p);
                            if (role == "platform") rangedOnly.Add(p);
                            continue;
                        }
                        if (tile.height == "LOW" && (tile.build == "ALL" || tile.build == "MELEE")) melee.Add(p);
                        else if (tile.build == "RANGED"
                                 || (tile.height == "HIGH" && tile.build == "ALL" && tile.key != "tile_achand")) rangedOnly.Add(p);
                    }
                return KitShared.M("melee", melee, "rangedOnly", rangedOnly, "changedByDevices", changed);
            }

            return KitShared.M(
                "normal", Region(9, 12, 2, 10),
                "bossLeft", Region(1, 5, 2, 10),
                "bossRight", Region(1, 5, 10, 18));
        }
    }
}
