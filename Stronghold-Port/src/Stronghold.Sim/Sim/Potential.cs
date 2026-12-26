// Stronghold.Sim / Potential.cs
//
// 逐行移植自原工程 shared/potential.js（潜能 1–6 的数据降档 + 练度倍率 + 自持有判定）。
// 数据是 JSON 对象图（Dictionary<string,object> / List<object> / double / string / bool / null）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Potential
    {
        public const int POTENTIAL_MIN = 1;
        public const int POTENTIAL_MAX = 6;
        public const int POTENTIAL_DEFAULT = 6;
        public const int FULL_RANK = POTENTIAL_MAX - 1;

        public static readonly string[] CULTIVATE_EFFECTS =
            { "aceffect_char_1", "aceffect_char_2", "aceffect_char_3", "aceffect_char_4" };
        public const int CULTIVATE_MAX = 3;
        public const int CULTIVATE_DEFAULT = CULTIVATE_MAX;

        public static bool IsPotential(double v) => v == Math.Floor(v) && v >= POTENTIAL_MIN && v <= POTENTIAL_MAX;
        public static bool IsCultivate(double v) => v == Math.Floor(v) && v >= 0 && v <= CULTIVATE_MAX;
        public static int RankOf(double? potential)
            => potential.HasValue && IsPotential(potential.Value) ? (int)potential.Value - 1 : FULL_RANK;

        static bool IsObj(object v) => v is Dictionary<string, object>;
        static bool Own(IDictionary<string, object> o, string k) => o != null && o.ContainsKey(k);
        static object Get(IDictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out var v) ? v : null;

        /// <summary>一条天赋在数据 rank 下的形态：沿 potBelow 链下移，直到 rank ≥ potMin；去掉链字段。</summary>
        public static object TalentAtRank(object t, int rank)
        {
            var td = t as Dictionary<string, object>;
            if (td == null || !(Own(td, "potMin") || Own(td, "potBelow"))) return t;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in td)
                if (kv.Key != "potMin" && kv.Key != "potBelow") outp[kv.Key] = kv.Value;
            object x = t;
            while (true)
            {
                var xd = x as Dictionary<string, object>;
                if (xd == null) break;
                int potMin = Get(xd, "potMin") is double pm && pm == Math.Floor(pm) ? (int)pm : 0;
                if (!(Get(xd, "potBelow") is Dictionary<string, object> below) || !(rank < potMin)) break;
                x = below;
                foreach (var kv in below)
                    if (kv.Key != "potMin" && kv.Key != "potBelow") outp[kv.Key] = kv.Value;
            }
            return outp;
        }

        /// <summary>天赋列表在数据 rank 下的形态。</summary>
        public static object TalentsAtRank(object list, int rank)
        {
            if (!(list is List<object> arr)) return list;
            var outp = new List<object>(arr.Count);
            foreach (var t in arr) outp.Add(TalentAtRank(t, rank));
            return outp;
        }

        /// <summary>把 potDown 里 FULL_RANK−1 … rank 的叶子覆盖到副本上（写时复制；丢掉 potDown）。</summary>
        static Dictionary<string, object> ApplyPotDown(Dictionary<string, object> obj, int rank)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in obj) if (kv.Key != "potDown") outp[kv.Key] = kv.Value;
            if (!(Get(obj, "potDown") is Dictionary<string, object> down)) return outp;

            var copied = new HashSet<object> { outp };
            for (int r = FULL_RANK - 1; r >= rank; r--)
            {
                if (!(Get(down, r.ToString(System.Globalization.CultureInfo.InvariantCulture)) is Dictionary<string, object> step)) continue;
                foreach (var kv in step)
                {
                    string path = kv.Key;
                    object value = kv.Value;
                    var keys = path.Split('.');

                    object cur = outp;
                    bool dead = false;
                    for (int i = 0; i < keys.Length - 1; i++)
                    {
                        bool isArr = cur is List<object>;
                        object next;
                        if (cur is List<object> list)
                        {
                            int idx = int.Parse(keys[i], System.Globalization.CultureInfo.InvariantCulture);
                            next = idx >= 0 && idx < list.Count ? list[idx] : null;
                        }
                        else if (cur is Dictionary<string, object> dict)
                        {
                            next = Get(dict, keys[i]);
                        }
                        else { dead = true; break; }

                        if (next == null || !(next is Dictionary<string, object> || next is List<object>)) { dead = true; break; }

                        object copy;
                        if (cur is List<object> pl)
                        {
                            int idx = int.Parse(keys[i], System.Globalization.CultureInfo.InvariantCulture);
                            if (!copied.Contains(next))
                            {
                                copy = new List<object>((List<object>)next);
                                pl[idx] = copy;
                                copied.Add(copy);
                            }
                            else copy = pl[idx];
                        }
                        else
                        {
                            var pd = (Dictionary<string, object>)cur;
                            if (!copied.Contains(next))
                            {
                                var nc = new Dictionary<string, object>((Dictionary<string, object>)next, StringComparer.Ordinal);
                                pd[keys[i]] = nc;
                                copied.Add(nc);
                                copy = nc;
                            }
                            else copy = pd[keys[i]];
                        }
                        cur = copy;
                    }
                    if (dead || cur == null) continue;

                    string last = keys[keys.Length - 1];
                    if (cur is List<object> al)
                    {
                        int idx = int.Parse(last, System.Globalization.CultureInfo.InvariantCulture);
                        if (idx >= 0 && idx < al.Count) al[idx] = value;
                    }
                    else if (cur is Dictionary<string, object> ad) ad[last] = value;
                }
            }
            return outp;
        }

        /// <summary>记录 / 备份形态 / token 变体在数据 rank 下的形态（降档 + 所有天赋列表按 rank 解析）。</summary>
        public static Dictionary<string, object> AtRank(Dictionary<string, object> obj, int rank)
        {
            if (obj == null || !(rank >= 0 && rank < FULL_RANK)) return obj;
            var outp = ApplyPotDown(obj, rank);
            foreach (var k in new[] { "talents", "talentsBase" })
                if (outp.TryGetValue(k, out var tv) && tv is List<object>) outp[k] = TalentsAtRank(tv, rank);

            if (outp.TryGetValue("modules", out var mv) && mv is List<object> mods)
            {
                var nl = new List<object>(mods.Count);
                foreach (var m in mods)
                {
                    var md = m as Dictionary<string, object>;
                    if (md != null && Get(md, "talentChanges") is List<object>)
                    {
                        var nm = new Dictionary<string, object>(md, StringComparer.Ordinal);
                        nm["talentChanges"] = TalentsAtRank(Get(md, "talentChanges"), rank);
                        nl.Add(nm);
                    }
                    else nl.Add(m);
                }
                outp["modules"] = nl;
            }
            if (Get(outp, "byModule") is Dictionary<string, object> bm)
            {
                var nb = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in bm)
                {
                    var md = kv.Value as Dictionary<string, object>;
                    if (md != null && Get(md, "talents") is List<object>)
                    {
                        var nm = new Dictionary<string, object>(md, StringComparer.Ordinal);
                        nm["talents"] = TalentsAtRank(Get(md, "talents"), rank);
                        nb[kv.Key] = nm;
                    }
                    else nb[kv.Key] = kv.Value;
                }
                outp["byModule"] = nb;
            }
            return outp;
        }

        /// <summary>记录在 given potential（1–6；其它 = 满潜，原样返回）。</summary>
        public static Dictionary<string, object> AtPotential(Dictionary<string, object> rec, double? potential)
        {
            if (potential.HasValue && IsPotential(potential.Value) && potential.Value < POTENTIAL_MAX)
                return AtRank(rec, (int)potential.Value - 1);
            return rec;
        }

        /// <summary>记录 / 形态 / 变体是否在满潜以下有变化（potDown 或带链的天赋列表）。</summary>
        public static bool HasPotentialData(object obj)
        {
            var o = obj as Dictionary<string, object>;
            if (o == null) return false;
            if (Get(o, "potDown") is Dictionary<string, object> pd && pd.Count > 0) return true;
            bool chained(object list)
            {
                if (!(list is List<object> arr)) return false;
                foreach (var t in arr)
                    if (t is Dictionary<string, object> td && Get(td, "potBelow") is Dictionary<string, object>) return true;
                return false;
            }
            if (chained(Get(o, "talents")) || chained(Get(o, "talentsBase"))) return true;
            if (Get(o, "modules") is List<object> mods)
                foreach (var m in mods)
                    if (m is Dictionary<string, object> md && chained(Get(md, "talentChanges"))) return true;
            if (Get(o, "byModule") is Dictionary<string, object> bm)
                foreach (var kv in bm)
                    if (kv.Value is Dictionary<string, object> md && chained(Get(md, "talents"))) return true;
            return false;
        }

        /// <summary>去掉潜能注解（potDown / potMin / potBelow）的深拷贝。</summary>
        public static object StripPotential(object v)
        {
            if (v is List<object> arr)
            {
                var nl = new List<object>(arr.Count);
                foreach (var x in arr) nl.Add(StripPotential(x));
                return nl;
            }
            if (!(v is Dictionary<string, object> o)) return v;
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in o)
                if (kv.Key != "potDown" && kv.Key != "potMin" && kv.Key != "potBelow") outp[kv.Key] = StripPotential(kv.Value);
            return outp;
        }

        // ---- 练度 ----

        /// <summary>effectId → 记录（原实现接受 effects.json 对象或查找函数）。</summary>
        public static (double atk, double def, double hp)? CultivateMul(Func<string, object> effects, double cultivate)
        {
            if (!IsCultivate(cultivate)) return null;
            string id = CULTIVATE_EFFECTS[(int)cultivate];
            var rec = effects != null ? effects(id) as Dictionary<string, object> : null;
            if (rec == null || !(Get(rec, "buffs") is List<object> buffs)) return null;
            Dictionary<string, object> buff = null;
            foreach (var b in buffs)
                if (b is Dictionary<string, object> bd && Json.Str(Get(bd, "key")) == "char_attribute_mul") { buff = bd; break; }
            if (buff == null) return null;
            var bb = Get(buff, "bb") as Dictionary<string, object> ?? new Dictionary<string, object>();
            double M(string k)
            {
                var v = Get(bb, k);
                return v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d > 0 ? d : 1;
            }
            return (M("atk"), M("def"), M("max_hp"));
        }

        /// <summary>把练度倍率乘到 ATK / DEF / maxHp 上（统计面板 / 局内数值）。</summary>
        public static Dictionary<string, object> CultivatedStats(Dictionary<string, object> stats, (double atk, double def, double hp)? mul)
        {
            if (stats == null || !mul.HasValue) return stats;
            var outp = new Dictionary<string, object>(stats, StringComparer.Ordinal);
            if (outp.TryGetValue("atk", out var a) && a is double ad) outp["atk"] = ad * mul.Value.atk;
            if (outp.TryGetValue("def", out var d) && d is double dd) outp["def"] = dd * mul.Value.def;
            if (outp.TryGetValue("maxHp", out var h) && h is double hd) outp["maxHp"] = hd * mul.Value.hp;
            return outp;
        }

        /// <summary>玩家这件棋子实际战斗的潜能 / 练度；补位或自选原型返回 null。</summary>
        public static (double potential, double cultivate)? CultivationOf(Dictionary<string, object> rec, object ops)
        {
            if (rec == null || Json.Truthy(Get(rec, "standInFor")) || Json.Truthy(Get(rec, "diyProto"))) return null;
            if (!(Get(rec, "charId") is string cid) || cid.Length == 0) return null;
            var opsD = ops as Dictionary<string, object>;
            var e = opsD != null && opsD.TryGetValue(cid, out var ev) ? ev as Dictionary<string, object> : null;
            double potential = e != null && Get(e, "potential") is double p && IsPotential(p) ? p : POTENTIAL_DEFAULT;
            double cultivate = e != null && Get(e, "cultivate") is double c && IsCultivate(c) ? c : CULTIVATE_DEFAULT;
            return (potential, cultivate);
        }
    }
}
