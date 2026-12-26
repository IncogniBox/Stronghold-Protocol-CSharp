// Stronghold.Sim / UiEnemies.cs
//
// 逐行移植自 public/js/ui/gameLogic/enemies.js：敌人分组、阵营类型、预览 pen。
// （pen 的排布算法本身在 render/pen.js → VfxPen。）
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static class UiEnemies
    {
        static readonly Dictionary<string, int> TAG_ORDER = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["boss"] = 0, ["bounty"] = 1, ["escort"] = 2,
        };

        static readonly Dictionary<string, int> RANK_ORDER = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["BOSS"] = 0, ["ELITE"] = 1, ["NORMAL"] = 2,
        };

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => GameLogicShared.IsObj(v);

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>下一回合敌人的预览行：按 (enemyKey, tag) 合并，boss → bounty → elite → normal → 数量排序。</summary>
        public static List<object> GroupEnemies(List<object> list, Func<string, Dictionary<string, object>> getEnemy = null)
        {
            var map = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var eRaw in list ?? new List<object>())
            {
                var e = eRaw as Dictionary<string, object>;
                if (e == null || !(Get(e, "enemyKey") is string ek)) continue;
                string tag = Get(e, "tag") is string ts ? ts : null;
                var k = ek + "|" + (tag ?? "null");
                if (!map.TryGetValue(k, out var cur))
                {
                    cur = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["enemyKey"] = ek, ["tag"] = tag, ["count"] = 0.0,
                    };
                    map[k] = cur;
                    order.Add(k);
                }
                var cRaw = Get(e, "count");
                double add = cRaw is double cd && Finite(cd) && cd > 0 ? cd : 1;
                cur["count"] = (double)cur["count"] + add;
            }
            var rows = order.Select(k => map[k]).Select(row =>
            {
                var ek = (string)row["enemyKey"];
                var en = getEnemy != null ? getEnemy(ek) : null;
                object acTypes;
                if (Get(en, "acTypes") is List<object> ats) acTypes = ats;
                else if (Truthy(Get(en, "acType")))
                    acTypes = new List<object> { Get(en, "acType") };
                else acTypes = new List<object>();
                var motion = Get(Get(en, "stats") as Dictionary<string, object>, "motion");
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemyKey"] = ek,
                    ["tag"] = row["tag"],
                    ["count"] = row["count"],
                    ["name"] = Truthy(Get(en, "name")) ? Get(en, "name") : ek,
                    ["rank"] = Truthy(Get(en, "rank")) ? Get(en, "rank") : "NORMAL",
                    ["acTypes"] = acTypes,
                    ["fly"] = Equals(motion, "FLY") || Truthy(Get(en, "isFlyEnemy")),
                };
            }).ToList();
            rows.Sort((a, b) =>
            {
                int Order(Dictionary<string, object> r, string key, Dictionary<string, int> tbl)
                    => r[key] is string s && tbl.TryGetValue(s, out var v) ? v : 9;
                int d = Order(a, "tag", TAG_ORDER) - Order(b, "tag", TAG_ORDER);
                if (d != 0) return d;
                d = Order(a, "rank", RANK_ORDER) - Order(b, "rank", RANK_ORDER);
                if (d != 0) return d;
                d = ((double)b["count"]).CompareTo((double)a["count"]);
                if (d != 0) return d;
                return string.CompareOrdinal((string)a["enemyKey"], (string)b["enemyKey"]) < 0 ? -1 : 1;
            });
            return rows.Cast<object>().ToList();
        }

        /// <summary>官方 pen 的兜底常量（行 14–18 × 列 7–13，行 16 空；下闸门 14–15、上闸门 17–18）。</summary>
        public static readonly Dictionary<string, object> PEN = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["r0"] = 14.0, ["r1"] = 18.0, ["c0"] = 7.0, ["c1"] = 13.0,
            ["emptyRow"] = 16.0, ["cap"] = 50.0,
            ["anchors"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["lower"] = new List<object> { 15.0, 7.0 },
                ["upper"] = new List<object> { 18.0, 7.0 },
            },
        };

        /// <summary>某闸门的分区格子（行优先，去掉闸门自己的起点格）：固定 pen 矩形，不受 stage 影响（0.4 无 opts）。</summary>
        public static List<object> PenZoneTiles(string gate)
        {
            var outp = new List<object>();
            bool lower = !Equals(gate, "upper");
            var anchors = (Dictionary<string, object>)PEN["anchors"];
            var mine = (List<object>)(lower ? anchors["lower"] : anchors["upper"]);
            int r0 = (int)(double)PEN["r0"], r1 = (int)(double)PEN["r1"];
            int c0 = (int)(double)PEN["c0"], c1 = (int)(double)PEN["c1"];
            var rows = lower ? new[] { r0, r0 + 1 } : new[] { r1 - 1, r1 };
            foreach (var r in rows)
                for (int c = c0; c <= c1; c++)
                    if (!(r == (double)mine[0] && c == (double)mine[1]))
                        outp.Add(new List<object> { (double)r, (double)c });
            return outp;
        }

        /// <summary>预览模型的 pen 排布（与渲染引擎同一套 layoutPen）。</summary>
        public static List<object> PenPlacement(List<object> entries, Dictionary<string, object> opts = null)
        {
            double capRaw = Get(opts, "cap") is double cd ? cd : double.NaN;
            int max = Finite(capRaw) && Math.Floor(capRaw) == capRaw && capRaw > 0 ? (int)capRaw : (int)(double)PEN["cap"];
            var layout = VfxPen.LayoutPen(entries ?? new List<object>(), new VfxPen.LayoutOpts
            {
                stage = Get(opts, "stage") as Dictionary<string, object>,
                max = max,
                side = Equals(Get(opts, "side"), "R") ? "R" : "L",
            });
            var perTile = new Dictionary<string, int>(StringComparer.Ordinal);
            var outp = new List<object>();
            for (int k = 0; k < layout.Figures.Count; k++)
            {
                var f = layout.Figures[k];
                var key = f.Row + "," + f.Col;
                int slot = perTile.TryGetValue(key, out var s) ? s : 0;
                perTile[key] = slot + 1;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemyKey"] = f.EnemyKey,
                    ["gate"] = Equals(f.Zone, "upper") ? "upper" : "lower",
                    ["row"] = (double)f.Row,
                    ["col"] = (double)f.Col,
                    ["slot"] = (double)slot,
                    ["fly"] = f.Fly,
                    ["elite"] = f.Elite,
                    ["boss"] = f.Boss,
                    ["k"] = (double)k,
                });
            }
            return outp;
        }

        /// <summary>预览 pen 里被点中的敌 key（战斗单位不算）。</summary>
        public static string PreviewEnemyKey(object e)
        {
            if (!IsObj(e)) return null;
            var ed = e as Dictionary<string, object>;
            if (Get(ed, "enemyKey") is string ek && ek.Length > 0) return ek;
            var u = Get(ed, "unit") as Dictionary<string, object>;
            if (u == null || !(Truthy(Get(ed, "preview")) || Truthy(Get(u, "preview")))) return null;
            if (!Equals(Get(u, "side"), "enemy") && !Equals(Get(u, "kind"), "enemy")) return null;
            object k = Get(u, "enemyKey") is string uk && uk.Length > 0 ? (object)uk : Get(u, "defId");
            return k is string ks && ks.Length > 0 ? ks : null;
        }

        /// <summary>m.public.factions（字符串或对象）归一成类型 id。</summary>
        public static List<object> FactionTypes(List<object> factions)
        {
            var outp = new List<object>();
            foreach (var f in factions ?? new List<object>())
            {
                object t;
                if (f is string fs) t = fs;
                else if (IsObj(f))
                {
                    var fd = f as Dictionary<string, object>;
                    t = Truthy(Get(fd, "type")) ? Get(fd, "type")
                        : Truthy(Get(fd, "id")) ? Get(fd, "id")
                        : Truthy(Get(fd, "key")) ? Get(fd, "key") : null;
                }
                else t = null;
                if (t is string ts && ts.Length > 0 && !outp.Any(x => Equals(x, ts))) outp.Add(ts);
            }
            return outp;
        }
    }
}
