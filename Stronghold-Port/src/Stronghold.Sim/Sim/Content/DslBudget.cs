// Stronghold.Sim / Content/DslBudget.cs
//
// 逐行移植自原工程 server/sim/content/dsl/budget.js（每场每插件的动作预算）。
// 计数的是动作节点的执行次数（一个节点扇出到 N 个单位也算 1 次）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class DslBudget
    {
        public const double DEFAULT_BUDGET = 8000;

        sealed class Slot
        {
            public double used;
            public double limit = DEFAULT_BUDGET;
            public bool disabled;
            public bool reported;
            public List<Sched> timers = new List<Sched>();
        }

        static Dictionary<string, Slot> Slots(Battle b)
            => ContentSupport.BattleStore(b, "dsl:budget", () => new Dictionary<string, Slot>(StringComparer.Ordinal))
                as Dictionary<string, Slot>;

        static Slot SlotOf(Battle b, string pluginId, double limit)
        {
            var m = Slots(b);
            if (!m.TryGetValue(pluginId, out var s))
            {
                s = new Slot { limit = limit > 0 ? limit : DEFAULT_BUDGET };
                m[pluginId] = s;
            }
            else if (limit > 0 && s.used == 0 && !s.disabled)
            {
                // trackTimer 在安装 every 天赋时就开槽，早于任何写明 spec.budget 的动作
                s.limit = limit;
            }
            return s;
        }

        static void StripBuffs(Battle b, string pluginId)
        {
            string tag = "plugin:" + pluginId;
            foreach (var u in (b.units ?? new List<Unit>()).ToList())
            {
                if (u?.buffs == null) continue;
                for (int k = u.buffs.Count - 1; k >= 0; k--)
                {
                    var bf = u.buffs[k];
                    if (bf != null && bf.tags != null && bf.tags.Contains(tag)) b.RemoveBuff(u, bf);
                }
            }
        }

        static void Cutoff(Battle b, Unit unit, string pluginId, Slot s)
        {
            if (s.disabled) return;
            s.disabled = true;
            foreach (var t in s.timers)
            {
                try { t.cancelled = true; } catch { /* 计时器已结束 */ }
            }
            s.timers.Clear();
            try { StripBuffs(b, pluginId); } catch { /* 单位已离场 */ }
            if (s.reported) return;
            s.reported = true;
            var err = new Exception("action budget " + s.limit + " exceeded");
            b.HandlerError("plugin:" + pluginId, unit, err);
        }

        /// <summary>预留一次动作执行；已停用或会超限时返回 false（调用方不得执行该动作）。</summary>
        public static bool Charge(Battle b, Unit unit, string pluginId, double limit)
        {
            if (b == null) return false;
            var s = SlotOf(b, pluginId, limit);
            if (s.disabled) return false;
            if (s.used >= s.limit)
            {
                Cutoff(b, unit, pluginId, s);
                return false;
            }
            s.used += 1;
            return true;
        }

        /// <summary>记住一个 every / after 句柄，停用时取消。</summary>
        public static void TrackTimer(Battle b, string pluginId, Sched sched, double limit)
        {
            if (b == null || sched == null) return;
            var s = SlotOf(b, pluginId, limit);
            if (s.disabled)
            {
                try { sched.cancelled = true; } catch { /* ignore */ }
                return;
            }
            s.timers.Add(sched);
        }

        public static double Used(Battle b, string pluginId)
        {
            var m = Slots(b);
            return m != null && m.TryGetValue(pluginId, out var s) ? s.used : 0;
        }

        public static bool Disabled(Battle b, string pluginId)
        {
            var m = Slots(b);
            return m != null && m.TryGetValue(pluginId, out var s) && s.disabled;
        }
    }

    public static class DslBounds
    {
        static readonly Dictionary<string, string> MOD_BB = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["atkPct"] = "atk", ["atkFlat"] = "atk", ["defPct"] = "def", ["defFlat"] = "def",
            ["maxHpPct"] = "max_hp", ["maxHpFlat"] = "max_hp", ["hpFlat"] = "max_hp",
            ["resPct"] = "magic_resistance", ["resFlat"] = "magic_resistance",
            ["aspd"] = "attack_speed", ["attackSpeed"] = "attack_speed",
        };

        struct Bound { public string kind; public string key; }

        static readonly Dictionary<string, Bound> SKILL_FIELD = new Dictionary<string, Bound>(StringComparer.Ordinal)
        {
            ["ammo"] = new Bound { kind = "bb", key = "ammo" },
            ["spCost"] = new Bound { kind = "field", key = "skill.spCost" },
            ["initSp"] = new Bound { kind = "field", key = "skill.initSp" },
            ["charges"] = new Bound { kind = "field", key = "skill.charges" },
            ["maxCharges"] = new Bound { kind = "field", key = "skill.maxCharges" },
        };

        static readonly Dictionary<string, Bound> ATTACK_FIELD = new Dictionary<string, Bound>(StringComparer.Ordinal)
        {
            ["atkScale"] = new Bound { kind = "bb", key = "atk_scale" },
            ["splashRadius"] = new Bound { kind = "bb", key = "radius" },
            ["maxTargets"] = new Bound { kind = "bb", key = "max_target" },
        };

        static readonly Regex SKILL_TAIL = new Regex(@"(?:^|\.)(ammo|spCost|initSp|charges|maxCharges)$", RegexOptions.Compiled);
        static readonly Regex MOD_TAIL = new Regex(@"(?:^|\.)mods\.([A-Za-z_][A-Za-z0-9_]*)$", RegexOptions.Compiled);
        static readonly Regex FLAG_TAIL = new Regex(@"(?:^|\.)flags\.([A-Za-z_][A-Za-z0-9_]*)$", RegexOptions.Compiled);
        static readonly Regex ATTACK_TAIL = new Regex(@"(?:^|\.)attack\.(atkScale|splashRadius|maxTargets)$", RegexOptions.Compiled);
        static readonly Regex TARGET_MAX = new Regex(@"(?:^|\.)targeting\.maxTargets$", RegexOptions.Compiled);

        /// <summary>DSL 路径对应的官方键（未受限时 null）。</summary>
        public static KeyValuePair<string, string>? BoundForPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            var mod = MOD_TAIL.Match(path);
            if (!mod.Success) mod = FLAG_TAIL.Match(path);
            if (mod.Success)
            {
                string k = mod.Groups[1].Value;
                return new KeyValuePair<string, string>("bb", MOD_BB.TryGetValue(k, out var bb) ? bb : "atk");
            }
            var attack = ATTACK_TAIL.Match(path);
            if (attack.Success && ATTACK_FIELD.TryGetValue(attack.Groups[1].Value, out var ab))
                return new KeyValuePair<string, string>(ab.kind, ab.key);
            if (TARGET_MAX.IsMatch(path))
                return new KeyValuePair<string, string>(ATTACK_FIELD["maxTargets"].kind, ATTACK_FIELD["maxTargets"].key);
            if (path.Contains(".mods.") || path.Contains(".flags.") || path.Contains(".attack.") || path.Contains(".onHitStatus.")) return null;
            var skill = SKILL_TAIL.Match(path);
            if (skill.Success && SKILL_FIELD.TryGetValue(skill.Groups[1].Value, out var sb))
                return new KeyValuePair<string, string>(sb.kind, sb.key);
            return null;
        }

        static double CapOf(KeyValuePair<string, string> spec)
            => spec.Key == "bb" ? Limits.BbCap(spec.Value) : Limits.FieldCap(spec.Value);

        static double? OfficialOf(KeyValuePair<string, string> spec)
            => spec.Key == "bb" ? Limits.OfficialBbMax(spec.Value) : Limits.OfficialFieldMax(spec.Value);

        /// <summary>字面量越界的报告文本；快照缺席 / 未受限 / 未越界时 null。</summary>
        public static string LiteralProblem(string path, double value)
        {
            if (!Limits.OfficialBoundsReady() || double.IsNaN(value) || double.IsInfinity(value)) return null;
            var spec = BoundForPath(path);
            if (spec == null) return null;
            double cap = CapOf(spec.Value);
            if (Math.Abs(value) <= cap) return null;
            double? official = OfficialOf(spec.Value);
            string tail = official != null ? "原版最大 " + official : "原版没有这个键";
            string label = spec.Value.Key == "bb" ? "黑板" : "字段";
            return "DSL 数值 " + path + " 对应官方" + label + " " + spec.Value.Value + " 的值 " + value + " 超过上限 " + cap + "（" + tail + "）";
        }

        /// <summary>把解析后的 DSL 数值钳到该路径上限（未映射 / 非有限值原样返回）。</summary>
        public static double Clamp(string path, double n)
        {
            if (double.IsNaN(n) || double.IsInfinity(n)) return n;
            var spec = BoundForPath(path);
            if (spec == null) return n;
            double cap = CapOf(spec.Value);
            if (Math.Abs(n) <= cap) return n;
            return Math.Sign(n) * cap;
        }
    }
}
