// Stronghold.Sim / Render/VfxFunnels.cs
//
// 逐行移植自 public/js/render/vfx/funnels.js：驭械术士的浮游单元（DESIGN §35.18）从 index.json 读出的计划——
// 哪个模式的哪几枚单元浮在哪里、怎么攻击（飞行 / AttachToTarget）、离开/回来放什么、荒芜拉普兰德 S3 的散开狼；
// 以及计划键（预载）与「攻击前先浮几枚」。纯逻辑，不碰 GL / DOM（播放由 funnelfx.js 负责）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class VfxFunnels
    {
        public static readonly Regex FUNNEL_CLASS = new Regex("Funnel", RegexOptions.CultureInvariant);
        static readonly Regex FUNNEL_SHOT = new Regex("MultiFunnelNormalAttack", RegexOptions.CultureInvariant);
        static readonly Regex MOVE_SWITCH = new Regex("MovementSwitchController", RegexOptions.CultureInvariant);
        static readonly Regex PASSIVE_BUFF = new Regex("PassiveBuff", RegexOptions.CultureInvariant);
        static readonly Regex ATTACH_SUFFIX = new Regex("_attach$", RegexOptions.CultureInvariant);
        static readonly Regex INITIAL_RE = new Regex("被动效果[：:]\\s*浮游单元\\s*\\+\\s*(\\d+)", RegexOptions.CultureInvariant);

        static string Lc(object k) => k is string s && s.Length > 0 ? s.ToLowerInvariant() : null;

        static bool IsObj(object v) => v is Dictionary<string, object>;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static string First(object list)
        {
            if (!(list is List<object> l)) return null;
            foreach (var x in l)
            {
                var k = Lc(x);
                if (!string.IsNullOrEmpty(k)) return k;
            }
            return null;
        }

        static double Num0(object v)
        {
            double d = JsNumber(v);
            return double.IsNaN(d) || double.IsInfinity(d) ? 0 : d;
        }

        static double JsNumber(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                string t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsed) ? parsed : double.NaN;
            }
            if (v == null) return 0;
            return double.NaN;
        }

        static List<object> GroupsOf(object list)
        {
            var outp = new List<object>();
            if (!(list is List<object> l)) return outp;
            foreach (var gRaw in l)
            {
                var g = gRaw as Dictionary<string, object>;
                var eff = Get(g, "effectsWhenHit") as List<object>;
                var arr = eff == null ? new List<object>() : eff.Select(Lc).Where(x => !string.IsNullOrEmpty(x)).Cast<object>().ToList();
                if (arr.Count > 0) outp.Add(arr);
            }
            return outp;
        }

        /// <summary>一个浮游单元投射物放什么：SequenceEffectBehaviour 的分组、重载分组、AttachToTarget 的延迟、飞行主效果。</summary>
        public static Dictionary<string, object> ProjectileHits(Dictionary<string, object> proj)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["groups"] = new List<object>(), ["overload"] = null, ["delay"] = 0.0, ["attach"] = false,
                ["main"] = Lc(Get(proj, "main")),
            };
            if (!IsObj(proj)) return outp;
            var onHit = (Get(proj, "onHit") as List<object>)?.Select(Lc).Where(x => !string.IsNullOrEmpty(x)).Cast<object>().ToList()
                        ?? new List<object>();
            List<object> seq = null;
            if (Get(proj, "behaviours") is List<object> behs)
                foreach (var bRaw in behs)
                {
                    var b = bRaw as Dictionary<string, object>;
                    var f = Get(b, "fields") as Dictionary<string, object> ?? new Dictionary<string, object>();
                    var cls = Get(b, "class") as string;
                    if (cls == "SequenceEffectBehaviour")
                    {
                        var g = GroupsOf(Get(f, "_effectGroups"));
                        if (g.Count > 0) seq = g;
                        if (Truthy(Get(f, "_enableOverloadEffect")))
                        {
                            var o = GroupsOf(Get(f, "_overloadGroups"));
                            if (o.Count > 0) outp["overload"] = o;
                        }
                    }
                    else if (cls == "AttachToTarget")
                    {
                        outp["attach"] = true;
                        if (Truthy(Get(f, "_delayAfterReached")))
                            outp["delay"] = Math.Max(0, Math.Min(3, Num0(Get(f, "_delayTime"))));
                    }
                }
            if (seq != null)
            {
                var groups = new List<object>();
                foreach (List<object> g in seq)
                {
                    var merged = new List<object>(g);
                    foreach (var k in onHit) if (!merged.Contains(k)) merged.Add(k);
                    groups.Add(merged);
                }
                outp["groups"] = groups;
            }
            else if (onHit.Count > 0) outp["groups"] = new List<object> { onHit };
            return outp;
        }

        static Dictionary<string, object> FunnelOf(object abRaw, int i, Dictionary<string, object> projs)
        {
            var ab = abRaw as Dictionary<string, object>;
            if (!IsObj(ab)) return null;
            var em = (Get(ab, "emitters") as List<object>)?.Select(x => x as Dictionary<string, object>)
                .FirstOrDefault(e => Get(e, "class") as string == "FunnelEffectEmitter");
            var pk = Lc(Get(ab, "projectileKey"));
            var proj = pk != null && projs != null && projs.TryGetValue(pk, out var pv) && IsObj(pv)
                ? pv as Dictionary<string, object> : null;
            var h = ProjectileHits(proj);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["i"] = (double)i,
                ["node"] = Get(ab, "node") as string,
                ["mount"] = VfxSkills.MountPointType(Get(ab, "mount")),
                ["projectileKey"] = proj != null ? pk : null,
                ["idle"] = First(Get(em, "idleEffect")),
                ["back"] = Truthy(Get(em, "useIdleBackEffect")) ? First(Get(em, "idleBackEffect")) : null,
                ["overload"] = Truthy(Get(em, "useOverloadEffect")) ? First(Get(em, "overloadIdleEffect")) : null,
                ["appear"] = First(Get(em, "appearEffect")),
                ["disappear"] = First(Get(em, "disappearEffect")),
                ["hits"] = h["groups"],
                ["overloadHits"] = h["overload"],
                ["delay"] = h["delay"],
                ["attach"] = h["attach"],
            };
        }

        /// <summary>普通技能的施放行（emitter 的 _castEffects → uses）。</summary>
        static List<object> CastRows(Dictionary<string, object> ab)
        {
            var outp = new List<object>();
            if (!(Get(ab, "uses") is List<object> uses)) return outp;
            foreach (var uRaw in uses)
            {
                var u = uRaw as Dictionary<string, object>;
                if (!IsObj(u) || Get(u, "list") as string != "cast") continue;
                if (!(Get(u, "keys") is List<object> keys)) continue;
                foreach (var kRaw in keys)
                {
                    var k = Lc(kRaw);
                    if (k == null) continue;
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = k, ["phase"] = VfxSkillFx.CastPhase(u),
                        ["loop"] = u.TryGetValue("oneshot", out var os) && os is bool ob && !ob,
                    });
                }
            }
            return outp;
        }

        /// <summary>散开单元飞行的运动参数（客户端数值）。</summary>
        static Dictionary<string, object> MovementOf(Dictionary<string, object> proj)
        {
            var mv = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["spread"] = null, ["chase"] = null, ["hover"] = null, ["offset"] = null, ["trace"] = null,
            };
            if (!(Get(proj, "behaviours") is List<object> behs)) return mv;
            foreach (var bRaw in behs)
            {
                var b = bRaw as Dictionary<string, object>;
                var f = Get(b, "fields") as Dictionary<string, object> ?? new Dictionary<string, object>();
                var cls = Get(b, "class") as string;
                if (cls == "AdvancedMovement")
                {
                    bool dyn = Truthy(Get(f, "_useDynamicSpeed"));
                    var m = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["v0"] = Num0(Get(f, "_speed")),
                        ["acc"] = dyn ? Num0(Get(f, "_deltaSpeedPerSec")) : 0.0,
                        ["max"] = dyn ? Num0(Get(f, "_finalSpeed")) : Num0(Get(f, "_speed")),
                    };
                    if (Truthy(Get(f, "_awayFromSourceAsDirection"))) mv["spread"] = m; else mv["chase"] = m;
                }
                else if (cls == "HoveringInPlaceMovement")
                {
                    mv["hover"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["r"] = Num0(Get(f, "_radius")), ["v"] = Num0(Get(f, "_speed")),
                    };
                }
                else if (MOVE_SWITCH.IsMatch(cls ?? ""))
                {
                    var arr = Get(f, "_randomOffsetMax") as List<object>;
                    double hi = arr != null && arr.Count > 0 ? JsNumber(arr[0]) : double.NaN;
                    if (!double.IsNaN(hi) && !double.IsInfinity(hi)) mv["offset"] = Math.Abs(hi);
                    var trace = Get(f, "_traceTargetBuff") as Dictionary<string, object>;
                    mv["trace"] = Lc(Get(trace, "overrideEffectKey"));
                }
            }
            return mv;
        }

        /// <summary>锁住目标期间，_attach 投射物留下的 buff 效果（额外 buff 的 override key）。</summary>
        static string LatchedMark(Dictionary<string, object> proj)
        {
            if (!(Get(proj, "behaviours") is List<object> behs)) return null;
            foreach (var bRaw in behs)
            {
                var b = bRaw as Dictionary<string, object>;
                var ctl = Get(b, "fields") as Dictionary<string, object>;
                ctl = Get(ctl, "_actionController") as Dictionary<string, object>;
                var extra = Get(ctl, "_extraBuffsInTheEnd") as List<object>;
                if (extra == null) continue;
                foreach (var xRaw in extra)
                {
                    var k = Lc(Get(xRaw as Dictionary<string, object>, "overrideEffectKey"));
                    if (k != null) return k;
                }
            }
            return null;
        }

        static Dictionary<string, object> DispersedOf(Dictionary<string, object> ab, Dictionary<string, object> projs)
        {
            var pks = (Get(ab, "projectiles") as List<object>)?.Select(Lc)
                .Where(k => k != null && projs != null && projs.TryGetValue(k, out var p) && IsObj(p))
                .ToList() ?? new List<string>();
            var flights = pks.Where(k =>
            {
                if (ATTACH_SUFFIX.IsMatch(k)) return false;
                var p = (Dictionary<string, object>)projs[k];
                return Truthy(Get(p, "main")) || Truthy(Get(p, "movement"));
            }).ToList();
            if (flights.Count == 0) return null;
            var units = new List<object>();
            for (int i = 0; i < flights.Count; i++)
            {
                var pk = flights[i];
                var att = pks.Contains(pk + "_attach") ? pk + "_attach" : null;
                units.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["i"] = (double)i, ["flight"] = pk, ["attach"] = att,
                    ["main"] = Lc(Get((Dictionary<string, object>)projs[pk], "main")),
                    ["hits"] = att != null ? ProjectileHits((Dictionary<string, object>)projs[att])["groups"] : new List<object>(),
                });
            }
            var mv = MovementOf((Dictionary<string, object>)projs[flights[0]]);
            string latched = units.Select(u =>
            {
                var att = ((Dictionary<string, object>)u)["attach"] as string;
                return att != null ? LatchedMark((Dictionary<string, object>)projs[att]) : null;
            }).FirstOrDefault(x => x != null);
            var start = new List<object>();
            if (Get(ab, "uses") is List<object> uses)
                foreach (var uRaw in uses)
                {
                    var u = uRaw as Dictionary<string, object>;
                    if (!IsObj(u) || Get(u, "on") as string != "owner") continue;
                    var role = Get(u, "role") as string;
                    if (role != "loop" && role != "start") continue;
                    var life = Get(u, "life") as Dictionary<string, object>;
                    double s = Get(life, "type") as string == "LIMITED" && JsNumber(Get(life, "time")) > 0
                        ? JsNumber(Get(life, "time")) : 0;
                    if (!(Get(u, "keys") is List<object> keys)) continue;
                    foreach (var kRaw in keys)
                    {
                        var k = Lc(kRaw);
                        if (k != null) start.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = k, ["s"] = s });
                    }
                }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = Get(ab, "name"),
                ["node"] = Get(ab, "node"),
                ["modes"] = Get(ab, "modes") as List<object> ?? new List<object>(),
                ["units"] = units, ["start"] = start,
                ["marks"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["trace"] = mv["trace"], ["latched"] = latched,
                },
                ["move"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["spread"] = mv["spread"], ["chase"] = mv["chase"], ["hover"] = mv["hover"], ["offset"] = mv["offset"],
                },
            };
        }

        /// <summary>一个 index 单位的浮游单元计划；没有则 null。</summary>
        public static Dictionary<string, object> FunnelPlan(Dictionary<string, object> idx, string unitKey)
        {
            var units = Get(idx, "units") as Dictionary<string, object>;
            var unit = unitKey != null && units != null && units.TryGetValue(unitKey, out var u) ? u as Dictionary<string, object> : null;
            if (!IsObj(unit)) return null;
            var projs = Get(idx, "projectiles") as Dictionary<string, object> ?? new Dictionary<string, object>();
            var prefabs = Get(idx, "prefabs") as Dictionary<string, object> ?? new Dictionary<string, object>();
            var modes = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(unit, "modes") is List<object> modeList)
                foreach (var mRaw in modeList)
                {
                    var m = mRaw as Dictionary<string, object>;
                    var a = Get(m, "attack") as Dictionary<string, object>;
                    if (!IsObj(a) || !FUNNEL_CLASS.IsMatch(Get(a, "class") as string ?? "")) continue;
                    var funnels = new List<object>();
                    if (Get(a, "abilities") is List<object> abs)
                        for (int i = 0; i < abs.Count; i++)
                        {
                            var f = FunnelOf(abs[i], i, projs);
                            if (f != null) funnels.Add(f);
                        }
                    if (funnels.Count == 0) continue;
                    string modeKey;
                    if (m != null && m.TryGetValue("name", out var nv))
                        modeKey = nv == null ? "null" : nv is string ns ? ns
                            : Convert.ToString(nv, System.Globalization.CultureInfo.InvariantCulture);
                    else modeKey = "undefined";
                    modes[modeKey] =
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["name"] = Get(m, "name"), ["cls"] = Get(a, "class"), ["body"] = Lc(Get(a, "projectileKey")),
                            ["funnels"] = funnels,
                            ["idle"] = funnels.Any(f => ((Dictionary<string, object>)f)["idle"] != null),
                        };
                }
            var general = new List<object>();
            Dictionary<string, object> dispersed = null;
            var abilities = Get(unit, "abilities") as List<object> ?? new List<object>();
            foreach (var abRaw in abilities)
            {
                var ab = abRaw as Dictionary<string, object>;
                if (!IsObj(ab) || !FUNNEL_CLASS.IsMatch(Get(ab, "class") as string ?? "")) continue;
                if (FUNNEL_SHOT.IsMatch(Get(ab, "class") as string ?? ""))
                {
                    var sub = (Get(ab, "abilities") as List<object>)?.Select(x => x as Dictionary<string, object>)
                        .FirstOrDefault(x => FUNNEL_SHOT.IsMatch(Get(x, "class") as string ?? ""));
                    var pk = Lc(Get(sub, "projectileKey"));
                    if (pk == null)
                    {
                        var pl = Get(ab, "projectiles") as List<object>;
                        pk = pl != null && pl.Count > 0 ? Lc(pl[0]) : null;
                    }
                    var gModes = Get(ab, "modes") as List<object>;
                    if (gModes == null || gModes.Count == 0) gModes = new List<object> { "Default" };
                    general.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["name"] = Get(ab, "name"), ["node"] = Get(ab, "node"), ["modes"] = gModes,
                        ["mount"] = VfxSkills.MountPointType(Get(sub, "mount")),
                        ["projectileKey"] = pk != null && projs.TryGetValue(pk, out var pv) && IsObj(pv) ? pk : null,
                        ["cast"] = CastRows(ab), ["idle"] = new List<object>(),
                    });
                }
                else if (dispersed == null) dispersed = DispersedOf(ab, projs);
            }
            var idleNodes = new List<string>();
            foreach (var gRaw in general)
            {
                var g = (Dictionary<string, object>)gRaw;
                var gModes = (List<object>)g["modes"];
                foreach (var abRaw in abilities)
                {
                    var ab = abRaw as Dictionary<string, object>;
                    if (!IsObj(ab) || Get(ab, "kind") as string != "general" || Get(ab, "when") as string != "passive"
                        || !PASSIVE_BUFF.IsMatch(Get(ab, "class") as string ?? "")) continue;
                    var ms = Get(ab, "modes") as List<object>;
                    if (ms == null || ms.Count == 0) ms = new List<object> { "Default" };
                    if (!ms.All(x => gModes.Contains(x))) continue;
                    if (!(Get(ab, "uses") is List<object> uses)) continue;
                    foreach (var uRaw in uses)
                    {
                        var use = uRaw as Dictionary<string, object>;
                        if (!IsObj(use) || Get(use, "on") as string != "owner" || Get(use, "role") as string != "loop") continue;
                        if (!(Get(use, "keys") is List<object> keys)) continue;
                        var gIdle = (List<object>)g["idle"];
                        foreach (var kRaw in keys)
                        {
                            var key = Lc(kRaw);
                            var prefab = key != null && prefabs.TryGetValue(key, out var pfv) ? pfv as Dictionary<string, object> : null;
                            var followRaw = Get(prefab, "follow");
                            double? follow = followRaw is double fd && !double.IsNaN(fd) && Math.Floor(fd) == fd ? fd : (double?)null;
                            if (key == null || !follow.HasValue || gIdle.Any(x => (string)((Dictionary<string, object>)x)["key"] == key))
                                continue;
                            var node = Get(ab, "node");
                            gIdle.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["key"] = key, ["node"] = node, ["mount"] = follow.Value,
                            });
                            if (Truthy(node) && !idleNodes.Contains(node as string)) idleNodes.Add(node as string);
                        }
                    }
                }
            }
            var skills = new Dictionary<string, object>(StringComparer.Ordinal);
            if (Get(unit, "skills") is Dictionary<string, object> sk)
                foreach (var kv in sk)
                {
                    var s = kv.Value as Dictionary<string, object>;
                    var ab = (Get(s, "abilities") as List<object>)?.Select(x => x as Dictionary<string, object>)
                        .FirstOrDefault(x => FUNNEL_SHOT.IsMatch(Get(x, "class") as string ?? ""));
                    var pk = Lc(Get(ab, "projectileKey"));
                    if (ab != null && pk != null && projs.TryGetValue(pk, out var pv) && IsObj(pv))
                        skills[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["mount"] = VfxSkills.MountPointType(Get(ab, "mount")), ["projectileKey"] = pk,
                        };
                }
            if (modes.Count == 0 && general.Count == 0 && dispersed == null && skills.Count == 0) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["unitKey"] = unitKey, ["modes"] = modes, ["general"] = general, ["skills"] = skills,
                ["dispersed"] = dispersed, ["idleNodes"] = idleNodes.Cast<object>().ToList(),
            };
        }

        /// <summary>计划能播的每个效果键（预载）。</summary>
        public static List<string> PlanKeysList(Dictionary<string, object> plan, Dictionary<string, object> projs = null)
        {
            var outp = new List<string>();
            void Add(object k)
            {
                var key = Lc(k);
                if (key != null && !outp.Contains(key)) outp.Add(key);
            }
            void Proj(object pk)
            {
                var key = pk as string;
                if (key != null && projs != null && projs.TryGetValue(key, out var p) && p is Dictionary<string, object> pd)
                    foreach (var k in Get(pd, "effects") as List<object> ?? new List<object>()) Add(k);
            }
            if (plan == null) return outp;
            if (Get(plan, "modes") is Dictionary<string, object> modes)
                foreach (var mRaw in modes.Values)
                {
                    var m = mRaw as Dictionary<string, object>;
                    foreach (var fRaw in Get(m, "funnels") as List<object> ?? new List<object>())
                    {
                        var f = fRaw as Dictionary<string, object>;
                        foreach (var k in new[] { "idle", "back", "overload", "appear", "disappear" }) Add(Get(f, k));
                        var groups = new List<object>();
                        if (Get(f, "hits") is List<object> hs) groups.AddRange(hs);
                        if (Get(f, "overloadHits") is List<object> ohs) groups.AddRange(ohs);
                        foreach (List<object> g in groups) foreach (var k in g) Add(k);
                        Proj(Get(f, "projectileKey"));
                    }
                    Proj(Get(m, "body"));
                }
            foreach (var gRaw in Get(plan, "general") as List<object> ?? new List<object>())
            {
                var g = gRaw as Dictionary<string, object>;
                foreach (var eRaw in Get(g, "cast") as List<object> ?? new List<object>()) Add(Get(eRaw as Dictionary<string, object>, "key"));
                foreach (var eRaw in Get(g, "idle") as List<object> ?? new List<object>()) Add(Get(eRaw as Dictionary<string, object>, "key"));
                Proj(Get(g, "projectileKey"));
            }
            if (Get(plan, "skills") is Dictionary<string, object> skills)
                foreach (var sRaw in skills.Values) Proj(Get(sRaw as Dictionary<string, object>, "projectileKey"));
            if (Get(plan, "dispersed") is Dictionary<string, object> d)
            {
                foreach (var uRaw in Get(d, "units") as List<object> ?? new List<object>())
                {
                    var u = uRaw as Dictionary<string, object>;
                    Add(Get(u, "main"));
                    foreach (List<object> g in Get(u, "hits") as List<object> ?? new List<object>()) foreach (var k in g) Add(k);
                    Proj(Get(u, "flight")); Proj(Get(u, "attach"));
                }
                foreach (var eRaw in Get(d, "start") as List<object> ?? new List<object>()) Add(Get(eRaw as Dictionary<string, object>, "key"));
                var marks = Get(d, "marks") as Dictionary<string, object>;
                Add(Get(marks, "trace")); Add(Get(marks, "latched"));
            }
            return outp;
        }

        /// <summary>一个模式的 n 枚单元在攻击前先浮几枚：1 + 技能被动「浮游单元+N」。</summary>
        public static double InitialCount(Dictionary<string, object> srec, double n)
        {
            string desc = Get(srec, "desc") as string ?? "";
            var m = INITIAL_RE.Match(desc);
            double k = 1 + (m.Success ? double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 0);
            double baseN = (double)(int)Trunc(n);
            return Math.Max(1, Math.Min(Math.Max(1, baseN), k));
        }

        static double Trunc(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : Math.Truncate(v);
    }
}
