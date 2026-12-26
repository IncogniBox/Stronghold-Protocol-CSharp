// Stronghold.Sim / Sim/Render/VfxSkillAttack.cs
//
// 逐行移植自 public/js/render/skillAttack.js：§36.31 的技能形态动画键（只读已装载的 effects index）。
using System;
using System.Collections.Generic;
using static Stronghold.Sim.VfxSkills;

namespace Stronghold.Sim
{
    public static class VfxSkillAttack
    {
        /// <summary>skillAttackMode 的入参。</summary>
        public sealed class Opts
        {
            public Dictionary<string, object> info, rec;
            public double? skillIndex;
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

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        /// <summary>技能形态下播放哪一条攻击动画键（或 null / preserve）。</summary>
        public static Dictionary<string, object> SkillAttackMode(Dictionary<string, object> index, Opts o = null)
        {
            o = o ?? new Opts();
            var info = o.info;
            var rec = o.rec;
            object charId = Get(Get(info, "diy") as Dictionary<string, object>, "charId");
            if (!Truthy(charId)) charId = Get(info, "spine");
            if (!Truthy(charId)) charId = Get(rec, "charId");
            if (!Truthy(charId) || Truthy(Get(info, "form"))) return null;
            object slot = o.skillIndex.HasValue && IsInt(o.skillIndex.Value) ? (object)o.skillIndex.Value
                : IntOf(Get(info, "skillIndex")) is int si ? (object)(double)si
                : SkillRecordOf(rec, null) is Dictionary<string, object> srec && IntOf(Get(srec, "index")) is int ri
                    ? (object)(double)ri : null;
            var unit = Get(Get(index, "units") as Dictionary<string, object>, JsStr(charId)) as Dictionary<string, object>;
            var resolved = unit != null
                ? VfxSkills.ResolveSkill(index, new ResolveOpts
                {
                    info = info, rec = rec, unitKey = JsStr(charId),
                    skillIndex = slot is double sd ? (double?)sd : null,
                })
                : null;
            bool blemishine = Equals(charId, "char_423_blemsh");
            if (!blemishine) return Truthy(Get(resolved, "skill")) ? D("preserve", true) : null;
            double slotN = slot is double s ? s : double.NaN;
            if (slotN != 1 && slotN != 2) return null;
            var skill = Get(resolved, "skill") as Dictionary<string, object>;
            if (skill != null)
            {
                var modes = Arr(Get(unit, "modes"));
                Dictionary<string, object> mode;
                if (IntOf(Get(skill, "mode")) is int mi)
                    mode = mi >= 0 && mi < modes.Count ? modes[mi] as Dictionary<string, object> : null;
                else
                    mode = modes.Find(m => Equals(Get(m as Dictionary<string, object>, "name"), "Default")) as Dictionary<string, object>;
                var animKey = Get(Get(mode, "attack") as Dictionary<string, object>, "animKey");
                if (animKey is string ks && ks.Length > 0) return D("animKey", ks);
            }
            return slotN == 1 ? D("animKey", "Attack") : null;
        }

        static bool IsInt(double d) => !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static string JsStr(object v) => StrKey(v);
    }
}
