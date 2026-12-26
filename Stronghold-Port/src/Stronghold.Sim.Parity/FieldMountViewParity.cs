// Stronghold.Sim.Parity / FieldMountViewParity.cs
//
// ui/fieldHost.js 的 mountFieldView 编排对拍：资源 / 引擎模块的成功、失败、缺方法、超时与取消。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Stronghold.Sim;

static partial class Program
{
    static int CompareFieldMountView(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            foreach (var sc in spec.GetProperty("cases").EnumerateArray())
                outs.Add(RunMountCase(sc).GetAwaiter().GetResult());
            CheckStr("fieldmount-view", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("fieldmount-view 对拍 " + n + " 项");
        return n;
    }

    static Dictionary<string, Func<object[], object>> MountViewMethods(DequeState st, string kind, string[] missing)
    {
        var v = new Dictionary<string, Func<object[], object>>(StringComparer.Ordinal);
        foreach (var m in FieldHost.METHODS.Concat(FieldHost.OPTIONAL))
        {
            var label = m;
            v[label] = _ => label;
        }
        foreach (var m in missing) v.Remove(m);
        v["destroy"] = _ => { st.disposed.Add(kind); return null; };
        return v;
    }

    sealed class DequeState
    {
        public readonly List<object> disposed = new List<object>();
    }

    static string OptString(JsonElement e, string key)
        => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static bool OptTrue(JsonElement e, string key)
        => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;

    static async Task<object> RunMountCase(JsonElement c)
    {
        string pref = OptString(c, "pref") ?? "auto";
        string engineMode = OptString(c, "engineMode");
        string assetsMode = OptString(c, "assetsMode");
        string create = OptString(c, "create");
        bool hasAssets = c.TryGetProperty("assets", out var assetsEl);
        bool assetsReady = hasAssets && assetsEl.ValueKind == JsonValueKind.True;
        bool abortBefore = OptTrue(c, "abortBefore");
        bool abortDuring = OptTrue(c, "abortDuring");
        object dataAssets = c.TryGetProperty("dataAssets", out var da) ? FromJson(da) : null;
        object rawAssets = c.TryGetProperty("raw", out var raw) && raw.TryGetProperty("assets", out var ra)
            ? FromJson(ra) : null;

        var warns = new List<object>();
        var seeded = new List<object>();
        var state = new DequeState();
        var engineSees = new List<object>();
        var fallbackSees = new List<object>();
        var timers = new FakeSupportTimers();
        var never = new TaskCompletionSource<object>().Task;

        Func<Task<FieldHost.FieldAssetsModule>> importAssets = () =>
        {
            if (assetsMode == "throw")
                return Task.FromException<FieldHost.FieldAssetsModule>(new Exception("assets import failed"));
            return Task.FromResult(new FieldHost.FieldAssetsModule
            {
                assets = hasAssets ? new object() : null,
                hasReady = assetsReady,
            });
        };

        Func<Task<FieldHost.FieldEngineModule>> importEngine = () =>
        {
            if (engineMode == "throw")
                return Task.FromException<FieldHost.FieldEngineModule>(new Exception("engine import failed"));
            if (engineMode == "never") return NeverModule();
            var mod = new FieldHost.FieldEngineModule();
            if (create != "absent")
            {
                mod.createFieldView = (host, opts) =>
                {
                    engineSees.Add(opts.ContainsKey("assets"));
                    if (create == "throw") return Task.FromException<object>(new Exception("factory boom"));
                    if (create == "never") return NeverObject();
                    return Task.FromResult<object>(new FieldHost.FieldViewHandle(null,
                        MountViewMethods(state, "engine", create == "missing" ? new[] { "setStage" } : new string[0])));
                };
            }
            return Task.FromResult(mod);
        };

        var deps = new FieldHost.FieldMountDeps
        {
            host = new object(),
            opts = new Dictionary<string, object>(StringComparer.Ordinal) { ["assets"] = dataAssets },
            renderPref = () => pref,
            importAssets = importAssets,
            importEngine = importEngine,
            getAssets = k => dataAssets,
            seedAssets = a =>
            {
                _ = FieldHost.SeedAssetsAsync(a,
                    k => k == "assets" ? rawAssets : null,
                    k => Task.FromResult<object>(null),
                    m => seeded.Add(new List<object> { "assets", m }),
                    m => seeded.Add(new List<object> { "local", m }));
            },
            createFallbackView = (host, opts) =>
            {
                fallbackSees.Add(opts.ContainsKey("assets"));
                return new FieldHost.FieldViewHandle(null, MountViewMethods(state, "fallback", new string[0]));
            },
            consoleWarn = msg => warns.Add(msg),
            timers = timers,
            loadTimeoutMs = 12000,
        };

        using var cts = new CancellationTokenSource();
        if (abortBefore) cts.Cancel();
        var task = FieldHost.MountFieldViewAsync(deps, cts.Token);
        if (abortDuring)
        {
            await Task.Delay(5);
            cts.Cancel();
        }
        else if (create == "never")
        {
            await Task.Yield();
            var timer = timers.List.FirstOrDefault(x => x.ms == 12000);
            timer.fn?.Invoke();
        }

        try
        {
            var view = await task;
            return Dict(true, view.kind, warns, seeded, state.disposed, engineSees, fallbackSees, null);
        }
        catch (FieldHost.FieldMountError e)
        {
            var err = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["code"] = e.Code,
                ["message"] = e.Code == "AbortError" ? null : e.Message,
            };
            return Dict(false, null, warns, seeded, state.disposed, engineSees, fallbackSees, err);
        }
        catch (Exception e)
        {
            var err = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["code"] = null,
                ["message"] = e.Message,
            };
            return Dict(false, null, warns, seeded, state.disposed, engineSees, fallbackSees, err);
        }

        static Task<FieldHost.FieldEngineModule> NeverModule()
        {
            var tcs = new TaskCompletionSource<FieldHost.FieldEngineModule>();
            return tcs.Task;
        }
        static Task<object> NeverObject()
        {
            var tcs = new TaskCompletionSource<object>();
            return tcs.Task;
        }
        static object Dict(bool ok, string kind, List<object> warns, List<object> seeded, List<object> disposed,
            List<object> engineSees, List<object> fallbackSees, object error)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ok"] = ok, ["kind"] = kind, ["warns"] = warns, ["seeded"] = seeded,
                ["disposed"] = disposed, ["engineSeesAssets"] = engineSees,
                ["fallbackSeesAssets"] = fallbackSees, ["error"] = error,
            };
    }

    /// <summary>取景视图的假计时器（原定义在已删除的 SupportSync 对拍里）。</summary>
    sealed class FakeSupportTimers : Stronghold.Sim.IFieldTimers
    {
        public sealed class Timer
        {
            public double ms;
            public Action fn;
            public bool cleared;
        }

        public readonly List<Timer> List = new List<Timer>();

        public object SetTimeout(Action fn, double ms)
        {
            var t = new Timer { ms = ms, fn = fn };
            List.Add(t);
            return t;
        }

        public void ClearTimeout(object handle)
        {
            if (handle is Timer t) List.Remove(t);
        }
    }
}
