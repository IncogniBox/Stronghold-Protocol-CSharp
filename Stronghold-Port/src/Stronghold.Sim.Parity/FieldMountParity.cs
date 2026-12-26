// Stronghold.Sim.Parity / FieldMountParity.cs
//
// ui/fieldHost.js 的挂载助手对拍：renderPref / seedAssets / guardView。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Stronghold.Sim;

static partial class Program
{
    static int CompareFieldMount(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var render = spec.GetProperty("renderCases").EnumerateArray().Select(x =>
                (object)FieldHost.RenderPref(
                    x[0].ValueKind == JsonValueKind.String ? x[0].GetString() : null,
                    x[1].ValueKind == JsonValueKind.String ? x[1].GetString() : null)).ToList();

            var guards = new List<object>();
            var callsSpec = spec.GetProperty("guardCalls");
            foreach (var p in callsSpec.EnumerateObject())
                guards.Add(RunGuardCase(p.Name, p.Value).GetAwaiter().GetResult());

            var seeds = new List<object>();
            foreach (var sc in spec.GetProperty("seedCases").EnumerateArray())
                seeds.Add(RunSeedCase(sc).GetAwaiter().GetResult());

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["render"] = render,
                ["guards"] = guards,
                ["seeds"] = seeds,
            };
            CheckStr("fieldmount", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fieldmount 对拍 " + n + " 项");
        return n;
    }

    static Dictionary<string, Func<object[], object>> MakeGuardView(string name,
        List<object> offCalls, List<object> subInvokes)
    {
        var v = new Dictionary<string, Func<object[], object>>(StringComparer.Ordinal);
        if (name == "full")
        {
            foreach (var m in FieldHost.METHODS.Concat(FieldHost.OPTIONAL))
            {
                var label = m;
                v[label] = _ => label;
            }
            v["pieceScreenRect"] = _ => KitShared.M("x", 1d, "y", 2d);
            v["on"] = _ => (Action)(() => subInvokes.Add("full"));
            v["off"] = a => { offCalls.Add(new List<object> { a.Length > 0 ? a[0] : null, a.Length > 1 ? a[1] : null }); return null; };
            return v;
        }
        if (name == "empty") return v;
        if (name == "throwing")
        {
            v["setStage"] = _ => throw new Exception("stage");
            v["on"] = _ => throw new Exception("on");
            v["off"] = a => { offCalls.Add(new List<object> { a.Length > 0 ? a[0] : null, a.Length > 1 ? a[1] : null }); return null; };
            v["resize"] = _ => "resize";
            return v;
        }
        if (name == "onNull")
        {
            v["on"] = _ => null;
            v["off"] = a => { offCalls.Add(new List<object> { a.Length > 0 ? a[0] : null, a.Length > 1 ? a[1] : null }); return null; };
            return v;
        }
        if (name == "onNoOff")
        {
            v["on"] = _ => null;
            return v;
        }
        if (name == "async")
        {
            v["pushEvents"] = _ => Task.FromException<object>(new Exception("boom"));
            v["resize"] = _ => Task.FromResult<object>("ok");
            v["on"] = _ => (Action)(() => subInvokes.Add("async"));
            return v;
        }
        throw new InvalidOperationException("bad view " + name);
    }

    static async Task<object> RunGuardCase(string name, JsonElement calls)
    {
        var offCalls = new List<object>();
        var subInvokes = new List<object>();
        var warns = new List<object>();
        var view = MakeGuardView(name, offCalls, subInvokes);
        var wrapped = FieldHost.GuardView(view, "engine", view, msg => warns.Add(msg));

        var outp = new List<object>();
        foreach (var call in calls.EnumerateArray())
        {
            string method = call[0].GetString();
            object[] args = call[1].EnumerateArray().Select(FromJson).ToArray();
            object res;
            if (!FieldHost.METHODS.Contains(method) && !FieldHost.OPTIONAL.Contains(method))
                res = "absent";
            else
            {
                object raw = wrapped.Call(method, args);
                if (raw is FieldHost.GuardSub sub) { sub.Call(); res = "unsub"; }
                else if (raw is Delegate del) { del.DynamicInvoke(); res = "unsub"; }
                else if (raw is Task) res = "task";
                else res = raw;
            }
            outp.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["method"] = method, ["out"] = res });
        }
        await Task.Yield();
        await Task.Yield();

        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["kind"] = wrapped.kind,
            ["rawSame"] = ReferenceEquals(wrapped.raw, view),
            ["calls"] = outp,
            ["offCalls"] = offCalls,
            ["subInvokes"] = subInvokes,
            ["warns"] = warns,
        };
    }

    static async Task<object> RunSeedCase(JsonElement c)
    {
        bool hasStore = c.GetProperty("store").GetBoolean();
        bool hasSeed = c.GetProperty("seed").GetBoolean();
        bool hasLocal = c.GetProperty("local").GetBoolean();
        var raw = c.GetProperty("raw");
        var loadsSpec = c.GetProperty("load");

        var seeds = new List<object>();
        var loads = new List<object>();
        object store = hasStore ? new object() : null;
        Action<object> seed = hasSeed ? m => seeds.Add(new List<object> { "assets", m }) : (Action<object>)null;
        Action<object> seedLocal = hasLocal ? m => seeds.Add(new List<object> { "local", m }) : (Action<object>)null;

        Func<string, object> getRaw = name =>
            raw.TryGetProperty(name, out var v) ? FromJson(v) : null;
        Func<string, Task<object>> load = name =>
        {
            loads.Add(name);
            if (!loadsSpec.TryGetProperty(name, out var v)) return Task.FromResult<object>(null);
            if (v.ValueKind == JsonValueKind.String && v.GetString() == "reject")
                return Task.FromException<object>(new Exception("x"));
            return Task.FromResult(FromJson(v));
        };

        await FieldHost.SeedAssetsAsync(store, getRaw, load, seed, seedLocal);
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["seeds"] = seeds,
            ["loads"] = loads,
        };
    }
}
