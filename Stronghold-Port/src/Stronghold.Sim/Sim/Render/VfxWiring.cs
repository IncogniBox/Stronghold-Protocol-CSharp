// Stronghold.Sim / Render/VfxWiring.cs
//
// 逐行移植自 public/js/render/vfx/wiring.js 的可独立测试部分：常量、狼群 buff 判据、确定性种子、
// 攻击/能力的挑选（pickAttacks，index v2/v3 的 select 语义）与技能模式的分身匹配（modeVariant）。
// FxWiring 本体（事件 → 特效）依赖 view / 时装 / 骨骼挂点等表现层数据，等那些模块移植后再接。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>一次 'atk' 的目标类型（wiring.js 的 kind）。</summary>
    public struct PickKind
    {
        public bool heal, ranged, blocked;
    }

    public static class VfxWiring
    {
        /// <summary>一次性以外的 cast 效果没有结束事件时最长多久（战斗秒）。</summary>
        public const double CAST_LOOP_S = 0.6;

        /// <summary>没有飞行效果（计时类）的投射物，最多为它放在目标上的效果等多久（战斗秒）。</summary>
        public const double TIMER_HIT_MAX = 1.5;

        /// <summary>连锁的闪电线在两个目标之间显示多久（战斗秒）[ASSUMED]。</summary>
        public const double CHAIN_LINE_S = 0.2;

        /// <summary>狼群的 buff 判据（键 → (left,max) 判定）。</summary>
        public const string WOLF_DAMAGE = "vigil_wolf_t_1_enhance[damage]";
        public const string WOLF_TRIGGER = "vigil_wolf_t_1_enhance[trigger_override]";

        static readonly Regex PARALLEL = new Regex("Parallel", RegexOptions.CultureInvariant);
        static readonly Regex RANDOM = new Regex("Random", RegexOptions.CultureInvariant);
        static readonly Regex FUNNEL = new Regex("Funnel", RegexOptions.CultureInvariant);
        static readonly Regex BLOCKED_NODE = new Regex(@"(?:^|/)Blocked[A-Z]\w*$", RegexOptions.CultureInvariant);
        static readonly Regex MODE_VARIANT = new Regex(@"^(.*?)(?:\[(down|d|up|u|lr)\]|\((down|d|up|u|lr)\))$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex HEAL_RE = new Regex("Heal", RegexOptions.CultureInvariant);
        static readonly Regex ATTACK_RE = new Regex("Attack", RegexOptions.CultureInvariant);
        static readonly Regex RANGED_RE = new Regex("Ranged", RegexOptions.CultureInvariant);

        /// <summary>狼群视图是否持有某个 buff（它的 wolves [left, max]）；其它 buff / 视图一律 false。</summary>
        public static bool WolfHolds(object v, string buffKey)
        {
            bool IsDamage = buffKey == WOLF_DAMAGE, IsTrigger = buffKey == WOLF_TRIGGER;
            if (!IsDamage && !IsTrigger) return false;
            if (!(v is Dictionary<string, object> d) || !d.TryGetValue("wolves", out var w) || !(w is List<object> arr) || arr.Count < 2)
                return false;
            double ToNum(object x) => JsNumber(x);
            double left = ToNum(arr[0]), max = ToNum(arr[1]);
            if (double.IsNaN(left) || double.IsInfinity(left) || double.IsNaN(max) || double.IsInfinity(max)) return false;
            return IsDamage ? left >= 2 : left >= 2 && left >= max;
        }

        /// <summary>单位 id 与其攻击次数决定的 32 位种子（分组/子能力的随机挑选可重放）。</summary>
        public static uint SeedOf(object id, double n)
        {
            uint h = 2166136261u;
            string s = id == null ? "" : Convert.ToString(id, CultureInfo.InvariantCulture) ?? "";
            for (int i = 0; i < s.Length; i++)
            {
                int cp = char.ConvertToUtf32(s, i);
                char unit = cp > 0xFFFF
                    ? (char)(0xD800 + ((cp - 0x10000) >> 10))
                    : (char)cp;
                if (cp > 0xFFFF) i++;
                h = unchecked((h ^ unit) * 16777619u);
            }
            h = unchecked((h ^ (uint)ToInt32(n)) * 2654435761u);
            return unchecked(h ^ (h >> 15));
        }

        static int ToInt32(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            double t = Math.Truncate(d);
            t %= 4294967296.0;
            if (t < 0) t += 4294967296.0;
            if (t >= 2147483648.0) t -= 4294967296.0;
            return (int)t;
        }

        static string Cls(Dictionary<string, object> a) => a != null && a.TryGetValue("class", out var c) ? c as string ?? "" : "";

        static bool FitsAttack(string ability, PickKind kind)
        {
            if (ability == null) return false;
            if (kind.heal) return HEAL_RE.IsMatch(ability);
            if (HEAL_RE.IsMatch(ability) || !ATTACK_RE.IsMatch(ability)) return false;
            return kind.ranged ? RANGED_RE.IsMatch(ability) : !RANGED_RE.IsMatch(ability);
        }

        /// <summary>一个能力（或装着它的组）是不是 sim 这次做出的那种攻击。</summary>
        static bool AbilityFits(Dictionary<string, object> a, PickKind kind, int depth = 0)
        {
            if (a == null || depth > 4) return false;
            if (a.TryGetValue("abilities", out var abs) && abs is List<object> subs && subs.Count > 0 && !FUNNEL.IsMatch(Cls(a)))
                return subs.Any(x => AbilityFits(x as Dictionary<string, object>, kind, depth + 1));
            return FitsAttack(Cls(a), kind);
        }

        static string NodeOf(Dictionary<string, object> a)
            => a != null && a.TryGetValue("node", out var n) ? n as string ?? "" : "";

        static double Num(object v) => v is double d ? d : double.NaN;

        /// <summary>一次 'atk' 会播的能力（index v2/v3）：组的选择方式按 select 或 class 决定。</summary>
        public static List<Dictionary<string, object>> PickAttacks(Dictionary<string, object> a, PickKind kind,
            uint seed = 0, int depth = 0, int nth = 0, Dictionary<object, int> mem = null)
        {
            var outp = new List<Dictionary<string, object>>();
            if (a == null) return outp;
            var subs = a.TryGetValue("abilities", out var abs) && abs is List<object> l
                ? l.Where(x => x is Dictionary<string, object>).Cast<Dictionary<string, object>>().ToList()
                : new List<Dictionary<string, object>>();
            if (subs.Count == 0 || FUNNEL.IsMatch(Cls(a)) || depth > 4) { outp.Add(a); return outp; }
            var sel = a.TryGetValue("select", out var s) ? s as Dictionary<string, object> : null;
            string method = sel != null && sel.TryGetValue("method", out var mv) && mv is string ms ? ms
                : PARALLEL.IsMatch(Cls(a)) ? "parallel" : RANDOM.IsMatch(Cls(a)) ? "random" : "first";
            List<Dictionary<string, object>> Next(Dictionary<string, object> x)
                => PickAttacks(x, kind, seed >> 3, depth + 1, nth, mem);
            int SelIndex(string key, int count)
            {
                if (sel == null || !sel.TryGetValue(key, out var v) || !(v is double d) || Math.Floor(d) != d || d < 0 || d >= count)
                    return -1;
                return (int)d;
            }
            if (method == "parallel" || method == "sequence")
            {
                int mi = SelIndex("main", subs.Count);
                var main = mi >= 0 ? subs[mi] : null;
                outp.Add(a);
                if (main != null)
                {
                    outp.AddRange(Next(main));
                    foreach (var x in subs.Where(x => !ReferenceEquals(x, main)).ToList()) outp.AddRange(Next(x));
                }
                else
                    foreach (var x in subs) outp.AddRange(Next(x));
                return outp;
            }
            int bi = SelIndex("burst", subs.Count);
            var burst = bi >= 0 ? subs[bi] : null;
            var cand = burst != null && subs.Count > 1 ? subs.Where(x => !ReferenceEquals(x, burst)).ToList() : subs;
            var fit = cand.Where(x => AbilityFits(x, kind)).ToList();
            var held = fit.Where(x => BLOCKED_NODE.IsMatch(NodeOf(x))).ToList();
            var free = fit.Where(x => !BLOCKED_NODE.IsMatch(NodeOf(x))).ToList();
            var pick = kind.blocked && held.Count > 0 ? held : free.Count > 0 ? free : fit;
            var pool = pick.Count > 0 ? pick : cand;
            int i = 0;
            if (method == "random")
            {
                i = (int)(seed % (uint)pool.Count);
                bool diff = sel != null && sel.TryGetValue("diffFromLast", out var dv) && Truthy(dv);
                if (diff && mem != null && pool.Count > 1)
                {
                    if (mem.TryGetValue(a, out var last) && last == i)
                        i = (int)((i + 1 + (int)((seed >> 7) % (uint)(pool.Count - 1))) % pool.Count);
                    mem[a] = i;
                }
            }
            else if (method == "loop" || method == "sequential") i = nth % pool.Count;
            outp.Add(a);
            outp.AddRange(Next(pool[i]));
            return outp;
        }

        /// <summary>技能模式 name 在 facing 下的分身（[Down]/[D]/(D)/(U)/(LR)），没有则 null。</summary>
        public static Dictionary<string, object> ModeVariant(List<object> modes, string name, string facing, bool variantsOnly = false)
        {
            var want = facing == "DOWN" ? new[] { "down", "d" } : facing == "UP" ? new[] { "up", "u" } : new[] { "lr" };
            Dictionary<string, object> plain = null, fit = null, other = null;
            foreach (var mRaw in modes ?? new List<object>())
            {
                var m = mRaw as Dictionary<string, object>;
                if (m == null) continue;
                bool hasAttack = Truthy(Get(m, "attack")) || Truthy(Get(m, "combat"));
                if (!hasAttack) continue;
                if (Get(m, "name") is string mn && mn == name) { plain = m; continue; }
                var g = MODE_VARIANT.Match(Convert.ToString(Get(m, "name") ?? "", CultureInfo.InvariantCulture));
                if (!g.Success || g.Groups[1].Value != name) continue;
                string face = (g.Groups[2].Success ? g.Groups[2].Value : g.Groups[3].Value).ToLowerInvariant();
                if (want.Contains(face)) { if (fit == null) fit = m; }
                else if (other == null) other = m;
            }
            if (fit != null) return fit;
            if (variantsOnly) return plain != null ? null : other;
            return plain;
        }

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        /// <summary>JS 的 Number(v)：数字原样，布尔 0/1，字符串按数字解析（空串 0），其它 NaN。</summary>
        static double JsNumber(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                string t = s.Trim();
                if (t.Length == 0) return 0;
                if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) return parsed;
                return double.NaN;
            }
            if (v == null) return 0;
            return double.NaN;
        }
    }
}
