// Stronghold.Sim / Render/Manifold.cs
//
// 逐行移植自 public/js/render/manifold.js：流形（§36.31）的表现判定——官方 token 预置件、
// 复制体形态（按原干员站位）、以及从 atk kind 反推漏掉的复制形态（[ASSUMED]）。
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Manifold
    {
        public const string MANIFOLD = "token_10030_mlyss_wtrman";

        /// <summary>info 的 spine / defId 是否就是流形。</summary>
        public static bool IsManifold(Dictionary<string, object> info)
        {
            if (info == null) return false;
            string spine = info.TryGetValue("spine", out var sv) ? sv as string : null;
            string defId = info.TryGetValue("defId", out var dv) ? dv as string : null;
            string v = !string.IsNullOrEmpty(spine) ? spine : defId;
            return v == MANIFOLD;
        }

        /// <summary>复制事件里原干员的站位决定复制体形态：RANGED → Range，MELEE → Melee。</summary>
        public static string ManifoldCopyForm(Dictionary<string, object> rec)
        {
            if (rec == null || !rec.TryGetValue("position", out var pv)) return null;
            if (pv is string pos)
            {
                if (pos == "RANGED") return "Range";
                if (pos == "MELEE") return "Melee";
            }
            return null;
        }

        /// <summary>
        /// [ASSUMED] 从已有 atk kind 反推漏掉的复制（晚回放 / 分裂克隆没有 copy 事件）：
        /// sim 的 copyInto 近战恒用 'none'，远程恒用非空投射物。
        /// </summary>
        public static string ManifoldAttackForm(object kind)
        {
            if (kind is string k)
            {
                if (k == "none") return "Melee";
                if (k.Length > 0) return "Range";
            }
            return null;
        }
    }
}
