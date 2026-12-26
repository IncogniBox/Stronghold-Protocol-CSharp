// Stronghold.Sim / Sim/Render/VfxSkillPlan.cs
//
// public/js/render/vfx/skills.js 的计划切片：hitGroups / hitOptsOf / SPAWN_LOCATIONS / mountPointName / anchorOf /
// kindOf / dirFamilies / tagCasts / skillPlan / attachUses / shotOf / planUses / entryOf / place / attackFx / lifeOf /
// skillProjectile / targetsOf / buffDuration / enemySkillsOf / planFor / slotKey，以及 秘术师 充能（CHARGE_EMITTERS /
// chargeFromIndex / chargeSource / chargePlan / chargeStep / chargeKeys）与 FX_BINDINGS 的 targetBound。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using static Stronghold.Sim.VfxSkills;

namespace Stronghold.Sim
{
    public static class VfxSkillPlan
    {
        // ---- 小工具 ---------------------------------------------------------------------------------------------------

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        /// <summary>JS 的 String(v)。</summary>
        static string JsStr(object v) => StrKey(v);

        /// <summary>模板串里的 ${v ?? ''}。</summary>
        static string JsTpl(object v) => v == null ? "" : JsStr(v);

        /// <summary>JS 的 v || ''（再转字符串）。</summary>
        static string JsStrOr(object v, string dflt) => Truthy(v) ? JsStr(v) : dflt;

        /// <summary>JS 的 Number(v)。</summary>
        static double JsNum(object v)
        {
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                var t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : double.NaN;
            }
            return double.NaN;
        }

        static bool IsList(object v) => v is List<object>;

        static List<object> DistinctOrdered(IEnumerable<object> xs)
        {
            var outp = new List<object>();
            foreach (var x in xs) if (!outp.Any(y => Equals(y, x))) outp.Add(x);
            return outp;
        }

        static bool IsExact(object v, double n) => v is double d && d == n;

        // ---- 命中组 / 挂点 / 锚点 / 类别 ------------------------------------------------------------------------------

        /// <summary>MultiHitUberEffectEmitter 的 _hitGroups 行 → 命中组。</summary>
        public static List<object> HitGroups(List<object> rows)
        {
            rows = rows ?? new List<object>();
            bool indexed = rows.Any(r => IntOf(Get(Obj(r), "group")) != null);
            if (indexed)
            {
                int n = 0;
                foreach (var rRaw in rows)
                {
                    var r = Obj(rRaw);
                    int g = IntOf(Get(r, "group")) ?? -1;
                    int gs = IntOf(Get(r, "groups")) ?? 0;
                    n = Math.Max(n, Math.Max(gs, g >= 0 ? g + 1 : 0));
                }
                var groups = new List<object>();
                for (int i = 0; i < n; i++) groups.Add(new List<object>());
                foreach (var rRaw in rows)
                {
                    var r = Obj(rRaw);
                    var g = IntOf(Get(r, "group"));
                    if (g.HasValue && g.Value >= 0 && g.Value < n) ((List<object>)groups[g.Value]).Add(rRaw);
                }
                return groups;
            }
            var outp = new List<object>();
            List<object> last = null;
            foreach (var rRaw in rows)
            {
                var k = Lc(Get(Obj(rRaw), "key"));
                if (last != null && k != null && Regex.IsMatch(k, "_range"))
                {
                    last.Add(rRaw);
                }
                else
                {
                    last = new List<object> { rRaw };
                    outp.Add(last);
                }
            }
            return outp;
        }

        /// <summary>命中组列表的播放方式（MultiHit 发射器的设置）。</summary>
        public static Dictionary<string, object> HitOptsOf(List<object> rows)
        {
            rows = rows ?? new List<object>();
            bool F(string k) => rows.Any(r =>
            {
                var v = Get(Obj(r), k);
                return IsExact(v, 1) || (v is bool b && b);
            });
            return D(
                "indexed", rows.Any(r => IntOf(Get(Obj(r), "group")) != null),
                "loop", F("useLoopHitEffect"), "random", F("useRandomHitEffect"), "once", F("oncePerTarget"));
        }

        /// <summary>ParticleEffect._spawnLocation 的名字表。</summary>
        public static readonly string[] SPAWN_LOCATIONS =
        {
            "NONE", "FOOT_POINT", "HIT_POINT", "MUZZLE_POINT", "HEAD_POINT", "GROUND_CENTER",
            "MUZZLE_POINT_WITHOUT_ROTATION", "GROUND_CENTER_WITH_ZERO_HEIGHT", "MP_SPECIAL_0", "MP_SPECIAL_1", "MP_SPECIAL_2",
            "MP_SPECIAL_3", "CAMERA", "MP_SPECIAL_4", "MP_SPECIAL_5", "MP_SPECIAL_6", "MP_SPECIAL_7", "TILE_CENTER",
            "MP_SPECIAL_8", "MP_SPECIAL_9", "MP_SPECIAL_10", "MP_SPECIAL_11", "MP_SPECIAL_12", "MP_SPECIAL_13",
            "MP_SPECIAL_14", "MP_SPECIAL_15", "GROUND_CENTER_WITH_TILE_HEIGHT", "MP_SPECIAL_16", "MP_SPECIAL_17",
            "MP_SPECIAL_18", "MP_SPECIAL_19", "MP_SPECIAL_20", "MP_SPECIAL_21", "MP_SPECIAL_22", "MP_SPECIAL_23",
            "GROUND_CENTER_WITH_HIGHLAND_HEIGHT",
        };

        static readonly string[] MP_FIXED =
        {
            "FOOT", "HIT", "MUZZLE", "HEAD", "UI", "SPECIAL_0", "SPECIAL_1", "GROUND", "SPECIAL_2", "SPECIAL_3",
        };

        /// <summary>MountPointType 名字（mountPointName）。</summary>
        public static string MountPointName(object t)
        {
            var n = IntOf(t);
            if (!n.HasValue || n.Value < 0) return null;
            if (n.Value < MP_FIXED.Length) return MP_FIXED[n.Value];
            return n.Value <= 29 ? "SPECIAL_" + (n.Value - 6).ToString(CultureInfo.InvariantCulture) : null;
        }

        /// <summary>prefab 描述符把效果放在哪：_spawnLocation、FollowMountPoint、是否循环。</summary>
        public static Dictionary<string, object> AnchorOf(object desc)
        {
            object d = Get(Obj(desc), "desc");
            if (!IsObj(d)) d = desc;
            var dd = Obj(d);
            var nodes = Get(dd, "nodes") as List<object>;
            if (dd == null || nodes == null) return null;
            Dictionary<string, object> pe = null;
            object follow = null;
            bool projectile = false;
            foreach (var nRaw in nodes)
            {
                foreach (var bRaw in Arr(Get(Obj(nRaw), "behaviours")))
                {
                    var b = Obj(bRaw);
                    if (b == null) continue;
                    var enabled = Get(b, "enabled");
                    if (enabled is bool eb && !eb) continue;
                    var cls = Get(b, "class") as string;
                    if (pe == null && (cls == "ParticleEffect" || cls == "EmptyEffect"))
                        pe = Obj(Get(b, "fields")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                    else if (cls == "ProjectileEffect") projectile = true;
                    else if (cls == "FollowMountPoint" && follow == null) follow = Get(Obj(Get(b, "fields")), "_mountPointType");
                }
            }
            var spawn = pe != null ? IntOf(Get(pe, "_spawnLocation")) : null;
            object point = null;
            if (spawn.HasValue && spawn.Value >= 0 && spawn.Value < SPAWN_LOCATIONS.Length) point = SPAWN_LOCATIONS[spawn.Value];
            object loop;
            if (pe != null) loop = Truthy(Get(pe, "_isLoop"));
            else
            {
                var stats = Get(dd, "stats") as Dictionary<string, object>;
                loop = Get(stats, "looping") is bool lb ? (object)lb : null;
            }
            return D(
                "spawn", spawn.HasValue ? (object)(double)spawn.Value : null,
                "point", point, "follow", MountPointName(follow), "loop", loop, "projectile", projectile);
        }

        /// <summary>技能记录（与 rootClass）→ plan.kind。</summary>
        public static string KindOf(Dictionary<string, object> srec, object rootClass = null)
        {
            if (srec != null && Equals(Get(srec, "skillType"), "PASSIVE")) return "passive";
            if (rootClass is string rc && Regex.IsMatch(rc, "^ReplacementSkill")) return "instant";
            if (srec == null) return Equals(rootClass, "PassiveSkill") ? "passive" : null;
            if (Equals(Get(srec, "durationType"), "AMMO")) return "ammo";
            return JsNum(Get(srec, "duration")) > 0 ? "lasting" : "instant";
        }

        /// <summary>[eff_cond] 模板（COND_BUFFS 的键）。</summary>
        static readonly HashSet<string> COND_BUFFS = new HashSet<string>(StringComparer.Ordinal)
        {
            "billro_s_1[eff_cond]", "billro_s_2[eff_cond]", "billro_s_3[eff_cond]",
        };

        /// <summary>[eff_cond] 模板 → 状态 → 该状态在主人身上保持的 buff 键（skills.js COND_BUFFS）。</summary>
        public static readonly Dictionary<string, Dictionary<string, List<object>>> COND_BUFF_STATES =
            new Dictionary<string, Dictionary<string, List<object>>>(StringComparer.Ordinal)
            {
                ["billro_s_1[eff_cond]"] = new Dictionary<string, List<object>>(StringComparer.Ordinal)
                {
                    ["charged"] = new List<object> { "billro_skill_01_buff_02", "billro_skill_01_buff_01_02" },
                    ["on"] = new List<object> { "billro_skill_01_buff_01_02" },
                    ["full"] = new List<object> { "billro_skill_01_buff_02", "billro_skill_01_buff_01_02" },
                    ["ready"] = new List<object> { "billro_skill_01_buff_01" },
                },
                ["billro_s_2[eff_cond]"] = new Dictionary<string, List<object>>(StringComparer.Ordinal)
                {
                    ["charged"] = new List<object> { "billro_skill_02_buff_02", "billro_skill_02_buff_01_02" },
                    ["on"] = new List<object> { "billro_skill_02_buff_01_02" },
                    ["full"] = new List<object> { "billro_skill_02_buff_02", "billro_skill_02_buff_01_02" },
                    ["ready"] = new List<object> { "billro_skill_02_buff_01" },
                },
                ["billro_s_3[eff_cond]"] = new Dictionary<string, List<object>>(StringComparer.Ordinal)
                {
                    ["charged"] = new List<object>
                    {
                        "billro_skill_03_buff_01_02", "billro_skill_03_buff_01_01_02",
                        "billro_skill_03_buff_02_02", "billro_skill_03_buff_02_01",
                    },
                    ["on"] = new List<object> { "billro_skill_03_buff_02_01", "billro_skill_03_buff_01_01_02" },
                    ["full"] = new List<object> { "billro_skill_03_buff_01_02", "billro_skill_03_buff_01_01_02" },
                    ["ready"] = new List<object> { "billro_skill_03_buff_01_01" },
                },
            };

        /// <summary>充能技能此刻的 [eff_cond] 状态（condState）：charged / on / full / ready / null。</summary>
        public static string CondState(bool on, bool charged, object charges)
        {
            if (on) return charged ? "charged" : "on";
            double n = 0;
            if (charges is List<object> list && list.Count > 0) n = JsNum(list[0]);
            return n >= 2 ? "full" : n >= 1 ? "ready" : null;
        }

        static readonly HashSet<string> PULSE = new HashSet<string>(StringComparer.Ordinal)
        {
            "tick", "channel-hit", "hit-no-attack",
        };

        static readonly Regex DIR_SUFFIX = new Regex("^(.*?)_(up|down|left|right|back|front)$", RegexOptions.CultureInvariant);

        /// <summary>同一 buff 模板动作的朝向变体合并成一个带 slots 的 use。</summary>
        public static List<object> DirFamilies(List<object> uses)
        {
            if (uses == null || uses.Count < 2) return uses ?? new List<object>();
            var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var order = new List<string>();
            for (int i = 0; i < uses.Count; i++)
            {
                var u = Obj(uses[i]);
                if (u == null) continue;
                if (Truthy(Get(u, "ability"))) continue;
                if (!(Get(u, "keys") is List<object> keys) || keys.Count != 1) continue;
                if (Get(u, "slots") is List<object> slots0 && slots0.Any(Truthy)) continue;
                var g = string.Join("|", new[] { "from", "event", "action", "buff", "node", "on", "role", "mode" }
                    .Select(k => { var v = Get(u, k); return v == null ? "" : JsStr(v); }));
                if (!groups.TryGetValue(g, out var list)) { list = new List<int>(); groups[g] = list; order.Add(g); }
                list.Add(i);
            }
            var repl = new Dictionary<int, Dictionary<string, object>>();
            var drop = new HashSet<int>();
            foreach (var g in order)
            {
                var list = groups[g];
                if (list.Count < 2) continue;
                var fams = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
                var famOrder = new List<string>();
                foreach (var i in list)
                {
                    var k = Lc(((List<object>)Get(Obj(uses[i]), "keys"))[0]);
                    Match m = k != null ? DIR_SUFFIX.Match(k) : null;
                    var bas = m != null && m.Success ? m.Groups[1].Value : k;
                    if (string.IsNullOrEmpty(bas)) continue;
                    if (!fams.TryGetValue(bas, out var f))
                    {
                        f = new Dictionary<string, int>(StringComparer.Ordinal);
                        fams[bas] = f;
                        famOrder.Add(bas);
                    }
                    var dir = m != null && m.Success ? m.Groups[2].Value : "plain";
                    if (!f.ContainsKey(dir)) f[dir] = i;
                }
                foreach (var bas in famOrder)
                {
                    var f = fams[bas];
                    if (f.Count < 2 || !f.Keys.Any(dir => dir != "plain")) continue;
                    string KeyOf(string dir) => f.TryGetValue(dir, out var idx)
                        ? Lc(((List<object>)Get(Obj(uses[idx]), "keys"))[0]) : null;
                    var def = KeyOf("plain") ?? KeyOf("front");
                    var slots = new List<object>
                    {
                        KeyOf("up") ?? KeyOf("back") ?? def,
                        KeyOf("right") ?? def,
                        KeyOf("down") ?? def,
                        KeyOf("left") ?? def,
                    };
                    int first = f.Values.Min();
                    var copy = new Dictionary<string, object>(Obj(uses[first]), StringComparer.Ordinal)
                    {
                        ["keys"] = new List<object> { def ?? slots.FirstOrDefault(Truthy) },
                        ["slots"] = slots,
                        ["directionType"] = 5.0,
                        ["dirBy"] = "name",
                    };
                    repl[first] = copy;
                    foreach (var i in f.Values) if (i != first) drop.Add(i);
                }
            }
            if (repl.Count == 0) return uses;
            var outp = new List<object>();
            for (int i = 0; i < uses.Count; i++)
            {
                if (repl.TryGetValue(i, out var r)) outp.Add(r);
                else if (drop.Contains(i)) { }
                else outp.Add(uses[i]);
            }
            return outp;
        }

        static readonly Regex END_ATTACK = new Regex("^(?:Final|End)(?:[A-Za-z0-9_]*)?$", RegexOptions.CultureInvariant);

        /// <summary>技能的自身施放：when 'end'（最终攻击）/ 'start'（序列技能开场）。</summary>
        static void TagCasts(Dictionary<string, object> plan, Dictionary<string, object> skill)
        {
            var kind = Get(plan, "kind") as string;
            var once = Get(plan, "kind") != null && kind != "instant"
                && Regex.IsMatch(JsStrOr(Get(skill, "rootAbility"), ""), "Sequence");
            foreach (var aRaw in Arr(Get(plan, "attacks")))
            {
                var a = Obj(aRaw);
                var node = JsStrOr(Get(a, "node"), "");
                var cast = Arr(Get(a, "cast"));
                if (END_ATTACK.IsMatch(node) || (cast.Count > 0 && cast.All(e => Equals(Get(Obj(e), "role"), "end"))))
                    a["when"] = "end";
                else if (once) a["when"] = "start";
            }
        }

        // ---- 计划 -----------------------------------------------------------------------------------------------------

        public sealed class SkillPlanOpts
        {
            public Dictionary<string, object> rec;
            public Func<string, object> describe;
            public bool hasMode;
            public string mode;
            public bool modeAll;
        }

        /// <summary>一个技能的计划（skillPlan）。</summary>
        public static Dictionary<string, object> SkillPlan(Dictionary<string, object> idx, object unitKey, object skillId,
            SkillPlanOpts opts = null)
        {
            opts = opts ?? new SkillPlanOpts();
            var id = Lc(skillId);
            var plan = EmptyPlan(Truthy(unitKey) ? unitKey : null, id);
            plan["kind"] = KindOf(opts.rec);
            var units = Get(idx, "units") as Dictionary<string, object>;
            var un = Truthy(unitKey) && units != null && units.TryGetValue(StrKey(unitKey), out var uv) ? Obj(uv) : null;
            Dictionary<string, object> skill = null;
            if (id != null)
            {
                if (Get(un, "skills") is Dictionary<string, object> us && us.TryGetValue(id, out var sv) && Truthy(sv))
                    skill = Obj(sv);
                if (skill == null && Get(idx, "skills") is Dictionary<string, object> xs
                    && xs.TryGetValue(id, out var sv2) && Truthy(sv2))
                    skill = Obj(sv2);
            }
            if (skill == null) return plan;
            plan["kind"] = KindOf(opts.rec, Get(skill, "rootClass"));
            var attach = new List<object>();
            var modeIdx = IntOf(Get(skill, "mode"));
            if (modeIdx.HasValue)
            {
                plan["mode"] = (double)modeIdx.Value;
                var modes = Get(un, "modes") as List<object>;
                var modeObj = modes != null && modeIdx.Value >= 0 && modeIdx.Value < modes.Count
                    ? Obj(modes[modeIdx.Value]) : null;
                plan["modeName"] = Get(modeObj, "name") ?? null;
                attach = AttachUses(modeObj);
            }
            var rootClass = Get(skill, "rootClass");
            if (rootClass is string rcs && rcs.Length > 0) plan["rootClass"] = rcs;
            var projs = Get(idx, "projectiles") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var planProjs = (List<object>)plan["projectiles"];
            foreach (var kRaw in Arr(Get(skill, "projectiles")))
            {
                var kk = Lc(kRaw);
                if (kk != null && projs.TryGetValue(kk, out var pv) && Truthy(pv) && !planProjs.Contains(kk))
                    planProjs.Add(kk);
            }
            var uses = Arr(Get(skill, "uses"));
            if (Equals(id, "skchr_yu_3"))
            {
                uses = uses.Where(u => !(Get(Obj(u), "keys") is List<object> ks
                    && ks.Any(k => Regex.IsMatch(JsStr(k), "^yu_skill3_annex_0[12]$", RegexOptions.IgnoreCase)))).ToList();
                ((List<object>)plan["unmapped"]).Add(D(
                    "key", "yu_skill3_annex_01", "role", "hit", "reason", "bound",
                    "from", "ProjectileProbElimateBehaviour._effectOnEliminatePos"));
                ((List<object>)plan["unmapped"]).Add(D(
                    "key", "yu_skill3_annex_02", "role", "trigger", "reason", "conditional",
                    "from", "GlobalAuraAbility._buffs"));
            }
            var allUses = new List<object>(uses);
            allUses.AddRange(attach);
            PlanUses(idx, plan, allUses, new PlanUsesOpts
            {
                abilities = Get(skill, "abilities") as List<object>,
                describe = opts.describe,
                mode = opts.hasMode ? opts.mode : "Default",
                modeAll = opts.modeAll,
            });
            if (Equals(id, "skchr_yu_3"))
                foreach (var role in new[] { "start", "loop", "range" })
                    foreach (var eRaw in (List<object>)plan[role])
                    {
                        var e = Obj(eRaw);
                        if (Equals(Get(e, "key"), "yu_skill3_range_01_source"))
                        {
                            e["hold"] = "skill";
                            e["loop"] = true;
                        }
                    }
            var bound = TargetBound(id);
            if (bound.Count > 0)
                foreach (var role in new[] { "start", "loop", "range", "end" })
                {
                    var kept = new List<object>();
                    foreach (var eRaw in (List<object>)plan[role])
                    {
                        var e = Obj(eRaw);
                        if (Get(e, "key") is string ek && bound.Contains(ek))
                            ((List<object>)plan["unmapped"]).Add(D(
                                "key", ek, "role", Get(e, "role"), "reason", "bound", "from", Get(e, "from")));
                        else kept.Add(eRaw);
                    }
                    plan[role] = kept;
                }
            if (opts.rec != null) TagCasts(plan, skill);
            return plan;
        }

        /// <summary>技能切到的模式的 attach 行（AttachEffectOptions）。</summary>
        public static List<object> AttachUses(Dictionary<string, object> mode)
        {
            var outp = new List<object>();
            void Walk(object aRaw, int depth)
            {
                var a = Obj(aRaw);
                if (a == null || depth > 4) return;
                foreach (var rRaw in Arr(Get(a, "attach")))
                {
                    var r = Obj(rRaw);
                    if (r == null) continue;
                    var oad = Get(r, "onlyAttachOnDummy");
                    if (IsExact(oad, 1) || (oad is bool ob && ob)) continue;
                    var keys = Arr(Get(r, "effects")).Select(x => Lc(x)).Where(x => !string.IsNullOrEmpty(x)).Take(1);
                    foreach (var k in keys)
                        outp.Add(D(
                            "role", Regex.IsMatch(k, "_range") ? "range" : "loop",
                            "keys", new List<object> { k }, "from", "Attack.attach",
                            "node", Get(a, "node") ?? null));
                }
                foreach (var sub in Arr(Get(a, "abilities"))) Walk(sub, depth + 1);
            }
            if (mode != null)
            {
                var attack = Get(mode, "attack");
                Walk(attack, 0);
                if (!ReferenceEquals(Get(mode, "combat"), attack)) Walk(Get(mode, "combat"), 0);
            }
            return outp;
        }

        /// <summary>攻击能力的射出点与后续弹（shotOf）。</summary>
        public static Dictionary<string, object> ShotOf(Dictionary<string, object> ab,
            Dictionary<string, object> projs = null)
        {
            if (ab == null) return null;
            projs = projs ?? new Dictionary<string, object>(StringComparer.Ordinal);
            string KeyOk(object k)
            {
                var kk = Lc(k);
                return kk != null && projs.TryGetValue(kk, out var pv) && Truthy(pv) ? kk : null;
            }
            var mount = MountPointType(Get(ab, "mount"));
            var group = new List<object>();
            var mg = Get(ab, "mountGroup");
            if (IsObj(mg) && Get(Obj(mg), "mounts") is List<object> mounts)
                foreach (var m in mounts)
                {
                    var t = MountPointType(m);
                    if (t.HasValue) group.Add(t.Value);
                }
            var timesQ = IntOf(Get(ab, "additionalTimes"));
            int times = timesQ.HasValue && timesQ.Value > 0 ? Math.Min(12, timesQ.Value) : 0;
            List<object> extra;
            if (Get(ab, "additionalProjectiles") is List<object> ap) extra = ap;
            else if (Get(ab, "additionalProjectile") is List<object> ap2) extra = ap2;
            else if (Get(ab, "additionalProjectile") != null) extra = new List<object> { Get(ab, "additionalProjectile") };
            else extra = new List<object>();
            var additional = extra.Select(x => (object)KeyOk(x)).ToList();
            var delta = JsNum(Get(ab, "triggerDelta"));
            var shot = D(
                "mount", mount.HasValue && mount.Value != 2 ? (object)mount.Value : null,
                "mountGroup", group.Count > 0
                    ? D("random", Equals(Get(Obj(mg), "loop"), "RANDOM"), "mounts", group)
                    : null,
                "times", (double)times,
                "delta", delta > 0 ? Math.Min(2, delta) : 0.0,
                "additional", additional.Count > 1 ? additional
                    : additional.Count == 1 ? Enumerable.Repeat(additional[0], times).ToList()
                    : new List<object>());
            return Get(shot, "mount") == null && Get(shot, "mountGroup") == null && times == 0 ? null : shot;
        }

        sealed class AttackRec
        {
            public object node, ability, projectile;
            public Dictionary<string, object> shot;
            public readonly List<object> cast = new List<object>(), range = new List<object>(), aim = new List<object>(),
                all = new List<object>(), grouped = new List<object>();
        }

        public sealed class PlanUsesOpts
        {
            public string mode = "Default";
            public bool modeAll;
            public List<object> abilities;
            public Func<string, object> describe;
        }

        static readonly HashSet<string> START_EVENTS = new HashSet<string>(StringComparer.Ordinal)
        {
            "ON_BUFF_START", "ON_BUFF_ENABLE", "ON_BUFF_LATE_ENABLE", "ON_SKILL_START", "ON_TOGGLE_SKILL_START",
        };

        static readonly HashSet<string> END_EVENTS = new HashSet<string>(StringComparer.Ordinal)
        {
            "ON_BUFF_FINISH", "ON_BUFF_DISABLE", "ON_SKILL_FINISH",
        };

        static readonly HashSet<string> HIT_EVENTS = new HashSet<string>(StringComparer.Ordinal)
        {
            "ON_OUTPUT_DAMAGE", "ON_AFTER_OUTPUT_DAMAGE", "ON_ABILITY_CAST_ON_TARGET", "ON_OUTPUT_ATK_OR_HEAL",
            "ON_OUTPUT_ATK_OR_HEAL_EACH_SPELL", "ON_AFTER_ATTACK", "ON_AFTER_OUTPUT_HEAL", "ON_AFTER_OUTPUT_ELEMENT_DAMAGE",
        };

        static readonly HashSet<string> CAST_EVENTS = new HashSet<string>(StringComparer.Ordinal)
        {
            "ON_ABILITY_START", "ON_ABILITY_SPELL_ON", "ON_BEFORE_ABILITY_SPELL_ON", "ON_BEFORE_ATTACK",
        };

        static readonly Regex PATH_FIELD = new Regex(
            "\\.(_lineEffectKey|_startPointEffectKey|_waypointEffectKey|_endPointEffectKey|_edgeLineRendererEffectKey)$",
            RegexOptions.CultureInvariant);
        static readonly Regex TILE_FIELD = new Regex("\\._tileEffectKey$", RegexOptions.CultureInvariant);
        const string HOOK = "._hookEffectAfterFirstAttack";

        static bool IsAttack(object a) => a is string s
            && Regex.IsMatch(s, "Attack|Heal", RegexOptions.CultureInvariant)
            && !Regex.IsMatch(s, "^Channeling", RegexOptions.CultureInvariant);

        static bool IsChannel(object a) => a is string s && s.StartsWith("Channeling", StringComparison.Ordinal);

        static bool IsLong(object a) => a is string s
            && (Regex.IsMatch(s, "^(Active(OneOf)?BuffAbility|BuffDuring|Passive|ToggleablePassive)", RegexOptions.CultureInvariant)
                || Regex.IsMatch(s, "Aura", RegexOptions.CultureInvariant));

        /// <summary>把一组 uses 填进 plan（planUses）。</summary>
        public static Dictionary<string, object> PlanUses(Dictionary<string, object> idx, Dictionary<string, object> plan,
            List<object> uses, PlanUsesOpts opts = null)
        {
            opts = opts ?? new PlanUsesOpts();
            var prefabs = Get(idx, "prefabs") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var projs = Get(idx, "projectiles") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var attacks = new Dictionary<string, AttackRec>(StringComparer.Ordinal);
            var attackOrder = new List<AttackRec>();
            AttackRec AttackOf(Dictionary<string, object> u)
            {
                var key = JsTpl(Get(u, "node")) + "|" + JsStr(Get(u, "ability"));
                if (!attacks.TryGetValue(key, out var a))
                {
                    a = new AttackRec { node = Get(u, "node") ?? null, ability = Get(u, "ability") };
                    attacks[key] = a;
                    attackOrder.Add(a);
                }
                var pk = Lc(Get(u, "projectileKey"));
                if (a.projectile == null && pk != null && projs.TryGetValue(pk, out var pv) && Truthy(pv)) a.projectile = pk;
                return a;
            }
            var eachHit = new List<object>();
            void Miss(object key, object role, string reason, Dictionary<string, object> u)
                => ((List<object>)plan["unmapped"]).Add(D("key", key, "role", role, "reason", reason, "from", Get(u, "from")));

            var mode = opts.modeAll ? null : opts.mode ?? "Default";
            uses = DirFamilies(uses);
            for (int i = 0; i < uses.Count; i++)
            {
                var u = Obj(uses[i]);
                if (u == null || !(Get(u, "keys") is List<object> keysList)) continue;
                var uMode = Get(u, "mode");
                if (mode != null && uMode is string um && um != mode) continue;
                object role = Get(u, "role");
                var from = Get(u, "from") as string;
                bool hook = from != null && from.EndsWith(HOOK, StringComparison.Ordinal);
                var next = i + 1 < uses.Count ? Obj(uses[i + 1]) : null;
                bool hooked = !hook && Equals(Get(next, "from"), JsTpl(Get(u, "from")) + HOOK)
                    && Equals(Get(next, "node"), Get(u, "node"));
                bool directional = Get(u, "slots") is List<object> uslots && uslots.Any(Truthy);
                var keyList = directional ? keysList.Take(1).ToList() : keysList;
                foreach (var key0 in keyList)
                {
                    var key = Lc(key0);
                    if (key == null) continue;
                    if (!prefabs.TryGetValue(key, out var pv) || !Truthy(pv))
                    {
                        Miss(key, role, "no-prefab", u);
                        continue;
                    }
                    var e = EntryOf(key, role, u, prefabs, opts.describe);
                    if (hook) e["afterFirst"] = true;
                    if (hooked) e["firstOnly"] = true;
                    var placed = Place(plan, e, u, AttackOf, eachHit);
                    if (placed != null)
                    {
                        Miss(key, role, placed, u);
                        if (Equals(Get(u, "dirBy"), "name"))
                            foreach (var s in DistinctOrdered(Arr(Get(e, "slots"))))
                                if (Truthy(s) && !Equals(s, key)) Miss(s, role, placed, u);
                        if (PULSE.Contains(placed))
                        {
                            var copy = new Dictionary<string, object>(e, StringComparer.Ordinal)
                            {
                                ["at"] = placed == "tick" && !Equals(Get(e, "on"), "targets") ? "owner" : "target",
                                ["hold"] = OneShotHold(e),
                                ["reason"] = placed,
                            };
                            ((List<object>)plan["pulse"]).Add(copy);
                        }
                    }
                }
            }
            foreach (var abRaw in Arr(opts.abilities))
            {
                var ab = Obj(abRaw);
                if (ab == null || !IsAttack(Get(ab, "class"))) continue;
                var key = JsTpl(Get(ab, "node")) + "|" + JsStr(Get(ab, "class"));
                var pk = Lc(Get(ab, "projectileKey"));
                if (!attacks.TryGetValue(key, out var a))
                {
                    if (!(pk != null && projs.TryGetValue(pk, out var pv0) && Truthy(pv0))) continue;
                    a = new AttackRec { node = Get(ab, "node") ?? null, ability = Get(ab, "class") };
                    attacks[key] = a;
                    attackOrder.Add(a);
                }
                if (a.projectile == null && pk != null && projs.TryGetValue(pk, out var pv1) && Truthy(pv1)) a.projectile = pk;
                if (a.shot == null) a.shot = ShotOf(ab, projs);
            }
            foreach (var a in attackOrder)
            {
                var groups = HitGroups(a.grouped);
                var hitOpts = HitOptsOf(a.grouped);
                bool keep = a.grouped.Any(e =>
                {
                    var v = Get(Obj(e), "keepBaseHitEffect");
                    return IsExact(v, 1) || (v is bool b && b);
                });
                var all = groups.Count > 0 && !keep
                    ? a.all.Where(e => !Equals(Get(Obj(e), "from"), "MultiHitUberEffectEmitter._hitEffects")).ToList()
                    : a.all;
                List<object> hit;
                if (groups.Count > 0)
                    hit = groups.Select(g => (object)new List<object>(((List<object>)g).Concat(all)).ToList()).ToList();
                else
                    hit = new List<object> { all };
                bool indexed = (bool)hitOpts["indexed"];
                ((List<object>)plan["attacks"]).Add(D(
                    "node", a.node, "ability", a.ability, "cast", a.cast, "range", a.range, "aim", a.aim,
                    "hit", indexed ? hit : hit.Where(g => ((List<object>)g).Count > 0).ToList(),
                    "hitOpts", hitOpts, "projectile", a.projectile, "shot", a.shot));
            }
            ((Dictionary<string, object>)plan["each"])["hit"] = new List<object> { eachHit };
            return plan;
        }

        static Dictionary<string, object> EntryOf(string key, object role, Dictionary<string, object> u,
            Dictionary<string, object> prefabs, Func<string, object> describe)
        {
            var sum = Obj(prefabs[key]);
            var e = D(
                "key", key, "role", role, "at", "owner", "loop", Truthy(Get(sum, "looping")),
                "hold", null, "from", Get(u, "from"));
            foreach (var f in new[]
                     {
                         "node", "ability", "list", "startEvent", "endEvent", "directionType", "event", "action", "buff",
                         "on", "group", "groups", "anim", "useLoopHitEffect", "useRandomHitEffect", "keepBaseHitEffect",
                         "oncePerTarget", "mode", "life", "projectileKey",
                     })
            {
                var v = Get(u, f);
                if (v != null) e[f] = v;
            }
            var spawn = IntOf(Get(sum, "spawn"));
            if (spawn.HasValue)
                e["point"] = spawn.Value >= 0 && spawn.Value < SPAWN_LOCATIONS.Length
                    ? (object)SPAWN_LOCATIONS[spawn.Value] : null;
            var follow = IntOf(Get(sum, "follow"));
            if (follow.HasValue) e["follow"] = MountPointName((double)follow.Value);
            if (Get(u, "slots") is List<object> uslots && uslots.Count > 0)
                e["slots"] = uslots.Select(x =>
                {
                    var k = Lc(x);
                    return k != null && prefabs.TryGetValue(k, out var pv) && Truthy(pv) ? (object)k : null;
                }).ToList();
            if (Equals(Get(u, "by"), "name")) e["byName"] = true;
            if (Regex.IsMatch(JsStrOr(Get(u, "from"), ""), "AppearSkill\\._overrideStartEffect$",
                    RegexOptions.CultureInvariant)) e["birth"] = true;
            if (describe != null)
            {
                var a = AnchorOf(describe(key));
                if (a != null)
                {
                    e["point"] = Get(a, "point");
                    e["follow"] = Get(a, "follow");
                }
            }
            return e;
        }

        static object OneShotHold(Dictionary<string, object> e) => Truthy(Get(e, "loop")) ? "cast" : null;

        static List<object> EachCast(Dictionary<string, object> plan)
            => (List<object>)((Dictionary<string, object>)plan["each"])["cast"];

        /// <summary>把一个 entry 放进 plan；返回 unmapped 原因，放好时 null。</summary>
        static string Place(Dictionary<string, object> plan, Dictionary<string, object> e, Dictionary<string, object> u,
            Func<Dictionary<string, object>, AttackRec> attackOf, List<object> eachHit)
        {
            var role = Get(e, "role");
            if (Equals(role, "other")) return "other";
            if (PATH_FIELD.IsMatch(JsStr(Get(u, "from")))) return "path";
            if (TILE_FIELD.IsMatch(JsStr(Get(u, "from")))) return "tiles";
            if (Equals(role, "ready"))
            {
                e["hold"] = "ready";
                ((List<object>)plan["ready"]).Add(e);
                return null;
            }
            var ability = Get(u, "ability");
            if (Truthy(ability))
            {
                bool held = IsBoolFalse(Get(u, "oneshot")) || Equals(role, "loop");
                if (IsAttack(ability))
                {
                    var a = attackOf(u);
                    if (Equals(role, "hit"))
                    {
                        e["at"] = "target";
                        e["hold"] = held ? "cast" : OneShotHold(e);
                        if (Equals(Get(u, "list"), "castTarget") || Equals(Get(u, "list"), "inputTarget")) a.aim.Add(e);
                        else if (Regex.IsMatch(JsStr(Get(u, "from")), "_hitGroups$", RegexOptions.CultureInvariant)) a.grouped.Add(e);
                        else a.all.Add(e);
                        return null;
                    }
                    e["hold"] = held ? "cast" : OneShotHold(e);
                    if (Equals(role, "range")) a.range.Add(e);
                    else a.cast.Add(e);
                    return null;
                }
                if (Equals(role, "hit")) return IsChannel(ability) ? "channel-hit" : "hit-no-attack";
                bool skillLong = IsChannel(ability) || (IsLong(ability) && !Equals(Get(u, "endEvent"), "ON_CAST_END"));
                if (Equals(role, "range"))
                {
                    e["hold"] = held ? (skillLong ? "skill" : "cast") : OneShotHold(e);
                    ((List<object>)plan["range"]).Add(e);
                    return null;
                }
                if (Equals(role, "end"))
                {
                    e["hold"] = OneShotHold(e);
                    ((List<object>)plan["end"]).Add(e);
                    return null;
                }
                if (held && skillLong)
                {
                    e["hold"] = "skill";
                    ((List<object>)plan["loop"]).Add(e);
                    return null;
                }
                if (Equals(role, "loop") || Equals(role, "start"))
                {
                    e["hold"] = held ? "cast" : OneShotHold(e);
                    ((List<object>)plan["start"]).Add(e);
                    return null;
                }
                if (Equals(role, "cast"))
                {
                    e["hold"] = OneShotHold(e);
                    EachCast(plan).Add(e);
                    return null;
                }
                return "other";
            }
            var action = Get(e, "action");
            if (Equals(action, "CreateBuffToToken") || Equals(Get(u, "on"), "token")
                || Regex.IsMatch(JsStr(Get(u, "from")), "_buffsToToken", RegexOptions.CultureInvariant)) return "token";
            bool onTargets = Equals(Get(u, "on"), "targets");
            var ev = Get(u, "event");
            if (Truthy(ev) && !(ev is string evStart && START_EVENTS.Contains(evStart)))
            {
                if (ev is string evEnd && END_EVENTS.Contains(evEnd))
                {
                    if (Equals(role, "loop")) return "after-end";
                    if (onTargets)
                    {
                        e["at"] = "targets";
                        e["hold"] = OneShotHold(e);
                        ((List<object>)plan["targets"]).Add(e);
                        return null;
                    }
                    e["hold"] = OneShotHold(e);
                    ((List<object>)plan["end"]).Add(e);
                    return null;
                }
                if (Equals(ev, "ON_TAKE_DAMAGE"))
                {
                    if (onTargets) return "conditional";
                    e["hold"] = OneShotHold(e);
                    ((List<object>)plan["trigger"]).Add(e);
                    return null;
                }
                if (ev is string evHit && HIT_EVENTS.Contains(evHit) && Equals(role, "hit"))
                {
                    e["at"] = "target";
                    e["hold"] = OneShotHold(e);
                    eachHit.Add(e);
                    return null;
                }
                if (ev is string evCast && CAST_EVENTS.Contains(evCast) && !Equals(role, "loop"))
                {
                    e["hold"] = OneShotHold(e);
                    EachCast(plan).Add(e);
                    return null;
                }
                if (Equals(ev, "ON_BUFF_TRIGGER") && !Regex.IsMatch(JsStrOr(action, ""), "^CreateBuff",
                        RegexOptions.CultureInvariant)) return "tick";
                if (Equals(ev, "ON_BUFF_TRIGGER") && Equals(role, "loop")
                    && Get(u, "buff") is string buff && COND_BUFFS.Contains(buff))
                {
                    e["hold"] = "cond";
                    ((List<object>)plan["cond"]).Add(e);
                    return null;
                }
                return "conditional";
            }
            if (Equals(role, "hit"))
            {
                if (Regex.IsMatch(JsStr(Get(u, "from")), "(ChannelingEffect[A-Za-z0-9_]*Emitter)\\.",
                        RegexOptions.CultureInvariant)) return "channel-hit";
                e["at"] = "target";
                e["hold"] = OneShotHold(e);
                eachHit.Add(e);
                return null;
            }
            if (Equals(role, "cast"))
            {
                e["hold"] = OneShotHold(e);
                EachCast(plan).Add(e);
                return null;
            }
            if (Equals(role, "trigger")) return "conditional";
            if (onTargets)
            {
                e["at"] = "targets";
                e["hold"] = Equals(role, "loop") ? "skill" : OneShotHold(e);
                ((List<object>)plan["targets"]).Add(e);
                return null;
            }
            if (Equals(role, "loop"))
            {
                e["hold"] = "skill";
                ((List<object>)plan["loop"]).Add(e);
                return null;
            }
            if (Equals(role, "start"))
            {
                e["hold"] = Truthy(Get(e, "loop")) ? "skill" : null;
                ((List<object>)plan["start"]).Add(e);
                return null;
            }
            if (Equals(role, "end"))
            {
                e["hold"] = OneShotHold(e);
                ((List<object>)plan["end"]).Add(e);
                return null;
            }
            if (Equals(role, "range"))
            {
                e["hold"] = Truthy(Get(e, "loop")) ? "skill" : null;
                ((List<object>)plan["range"]).Add(e);
                return null;
            }
            return "other";
        }

        static bool IsBoolFalse(object v) => v is bool b && !b;

        // ---- 攻击效果 / 生命 / 弹道 / 目标 / 持续时间 / 敌人技能 / 一次调用 --------------------------------------------

        /// <summary>技能在时，一次攻击的效果（attackFx）。</summary>
        public static Dictionary<string, object> AttackFx(Dictionary<string, object> plan, bool heal = false, bool ranged = false)
        {
            var list = Arr(Get(plan, "attacks"));
            var want = heal ? "Heal" : ranged ? "Ranged" : "Melee";
            Dictionary<string, object> a = null;
            foreach (var xRaw in list)
            {
                var x = Obj(xRaw);
                if (Regex.IsMatch(JsStr(Get(x, "ability")), want, RegexOptions.CultureInvariant)) { a = x; break; }
            }
            if (a == null && !heal)
                foreach (var xRaw in list)
                {
                    var x = Obj(xRaw);
                    if (!Regex.IsMatch(JsStr(Get(x, "ability")), "Heal", RegexOptions.CultureInvariant)) { a = x; break; }
                }
            if (a == null && list.Count > 0) a = Obj(list[0]);
            var each = Get(plan, "each") as Dictionary<string, object>
                ?? D("cast", new List<object>(), "hit", new List<object> { new List<object>() });
            var eh = Arr(Get(each, "hit"));
            var extra = eh.Count > 0 ? Arr(eh[0]) : new List<object>();
            var aHit = Arr(Get(a, "hit"));
            var groups = a != null && aHit.Count > 0
                ? aHit.Select(g => (object)new List<object>(Arr(g).Concat(extra)).ToList()).ToList()
                : new List<object> { extra };
            var hitOpts = a != null && Get(a, "hitOpts") != null
                ? (Dictionary<string, object>)Get(a, "hitOpts")
                : D("indexed", false, "loop", false, "random", false, "once", false);
            var cast = new List<object>(a != null ? Arr(Get(a, "cast")) : new List<object>());
            cast.AddRange(Arr(Get(each, "cast")));
            bool indexed = (bool)hitOpts["indexed"];
            var projectile = Get(a, "projectile");
            return D(
                "node", a != null ? Get(a, "node") : null,
                "ability", a != null ? Get(a, "ability") : null,
                "cast", cast,
                "range", a != null ? Arr(Get(a, "range")) : new List<object>(),
                "aim", a != null ? Arr(Get(a, "aim")) : new List<object>(),
                "hit", indexed ? groups : groups.Where(g => ((List<object>)g).Count > 0).ToList(),
                "hitOpts", hitOpts,
                "projectile", Truthy(projectile) ? projectile : null,
                "shot", Get(a, "shot"));
        }

        /// <summary>一个 buff（index v3 life）持续多久（lifeOf）。</summary>
        public static Dictionary<string, object> LifeOf(object life, Dictionary<string, object> bb = null, string prefix = null)
        {
            if (!IsObj(life) || !(Get(Obj(life), "type") is string type)) return null;
            if (type == "IMMEDIATELY") return D("once", true);
            if (type == "INFINITY") return D("skill", true);
            if (type != "LIMITED") return null;
            var l = Obj(life);
            var time = JsNum(Get(l, "time"));
            if (time > 0) return D("s", time);
            var key = Get(l, "key");
            if (key is string ks && ks.Length > 0 && bb != null)
            {
                var want = new List<string>();
                if (Truthy(prefix)) want.Add(JsStr(prefix) + "." + ks);
                want.Add(ks);
                want = want.Where(w => w.Length > 0).Select(w => w.ToLowerInvariant()).ToList();
                foreach (var w in want)
                    foreach (var kv in bb)
                        if (kv.Key.ToLowerInvariant() == w && kv.Value is double dv && !double.IsNaN(dv)
                            && !double.IsInfinity(dv))
                            return D("s", Math.Max(0, dv));
            }
            return null;
        }

        static readonly Regex DIR_N = new Regex("_(\\d+)$", RegexOptions.CultureInvariant);

        /// <summary>技能远程攻击飞的弹道（skillProjectile）。</summary>
        public static string SkillProjectile(Dictionary<string, object> plan)
        {
            var list = Get(plan, "projectiles") is List<object> l ? l : new List<object>();
            if (list.Count <= 1) return Truthy(list.FirstOrDefault()) ? JsStr(list[0]) : null;
            var m = DIR_N.Match(Get(plan, "skillId") as string ?? "");
            if (m.Success)
            {
                var re = new Regex("_(s|sk)" + m.Groups[1].Value + "(?![0-9])", RegexOptions.CultureInvariant);
                var named = list.Where(k => re.IsMatch(JsStr(k))).Select(k => JsStr(k))
                    .OrderBy(s => s.Length).ToList();
                if (named.Count > 0) return named[0];
            }
            return JsStr(list[0]);
        }

        static readonly Regex ACTIVE_BUFFS = new Regex("^([A-Za-z0-9_]+)\\._activeBuffs\\b", RegexOptions.CultureInvariant);

        /// <summary>客户端能放置的 targets：status / hit / none。</summary>
        public static Dictionary<string, object> TargetsOf(Dictionary<string, object> idx, Dictionary<string, object> plan)
        {
            var generic = new HashSet<string>(StringComparer.Ordinal);
            if (Get(Get(idx, "generic") as Dictionary<string, object>, "status") is Dictionary<string, object> status)
                foreach (var v in status.Values)
                {
                    var k = Lc(v);
                    if (k != null) generic.Add(k);
                }
            var outp = D("status", new List<object>(), "hit", new List<object>(), "none", new List<object>());
            foreach (var eRaw in Arr(Get(plan, "targets")))
            {
                var e = Obj(eRaw);
                var m = ACTIVE_BUFFS.Match(JsStrOr(Get(e, "from"), ""));
                if (m.Success && IsAttack(m.Groups[1].Value)) ((List<object>)outp["hit"]).Add(e);
                else if (Get(e, "key") is string ek && generic.Contains(ek)) ((List<object>)outp["status"]).Add(e);
                else ((List<object>)outp["none"]).Add(e);
            }
            return outp;
        }

        static readonly Regex DURATION_KEY = new Regex("(^|[._])duration$", RegexOptions.CultureInvariant);

        /// <summary>技能记录黑板里的 buff 持续时间（buffDuration）。</summary>
        public static object BuffDuration(Dictionary<string, object> srec)
        {
            var bb = Get(srec, "bb") as Dictionary<string, object>;
            if (bb == null) return null;
            bool Ok(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d > 0;
            if (bb.TryGetValue("duration", out var dv) && Ok(dv)) return dv;
            foreach (var kv in bb)
                if (DURATION_KEY.IsMatch(kv.Key) && !Regex.IsMatch(kv.Key, "max_duration$", RegexOptions.CultureInvariant)
                    && Ok(kv.Value)) return kv.Value;
            return null;
        }

        /// <summary>敌人的技能按记录槽位（enemySkillsOf）。</summary>
        public static List<object> EnemySkillsOf(Dictionary<string, object> idx, object unitKey,
            Dictionary<string, object> rec)
        {
            var units = Get(idx, "units") as Dictionary<string, object>;
            var unit = Truthy(unitKey) && units != null && units.TryGetValue(StrKey(unitKey), out var uv) ? Obj(uv) : null;
            var outp = new List<object>();
            var skills = Get(unit, "skills") as Dictionary<string, object>;
            if (skills == null) return outp;
            var list = Get(rec, "skills") as List<object> ?? new List<object>();
            for (int slot = 0; slot < list.Count; slot++)
            {
                var key = Lc(Get(Obj(list[slot]), "prefabKey"));
                if (key != null && skills.TryGetValue(key, out var sv) && Truthy(sv))
                    outp.Add(D("slot", (double)slot, "prefabKey", key, "skill", sv));
            }
            return outp;
        }

        /// <summary>一次调用拿到接线需要的一切（planFor）。</summary>
        public static Dictionary<string, object> PlanFor(Dictionary<string, object> idx, ResolveOpts unit)
        {
            unit = unit ?? new ResolveOpts();
            var res = ResolveSkill(idx, unit);
            var index = IntOf(Get(Get(unit.info, "diy") as Dictionary<string, object>, "skillIndex"));
            if (!index.HasValue) index = IntOf(Get(unit.info, "skillIndex"));
            var srec = SkillRecordOf(unit.rec, index.HasValue ? (double?)index.Value : null);
            var plan = Truthy(Get(res, "skill"))
                ? SkillPlan(idx, Get(res, "unitKey"), Get(res, "skillId"), new SkillPlanOpts { rec = srec })
                : null;
            var rk = Get(res, "unitKey");
            var units = Get(idx, "units") as Dictionary<string, object>;
            var runit = rk is string rs && units != null && units.TryGetValue(rs, out var rv) ? Obj(rv) : null;
            bool isEnemy = Equals(Get(unit.info, "side"), "enemy") || Equals(Get(runit, "kind"), "enemy");
            var enemy = new List<object>();
            if (isEnemy)
                foreach (var esRaw in EnemySkillsOf(idx, rk, unit.rec))
                {
                    var es = Obj(esRaw);
                    enemy.Add(D(
                        "slot", Get(es, "slot"), "prefabKey", Get(es, "prefabKey"),
                        "plan", SkillPlan(idx, rk, Get(es, "prefabKey"))));
                }
            return D(
                "unitKey", rk, "skillId", Get(res, "skillId"), "reason", Get(res, "reason"), "srec", srec,
                "plan", plan, "charge", Truthy(rk) ? ChargePlan(idx, rk) : null, "enemy", enemy);
        }

        static readonly Dictionary<string, double> DIR_SLOT = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["UP"] = 0, ["RIGHT"] = 1, ["DOWN"] = 2, ["LEFT"] = 3,
        };

        /// <summary>朝向行在 dir 下播的键（slotKey）。</summary>
        public static object SlotKey(Dictionary<string, object> entry, object dir)
        {
            var slots = Get(entry, "slots") as List<object>;
            if (slots == null || slots.Count == 0) return Get(entry, "key") ?? null;
            double d = dir is string ds && DIR_SLOT.TryGetValue(ds, out var di) ? di : 1;
            object k = d < slots.Count && Truthy(slots[(int)d]) ? slots[(int)d] : null;
            if (k == null && IsExact(Get(entry, "directionType"), 1))
            {
                int idx = Equals(dir, "LEFT") ? 3 : 1;
                k = idx < slots.Count && Truthy(slots[idx]) ? slots[idx] : null;
            }
            if (k == null && IsExact(Get(entry, "directionType"), 2))
            {
                int idx = Equals(dir, "UP") ? 0 : 2;
                k = idx < slots.Count && Truthy(slots[idx]) ? slots[idx] : null;
            }
            if (k != null) return k;
            var first = slots.FirstOrDefault(Truthy);
            return first ?? Get(entry, "key");
        }

        // ---- kit 'fx' 绑定（FX_BINDINGS；本文件只需要 targetBound） ----------------------------------------------------

        static Dictionary<string, object> Binding(params object[] kv) => D(kv);

        /// <summary>技能 id → fx 种类 → 绑定。</summary>
        public static readonly Dictionary<string, Dictionary<string, object>> FX_BINDINGS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["skchr_yu_3"] = D("firewallBlock", Binding(
                    "owner", "id", "at", "point", "oneshot", true, "keys", new List<object> { "yu_skill3_annex_01" })),
                ["skchr_clemnt_3"] = D("lock", Binding(
                    "owner", "src", "projectile", "projectile_chr_clemnt_s3", "at", "point",
                    "hold", "projectile_life_time", "holdS", 5.0, "cover", new List<object> { "blast" })),
                ["skchr_tinman_1"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_tinman_s1", "at", "point", "hold", "fx",
                    "holdS", 8.0, "during", true, "cover", new List<object> { "zone" },
                    "hits", new List<object> { "tinman_skill_01_hit_01" })),
                ["skchr_tinman_2"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_tinman_s2", "at", "point", "hold", "fx",
                    "holdS", 8.0, "during", true, "cover", new List<object> { "zone" },
                    "hits", new List<object> { "tinman_skill_02_hit_01" })),
                ["skchr_thorn2_1"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_thorn2_s1", "at", "point", "hold", "fx",
                    "holdS", 6.0, "during", true, "cover", new List<object> { "zone" })),
                ["skchr_thorn2_2"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_thorn2_s2", "at", "point", "hold", "fx",
                    "holdS", 12.0, "during", true, "drift", true)),
                ["skchr_thorn2_3"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_thorn2_s3", "at", "point", "hold", "fx",
                    "holdS", 19.0, "during", true, "cover", new List<object> { "zone" })),
                ["skchr_hbound_1"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_hbound_s1", "at", "point", "hold", "fx",
                    "holdS", 8.0, "during", true, "cover", new List<object> { "zone" }, "fly", true,
                    "hits", new List<object> { "hbound_skill1_hit_01" })),
                ["skchr_hbound_2"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_hbound_s2", "at", "point", "hold", "fx",
                    "holdS", 31.0, "during", true, "cover", new List<object> { "zone" }, "fly", true,
                    "hits", new List<object> { "hbound_skill2_hit_01" })),
                ["skchr_greyy2_2"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_greyy2_s2", "at", "point", "hold", "fx",
                    "holdS", 8.0, "during", true, "cover", new List<object> { "zone" }, "fly", true)),
                ["skchr_podego_2"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_podego_s2", "at", "point", "hold", "fx",
                    "holdS", 5.0, "during", true, "cover", new List<object> { "zone" })),
                ["skchr_glady_3"] = D("tornado", Binding(
                    "owner", "id", "projectile", "projectile_chr_glady_s3_2", "at", "point", "hold", "fx",
                    "holdS", 10.0, "during", true, "cover", new List<object> { "tornado" })),
                ["skchr_pasngr_3"] = D(
                    "storm", Binding("owner", "id", "projectile", "projectile_chr_pasngr_s3", "at", "point",
                        "hold", "fx", "holdS", 10.0, "during", true, "cover", new List<object> { "storm" }),
                    "lightning", Binding("owner", "src", "keys", new List<object> { "pasngr_skill_03_hit" },
                        "holdS", 2.0, "during", true)),
                ["skchr_halo2_2"] = D("link", Binding(
                    "owner", "id", "projectile", "projectile_chr_halo2_s2_link", "at", "point",
                    "holdS", 2.0, "during", true)),
                ["skchr_reed2_2"] = D("strike", Binding(
                    "owner", "skill", "projectile", "projectile_chr_reed2_fire", "holdS", 2.0, "during", true)),
                ["skchr_lemuen_3"] = D(
                    "lock", Binding("owner", "src",
                        "keys", new List<object> { "lemuen_skill_03_crosshair_range", "lemuen_skill_03_crosshair_02" },
                        "hold", "fx", "holdS", 1.5, "during", true),
                    "bombard", Binding("owner", "id", "projectile", "projectile_chr_lemuen_s3_attack",
                        "at", "point", "holdS", 2.0, "during", true)),
                ["skchr_bubble_2"] = D("counter", Binding(
                    "owner", "id", "keys", new List<object> { "bubble_skill_02_hit" }, "at", "target")),
                ["skchr_ghost2_1"] = D("hpShare", Binding(
                    "owner", "id", "keys", new List<object> { "ghost2_skill_01_hit" }, "at", "target", "target", "to")),
                ["skchr_blkkgt_3"] = D("slash", Binding("owner", "id", "attack", "Damage")),
                ["skchr_horn_1"] = D("zone", Binding(
                    "owner", "id", "projectile", "projectile_chr_horn_s1_light", "at", "point", "hold", "fx",
                    "holdS", 6.0, "cover", new List<object> { "zone" })),
                ["skchr_sleach_2"] = D("zone", Binding(
                    "owner", "id",
                    "keys", new List<object> { "sleach_skill_02_flag_01", "sleach_skill_02_ground_01" },
                    "at", "point", "hold", "fx", "holdS", 15.0, "during", true,
                    "cover", new List<object> { "zone" })),
                ["skchr_sleach_3"] = D(
                    "zone", Binding("owner", "id",
                        "keys", new List<object>
                        {
                            "sleach_skill_03_flag_01", "sleach_skill_03_range_loop_01", "sleach_skill_03_range_loop_02",
                        },
                        "at", "point", "hold", "fx", "holdS", 10.0, "during", true,
                        "cover", new List<object> { "zone" }),
                    "aoe", Binding("owner", "id",
                        "keys", new List<object> { "sleach_skill_03_range_start_01", "sleach_skill_03_range_start_02" },
                        "at", "point", "holdS", 7.5, "during", true)),
            };

        /// <summary>技能绑定在目标单位上播的键（targetBound）。</summary>
        public static HashSet<string> TargetBound(object skillId)
        {
            var outp = new HashSet<string>(StringComparer.Ordinal);
            var id = Lc(skillId);
            if (id == null || !FX_BINDINGS.TryGetValue(id, out var kinds)) return outp;
            foreach (var bRaw in kinds.Values)
            {
                var b = Obj(bRaw);
                if (Equals(Get(b, "at"), "target") && Get(b, "keys") is List<object> keys)
                    foreach (var k in keys)
                    {
                        var lk = Lc(k);
                        if (lk != null) outp.Add(lk);
                    }
            }
            return outp;
        }

        /// <summary>一个绑定的 prefab：keys，否则它 projectile 的 onReached/onHit（或 part 字段）。</summary>
        public static List<object> BindingEffects(Dictionary<string, object> idx, Dictionary<string, object> bind)
        {
            if (Get(bind, "keys") is List<object> keys)
                return keys.Select(x => Lc(x)).Where(x => x != null).Cast<object>().ToList();
            var projs = Get(idx, "projectiles") as Dictionary<string, object>;
            var pid = Lc(Get(bind, "projectile"));
            object p = null;
            if (Truthy(Get(bind, "projectile")) && projs != null && pid != null) projs.TryGetValue(pid, out p);
            if (!Truthy(p)) return new List<object>();
            var po = Obj(p);
            List<object> list;
            if (Truthy(Get(bind, "part")))
                list = Get(po, StrKey(Get(bind, "part"))) as List<object> ?? new List<object>();
            else
            {
                var onReached = Get(po, "onReached") as List<object>;
                list = onReached != null && onReached.Count > 0
                    ? onReached
                    : Get(po, "onHit") as List<object> ?? new List<object>();
            }
            return list.Select(x => Lc(x)).Where(x => x != null).Cast<object>().ToList();
        }

        /// <summary>一个技能绑定能播的每个键（预载）。</summary>
        public static List<object> BindingKeysOfSkill(Dictionary<string, object> idx, object skillId)
        {
            var outp = new List<object>();
            var id = Lc(skillId);
            if (id == null || !FX_BINDINGS.TryGetValue(id, out var kinds)) return outp;
            foreach (var bRaw in kinds.Values)
            {
                var b = Obj(bRaw);
                foreach (var k in BindingEffects(idx, b))
                    if (!outp.Contains(k)) outp.Add(k);
                // 区域 tick 的一次性命中，与绑定自己飞出的投射物主特效（预载；都不是 reached 效果）
                foreach (var hRaw in Arr(Get(b, "hits")))
                {
                    var hk = Lc(hRaw);
                    if (hk != null && !outp.Contains(hk)) outp.Add(hk);
                }
                if (Truthy(Get(b, "fly")) && Truthy(Get(b, "projectile")))
                {
                    var proj = Get(Get(idx, "projectiles") as Dictionary<string, object>, Lc(Get(b, "projectile"))) as Dictionary<string, object>;
                    var main = Lc(Get(proj, "main"));
                    if (main != null && !outp.Contains(main)) outp.Add(main);
                }
            }
            return outp;
        }

        /// <summary>fx 种类 → 绑定它的技能 id（owner 'skill'）。</summary>
        public static readonly Dictionary<string, List<object>> BOUND_BY_SKILL = BuildBoundBySkill();

        static Dictionary<string, List<object>> BuildBoundBySkill()
        {
            var outp = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            foreach (var kv in FX_BINDINGS)
                foreach (var kv2 in kv.Value)
                {
                    var b = Obj(kv2.Value);
                    if (!Equals(Get(b, "owner"), "skill")) continue;
                    if (!outp.TryGetValue(kv2.Key, out var list))
                    {
                        list = new List<object>();
                        outp[kv2.Key] = list;
                    }
                    list.Add(kv.Key);
                }
            return outp;
        }

        /// <summary>技能 id → 官方特效已覆盖的 kit fx 种类（FX_COVER）。</summary>
        public static readonly Dictionary<string, List<object>> FX_COVER =
            new Dictionary<string, List<object>>(StringComparer.Ordinal)
            {
                ["skchr_yu_3"] = new List<object> { "firewall" },
                ["skchr_mostma_2"] = new List<object> { "zone" },
                ["skchr_plosis_2"] = new List<object> { "healField" },
                ["skchr_lumen_1"] = new List<object> { "healField" },
                ["skchr_svash2_2"] = new List<object> { "aoe" },
                ["skchr_fartth_2"] = new List<object> { "link" },
                ["skchr_halo2_3"] = new List<object> { "link" },
                ["skchr_archet_1"] = new List<object> { "volley" },
                ["skchr_archet_2"] = new List<object> { "volley" },
                ["skchr_shotst_2"] = new List<object> { "volley" },
                ["skchr_snhunt_2"] = new List<object> { "volley" },
                ["skchr_rmixer_3"] = new List<object> { "counter" },
                ["skchr_glady_3"] = new List<object> { "tornadoPulse" },
                ["skchr_vigil_1"] = new List<object> { "summon" },
                ["skchr_rosmon_3"] = new List<object> { "summon" },
                ["skchr_billro_2"] = new List<object> { "sandChains", "sandChainsCharged" },
                ["skchr_skadi2_3"] = new List<object> { "tide" },
                ["skchr_svrash_2"] = new List<object> { "snow" },
                ["skchr_thumpy_3"] = new List<object> { "zone" },
                ["skchr_chen2_2"] = new List<object> { "zone" },
                ["skchr_chen2_3"] = new List<object> { "zone" },
            };

        /// <summary>技能官方特效是否已代表某个 kit fx 种类（coverOf）。</summary>
        public static bool CoverOf(object skillId, object kind)
        {
            if (!Truthy(skillId)) return false;
            var id = Lc(skillId);
            return id != null && FX_COVER.TryGetValue(id, out var list) && list.Any(k => Equals(k, kind));
        }

        // ---- 敌人 kit fx 绑定（ENEMY_FX_BINDINGS） --------------------------------------------------------------------

        /// <summary>fx 的点附近 OWNER_NEAR 格内算「它在场」。</summary>
        public const double OWNER_NEAR = 1;

        static Dictionary<string, object> EBind(params object[] kv) => D(kv);

        static readonly Dictionary<string, object> POLLUTED_DIE = D("zone", EBind(
            "xkind", "pollution", "owner", "died", "projectile", "projectile_enemy_nhpbr_polluted",
            "part", "toTargetOnStart", "hold", "fx", "holdS", 8.0));

        static readonly Dictionary<string, object> POLLUTED_ATK = D("zone", EBind(
            "xkind", "pollution", "owner", "cast", "skill", "pollutedrangedatk",
            "projectile", "projectile_enemy_nhtank_polluted", "hold", "fx", "holdS", 10.0));

        static readonly Dictionary<string, object> NEST_AURA = D("pulse", EBind(
            "owner", "id", "talent", "AOE"));

        /// <summary>帝国炮火先兆者 / 中枢先兆者：`bombardShell` + `bombard` 一对。</summary>
        static readonly Dictionary<string, object> EMPPNT_SHELL = D(
            "bombardShell", EBind("owner", "id", "projectile", "projectile_enemy_emppnt",
                "parts", new List<object> { "toTargetOnStart", "main" }, "hold", "fx", "holdKey", "t", "holdS", 3.0, "shell", true),
            "bombard", EBind("xkind", "emppnt", "owner", "shell", "projectile", "projectile_enemy_emppnt",
                "part", "onReached", "once", true, "coverHits", true));

        /// <summary>敌人单位键 → fx 种类 → 绑定（ENEMY_FX_BINDINGS）。</summary>
        public static readonly Dictionary<string, Dictionary<string, object>> ENEMY_FX_BINDINGS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["enemy_1267_nhpbr"] = POLLUTED_DIE,
                ["enemy_1267_nhpbr_2"] = POLLUTED_DIE,
                ["enemy_1272_nhtank"] = POLLUTED_ATK,
                ["enemy_1272_nhtank_2"] = POLLUTED_ATK,
                ["enemy_9006_actoxi"] = D("zone", EBind(
                    "xkind", "poison", "owner", "any", "projectile", "projectile_enemy_actoxi",
                    "hold", "fx", "holdS", 8.0)),
                ["enemy_10044_wintun"] = D("zone", EBind(
                    "xkind", "barrel", "owner", "cast", "skill", "blockedboom",
                    "projectile", "projectile_enemy_wintun_range", "hold", "fx", "holdS", 30.0)),
                ["enemy_1509_mousek"] = D("zone", EBind(
                    "xkind", "sandStorm", "owner", "id",
                    "keys", new List<object> { "mousek_skill_02_range" }, "once", true)),
                ["enemy_1234_dsubrl"] = NEST_AURA,
                ["enemy_1234_dsubrl_2"] = NEST_AURA,
                ["enemy_10054_cjhot"] = D("explode", EBind(
                    "xkind", "boil", "owner", "near", "talent", "aoe")),
                ["enemy_10116_ymgtop"] = D(
                    "telegraph", EBind("xkind", "spin", "owner", "id", "modeLoops", "RotateEffect",
                        "bbKey", "EndRotate.rotate_duration", "holdS", 60.0),
                    "phase", EBind("xkind", "spinStop", "owner", "id", "endMode", true)),
                ["enemy_1112_emppnt"] = EMPPNT_SHELL,
                ["enemy_1112_emppnt_2"] = EMPPNT_SHELL,
                // round 86 f6
                ["enemy_1320_wdrrl_2"] = D("explode", EBind(
                    "xkind", "aoeAttack", "owner", "any",
                    "keys", new List<object> { "enemy_wdrrl_skill_hit_01", "enemy_wdrrl_skill_hit_rangre_01" },
                    "once", true, "mark", "aoeattack")),
                ["enemy_1513_dekght_2"] = D("explode", EBind(
                    "xkind", "blastArrow", "owner", "any",
                    "keys", new List<object> { "dekght_2_skill_01_range" }, "once", true, "mark", "tripleattack")),
                ["enemy_10144_xdelk_2"] = D(
                    "telegraph", EBind("xkind", "elkCharge", "owner", "id",
                        "keys", new List<object> { "enemy_xdelk_buff_03" }, "hold", "fx", "holdS", 5.0, "mark", "skill"),
                    "explode", EBind("xkind", "elkClash", "owner", "any",
                        "keys", new List<object> { "enemy_xdelk_skill_hit_01" }, "once", true, "mark", "skill")),
                ["enemy_1521_dslily"] = D("telegraph", EBind(
                    "xkind", "speciesBurst", "owner", "id",
                    "keys", new List<object> { "enemy_dslily_skill_04_range" }, "once", true, "mark", "doom")),
                ["enemy_9012_acloon"] = D("yanyouFlame", EBind(
                    "owner", "id", "at", "target",
                    "keys", new List<object> { "enemy_acloon_skill_hit" }, "hold", "fx", "holdS", 1.0, "mark", "skill_2")),
                ["enemy_9032_aclionk"] = D("sword", EBind(
                    "owner", "any", "projectile", "projectile_enemy_vtlionk_s2", "fly", "fromTo",
                    "keys", new List<object> { "enemy_vtlionk_skill_02_trail_01", "enemy_vtlionk_skill_02_hit_01" },
                    "mark", new List<object> { "store", "storea" })),
                ["enemy_9023_acdums"] = D("explode", EBind(
                    "owner", "near",
                    "xkind", new List<object> { "ensembleGold", "ensembleDark", "echoPulse" }, "once", true,
                    "keys", new List<object>
                    {
                        "enemy_acdums_a_skill_start", "enemy_acdums_b_skill_start",
                        "enemy_acdums_a_skill_start_2", "enemy_acdums_switch",
                    },
                    "keysByKind", D(
                        "ensemblegold", new List<object> { "enemy_acdums_a_skill_start" },
                        "ensembledark", new List<object> { "enemy_acdums_b_skill_start" },
                        "echopulse", new List<object> { "enemy_acdums_a_skill_start_2", "enemy_acdums_switch" }))),
                // round 87 h3
                ["enemy_1104_lfkght"] = D("lfkghtHit", EBind(
                    "owner", "id", "at", "target",
                    "keys", new List<object> { "enemy_lfkght_skill_01_hit" }, "once", true, "mark", "atkdesweaken")),
                ["enemy_1104_lfkght_3"] = D("lfkghtHit", EBind(
                    "owner", "id", "at", "target",
                    "keys", new List<object> { "enemy_lfkght_skill_01_hit" }, "once", true, "mark", "atkdesweaken")),
                ["enemy_9017_achunt_2"] = D("achuntHit", EBind(
                    "owner", "id", "at", "target",
                    "keys", new List<object> { "enemy_achunt_chain_hit" }, "once", true, "mark", "3")),
            };

        static readonly Dictionary<string, double> OWNER_ORDER = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["id"] = 0, ["cast"] = 1, ["died"] = 2, ["near"] = 3, ["any"] = 4,
        };

        /// <summary>fx 种类 → 有这个绑定的敌人单位键（按 owner 顺序排）。</summary>
        public static readonly Dictionary<string, List<object>> ENEMY_FX_KINDS = BuildEnemyFxKinds();

        static Dictionary<string, List<object>> BuildEnemyFxKinds()
        {
            var outp = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var kv in ENEMY_FX_BINDINGS)
                foreach (var kind in kv.Value.Keys)
                {
                    if (!outp.TryGetValue(kind, out var list))
                    {
                        list = new List<object>();
                        outp[kind] = list;
                        order.Add(kind);
                    }
                    list.Add(kv.Key);
                }
            foreach (var kind in order)
            {
                var list = outp[kind];
                var sorted = list.Select(k =>
                {
                    var b = Obj(ENEMY_FX_BINDINGS[StrKey(k)][kind]);
                    return (k, n: OWNER_ORDER.TryGetValue(StrKey(Get(b, "owner")), out var n) ? n : 9.0);
                }).OrderBy(x => x.n).Select(x => x.k).ToList();
                outp[kind] = sorted;
            }
            return outp;
        }

        /// <summary>天赋光环 buff 在光环内单位上播的效果（auraTargets）：每 tick 的 shots、驻留的 loops。</summary>
        public static Dictionary<string, object> AuraTargets(Dictionary<string, object> idx, object unitKey, object talent)
        {
            var unit = Get(Get(idx, "units") as Dictionary<string, object>, StrKey(unitKey)) as Dictionary<string, object>;
            var talents = Get(unit, "talents") as Dictionary<string, object>;
            var t = Get(talents, StrKey(talent)) as Dictionary<string, object>;
            var shots = new List<object>();
            var loops = new List<object>();
            var prefabs = Get(idx, "prefabs") as Dictionary<string, object>;
            foreach (var uRaw in Arr(Get(t, "uses")))
            {
                var u = Obj(uRaw);
                if (u == null || !Equals(Get(u, "on"), "targets")) continue;
                foreach (var kRaw in Arr(Get(u, "keys")))
                {
                    var k = Lc(kRaw);
                    if (k == null) continue;
                    object pv = null;
                    if (prefabs != null) prefabs.TryGetValue(k, out pv);
                    bool loopingNotFalse = !(Get(Obj(pv), "looping") is bool lb && !lb);
                    if (Equals(Get(u, "role"), "loop") && loopingNotFalse)
                    {
                        if (!loops.Contains(k)) loops.Add(k);
                    }
                    else if (!shots.Contains(k)) shots.Add(k);
                }
            }
            return D("shots", shots, "loops", loops);
        }

        /// <summary>敌人 kit fx 绑定能播的每个键（预载）。</summary>
        public static List<object> EnemyBindingKeys(Dictionary<string, object> idx, object unitKey)
        {
            var outp = new List<object>();
            if (!ENEMY_FX_BINDINGS.TryGetValue(StrKey(unitKey), out var kinds)) return outp;
            foreach (var bRaw in kinds.Values)
            {
                var b = Obj(bRaw);
                List<object> list;
                if (Truthy(Get(b, "talent")))
                {
                    var a = AuraTargets(idx, unitKey, Get(b, "talent"));
                    list = new List<object>(Arr(Get(a, "shots")));
                    list.AddRange(Arr(Get(a, "loops")));
                }
                else if (Truthy(Get(b, "modeLoops"))) list = ModeLoopKeys(idx, unitKey, Get(b, "modeLoops"));
                else list = BindingEffects(idx, b);
                foreach (var k in list) if (!outp.Contains(k)) outp.Add(k);
            }
            return outp;
        }

        /// <summary>天赋的使用里 role 'loop' 的键（binding 的 modeLoops）。</summary>
        public static List<object> ModeLoopKeys(Dictionary<string, object> idx, object unitKey, object talent)
        {
            var unit = Get(Get(idx, "units") as Dictionary<string, object>, StrKey(unitKey)) as Dictionary<string, object>;
            var talents = Get(unit, "talents") as Dictionary<string, object>;
            var t = Get(talents, StrKey(talent)) as Dictionary<string, object>;
            var outp = new List<object>();
            foreach (var uRaw in Arr(Get(t, "uses")))
            {
                var u = Obj(uRaw);
                if (u == null || !Equals(Get(u, "role"), "loop")) continue;
                foreach (var kRaw in Arr(Get(u, "keys")))
                {
                    var k = Lc(kRaw);
                    if (k != null && !outp.Contains(k)) outp.Add(k);
                }
            }
            return outp;
        }

        // ---- 秘术师 充能 ---------------------------------------------------------------------------------------------

        static List<object> SlotsOf(string[] names, double[] mounts, Func<string, string[]> spell, Func<string, string[]> cast)
        {
            var outp = new List<object>();
            for (int i = 0; i < names.Length; i++)
                outp.Add(D(
                    "spell", spell(names[i]).Cast<object>().ToList(),
                    "cast", cast(names[i]).Cast<object>().ToList(),
                    "mount", mounts[i]));
            return outp;
        }

        /// <summary>CHARGE_EMITTERS：从客户端 charpack 抄下的充能发射器。</summary>
        public static readonly Dictionary<string, Dictionary<string, object>> CHARGE_EMITTERS =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
            {
                ["char_469_indigo"] = D(
                    "cap", 3.0,
                    "slots", SlotsOf(new[] { "02", "03", "04", "05" }, new double[] { 6, 8, 9, 5 },
                        n => new[] { "indigo_attack_charge_" + n },
                        n => new[] { "indigo_attack_charge_01_start" }),
                    "projectiles", D(
                        "Default", "projectile_chr_indigo", "S1", "projectile_chr_indigo_s1",
                        "S2", "projectile_chr_indigo_s2")),
                ["char_4046_ebnhlz"] = D(
                    "cap", 3.0,
                    "slots", SlotsOf(new[] { "", "_2", "_3", "_4" }, new double[] { 5, 6, 8, 9 },
                        n => new[] { "ebnhlz_attack_charge_orange" + n, "ebnhlz_attack_buff_orange" + n },
                        n => new[] { "ebnhlz_attack_start_02_orange" + n }),
                    "elite", SlotsOf(new[] { "_5" }, new double[] { 10 },
                        n => new[] { "ebnhlz_attack_charge_red" + n, "ebnhlz_attack_buff_red" + n },
                        n => new[] { "ebnhlz_attack_start_02_red" + n }),
                    "eliteS3", SlotsOf(new[] { "", "_2", "_3", "_4", "_5" }, new double[] { 5, 6, 8, 9, 10 },
                        n => new[] { "ebnhlz_attack_charge_red" + n, "ebnhlz_attack_buff_red" + n },
                        n => new[] { "ebnhlz_attack_start_02_red" + n }),
                    "projectiles", D(
                        "Default", "projectile_chr_ebnhlz_charge", "S1", "projectile_chr_ebnhlz_s1_charge",
                        "S3", "projectile_chr_ebnhlz_s3_elite_charge"),
                    "eliteProjectiles", D(
                        "Default", "projectile_chr_ebnhlz_elite", "S1", "projectile_chr_ebnhlz_s1_elite",
                        "S3", "projectile_chr_ebnhlz_s3_elite_charge")),
                ["char_4226_veen"] = D(
                    "cap", 9.0,
                    "slots", SlotsOf(new[] { "", "_2", "_3", "_4", "_5" }, new double[] { 5, 6, 8, 9, 10 },
                        n => new[] { "veen_telent_01_rank_01" + n, "veen_telent_01_rank_01_change" + n },
                        n => new[] { "veen_telent_01_rank_01_change" + n }),
                    "merged", SlotsOf(new[] { "", "_2", "_3", "_4" }, new double[] { 5, 6, 8, 9 },
                        n => new[] { "veen_telent_01_rank_02" + n, "veen_telent_01_rank_02_change" + n },
                        n => new[] { "veen_telent_01_rank_02_change" + n }),
                    "mergeSize", 3.0,
                    "projectiles", D(
                        "Default", "projectile_chr_veen", "S2", "projectile_chr_veen_s2", "S3", "projectile_chr_veen_s3"),
                    "mergedProjectiles", D(
                        "Default", "projectile_chr_veen_merged", "S2", "projectile_chr_veen_s2_merged")),
            };

        /// <summary>充能槽位：按 index 校验每个键。</summary>
        static List<object> ChargeSlots(List<object> list, Dictionary<string, object> prefabs, List<string> missing)
        {
            var outp = new List<object>();
            foreach (var sRaw in list ?? new List<object>())
            {
                var s = Obj(sRaw);
                bool Ok(string k)
                {
                    if (!string.IsNullOrEmpty(k))
                    {
                        if (prefabs.TryGetValue(k, out var pv) && Truthy(pv)) return true;
                        missing.Add(k);
                    }
                    return false;
                }
                var spell = new List<string>();
                foreach (var x in Arr(Get(s, "spell")))
                {
                    var k = Lc(x);
                    if (k != null && Ok(k)) spell.Add(k);
                }
                var cast = new List<string>();
                foreach (var x in Arr(Get(s, "cast")))
                {
                    var k = Lc(x);
                    if (k != null && Ok(k)) cast.Add(k);
                }
                bool Loops(string k) => Truthy(Get(Obj(prefabs.TryGetValue(k, out var pv) ? pv : null), "looping"));
                var hold = spell.Where(Loops).ToList();
                var gain = new List<string>();
                foreach (var k in cast) if (!gain.Contains(k)) gain.Add(k);
                foreach (var k in spell.Where(k => !Loops(k))) if (!gain.Contains(k)) gain.Add(k);
                var mnt = Get(s, "mount");
                outp.Add(D(
                    "hold", hold.Cast<object>().ToList(),
                    "gain", gain.Cast<object>().ToList(),
                    "mount", MountPointName(mnt),
                    "mountType", IntOf(mnt).HasValue ? (object)(double)IntOf(mnt).Value : null));
            }
            return outp;
        }

        static bool IsChargeSource(object c)
        {
            var d = Obj(c);
            return d != null && IntOf(Get(d, "cap")) != null && Get(d, "slots") is List<object> slots && slots.Count > 0
                && slots.All(s => IsObj(s) && Get(Obj(s), "spell") is List<object> && Get(Obj(s), "cast") is List<object>);
        }

        /// <summary>一个发射器第 k 组的键，按播放时机进 spell / cast。</summary>
        static Dictionary<string, object> ChargeRows(List<object> emitters, string field, int k, Dictionary<string, object> outp)
        {
            foreach (var emRaw in emitters)
            {
                var em = Obj(emRaw);
                var groups = Get(em, field) as List<object>;
                var rows = groups != null && k < groups.Count ? Arr(groups[k]) : new List<object>();
                foreach (var rowRaw in rows)
                {
                    var row = Obj(rowRaw);
                    var target = VfxSkills.EventNum(Get(row, "startEvent")) == 4
                        ? (List<object>)outp["spell"] : (List<object>)outp["cast"];
                    foreach (var x in Arr(Get(row, "effects")))
                    {
                        var kk = Lc(x);
                        if (kk != null) target.Add(kk);
                    }
                }
            }
            return outp;
        }

        /// <summary>一组发射器的槽位（index v2）。</summary>
        static List<object> ChargeSlotsOf(List<object> emitters, string effects, string casts, object mounts,
            Dictionary<string, object> prefabs)
        {
            int n = 0;
            foreach (var emRaw in emitters)
            {
                var em = Obj(emRaw);
                foreach (var f in new[] { effects, casts })
                {
                    if (Get(em, f) is List<object> l) n = Math.Max(n, l.Count);
                }
            }
            var outp = new List<object>();
            for (int k = 0; k < n; k++)
            {
                var sl = ChargeRows(emitters, casts, k,
                    ChargeRows(emitters, effects, k, D("spell", new List<object>(), "cast", new List<object>())));
                var spell = DistinctOrdered((List<object>)sl["spell"]).Cast<string>().ToList();
                var cast = DistinctOrdered((List<object>)sl["cast"]).Cast<string>().ToList();
                sl["spell"] = spell.Cast<object>().ToList();
                sl["cast"] = cast.Cast<object>().ToList();
                var loopKey = spell.FirstOrDefault(key => Truthy(Get(Obj(prefabs.TryGetValue(key, out var pv) ? pv : null), "looping")));
                object mount;
                if (mounts is List<object> ml && k < ml.Count && IntOf(ml[k]).HasValue) mount = (double)IntOf(ml[k]).Value;
                else
                {
                    var follow = loopKey != null ? IntOf(Get(Obj(prefabs.TryGetValue(loopKey, out var lv) ? lv : null), "follow")) : null;
                    mount = follow.HasValue ? (object)(double)follow.Value : null;
                }
                sl["mount"] = mount;
                outp.Add(sl);
            }
            return outp;
        }

        /// <summary>index v2 的 units[id].charge → CHARGE_EMITTERS 的形状（chargeFromIndex）。</summary>
        public static Dictionary<string, object> ChargeFromIndex(List<object> groups, Dictionary<string, object> prefabs = null)
        {
            prefabs = prefabs ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var g = groups?.Select(Obj).FirstOrDefault(x => x != null && Get(x, "abilities") is List<object>);
            if (g == null) return null;
            var abil = Arr(Get(g, "abilities")).Select(Obj).Where(x => x != null).ToList();
            bool HasDefault(Dictionary<string, object> a)
            {
                var modes = Get(a, "modes");
                if (modes is List<object> ml) return ml.Contains("Default");
                if (modes is string ms) return ms.Contains("Default");
                return false;
            }
            var reference = abil.FirstOrDefault(HasDefault) ?? abil.FirstOrDefault(a => !Truthy(Get(a, "forceExCharge")))
                ?? (abil.Count > 0 ? abil[0] : null);
            List<object> Ems(object list, bool ex) => Arr(list).Select(Obj)
                .Where(e => e != null && Truthy(Get(e, "isExEffectEmitter")) == ex).Cast<object>().ToList();
            var normal = new List<object>();
            normal.AddRange(Ems(Get(g, "emitters"), false));
            normal.AddRange(Ems(Get(reference, "emitters"), false));
            var slots = ChargeSlotsOf(normal, "chargeEffectGroups", "chargeCastGroups",
                Get(reference, "mountPointForProjectiles"), prefabs);
            if (slots.Count == 0) return null;
            var maxG = IntOf(Get(g, "maxChargeTimes"));
            var maxRef = IntOf(Get(reference, "maxChargeTimes"));
            var src = D(
                "cap", maxG.HasValue && maxG.Value > 0 ? (object)(double)maxG.Value
                    : maxRef.HasValue && maxRef.Value > 0 ? (object)(double)maxRef.Value : (double)slots.Count,
                "slots", slots, "projectiles", new Dictionary<string, object>(StringComparer.Ordinal));
            var eliteEms = new List<object>();
            eliteEms.AddRange(Ems(Get(g, "emitters"), true));
            eliteEms.AddRange(Ems(Get(reference, "emitters"), true));
            var elite = ChargeSlotsOf(eliteEms, "chargeEffectGroups", "chargeCastGroups",
                Get(reference, "exMounts"), prefabs);
            if (elite.Count > 0) src["elite"] = elite;
            var forced = abil.FirstOrDefault(a => Truthy(Get(a, "forceExCharge")));
            if (forced != null)
            {
                var s3 = ChargeSlotsOf(Ems(Get(forced, "emitters"), true), "chargeEffectGroups", "chargeCastGroups",
                    Get(forced, "exMounts"), prefabs);
                if (s3.Count > 0) src["eliteS3"] = s3;
            }
            var merged = ChargeSlotsOf(normal, "mergedChargeEffectGroups", "mergedChargeCastGroups",
                Get(reference, "mountPointForProjectiles"), prefabs);
            if (merged.Count > 0)
            {
                src["merged"] = merged;
                src["mergeSize"] = IntOf(Get(reference, "mergeSize")).HasValue
                    ? (object)(double)IntOf(Get(reference, "mergeSize")).Value : null;
            }
            var projectiles = (Dictionary<string, object>)src["projectiles"];
            foreach (var a in abil)
                foreach (var mRaw in Arr(Get(a, "modes")))
                {
                    var mk = StrKey(mRaw);
                    var pk = Lc(Get(a, "projectileKey"));
                    var exk = Lc(Get(a, "exProjectileKey"));
                    var mgk = Lc(Get(a, "mergeProjectileKey"));
                    if (pk != null) projectiles[mk] = pk;
                    if (exk != null) ((Dictionary<string, object>)EliteDict(src))[mk] = exk;
                    if (mgk != null) ((Dictionary<string, object>)MergedDict(src))[mk] = mgk;
                }
            return src;
        }

        static object EliteDict(Dictionary<string, object> src)
        {
            if (!(Get(src, "eliteProjectiles") is Dictionary<string, object> d))
            {
                d = new Dictionary<string, object>(StringComparer.Ordinal);
                src["eliteProjectiles"] = d;
            }
            return d;
        }

        static object MergedDict(Dictionary<string, object> src)
        {
            if (!(Get(src, "mergedProjectiles") is Dictionary<string, object> d))
            {
                d = new Dictionary<string, object>(StringComparer.Ordinal);
                src["mergedProjectiles"] = d;
            }
            return d;
        }

        /// <summary>单位的充能发射器（chargeSource）。</summary>
        public static Dictionary<string, object> ChargeSource(Dictionary<string, object> idx, object unitKey)
        {
            var own = Get(Get(Get(idx, "units") as Dictionary<string, object>, StrKey(unitKey)) as Dictionary<string, object>,
                "charge");
            if (own is List<object> ownList)
            {
                var v2 = ChargeFromIndex(ownList,
                    Get(idx, "prefabs") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal));
                if (v2 != null) return v2;
            }
            if (own is Dictionary<string, object> ownObj && IsChargeSource(ownObj)) return ownObj;
            return unitKey != null && CHARGE_EMITTERS.TryGetValue(StrKey(unitKey), out var table) ? table : null;
        }

        static Dictionary<string, object> ByMode(object set)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            if (set is Dictionary<string, object> d)
                foreach (var kv in d)
                {
                    var k = Lc(kv.Value);
                    if (k != null) outp[kv.Key] = k;
                }
            return outp;
        }

        /// <summary>秘术师的储能计划（chargePlan）。</summary>
        public static Dictionary<string, object> ChargePlan(Dictionary<string, object> idx, object unitKey)
        {
            var unit = Get(Get(idx, "units") as Dictionary<string, object>, StrKey(unitKey));
            if (!IsObj(unit)) return null;
            var src = ChargeSource(idx, unitKey);
            if (src == null) return null;
            var prefabs = Get(idx, "prefabs") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var missing = new List<string>();
            var slots = ChargeSlots(Arr(Get(src, "slots")), prefabs, missing);
            var plan = D(
                "unitKey", unitKey, "cap", Get(src, "cap"), "slots", slots,
                "byCount", new Dictionary<string, object>(StringComparer.Ordinal),
                "onGain", new Dictionary<string, object>(StringComparer.Ordinal),
                "onRelease", D(
                    "stop", "hold",
                    "mounts", slots.Select(s => Get(Obj(s), "mount")).ToList(),
                    "mountTypes", slots.Select(s => Get(Obj(s), "mountType")).ToList(),
                    "projectiles", ByMode(Get(src, "projectiles"))),
                "elite", Get(src, "elite") is List<object> el ? ChargeSlots(el, prefabs, missing) : null,
                "eliteS3", Get(src, "eliteS3") is List<object> es3 ? ChargeSlots(es3, prefabs, missing) : null,
                "merged", Get(src, "merged") is List<object> mg ? ChargeSlots(mg, prefabs, missing) : null,
                "mergeSize", Get(src, "mergeSize") ?? null,
                "missing", DistinctOrdered(missing.Cast<object>()));
            var onRelease = (Dictionary<string, object>)plan["onRelease"];
            if (Get(src, "eliteProjectiles") != null) onRelease["eliteProjectiles"] = ByMode(Get(src, "eliteProjectiles"));
            if (Get(src, "mergedProjectiles") != null) onRelease["mergedProjectiles"] = ByMode(Get(src, "mergedProjectiles"));
            var projs = Get(idx, "projectiles") as Dictionary<string, object>
                ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var missingList = (List<object>)plan["missing"];
            foreach (var setObj in new[] { Get(onRelease, "projectiles"), Get(onRelease, "eliteProjectiles"),
                         Get(onRelease, "mergedProjectiles") })
                if (setObj is Dictionary<string, object> set)
                    foreach (var v in set.Values)
                        if (v is string k && !(projs.TryGetValue(k, out var pv) && Truthy(pv)) && !missingList.Contains(k))
                            missingList.Add(k);
            var byCount = (Dictionary<string, object>)plan["byCount"];
            var onGain = (Dictionary<string, object>)plan["onGain"];
            for (int n = 1; n <= slots.Count; n++)
            {
                byCount[StrKey((double)n)] = slots.Take(n)
                    .SelectMany(s => Arr(Get(Obj(s), "hold"))).ToList();
                onGain[StrKey((double)n)] = new List<object>(Arr(Get(Obj(slots[n - 1]), "gain")));
            }
            return plan;
        }

        /// <summary>储能数 prev → next 的变化（chargeStep）。</summary>
        public static Dictionary<string, object> ChargeStep(Dictionary<string, object> plan, object prev, object next,
            List<object> slots = null)
        {
            if (slots == null) slots = Get(plan, "slots") as List<object>;
            int n = slots?.Count ?? 0;
            double pa = JsNum(prev);
            double pb = JsNum(next);
            int a = (int)Math.Max(0, Math.Min(n, double.IsNaN(pa) ? 0 : Math.Floor(pa)));
            int b = (int)Math.Max(0, Math.Min(n, double.IsNaN(pb) ? 0 : Math.Floor(pb)));
            var gain = new List<object>();
            var light = new List<object>();
            var dim = new List<object>();
            for (int i = a; i < b; i++)
            {
                gain.AddRange(Arr(Get(Obj(slots[i]), "gain")));
                light.Add((double)i);
            }
            for (int i = b; i < a; i++) dim.Add((double)i);
            return D("gain", gain, "light", light, "dim", dim, "released", (double)Math.Max(0, a - b));
        }

        /// <summary>充能计划里的每个键（chargeKeys）。</summary>
        public static List<object> ChargeKeys(Dictionary<string, object> plan)
        {
            var outp = new List<object>();
            foreach (var listObj in new[] { Get(plan, "slots"), Get(plan, "elite"), Get(plan, "eliteS3"),
                         Get(plan, "merged") })
                foreach (var sRaw in Arr(listObj))
                {
                    var s = Obj(sRaw);
                    foreach (var k in Arr(Get(s, "hold")).Concat(Arr(Get(s, "gain"))))
                        if (!outp.Contains(k)) outp.Add(k);
                }
            return outp;
        }
    }
}
