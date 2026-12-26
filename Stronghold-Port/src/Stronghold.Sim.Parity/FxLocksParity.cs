// Stronghold.Sim.Parity / FxLocksParity.cs
//
// public/js/render/fx/locks.js 的对拍：准星跟随/留在最后位置、LOCK_T 超时、射击者消失立即结束、
// held lock 在技能期间不老化、最近锁选择与释放、48 个上限。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object LockSnap(LockRec L)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = L.id.HasValue ? (object)(double)L.id.Value : null,
            ["t"] = L.t, ["idle"] = L.idle, ["max"] = L.max, ["out"] = L.outT, ["x"] = L.x, ["y"] = L.y, ["z"] = L.z,
            ["ring"] = new List<object> { L.ringX, L.ringY, L.ringRot, L.ringScale, L.ringA },
            ["core"] = new List<object> { L.coreX, L.coreY, L.coreScale, L.coreA },
        };

    static FxView LockView(int id, double x, double y, double head, int flags = 0)
        => new FxView { id = id, x = x, y = y, z = 0, hover = 0, headTiles = head, flags = flags };

    static void CompareFxLocks(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            if (name != "fxlocks.update") { Fail("fxlocks: 未知场景 " + name); continue; }
            var cd = c.GetProperty("spec").GetProperty("cam");
            var cam = new ProjCamera(new Dictionary<string, object>
            {
                ["tx"] = cd.GetProperty("tx").GetDouble(), ["ty"] = cd.GetProperty("ty").GetDouble(),
                ["tz"] = cd.GetProperty("tz").GetDouble(), ["tilt"] = cd.GetProperty("tilt").GetDouble(),
                ["dist"] = cd.GetProperty("dist").GetDouble(), ["scale"] = cd.GetProperty("scale").GetDouble(),
                ["cx"] = cd.GetProperty("cx").GetDouble(), ["cy"] = cd.GetProperty("cy").GetDouble(),
            });

            var frames = new List<object>();
            {
                var fx = new FxLocks();
                var v = LockView(2, 5, 10, 1.2);
                var s = LockView(1, 3, 8, 1.5);
                var views = new Dictionary<int, FxView> { [1] = s };
                fx.Lock(v, 1, 5, 10, 0, false, 2);
                for (int f = 0; f < 12; f++)
                {
                    if (f == 4) { v.x = 6; v.y = 11; }
                    fx.UpdateLocks(0.05, cam, id => views.TryGetValue(id, out var x) ? x : null, true);
                    var snaps = new List<object>();
                    foreach (var L in fx.Locks) snaps.Add(LockSnap(L));
                    frames.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["follow"] = snaps, ["count"] = (double)fx.Locks.Count });
                }
            }
            {
                var fx = new FxLocks();
                var v = LockView(2, 5, 10, 1.2);
                var s = LockView(1, 3, 8, 1.5);
                var views = new Dictionary<int, FxView> { [1] = s };
                fx.Lock(v, 1, 5, 10, 0, false, 2);
                for (int f = 0; f < 20; f++)
                {
                    if (f == 2) views.Remove(1);
                    fx.UpdateLocks(0.05, cam, id => views.TryGetValue(id, out var x) ? x : null, true);
                    var snaps = new List<object>();
                    foreach (var L in fx.Locks) snaps.Add(LockSnap(L));
                    frames.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["lost"] = snaps, ["count"] = (double)fx.Locks.Count });
                }
            }
            {
                var fx = new FxLocks();
                var v = LockView(2, 5, 10, 1.2);
                var s = LockView(1, 3, 8, 1.5, 16);
                var views = new Dictionary<int, FxView> { [1] = s };
                fx.Lock(v, 1, 5, 10, 0, true, 2);
                for (int f = 0; f < 18; f++)
                {
                    if (f == 8) s.flags = 0;
                    fx.UpdateLocks(0.05, cam, id => views.TryGetValue(id, out var x) ? x : null, true);
                    var snaps = new List<object>();
                    foreach (var L in fx.Locks) snaps.Add(LockSnap(L));
                    frames.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["hold"] = snaps, ["count"] = (double)fx.Locks.Count });
                }
            }

            var misc = new Dictionary<string, object>(StringComparer.Ordinal);
            {
                var fx = new FxLocks();
                var s = LockView(1, 3, 8, 1.5);
                var views = new Dictionary<int, FxView> { [1] = s };
                Func<int, FxView> viewOf = id => views.TryGetValue(id, out var x) ? x : null;
                var A = fx.Lock(null, 1, 5, 5, 0, false, 2);
                var B = fx.Lock(null, 1, 7, 5, 0, false, 2);
                B.shell = true;
                var near = fx.NearestLock(1, 6.2, 5, 3, false);
                var nearFree = fx.NearestLock(1, 6.2, 5, 3, true);
                FxLocks.ReleaseLock(A);
                var afterRelease = fx.NearestLock(1, 5, 5, 3, false);
                misc["nearest"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["near"] = near != null ? new List<object> { near.x, near.y } : null,
                    ["nearFree"] = nearFree != null ? new List<object> { nearFree.x, nearFree.y } : null,
                    ["afterRelease"] = afterRelease != null ? new List<object> { afterRelease.x, afterRelease.y } : null,
                    ["aOut"] = A.outT, ["bOut"] = B.outT,
                };
                fx.TouchLocks(1);
                var touched = new List<object>();
                foreach (var L in fx.Locks) touched.Add(L.idle);
                misc["touchedIdle"] = touched;
                for (int i = 0; i < 50; i++) fx.Lock(null, 1, i, 1, 0, false, 2);
                fx.UpdateLocks(0.02, cam, viewOf, true);
                misc["capCount"] = (double)fx.Locks.Count;
                misc["freeCount"] = (double)fx.FreeCount;
            }

            var got = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cam"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["tx"] = cam.tx, ["ty"] = cam.ty, ["tz"] = cam.tz, ["tilt"] = cam.tilt,
                    ["dist"] = cam.dist, ["scale"] = cam.scale, ["cx"] = cam.cx, ["cy"] = cam.cy,
                },
                ["frames"] = frames,
                ["misc"] = misc,
            };
            CheckStr("fxlocks " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fx locks: " + n + " 项");
    }
}
