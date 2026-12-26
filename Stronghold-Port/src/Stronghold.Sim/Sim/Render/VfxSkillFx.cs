// Stronghold.Sim / Render/VfxSkillFx.cs
//
// public/js/render/vfx/skillfx.js 里可独立搬的部分：castPhase、formMode、uniq、later、fitsAttack、pickGroup
// 与常量。SkillFx 本体（技能计划播放器）依赖 wiring，后续推进。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using static Stronghold.Sim.VfxSkills;

namespace Stronghold.Sim
{
    public static class VfxSkillFx
    {
        /// <summary>一次单段施放里被 hold 的行持续多久。</summary>
        public const double SKILL_CAST_S = 0.6;

        /// <summary>技能结束后 kit fx 仍算它的窗口。</summary>
        public const double COVER_AFTER_S = 1;

        /// <summary>光环 buff 在最后一次 tick 之后还留多久。</summary>
        public const double AURA_HOLD_S = 1.25;

        /// <summary>释放后忽略旧能量读数的窗口。</summary>
        public const double RELEASE_GUARD_S = 0.35;

        /// <summary>fx 落在单位身上的半径（格）。</summary>
        public const double ON_UNIT = 0.75;

        /// <summary>敌人技能窗口比开始多留的时间（快照动画可结束它）。</summary>
        public const double ENEMY_GRACE = 0.3;

        /// <summary>施放闪光类 procedural 原型（官方起手/循环可代表它们）。</summary>
        public static readonly HashSet<string> FLASH = new HashSet<string>(StringComparer.Ordinal)
        {
            "blast", "buff", "wave", "pillar", "strike", "element", "shield", "heal", "healAoe", "sp", "generic",
        };

        /// <summary>跟着施放开始的事件（ON_ATTACHED / ON_CAST_START）；其余在命中。</summary>
        static readonly HashSet<double> CAST_START = new HashSet<double> { 0, 2 };

        /// <summary>一行施放效果的时相：'start'（随施放）或 'strike'（命中）。</summary>
        public static string CastPhase(Dictionary<string, object> e)
        {
            if (e != null && e.TryGetValue("startEvent", out var se) && se != null)
            {
                var num = VfxSkills.EventNum(se);
                return num.HasValue && CAST_START.Contains(num.Value) ? "start" : "strike";
            }
            if (e != null && e.TryGetValue("event", out var ev) && Truthy(ev))
                return ev is string s && s == "ON_ABILITY_START" ? "start" : "strike";
            return "start";
        }

        /// <summary>sim 形态 → index 模式名（formMode）。</summary>
        public static string FormMode(Dictionary<string, object> unit, object formRaw, Dictionary<string, object> map = null)
        {
            if (!(formRaw is string form) || form.Length == 0) return null;
            var modes = Get(unit, "modes") as List<object> ?? new List<object>();
            if (map != null && map.TryGetValue(form, out var mapped) && mapped is string ms
                && modes.Any(m => Equals(Get(Obj(m), "name"), ms))) return ms;
            var f = form.ToLowerInvariant();
            var hit = modes.Select(Obj).FirstOrDefault(m =>
                Get(m, "name") is string nm && nm.ToLowerInvariant() == f);
            if (hit == null && f == "form2")
                hit = modes.Select(Obj).FirstOrDefault(m => Equals(Get(m, "name"), "Reborn"));
            return hit != null ? Get(hit, "name") as string : null;
        }

        /// <summary>每个 key 只留第一次出现的条目（uniq）。</summary>
        public static List<object> Uniq(List<object> list)
        {
            if (list == null || list.Count < 2) return list ?? new List<object>();
            var seen = new HashSet<object>();
            var outp = new List<object>();
            foreach (var e in list)
            {
                var k = Get(Obj(e), "key");
                if (!seen.Add(k)) continue;
                outp.Add(e);
            }
            return outp;
        }

        /// <summary>在效果时钟上延后 s 秒跑 fn（later）。</summary>
        public static void Later(List<TalentFxTimer> timers, double now, double s, Action fn)
            => timers.Add(new TalentFxTimer { At = now + Math.Max(0, s), Fn = fn });

        /// <summary>攻击能力的类是否就是 sim 做的那种攻击（fitsAttack）。</summary>
        public static bool FitsAttack(object ability, bool heal = false, bool ranged = false)
        {
            if (!(ability is string a)) return false;
            if (heal) return Regex.IsMatch(a, "Heal", RegexOptions.CultureInvariant);
            if (Regex.IsMatch(a, "Heal", RegexOptions.CultureInvariant)
                || !Regex.IsMatch(a, "Attack", RegexOptions.CultureInvariant)) return false;
            return ranged
                ? Regex.IsMatch(a, "Ranged", RegexOptions.CultureInvariant)
                : !Regex.IsMatch(a, "Ranged", RegexOptions.CultureInvariant);
        }

        static uint ToUint32(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            d = Math.Truncate(d) % 4294967296.0;
            if (d < 0) d += 4294967296.0;
            return (uint)d;
        }

        /// <summary>seed 与命中序号的 32 位混合（mix）。</summary>
        public static uint Mix(double seed, int k)
        {
            uint s = ToUint32(seed);
            int inner = unchecked((int)((uint)(k + 1) * 2654435761u));
            int x = unchecked((int)(s ^ (uint)inner));
            int h = unchecked(x * (int)2246822519u);
            uint u = unchecked((uint)h);
            return unchecked(u ^ (u >> 13));
        }

        /// <summary>一次施放在同一个目标上的第 k 次命中播的组（pickGroup）。</summary>
        public static List<object> PickGroup(List<object> groups, object kRaw, Dictionary<string, object> opts = null,
            double seed = 0)
        {
            int n = groups?.Count ?? 0;
            int k = IntOf(kRaw) ?? 0;
            if (n == 0 || (Truthy(Get(opts, "once")) && k > 0)) return new List<object>();
            int idx;
            if (Truthy(Get(opts, "random"))) idx = (int)(Mix(seed, k) % (uint)n);
            else if (Truthy(Get(opts, "loop"))) idx = k % n;
            else idx = Math.Min(k, n - 1);
            if (idx < 0 || idx >= n) return new List<object>();
            return groups[idx] as List<object> ?? new List<object>();
        }

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static string JsStr(object v) => StrKey(v);
    }
}
