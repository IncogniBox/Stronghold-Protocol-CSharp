// Stronghold.Sim.Parity / VfxFunnelFxParity.cs
//
// public/js/render/vfx/funnelfx.js 的 FunnelFx：假接线 + ops trace 对拍。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FunnelFakeHandle : IFunnelHandle
    {
        public bool alive = true;
        public FunnelFakeWiring w;
        public bool Alive => alive;
        public void Stop() { if (alive) { alive = false; w.stops++; } }
        public void Kill() { if (alive) { alive = false; w.kills++; } }
    }

    sealed class FunnelFakeWiring : IFunnelFxWiring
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
        public Dictionary<string, object> defs = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> recs = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> views = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> fxKeys = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> skillOn = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> skillIds = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> flightTimes = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> plays = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> spawns = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> flys = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> flights = new List<Dictionary<string, object>>();
        public List<TalentFxTimer> timers = new List<TalentFxTimer>();
        public double time, skillsFrame;
        public int stops, kills;

        public bool Active => true;
        public Dictionary<string, object> Idx => idx;
        public double Time => time;
        public List<TalentFxTimer> Timers => timers;
        public object Tier => null;
        public double? HeightAt(int row, int col) => row == 0 && col == 0 ? 0.4 : 0;

        static Dictionary<string, object> Track(Action<FxTrack> track)
        {
            if (track == null) return null;
            var fx = new FxTrack();
            track(fx);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["anchor"] = new List<object> { fx.Anchor[0], fx.Anchor[1], fx.Anchor[2] },
                ["mirror"] = fx.Mirror, ["yaw"] = fx.Yaw, ["pitch"] = fx.Pitch, ["jit"] = fx.Jit,
            };
        }

        public IFunnelHandle SpawnTracked(string key, double[] pos, double groundZ, bool loop, bool important,
            Action<FxTrack> track)
        {
            spawns.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["k"] = key, ["pos"] = pos.Cast<object>().ToList(), ["groundZ"] = groundZ,
                ["loop"] = loop, ["important"] = important, ["track"] = Track(track),
            });
            return new FunnelFakeHandle { w = this };
        }

        public object LibDef(string key) => defs.TryGetValue(key, out var d) ? d : null;
        public Dictionary<string, object> RecordOf(Dictionary<string, object> info)
            => info != null && recs.TryGetValue(JStr(JGet(info, "recKey")), out var r) ? r as Dictionary<string, object> : null;
        public object UnitKeyOf(Dictionary<string, object> v) => JGet(v, "key");
        public string FxKey(string key, Dictionary<string, object> v)
        {
            if (fxKeys.TryGetValue(key, out var f)) return JStr(f);
            return lib.Contains(key) ? key : null;
        }
        public Dictionary<string, object> UnitOf(Dictionary<string, object> v) => v;
        public Dictionary<string, object> ModeOf(Dictionary<string, object> u, Dictionary<string, object> v)
            => JGet(v, "mode") as Dictionary<string, object>;
        public Dictionary<string, object> Pose(Dictionary<string, object> v) => v;
        public Dictionary<string, object> SkinFor(Dictionary<string, object> v) => null;
        public Dictionary<string, object> ViewOf(object id)
            => views.TryGetValue(JStr(id), out var v) ? v as Dictionary<string, object> : null;
        public bool SkillOn(Dictionary<string, object> v)
            => JGet(v, "id") is object id && skillOn.TryGetValue(JStr(id), out var on) && (on is bool b && b);
        public string SkillId(Dictionary<string, object> v)
        {
            var id = JGet(v, "id");
            return id != null && skillIds.TryGetValue(JStr(id), out var s) ? JStr(s) : null;
        }
        public double SkillsFrame => 0;

        public IFunnelHandle PlayOn(string key, Dictionary<string, object> v, FunnelPlayOpts o)
        {
            plays.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = key, ["id"] = v != null ? JGet(v, "id") : null,
                ["o"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["follow"] = o.follow ?? null, ["loop"] = o.loop ?? null, ["important"] = o.important ?? null,
                    ["skip"] = o.skip ?? null,
                    ["flipFrom"] = o.flipFrom is Dictionary<string, object> ff ? JGet(ff, "id") ?? null : null,
                    ["fxOwner"] = null,
                    ["track"] = Track(o.track),
                },
            });
            return new FunnelFakeHandle { w = this };
        }

        public double FlightTime(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind)
        {
            flights.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["src"] = src != null ? JGet(src, "id") : null,
                ["tgt"] = tgt != null ? JGet(tgt, "id") : null, ["kind"] = kind,
            });
            return flightTimes.TryGetValue(kind, out var t) && t is double d ? d : 0.2;
        }

        public void Fly(Dictionary<string, object> proj, Dictionary<string, object> src, Dictionary<string, object> tgt,
            string kind, double time, double? mount)
            => flys.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["src"] = src != null ? JGet(src, "id") : null,
                ["tgt"] = tgt != null ? JGet(tgt, "id") : null,
                ["kind"] = kind, ["time"] = time, ["mount"] = mount ?? null,
            });
    }

    static int CompareVfxFunnelFx(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var w = new FunnelFakeWiring();
            w.idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
            foreach (var x in (FromJson(spec.GetProperty("lib")) as List<object> ?? new List<object>()))
                w.lib.Add(JStrStatic(x).ToLowerInvariant());
            if (spec.TryGetProperty("defs", out var defs))
                foreach (var p in defs.EnumerateObject()) w.defs[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("recs", out var recs))
                foreach (var p in recs.EnumerateObject()) w.recs[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("views", out var views))
                foreach (var p in views.EnumerateObject()) w.views[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("fxKeys", out var fxKeys))
                foreach (var p in fxKeys.EnumerateObject()) w.fxKeys[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("skillOn", out var skillOn))
                foreach (var p in skillOn.EnumerateObject()) w.skillOn[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("skillIds", out var skillIds))
                foreach (var p in skillIds.EnumerateObject()) w.skillIds[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("flightTimes", out var ft))
                foreach (var p in ft.EnumerateObject()) w.flightTimes[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("skillsFrame", out var sf) && sf.ValueKind == JsonValueKind.Number)
                w.skillsFrame = sf.GetDouble();

            var fx = new VfxFunnelFx(w);
            var trace = new List<object>();
            int pc = 0, sc = 0, fc = 0, flc = 0;

            Dictionary<string, object> ViewOf(JsonElement op, string id)
            {
                var baseV = spec.GetProperty("views").GetProperty(id);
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
                    case "frame": w.skillsFrame++; break;
                    case "skill": ret = fx.Skill(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>,
                        op.GetProperty("on").ValueKind == JsonValueKind.True); break;
                    case "release": fx.Release(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>); break;
                    case "attack":
                        ret = fx.Attack(
                            FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("src").GetString())) as Dictionary<string, object>,
                            FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("tgt").GetString())) as Dictionary<string, object>,
                            op.GetProperty("kind").GetString(), op.GetProperty("time").GetDouble(),
                            op.TryGetProperty("again", out var ag) && ag.ValueKind == JsonValueKind.True,
                            op.TryGetProperty("wound", out var wo) && wo.ValueKind == JsonValueKind.True);
                        break;
                    case "damage":
                        ret = fx.Damage(FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("v").GetString())) as Dictionary<string, object>,
                            op.GetProperty("time").GetDouble(),
                            op.TryGetProperty("type", out var ty) && ty.ValueKind == JsonValueKind.String ? ty.GetString() : null);
                        break;
                    case "castStart":
                        ret = fx.CastStart(
                            FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("src").GetString())) as Dictionary<string, object>,
                            FromJson(spec.GetProperty("views").GetProperty(op.GetProperty("tgt").GetString())) as Dictionary<string, object>,
                            op.GetProperty("kind").GetString(),
                            op.TryGetProperty("info", out var infoEl) ? FromJson(infoEl) as Dictionary<string, object> : null);
                        break;
                    case "simFx":
                        ret = fx.SimFx(op.GetProperty("kind").GetString(), op.GetProperty("x").GetDouble(),
                            op.GetProperty("y").GetDouble(), FromJson(op.GetProperty("extra")) as Dictionary<string, object>);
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
                    case "advance":
                    {
                        w.time += op.GetProperty("dt").GetDouble();
                        var due = w.timers.Where(x => x.At <= w.time).ToList();
                        foreach (var x in due) { w.timers.Remove(x); x.Fn(); }
                        break;
                    }
                    default:
                        Fail("vxffx: 未知 op " + kind);
                        break;
                }
                var plays = w.plays.Skip(pc).Select(p => (object)p).ToList();
                pc = w.plays.Count;
                var spawns = w.spawns.Skip(sc).Select(p => (object)p).ToList();
                sc = w.spawns.Count;
                var flys = w.flys.Skip(fc).Select(p => (object)p).ToList();
                fc = w.flys.Count;
                var flights = w.flights.Skip(flc).Select(p => (object)p).ToList();
                flc = w.flights.Count;
                trace.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["op"] = kind, ["ret"] = ret, ["plays"] = plays, ["spawns"] = spawns, ["flys"] = flys,
                    ["flights"] = flights, ["stops"] = (double)w.stops, ["kills"] = (double)w.kills,
                    ["timers"] = (double)w.timers.Count, ["time"] = w.time,
                });
            }
            CheckStr("vxffx trace", Canon(trace), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx funnel fx: " + n + " 项");
        return n;
    }
}
