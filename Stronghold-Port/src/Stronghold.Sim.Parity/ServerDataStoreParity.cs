// Stronghold.Sim.Parity / ServerDataStoreParity.cs
//
// server/data.js 的进程级单例判据：getData 只装一次 / resetData 重装并丢官方上限 /
// setData 直接替换且不 remember 官方上限 / 非对象入参的报错文案。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareServerDataStore(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var fixtures = spec.GetProperty("fixtures");
            var fixA = FromJson(fixtures.GetProperty("a")) as Dictionary<string, object>;
            var fixB = FromJson(fixtures.GetProperty("b")) as Dictionary<string, object>;
            var fixS7 = FromJson(fixtures.GetProperty("s7")) as Dictionary<string, object>;
            var cases = new List<object>();

            Func<Dictionary<string, object>> LoadA = () => DeepClone(fixA) as Dictionary<string, object>;
            Func<Dictionary<string, object>> LoadB = () => DeepClone(fixB) as Dictionary<string, object>;
            Func<Dictionary<string, object>> MustNotLoad = () => throw new InvalidOperationException("loader called");
            void Rec(string name, Dictionary<string, object> extra)
            {
                var atk = OfficialBounds.BbMax("atk");
                var row = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = name,
                    ["ready"] = OfficialBounds.Ready,
                    ["atk"] = atk.HasValue ? (object)atk.Value : null,
                };
                foreach (var kv in extra) row[kv.Key] = kv.Value;
                cases.Add(row);
            }

            ServerDataStore.Reset();
            {
                var d1 = ServerDataStore.GetData(LoadA);
                var d2 = ServerDataStore.GetData(LoadB);
                Rec("get-once", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["reused"] = ReferenceEquals(d1, d2),
                    ["keys"] = KeysOf(d2),
                    ["data"] = d2,
                });
            }

            ServerDataStore.Reset();
            {
                var d = ServerDataStore.GetData(LoadB);
                Rec("after-reset", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["keys"] = KeysOf(d), ["data"] = d,
                });
            }

            ServerDataStore.GetData(LoadA);
            ServerDataStore.Reset();
            Rec("reset-clears-bounds", new Dictionary<string, object>(StringComparer.Ordinal));

            ServerDataStore.Reset();
            {
                var input = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["config"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["modes"] = new Dictionary<string, object>(StringComparer.Ordinal),
                    },
                    ["chess"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["z"] = new Dictionary<string, object>(StringComparer.Ordinal),
                    },
                };
                var s = ServerDataStore.SetData(input);
                Rec("setdata-ok", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["sameInput"] = ReferenceEquals(s, input),
                    ["again"] = ReferenceEquals(ServerDataStore.GetData(MustNotLoad), s),
                    ["keys"] = KeysOf(s),
                    ["data"] = s,
                });
            }

            ServerDataStore.Reset();
            {
                ServerDataStore.GetData(LoadA);
                ServerDataStore.SetData(new Dictionary<string, object>(StringComparer.Ordinal));
                var d = ServerDataStore.GetData(MustNotLoad);
                Rec("setdata-keeps-bounds", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["keys"] = KeysOf(d), ["data"] = d,
                });
            }

            ServerDataStore.Reset();
            {
                var s = ServerDataStore.SetData(DeepClone(fixS7));
                var g = ServerDataStore.GetData(LoadA);
                Rec("setdata-then-get", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["same"] = ReferenceEquals(g, s),
                    ["keys"] = KeysOf(g),
                    ["data"] = g,
                });
            }

            ServerDataStore.Reset();
            {
                var errors = new List<object>();
                foreach (var bad in spec.GetProperty("bad").EnumerateArray())
                {
                    try
                    {
                        ServerDataStore.SetData(FromJson(bad));
                        errors.Add(null);
                    }
                    catch (ArgumentException e)
                    {
                        errors.Add(e.Message);
                    }
                }
                Rec("setdata-errors", new Dictionary<string, object>(StringComparer.Ordinal) { ["errors"] = errors });
            }
            ServerDataStore.Reset();

            var got = new Dictionary<string, object>(StringComparer.Ordinal) { ["cases"] = cases };
            CheckStr("serverdatastore", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("serverdatastore 对拍 " + n + " 项");
        return n;
    }

    static List<object> KeysOf(Dictionary<string, object> d)
    {
        var keys = d == null ? new List<string>() : new List<string>(d.Keys);
        keys.Sort(StringComparer.Ordinal);
        var outp = new List<object>();
        foreach (var k in keys) outp.Add(k);
        return outp;
    }

    static object DeepClone(object v)
    {
        if (v is Dictionary<string, object> d)
        {
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in d) outp[kv.Key] = DeepClone(kv.Value);
            return outp;
        }
        if (v is List<object> list)
        {
            var outp = new List<object>();
            foreach (var e in list) outp.Add(DeepClone(e));
            return outp;
        }
        return v;
    }
}
