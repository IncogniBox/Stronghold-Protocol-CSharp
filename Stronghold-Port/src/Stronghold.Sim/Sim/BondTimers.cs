// Stronghold.Sim / BondTimers.cs
//
// 逐行移植自上游 0.4 `server/sim/content/bonds/timers.js` 的 `bondTimerView`（只读 HUD 元数据）：
// 选中干员的盟约计时行（层数 + 下一次到期，向上取整到 0.1 秒）。纯逻辑：单位的盟约 buff / mem 与
// 窗口时长由调用方给出；战斗层 `Battle.BondTimerView` 只做适配。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class BondTimers
    {
        /// <summary>`BOND_TIMERS` 的一项（shared/bondTimers.js）。</summary>
        public sealed class Def
        {
            public string id, buffKey, start, bondId, effect, duration;
        }

        public static readonly Def[] DEFS =
        {
            new Def { id = "sargon", buffKey = "bond:sargon" },
            new Def { id = "siracusaAspd", buffKey = "bond:siracusa" },
            new Def { id = "siracusaStealth", buffKey = "bond:siracusa:stealth" },
            new Def
            {
                id = "siracusaAfter", start = "siraStealthEnd", bondId = "siracusaShip",
                effect = "act2autochess_bond_eff_siracusa", duration = "end_duration",
            },
        };

        /// <summary>
        /// `bondTimerView(u, time)`：`[{ id, count, remaining }]`，按 `DEFS` 顺序；不是己方已部署单位时为空。
        /// `durationOf` 只在窗口项（`d.start`）用到，返回 `bondRecord(...).buffParams[d.duration]`。
        /// </summary>
        public static List<object> View(bool alive, bool deployed, bool hidden, string side,
            IEnumerable<(string key, double timeLeft)> buffs, Func<string, double?> memOf,
            double time, Func<Def, double> durationOf)
        {
            var rows = new List<object>();
            if (!alive || !deployed || hidden || side != "ally") return rows;
            foreach (var d in DEFS)
            {
                double count = 0, remaining = double.PositiveInfinity;
                if (d.buffKey != null)
                {
                    foreach (var b in buffs ?? Array.Empty<(string, double)>())
                    {
                        if (b.key != d.buffKey) continue;
                        if (double.IsNaN(b.timeLeft) || double.IsInfinity(b.timeLeft) || b.timeLeft <= 1e-9) continue;
                        count++;
                        remaining = Math.Min(remaining, b.timeLeft);
                    }
                }
                else if (d.start != null)
                {
                    double? start = memOf != null ? memOf(d.start) : null;
                    if (!start.HasValue || double.IsNaN(start.Value) || double.IsInfinity(start.Value)) continue;
                    double duration = durationOf != null ? durationOf(d) : 0;
                    remaining = start.Value + duration - time;
                    if (remaining > 1e-9) count = 1;
                }
                if (count > 0 && !double.IsNaN(remaining) && !double.IsInfinity(remaining))
                    rows.Add(KitShared.M(
                        "id", d.id, "count", count,
                        "remaining", Math.Ceiling((remaining - 1e-9) * 10) / 10));
            }
            return rows;
        }
    }
}
