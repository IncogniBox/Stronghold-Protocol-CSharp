// Stronghold.Sim / Battle.Status.cs
//
// 逐行移植自原工程 server/sim/battle/status.js：buff（refresh 规则）/ 目录状态（免疫、抵抗、寒冷→冻结、浮空、诱导、恐惧）/
// “同名效果取最高”/ 每 tick 的 buff 段（onTick、到期、自然回血）。
//
// 待接的桥：
//   - 自然回血走 `_healFn`（combat.js 的 heal 落地后改成 Damage.Heal 的薄包装）。
//   - 恐惧的扇形标记 `stampFear` 需要 Battle 实现 IAiBattle（queries.js / deploy.js 之后），现在只在
//     `this is IAiBattle` 时执行。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class Battle
    {
        /// <summary>combat.js 的 heal（伤害桥接落地后 = Damage.Heal）；status 的自然回血用。</summary>
        public Func<Unit, Unit, double, HealOpts, double> _healFn;

        static bool BuffFlag(Dictionary<string, bool> f, string k)
            => f != null && f.TryGetValue(k, out var v) && v;

        /// <summary>StatusTemplate.flags（bool 表）→ buff 描述符的 flags（object 表，makeBuff 只认后者）。</summary>
        static Dictionary<string, object> FlagDesc(Dictionary<string, bool> f)
        {
            if (f == null) return null;
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in f) o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>mods（double 表）→ buff 描述符的 mods（object 表）。</summary>
        static Dictionary<string, object> ModDesc(Dictionary<string, double> m)
        {
            if (m == null) return null;
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in m) o[kv.Key] = kv.Value;
            return o;
        }

        static bool Fin(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        // =============================================================================================================
        // addBuff / removeBuff

        public Buff AddBuff(Unit unit, Dictionary<string, object> b)
        {
            if (unit == null) return null;
            if (!unit.alive && !Json.Truthy(Get(b, "allowDead"))) return null;
            var buff = Buffs.MakeBuff(b);
            // 调用预算的标记：这个 buff 是哪个包加上去的（`_packScope` 只在跑某个包时非空）
            buff.pack = Get(b, "pack") as string ?? _packScope;
            return AddBuff(unit, buff);
        }

        public Buff AddBuff(Unit unit, Buff buff)
        {
            if (unit == null || buff == null) return null;
            if (buff.seq == 0) buff.seq = ++_buffSeq;
            var list = unit.buffs;
            int idx = -1;
            for (int i = 0; i < list.Count; i++) if (list[i].key == buff.key) { idx = i; break; }
            if (idx >= 0 && buff.refresh != "independent")
            {
                var old = list[idx];
                switch (buff.refresh)
                {
                    case "keep":
                        return old;
                    case "stack":
                        old.stacks = Math.Min(old.stacks + buff.stacks, Math.Max(old.maxStacks, buff.maxStacks));
                        old.maxStacks = Math.Max(old.maxStacks, buff.maxStacks);
                        old.timeLeft = buff.duration;
                        old.duration = buff.duration;
                        if (buff.mods != null) old.mods = buff.mods;
                        if (buff.flags != null) old.flags = buff.flags;
                        unit.MarkDirty();
                        return old;
                    case "extend":
                        old.timeLeft = Math.Max(old.timeLeft, buff.duration);
                        old.duration = Math.Max(old.duration, buff.duration);
                        if (buff.mods != null) old.mods = buff.mods;
                        if (buff.flags != null) old.flags = buff.flags;
                        if (buff.shield > old.shield) old.shield = buff.shield;
                        if (buff.shieldHits > old.shieldHits) old.shieldHits = buff.shieldHits;
                        unit.MarkDirty();
                        return old;
                    default:
                        list[idx] = buff;
                        unit.MarkDirty();
                        return buff;
                }
            }
            if (buff.refresh == "independent")
            {
                var same = list.Where(x => x.key == buff.key).ToList();
                if (same.Count >= buff.maxStacks)
                {
                    var oldest = same.Aggregate((a, c) => a.seq < c.seq ? a : c);
                    RemoveBuffAt(unit, list.IndexOf(oldest), true);
                }
            }
            list.Add(buff);
            unit.MarkDirty();
            if (buff.Visible || buff.status != null)
            {
                string key = buff.status ?? buff.key;
                if (list.Count(x => (x.status ?? x.key) == key) == 1)
                    Ev(new List<object> { "status", (double)unit.id, key, 1.0 });
            }
            return buff;
        }

        /// <summary>按 key 或 Buff 实例移除（JS 的 `b === keyOrBuff || b.key === keyOrBuff`）。</summary>
        public double RemoveBuff(Unit unit, object keyOrBuff)
        {
            if (unit == null) return 0;
            double n = 0;
            for (int i = unit.buffs.Count - 1; i >= 0; i--)
            {
                var b = unit.buffs[i];
                if (ReferenceEquals(b, keyOrBuff) || (keyOrBuff is string ks && b.key == ks))
                {
                    RemoveBuffAt(unit, i, true);
                    n++;
                }
            }
            return n;
        }

        public double RemoveBuff(Unit unit, string key) => RemoveBuff(unit, (object)key);

        // =============================================================================================================
        // 每 tick 的 buff 段

        public void TickBuffs(double dt)
        {
            var units = this.units;
            int n = units.Count; // onTick 里新建的单位下一 tick 才开始
            for (int i = 0; i < n; i++)
            {
                var u = units[i];
                if (!u.alive || u.removed) continue;
                if (u.buffs.Count > 0)
                {
                    var arr = new List<Buff>(u.buffs);
                    foreach (var b in arr)
                    {
                        if (!u.alive) break;
                        if (!u.buffs.Contains(b)) continue;
                        if (b.onTick != null)
                        {
                            if (b.interval > 0)
                            {
                                b._acc += dt;
                                int k = 0;
                                while (b._acc >= b.interval - 1e-9 && k++ < 8) // loop-cap: at most 8 interval ticks
                                {
                                    b._acc -= b.interval;
                                    b.tickDt = b.interval;
                                    Safe(() => { b.onTick(b, this, u); return null; }, "buff.onTick", u, b.pack);
                                }
                            }
                            else
                            {
                                b.tickDt = dt;
                                Safe(() => { b.onTick(b, this, u); return null; }, "buff.onTick", u, b.pack);
                            }
                        }
                        if (!double.IsPositiveInfinity(b.timeLeft))
                        {
                            b.timeLeft -= dt;
                            if (b.timeLeft <= 1e-9)
                            {
                                int k = u.buffs.IndexOf(b);
                                if (k >= 0)
                                {
                                    RemoveBuffAt(u, k, false);
                                    if (b.onExpire != null)
                                        Safe(() => { b.onExpire(b, this, u); return null; }, "buff.onExpire", u, b.pack);
                                }
                            }
                        }
                    }
                }
                // natural HP regeneration
                if (u.alive && u.deployed && u.bossPool == null)
                {
                    double regen = u.s.hpRegen;
                    if (regen > 0 && u.hp < u.s.maxHp)
                    {
                        u._regenAcc += regen * dt;
                        if (u._regenAcc >= 1 || u.hp + u._regenAcc >= u.s.maxHp)
                        {
                            double amount = u._regenAcc;
                            u._regenAcc = 0;
                            (_healFn ?? Heal)(u, u, amount, new HealOpts { self = true, silent = true, regen = true });
                        }
                    }
                }
            }
        }

        // =============================================================================================================
        // applyStatus

        public bool ApplyStatus(Unit target, string key, StatusOpts opts = null)
        {
            opts = opts ?? new StatusOpts();
            if (target == null || !target.alive) return false;
            var src = opts.source;
            // 无敌 + 无法选中（重生中、悬停 / 永久无敌的首领部件）：不接对方任何状态，force 也不接
            if (src != null && src.side != null && src.side != target.side
                && FlagOf(target, "invulnerable") && FlagOf(target, "untargetable")) return false;
            if (!opts.ignoreSelect && FlagOf(target, "liftoff") && Targeting.EvadesGround(src, target)) return false;

            if (!Buffs.STATUS.TryGetValue(key, out var tpl) || tpl == null)
                tpl = new StatusTemplate { flags = new Dictionary<string, bool>(StringComparer.Ordinal) { [key] = true } };

            double duration = opts.duration.HasValue ? JsNumber(opts.duration.Value) : double.PositiveInfinity;
            object valueObj = opts.value.HasValue ? (object)opts.value.Value : null;
            if (!(duration > 0)) return false;

            var immune = Get(target.def, "immune") as HashSet<string>;
            if (!opts.force && tpl.immune != null && immune != null && immune.Contains(tpl.immune)) return false;
            // 浮空：数据飞行单位（且没有缚地）与已浮空的单位都拒绝（PRTS 异常效果）
            if (key == "levitate" && ((target.motion == "FLY" && !FlagOf(target, "groundbind")) || FlagOf(target, "levitate")))
                return false;

            if (HasHook("beforeStatus"))
            {
                var c = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["source"] = opts.source, ["target"] = target, ["status"] = key,
                    ["duration"] = duration, ["value"] = valueObj, ["cancel"] = false,
                };
                Emit("beforeStatus", c);
                if (Json.Truthy(c["cancel"]) || !target.alive) return false;
                double d = JsNumber(c["duration"]);
                if (double.IsPositiveInfinity(d) || (Fin(d) && d > 0)) duration = d;
                else if (Fin(d) && d <= 0) return false;
                valueObj = c["value"];
            }
            if (Buffs.RESIST_STATUSES.Contains(key) && !opts.resistApplied)
            {
                double rv = ResistOf(target);
                if (rv > 0) duration *= 1 - rv;
            }
            // 浮空 / 缚地：“对重量大于3的单位持续时间减半”
            if ((key == "levitate" || key == "groundbind") && target.s.massLevel > Constants.LEVITATE_HALF_WEIGHT)
                duration /= 2;
            if (!(duration > 0)) return false;

            if (key == "cold" && target.FindBuff("cold") != null && !(immune != null && immune.Contains("frozen")))
            {
                var prev = target.FindBuff("cold");
                var spans = new List<double>();
                foreach (var t in new[] { prev.timeLeft, duration })
                    if (double.IsPositiveInfinity(t) || (Fin(t) && t > 0)) spans.Add(t);
                double freezeFor = spans.Count > 0 ? spans.Max() : Constants.COLD_FREEZE_DURATION;
                var fopts = new StatusOpts { duration = freezeFor, source = opts.source, force = opts.force };
                // 这个 max 已是抵抗后的时长：冻结不能再减半一次
                if (spans.Count > 0) fopts.resistApplied = true;
                bool froze = ApplyStatus(target, "freeze", fopts);
                if (!target.alive) return false;
                // 友方寒冷（落在敌人身上的每一条寒冷）：两两一对变成冻结，寒冷一条不留
                if (froze && target.side == "enemy")
                {
                    RemoveBuff(target, "cold");
                    return true;
                }
            }

            var source = opts.source;
            bool entered = true;
            if (!opts.reenter)
                foreach (var b in target.buffs)
                    if ((b.status ?? b.key) == key) { entered = false; break; }

            if (tpl.palsy)
            {
                var pb = Damage.PalsyBuff(valueObj is double pv && Fin(pv) ? pv : 1);
                pb.duration = duration;
                pb.timeLeft = duration;
                pb.source = source;
                AddBuff(target, pb);
            }
            else if (tpl.valued.HasValue && tpl.mods != null && opts.refresh == null)
            {
                ApplyValuedStatus(target, key, tpl, duration,
                    valueObj is double vv && Fin(vv) ? vv : tpl.valued.Value, source, opts.stackAs);
            }
            else
            {
                Dictionary<string, double> mods = null;
                if (!(tpl.enemyOnlyMods && target.side != "enemy"))
                    mods = tpl.mods != null ? tpl.mods(valueObj is double v2 ? v2 : (double?)null) : tpl.staticMods;
                var desc = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = key, ["duration"] = duration, ["refresh"] = opts.refresh ?? "extend",
                    ["mods"] = ModDesc(mods), ["flags"] = FlagDesc(tpl.flags), ["status"] = key, ["visible"] = true, ["source"] = source,
                };
                var b = AddBuff(target, desc);
                if (b != null)
                {
                    b.interval = tpl.buffInterval;
                    if (tpl.buffOnTick != null) b.onTick = tpl.buffOnTick;
                }
                if (tpl.attract && b != null)
                    SetAttractPoint(target, b, opts.point ?? valueObj, source);
                // 恐惧：记下施加位置与来源位置（fear.js 的扇形；Battle 实现 IAiBattle 后自动生效）
                if (key == "fear" && b != null && target.side == "enemy")
                {
                    var ai = (object)this as IAiBattle;
                    if (ai != null) Fear.StampFear(ai, target, b, source);
                }
            }

            var f = tpl.flags;
            if (f != null && target.side == "enemy"
                && (BuffFlag(f, "levitate") || BuffFlag(f, "unblockable") || BuffFlag(f, "fear") || BuffFlag(f, "sleep")))
                Unblock(target);
            if (f != null && target.side == "ally" && BuffFlag(f, "noBlock")) ReleaseBlocked(target);
            if (HasHook("statusApplied"))
                Emit("statusApplied", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["source"] = source, ["target"] = target, ["status"] = key,
                    ["duration"] = duration, ["value"] = valueObj, ["entered"] = entered,
                });
            return true;
        }

        static bool FlagOf(Unit u, string k)
            => u != null && u.s != null && u.s.flags != null && u.s.flags.TryGetValue(k, out var v) && v;

        /// <summary>抵抗：resist 状态 value（默认 0.5，上限 0.95）。</summary>
        public double ResistOf(Unit unit)
        {
            if (unit == null || unit.buffs.Count == 0) return 0;
            double r = 0;
            foreach (var b in unit.buffs)
            {
                if (b.status != "resist") continue;
                double v = b.data != null && b.data.TryGetValue("value", out var vv) && vv is double vd && Fin(vd)
                    ? vd : Constants.RESIST_DEFAULT;
                if (v > r) r = v;
            }
            return Math.Min(0.95, r);
        }

        /// <summary>诱导的目标点（敌人会走过去；ai.js moveAttracted）。</summary>
        public void SetAttractPoint(Unit target, Buff buff, object point, Unit source)
        {
            double? r = null, c = null;
            if (point is List<object> arr && arr.Count >= 2 && arr[0] is double a0 && arr[1] is double a1 && Fin(a0) && Fin(a1))
            {
                r = a0; c = a1;
            }
            else if (point is Dictionary<string, object> pd
                && pd.TryGetValue("x", out var px) && px is double pxd && Fin(pxd)
                && pd.TryGetValue("y", out var py) && py is double pyd && Fin(pyd))
            {
                r = pyd; c = pxd;
            }
            else if (source != null && Fin(source.x) && Fin(source.y))
            {
                r = source.y; c = source.x;
            }
            if (!r.HasValue)
            {
                if (buff.data == null || !buff.data.ContainsKey("attract") || buff.data["attract"] != null)
                {
                    var keep = new Dictionary<string, object>(buff.data ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal);
                    keep["attract"] = null;
                    buff.data = keep;
                }
                return;
            }
            var R = rect as Rect;
            int rr = R != null ? Math.Max(R.r0, Math.Min(R.r1, (int)Math.Floor(r.Value + 0.5))) : (int)Math.Floor(r.Value + 0.5);
            int cc = R != null ? Math.Max(R.c0, Math.Min(R.c1, (int)Math.Floor(c.Value + 0.5))) : (int)Math.Floor(c.Value + 0.5);
            var data = new Dictionary<string, object>(buff.data ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal)
            {
                ["attract"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["r"] = (double)rr, ["c"] = (double)cc, ["pts"] = null, ["i"] = 0.0, ["ver"] = -1.0,
                },
            };
            buff.data = data;
        }

        /// <summary>“同名效果取最高”（applyStrongest）：每目标一个实例，最强 value 生效。</summary>
        public bool ApplyStrongest(Unit target, string key, double duration, double value,
            Func<double?, Dictionary<string, double>> mods, Unit source = null)
        {
            if (target == null || !target.alive || !(duration > 0) || !Fin(value) || mods == null) return false;
            ApplyValuedStatus(target, key, new StatusTemplate { mods = mods, valued = value, plain = true }, duration, value, source);
            return true;
        }

        /// <summary>“同名效果取最高”：留住最强值，较弱的按强度排在原到期时间之后依次恢复。</summary>
        public void ApplyValuedStatus(Unit target, string key, StatusTemplate tpl, double duration, double value,
            Unit source, double? stackAs = null)
        {
            double? asValue = stackAs.HasValue && Fin(stackAs.Value) ? stackAs : (double?)null;
            double StrOf(double v, double? s)
                => Math.Abs(s.HasValue && Fin(s.Value) ? s.Value : Fin(v) ? v : (tpl.valued ?? 0));

            Dictionary<string, object> Entry(double v, double? s, double? until = null)
            {
                var e = new Dictionary<string, object>(StringComparer.Ordinal) { ["value"] = v };
                if (s.HasValue && Fin(s.Value)) e["stackAs"] = s.Value;
                if (until.HasValue) e["until"] = until.Value;
                return e;
            }
            Dictionary<string, object> EntryWithTail(double v, double? s, double? until, object tail)
            {
                var e = Entry(v, s, until);
                e["tail"] = tail;
                return e;
            }
            Dictionary<string, object> After(Dictionary<string, object> tail, double until)
            {
                while (tail != null && tail.TryGetValue("until", out var u) && u is double ud && ud <= until)
                    tail = tail.TryGetValue("tail", out var t) ? t as Dictionary<string, object> : null;
                return tail;
            }
            Dictionary<string, object> InsertTail(Dictionary<string, object> tail, Dictionary<string, object> incoming)
            {
                if (tail == null) return incoming;
                double iv = incoming["value"] is double ivd ? ivd : 0;
                double? isa = incoming.TryGetValue("stackAs", out var isv) && isv is double isd ? isd : (double?)null;
                double tv = tail["value"] is double tvd ? tvd : 0;
                double? tsa = tail.TryGetValue("stackAs", out var tsv) && tsv is double tsd ? tsd : (double?)null;
                double diff = StrOf(iv, isa) - StrOf(tv, tsa);
                double inUntil = incoming["until"] is double iu ? iu : 0;
                double tUntil = tail["until"] is double tu ? tu : 0;
                object tTailObj = tail.TryGetValue("tail", out var tt) ? tt : null;
                var tTail = tTailObj as Dictionary<string, object>;
                if (diff > 1e-12)
                {
                    var copy = new Dictionary<string, object>(incoming, StringComparer.Ordinal) { ["tail"] = After(tail, inUntil) };
                    return copy;
                }
                if (diff < -1e-12)
                {
                    if (inUntil <= tUntil) return tail;
                    var copy = new Dictionary<string, object>(tail, StringComparer.Ordinal) { ["tail"] = InsertTail(tTail, incoming) };
                    return copy;
                }
                // 同强度：留活得久的那个申请（包括它的 stackAs）
                var kept = inUntil > tUntil ? incoming : tail;
                var keptTail = kept.TryGetValue("until", out var ku) && ku is double kud ? kud : 0;
                var outp = new Dictionary<string, object>(kept, StringComparer.Ordinal) { ["tail"] = After(tTail, keptTail) };
                return outp;
            }

            Dictionary<string, object> Desc(double v, double dur, Dictionary<string, object> tail, double? s)
            {
                var desc = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = key, ["duration"] = dur, ["refresh"] = "replace",
                    ["mods"] = ModDesc(tpl.mods != null ? tpl.mods(v) : null),
                    ["flags"] = FlagDesc(tpl.flags),
                    ["status"] = tpl.plain ? null : key,
                    ["visible"] = !tpl.plain, ["source"] = source,
                    ["data"] = EntryWithTail(v, s, null, tail),
                };
                if (tpl.buffInterval > 0) desc["interval"] = tpl.buffInterval;
                if (tpl.buffOnTick != null) desc["onTick"] = tpl.buffOnTick;
                desc["onExpire"] = (BuffHook)((buff, bobj, unit) =>
                {
                    var battle = bobj as Battle;
                    var t = After(buff.data != null && buff.data.TryGetValue("tail", out var tv) ? tv as Dictionary<string, object> : null,
                        battle.time + 1e-6);
                    if (t != null && unit.alive)
                    {
                        double tv2 = t["value"] is double d ? d : 0;
                        double? ts = t.TryGetValue("stackAs", out var sv) && sv is double sd ? sd : (double?)null;
                        double until = t["until"] is double u ? u : 0;
                        var tail2 = t.TryGetValue("tail", out var t2) ? t2 as Dictionary<string, object> : null;
                        battle.AddBuff(unit, Desc(tv2, until - battle.time, tail2, ts));
                    }
                });
                return desc;
            }

            var old = target.buffs.Find(x => x.key == key && (tpl.plain || x.status == key));
            if (old == null)
            {
                AddBuff(target, Desc(value, duration, null, asValue));
                return;
            }
            double oldV = old.data != null && old.data.TryGetValue("value", out var ov) && ov is double ovd && Fin(ovd)
                ? ovd : (tpl.valued ?? 0);
            double? oldAs = old.data != null && old.data.TryGetValue("stackAs", out var oa) && oa is double oad && Fin(oad)
                ? oad : (double?)null;
            double oldEnd = time + old.timeLeft, newEnd = time + duration;
            var oldTail = old.data != null && old.data.TryGetValue("tail", out var ot) ? ot as Dictionary<string, object> : null;
            if (StrOf(value, asValue) > StrOf(oldV, oldAs) + 1e-12)
            {
                // 更强：立刻接管，保留之后还能生效的旧效果
                var tail = After(EntryWithTail(oldV, oldAs, oldEnd, oldTail), newEnd);
                AddBuff(target, Desc(value, duration, tail, asValue));
            }
            else if (StrOf(value, asValue) < StrOf(oldV, oldAs) - 1e-12)
            {
                // 更弱：排进等待队列，而不是替换“到期最晚”的那一条
                if (newEnd > oldEnd)
                {
                    var data = new Dictionary<string, object>(old.data ?? new Dictionary<string, object>(StringComparer.Ordinal), StringComparer.Ordinal)
                    {
                        ["value"] = oldV,
                        ["tail"] = InsertTail(oldTail, Entry(value, asValue, newEnd)),
                    };
                    old.data = data;
                }
            }
            else if (duration > old.timeLeft)
            {
                old.timeLeft = duration;
                old.duration = Math.Max(old.duration, duration);
                if (old.data != null) old.data["tail"] = After(oldTail, newEnd);
            }
        }

        public double RemoveStatus(Unit target, string key) => RemoveBuff(target, key);
    }
}
