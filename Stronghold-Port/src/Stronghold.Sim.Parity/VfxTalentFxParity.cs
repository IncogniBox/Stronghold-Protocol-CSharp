// Stronghold.Sim.Parity / VfxTalentFxParity.cs
//
// public/js/render/vfx/talentfx.js 的对拍：用假接线跑同一份 ops 脚本，比较 playOn 记录 / stop / 计时器。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeHandle : ITalentFxHandle
    {
        public bool alive = true;
        public FakeWiring w;
        public bool Alive => alive;
        public void Stop()
        {
            if (!alive) return;
            alive = false;
            w.stops++;
        }
    }

    sealed class FakeWiring : ITalentFxWiring
    {
        static object JGet(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;
        static string JStr(object v)
        {
            if (v == null) return "null";
            if (v is string s) return s;
            if (v is bool b) return b ? "true" : "false";
            if (v is double d) return d == Math.Floor(d) && !double.IsInfinity(d)
                ? ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        }
        static int? JInt(object v)
        {
            if (v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d) return (int)d;
            return null;
        }

        public Dictionary<string, object> idx;
        public Dictionary<string, object> defs = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> recs = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> views = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> targets = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<object> funnelKeys = new List<object>();
        public List<Dictionary<string, object>> plays = new List<Dictionary<string, object>>();
        public List<FakeHandle> handles = new List<FakeHandle>();
        public List<TalentFxTimer> timers = new List<TalentFxTimer>();
        public bool active = true;
        public int stops;
        public double time, frame;

        public bool Active => active;
        public Dictionary<string, object> Idx => idx;
        public object UnitKeyOf(Dictionary<string, object> v) => JGet(v, "key");
        public Dictionary<string, object> RecordOf(Dictionary<string, object> info)
        {
            if (info == null) return null;
            var k = JStr(JGet(info, "recKey"));
            return recs.TryGetValue(k, out var r) ? r as Dictionary<string, object> : null;
        }
        public bool FunnelsOwns(object key, Dictionary<string, object> b) => funnelKeys.Any(x => Equals(x, key));
        public ITalentFxHandle PlayOn(string key, Dictionary<string, object> v, TalentFxPlayOpts o)
        {
            var h = new FakeHandle { w = this };
            handles.Add(h);
            plays.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = key,
                ["id"] = JGet(v, "id"),
                ["o"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["follow"] = o.follow ?? null, ["loop"] = o.loop ?? null, ["important"] = o.important ?? null,
                    ["toward"] = JGet(o.toward as Dictionary<string, object>, "id") ?? null,
                    ["flipFrom"] = JGet(o.flipFrom as Dictionary<string, object>, "id") ?? null,
                    ["fxOwner"] = null,
                },
            });
            return h;
        }
        public double Time => time;
        public List<TalentFxTimer> Timers => timers;
        public object LibDef(string key) => defs.TryGetValue(key, out var d) ? d : VfxTalentFx.MissingDef;
        public int DirIndex(object directionType, Dictionary<string, object> v) => JInt(JGet(v, "dirIndex")) ?? 0;
        public Dictionary<string, object> UnitOf(Dictionary<string, object> v) => v;
        public Dictionary<string, object> ModeOf(Dictionary<string, object> u, Dictionary<string, object> v)
            => JGet(v, "mode") as Dictionary<string, object>;
        public double Frame => frame;
        public Dictionary<string, object> ViewOf(object id)
            => views.TryGetValue(JStr(id), out var v) ? v as Dictionary<string, object> : null;
        public object LastTarget(object id)
            => targets.TryGetValue(JStr(id), out var t) ? t : null;
    }

    static int CompareVfxTalentFx(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var w = new FakeWiring
            {
                idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>,
            };
            if (spec.TryGetProperty("defs", out var defs))
                foreach (var p in defs.EnumerateObject()) w.defs[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("recs", out var recs))
                foreach (var p in recs.EnumerateObject()) w.recs[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("views", out var views))
                foreach (var p in views.EnumerateObject()) w.views[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("targets", out var targets))
                foreach (var p in targets.EnumerateObject()) w.targets[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("funnelKeys", out var fk))
                w.funnelKeys.AddRange(FromJson(fk) as List<object> ?? new List<object>());

            var fx = new VfxTalentFx(w);
            var trace = new List<object>();
            int cursor = 0;
            foreach (var op in spec.GetProperty("ops").EnumerateArray())
            {
                string kind = op.GetProperty("op").GetString();
                object ret = null;
                switch (kind)
                {
                    case "deployed": ret = fx.Deployed(FromJson(op.GetProperty("v")) as Dictionary<string, object>); break;
                    case "release": fx.Release(FromJson(op.GetProperty("v")) as Dictionary<string, object>); break;
                    case "form": ret = fx.Form(FromJson(op.GetProperty("v")) as Dictionary<string, object>,
                        FromJson(op.GetProperty("form")),
                        op.TryGetProperty("extra", out var ex) ? FromJson(ex) as Dictionary<string, object> : null); break;
                    case "fx": ret = fx.Fx(kindFix(op), FromJson(op.GetProperty("extra")) as Dictionary<string, object>); break;
                    case "skill": ret = fx.Skill(FromJson(op.GetProperty("v")) as Dictionary<string, object>,
                        op.GetProperty("on").ValueKind == JsonValueKind.True); break;
                    case "sync":
                    {
                        var list = new List<Dictionary<string, object>>();
                        foreach (var v in op.GetProperty("views").EnumerateArray())
                            list.Add(FromJson(v) as Dictionary<string, object>);
                        fx.Sync(list);
                        break;
                    }
                    case "keys":
                    {
                        var list = new List<Dictionary<string, object>>();
                        foreach (var v in op.GetProperty("views").EnumerateArray())
                            list.Add(FromJson(v) as Dictionary<string, object>);
                        ret = fx.Keys(list);
                        break;
                    }
                    case "clear": fx.Clear(); break;
                    case "frame": w.frame = FromJson(op.GetProperty("n")) is double f ? f : 0; break;
                    case "active": w.active = op.GetProperty("value").ValueKind == JsonValueKind.True; break;
                    case "expire":
                        if (w.handles.Count > 0) w.handles[w.handles.Count - 1].alive = false;
                        break;
                    case "advance":
                    {
                        w.time += FromJson(op.GetProperty("dt")) is double dt ? dt : 0;
                        var due = w.timers.Where(x => x.At <= w.time).ToList();
                        foreach (var x in due)
                        {
                            w.timers.Remove(x);
                            x.Fn();
                        }
                        break;
                    }
                    default:
                        Fail("vxtfx: 未知 op " + kind);
                        break;
                }
                var plays = w.plays.Skip(cursor).Select(p => (object)p).ToList();
                cursor = w.plays.Count;
                trace.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["op"] = kind, ["ret"] = ret, ["plays"] = plays,
                    ["stops"] = (double)w.stops, ["timers"] = (double)w.timers.Count, ["time"] = w.time,
                });
            }
            CheckStr("vxtfx trace", Canon(trace), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx talentfx: " + n + " 项");
        return n;
    }

    static string kindFix(JsonElement op) => op.GetProperty("kind").GetString();
}
