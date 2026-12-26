// Stronghold.Sim.Parity / FxParticlesParity.cs
//
// public/js/render/fx/particles.js 的对拍：粒子物理曲线、burst（low 减半）、mote、puff 交替、
// 画质×负载的粒子上限与回收。随机数用与 dump 相同的固定序列。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object PartSnap(PartRec p)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["x"] = p.x, ["y"] = p.y, ["vx"] = p.vx, ["vy"] = p.vy, ["life"] = p.life, ["max"] = p.max,
            ["sx"] = p.scaleX, ["sy"] = p.scaleY, ["a"] = p.alpha, ["rot"] = p.rotation,
            ["tex"] = p.tex, ["add"] = p.add,
        };

    static void CompareFxParticles(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "fxparticles.update") { Fail("fxparticles: 未知场景 " + name); continue; }
            var randoms = new List<double>();
            foreach (var r in c.GetProperty("spec").GetProperty("randoms").EnumerateArray()) randoms.Add(r.GetDouble());
            int ri = 0;
            Func<double> rng = () => randoms[ri++ % randoms.Count];

            var frames = new List<object>();
            var misc = new Dictionary<string, object>(StringComparer.Ordinal);

            object SnapList(FxParticles fx)
            {
                var list = new List<object>();
                foreach (var p in fx.Parts) list.Add(PartSnap(p));
                return list;
            }

            {
                var fx = new FxParticles();
                fx.Particle("dot", 100, 200, new PartOpts
                {
                    tint = 0xff0000, vx = 30, vy = -40, g = 120, drag = 1.5, life = 0.6,
                    s0 = 0.4, s1 = 0.1, sx = 1.5, a0 = 1, a1 = 0, spin = 4, fadeIn = 0.1,
                });
                for (int f = 0; f < 20; f++)
                {
                    fx.Update(0.05);
                    frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["basic"] = SnapList(fx), ["count"] = (double)fx.Parts.Count,
                    });
                }
            }
            {
                var fx = new FxParticles();
                fx.Burst(200, 300, 64, 6, 0xffaa00, rng, speed: 1.8, up: 0.5, g: 2, life: 0.4, size: 0.6, tex: "dot");
                for (int f = 0; f < 12; f++)
                {
                    fx.Update(0.05);
                    frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["burst"] = SnapList(fx), ["count"] = (double)fx.Parts.Count,
                    });
                }
            }
            {
                var fx = new FxParticles { Quality = "low" };
                fx.Burst(50, 60, 32, 5, 0x00ff00, rng);
                fx.Update(0.05);
                frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["lowBurst"] = SnapList(fx), ["count"] = (double)fx.Parts.Count,
                });
            }
            {
                var fx = new FxParticles();
                for (int i = 0; i < 3; i++) fx.Mote(10, 20, 48, 0xabcdef, 0.3, rng);
                for (int i = 0; i < 4; i++) fx.Puff(30, 40, 64, 0xff8800, 0x333333, i, rng);
                for (int f = 0; f < 8; f++)
                {
                    fx.Update(0.05);
                    frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["trail"] = SnapList(fx), ["count"] = (double)fx.Parts.Count,
                    });
                }
            }
            {
                var fx = new FxParticles { Quality = "low", Load = 3 };
                for (int i = 0; i < 150; i++) fx.Particle("dot", i, i, new PartOpts { life = 9 });
                fx.Update(0.01);
                misc["cap"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["count"] = (double)fx.Parts.Count,
                    ["max"] = (double)fx.MaxParticlesNow,
                    ["room"] = fx.Room,
                };
            }
            {
                var caps = new List<object>();
                foreach (var q in new[] { "high", "medium", "low", "bogus" })
                    for (int load = 0; load <= 4; load++)
                    {
                        var fx = new FxParticles { Quality = q, Load = load };
                        caps.Add(new List<object> { q, (double)load, (double)fx.MaxParticlesNow, fx.Rich });
                    }
                misc["caps"] = caps;
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["frames"] = frames, ["misc"] = misc,
            };
            CheckStr("fxparticles " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx particles: " + n + " 项");
    }
}
