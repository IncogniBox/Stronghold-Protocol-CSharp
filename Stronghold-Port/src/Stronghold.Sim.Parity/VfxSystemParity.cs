// Stronghold.Sim.Parity / VfxSystemParity.cs
//
// public/js/render/vfx/system.js 的对拍：boardViewProj / unityViewProj / heightfield / byUnityOrder，
// 以及 OfficialFx 的脚本回放（spawn / 延迟装载 / 上限 / 池化 / PauseAnotherEffect / 档位 / 预热 / prepare）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FxSysStubLib : IFxSystemLib
    {
        public readonly Dictionary<string, FxEffectDef> map = new Dictionary<string, FxEffectDef>();
        public readonly Dictionary<string, Dictionary<string, object>> raw =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public readonly HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);
        public readonly Dictionary<string, List<Action<FxEffectDef>>> loaders =
            new Dictionary<string, List<Action<FxEffectDef>>>();

        public bool Available => true;
        public bool Has(string key) => known.Contains(key);
        public bool Contains(string key) => known.Contains(key);
        public FxEffectDef Def(string key) => map.TryGetValue(key, out var d) ? d : null;
        public PsMeshData Mesh(string key) => null;
        public void DropImages() { }
        public void Load(string key, Action<FxEffectDef> done)
        {
            if (!loaders.TryGetValue(key, out var l)) { l = new List<Action<FxEffectDef>>(); loaders[key] = l; }
            l.Add(done);
        }

        public void Resolve(string key)
        {
            if (!raw.TryGetValue(key, out var desc)) return;
            var def = FxEffect.CompileEffect(desc, k => null);
            map[key] = def;
            if (loaders.TryGetValue(key, out var l)) { foreach (var ok in l) ok(def); loaders.Remove(key); }
        }
    }

    sealed class FxSysStubGpu : IFxGpu
    {
        public int Draws { get; set; }
        public int Tris { get; set; }
        public int Programs => 0;
        public int Textures => 0;
        public double TexBytes => 0;
        public void Program(string kind, VfxCompiledMaterial mat) { }
        public bool Texture(string tex, bool lite) => true;
        public void SetHeightfield(float[] hf) { }
        public void Upload(FrameData fd) { }
        public void Destroy() { }
    }

    static ProjCamera FxCamOf(JsonElement e)
    {
        var o = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var p in e.EnumerateObject()) o[p.Name] = p.Value.GetDouble();
        return new ProjCamera(o);
    }

    static FxPlace FxPlaceOf(JsonElement e)
    {
        var p = new FxPlace();
        if (e.ValueKind != JsonValueKind.Object) return p;
        if (e.TryGetProperty("pos", out var pos) && pos.ValueKind == JsonValueKind.Array) p.pos = GdArr(pos);
        if (e.TryGetProperty("yaw", out var yaw) && yaw.ValueKind == JsonValueKind.Number) p.yaw = yaw.GetDouble();
        if (e.TryGetProperty("pitch", out var pitch) && pitch.ValueKind == JsonValueKind.Number) p.pitch = pitch.GetDouble();
        if (e.TryGetProperty("roll", out var roll) && roll.ValueKind == JsonValueKind.Number) p.roll = roll.GetDouble();
        if (e.TryGetProperty("mirror", out var mirror) && mirror.ValueKind != JsonValueKind.Null) p.mirror = mirror.GetBoolean();
        if (e.TryGetProperty("flipY", out var flipY) && flipY.ValueKind != JsonValueKind.Null) p.flipY = flipY.GetBoolean();
        if (e.TryGetProperty("groundZ", out var gz) && gz.ValueKind == JsonValueKind.Number) p.groundZ = gz.GetDouble();
        if (e.TryGetProperty("mountRot", out var mr))
        {
            if (mr.ValueKind == JsonValueKind.Array) p.mountRot = GdArr(mr);
            else p.meanNullMountRot = true;
        }
        if (e.TryGetProperty("rootRot", out var rr))
        {
            if (rr.ValueKind == JsonValueKind.Array) p.rootRot = GdArr(rr);
            else p.meanNullRootRot = true;
        }
        return p;
    }

    static FxSpawnOpts FxOptsOf(JsonElement e)
    {
        var o = new FxSpawnOpts();
        if (e.ValueKind != JsonValueKind.Object) return o;
        if (e.TryGetProperty("seed", out var s) && s.ValueKind == JsonValueKind.Number) o.seed = (uint)s.GetDouble();
        if (e.TryGetProperty("loop", out var lp) && lp.ValueKind != JsonValueKind.Null) o.loop = lp.GetBoolean();
        if (e.TryGetProperty("important", out var im) && im.ValueKind != JsonValueKind.Null) o.important = im.GetBoolean();
        if (e.TryGetProperty("skip", out var sk) && sk.ValueKind == JsonValueKind.Number) o.skip = sk.GetDouble();
        if (e.TryGetProperty("owner", out var ow) && ow.ValueKind != JsonValueKind.Null) o.owner = ow.GetString();
        return o;
    }

    static int CompareVfxSystem(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name == "vfxsystem.math") { VfxSysMath(c); n++; }
            else if (name == "vfxsystem.heightfield") { VfxSysHeightfield(c); n++; }
            else if (name == "vfxsystem.order") { VfxSysOrder(c); n++; }
            else if (name.StartsWith("vfxsystem.script.", StringComparison.Ordinal)) { VfxSysScript(c); n++; }
            else Fail("vfxsystem: 未知场景 " + name);
        }
        Console.WriteLine("vfx system: " + n + " 项");
        return n;
    }

    static void VfxSysMath(JsonElement c)
    {
        var outp = new List<object>();
        foreach (var cs in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
        {
            var camEl = cs.GetProperty("cam");
            var cam = FxCamOf(camEl);
            double W = camEl.GetProperty("W").GetDouble(), H = camEl.GetProperty("H").GetDouble();
            double near = camEl.GetProperty("near").GetDouble(), far = camEl.GetProperty("far").GetDouble();
            outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cam"] = FromJson(camEl),
                ["board"] = GdFloats(VfxSystem.BoardViewProj(cam, W, H, near, far), 16),
                ["unity"] = GdFloats(VfxSystem.UnityViewProj(cam, W, H, near, far), 16),
            });
        }
        CheckStr("vfxsystem.math", Canon(new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = outp }),
            c.GetProperty("out").GetString());
    }

    static void VfxSysHeightfield(JsonElement c)
    {
        var outp = new List<object>();
        int idx = 0;
        foreach (var g in c.GetProperty("spec").GetProperty("grids").EnumerateArray())
        {
            int rows = g.GetProperty("rows").GetInt32(), cols = g.GetProperty("cols").GetInt32();
            double bias = g.GetProperty("bias").GetDouble();
            var heights = g.GetProperty("heights");
            double HeightAt(int r, int cc)
            {
                var row = heights[r];
                var v = row[cc];
                return v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;
            }
            var hf = VfxSystem.Heightfield(HeightAt, rows, cols, bias);
            outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["index"] = (double)idx++,
                ["out"] = GdFloats(hf, hf.Length),
            });
        }
        CheckStr("vfxsystem.heightfield", Canon(new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = outp }),
            c.GetProperty("out").GetString());
    }

    static void VfxSysOrder(JsonElement c)
    {
        var list = new List<FxEntry>();
        foreach (var it in c.GetProperty("spec").GetProperty("items").EnumerateArray())
        {
            list.Add(new FxEntry
            {
                node = (int)it.GetProperty("node").GetDouble(),
                layer = it.GetProperty("layer").GetDouble(),
                order = it.GetProperty("order").GetDouble(),
                dist = it.GetProperty("dist").GetDouble(),
                seq = (int)it.GetProperty("seq").GetDouble(),
                mat = new VfxCompiledMaterial { queue = it.GetProperty("queue").GetDouble() },
            });
        }
        var sorted = list.OrderBy(x => x, VfxSystem.UnityOrder).Select(x => (object)(double)x.node).ToList();
        CheckStr("vfxsystem.order", Canon(new Dictionary<string, object>(StringComparer.Ordinal) { ["order"] = sorted }),
            c.GetProperty("out").GetString());
    }

    static void VfxSysScript(JsonElement c)
    {
        var spec = c.GetProperty("spec");
        string tier = spec.GetProperty("tier").GetString();
        var cam = FxCamOf(spec.GetProperty("cam"));
        var lib = new FxSysStubLib();
        foreach (var p in spec.GetProperty("prefabs").EnumerateObject())
        {
            var desc = (Dictionary<string, object>)FromJson(p.Value);
            lib.raw[p.Name] = desc;
            lib.known.Add(p.Name);
            lib.map[p.Name] = FxEffect.CompileEffect(desc, k => null);
        }
        lib.map.Remove("b"); lib.map.Remove("b2");
        var fx = new OfficialFx(lib, () => cam, tier) { glr = new FxSysStubGpu() };
        var handles = new Dictionary<string, FxHandle>(StringComparer.Ordinal);
        var outp = new List<object>();
        bool preparedOnce = false;

        Dictionary<string, object> Snap(string tag)
        {
            var list = new List<object>();
            foreach (var e in fx.effects)
                list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = e.def.key, ["state"] = e.state, ["time"] = e.time, ["ttl"] = e.ttl,
                    ["fade"] = e.fade, ["started"] = e.started, ["paused"] = e.pausedBy, ["done"] = e.Done,
                });
            var hs = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in handles)
            {
                var h = kv.Value;
                if (h == null) continue;
                hs[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["effect"] = h.effect != null, ["cancelled"] = h.cancelled, ["done"] = h.done, ["alive"] = h.Alive,
                };
            }
            var warmq = fx.warmQueue.Select(w =>
            {
                var row = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = w.id, ["kind"] = w.kind, ["tex"] = w.tex,
                };
                if (w.tries.HasValue) row["tries"] = (double)w.tries.Value;
                return (object)row;
            }).ToList();
            object geo = null;
            if (preparedOnce)
                geo = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ground"] = FxSysItems(fx.ground), ["over"] = FxSysItems(fx.over),
                    ["vpB"] = GdFloats(fx.vpB, 16), ["vpU"] = GdFloats(fx.vpU, 16),
                    ["camU"] = new List<object>(fx.camU.Select(x => (object)x)),
                    ["fd"] = new List<object> { (double)fx.fd.nq, (double)fx.fd.nm, (double)fx.fd.ns, (double)fx.fd.ni },
                };
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tag"] = tag, ["tier"] = fx.tier, ["active"] = fx.Active, ["time"] = fx.time, ["frame"] = (double)fx.frameNo,
                ["particles"] = (double)fx.particles, ["dropped"] = (double)fx.dropped, ["effects"] = (double)fx.effects.Count,
                ["pending"] = (double)fx.pending.Count, ["pooled"] = (double)fx.pooled, ["warm"] = (double)fx.warmQueue.Count,
                ["pool"] = (double)fx.pool.Count, ["needDepth"] = fx.needDepth, ["warmq"] = warmq,
                ["list"] = list, ["handles"] = hs, ["geo"] = geo,
            };
        }

        foreach (var opEl in spec.GetProperty("ops").EnumerateArray())
        {
            string op = opEl.GetProperty("op").GetString();
            switch (op)
            {
                case "spawn":
                {
                    string key = opEl.GetProperty("key").GetString();
                    var place = opEl.TryGetProperty("place", out var pe) ? FxPlaceOf(pe) : new FxPlace();
                    var opts = opEl.TryGetProperty("opts", out var oe) ? FxOptsOf(oe) : new FxSpawnOpts();
                    handles[opEl.GetProperty("tag").GetString()] = fx.Spawn(key, place, opts);
                    break;
                }
                case "spawnMany":
                {
                    string key = opEl.GetProperty("key").GetString();
                    var place = opEl.TryGetProperty("place", out var pe) ? FxPlaceOf(pe) : new FxPlace();
                    var opts = opEl.TryGetProperty("opts", out var oe) ? FxOptsOf(oe) : new FxSpawnOpts();
                    int cnt = opEl.GetProperty("n").GetInt32();
                    for (int i = 0; i < cnt; i++) fx.Spawn(key, place, opts);
                    break;
                }
                case "update":
                {
                    double dt = opEl.GetProperty("dt").GetDouble();
                    int cnt = opEl.GetProperty("n").GetInt32();
                    for (int i = 0; i < cnt; i++) fx.Update(dt);
                    break;
                }
                case "resolve": lib.Resolve(opEl.GetProperty("key").GetString()); break;
                case "stop":
                {
                    if (handles.TryGetValue(opEl.GetProperty("tag").GetString(), out var h) && h != null)
                        h.Stop(opEl.TryGetProperty("hit", out var hit) && hit.ValueKind == JsonValueKind.True);
                    break;
                }
                case "kill":
                    if (handles.TryGetValue(opEl.GetProperty("tag").GetString(), out var hk) && hk != null) hk.Kill();
                    break;
                case "place":
                    if (handles.TryGetValue(opEl.GetProperty("tag").GetString(), out var hp) && hp != null)
                        hp.Place(opEl.TryGetProperty("place", out var ppe) ? FxPlaceOf(ppe) : new FxPlace());
                    break;
                case "clear": fx.Clear(); break;
                case "tier": fx.SetTier(opEl.GetProperty("value").GetString()); break;
                case "warm":
                {
                    var keys = opEl.GetProperty("keys").EnumerateArray().Select(x => x.GetString()).ToList();
                    fx.Warm(keys);
                    break;
                }
                case "prepare":
                    fx.Prepare(opEl.GetProperty("W").GetDouble(), opEl.GetProperty("H").GetDouble());
                    preparedOnce = true;
                    break;
                case "snap": outp.Add(Snap(opEl.GetProperty("tag").GetString())); break;
                case "stats": outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tag"] = "stats", ["stats"] = fx.Stats(),
                }); break;
                case "frameStats":
                    fx.FrameStats();
                    outp.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["tag"] = "frameStats" });
                    break;
                default: Fail("vfxsystem: 未知 op " + op); break;
            }
        }
        CheckStr("vfxsystem.script." + spec.GetProperty("name").GetString(),
            Canon(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = spec.GetProperty("name").GetString(), ["out"] = outp,
            }), c.GetProperty("out").GetString());
    }

    static List<object> FxSysItems(List<FxEntry> list)
    {
        var outp = new List<object>();
        foreach (var e in list)
            outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["part"] = e.part, ["node"] = (double)e.node, ["submesh"] = (double)e.submesh,
                ["order"] = e.order, ["layer"] = e.layer, ["dist"] = e.dist, ["ground"] = e.ground,
                ["meshKey"] = e.meshKey, ["kind"] = e.kind, ["first"] = (double)e.first, ["count"] = (double)e.count,
                ["mat"] = e.mat == null ? null : (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = e.mat.key, ["family"] = e.mat.family, ["queue"] = e.mat.queue,
                },
                ["ov"] = e.ov == null ? null : new List<object>(e.ov.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => (object)k)),
            });
        return outp;
    }
}
