// Stronghold.Sim / Snapshot.cs
//
// server/sim/snapshot.js 的已移植部分：UF 位、flagsOf、unitInfo。其余快照 / anim / 视图在后续轮次补齐。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class Snapshot
    {
        public static class UF
        {
            public const int BLOCKED = 1, STUNNED = 2, FROZEN = 4, STEALTH = 8, SKILL = 16,
                SHIELD = 32, INVULN = 64, COLD = 128, SLEEP = 256, FLYING = 512, FEVER = 1024;
        }

        public static class Anim
        {
            public const int IDLE = 0, MOVE = 1, ATTACK = 2, SKILL = 3, DIE = 4, STUN = 5, DEPLOY = 6;
        }

        static double R2(double v) => Math.Floor(v * 100 + 0.5) / 100;

        /// <summary>snapshot.js unitInfo：单位的展示描述（spawn 事件用）。</summary>
        public static Dictionary<string, object> UnitInfo(Unit u)
        {
            // 0.4 unitInfo：首个发布的 atkInterval 播种 `_rateSent`（之后攻击间隔变化才发 rate 事件）。
            double iv0 = u.s.interval;
            double? atkInterval = !double.IsNaN(iv0) && !double.IsInfinity(iv0) && iv0 > 0
                ? Math.Floor(iv0 * 1000 + 0.5) / 1000 : (double?)null;
            if (!u._rateSent.HasValue) u._rateSent = atkInterval;
            var d = u.def ?? new Dictionary<string, object>(StringComparer.Ordinal);
            bool ally = u.side == "ally";
            var skillDef = Get(d, "skill") as Dictionary<string, object>;
            var loadout = Get(d, "loadout") as Dictionary<string, object>;
            object skillIdx = ally && Get(skillDef, "index") is double idx && idx == Math.Floor(idx) ? (object)idx : null;
            // 0.4：召唤物皮肤 = 主人的自选 charId 或干员 charId（展示用；非 token 不写）。
            object ownerCharId = null;
            if (ally && u.kind == "token" && u.ownerUnit != null)
            {
                var od = u.ownerUnit.def as Dictionary<string, object>;
                var ownLoad = Get(od, "loadout") as Dictionary<string, object>;
                var ownDiy = Get(ownLoad, "diy") as Dictionary<string, object>;
                ownerCharId = OrNull(Get(ownDiy, "charId")) ?? OrNull(Get(od, "charId"));
            }
            object ammoSkill = ally && u.skill != null && u.skill.kind == "ammo" ? (object)true : null;
            object moduleId = ally && Json.Truthy(Get(d, "golden")) && Get(loadout, "moduleId") is string mid ? (object)mid : null;
            object items = ally && u.kind == "op" && u.items != null && u.items.Count > 0 ? (object)new List<object>(u.items) : null;
            object standInFor = ally && u.kind == "op" && Get(d, "standInFor") is string sif ? (object)sif : null;
            object diy = ally && u.kind == "op" && Json.Truthy(Get(d, "diyFor")) && Get(loadout, "diy") is Dictionary<string, object> dd
                ? BattleUtil.Clone(dd) : null;
            object potential = ally && u.kind == "op" && loadout != null && loadout.TryGetValue("potentialIsDefault", out var pid)
                && pid is bool pib && !pib ? Get(loadout, "potential") : null;
            object cultivate = ally && u.kind == "op" && u.cultivate.HasValue && u.cultivate.Value == Math.Floor(u.cultivate.Value)
                ? (object)u.cultivate.Value : null;
            // JS 的 unitInfo 里 `skin` / `motion` / `boss` / … 是 `undefined`：JSON.stringify 会整条丢掉。
            // C# 必须**不加**这些键（而不是写 null），否则线上格式与原版不同。
            var o = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = (double)u.id,
                ["kind"] = u.kind,
                ["side"] = u.side,
                ["ownerId"] = u.ownerId,
                ["defId"] = u.defId,
                ["name"] = u.name,
                ["tier"] = Get(d, "tier") ?? (Equals(Get(d, "rank"), "BOSS") ? 3.0 : Equals(Get(d, "rank"), "ELITE") ? 2.0 : 1.0),
                ["golden"] = Json.Truthy(Get(d, "golden")),
            };
            if (atkInterval.HasValue) o["atkInterval"] = atkInterval.Value;
            o["spine"] = Get(d, "spine") ?? Get(d, "charId") ?? u.defId;
            if (u.skin != null) o["skin"] = u.skin;
            if (ownerCharId != null) o["ownerCharId"] = ownerCharId;
            o["avatar"] = Get(d, "avatar") ?? Get(d, "charId") ?? u.defId;
            if (Get(d, "voice") != null) o["voice"] = Get(d, "voice");
            o["x"] = R2(u.x);
            o["y"] = R2(u.y);
            o["facing"] = (double)u.facing;
            o["dir"] = u.dir ?? "RIGHT";
            o["maxHp"] = Math.Max(1, Math.Floor(u.s.maxHp + 0.5));
            if (u.motion == "FLY") o["motion"] = "FLY";
            if (u.isBoss) o["boss"] = true;
            if (u.form is string form) o["form"] = form;
            if (u.uid != null) o["uid"] = u.uid;
            if (skillIdx != null) o["skillIndex"] = skillIdx;
            if (ammoSkill != null) o["ammoSkill"] = ammoSkill;
            if (moduleId != null) o["moduleId"] = moduleId;
            if (items != null) o["items"] = items;
            var itemProgress = ItemsProgress(u);
            if (itemProgress != null) o["itemProgress"] = itemProgress;
            if (standInFor != null) o["standInFor"] = standInFor;
            if (diy != null) o["diy"] = diy;
            if (potential != null) o["potential"] = potential;
            if (cultivate != null) o["cultivate"] = cultivate;
            return o;
        }

        static object Get(Dictionary<string, object> d, string k) => Json.Get(d, k);

        /// <summary>`x || undefined`：假值（含空串）返回 null。</summary>
        static object OrNull(object v) => Json.Truthy(v) ? v : null;

        /// <summary>unitInfo 的 `itemProgress`（逐条浅拷贝；没有时不写）。</summary>
        static List<object> ItemsProgress(Unit u)
        {
            if (u.itemProgress == null) return null;
            var list = new List<object>();
            foreach (var row in u.itemProgress)
                list.Add(row is Dictionary<string, object> rd
                    ? new Dictionary<string, object>(rd, StringComparer.Ordinal)
                    : new Dictionary<string, object>(StringComparer.Ordinal));
            return list;
        }

        static double R1(double v) => Math.Floor(v * 10 + 0.5) / 10;

        /// <summary>snapshot.js unitTuple：客户端每单位 9 元组。</summary>
        public static List<object> UnitTuple(Unit u, double t)
        {
            var sk = u.skill;
            double spMax = sk != null && !sk.noSkill ? sk.spCost : 0;
            double sp = sk != null && !sk.noSkill ? sk.sp : 0;
            if (sk != null && sk.active && sk.isTimed)
            {
                if (sk.kind == "ammo") sp = spMax * (sk.ammoLeft / Math.Max(1, Math.Max(Math.Max(sk.ammoMax, sk.ammo), sk.ammoLeft)));
                else if (!double.IsNaN(sk.timeLeft) && !double.IsInfinity(sk.timeLeft) && sk.duration > 0)
                {
                    if (spMax == 0) spMax = sk.duration;
                    sp = spMax * (sk.timeLeft / sk.duration);
                }
            }
            double maxHp = Math.Max(1, Math.Floor(u.s.maxHp + 0.5));
            // 颂乐人偶：Fever 期间成员的技力条整条替换为共享玫红条（剩余时间比例）。
            if (u.mem.TryGetValue("feverBar", out var fb) && fb is double ff)
            {
                spMax = AveMujicaFever.MAX;
                sp = spMax * Math.Max(0, Math.Min(1, ff));
            }
            object cd = u.alive ? u.countdown : null;
            double left = 1;
            if (cd is Dictionary<string, object> cdd)
            {
                double until = BattleUtil.Fin(Get(cdd, "until"), 0), from = BattleUtil.Fin(Get(cdd, "from"), 0);
                left = Math.Max(0, Math.Min(1, (until - t) / Math.Max(1e-9, until - from)));
            }
            double hp = u.alive ? Math.Min(Math.Max(1, Math.Ceiling(cd != null ? maxHp * left : u.hp)), maxHp) : 0;
            return new List<object>
            {
                (double)u.id, R2(u.x), R2(u.y), hp, maxHp, R1(sp), spMax, (double)FlagsOf(u), (double)AnimOf(u, t),
            };
        }

        /// <summary>snapshot.js animOf。</summary>
        public static int AnimOf(Unit u, double t)
        {
            if (!u.alive) return Anim.DIE;
            if (u.s.flags.TryGetValue("stun", out var st) && st) return Anim.STUN;
            if (t - u.deployedAt < Constants.DEPLOY_ANIM_TIME && u.side == "ally") return Anim.DEPLOY;
            if (t < u.skillAnimUntil) return Anim.SKILL;
            if (t - u.lastAttackAt < Constants.ATTACK_ANIM_TIME)
                return u.skill != null && u.skill.active && u.skill.kind != "passive" ? Anim.SKILL : Anim.ATTACK;
            if (u.side == "enemy" && u.moving && u.blockedBy == null) return Anim.MOVE;
            if (u.side == "ally" && u.kind == "token" && u.mem != null
                && u.mem.TryGetValue("lethaniaPursuit", out var lp) && Json.Truthy(lp)
                && u.moving && u.blocking.Count == 0) return Anim.MOVE;
            return Anim.IDLE;
        }

        /// <summary>snapshot.js ammoView。</summary>
        public static List<object> AmmoView(Unit u)
        {
            var sk = u.skill;
            if (u.side != "ally" || sk == null || !sk.active || sk.kind != "ammo") return null;
            double left = Math.Max(0, Math.Ceiling(sk.ammoLeft - 1e-9));
            return new List<object>
            {
                left, Math.Max(1, Math.Ceiling(Math.Max(sk.ammoMax, sk.ammo) - 1e-9)), left,
            };
        }

        /// <summary>snapshot.js wolfView。</summary>
        public static List<object> WolfView(Unit u)
        {
            if (u.side != "ally" || !u.mem.TryGetValue("wolfCapacity", out var capO) || !(capO is double cap) || !(cap >= 1)) return null;
            if (!u.mem.TryGetValue("shadows", out var nO) || !(nO is double n) || double.IsNaN(n) || double.IsInfinity(n)) return null;
            double max = Math.Floor(cap + 0.5);
            return new List<object> { Math.Max(0, Math.Min(max, Math.Floor(n + 0.5))), max };
        }

        /// <summary>snapshot.js negView。</summary>
        public static double? NegView(Unit u)
        {
            if (u.negFill == null) return null;
            double v = u.negFill();
            return v > 0 ? Math.Min(1, Math.Max(0.01, R2(v))) : (double?)null;
        }

        /// <summary>snapshot.js layerView。</summary>
        public static double? LayerView(Unit u)
        {
            double n = 0;
            foreach (var b in u.buffs) if (b.shieldHits > 0) n += b.shieldHits;
            return n >= 1 ? Math.Min(999, Math.Floor(n)) : (double?)null;
        }

        /// <summary>召唤物堆叠数（莫菲丝·卡尔顿的 `morphsStacks`）：给客户端官方的堆叠特效切换用；0 层不发送。</summary>
        public static double? StackView(Unit u)
        {
            if (u?.mem == null || !u.mem.TryGetValue("morphsStacks", out var sv)) return null;
            double n = sv is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : 0;
            return n >= 1 ? Math.Min(999, Math.Floor(n)) : (double?)null;
        }

        /// <summary>snapshot.js chargeView。</summary>
        public static List<object> ChargeView(Unit u)
        {
            var sk = u.skill;
            if (u.side != "ally" || sk == null || sk.noSkill || !(sk.maxCharges > 1)) return null;
            return new List<object> { Math.Max(0, Math.Min(sk.maxCharges, Math.Floor(sk.charges))), sk.maxCharges };
        }

        /// <summary>snapshot.js chargeView 之外的 mysticView（秘术师储存能量）。</summary>
        public static List<object> MysticView(Unit u)
        {
            if (u.side != "ally") return null;
            if (u.profile == null || !u.profile.storeMax.HasValue || u.profile.storeMax.Value < 1) return null;
            if (!u.trait.TryGetValue("stored", out var nO) || !(nO is double n) || n < 0 || n != Math.Floor(n)) return null;
            double max = u.profile.storeMax.Value;
            return new List<object> { Math.Min(n, max), max };
        }

        /// <summary>snapshot.js coinView（琳琅诗怀雅的技能钱袋）。</summary>
        public static List<object> CoinView(Unit u)
        {
            var sk = u.skill;
            if (u.side != "ally" || sk == null) return null;
            if (!u.mem.TryGetValue("coins", out var nO) || !(nO is double n) || n < 0 || n != Math.Floor(n)) return null;
            double max = sk.bb != null && sk.bb.TryGetValue("sp", out var spO) && spO is double sp ? sp : double.NaN;
            if (double.IsNaN(max) || max < 1 || max != Math.Floor(max)) return null;
            return new List<object> { Math.Min(n, max), max };
        }

        /// <summary>0.4 snapshot.js `moteView`：[环上的微尘数, 是否 S2 的宽半径]；最多 MOTE_MAX 枚。</summary>
        public static List<object> MoteView(Unit u)
        {
            if (u?.moteRing == null) return null;
            var v = u.moteRing();
            if (v == null || v.Length == 0 || double.IsNaN(v[0]) || double.IsInfinity(v[0])) return null;
            double n = Math.Max(0, Math.Min(9, Math.Floor(v[0])));
            if (n <= 0) return null;
            return new List<object> { n, v.Length > 1 && v[1] != 0 ? 1.0 : 0.0 };
        }

        /// <summary>snapshot.js snapshotUnits：已部署可见的 + 刚死的（DIE 动画窗口）。</summary>
        public static List<object> SnapshotUnits(List<Unit> units, double t)
        {
            var outp = new List<object>();
            foreach (var u in units)
            {
                if (u.hidden) continue;
                if (u.alive && u.deployed) outp.Add(UnitTuple(u, t));
                else if (!u.alive && t - u.deathAt < Constants.DIE_ANIM_TIME
                         && !double.IsNegativeInfinity(u.deathAt)) outp.Add(UnitTuple(u, t));
            }
            return outp;
        }

        /// <summary>状态位掩码。</summary>
        public static int FlagsOf(Unit u)
        {
            var f = u.s.flags;
            int bits = 0;
            bool blocked = u.side == "enemy" ? u.blockedBy != null : u.blocking.Count > 0;
            if (blocked) bits |= UF.BLOCKED;
            bool ff(string k) => f.TryGetValue(k, out var v) && v;
            if (ff("stun") && !ff("freeze") && !ff("sleep")) bits |= UF.STUNNED;
            if (ff("freeze")) bits |= UF.FROZEN;
            bool stealth = u.side == "enemy"
                ? (ff("stealth") && Targeting.EnemyStealthed(u)) || ff("camou")
                : ff("stealth") || ff("camou");
            if (stealth) bits |= UF.STEALTH;
            if (u.skill != null && u.skill.active && u.skill.kind != "passive") bits |= UF.SKILL;
            if (u.s.shield > 0 || u.buffs.Exists(b => b.shieldHits > 0)) bits |= UF.SHIELD;
            if (ff("invulnerable")) bits |= UF.INVULN;
            if (ff("cold")) bits |= UF.COLD;
            if (ff("sleep")) bits |= UF.SLEEP;
            if (u.motion == "FLY") bits |= UF.FLYING;
            if (u.mem.ContainsKey("feverBar")) bits |= UF.FEVER;
            return bits;
        }
    }
}
