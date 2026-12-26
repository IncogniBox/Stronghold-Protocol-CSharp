// Stronghold.Sim / Kits/VersionKitShared.cs
//
// 逐行移植自原工程 server/sim/content/kits/shared/version.js —— 第一期 / 规程·序列Ⅰ 的 charId kit
// （ops/ver-*.js，DESIGN §35.22.9）共用的 helper。
//
// 结构差异与 KitShared 一致：JS 的 ctx 是对象字面量，这里用引擎已有类型（ChainSpec / BuffHook / StatusOpts …）。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class VersionKitShared
    {
        static readonly Dictionary<string, object> EMPTY = new Dictionary<string, object>(StringComparer.Ordinal);

        // -------------------------------------------------------------------------------------------------------------
        // 数值 / 文本

        /// <summary>`one_minus_status_resistance`（−0.5 ⇒ 50% 抵抗）clamp 到引擎的 resist 值。</summary>
        public static double ResistValue(object v)
        {
            double n = KitShared.Num(v, 0);
            return n < 0 ? Math.Min(0.95, -n) : 0;
        }

        /// <summary>“周围四格”高地：四个正交邻格。</summary>
        public static int HighlandNear(Battle battle, Unit unit)
        {
            int n = 0;
            foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                if (battle.grid.Tile(unit.tileR + dr, unit.tileC + dc).height == "HIGH") n++;
            return n;
        }

        /// <summary>部署方向上正前方的友军，或 null。</summary>
        public static Unit FrontAlly(Battle battle, Unit unit)
        {
            var t = Dir.OffsetTile(unit.tileR, unit.tileC, 0, 1, unit.dir);
            var a = battle.UnitAt(t.r, t.c);
            return a != null && a.side == "ally" && !ReferenceEquals(a, unit) ? a : null;
        }

        /// <summary>最大的元素损伤槽（灼燃 / 神经 / 凋亡 / 坏死 / 侵蚀）。</summary>
        public static double ElemLoad(Unit a)
        {
            if (a == null) return 0;
            double m = 0;
            foreach (var el in Constants.ELEMENTS)
                if (a.elem.TryGetValue(el, out var v) && v > m) m = v;
            return m;
        }

        static readonly Regex RX_AMMO = new Regex("(\\d+)发子弹", RegexOptions.Compiled);
        static readonly Regex RX_NAMED = new Regex("(\\d+)名", RegexOptions.Compiled);
        static readonly Regex RX_EXTRA_TARGETS = new Regex("额外攻击(\\d+)个目标", RegexOptions.Compiled);
        static readonly Regex RX_EXTRA_ONE = new Regex("额外攻击一个目标", RegexOptions.Compiled);

        /// <summary>技能文本里的“装有9发子弹”弹匣；没有则 0。</summary>
        public static double AmmoInText(string desc)
        {
            var m = RX_AMMO.Match(desc ?? "");
            return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
        }

        /// <summary>技能文本里的“N名”。</summary>
        public static double NamedCount(string desc, double fallback = 1)
        {
            var m = RX_NAMED.Match(desc ?? "");
            return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : fallback;
        }

        /// <summary>技能文本里的“额外攻击2个目标 / 额外攻击一个目标”。</summary>
        public static double ExtraTargets(string desc)
        {
            string s = desc ?? "";
            var m = RX_EXTRA_TARGETS.Match(s);
            if (m.Success) return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            return RX_EXTRA_ONE.IsMatch(s) ? 1 : 0;
        }

        /// <summary>场地里有深水格（锡兰“场地中存在水地形”）。</summary>
        public static bool FieldHasDeepWater(Battle battle)
        {
            var w = battle.grid?.deepWater;
            if (w == null) return false;
            for (int i = 0; i < w.Length; i++) if (w[i] != 0) return true;
            return false;
        }

        /// <summary>技能文本（构建后的 desc，或规范化技能的 description）。</summary>
        public static string DescOf(Dictionary<string, object> rec)
            => (KitShared.Get(rec, "desc") as string)
               ?? (KitShared.Get(rec, "descRaw") as string)
               ?? (KitShared.Get(rec, "description") as string)
               ?? "";

        /// <summary>技能范围的副本；技能范围为空时用触发格。</summary>
        public static object GridOf(Dictionary<string, object> rec)
        {
            var g = KitShared.Get(rec, "rangeGrid") as List<object>;
            if (g == null || g.Count == 0)
                g = KitShared.Get(KitShared.Obj(rec, "trigger"), "customRangeGrid") as List<object>;
            if (g == null || g.Count == 0) return null;
            return new List<object>(g);
        }

        /// <summary>即时，或自身记录里存了多充能时的充能。</summary>
        public static string ChargeKind(Dictionary<string, object> rec)
            => KitShared.Num(KitShared.Get(rec, "maxChargeTime"), 1) > 1 ? "charges" : "instant";

        /// <summary>数据里的正持续时间；否则 undefined（保留规范化技能自己的）。</summary>
        public static double? PosDur(Dictionary<string, object> rec)
        {
            var v = KitShared.Get(rec, "duration");
            if (v is double d) return d > 0 ? d : (double?)null;
            if (v is int i) return i > 0 ? i : (double?)null;
            return null;
        }

        // -------------------------------------------------------------------------------------------------------------
        // kitSkills

        public sealed class KitSkillSet
        {
            /// <summary>skillId → 构建出的 spec。</summary>
            public Dictionary<string, object> skills;
            /// <summary>选中技能的 spec（无选中时为 null）。</summary>
            public object skill;
            /// <summary>选中的 skillId。</summary>
            public string sid;
        }

        /// <summary>
        /// chess 的每个技能（chess.skills[] + 选中技能）经 build(id, rec, rec.bb) 构建，外加 skill = 选中的那个。
        /// </summary>
        public static KitSkillSet KitSkills(Dictionary<string, object> chess, Dictionary<string, object> def,
            Func<string, Dictionary<string, object>, Dictionary<string, object>, object> build)
        {
            var skills = new Dictionary<string, object>(StringComparer.Ordinal);
            var ids = new List<string>();
            var list = KitShared.ListOf(chess, "skills");
            if (list != null)
                foreach (var x in list)
                {
                    if (!(x is Dictionary<string, object> sd)) continue;
                    var id = KitShared.Get(sd, "skillId") as string;
                    if (!string.IsNullOrEmpty(id) && !ids.Contains(id)) ids.Add(id);
                }
            string sid = (KitShared.Get(KitShared.Obj(chess, "skill"), "skillId") as string)
                         ?? (KitShared.Get(KitShared.Obj(def, "skill"), "id") as string);
            if (!string.IsNullOrEmpty(sid) && !ids.Contains(sid)) ids.Add(sid);
            foreach (var id in ids)
            {
                var rec = KitShared.SkillRec(chess, id);
                var sbb = KitShared.Obj(rec, "bb") ?? new Dictionary<string, object>(StringComparer.Ordinal);
                skills[id] = build(id, rec, sbb);
            }
            object sel = null;
            if (!string.IsNullOrEmpty(sid)) skills.TryGetValue(sid, out sel);
            return new KitSkillSet { skills = skills, skill = sel, sid = sid };
        }

        /// <summary>
        /// 一次技能攻击的链式形状。falloff 在特性说“跳跃不再衰减”（`attack@chain.atk_scale` = 1）时为 0，
        /// 否则取分支的 15%。
        /// </summary>
        public static ChainSpec ChainShape(Dictionary<string, object> chess, object count, object sluggish = null)
        {
            var tb = KitShared.TraitBb(chess);
            var scale = KitShared.Get(tb, "attack@chain.atk_scale");
            double falloff = scale != null ? 1 - KitShared.Num(scale, 1) : 0.15;
            return new ChainSpec
            {
                count = KitShared.Num(count, 3),
                radius = Constants.CHAIN_RADIUS,
                falloff = falloff,
                sluggish = sluggish != null ? KitShared.Num(sluggish) : KitShared.Num(KitShared.Get(tb, "attack@sluggish"), 0.5),
            };
        }

        // -------------------------------------------------------------------------------------------------------------
        // 渐进 DP

        /// <summary>渐进 DP：每 interval 秒给 per，共 packets 次，技能按持续时间结束时给剩余的。</summary>
        public static void BeginDp(Unit unit, string key, object interval, object packets, object per)
        {
            unit.mem[key] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["acc"] = 0.0,
                ["got"] = 0.0,
                ["interval"] = Math.Max(0.05, KitShared.Num(interval, 1)),
                ["packets"] = Math.Floor(KitShared.Num(packets)),
                ["per"] = KitShared.Num(per, 1),
            };
        }

        public static void TickDp(Battle battle, Unit unit, string key, double dt)
        {
            if (!(unit.mem.TryGetValue(key, out var mv) && mv is Dictionary<string, object> m)) return;
            m["acc"] = KitShared.Num(m["acc"]) + dt;
            double interval = KitShared.Num(m["interval"], 1);
            double packets = KitShared.Num(m["packets"]);
            double got = KitShared.Num(m["got"]);
            int guard = 0;
            while (KitShared.Num(m["acc"]) + 1e-9 >= interval && got < packets && guard++ < 64)
            {
                m["acc"] = KitShared.Num(m["acc"]) - interval;
                got++;
                m["got"] = got;
                battle.AddDp(unit.ownerId, KitShared.Num(m["per"], 1));
            }
        }

        public static void EndDp(Battle battle, Unit unit, string key, string reason)
        {
            unit.mem.TryGetValue(key, out var mv);
            unit.mem[key] = null;
            if (mv is Dictionary<string, object> m && reason == "duration")
            {
                double packets = KitShared.Num(m["packets"]);
                double got = KitShared.Num(m["got"]);
                if (got < packets) battle.AddDp(unit.ownerId, (packets - got) * KitShared.Num(m["per"], 1));
            }
        }

        // -------------------------------------------------------------------------------------------------------------
        // 文本数字（shared/plugins/textNumber.js）

        static readonly Dictionary<string, double> CN_DIGIT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["一"] = 1, ["二"] = 2, ["两"] = 2, ["三"] = 3, ["四"] = 4, ["五"] = 5,
            ["六"] = 6, ["七"] = 7, ["八"] = 8, ["九"] = 9, ["十"] = 10,
        };

        /// <summary>技能文本里由 re 捕获的计数，封顶 cap（默认 64），支持中文数字。</summary>
        public static double TextCount(string text, Regex re, double fallback, double cap = 64)
        {
            if (re == null) return Math.Min(cap, Math.Max(0, fallback));
            var m = re.Match(text ?? "");
            if (m.Success && m.Groups.Count > 1 && m.Groups[1].Value.Length > 0)
            {
                string raw = m.Groups[1].Value;
                if (CN_DIGIT.TryGetValue(raw, out var cn)) return Math.Min(cap, cn);
                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
                {
                    if (double.IsNaN(n) || double.IsInfinity(n)) return cap;
                    return n < 0 ? 0 : Math.Min(cap, n);
                }
                return cap;
            }
            return Math.Min(cap, Math.Max(0, fallback));
        }

        // -------------------------------------------------------------------------------------------------------------
        // 元素恢复（attack/element.js healElement）

        /// <summary>按 amount 逐个减少元素槽（指定 el 时只减该槽），返回实际移除量。</summary>
        public static double HealElement(Unit target, double amount, string el = null)
        {
            double removed = 0;
            if (target == null || target.elem == null || Damage.BurstLocked(target) || !(amount > 0)) return 0;
            var keys = el != null ? new[] { el } : target.elem.Keys.ToArray();
            foreach (var k in keys)
            {
                double cur = target.elem.TryGetValue(k, out var v) ? v : 0;
                double take = Math.Min(cur, amount);
                if (take > 0)
                {
                    target.elem[k] = cur - take;
                    removed += take;
                }
            }
            return removed;
        }

        // -------------------------------------------------------------------------------------------------------------
        // 鼓舞（shared/version.js inspireStat）

        /// <summary>
        /// 鼓舞：目标自身倍率之后加 val 点的 stat（atk/def/hp，平值补偿），最强来源胜出；mem.noInspire 不受影响。
        /// </summary>
        public static void InspireStat(Battle battle, Unit target, double val, Unit src, string stat = "atk")
        {
            if (!(val > 0) || !KitShared.Up(target) || Json.Truthy(target.mem.TryGetValue("noInspire", out var ni) ? ni : null)) return;
            string key = stat == "atk" ? "inspire" : "inspire:" + stat;
            var cur = target.FindBuff(key);
            if (cur != null && cur.data != null
                && !Equals(KitShared.Get(cur.data, "src"), src != null ? (object)src.id : null)
                && KitShared.Num(KitShared.Get(cur.data, "val")) > val && cur.timeLeft > 0.1) return;
            var agg = Buffs.AggregateMods(target.buffs.Where(b => b.key != key).ToList());
            double AddOf(string k) => agg.add.TryGetValue(k, out var a) ? a : 0;
            double MulOf(string k) => agg.mul.TryGetValue(k, out var m) ? m : 1;
            double f = stat == "def" ? Math.Max(0, 1 + AddOf("defPct")) * MulOf("defMul")
                : stat == "hp" ? Math.Max(0, 1 + AddOf("hpPct")) * MulOf("hpMul")
                : Math.Max(0, 1 + AddOf("atkPct")) * MulOf("atkMul");
            double flat = f > 1e-6 ? val / f : val;
            string modsKey = stat == "def" ? "defFlat" : stat == "hp" ? "hpFlat" : "atkFlat";
            battle.AddBuff(target, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = key, ["mods"] = KitShared.M(modsKey, flat), ["duration"] = 0.75,
                ["refresh"] = "replace", ["source"] = src, ["visible"] = true,
                ["data"] = KitShared.M("src", src != null ? (object)src.id : null, "val", val),
            });
        }

        // -------------------------------------------------------------------------------------------------------------
        // 攻击范围减速（隐藏模组特性 `move_speed` 负值）

        public static void InstallRangeSlow(Battle battle, Unit unit, object moveSpeed)
        {
            double v = Math.Abs(KitShared.Num(moveSpeed));
            if (!(v > 0)) return;
            battle.Every(0.25, (b, __) =>
            {
                if (!KitShared.Up(unit) || unit.rangeKeys == null) return;
                foreach (var e in b.EnemiesInKeys(unit.rangeKeys, unit, new UnitProfile { canHitFly = true }))
                    b.ApplyStatus(e, "slow", new StatusOpts { value = v, duration = 0.45, source = unit });
            }, unit, null, true);
        }
    }
}
