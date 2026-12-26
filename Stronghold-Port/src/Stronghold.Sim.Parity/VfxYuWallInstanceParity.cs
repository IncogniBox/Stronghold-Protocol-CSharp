// Stronghold.Sim.Parity / VfxYuWallInstanceParity.cs
//
// public/js/render/vfx/yuwall.js 的 YuWall 实例：假 IYuWallWiring + ops trace 对拍。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class YuWallFakeHandle : IWiringHandle
    {
        public string key;
        public double[] pos;
        public double groundZ;
        public string owner;
        public bool loop, important, alive = true;
        public object data;
        public int stopped, killed;

        public string Key => key;
        public bool Alive => alive;
        public double Time { get; set; }
        public object Def { get; set; }
        public double[] Anchor { get; } = new double[3];
        public double GroundZ { get => groundZ; set => groundZ = value; }
        public double Yaw { get; set; }
        public bool Mirror { get; set; }
        public bool FlipY { get; set; }
        public double[] MountRot { get; set; }
        public double[] RootRot { get; set; }
        public bool Hidden { get; set; }
        public double Pitch { get; set; }
        public void Stop() { if (!alive) return; alive = false; stopped++; }
        public void Kill() { if (!alive) return; alive = false; killed++; }
        public void LinkLines(double[] a, double[] b) { }
    }

    sealed class YuWallFakeWiring : IYuWallWiring
    {
        public Dictionary<string, object> defs;
        public HashSet<string> lib = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, object> heightAt = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> fieldRect;
        public double? camX = 10;
        public bool active = true, lite;
        public double time;
        public readonly List<object> preloads = new List<object>();
        public readonly List<YuWallFakeHandle> handles = new List<YuWallFakeHandle>();

        static object JGet(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        public bool Active => active;
        public double Time => time;
        public bool Lite => lite;
        public Dictionary<string, object> FieldRect() => fieldRect;
        public double? CamX() => camX;
        public double? HeightAt(int row, int col)
            => heightAt.TryGetValue(row + "," + col, out var v) && v is double d ? d : (double?)null;
        public object LibDef(string key) => key != null && defs.TryGetValue(key, out var d) ? d : null;
        public bool LibHas(string key) => key != null && lib.Contains(key);
        public IWiringHandle Spawn(string key, double x, double y, double z, Dictionary<string, object> owner,
            bool loop, bool important, object data)
        {
            var h = new YuWallFakeHandle
            {
                key = key, pos = new[] { x - 10, y - 9, -z }, groundZ = -z,
                owner = owner != null ? JStrStatic(GetStatic(GetStatic(owner, "info"), "id") ?? GetStatic(owner, "id")) : null,
                loop = loop, important = important, data = data,
            };
            handles.Add(h);
            return h;
        }
    }

    static int CompareVfxYuWallInstance(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var fake = new YuWallFakeWiring
            {
                defs = FromJson(spec.GetProperty("defs")) as Dictionary<string, object>,
                fieldRect = spec.TryGetProperty("fieldRect", out var fr) && fr.ValueKind == JsonValueKind.Object
                    ? FromJson(fr) as Dictionary<string, object> : null,
            };
            foreach (var x in FromJson(spec.GetProperty("lib")) as List<object> ?? new List<object>())
                fake.lib.Add(JStrStatic(x));
            if (spec.TryGetProperty("heightAt", out var haEl))
                foreach (var p in haEl.EnumerateObject()) fake.heightAt[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("camX", out var cxEl) && cxEl.ValueKind == JsonValueKind.Number) fake.camX = cxEl.GetDouble();
            var views = new Dictionary<string, object>(StringComparer.Ordinal);
            if (spec.TryGetProperty("views", out var viewsEl))
                foreach (var p in viewsEl.EnumerateObject()) views[p.Name] = FromJson(p.Value);

            static Dictionary<string, object> D(params object[] kv)
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
                return d;
            }

            Dictionary<string, object> V(string id) => id != null && views.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;

            VfxYuWallInstance wall = null;
            var trace = new List<object>();
            int hc = 0, pc = 0;

            object HSum(YuWallFakeHandle h) => D(
                "id", "h" + (fake.handles.IndexOf(h) + 1), "key", h.key, "alive", h.alive,
                "stopped", (double)h.stopped, "killed", (double)h.killed);

            object WallSum()
            {
                if (wall == null) return null;
                var parts = new List<object>();
                foreach (var p in wall.Parts)
                    parts.Add(D("root", p.Root, "edge", p.Edge, "key", p.Key, "hasH", p.H != null,
                        "hAlive", p.H != null ? (object)p.H.Alive : null));
                return D("alive", wall.Alive, "started", wall.Started, "next", wall.Next,
                    "pending", new List<object>(), "parts", parts);
            }

            foreach (var opEl in spec.GetProperty("ops").EnumerateArray())
            {
                var op = FromJson(opEl) as Dictionary<string, object>;
                string kind = JStrStatic(GetStatic(op, "op"));
                switch (kind)
                {
                    case "new":
                        wall = new VfxYuWallInstance(fake, V(JStrStatic(GetStatic(op, "owner"))));
                        break;
                    case "update": wall?.Update(); break;
                    case "advance": fake.time += GetStatic(op, "dt") is double dt ? dt : 0; break;
                    case "stop": wall?.Stop(); break;
                    case "kill": wall?.Kill(); break;
                    case "setActive": fake.active = GetStatic(op, "value") is bool av && av; break;
                    case "setCam":
                        var cv = GetStatic(op, "value");
                        fake.camX = cv is double cd ? cd : (double?)null;
                        break;
                    case "setRect":
                        fake.fieldRect = GetStatic(op, "value") as Dictionary<string, object>;
                        break;
                    case "load":
                        fake.defs[JStrStatic(GetStatic(op, "key"))] = GetStatic(op, "def");
                        fake.lib.Add(JStrStatic(GetStatic(op, "key")));
                        break;
                    default: Fail("vxyw: 未知 op " + kind); break;
                }
                trace.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["op"] = kind,
                    ["spawns"] = fake.handles.Skip(hc).Select(x => (object)HSum(x)).ToList(),
                    ["preloads"] = fake.preloads.Skip(pc).ToList(),
                    ["wall"] = WallSum(),
                    ["handles"] = fake.handles.Select(x => (object)HSum(x)).ToList(),
                    ["time"] = fake.time,
                });
                hc = fake.handles.Count; pc = fake.preloads.Count;
            }
            var gotCanon = Canon(trace);
            CheckStr("vxyw trace", gotCanon, c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx yuwall instance: " + n + " 项");
        return n;
    }
}
