// Stronghold.Sim.Parity / MatchDslMetaParity.cs
//
// server/match/dslMeta.js 的对拍：备战钩子编译、条件与三个动作、错误码、registerDslMeta 的键门。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeMetaSink : IMetaRegistrySink
    {
        public readonly List<object> registered = new List<object>();
        public void Register(string key, object handler)
        {
            var keys = new List<object>();
            if (handler is Dictionary<string, Action<DslMetaCtx, Dictionary<string, object>>> h)
                foreach (var k in h.Keys.OrderBy(x => x, StringComparer.Ordinal)) keys.Add(k);
            registered.Add(new List<object> { key, keys });
        }
    }

    static DslMetaCtx MakeDslCtx(Dictionary<string, object> d, List<object> log)
    {
        var has = (Dictionary<string, object>)d["has"];
        bool H(string k) => Json.Truthy(has[k]);
        var ctx = new DslMetaCtx { round = Json.Num(d["round"]) };
        Dictionary<string, object> bonds = (Dictionary<string, object>)d["bonds"];
        if (H("bonds")) ctx.bonds = bonds;
        if (H("rng")) ctx.rng = Rng.Create(Json.Num(d["seed"]));
        if (H("bond"))
            ctx.bond = id => bonds != null && bonds.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        if (H("bondActive"))
        {
            var ba = (Dictionary<string, object>)d["bondActive"];
            ctx.bondActive = id => Json.Truthy(ba.TryGetValue(id, out var v) ? v : null);
        }
        if (H("addFunds")) ctx.addFunds = n => log.Add(new List<object> { "funds", n });
        if (H("addLayers"))
            ctx.addLayers = (b, n, o) => log.Add(new List<object> { "layers", b, n, o.TryGetValue("reason", out var r) ? r : null });
        if (H("grantItem"))
            ctx.grantItem = (id, o) => log.Add(new List<object> { "item", id, o.TryGetValue("source", out var s) ? s : null });
        return ctx;
    }

    static void CompareMatchDslMeta(string path, string root)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var specs = ((List<object>)P["specs"]).Cast<Dictionary<string, object>>().ToList();
        var cases = ((List<object>)P["cases"]).Cast<Dictionary<string, object>>().ToList();
        var registerCases = ((List<object>)P["registerCases"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        static List<object> L(IEnumerable<object> xs) => xs.ToList();

        var opts = new DslOpts { pluginId = "fx" };
        for (int i = 0; i < cases.Count; i++)
        {
            int si = (int)Json.Num(cases[i]["spec"]);
            var log = new List<object>();
            var ctx = MakeDslCtx((Dictionary<string, object>)cases[i]["ctx"], log);
            var ev = new Dictionary<string, object>(StringComparer.Ordinal);
            try
            {
                var handler = MatchDslMeta.CompileDslMeta(specs[si], opts);
                foreach (var h in (List<object>)cases[i]["hooks"])
                    if (h is string name && handler.TryGetValue(name, out var fn)) fn(ctx, ev);
                Put("run." + i, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["keys"] = handler.Keys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                    ["log"] = log,
                    ["ev"] = ev,
                });
            }
            catch (DslException e)
            {
                Put("run." + i, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["error"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = e.code,
                        ["message"] = e.Message,
                    },
                });
            }
        }

        for (int i = 0; i < registerCases.Count; i++)
        {
            int si = (int)Json.Num(registerCases[i]["spec"]);
            var o = (Dictionary<string, object>)registerCases[i]["opts"];
            var sink = new FakeMetaSink();
            try
            {
                MatchDslMeta.RegisterDslMeta(sink, specs[si],
                    new DslOpts { pluginId = o["pluginId"] as string });
                Put("register." + i, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["registered"] = sink.registered,
                });
            }
            catch (DslException e)
            {
                Put("register." + i, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["error"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["code"] = e.code,
                        ["message"] = e.Message,
                    },
                    ["registered"] = sink.registered,
                });
            }
        }

        Put("hooks", L(MatchDslMeta.CompileDslMeta(specs[0], opts).Keys.Cast<object>()));

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchdslmeta." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchdslmeta." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchdslmeta 对拍 " + n + " 项");
    }
}
