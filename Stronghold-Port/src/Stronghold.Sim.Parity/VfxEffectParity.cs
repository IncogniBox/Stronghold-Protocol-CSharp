// Stronghold.Sim.Parity / VfxEffectParity.cs
//
// public/js/render/vfx/effect.js 的对拍：描述符编译结果、实例逐帧状态（层级 / 剪辑 / 矩阵 / 系统 / trail / 生命周期）、
// gather + build 的绘制条目与几何缓冲、精简档与 reset。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> FxD(double[] a) => a == null ? null : new List<object>(a.Select(x => (object)x));

    static List<object> FxF(float[] a) => a == null ? null : new List<object>(a.Select(i => (object)(double)i));

    static object FxOvValue(object v)
        => v is double[] arr ? new List<object>(arr.Select(x => (object)x)) : v;

    static List<object> FxOvList(Dictionary<int, Dictionary<string, object>> map)
    {
        var outp = new List<object>();
        foreach (var kv in map.OrderBy(k => k.Key))
        {
            var ov = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var p in kv.Value) ov[p.Key] = FxOvValue(p.Value);
            outp.Add(new List<object> { (double)kv.Key, ov });
        }
        return outp;
    }

    static object FxEntryOut(FxEntry e)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["part"] = e.part, ["node"] = (double)e.node, ["submesh"] = (double)e.submesh, ["order"] = e.order,
            ["layer"] = e.layer, ["dist"] = e.dist, ["ground"] = e.ground, ["meshKey"] = e.meshKey,
            ["queue"] = e.mat.queue, ["kind"] = e.kind, ["first"] = (double)e.first, ["count"] = (double)e.count,
            ["ov"] = e.ov == null ? null : FxOvValueDict(e.ov),
            ["mat"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["name"] = e.mat.name, ["key"] = e.mat.key, ["family"] = e.mat.family, ["queue"] = e.mat.queue,
            },
        };

    static Dictionary<string, object> FxOvValueDict(Dictionary<string, object> ov)
    {
        var outp = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in ov) outp[kv.Key] = FxOvValue(kv.Value);
        return outp;
    }

    static Dictionary<string, object> FdOutGeom(FrameData fd, List<FxEntry> items)
    {
        var index = new List<object>();
        for (int i = 0; i < fd.ni; i++) index.Add((double)fd.index[i]);
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["nq"] = (double)fd.nq, ["nm"] = (double)fd.nm, ["ns"] = (double)fd.ns, ["ni"] = (double)fd.ni,
            ["quad"] = GdFloats(fd.quad, fd.nq * FrameData.QUAD_STRIDE),
            ["mesh"] = GdFloats(fd.mesh, fd.nm * FrameData.MESH_STRIDE),
            ["strip"] = GdFloats(fd.strip, fd.ns * FrameData.STRIP_STRIDE),
            ["index"] = index,
            ["items"] = items.Select(x => (object)FxEntryOut(x)).ToList(),
        };
    }

    static Dictionary<string, object> FxSysOut(PSys s)
    {
        if (s == null) return null;
        int n = s.count;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["count"] = (double)n, ["playing"] = s.playing, ["emitting"] = s.emitting, ["time"] = s.time,
            ["deaths"] = (double)s.deaths,
            ["px"] = LibFloats(s.px, n), ["py"] = LibFloats(s.py, n), ["pz"] = LibFloats(s.pz, n),
            ["age"] = LibFloats(s.age, n), ["seed"] = LibU32(s.seed, n),
        };
    }

    static object FxPsrOut(PsRenderer r)
    {
        if (r == null) return null;
        var streams = r.streams == null ? null : r.streams.Select(s => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["name"] = s.name, ["n"] = (double)s.n,
        }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enabled"] = r.enabled, ["mode"] = r.mode, ["align"] = r.align, ["sortMode"] = (double)r.sortMode,
            ["fudge"] = r.fudge, ["order"] = r.order, ["layer"] = r.layer, ["pivot"] = FxD(r.pivot), ["flip"] = FxD(r.flip),
            ["lengthScale"] = r.lengthScale, ["velocityScale"] = r.velocityScale,
            ["cameraVelocityScale"] = r.cameraVelocityScale, ["minSize"] = r.minSize, ["maxSize"] = r.maxSize,
            ["mesh"] = r.mesh, ["mats"] = r.mats, ["streams"] = streams,
        };
    }

    static object FxPsOut(PsDef p)
    {
        if (p == null) return null;
        object sub = null;
        if (p.sub != null)
            sub = p.sub.Select(s => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["node"] = s.node, ["type"] = (double)s.type, ["props"] = (double)s.props, ["prob"] = s.prob,
            }).ToList();
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["duration"] = p.duration, ["looping"] = p.looping, ["maxParticles"] = (double)p.maxParticles,
            ["space"] = (double)p.space, ["scalingMode"] = (double)p.scalingMode, ["seed"] = (double)p.seed,
            ["playOnAwake"] = p.playOnAwake, ["trail"] = p.trail != null, ["sub"] = sub,
        };
    }

    static object FxTrailParamsOut(FxTrailParams p)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["width"] = p.width, ["widthCurve"] = p.widthCurve.Select(k => (object)FxD(k)).ToList(),
            ["alignment"] = (double)p.alignment, ["textureMode"] = (double)p.textureMode,
        };

    static Dictionary<string, object> FxDefOut(FxEffectDef def)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        d["key"] = def.key; d["n"] = (double)def.n;
        var parentObj = new Dictionary<string, object>(StringComparer.Ordinal);
        for (int i = 0; i < def.parent.Length; i++) parentObj[i.ToString(CultureInfo.InvariantCulture)] = (double)def.parent[i];
        d["parent"] = parentObj;
        d["base"] = FxF(def.baseTrs);
        d["activeBase"] = new List<object>(def.activeBase.Select(x => (object)(double)x));
        d["ps"] = new List<object>(def.ps.Select(FxPsOut));
        d["psr"] = new List<object>(def.psr.Select(FxPsrOut));
        d["mesh"] = new List<object>(def.mesh.Select(m => m == null ? null : (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enabled"] = m.enabled, ["mesh"] = m.mesh, ["order"] = m.order, ["layer"] = m.layer, ["mats"] = m.mats,
        }));
        d["skinned"] = new List<object>(def.skinned.Select(m => m == null ? null : (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enabled"] = m.enabled, ["mesh"] = m.mesh,
            ["bones"] = new List<object>(m.bones.Select(x => (object)(double)x)),
            ["order"] = m.order, ["layer"] = m.layer, ["mats"] = m.mats,
        }));
        d["trail"] = new List<object>(def.trail.Select(m =>
        {
            if (m == null) return null;
            var o = (Dictionary<string, object>)FxTrailParamsOut(m.p);
            o["enabled"] = m.enabled; o["time"] = m.time; o["minDist"] = m.minDist; o["emitting"] = m.emitting;
            o["order"] = m.order; o["layer"] = m.layer; o["mats"] = m.mats;
            return (object)o;
        }));
        d["line"] = new List<object>(def.line.Select(m =>
        {
            if (m == null) return null;
            var o = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["width"] = m.p.width, ["alignment"] = (double)m.p.alignment, ["textureMode"] = (double)m.p.textureMode,
            };
            o["enabled"] = m.enabled;
            o["points"] = new List<object>(m.points.Select(p => (object)FxD(p)));
            o["world"] = m.world; o["loop"] = m.loop;
            o["order"] = m.order; o["layer"] = m.layer; o["mats"] = m.mats;
            return (object)o;
        }));
        d["subNodes"] = new List<object>(def.subNodes.OrderBy(x => x).Select(x => (object)(double)x));
        d["hasPsAncestor"] = new List<object>(def.hasPsAncestor.Select(x => (object)(double)x));
        d["clips"] = new List<object>(def.clips.Select(c => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["name"] = c.name, ["length"] = c.length, ["loop"] = c.loop, ["pingPong"] = c.pingPong, ["legacy"] = c.legacy,
            ["nodes"] = new List<object>(c.nodes.Select(t => (object)NumNode(t.node)).OrderBy(x => (double)x)),
            ["active"] = (double)c.active.Count, ["material"] = (double)c.material.Count,
            ["renderer"] = (double)c.renderer.Count, ["system"] = (double)c.system.Count,
        }));
        d["animators"] = new List<object>(def.animators.Select(a => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["node"] = (double)a.node, ["clip"] = (double)a.clip,
        }));
        d["pe"] = def.pe; d["proj"] = def.proj;
        d["fxDelay"] = new List<object>(def.fxDelay.OrderBy(k => k.Key).Select(kv => (object)new List<object> { (double)kv.Key, kv.Value }));
        d["tweeners"] = new List<object>(def.tweeners.Select(t => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["node"] = (double)t.node, ["x"] = t.x, ["y"] = t.y, ["second"] = t.second, ["sx"] = t.sx, ["sy"] = t.sy,
            ["keep"] = t.keep, ["period"] = t.period, ["extra"] = t.extra,
        }));
        d["uvRot"] = new List<object>(def.uvRot.Select(r => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["node"] = (double)r.node,
            ["flags"] = new List<object>(r.flags.Select(x => (object)x)),
            ["angles"] = FxD(r.angles),
        }));
        d["lod"] = def.lod == null ? null : (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["disable"] = new List<object>(def.lod.disable.OrderBy(x => x).Select(x => (object)(double)x)),
            ["hook"] = new List<object>(def.lod.hook.OrderBy(k => k.Key).Select(kv => (object)new List<object> { (double)kv.Key, kv.Value })),
        };
        d["follow"] = def.follow == null ? null : (object)FxFollowOut(def.follow);
        d["direction"] = def.direction == null ? null : (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["fourDir"] = def.direction.fourDir, ["leftIsDefault"] = def.direction.leftIsDefault,
            ["reverseBack"] = def.direction.reverseBack,
        };
        d["onPlay"] = new List<object>(def.onPlay.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["keys"] = new List<object>(p.keys.Select(x => (object)x)), ["delay"] = p.delay, ["cond"] = p.cond,
        }));
        d["onFinish"] = new List<object>(def.onFinish.Select(x => (object)x));
        var sw = new Dictionary<string, object>(StringComparer.Ordinal);
        if (def.switchableBack != null) sw["back"] = def.switchableBack;
        if (def.switchableRightSet) { sw["right"] = def.switchableRight; sw["reverse"] = def.switchableReverse; }
        if (def.switchableUp != null) { sw["up"] = def.switchableUp; sw["down"] = def.switchableDown; sw["left"] = def.switchableLeft; }
        d["switchable"] = def.switchableBack == null && !def.switchableRightSet && def.switchableUp == null ? null : sw;
        d["colorMod"] = FxD(def.colorMod);
        d["pause"] = def.pause == null ? null : (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["conds"] = new List<object>(def.pause.conds.Select(c => (object)FxCondOut(c))),
            ["unknown"] = def.pause.unknown, ["all"] = def.pause.all,
        };
        d["pauses"] = new List<object>(def.pauses.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["key"] = p.key, ["delay"] = p.delay,
        }));
        d["rootPos"] = FxD(def.rootPos); d["delayToPlay"] = def.delayToPlay; d["randomDelay"] = def.randomDelay;
        d["delayToFinish"] = def.delayToFinish; d["maxLifetime"] = def.maxLifetime; d["isLoop"] = def.isLoop;
        d["spawn"] = (double)def.spawn; d["holdByOwner"] = def.holdByOwner; d["rotateType"] = (double)def.rotateType;
        d["leftIsDefault"] = def.leftIsDefault; d["rotY"] = (double)def.rotY; d["rotZ"] = (double)def.rotZ;
        d["inactiveOnFinish"] = new List<object>(def.inactiveOnFinish.Select(x => (object)(double)x));
        d["inactiveOnHit"] = new List<object>(def.inactiveOnHit.Select(x => (object)(double)x));
        d["flipIfLeft"] = def.flipIfLeft; d["rotate180Y"] = def.rotate180Y; d["mainYaw"] = def.mainYaw;
        d["useBodyRotation"] = def.useBodyRotation; d["back"] = def.back; d["loops"] = def.loops;
        d["textures"] = def.textures; d["meshes"] = def.meshes; d["refs"] = def.refs; d["stats"] = def.stats;
        return d;
    }

    static double NumNode(object v) => v is double d ? d : 0;

    static Dictionary<string, object> FxFollowOut(FxFollow f)
    {
        var o = new Dictionary<string, object>(StringComparer.Ordinal) { ["mount"] = (double)f.mount, ["keepRot"] = f.keepRot };
        if (f.owner) o["owner"] = true; else o["scale"] = f.scale;
        return o;
    }

    static Dictionary<string, object> FxCondOut(FxPauseCond c)
    {
        var o = new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = c.kind };
        if (c.flags != null) o["flags"] = new List<object>(c.flags.Select(x => (object)(double)x));
        if (c.kind == "combo") o["combo"] = c.combo;
        o["no"] = c.no;
        return o;
    }

    static Dictionary<string, object> FxSnap(FxEffect fx, string tag, CamBasis cam, int frameNo)
    {
        var fd = new FrameData();
        var items = new List<FxEntry>();
        fx.Collect(cam, fd, e => items.Add(e), frameNo);
        var world = new List<object>();
        foreach (var w in fx.world) world.Add(FxF(w));
        var trails = new List<object>();
        foreach (var kv in fx.trails.OrderBy(k => k.Key))
        {
            var st = kv.Value;
            var pts = new List<object>();
            int lim = Math.Max(0, st.n + 1) * 4;
            for (int i = 0; i < lim; i++) pts.Add((double)st.pts[i]);
            trails.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["node"] = (double)kv.Key, ["n"] = (double)st.n, ["head"] = (double)st.head,
                ["emitting"] = st.emitting, ["pts"] = pts,
            });
        }
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["tag"] = tag, ["state"] = fx.state, ["time"] = fx.time, ["ct"] = fx.Ctime, ["linger"] = fx.linger,
            ["fade"] = fx.fade, ["done"] = fx.Done, ["started"] = fx.started, ["hidden"] = fx.hidden, ["tint"] = FxD(fx.Tint()),
            ["loc"] = FxF(fx.loc),
            ["act"] = new List<object>(fx.act.Select(x => (object)(double)x)),
            ["hier"] = new List<object>(fx.hier.Select(x => (object)(double)x)),
            ["actAt"] = FxF(fx.actAt),
            ["forcedOff"] = new List<object>(fx.forcedOff.Select(x => (object)(double)x)),
            ["world"] = world,
            ["matOv"] = FxOvList(fx.matOv),
            ["rendOv"] = FxOvList(fx.rendOv),
            ["trails"] = trails,
            ["sys"] = new List<object>(fx.sys.Select(FxSysOut)),
            ["fd"] = FdOutGeom(fd, items),
        };
    }

    static void CompareVfxEffect(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "vfxeffect.run") { Fail("vfxeffect: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");

            var desc = (Dictionary<string, object>)FromJson(spec.GetProperty("desc"));
            var meshEls = spec.GetProperty("meshes");
            var meshes = new Dictionary<string, PsMeshData>(StringComparer.Ordinal);
            foreach (var p in meshEls.EnumerateObject()) meshes[p.Name] = ParseMeshData(p.Value);
            PsMeshData Lib(string key) => meshes.TryGetValue(key, out var md) ? md : null;
            var def = FxEffect.CompileEffect(desc, Lib);

            var camSpec = spec.GetProperty("cam");
            var cam = VfxGeom.CameraBasis(camSpec.GetProperty("tilt").GetDouble(),
                camSpec.GetProperty("pos").EnumerateArray().Select(x => x.GetDouble()).ToArray(),
                camSpec.GetProperty("viewportH").GetDouble(), camSpec.GetProperty("fovY").GetDouble());

            var pl = spec.GetProperty("place");
            var place = new FxPlace
            {
                pos = GdArr(pl.GetProperty("pos")), yaw = pl.GetProperty("yaw").GetDouble(),
                pitch = pl.GetProperty("pitch").GetDouble(), roll = pl.GetProperty("roll").GetDouble(),
                mirror = pl.GetProperty("mirror").GetBoolean(), flipY = pl.GetProperty("flipY").GetBoolean(),
                groundZ = pl.GetProperty("groundZ").GetDouble(),
            };
            if (pl.TryGetProperty("mountRot", out var mr) && mr.ValueKind == JsonValueKind.Array) place.mountRot = GdArr(mr);
            else place.meanNullMountRot = true;

            double dt = spec.GetProperty("dt").GetDouble();
            int steps = spec.GetProperty("steps").GetInt32();
            int stopSteps = spec.GetProperty("stopSteps").GetInt32();

            var fx = new FxEffect(def, (uint)spec.GetProperty("seed").GetDouble(), false, 1, Lib);
            fx.Place(place);
            var lineSpec = spec.GetProperty("lines");
            fx.LinkLines(lineSpec[0].EnumerateArray().Select(x => x.GetDouble()).ToArray(),
                lineSpec[1].EnumerateArray().Select(x => x.GetDouble()).ToArray());

            var snaps = new List<object> { FxSnap(fx, "init", cam, 3) };
            for (int i = 0; i < steps; i++) { fx.Update(dt); snaps.Add(FxSnap(fx, "u" + i, cam, 3)); }
            fx.Stop(true);
            for (int i = 0; i < stopSteps; i++) { fx.Update(dt); snaps.Add(FxSnap(fx, "s" + i, cam, 3)); }

            var lite = new FxEffect(def, (uint)spec.GetProperty("liteSeed").GetDouble(), true, 1, Lib);
            lite.Place(new FxPlace { pos = new double[] { 10, 9, 0 } });
            int liteSteps = spec.GetProperty("liteSteps").GetInt32();
            for (int i = 0; i < liteSteps; i++) lite.Update(dt);
            var liteOut = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["act"] = new List<object>(lite.act.Select(x => (object)(double)x)),
                ["forcedOff"] = new List<object>(lite.forcedOff.Select(x => (object)(double)x)),
                ["sys"] = new List<object>(lite.sys.Select(s => s == null ? null : (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["count"] = (double)s.count, ["emissionScale"] = s.emissionScale, ["playing"] = s.playing,
                })),
                ["tint"] = FxD(lite.Tint()),
                ["hier"] = new List<object>(lite.hier.Select(x => (object)(double)x)),
            };

            var re = new FxEffect(def, (uint)spec.GetProperty("resetSeed").GetDouble(), false, 1, Lib);
            re.Update(dt);
            re.Reset((uint)spec.GetProperty("resetSeed2").GetDouble());
            re.Place(new FxPlace { pos = new double[] { 10, 9, 0 }, yaw = 1 });
            int resetSteps = spec.GetProperty("resetSteps").GetInt32();
            for (int i = 0; i < resetSteps; i++) re.Update(dt);
            var resetOut = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["time"] = re.time, ["state"] = re.state,
                ["act"] = new List<object>(re.act.Select(x => (object)(double)x)),
                ["hier"] = new List<object>(re.hier.Select(x => (object)(double)x)),
                ["sys"] = new List<object>(re.sys.Select(s => s == null ? null : (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["count"] = (double)s.count, ["time"] = s.time, ["playing"] = s.playing,
                })),
            };

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["def"] = FxDefOut(def), ["snaps"] = snaps, ["lite"] = liteOut, ["reset"] = resetOut,
            };
            CheckStr("vfxeffect " + name, Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx effect: " + n + " 项");
    }
}
