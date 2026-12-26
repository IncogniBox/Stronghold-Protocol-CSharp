// Stronghold.Sim.Parity / VfxSkillFxRunnerParity.cs
//
// public/js/render/vfx/skillfx.js 的 SkillFx 本体：假接线 + ops trace 对拍。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class SkillFakeHandle : ITalentFxHandle
    {
        public bool alive = true;
        public SkillFakeWiring w;
        public bool Alive => alive;
        public void Stop()
        {
            if (!alive) return;
            alive = false;
            w.stops++;
        }
    }

    sealed class SkillFakeWiring : ISkillFxWiring
    {
        static object JGet(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static string JStr(object v)
        {
            if (v == null) return "null";
            if (v is string s) return s;
            if (v is bool b) return b ? "true" : "false";
            if (v is double d) return d == Math.Floor(d) && !double.IsInfinity(d)
                ? ((long)d).ToString(CultureInfo.InvariantCulture)
                : d.ToString("R", CultureInfo.InvariantCulture);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public Dictionary<string, object> idx;
        public HashSet<string> lib = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, object> recs = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> views = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> targets = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> skins = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> fxKeys = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> heightAt = new Dictionary<string, object>(StringComparer.Ordinal);
        public HashSet<string> talentLive = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> statusShows = new HashSet<string>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> plays = new List<Dictionary<string, object>>();
        public List<SkillFakeHandle> handles = new List<SkillFakeHandle>();
        public List<Dictionary<string, object>> spawns = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> flys = new List<Dictionary<string, object>>();
        public List<TalentFxTimer> timers = new List<TalentFxTimer>();
        public bool active = true;
        public int stops;
        public double time;
        public object tier;

        public bool Active => active;
        public Dictionary<string, object> Idx => idx;
        public double Time => time;
        public List<TalentFxTimer> Timers => timers;
        public bool LibHas(string key) => key != null && lib.Contains(key);
        public object Tier => tier;
        public double? HeightAt(int r, int c)
            => heightAt.TryGetValue(r + "," + c, out var v) && v is double d ? d : (double?)null;
        public void Spawn(string key, double x, double y)
            => spawns.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["k"] = key, ["pos"] = new List<object> { x, y, 0.0 },
            });

        public object UnitKeyOf(Dictionary<string, object> v) => JGet(v, "key");

        public Dictionary<string, object> RecordOf(Dictionary<string, object> info)
        {
            if (info == null) return null;
            return recs.TryGetValue(JStr(JGet(info, "recKey")), out var r) ? r as Dictionary<string, object> : null;
        }

        public object SkinOf(Dictionary<string, object> info)
            => info != null && skins.TryGetValue(JStr(JGet(info, "spine")), out var s) ? s : null;

        public ITalentFxHandle PlayOn(string key, Dictionary<string, object> v, SkillFxPlayOpts o)
        {
            var h = new SkillFakeHandle { w = this };
            handles.Add(h);
            plays.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = key, ["id"] = v != null ? JGet(v, "id") : null,
                ["o"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["follow"] = o.follow ?? null, ["loop"] = o.loop ?? null, ["important"] = o.important ?? null,
                    ["toward"] = o.toward is Dictionary<string, object> tw ? JGet(tw, "id") ?? null : null,
                    ["flipFrom"] = o.flipFrom is Dictionary<string, object> ff ? JGet(ff, "id") ?? null : null,
                    ["strike"] = o.strike ?? null, ["skip"] = o.skip ?? null,
                    ["fxOwner"] = null,
                },
            });
            return h;
        }

        public int DirIndex(object directionType, Dictionary<string, object> v)
        {
            var d = JGet(v, "dirIndex");
            return d is double dd && Math.Floor(dd) == dd ? (int)dd : 0;
        }

        public Dictionary<string, object> UnitOf(Dictionary<string, object> v) => v;
        public Dictionary<string, object> ModeOf(Dictionary<string, object> u, Dictionary<string, object> v)
            => JGet(v, "mode") as Dictionary<string, object>;
        public Dictionary<string, object> ViewOf(object id)
            => views.TryGetValue(JStr(id), out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> LastTarget(object id)
            => targets.TryGetValue(JStr(id), out var t) ? t as Dictionary<string, object> : null;
        public object FormOf(Dictionary<string, object> v) => JGet(v, "form");
        public Dictionary<string, object> FormMap(object unitKey) => null;
        public double Frame => 0;
        public bool StatusShows(Dictionary<string, object> v, string key)
            => statusShows.Contains(JStr(JGet(v, "id")) + "|" + key);
        public string FxKey(string key, Dictionary<string, object> v)
            => fxKeys.TryGetValue(key, out var f) ? JStr(f) : key;

        public void Fly(Dictionary<string, object> proj, Dictionary<string, object> src, Dictionary<string, object> tgt,
            string kind, double time, object mount)
            => flys.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["src"] = src != null ? JGet(src, "id") : null,
                ["tgt"] = tgt != null ? JGet(tgt, "id") : null,
                ["kind"] = kind, ["time"] = time, ["mount"] = mount ?? null,
            });

        public bool TalentLoopsAlive(object id) => talentLive.Contains(JStr(id));
        public List<object> RowKeys(Dictionary<string, object> row, Dictionary<string, object> v, int n)
            => row != null && row.TryGetValue("keys", out var k) ? k as List<object> ?? new List<object>() : new List<object>();
    }

    static int CompareVfxSkillFxRunner(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var w = new SkillFakeWiring();
            w.idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
            foreach (var x in (FromJson(spec.GetProperty("lib")) as List<object> ?? new List<object>())) w.lib.Add(JStrStatic(x));
            if (spec.TryGetProperty("recs", out var recs))
                foreach (var p in recs.EnumerateObject()) w.recs[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("views", out var views))
                foreach (var p in views.EnumerateObject()) w.views[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("targets", out var targets))
                foreach (var p in targets.EnumerateObject()) w.targets[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("skins", out var skins))
                foreach (var p in skins.EnumerateObject()) w.skins[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("fxKeys", out var fxKeys))
                foreach (var p in fxKeys.EnumerateObject()) w.fxKeys[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("heightAt", out var heightAt))
                foreach (var p in heightAt.EnumerateObject()) w.heightAt[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("talentLive", out var tl))
                foreach (var x in (FromJson(tl) as List<object> ?? new List<object>())) w.talentLive.Add(JStrStatic(x));
            if (spec.TryGetProperty("statusShows", out var ss))
                foreach (var x in (FromJson(ss) as List<object> ?? new List<object>())) w.statusShows.Add(JStrStatic(x));

            var fx = new VfxSkillFxRunner(w);
            var trace = new List<object>();
            int cursor = 0, spawnCursor = 0, flyCursor = 0;
            VfxSkillFxRunner.SkillAttackFx lastFx = null;

            Dictionary<string, object> ViewOf(JsonElement op, string id)
            {
                var arr = spec.GetProperty("views");
                var baseV = arr.GetProperty(id);
                if (!op.TryGetProperty("over", out var over) || !over.TryGetProperty(id, out var oo))
                    return FromJson(baseV) as Dictionary<string, object>;
                var merged = new Dictionary<string, object>(FromJson(baseV) as Dictionary<string, object>, StringComparer.Ordinal);
                foreach (var p in oo.EnumerateObject()) merged[p.Name] = FromJson(p.Value);
                return merged;
            }

            foreach (var op in spec.GetProperty("ops").EnumerateArray())
            {
                string kind = op.GetProperty("op").GetString();
                object ret = null;
                switch (kind)
                {
                    case "frame": fx.AdvanceFrame(); ret = fx.Frame; break;
                    case "deployed": ret = fx.Deployed(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>); break;
                    case "skill": ret = fx.Skill(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>,
                        op.GetProperty("on").ValueKind == JsonValueKind.True); break;
                    case "release": fx.Release(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>); break;
                    case "cast": ret = fx.Cast(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>,
                        FromJson(op.GetProperty("slot")), op.TryGetProperty("dur", out var dur) ? FromJson(dur) : null); break;
                    case "seen": ret = fx.Seen(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>,
                        op.GetProperty("heal").ValueKind == JsonValueKind.True,
                        op.GetProperty("claimed").ValueKind == JsonValueKind.True); break;
                    case "trigger": ret = fx.Trigger(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>); break;
                    case "attackFx":
                    {
                        lastFx = fx.AttackFx(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("src").GetString())) as Dictionary<string, object>,
                            FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("tgt").GetString())) as Dictionary<string, object>,
                            op.GetProperty("kind").GetString(), null);
                        ret = FxSum(lastFx);
                        break;
                    }
                    case "casts":
                        if (lastFx != null)
                            fx.Casts(lastFx,
                                FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("src").GetString())) as Dictionary<string, object>,
                                op.TryGetProperty("tgt", out var tgtEl) ? FromJson(spec.GetProperty("views").GetProperty(tgtEl.GetString())) as Dictionary<string, object> : null,
                                op.GetProperty("phase").GetString(),
                                op.TryGetProperty("info", out var infoEl) ? FromJson(infoEl) as Dictionary<string, object> : null);
                        break;
                    case "attacked": if (lastFx != null) fx.Attacked(lastFx); break;
                    case "landed":
                    {
                        if (lastFx == null) { ret = null; break; }
                        var m = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["groups"] = lastFx.fx["hit"], ["hitOpts"] = lastFx.fx["hitOpts"], ["seed"] = 0.0,
                            ["buffs"] = lastFx.buffs, ["U"] = lastFx.U,
                            ["src"] = FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("src").GetString())),
                        };
                        ret = fx.Landed(m, FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>,
                            FromJson(op.GetProperty("k")));
                        break;
                    }
                    case "released":
                        ret = (double)fx.Released(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("src").GetString())) as Dictionary<string, object>,
                            FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("tgt").GetString())) as Dictionary<string, object>,
                            op.GetProperty("kind").GetString(), w.time);
                        break;
                    case "simFx":
                        ret = fx.SimFx(op.GetProperty("kind").GetString(), op.GetProperty("x").GetDouble(),
                            op.GetProperty("y").GetDouble(), op.TryGetProperty("extra", out var ex) ? FromJson(ex) as Dictionary<string, object> : null);
                        break;
                    case "auraHit":
                        ret = fx.AuraHit(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>,
                            op.GetProperty("claimed").ValueKind == JsonValueKind.True);
                        break;
                    case "sync":
                    {
                        var list = new List<Dictionary<string, object>>();
                        foreach (var idEl in op.GetProperty("views").EnumerateArray()) list.Add(ViewOf(op, idEl.GetString()));
                        fx.Sync(list);
                        break;
                    }
                    case "keys":
                    {
                        var list = new List<Dictionary<string, object>>();
                        foreach (var idEl in op.GetProperty("views").EnumerateArray())
                            list.Add(FromJson(spec.GetProperty("views").GetProperty(idEl.GetString())) as Dictionary<string, object>);
                        ret = fx.Keys(list);
                        break;
                    }
                    case "clear": fx.Clear(); break;
                    case "tier": w.tier = FromJson(op.GetProperty("value")); break;
                    case "advance":
                    {
                        w.time += op.GetProperty("dt").GetDouble();
                        var due = w.timers.Where(x => x.At <= w.time).ToList();
                        foreach (var x in due)
                        {
                            w.timers.Remove(x);
                            x.Fn();
                        }
                        break;
                    }
                    default:
                        Fail("vxfr: 未知 op " + kind);
                        break;
                }
                var plays = w.plays.Skip(cursor).Select(p => (object)p).ToList();
                cursor = w.plays.Count;
                var spawns = w.spawns.Skip(spawnCursor).Select(x => (object)x).ToList();
                spawnCursor = w.spawns.Count;
                var flys = w.flys.Skip(flyCursor).Select(x => (object)x).ToList();
                flyCursor = w.flys.Count;
                trace.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["op"] = kind, ["ret"] = ret, ["plays"] = plays, ["stops"] = (double)w.stops,
                    ["timers"] = (double)w.timers.Count, ["time"] = w.time, ["frame"] = fx.Frame,
                    ["spawns"] = spawns, ["flys"] = flys,
                });
            }
            CheckStr("vxfr trace", Canon(trace), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx skillfx runner: " + n + " 项");
        return n;
    }

    static object FxSum(VfxSkillFxRunner.SkillAttackFx r)
    {
        if (r == null) return null;
        List<object> Keys(List<object> rows) => rows.Select(e => GetStatic(e, "key")).ToList();
        var hit = (GetStatic(r.fx, "hit") as List<object> ?? new List<object>())
            .Select(g => (object)Keys(g as List<object> ?? new List<object>())).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["u"] = r.U != null ? r.U.id : null,
            ["replace"] = r.replace, ["projectile"] = r.projectile ?? null, ["late"] = r.late,
            ["shot"] = r.shot != null,
            ["cast"] = Keys(GetStatic(r.fx, "cast") as List<object> ?? new List<object>()),
            ["range"] = Keys(GetStatic(r.fx, "range") as List<object> ?? new List<object>()),
            ["aim"] = Keys(GetStatic(r.fx, "aim") as List<object> ?? new List<object>()),
            ["hit"] = hit,
            ["buffs"] = Keys(r.buffs),
        };
    }

    static object GetStatic(object o, string k)
        => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

    static string JStrStatic(object v)
    {
        if (v == null) return "null";
        if (v is string s) return s;
        if (v is double d) return d == Math.Floor(d) ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString("R", CultureInfo.InvariantCulture);
        if (v is bool b) return b ? "true" : "false";
        return Convert.ToString(v, CultureInfo.InvariantCulture);
    }
}
