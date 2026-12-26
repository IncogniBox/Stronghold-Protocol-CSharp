// Stronghold.Sim.Parity / InterpParity.cs
//
// public/js/render/interp.js（SnapshotBuffer）的对拍：同一组合成快照/事件 + 同一 op 序列，
// 比较 push/update/sample/take/down/next/flush 等每一步的输出。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object FromJson(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Null: case JsonValueKind.Undefined: return null;
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            case JsonValueKind.Number: return e.GetDouble();
            case JsonValueKind.String: return e.GetString();
            case JsonValueKind.Array:
            {
                var l = new List<object>();
                foreach (var x in e.EnumerateArray()) l.Add(FromJson(x));
                return l;
            }
            case JsonValueKind.Object:
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var p in e.EnumerateObject()) d[p.Name] = FromJson(p.Value);
                return d;
            }
            default: return null;
        }
    }

    static bool TryNum(JsonElement e, string key, out double v)
    {
        v = 0;
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(key, out var x) || x.ValueKind != JsonValueKind.Number) return false;
        v = x.GetDouble();
        return true;
    }

    static List<object> SampleOut(Dictionary<object, UnitSample> map)
    {
        var ids = map.Keys.OrderBy(k => Convert.ToString(k, System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);
        var outp = new List<object>();
        foreach (var id in ids)
        {
            var o = map[id];
            outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = id, ["x"] = o.x, ["y"] = o.y, ["hp"] = o.hp, ["maxHp"] = o.maxHp,
                ["sp"] = o.sp, ["spMax"] = o.spMax, ["flags"] = (double)o.flags, ["anim"] = (double)o.anim,
                ["vx"] = o.vx, ["vy"] = o.vy, ["seen"] = o.seen,
                ["el"] = o.el, ["elFill"] = o.elFill, ["elUntil"] = o.elUntil, ["elDur"] = o.elDur,
                ["ammo"] = o.ammo, ["wolves"] = o.wolves, ["coins"] = o.coins,
                ["energy"] = o.energy, ["charges"] = o.charges, ["layers"] = o.layers, ["neg"] = o.neg,
            });
        }
        return outp;
    }

    static void CompareInterp(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            var options = spec.GetProperty("options").ValueKind == JsonValueKind.Object
                ? (Dictionary<string, object>)FromJson(spec.GetProperty("options")) : new Dictionary<string, object>();
            var buf = new SnapshotBuffer(options);
            var results = new List<object>();
            var sampleMap = new Dictionary<object, UnitSample>();
            foreach (var opEl in spec.GetProperty("ops").EnumerateArray())
            {
                string op = opEl.GetProperty("op").GetString();
                switch (op)
                {
                    case "push":
                    {
                        var snap = (Dictionary<string, object>)FromJson(opEl.GetProperty("snap"));
                        // dump 里省略 now 时 JS 走 finite(undefined, lastNow||0) —— C# 以 NaN 进入同一条路径
                        double now = opEl.TryGetProperty("now", out var ne) && ne.ValueKind == JsonValueKind.Number ? ne.GetDouble() : double.NaN;
                        bool ok = buf.Push(snap, now);
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["ok"] = ok,
                            ["renderT"] = double.IsNaN(buf.renderT) ? (object)null : buf.renderT,
                            ["rate"] = buf.rate,
                            ["size"] = (double)buf.Size,
                        });
                        break;
                    }
                    case "pushEvents":
                    {
                        var evs = (List<object>)FromJson(opEl.GetProperty("evs"));
                        double now = opEl.TryGetProperty("now", out var ne2) && ne2.ValueKind == JsonValueKind.Number ? ne2.GetDouble() : double.NaN;
                        double t = opEl.TryGetProperty("t", out var te) && te.ValueKind == JsonValueKind.Number ? te.GetDouble() : double.NaN;
                        int added = buf.PushEvents(evs, now, t);
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["added"] = (double)added, ["n"] = (double)buf.events.Count,
                        });
                        break;
                    }
                    case "update":
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["renderT"] = buf.Update(opEl.GetProperty("now").GetDouble()),
                        });
                        break;
                    case "sample":
                    {
                        double time = opEl.TryGetProperty("time", out var te2) && te2.ValueKind == JsonValueKind.Number
                            ? te2.GetDouble() : double.NaN;
                        var s = buf.Sample(time, sampleMap);
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["units"] = SampleOut(s) });
                        break;
                    }
                    case "take":
                    {
                        double time = opEl.TryGetProperty("time", out var te3) && te3.ValueKind == JsonValueKind.Number
                            ? te3.GetDouble() : double.NaN;
                        double? drop = opEl.TryGetProperty("drop", out var de) && de.ValueKind == JsonValueKind.Number
                            ? de.GetDouble() : (double?)null;
                        var evs = buf.TakeEvents(time, null, drop);
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["evs"] = evs });
                        break;
                    }
                    case "down":
                    {
                        double time = opEl.TryGetProperty("time", out var te4) && te4.ValueKind == JsonValueKind.Number
                            ? te4.GetDouble() : double.NaN;
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["down"] = buf.DownAt(time) });
                        break;
                    }
                    case "next":
                    {
                        double time = opEl.TryGetProperty("time", out var te5) && te5.ValueKind == JsonValueKind.Number
                            ? te5.GetDouble() : double.NaN;
                        double t2 = buf.NextSnapT(time);
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["t"] = double.IsNaN(t2) ? (object)null : t2,
                        });
                        break;
                    }
                    case "snapNewest":
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["renderT"] = buf.SnapToNewest() });
                        break;
                    case "flush":
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["evs"] = buf.FlushEvents() });
                        break;
                    case "upcoming":
                    {
                        var seen = new List<object>();
                        buf.ForEachUpcoming(opEl.GetProperty("from").GetDouble(), opEl.GetProperty("to").GetDouble(),
                            (ev, t3) => seen.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["t"] = t3, ["ev"] = ev,
                            }));
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["evs"] = seen });
                        break;
                    }
                    default:
                        results.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["unknown"] = op });
                        break;
                }
            }
            CheckStr("interp " + name, Canon(results), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("interp: " + n + " 项");
    }
}
