// Stronghold.Sim.Parity / FxSimParity.cs
//
// public/js/render/fx/simfx.js 的端到端对拍：同一份事件脚本 → 两边跑，逐帧比较所有表现通道
// （粒子/环/区域/锁/数字/投射物/火舌/光束/地块闪烁/标签/弹出/屏幕清洗），随机数用固定序列。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareFxSim(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "fxsim.run") { Fail("fxsim: 未知场景 " + name); continue; }
            var spec = c.GetProperty("spec");
            var cd = spec.GetProperty("cam");
            var cam = new ProjCamera(new Dictionary<string, object>
            {
                ["tx"] = cd.GetProperty("tx").GetDouble(), ["ty"] = cd.GetProperty("ty").GetDouble(),
                ["tz"] = cd.GetProperty("tz").GetDouble(), ["tilt"] = cd.GetProperty("tilt").GetDouble(),
                ["dist"] = cd.GetProperty("dist").GetDouble(), ["scale"] = cd.GetProperty("scale").GetDouble(),
                ["cx"] = cd.GetProperty("cx").GetDouble(), ["cy"] = cd.GetProperty("cy").GetDouble(),
            });
            var randoms = new List<double>();
            foreach (var r in spec.GetProperty("randoms").EnumerateArray()) randoms.Add(r.GetDouble());
            int ri = 0;

            var views = new Dictionary<int, FxView>
            {
                [1] = new FxView { id = 1, x = 3, y = 8, z = 0, hover = 0, headTiles = 1.5, facing = 1 },
                [2] = new FxView { id = 2, x = 5, y = 10, z = 0, hover = 0, headTiles = 1.2, facing = 1 },
                [3] = new FxView { id = 3, x = 9, y = 12, z = 0, hover = 0, headTiles = 1.4, facing = -1, isEnemy = true, maxHp = 10000 },
                [4] = new FxView { id = 4, x = 9.6, y = 12, z = 0, hover = 0, headTiles = 1.4, facing = -1, isEnemy = true },
            };
            var sim = new FxSim(new FxSimCtx
            {
                Cam = cam,
                ViewOf = id => views.TryGetValue(id, out var v) ? v : null,
                HeightAt = (r, cc) => r == 10 ? 0.2 : 0,
                Quality = spec.GetProperty("quality").GetString(),
                Load = 0,
                TimeScale = 2,
                ScreenSize = () => (1920, 1080),
                Rng = () => randoms[ri++ % randoms.Count],
            });

            object Frame()
            {
                var parts = new List<object>();
                foreach (var p in sim.Particles.Parts)
                    parts.Add(new List<object> { p.x, p.y, p.scaleX, p.scaleY, p.alpha, p.rotation, 1.0, p.tex, p.tint });
                var rings = new List<object>();
                foreach (var r in sim.Rings.Rings)
                    rings.Add(new List<object> { r.px, r.py, r.scaleX, r.scaleY, r.alpha });
                var zones = new List<object>();
                foreach (var z in sim.Zones.Zones)
                    zones.Add(new List<object>
                    {
                        z.x, z.y, z.r, z.t, z.dur, z.discX, z.discY, z.discSX, z.discA, z.edgeSX, z.edgeA,
                    });
                var locks = new List<object>();
                foreach (var L in sim.Locks.Locks)
                    locks.Add(new List<object>
                    {
                        L.id.HasValue ? (object)(double)L.id.Value : null, L.t, L.outT,
                        L.ringX, L.ringY, L.ringScale, L.ringA, L.coreScale, L.coreA,
                    });
                var nums = new List<object>();
                foreach (var t in sim.Numbers.Nums)
                    nums.Add(new List<object> { t.value, t.style, t.X, t.Y, t.W, t.H, t.alpha, t.text });
                var projs = new List<object>();
                foreach (var pr in sim.Projs)
                    projs.Add(new List<object> { pr.t, pr.tx, pr.ty, pr.tz, pr.hit ? 1.0 : 0.0, pr.fade });
                var flames = new List<object>();
                foreach (var F in sim.Beams.Flames)
                    flames.Add(new List<object> { F.t, F.end, F.x, F.y, F.discX, F.discSX, F.discA, F.edgeSX, F.edgeA });
                var tiles = new List<object>();
                foreach (var f in sim.Zones.TileFlashes)
                    foreach (var q in f.quads)
                        tiles.Add(new List<object>
                        {
                            f.lineA, f.fillA, new List<object>(q.ConvertAll(x => (object)x)),
                        });
                var beamOps = new List<object>();
                foreach (var pass in sim.BeamDraw)
                    beamOps.Add(new List<object>
                    {
                        pass.width, pass.color, pass.alpha, new List<object>(pass.pts.ConvertAll(x => (object)x)),
                    });
                foreach (var F in sim.Beams.Flames)
                    foreach (var pass in F.jet)
                        foreach (var s in pass.segs)
                            beamOps.Add(new List<object>
                            {
                                s.width, s.color, s.alpha, new List<object> { s.x0, s.y0, s.x1, s.y1 },
                            });
                var pops = new List<object>();
                foreach (var P in sim.Pops.Pops)
                    pops.Add(new List<object> { P.x, P.y, P.alpha, P.scale });
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["time"] = sim.Time, ["tintT"] = sim.TintT, ["vigT"] = sim.VigT,
                    ["tintAlpha"] = sim.TintAlpha, ["vigAlpha"] = sim.VigAlpha,
                    ["parts"] = parts, ["rings"] = rings, ["zones"] = zones, ["locks"] = locks,
                    ["nums"] = nums, ["projs"] = projs, ["flames"] = flames,
                    ["beams"] = (double)sim.Beams.Beams.Count,
                    ["beamOps"] = beamOps,
                    ["tiles"] = tiles,
                    ["labels"] = (double)sim.Numbers.Labels.Count,
                    ["pops"] = pops,
                    ["promotions"] = (double)sim.Promotions,
                };
            }

            var frames = new List<object>();
            foreach (var op in spec.GetProperty("script").EnumerateArray())
            {
                string opKind = op.GetProperty("op").GetString();
                if (opKind == "fx")
                {
                    var ex = op.TryGetProperty("ex", out var exEl) ? (Dictionary<string, object>)FromJson(exEl) : new Dictionary<string, object>();
                    sim.SimFx(op.GetProperty("kind").GetString(), op.GetProperty("x").GetDouble(), op.GetProperty("y").GetDouble(), ex);
                    continue;
                }
                if (opKind == "atk")
                {
                    sim.Attack(views[op.GetProperty("src").GetInt32()], views[op.GetProperty("tgt").GetInt32()],
                        op.GetProperty("kind").GetString());
                    continue;
                }
                if (opKind == "dmg")
                {
                    FxView src = op.TryGetProperty("src", out var se) ? views[se.GetInt32()] : null;
                    sim.Damage(views[op.GetProperty("id").GetInt32()], op.GetProperty("amt").GetDouble(),
                        op.GetProperty("type").GetString(), src,
                        op.TryGetProperty("mark", out var me) ? me.GetString() : null);
                    continue;
                }
                if (opKind == "deploy")
                {
                    sim.Deploy(views[op.GetProperty("id").GetInt32()]);
                    continue;
                }
                if (opKind == "death")
                {
                    sim.Death(views[op.GetProperty("id").GetInt32()]);
                    continue;
                }
                if (opKind == "pop")
                {
                    sim.Pops.Pop(op.GetProperty("label").GetString(), op.GetProperty("tint").GetDouble(),
                        op.GetProperty("i").GetInt32(), 1920, 1080);
                    continue;
                }
                if (opKind == "promote")
                {
                    var from = new List<(double, double, double)>();
                    if (op.TryGetProperty("from", out var fe))
                        foreach (var f in fe.EnumerateArray())
                            from.Add((
                                f.TryGetProperty("x", out var fx) && fx.ValueKind == JsonValueKind.Number ? fx.GetDouble() : double.NaN,
                                f.TryGetProperty("y", out var fy) && fy.ValueKind == JsonValueKind.Number ? fy.GetDouble() : double.NaN,
                                f.TryGetProperty("z", out var fz) && fz.ValueKind == JsonValueKind.Number ? fz.GetDouble() : double.NaN));
                    sim.Promote(views[op.GetProperty("id").GetInt32()], from);
                    continue;
                }
                sim.Update(op.GetProperty("dt").GetDouble());
                frames.Add(Frame());
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["frames"] = frames };
            CheckStr("fxsim " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx sim: " + n + " 项");
    }
}
