// Stronghold.Sim / Sweep.cs
//
// 逐行移植自 public/js/screens/sweep.js 的纯逻辑：敌人属性的字母评级、图鉴敌人清单（按图鉴编号去重排序）、
// 一个首领的敌人 key（本体 + 各模板护卫，去重保序）。
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class Sweep
    {
        static readonly Regex ENEMY_NUM = new Regex("enemy_([0-9]+)", RegexOptions.CultureInvariant);

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>
        /// 一项属性的字母评级（0.4：`factions.json` 的 `handbookLevels` 驱动，十档 E…SS，每档是
        /// `[min, max)` 的区间，`interval` 也在同一张表里）；没有该项 / 不是有限数 / 不在任何一档 → `—`。
        /// </summary>
        public static string EnemyGrade(object key, object v, List<object> levels)
        {
            if (!(key is string name) || v == null) return "—";
            double n = TestDock.JsNumber(v);
            if (double.IsNaN(n) || double.IsInfinity(n)) return "—";
            if (levels == null) return "—";
            foreach (var raw in levels)
            {
                if (!(raw is Dictionary<string, object> l)) continue;
                if (!(Get(l, name) is List<object> band) || band.Count == 0) continue;
                if (!(band[0] is double lo)) continue;
                double? hi = band.Count > 1 && band[1] is double h ? h : (double?)null;
                if (n >= lo && (hi == null || n < hi)) return Get(l, "level") as string;
            }
            return "—";
        }

        static double NumOfKey(object key)
        {
            string s = key == null ? "" : DataUtils.JsString(key);
            var m = ENEMY_NUM.Match(s);
            return m.Success && double.TryParse(m.Groups[1].Value, out var n) ? n : 1e9;
        }

        /// <summary>图鉴的敌人：非召唤专属、一个图鉴编号只留一条（隐藏变体与本体同号），按编号再按 key 排序。</summary>
        public static List<object> CodexEnemies(object list)
        {
            var arr = list as List<object> ?? new List<object>();
            var indexed = new List<(object item, int idx)>();
            for (int i = 0; i < arr.Count; i++) indexed.Add((arr[i], i));
            indexed.Sort((a, b) =>
            {
                var da = a.item as Dictionary<string, object>;
                var db = b.item as Dictionary<string, object>;
                object ka = Get(da, "key"), kb = Get(db, "key");
                int c = NumOfKey(ka).CompareTo(NumOfKey(kb));
                if (c != 0) return c;
                c = string.CompareOrdinal(Json.Truthy(ka) ? DataUtils.JsString(ka) : "undefined",
                    Json.Truthy(kb) ? DataUtils.JsString(kb) : "undefined");
                return c != 0 ? c : a.idx - b.idx;
            });
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (item, _) in indexed)
            {
                if (!(item is Dictionary<string, object> e)) continue;
                if (!(Get(e, "key") is string key)) continue;
                if (Json.Truthy(Get(e, "tokenOnly"))) continue;
                object hi = Get(e, "handbookIndex");
                string id = Json.Truthy(hi) ? DataUtils.JsString(hi) + "|" + DataUtils.JsString(Get(e, "name")) : key;
                if (!seen.Add(id)) continue;
                outp.Add(e);
            }
            return outp;
        }

        /// <summary>一个首领的敌人 key：本体在前，然后每个模板的全部护卫；去重、丢掉空值、保持先见顺序。</summary>
        public static List<object> BossEnemyKeys(Dictionary<string, object> boss)
        {
            var keys = new List<object> { Get(boss, "enemyKey") };
            if (Get(boss, "escortsByTemplate") is Dictionary<string, object> escorts)
                foreach (var kv in escorts)
                    if (kv.Value is List<object> list)
                        foreach (var e in list)
                            keys.Add(Get(e as Dictionary<string, object>, "key"));
            var outp = new List<object>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var k in keys)
                if (k is string s && s.Length > 0 && seen.Add(s)) outp.Add(s);
            return outp;
        }
    }
}
