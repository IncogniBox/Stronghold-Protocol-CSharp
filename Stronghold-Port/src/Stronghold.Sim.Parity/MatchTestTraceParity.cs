// Stronghold.Sim.Parity / MatchTestTraceParity.cs
//
// server/match/testTrace.js（常量 / testSlice）与 testReplay.js（decodeTestTrace）的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeSliceHost : MatchTestTrace.ITestSliceHost
    {
        public bool Test { get; set; } = true;
        public int? SliceBudget { get; set; }
        public int SliceCount { get; set; }
    }

    static void CompareMatchTestTrace(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = Copy(value);
        static object Copy(object v)
        {
            if (v is Dictionary<string, object> d)
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in d) o[kv.Key] = Copy(kv.Value);
                return o;
            }
            if (v is List<object> l) return l.Select(Copy).ToList();
            return v;
        }

        Put("consts", new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["methods"] = MatchTestTrace.TEST_INPUT_METHODS.Cast<object>().ToList(),
            ["cap"] = (double)MatchTestTrace.TEST_JOURNAL_CAP,
        });

        {
            var m = new FakeSliceHost();
            var s = MatchTestTrace.TestSlice(m);
            var o = new List<object> { s.Replaying, s.Stop() };
            s.Note(2);
            o.Add((double)m.SliceCount);
            o.Add(s.Stop());
            o.Add(s.Wall(10, 5));
            o.Add(s.Wall(3, 5));
            m.SliceBudget = 3;
            o.Add(s.Replaying);
            o.Add(s.Stop());
            s.Note(1);
            o.Add((double)m.SliceCount);
            o.Add(s.Stop());
            o.Add(s.Wall(0, 99));
            m.SliceBudget = null;
            m.SliceCount = 0;
            s.Note();
            o.Add((double)m.SliceCount);
            o.Add(s.Wall(5, 5));
            o.Add(s.Wall(double.NaN, 5));
            o.Add(s.Wall(4, double.PositiveInfinity));
            Put("testSlice", o);
            Put("testSlice.null", new List<object>
            {
                MatchTestTrace.TestSlice(null),
                MatchTestTrace.TestSlice(new FakeSliceHost { Test = false }),
            });
        }

        object TryDecode(List<object> entries)
        {
            try
            {
                return MatchTestTrace.DecodeTestTrace(entries);
            }
            catch (MatchTestTrace.JournalException e)
            {
                return "ERR:" + e.Message;
            }
        }
        var payload = "{\"kind\":\"init\",\"x\":1,\"text\":\"" + new string('a', 40) + "\"}";
        int mid = payload.Length / 2;
        Put("decode.plain", TryDecode(new List<object>
        {
            KitShared.M("kind", "init", "at", 1.0),
            KitShared.M("kind", "call", "method", "start"),
        }));
        Put("decode.chunked", TryDecode(new List<object>
        {
            KitShared.M("kind", "chunk", "id", 1.0, "part", 0.0, "parts", 2.0, "text", payload.Substring(0, mid)),
            KitShared.M("kind", "chunk", "id", 1.0, "part", 1.0, "parts", 2.0, "text", payload.Substring(mid)),
            KitShared.M("kind", "timer", "at", 5.0),
        }));
        Put("decode.incomplete", TryDecode(new List<object>
        {
            KitShared.M("kind", "chunk", "id", 1.0, "part", 0.0, "parts", 2.0, "text", "{}"),
        }));
        Put("decode.outOfOrder", TryDecode(new List<object>
        {
            KitShared.M("kind", "chunk", "id", 1.0, "part", 1.0, "parts", 2.0, "text", "{}"),
            KitShared.M("kind", "chunk", "id", 1.0, "part", 0.0, "parts", 2.0, "text", "{}"),
        }));
        Put("decode.badParts", TryDecode(new List<object>
        {
            KitShared.M("kind", "chunk", "id", 1.0, "part", 0.0, "parts", 0.0, "text", "{}"),
        }));
        Put("decode.hugeParts", TryDecode(new List<object>
        {
            KitShared.M("kind", "chunk", "id", 1.0, "part", 0.0, "parts", 5000.0, "text", "{}"),
        }));
        Put("decode.longText", TryDecode(new List<object>
        {
            KitShared.M("kind", "chunk", "id", 1.0, "part", 0.0, "parts", 2.0, "text", new string('a', 513)),
        }));
        Put("decode.pendingThenPlain", TryDecode(new List<object>
        {
            KitShared.M("kind", "chunk", "id", 1.0, "part", 0.0, "parts", 2.0, "text", "{}"),
            KitShared.M("kind", "init"),
        }));
        Put("decode.missingPart", TryDecode(new List<object>
        {
            KitShared.M("kind", "chunk", "id", 1.0, "parts", 1.0, "text", "{}"),
        }));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchtesttrace." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchtesttrace." + name + "\n  got=" + have + "\n want=" + want);
            n++;
        }
        Console.WriteLine("matchtesttrace 对拍 " + n + " 项");
    }
}
