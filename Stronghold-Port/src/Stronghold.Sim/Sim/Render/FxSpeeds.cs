// Stronghold.Sim / Render/FxSpeeds.cs
//
// 逐行移植自 public/js/render/fx/speeds.js：投射物视觉速度（格 / 游戏秒）。
// 浏览器从 /sim/constants.js 取 sim 真值；Node 与未加载时用 style.js PROJ 的备份值。
// C# 里 sim 常量就在隔壁，UseSimConstants() 就是浏览器那次加载的等价物。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class FxSpeeds
    {
        /// <summary>sim 的速度表（格/游戏秒），null = 未加载，用 PROJ 备份。</summary>
        static Dictionary<string, double> _sim;

        /// <summary>装入 sim 的 PROJECTILE_SPEEDS（+ boomerangReturn 视觉返回速度）。</summary>
        public static void SetSimProjectileSpeeds(IDictionary<string, double> table, double? boomerangReturn = null)
        {
            if (table == null) { _sim = null; return; }
            _sim = new Dictionary<string, double>(table, StringComparer.Ordinal);
            if (boomerangReturn.HasValue && boomerangReturn.Value > 0) _sim["boomerangReturn"] = boomerangReturn.Value;
        }

        /// <summary>清空 sim 速度（等价于浏览器里 /sim/constants.js 没加载成功）。</summary>
        public static void ClearSimProjectileSpeeds() => _sim = null;

        /// <summary>用本工程的 sim 常量建表（server/sim/constants.js PROJECTILE_SPEEDS）。</summary>
        public static void UseSimConstants()
        {
            SetSimProjectileSpeeds(new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["arrow"] = Constants.PROJECTILE_SPEEDS.arrow,
                ["bolt"] = Constants.PROJECTILE_SPEEDS.bolt,
                ["bomb"] = Constants.PROJECTILE_SPEEDS.bomb,
                ["lob"] = Constants.PROJECTILE_SPEEDS.lob,
                ["orb"] = Constants.PROJECTILE_SPEEDS.orb,
                ["drone"] = Constants.PROJECTILE_SPEEDS.drone,
                ["enemy"] = Constants.PROJECTILE_SPEEDS.enemy,
                ["boomerang"] = Constants.PROJECTILE_SPEEDS.boomerang,
                ["droneBomb"] = Constants.PROJECTILE_SPEEDS.droneBomb,
            }, Constants.BOOMERANG_RETURN_SPEED);
        }

        /// <summary>
        /// 某投射物的速度：sim 的值优先；否则 PROJ 的 speed（boomerangReturn 用 boomerang 的 back），
        /// 最后兜底 boomerang 15 / 其它 12。
        /// </summary>
        public static double ProjSpeed(string kind)
        {
            double v = double.NaN;
            if (_sim != null && kind != null && _sim.TryGetValue(kind, out var sv)) v = sv;
            if (v > 0) return v;
            if (kind == "boomerangReturn")
            {
                return Style.PROJ.TryGetValue("boomerang", out var bm) && bm.TryGetValue("back", out var backObj) && backObj is double back && back > 0
                    ? back : ProjSpeed("boomerang");
            }
            if (kind != null && Style.PROJ.TryGetValue(kind, out var p) && p.TryGetValue("speed", out var spObj)
                && spObj is double sp && sp > 0)
                return sp;
            return kind == "boomerang" ? 15 : 12;
        }
    }
}
