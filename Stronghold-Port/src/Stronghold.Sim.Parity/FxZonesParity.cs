// Stronghold.Sim.Parity / FxZonesParity.cs
//
// public/js/render/fx/zones.js 的对拍：zoneAlpha（短/持续/预警、重叠 ÷√n）、zone 的 key 原地更新与 24 个上限、
// _updateZones 的生长曲线/脉动/尾段淡出。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object ZoneSnap(ZoneRec zn)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["x"] = zn.x, ["y"] = zn.y, ["z"] = zn.z, ["r"] = zn.r, ["t"] = zn.t, ["dur"] = zn.dur,
            ["warn"] = zn.warn, ["key"] = zn.key,
            ["disc"] = new List<object> { zn.discX, zn.discY, zn.discSX, zn.discSY, zn.discA },
            ["edge"] = new List<object> { zn.edgeX, zn.edgeY, zn.edgeSX, zn.edgeSY, zn.edgeA },
        };

    static ZoneRec MkZone(double x, double y, double r, double dur, bool warn = false)
        => new ZoneRec { x = x, y = y, r = r, dur = dur, warn = warn, tint = 0, z = 0, t = 0 };

    static FxZones.WallRef MkWall(bool destroyed, bool alive, bool hasSkill, string axis, string dir)
        => new FxZones.WallRef { ownerDestroyed = destroyed, ownerAlive = alive, ownerHasSkill = hasSkill, axis = axis, dir = dir };

    static void CompareFxZones(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name == "fxzones.tiles") { CompareFxZonesTiles(c); n++; continue; }
            if (name != "fxzones.update") { Fail("fxzones: 未知场景 " + name); continue; }
            var cd = c.GetProperty("spec").GetProperty("cam");
            var cam = new ProjCamera(new Dictionary<string, object>
            {
                ["tx"] = cd.GetProperty("tx").GetDouble(), ["ty"] = cd.GetProperty("ty").GetDouble(),
                ["tz"] = cd.GetProperty("tz").GetDouble(), ["tilt"] = cd.GetProperty("tilt").GetDouble(),
                ["dist"] = cd.GetProperty("dist").GetDouble(), ["scale"] = cd.GetProperty("scale").GetDouble(),
                ["cx"] = cd.GetProperty("cx").GetDouble(), ["cy"] = cd.GetProperty("cy").GetDouble(),
            });

            var alphaCases = new List<object>();
            List<object> Arr2(double[] a) => new List<object> { a[0], a[1] };
            {
                var shortZn = MkZone(0, 0, 1, 1);
                alphaCases.Add(Arr2(FxZones.ZoneAlpha(shortZn, new List<ZoneRec> { shortZn })));
                var warnZn = MkZone(0, 0, 1, 10, true);
                alphaCases.Add(Arr2(FxZones.ZoneAlpha(warnZn, new List<ZoneRec> { warnZn })));
                var a = MkZone(5, 5, 1, 5); var b = MkZone(6.4, 5, 1, 5); var c2 = MkZone(20, 20, 1, 5);
                alphaCases.Add(Arr2(FxZones.ZoneAlpha(a, new List<ZoneRec> { a, b, c2 })));
                var d = MkZone(5, 5, 1, 5); var e = MkZone(6.6, 5, 1, 5);
                alphaCases.Add(Arr2(FxZones.ZoneAlpha(d, new List<ZoneRec> { d, e })));
                var f = MkZone(5, 5, 1, 5); var g = MkZone(5, 5, 1, 1);
                alphaCases.Add(Arr2(FxZones.ZoneAlpha(f, new List<ZoneRec> { f, g })));
                var h = MkZone(5, 5, 2, 5); var i = MkZone(5, 5, 2, 5); var j = MkZone(5, 5, 2, 5);
                alphaCases.Add(Arr2(FxZones.ZoneAlpha(h, new List<ZoneRec> { h, i, j })));
            }

            var zoneFrames = new List<object>();
            {
                var fx = new FxZones();
                fx.Zone(5, 10, 0, 1.2, 0xff0000, 0.5);
                fx.Zone(6, 10, 0, 1.0, 0x00ff00, 5);
                fx.Zone(7.4, 10, 0, 1.0, 0x0000ff, 5);
                for (int f = 0; f < 14; f++)
                {
                    fx.UpdateZones(0.05, cam);
                    var snaps = new List<object>();
                    foreach (var zn in fx.Zones) snaps.Add(ZoneSnap(zn));
                    zoneFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["zones"] = snaps, ["count"] = (double)fx.Zones.Count,
                    });
                }
            }
            {
                var fx = new FxZones();
                fx.Zone(5, 10, 0, 1, 0xffffff, 2, key: "k1");
                for (int f = 0; f < 5; f++)
                {
                    fx.UpdateZones(0.05, cam);
                    var snaps = new List<object>();
                    foreach (var zn in fx.Zones) snaps.Add(ZoneSnap(zn));
                    zoneFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["keyed"] = snaps, ["count"] = (double)fx.Zones.Count,
                    });
                }
                fx.Zone(6, 11, 0, 1.5, 0xff00ff, 1, key: "k1");
                for (int f = 0; f < 10; f++)
                {
                    fx.UpdateZones(0.05, cam);
                    var snaps = new List<object>();
                    foreach (var zn in fx.Zones) snaps.Add(ZoneSnap(zn));
                    zoneFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["keyed"] = snaps, ["count"] = (double)fx.Zones.Count,
                    });
                }
            }
            {
                var fx = new FxZones();
                for (int i = 0; i < 26; i++) fx.Zone(i, 1, 0, 1, 0xffffff, 99);
                fx.UpdateZones(0.05, cam);
                zoneFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["overflow"] = (double)fx.Zones.Count, ["firstX"] = fx.Zones[0].x,
                });
            }
            {
                var fx = new FxZones();
                fx.Zone(3, 3, 0, 1, 0xffffff, 0.4, warn: true);
                for (int f = 0; f < 10; f++)
                {
                    fx.UpdateZones(0.05, cam);
                    var snaps = new List<object>();
                    foreach (var zn in fx.Zones) snaps.Add(ZoneSnap(zn));
                    zoneFrames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["warn"] = snaps, ["count"] = (double)fx.Zones.Count,
                    });
                }
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cam"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tx"] = cam.tx, ["ty"] = cam.ty, ["tz"] = cam.tz, ["tilt"] = cam.tilt,
                    ["dist"] = cam.dist, ["scale"] = cam.scale, ["cx"] = cam.cx, ["cy"] = cam.cy,
                },
                ["alphaCases"] = alphaCases,
                ["zoneFrames"] = zoneFrames,
            };
            CheckStr("fxzones " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx zones: " + n + " 项");
    }

    static void CompareFxZonesTiles(JsonElement c)
    {
        var cd = c.GetProperty("spec").GetProperty("cam");
        var cam = new ProjCamera(new Dictionary<string, object>
        {
            ["tx"] = cd.GetProperty("tx").GetDouble(), ["ty"] = cd.GetProperty("ty").GetDouble(),
            ["tz"] = cd.GetProperty("tz").GetDouble(), ["tilt"] = cd.GetProperty("tilt").GetDouble(),
            ["dist"] = cd.GetProperty("dist").GetDouble(), ["scale"] = cd.GetProperty("scale").GetDouble(),
            ["cx"] = cd.GetProperty("cx").GetDouble(), ["cy"] = cd.GetProperty("cy").GetDouble(),
        });
        Func<int, int, double> heightAt = (r, cc) => r == 9 ? 0.2 : 0;

        var frames = new List<object>();
        object FlashSnap(FxZones fx)
        {
            var ops = new List<object>();
            foreach (var f in fx.TileFlashes)
                foreach (var q in f.quads)
                    ops.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["la"] = f.lineA, ["fa"] = f.fillA,
                        ["pts"] = new List<object>(q.ConvertAll(x => (object)x)),
                    });
            return ops;
        }
        object DomainSnap(FxZones fx)
        {
            var ops = new List<object>();
            foreach (var d in fx.Domains)
                foreach (var q in d.quads)
                    ops.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["la"] = d.lineA, ["fa"] = d.fillA, ["lc"] = d.tint, ["fc"] = FxZones.DOMAIN_FILL,
                        ["pts"] = new List<object>(q.ConvertAll(x => (object)x)),
                    });
            return ops;
        }
        {
            var fx = new FxZones();
            fx.TileFlash(new[] { (9, 10), (9, 11) }, 0xff3b30, 0.6, warn: true);
            for (int f = 0; f < 10; f++)
            {
                fx.UpdateTileFlashes(0.05, cam, heightAt);
                frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["warn"] = FlashSnap(fx), ["count"] = (double)fx.TileFlashes.Count,
                });
            }
        }
        {
            var d1Tiles = new List<object> { new List<object> { 9.0, 10.0 }, new List<object> { 9.0, 11.0 } };
            var d1Next = new List<object> { new List<object> { 10.0, 12.0 } };
            var fadeTiles = new List<object> { new List<object> { 9.0, 10.0 } };
            var fx = new FxZones();
            fx.DomainField("d1", d1Tiles, 0x9b59ff, 1.6);
            for (int f = 0; f < 26; f++)
            {
                if (f == 20) fx.DomainField("d1", d1Next, 0xff0000, 1.6);
                fx.UpdateDomains(0.05, cam, heightAt);
                frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["domain"] = DomainSnap(fx), ["count"] = (double)fx.Domains.Count,
                });
            }
            var fade = new FxZones();
            fade.DomainField("d1", fadeTiles, 0x9b59ff, 1.0);
            for (int f = 0; f < 30; f++)
            {
                fade.UpdateDomains(0.05, cam, heightAt);
                frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["domainFade"] = DomainSnap(fade), ["count"] = (double)fade.Domains.Count,
                });
            }
        }
        {
            var fx = new FxZones();
            fx.TileFlash(new[] { (9, 10), (9, 11), (9, 12) }, 0xff6a2a, 2, wall: MkWall(false, true, true, "row", "LEFT"));
            for (int f = 0; f < 5; f++)
            {
                if (f == 3) fx.TileFlashes[0].wall.ownerHasSkill = false;
                fx.UpdateTileFlashes(0.05, cam, heightAt);
                frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["wall"] = FlashSnap(fx), ["count"] = (double)fx.TileFlashes.Count,
                });
            }
        }
        {
            var fx = new FxZones();
            fx.TileFlash(new[] { (3, 4) }, 0xff6a2a, 2, wall: MkWall(false, true, true, "col", "RIGHT"));
            fx.UpdateTileFlashes(0.05, cam, heightAt);
            frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["wallCol"] = FlashSnap(fx), ["count"] = (double)fx.TileFlashes.Count,
            });
        }
        {
            var fx = new FxZones();
            for (int i = 0; i < 14; i++) fx.TileFlash(new[] { (i, 1) }, 0xffffff, 9);
            fx.UpdateTileFlashes(0.05, cam, heightAt);
            frames.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["overflow"] = (double)fx.TileFlashes.Count, ["firstT"] = fx.TileFlashes[0].t,
            });
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["tileFrames"] = frames };
        CheckStr("fxzones tiles", Canon(got), c.GetProperty("out").GetString());
    }
}
