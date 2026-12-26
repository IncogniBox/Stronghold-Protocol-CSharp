// Stronghold.Sim / CombatMetrics.cs
//
// 逐行移植自原工程 public/js/battle/metrics.js：只读战斗统计（每位干员的伤害/治疗/分伤害类型），
// 以及把多份快照按玩家合并的 `combineCombat`。原实现的 heal 用「包装 battle.heal」拿实际回复量；
// C# 里改成在 `Read()` 时读 `unit.stats.heal` 的增量（同一个计数器，`Damage.Heal` 成功后累加），
// 这样不需要给 Battle 加新的事件或改方法。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>一条合并后的统计行（`trackCombat` 的 row / `combineCombat` 的输出）。</summary>
    public sealed class CombatMetricRow
    {
        public string key;
        public object ownerId;
        public object uid;
        public string defId, name, kind;
        public double damage, healing;
        public Dictionary<string, double> types = new Dictionary<string, double>(StringComparer.Ordinal);
    }

    public sealed class CombatMetrics
    {
        public static readonly List<string> DAMAGE_TYPES = new List<string> { "phys", "arts", "true", "elemental" };

        readonly Battle _battle;
        readonly Dictionary<string, CombatMetricRow> _rows = new Dictionary<string, CombatMetricRow>(StringComparer.Ordinal);
        readonly Dictionary<Unit, double> _damageMarks = new Dictionary<Unit, double>();
        readonly Dictionary<Unit, double> _healMarks = new Dictionary<Unit, double>();
        Hook _damagedHook;
        bool _stopped;

        CombatMetrics(Battle battle)
        {
            _battle = battle;
            foreach (var u in battle.allyUnits)
            {
                _damageMarks[u] = Positive(u.stats.dmg);
                _healMarks[u] = Positive(u.stats.heal);
            }
            foreach (var u in battle.allyUnits) RowOf(u);
            _damagedHook = battle.On("damaged", (ctx, b) => OnDamaged(ctx as DamagedCtx),
                double.MaxValue, null, "combatMetrics");
        }

        /// <summary>`trackCombat(battle)`：开打前挂上（`Emit("damaged")` 的优先级与 JS 同为最高）。</summary>
        public static CombatMetrics Track(Battle battle) => new CombatMetrics(battle);

        static double Positive(double n) => !double.IsNaN(n) && !double.IsInfinity(n) && n > 0 ? n : 0;

        static double Positive(object v) => v is double d ? Positive(d) : 0;

        static double NumOf(object v) => v is double d ? d : 0;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>召唤物归到它的操作者（支持多级 ownerUnit）。</summary>
        public static Unit OperatorOf(Unit source)
        {
            var seen = new HashSet<Unit>();
            while (source != null && source.kind == "token" && source.ownerUnit != null && !seen.Contains(source))
            {
                seen.Add(source);
                source = source.ownerUnit;
            }
            return source != null && source.side == "ally" && source.ownerId != null
                && (source.kind == "op" || source.kind == "token") ? source : null;
        }

        static string KeyOf(Unit u)
        {
            var uidKey = u.uid != null
                ? "uid:" + Convert.ToString(u.uid, System.Globalization.CultureInfo.InvariantCulture)
                : "unit:" + Convert.ToString(u.id, System.Globalization.CultureInfo.InvariantCulture)
                    + ":" + (u.defId ?? "");
            return RecordDiff.Stringify(KitShared.L(u.ownerId, uidKey));
        }

        CombatMetricRow RowOf(Unit source)
        {
            var u = OperatorOf(source);
            if (u == null) return null;
            var key = KeyOf(u);
            if (!_rows.TryGetValue(key, out var row))
            {
                row = new CombatMetricRow
                {
                    key = key, ownerId = u.ownerId, uid = u.uid, defId = u.defId, name = u.name, kind = u.kind,
                };
                foreach (var t in DAMAGE_TYPES) row.types[t] = 0;
                _rows[key] = row;
            }
            return row;
        }

        void OnDamaged(DamagedCtx ctx)
        {
            if (ctx == null) return;
            var src = ctx.credit ?? ctx.source;
            if (src == null || src.side != "ally") return;
            double total = Positive(src.stats.dmg);
            _damageMarks.TryGetValue(src, out var mark);
            double delta = Positive(total - mark);
            _damageMarks[src] = total;
            var row = RowOf(src);
            if (row == null || delta == 0) return;
            row.damage += delta;
            var type = ctx.type != null && DAMAGE_TYPES.Contains(ctx.type) ? ctx.type : "true";
            row.types[type] += delta;
        }

        /// <summary>把还没读过的治疗增量并进行里（`stats.heal` 与原实现的返回值同源）。</summary>
        void SampleHeals()
        {
            if (_stopped) return;
            foreach (var u in _battle.allyUnits)
            {
                if (!_healMarks.TryGetValue(u, out var mark)) mark = 0;
                double now = Positive(u.stats.heal);
                double delta = Positive(now - mark);
                _healMarks[u] = now;
                if (delta == 0) continue;
                var row = RowOf(u);
                if (row != null) row.healing += delta;
            }
        }

        /// <summary>`read()`：这一份快照；之后可以继续读（行只增不减）。</summary>
        public Dictionary<string, object> Read()
        {
            SampleHeals();
            var rows = new List<object>();
            foreach (var r in _rows.Values)
                rows.Add(RowSnapshot(r));
            var owners = new List<object>();
            foreach (var p in _battle.players) owners.Add(p.playerId);
            return KitShared.M("seconds", Positive(_battle.time), "owners", owners, "rows", rows);
        }

        static Dictionary<string, object> RowSnapshot(CombatMetricRow r)
        {
            var types = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var t in DAMAGE_TYPES) types[t] = r.types.TryGetValue(t, out var v) ? v : 0.0;
            return KitShared.M("key", r.key, "ownerId", r.ownerId, "uid", r.uid,
                "defId", r.defId, "name", r.name, "kind", r.kind,
                "damage", r.damage, "healing", r.healing, "types", types);
        }

        /// <summary>`read.stop()`：战斗中关掉计量（已记下的行仍可读，之后不再累加）。</summary>
        public void Stop()
        {
            if (_stopped) return;
            _stopped = true;
            _battle.Off(_damagedHook);
            _damagedHook = null;
        }

        /// <summary>`combineCombat(records, ownerId)`：按玩家 + 展示名合并多份快照，附 dps/hps。</summary>
        public static Dictionary<string, object> Combine(List<object> records, object ownerId = null)
        {
            var rows = new Dictionary<string, CombatMetricRow>(StringComparer.Ordinal);
            var elapsed = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var recRaw in records ?? new List<object>())
            {
                var record = recRaw as Dictionary<string, object>;
                if (record == null) continue;
                var owners = new HashSet<string>(StringComparer.Ordinal);
                var recOwners = Get(record, "owners") as List<object> ?? new List<object>();
                foreach (var id in recOwners)
                    if (ownerId == null || Equals(id, ownerId)) owners.Add(OwnerKey(id));
                foreach (var rRaw in Get(record, "rows") as List<object> ?? new List<object>())
                {
                    var r = rRaw as Dictionary<string, object>;
                    if (r == null) continue;
                    var rid = Get(r, "ownerId");
                    if (ownerId != null && !Equals(rid, ownerId)) continue;
                    owners.Add(OwnerKey(rid));
                    var kind = Get(r, "kind") as string;
                    var name = Get(r, "name") as string;
                    var defId = Get(r, "defId") as string;
                    var shown = string.IsNullOrEmpty(name) ? defId : name;
                    // 同玩家 + 同类型 + 同展示名的不同记录（含精锐复制品）合并成一行
                    var key = RecordDiff.Stringify(KitShared.L(rid, kind, shown));
                    if (!rows.TryGetValue(key, out var row))
                    {
                        row = new CombatMetricRow
                        {
                            key = key, ownerId = rid, uid = Get(r, "uid"), kind = kind,
                        };
                        foreach (var t in DAMAGE_TYPES) row.types[t] = 0;
                        rows[key] = row;
                    }
                    // 展示用最新的那条定义
                    row.defId = defId;
                    row.name = name;
                    row.kind = kind;
                    row.damage += NumOf(Get(r, "damage"));
                    row.healing += NumOf(Get(r, "healing"));
                    var rTypes = Get(r, "types") as Dictionary<string, object>;
                    foreach (var t in DAMAGE_TYPES)
                        row.types[t] += NumOf(Get(rTypes, t));
                }
                foreach (var owner in owners)
                {
                    elapsed.TryGetValue(owner, out var cur);
                    elapsed[owner] = cur + Positive(Get(record, "seconds"));
                }
            }

            var list = new List<Dictionary<string, object>>();
            foreach (var r in rows.Values)
            {
                elapsed.TryGetValue(OwnerKey(r.ownerId), out var seconds);
                var o = RowSnapshot(r);
                o["seconds"] = seconds;
                o["dps"] = seconds > 0 ? r.damage / seconds : 0.0;
                o["hps"] = seconds > 0 ? r.healing / seconds : 0.0;
                list.Add(o);
            }
            list.Sort((a, b) =>
            {
                int c = ((double)b["damage"]).CompareTo((double)a["damage"]);
                if (c != 0) return c;
                c = ((double)b["healing"]).CompareTo((double)a["healing"]);
                if (c != 0) return c;
                return string.CompareOrdinal((string)a["key"], (string)b["key"]);
            });
            double totalDamage = 0, totalHealing = 0;
            foreach (var o in list)
            {
                totalDamage += (double)o["damage"];
                totalHealing += (double)o["healing"];
            }
            return KitShared.M("rows", list.ConvertAll(x => (object)x), "damage", totalDamage, "healing", totalHealing);
        }

        static string OwnerKey(object id)
            => id == null ? "null" : Convert.ToString(id, System.Globalization.CultureInfo.InvariantCulture);
    }
}
