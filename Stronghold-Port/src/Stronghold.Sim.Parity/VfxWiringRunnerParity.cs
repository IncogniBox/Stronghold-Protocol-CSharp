// Stronghold.Sim.Parity / VfxWiringRunnerParity.cs
//
// public/js/render/vfx/wiring.js 的 FxWiring 本体：假 ofx / opts + ops trace 对拍。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class WiringFakeHandle : IWiringHandle
    {
        public WiringFakeOfx ofx;
        public string key;
        public bool alive = true;
        public double time, groundZ, yaw, pitch;
        public bool mirror, flipY, hidden;
        public object def;
        public double[] anchor = new double[3];
        public double[] mountRot, rootRot;
        public Action<IWiringHandle> track;

        public string Key => key;
        public bool Alive => alive;
        public double Time { get => time; set => time = value; }
        public object Def { get => def; set => def = value; }
        public double[] Anchor => anchor;
        public double GroundZ { get => groundZ; set => groundZ = value; }
        public double Yaw { get => yaw; set => yaw = value; }
        public bool Mirror { get => mirror; set => mirror = value; }
        public bool FlipY { get => flipY; set => flipY = value; }
        public double[] MountRot { get => mountRot; set => mountRot = value; }
        public double[] RootRot { get => rootRot; set => rootRot = value; }
        public bool Hidden { get => hidden; set => hidden = value; }
        public double Pitch { get => pitch; set => pitch = value; }

        public void Stop() { if (!alive) return; alive = false; ofx.stops++; }
        public void Kill() { if (!alive) return; alive = false; ofx.kills++; }
        public void LinkLines(double[] a, double[] b)
            => ofx.links.Add(new List<object>
            {
                new List<object> { a[0], a[1], a[2] },
                new List<object> { b[0], b[1], b[2] },
            });
    }

    sealed class WiringFakeOfx : IWiringOfx
    {
        public bool active = true;
        public bool lite;
        public double time;
        public object tier;
        public Dictionary<string, object> idx;
        public HashSet<string> lib = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> defsLoaded = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, object> defs = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> heightAt = new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> speeds = new Dictionary<string, object>(StringComparer.Ordinal);
        public double? camTilt;
        public List<TalentFxTimer> timers = new List<TalentFxTimer>();
        public List<WiringFakeHandle> handles = new List<WiringFakeHandle>();
        public List<Dictionary<string, object>> spawns = new List<Dictionary<string, object>>();
        public List<object> notes = new List<object>(), preloads = new List<object>(), warms = new List<object>();
        public List<object> links = new List<object>();
        public int stops, kills;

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
        public List<TalentFxTimer> Timers => timers;
        public bool Lite => lite;
        public object Tier => tier;
        public Dictionary<string, object> Idx => idx;

        public bool LibHas(string key)
            => key != null && lib.Contains(key.ToLowerInvariant());

        public object LibDef(string key)
            => key != null && defs.TryGetValue(key.ToLowerInvariant(), out var d) ? d : null;

        public HashSet<string> LibDefs => defsLoaded;

        public int Preload(List<string> keys, bool half)
        {
            preloads.Add(D("keys", keys.Select(x => (object)x).ToList(), "half", half));
            return keys.Count;
        }

        public void Warm(List<string> keys) => warms.Add(keys.Select(x => (object)x).ToList());
        public void NotePluginUnit(string unit) => notes.Add(unit);
        public double? HeightAt(int row, int col)
            => heightAt.TryGetValue(row + "," + col, out var v) && v is double d ? d : (double?)null;
        public double? CamTilt() => camTilt;
        public Dictionary<string, object> FieldRect() => null;
        public double? CamX() => null;
        public bool CanPreload => false;
        public void Preload(string key, Action done) { }

        public IWiringHandle Spawn(string key, WiringPlace place, WiringSpawnOpts opts)
        {
            string k = key != null ? key.ToLowerInvariant() : null;
            var pos = place.Pos != null ? new[] { place.Pos[0], place.Pos[1], place.Pos[2] } : new double[3];
            var mountRot = place.MountRot != null ? (double[])place.MountRot.Clone() : null;
            var rootRot = place.RootRot != null ? (double[])place.RootRot.Clone() : null;
            spawns.Add(D(
                "k", k, "pos", new List<object> { pos[0], pos[1], pos[2] },
                "groundZ", place.GroundZ, "yaw", place.Yaw, "mirror", place.Mirror, "flipY", place.FlipY,
                "mountRot", mountRot == null ? null : new List<object>(mountRot.Select(x => (object)x)),
                "rootRot", rootRot == null ? null : new List<object>(rootRot.Select(x => (object)x)),
                "loop", opts.Loop, "important", opts.Important, "skip", opts.Skip,
                "owner", opts.Owner != null ? JGet(opts.Owner, "id") : null, "track", opts.Track != null));
            var h = new WiringFakeHandle
            {
                ofx = this, key = k, def = LibDef(k),
                anchor = pos, groundZ = place.GroundZ, yaw = place.Yaw, pitch = 0,
                mirror = place.Mirror, flipY = place.FlipY, mountRot = mountRot, rootRot = rootRot,
                track = opts.Track,
            };
            handles.Add(h);
            return h;
        }
    }

    static int CompareVfxWiringRunner(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var ofx = new WiringFakeOfx();
            ofx.idx = FromJson(spec.GetProperty("idx")) as Dictionary<string, object>;
            foreach (var x in FromJson(spec.GetProperty("lib")) as List<object> ?? new List<object>())
                ofx.lib.Add(JStrStatic(x).ToLowerInvariant());
            if (spec.TryGetProperty("defs", out var defsEl))
                foreach (var p in defsEl.EnumerateObject()) ofx.defs[p.Name.ToLowerInvariant()] = FromJson(p.Value);
            if (spec.TryGetProperty("defsLoaded", out var dlEl))
                foreach (var x in FromJson(dlEl) as List<object> ?? new List<object>())
                    ofx.defsLoaded.Add(JStrStatic(x).ToLowerInvariant());
            if (spec.TryGetProperty("heightAt", out var haEl))
                foreach (var p in haEl.EnumerateObject()) ofx.heightAt[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("speeds", out var spEl))
                foreach (var p in spEl.EnumerateObject()) ofx.speeds[p.Name] = FromJson(p.Value);
            if (spec.TryGetProperty("camTilt", out var ctEl) && ctEl.ValueKind == JsonValueKind.Number)
                ofx.camTilt = ctEl.GetDouble();
            if (spec.TryGetProperty("lite", out var liteEl)) ofx.lite = liteEl.ValueKind == JsonValueKind.True;

            var recs = new Dictionary<string, object>(StringComparer.Ordinal);
            if (spec.TryGetProperty("recs", out var recEl))
                foreach (var p in recEl.EnumerateObject()) recs[p.Name] = FromJson(p.Value);
            var views = new Dictionary<string, object>(StringComparer.Ordinal);
            if (spec.TryGetProperty("views", out var viewsEl))
                foreach (var p in viewsEl.EnumerateObject()) views[p.Name] = FromJson(p.Value);
            var skinStems = new Dictionary<string, object>(StringComparer.Ordinal);
            if (spec.TryGetProperty("skinStems", out var ssEl))
                foreach (var p in ssEl.EnumerateObject()) skinStems[p.Name] = FromJson(p.Value);

            var opts = new WiringOpts
            {
                UnitKey = info =>
                {
                    var spine = GetStatic(info, "spine");
                    return spine != null ? new List<object> { spine } : null;
                },
                Record = info =>
                {
                    var k = GetStatic(info, "recKey") ?? GetStatic(info, "defId") ?? GetStatic(info, "spine");
                    return JStrStatic(k) != null && recs.TryGetValue(JStrStatic(k), out var r) ? r as Dictionary<string, object> : null;
                },
                View = id => views.TryGetValue(JStrStatic(id) ?? "", out var v) ? v as Dictionary<string, object> : null,
                Skin = info =>
                {
                    var k = JStrStatic(GetStatic(info, "spine"));
                    return k != null && skinStems.TryGetValue(k, out var s) ? JStrStatic(s) : null;
                },
                Speed = kind => kind != null && ofx.speeds.TryGetValue(kind, out var s) && s is double d ? d : double.NaN,
            };

            var runner = new VfxWiringRunner(ofx, opts);
            var trace = new List<object>();
            int cursor = 0, notesCur = 0, preCur = 0, warmCur = 0;

            Dictionary<string, object> V(string id) => id == null ? null : views.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;

            List<Dictionary<string, object>> ViewList(Dictionary<string, object> op)
            {
                var ids = GetStatic(op, "views") as List<object> ?? new List<object>();
                var outp = new List<Dictionary<string, object>>();
                foreach (var id in ids)
                {
                    var s = JStrStatic(id);
                    if (s != null && views.TryGetValue(s, out var v)) outp.Add(v as Dictionary<string, object>);
                }
                return outp;
            }

            object SetSum(VfxWiringRunner.AttackRows s)
            {
                if (s == null) return null;
                List<object> KeysOf(List<object> rows)
                {
                    var outp = new List<object>();
                    foreach (var e in rows ?? new List<object>())
                        outp.Add(GetStatic(e, "effects") ?? new List<object>());
                    return outp;
                }
                object groups = s.groups == null
                    ? null : s.groups.Select(g => (object)KeysOf(g)).ToList();
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["cast"] = KeysOf(s.cast), ["castTarget"] = KeysOf(s.castTarget),
                    ["inputTarget"] = KeysOf(s.inputTarget), ["hit"] = KeysOf(s.hit),
                    ["groups"] = groups, ["hitOpts"] = s.hitOpts,
                    ["projectileKey"] = s.projectileKey, ["shot"] = s.shot, ["shotClass"] = s.shotClass,
                };
            }

            object PoseSum(Dictionary<string, object> p) => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["x"] = GetStatic(p, "x"), ["y"] = GetStatic(p, "y"), ["z"] = GetStatic(p, "z"),
                ["left"] = GetStatic(p, "left"), ["back"] = GetStatic(p, "back"),
                ["tilt"] = GetStatic(p, "tilt"),
            };

            object HandleSum(WiringFakeHandle h) => h == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["alive"] = h.alive, ["time"] = h.time,
                ["anchor"] = new List<object> { h.anchor[0], h.anchor[1], h.anchor[2] },
                ["groundZ"] = h.groundZ, ["yaw"] = h.yaw, ["pitch"] = h.pitch,
                ["mirror"] = h.mirror, ["flipY"] = h.flipY,
                ["mountRot"] = h.mountRot == null ? null : new List<object>(h.mountRot.Select(x => (object)x)),
                ["rootRot"] = h.rootRot == null ? null : new List<object>(h.rootRot.Select(x => (object)x)),
                ["hidden"] = h.hidden,
            };

            void RunTimers(double now)
            {
                var due = ofx.timers.Where(x => x.At <= now).ToList();
                foreach (var x in due)
                {
                    ofx.timers.Remove(x);
                    x.Fn();
                }
            }

            foreach (var opEl in spec.GetProperty("ops").EnumerateArray())
            {
                var op = FromJson(opEl) as Dictionary<string, object>;
                string kind = JStrStatic(GetStatic(op, "op"));
                object ret = null;
                WiringFakeHandle handle = null;
                switch (kind)
                {
                    case "ready": ret = runner.Ready(); break;
                    case "begin":
                        ret = (double)runner.Begin(ViewList(op));
                        break;
                    case "more": runner.More(ViewList(op)); break;
                    case "keysFor":
                        ret = runner.KeysFor(ViewList(op), GetStatic(op, "generic") is bool gb ? gb : true)
                            .Select(x => JStrStatic(x)).OrderBy(x => x, StringComparer.Ordinal).Select(x => (object)x).ToList();
                        break;
                    case "unitKey": ret = runner.UnitKeyOf(V(JStrStatic(GetStatic(op, "v")))); break;
                    case "pose": ret = PoseSum(runner.Pose(V(JStrStatic(GetStatic(op, "v"))))); break;
                    case "skinFor":
                    {
                        var s = runner.SkinFor(V(JStrStatic(GetStatic(op, "v"))));
                        ret = s == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["fx"] = GetStatic(s, "fx") ?? null,
                            ["hasPoints"] = GetStatic(s, "points") != null,
                        };
                        break;
                    }
                    case "fxKey": ret = runner.FxKey(JStrStatic(GetStatic(op, "key")), V(JStrStatic(GetStatic(op, "v")))); break;
                    case "mode":
                    {
                        var v = V(JStrStatic(GetStatic(op, "v")));
                        var m = runner.Mode(runner.UnitOf(v), v);
                        ret = m != null ? GetStatic(m, "name") : null;
                        break;
                    }
                    case "dirIndex": ret = (double)runner.DirIndex(GetStatic(op, "type"), V(JStrStatic(GetStatic(op, "v")))); break;
                    case "rowKeys":
                        ret = runner.RowKeys(GetStatic(op, "row") as Dictionary<string, object>,
                            V(JStrStatic(GetStatic(op, "v"))), (int)JsD(GetStatic(op, "nth")));
                        break;
                    case "placing":
                    {
                        var dk = JStrStatic(GetStatic(op, "defKey"));
                        var sk = JStrStatic(GetStatic(op, "sumKey"));
                        Dictionary<string, object> def = null, sum = null;
                        def = dk != null && ofx.defs.TryGetValue(dk.ToLowerInvariant(), out var dv2) ? dv2 as Dictionary<string, object> : null;
                        var prefabs = GetStatic(ofx.idx, "prefabs") as Dictionary<string, object>;
                        sum = sk != null && prefabs != null && prefabs.TryGetValue(sk, out var sv) ? sv as Dictionary<string, object> : null;
                        var p = runner.PlacingOf(def, sum, new WiringPlayOpts { follow = GetStatic(op, "follow") is bool fb && fb });
                        ret = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["spawn"] = p.spawn,
                            ["fmp"] = p.fmp != null ? D2("mount", GetStatic(p.fmp, "mount")) : null,
                            ["follow"] = p.follow != null ? D2("mount", GetStatic(p.follow, "mount")) : null,
                            ["rotKind"] = p.rotKind, ["rotFollow"] = p.rotFollow, ["loaded"] = p.loaded,
                            ["onGround"] = p.onGround, ["keep"] = p.keep,
                        };
                        break;
                    }
                    case "variant":
                    {
                        var sw = GetStatic(ofx.defs.TryGetValue((JStrStatic(GetStatic(op, "swKey")) ?? "").ToLowerInvariant(), out var sv2) ? sv2 : null, "switchable") as Dictionary<string, object>;
                        var v = V(JStrStatic(GetStatic(op, "v")));
                        ret = runner.Variant(sw, v, runner.Pose(v));
                        break;
                    }
                    case "paused":
                    {
                        var pz = GetStatic(ofx.defs.TryGetValue((JStrStatic(GetStatic(op, "defKey")) ?? "").ToLowerInvariant(), out var pv) ? pv : null, "pause") as Dictionary<string, object>;
                        var v = V(JStrStatic(GetStatic(op, "v")));
                        ret = runner.Paused(pz, v, runner.Pose(v));
                        break;
                    }
                    case "statusShows": ret = runner.StatusShows(V(JStrStatic(GetStatic(op, "v"))), JStrStatic(GetStatic(op, "key"))); break;
                    case "status": ret = runner.Status(V(JStrStatic(GetStatic(op, "v"))), JStrStatic(GetStatic(op, "name")), GetStatic(op, "on") is bool sb && sb); break;
                    case "attackSet":
                    {
                        var u = GetStatic(GetStatic(ofx.idx, "units") as Dictionary<string, object>, JStrStatic(GetStatic(op, "u"))) as Dictionary<string, object>;
                        var modes = GetStatic(u, "modes") as List<object> ?? new List<object>();
                        int mi = (int)JsD(GetStatic(op, "modeIndex"));
                        var m = mi >= 0 && mi < modes.Count ? modes[mi] as Dictionary<string, object> : null;
                        ret = SetSum(runner.AttackSet(u, m, V(JStrStatic(GetStatic(op, "src"))), V(JStrStatic(GetStatic(op, "tgt"))),
                            JStrStatic(GetStatic(op, "kind")), (int)JsD(GetStatic(op, "nth"))));
                        break;
                    }
                    case "combatKind":
                        ret = runner.CombatKind(V(JStrStatic(GetStatic(op, "src"))), V(JStrStatic(GetStatic(op, "tgt"))),
                            JStrStatic(GetStatic(op, "kind")), null);
                        break;
                    case "castStart":
                        ret = runner.CastStart(V(JStrStatic(GetStatic(op, "src"))), V(JStrStatic(GetStatic(op, "tgt"))),
                            JStrStatic(GetStatic(op, "kind")), GetStatic(op, "info") as Dictionary<string, object>);
                        break;
                    case "attack":
                        ret = runner.Attack(V(JStrStatic(GetStatic(op, "src"))), V(JStrStatic(GetStatic(op, "tgt"))),
                            JStrStatic(GetStatic(op, "kind")), JsD(GetStatic(op, "time")),
                            GetStatic(op, "wound") is bool wb && wb);
                        break;
                    case "damage":
                        ret = runner.Damage(V(JStrStatic(GetStatic(op, "v"))), JStrStatic(GetStatic(op, "type")),
                            V(JStrStatic(GetStatic(op, "src"))), JsD(GetStatic(op, "time")));
                        break;
                    case "heal":
                        ret = runner.Heal(V(JStrStatic(GetStatic(op, "v"))), JsD(GetStatic(op, "time")));
                        break;
                    case "chain":
                        ret = runner.Chain(V(JStrStatic(GetStatic(op, "prev"))), V(JStrStatic(GetStatic(op, "next"))),
                            JStrStatic(GetStatic(op, "kind")), JsD(GetStatic(op, "time")));
                        break;
                    case "release": runner.Release(V(JStrStatic(GetStatic(op, "v")))); break;
                    case "skill": ret = runner.Skill(V(JStrStatic(GetStatic(op, "v"))), GetStatic(op, "on") is bool skb && skb); break;
                    case "enemyCast":
                        ret = runner.EnemyCast(V(JStrStatic(GetStatic(op, "v"))), GetStatic(op, "slot"), JsD(GetStatic(op, "dur")));
                        break;
                    case "sync": runner.Sync(ViewList(op)); break;
                    case "simFx":
                        ret = runner.SimFx(JStrStatic(GetStatic(op, "kind")), JsD(GetStatic(op, "x")), JsD(GetStatic(op, "y")),
                            GetStatic(op, "extra") as Dictionary<string, object>);
                        break;
                    case "deploy": ret = runner.Deploy(V(JStrStatic(GetStatic(op, "v")))); break;
                    case "death": ret = runner.Death(V(JStrStatic(GetStatic(op, "v")))); break;
                    case "form": ret = runner.Form(V(JStrStatic(GetStatic(op, "v"))), GetStatic(op, "form")); break;
                    case "clear": runner.Clear(); break;
                    case "tick": runner.Tick(); break;
                    case "advance":
                        ofx.time += JsD(GetStatic(op, "dt"));
                        RunTimers(ofx.time);
                        break;
                    case "step":
                    {
                        int i = (int)JsD(GetStatic(op, "i"));
                        var h = i == -1 ? (ofx.handles.Count > 0 ? ofx.handles[ofx.handles.Count - 1] : null)
                            : i >= 0 && i < ofx.handles.Count ? ofx.handles[i] : null;
                        if (h != null)
                        {
                            h.time = JsD(GetStatic(op, "time"));
                            h.track?.Invoke(h);
                        }
                        handle = h;
                        break;
                    }
                    case "tier": ofx.tier = GetStatic(op, "value"); break;
                    default: Fail("vxwr: 未知 op " + kind); break;
                }
                var entry = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["op"] = kind, ["ret"] = ret,
                    ["spawns"] = ofx.spawns.Skip(cursor).Select(x => (object)x).ToList(),
                    ["stops"] = (double)ofx.stops, ["kills"] = (double)ofx.kills,
                    ["links"] = (double)ofx.links.Count, ["timers"] = (double)ofx.timers.Count,
                    ["time"] = ofx.time, ["frame"] = runner.Frame, ["walls"] = (double)runner.WallCount,
                    ["notes"] = ofx.notes.Skip(notesCur).ToList(),
                    ["preloads"] = ofx.preloads.Skip(preCur).ToList(),
                    ["warms"] = ofx.warms.Skip(warmCur).ToList(),
                };
                if (handle != null)
                {
                    entry["handle"] = HandleSum(handle);
                    entry["linksNow"] = (double)ofx.links.Count;
                }
                trace.Add(entry);
                cursor = ofx.spawns.Count;
                notesCur = ofx.notes.Count;
                preCur = ofx.preloads.Count;
                warmCur = ofx.warms.Count;
            }
            var gotCanon = Canon(trace);
            CheckStr("vxwr trace", gotCanon, c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx wiring runner: " + n + " 项");
        return n;
    }

    static double JsD(object v) => v is double d ? d : v is int i ? i : v is bool b ? (b ? 1 : 0) : 0;

    static Dictionary<string, object> D2(params object[] kv)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
        return d;
    }
}
