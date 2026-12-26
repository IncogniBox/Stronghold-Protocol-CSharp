// Stronghold.Sim / Battle.Events.cs
//
// server/sim/battle/events.js 的**已移植片段**：fx 与 log（deploy/spawns 要用）。快照 / 场地元数据 / 结果在后续轮次补齐。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed partial class Battle
    {
        /// <summary>客户端特效事件（events.js fx）。</summary>
        public void Fx(string kind, Dictionary<string, object> p = null)
        {
            p = p ?? new Dictionary<string, object>(StringComparer.Ordinal);
            double x = p.TryGetValue("x", out var xv) ? BattleUtil.Fin(xv, 0) : 0;
            double y = p.TryGetValue("y", out var yv) ? BattleUtil.Fin(yv, 0) : 0;
            var extra = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in p)
                if (kv.Key != "x" && kv.Key != "y") extra[kv.Key] = kv.Value;
            Ev(new List<object>
            {
                "fx", kind, Math.Floor(x * 100 + 0.5) / 100, Math.Floor(y * 100 + 0.5) / 100, extra,
            });
        }

        /// <summary>诊断日志（events.js log：同一条只记一次）。</summary>
        public void Log(string msg)
        {
            string k = "log:" + msg;
            if (_errKeys.Contains(k)) return;
            _errKeys.Add(k);
            if (Json.Truthy(Get(opts, "verbose"))) log?.Invoke("[sim] " + msg);
        }

        /// <summary>截断敌人的攻击站姿（显示元数据；events.js _cutAttackStand）。</summary>
        public void CutAttackStand(Unit unit)
        {
            if (unit.side == "enemy" && !double.IsNaN(unit.atkStandUntil) && !double.IsInfinity(unit.atkStandUntil)
                && unit.atkStandUntil > time)
                unit.atkStandCutAt = time;
        }

        /// <summary>
        /// 0.4 events.js `_emitRateChanges`：本 tick 攻击间隔变过的单位各发一条 `['rate', id, seconds]`
        /// （显示用；间隔在 Unit.Recalc 里比较并置 <see cref="Unit._rateDirty"/>，这里只读）。
        /// </summary>
        public void EmitRateChanges()
        {
            if (!recordEvents) return;
            foreach (var u in units)
            {
                if (!u._rateDirty) continue;
                u._rateDirty = false;
                if (!u.alive || !u.deployed) continue;
                double iv = u.s.interval;
                if (!(iv > 0)) continue;
                double r = Math.Floor(iv * 1000 + 0.5) / 1000;
                // unitInfo 用首个 atkInterval 播种：首个变化值仍要发给客户端。
                if (u._rateSent.HasValue && u._rateSent.Value == r) continue;
                u._rateSent = r;
                Ev(new List<object> { "rate", (double)u.id, r });
            }
        }

        /// <summary>0.4 `bondTimerView`（shared/bondTimers.js 的 BOND_TIMERS + content/bonds/timers.js）。</summary>
        public List<object> BondTimerView(Unit u)
        {
            if (u == null) return new List<object>();
            return BondTimers.View(u.alive, u.deployed, u.hidden, u.side,
                u.buffs.ConvertAll(b => (b.key, b.timeLeft)),
                k => u.mem != null && u.mem.TryGetValue(k, out var sv) && sv is double sd ? sd : (double?)null,
                time,
                d =>
                {
                    var rec = ContentSupport.BondRecord(this, d.bondId);
                    var par = ContentSupport.BuffParams(rec, d.effect);
                    return KitShared.Num(par != null && par.TryGetValue(d.duration, out var dv) ? dv : null, 0);
                });
        }


        public string fieldId, stageId;

        /// <summary>客户端快照（DESIGN §8.2 b.snap）。</summary>
        public Dictionary<string, object> SnapshotAll()
        {
            var snap = new Dictionary<string, object>(StringComparer.Ordinal);
            // JS: `fieldId: this.fieldId` —— 未设置时是 undefined，序列化时整条键消失；有值时仍在第一位
            if (fieldId != null) snap["fieldId"] = fieldId;
            snap["t"] = Math.Floor(time * 1000 + 0.5) / 1000;
            snap["units"] = Snapshot.SnapshotUnits(units, time);
            snap["dp"] = players.Count > 0 ? (double)Math.Floor(players[0].dp) : 0.0;
            snap["killed"] = killed;
            snap["total"] = total;
            snap["resolved"] = Resolved;
            // 颂乐人偶：共享 Fever 条（只有该版本装了 Fever 的玩家才有；官方对局不出现这个键）。
            // 同场多人时按玩家分开给（与面板 FEVER_LIVE.byPid 同形），客户端按 myId 取自己那条；
            // 顶层仍保留一份扁平视图，兼容只认 snap.fever 的旧页面 / 单人局。
            Dictionary<string, object> feverByPid = null;
            Dictionary<string, object> feverFlat = null;
            foreach (var p in players)
            {
                if (!p.hasFever) continue;
                double fv = p.feverActive
                    ? AveMujicaFever.MAX * Math.Max(0, p.feverUntil - time) / AveMujicaFever.DURATION
                    : p.fever;
                var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["v"] = Math.Floor(Math.Max(0, Math.Min(AveMujicaFever.MAX, fv)) * 10 + 0.5) / 10,
                    ["max"] = AveMujicaFever.MAX,
                    ["active"] = p.feverActive,
                    ["full"] = p.feverFull,
                    ["notes"] = (double)p.feverNotes,
                };
                if (feverFlat == null) feverFlat = entry;
                if (players.Count > 1)
                {
                    feverByPid ??= new Dictionary<string, object>(StringComparer.Ordinal);
                    feverByPid[Convert.ToString(p.playerId, System.Globalization.CultureInfo.InvariantCulture)] = entry;
                }
            }
            if (feverFlat != null)
                // 顶层是**单独一份**（不能直接复用 entry：byPid 里引用着 entry，往 entry 里塞 byPid 会形成环）。
                snap["fever"] = feverByPid == null
                    ? feverFlat
                    : new Dictionary<string, object>(feverFlat, StringComparer.Ordinal) { ["byPid"] = feverByPid };
            if (players.Count > 1)
            {
                var dps = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var p in players) dps[Convert.ToString(p.playerId, System.Globalization.CultureInfo.InvariantCulture)] = (double)Math.Floor(p.dp);
                snap["dps"] = dps;
            }
            if (sharedBoss != null)
                snap["boss"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hp"] = Math.Max(0, Math.Floor(sharedBoss.hp + 0.5)), ["max"] = Math.Floor(sharedBoss.maxHp + 0.5),
                };
            List<object> down = null;
            foreach (var u in allyUnits)
            {
                if (!IsDown(u)) continue;
                (down ?? (down = new List<object>())).Add(new List<object>
                {
                    (double)u.id, R2(u.respawnAt),
                    R2(Math.Max(0, u.respawnAt - u.deathAt)), (double)DownState(u),
                    (double)RestTile(u)[0], (double)RestTile(u)[1],
                });
            }
            if (down != null) snap["down"] = down;
            List<object> elem = null, ammo = null, wolves = null, neg = null, motes = null, energy = null, stand = null,
                standCut = null, face = null, stacks = null;
            HashSet<double> listed = null;
            foreach (var u in units)
            {
                if (u.side == "enemy" && u.atkStandCutAt >= 0)
                {
                    double cutAt = Math.Floor(u.atkStandCutAt * 1000 + 0.5) / 1000;
                    if (listed == null)
                    {
                        listed = new HashSet<double>();
                        foreach (var t in (List<object>)snap["units"])
                            if (t is List<object> tp && tp.Count > 0 && tp[0] is double tid) listed.Add(tid);
                    }
                    if (cutAt <= (double)snap["t"] && listed.Contains(u.id))
                        (standCut ?? (standCut = new List<object>())).Add(new List<object> { (double)u.id, cutAt });
                }
                if (!u.alive || !u.deployed || u.hidden) continue;
                if (u.mem.TryGetValue("publishFacing", out var pf) && Json.Truthy(pf))
                    (face ?? (face = new List<object>())).Add(new List<object> { (double)u.id, (double)u.facing });
                double until = Math.Floor(u.atkStandUntil * 1000 + 0.5) / 1000;
                bool fear = u.s.flags.TryGetValue("fear", out var fe) && fe;
                bool stun = u.s.flags.TryGetValue("stun", out var st2) && st2;
                if (u.side == "enemy" && !fear && !stun && !double.IsNaN(until) && !double.IsInfinity(until)
                    && until > (double)snap["t"])
                    (stand ?? (stand = new List<object>())).Add(new List<object> { (double)u.id, until });
                var timers = BondTimerView(u);
                if (timers.Count > 0)
                {
                    if (!(snap.TryGetValue("bondTimers", out var bt) && bt is List<object> btl))
                    {
                        btl = new List<object>();
                        snap["bondTimers"] = btl;
                    }
                    btl.Add(new List<object> { (double)u.id, timers });
                }
                var v = Damage.ElementView(u, time);
                if (v != null)
                    (elem ?? (elem = new List<object>())).Add(new List<object> { (double)u.id, v[0], v[1], v[2], v[3] });
                var am = Snapshot.AmmoView(u);
                if (am != null) (ammo ?? (ammo = new List<object>())).Add(new List<object> { (double)u.id, am[0], am[1] });
                var wv = Snapshot.WolfView(u);
                if (wv != null) (wolves ?? (wolves = new List<object>())).Add(new List<object> { (double)u.id, wv[0], wv[1] });
                var ng = Snapshot.NegView(u);
                if (ng.HasValue) (neg ?? (neg = new List<object>())).Add(new List<object> { (double)u.id, ng.Value });
                var mo = Snapshot.MoteView(u);
                if (mo != null) (motes ?? (motes = new List<object>())).Add(new List<object> { (double)u.id, mo[0], mo[1] });
                var purse = Snapshot.CoinView(u);
                if (purse != null)
                {
                    if (!(snap.TryGetValue("coins", out var cc) && cc is List<object> cl)) { cl = new List<object>(); snap["coins"] = cl; }
                    cl.Add(new List<object> { (double)u.id, purse[0], purse[1] });
                }
                var en = Snapshot.MysticView(u);
                if (en != null) (energy ?? (energy = new List<object>())).Add(new List<object> { (double)u.id, en[0], en[1] });
                var ly = Snapshot.LayerView(u);
                if (ly.HasValue)
                {
                    if (!(snap.TryGetValue("layers", out var lc) && lc is List<object> ll)) { ll = new List<object>(); snap["layers"] = ll; }
                    ll.Add(new List<object> { (double)u.id, ly.Value });
                }
                var stk = Snapshot.StackView(u);
                if (stk.HasValue) (stacks ?? (stacks = new List<object>())).Add(new List<object> { (double)u.id, stk.Value });
                var ch = Snapshot.ChargeView(u);
                // events.js：`if (motes) snap.motes = motes;` 在循环里，紧随 charges 视图之后 —— 键的插入位置与 JS 相同。
                if (motes != null) snap["motes"] = motes;
                if (ch != null)
                {
                    if (!(snap.TryGetValue("charges", out var qc) && qc is List<object> ql)) { ql = new List<object>(); snap["charges"] = ql; }
                    ql.Add(new List<object> { (double)u.id, ch[0], ch[1] });
                }
            }
            if (elem != null) snap["elem"] = elem;
            if (ammo != null) snap["ammo"] = ammo;
            if (wolves != null) snap["wolves"] = wolves;
            if (neg != null) snap["neg"] = neg;
            if (energy != null) snap["energy"] = energy;
            if (stand != null) snap["stand"] = stand;
            if (standCut != null) snap["standCut"] = standCut;
            if (face != null) snap["face"] = face;
            if (stacks != null) snap["stacks"] = stacks;
            return snap;
        }

        static double R2(double v) => Math.Floor(v * 100 + 0.5) / 100;

        /// <summary>场地元数据（m.field）。</summary>
        public Dictionary<string, object> FieldMeta()
        {
            // 键序与 `fieldMeta()` 一致：fieldId、kind、rect、stageId、units；未设置的 id 是 undefined（丢键）
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (fieldId != null) outp["fieldId"] = fieldId;
            outp["kind"] = kind;
            var r = rect;
            if (r != null)
                outp["rect"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["r0"] = (double)r.r0, ["r1"] = (double)r.r1, ["c0"] = (double)r.c0, ["c1"] = (double)r.c1,
                };
            if (stageId != null) outp["stageId"] = stageId;
            outp["units"] = units.Where(u => (u.alive && u.deployed && !u.hidden) || IsDown(u))
                .Select(u => (object)Snapshot.UnitInfo(u)).ToList();
            return outp;
        }
    }
}
