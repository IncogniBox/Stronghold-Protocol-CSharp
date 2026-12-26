// Stronghold.Sim.Parity / WorkshopHooksParity.cs
//
// server/workshop.js `loadWorkshopHooks` 的装配链对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareWorkshopHooks(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var files = spec.GetProperty("files");
            var c2s = spec.GetProperty("c2s");
            var types = new HashSet<string>(StringComparer.Ordinal);
            foreach (var prop in c2s.EnumerateObject()) types.Add(prop.Name);
            Func<string, object> parser = text =>
            {
                if (text == "{ nope") throw new Exception("parse failed");
                using var d = JsonDocument.Parse(text);
                return FromJson(d.RootElement);
            };

            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var loaded = FromJson(cs.GetProperty("loaded")) as Dictionary<string, object>
                             ?? new Dictionary<string, object>(StringComparer.Ordinal);
                var script = cs.TryGetProperty("script", out var sv) ? sv : default;
                var host = new HookHost(script);
                var res = WorkshopHooks.PlanHooks(loaded, "/w", new HookFs(files), t => types.Contains(t), parser, host);

                var hooks = new List<object>();
                foreach (var h in res.Hooks)
                    if (h is Dictionary<string, object> d)
                    {
                        hooks.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["pack"] = d["pack"], ["module"] = d["module"], ["policyFile"] = d["policyFile"],
                            ["policy"] = d["policy"], ["intercepts"] = d["intercepts"], ["create"] = "FN",
                        });
                    }

                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hooks"] = hooks, ["errors"] = res.Errors,
                });
            }
            CheckStr("workshophooks", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("workshophooks 对拍 " + n + " 项");
        return n;
    }

    sealed class HookFs : IWorkshopAssetsFs
    {
        readonly JsonElement _files;
        public HookFs(JsonElement files) { _files = files; }

        bool TryGet(string abs, out JsonElement f)
        {
            f = default;
            return _files.ValueKind == JsonValueKind.Object && _files.TryGetProperty(abs, out f);
        }

        public bool IsFile(string abs) => TryGet(abs, out var f);
        public string ReadText(string abs) => TryGet(abs, out var f) && f.TryGetProperty("text", out var t) ? t.GetString() : null;
        public string HashFile(string abs) => throw new Exception("ENOENT");
        public List<string> ListDirectory(string abs) => new List<string>();
        public bool IsDirectory(string abs) => false;
    }

    sealed class HookHost : IWorkshopHookHost
    {
        readonly JsonElement _script;
        public HookHost(JsonElement script) { _script = script; }

        JsonElement? Spec(string abs)
        {
            if (_script.ValueKind != JsonValueKind.Object) return null;
            return _script.TryGetProperty(abs, out var s) ? s : (JsonElement?)null;
        }

        public object ImportModule(string absPath)
        {
            var spec = Spec(absPath);
            if (spec.HasValue && spec.Value.TryGetProperty("throws", out var t))
                throw new Exception(t.GetString());
            var mod = new Dictionary<string, object>(StringComparer.Ordinal);
            string exports = spec.HasValue && spec.Value.TryGetProperty("exports", out var e) ? e.GetString() : "none";
            if (exports == "create" || exports == "both") mod["createPreDispatch"] = new Action(() => { });
            if (exports == "default" || exports == "both") mod["default"] = new Action(() => { });
            if (spec.HasValue && spec.Value.TryGetProperty("validate", out var v))
            {
                string kind = v.GetString();
                if (kind == "ok") mod["validatePolicy"] = new Func<object, object>(_ => true);
                if (kind == "string") mod["validatePolicy"] = new Func<object, object>(_ => "nope");
                if (kind == "throw") mod["validatePolicy"] = new Func<object, object>(_ => throw new Exception("kaput"));
            }
            return mod;
        }

        public bool HasCreatePreDispatch(object module)
            => module is Dictionary<string, object> d && d.TryGetValue("createPreDispatch", out var v) && v is Action;

        public bool HasDefaultFunction(object module)
            => module is Dictionary<string, object> d && d.TryGetValue("default", out var v) && v is Action;

        public object CreateFactory(object module) => "FN";

        public Func<object, object> ValidatePolicyOf(object module)
            => module is Dictionary<string, object> d && d.TryGetValue("validatePolicy", out var v)
                ? v as Func<object, object> : null;
    }
}
