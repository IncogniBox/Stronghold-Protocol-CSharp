// Stronghold.Sim.Parity / Sha256Parity.cs
//
// shared/sha256.js（UTF-8 + SHA-256 + 增量）的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSha256(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var texts = spec.GetProperty("texts").EnumerateArray().Select(UnitsToStr).ToList();
            var pieces = spec.GetProperty("pieces").EnumerateArray()
                .Select(p => p.EnumerateArray().Select(UnitsToStr).ToList()).ToList();
            var bytes = spec.GetProperty("bytes").EnumerateArray()
                .Select(b => b.EnumerateArray().Select(x => (object)x.GetDouble()).ToList()).ToList();

            var utf8 = texts.Select(t => (object)Sha256.Utf8(t).Select(x => (object)(double)x).ToList()).ToList();
            var hex = texts.Select(t => (object)Sha256.Sha256Hex(t)).ToList();
            var digest = new List<object>
            {
                (object)Sha256.Sha256Bytes("abc").Select(x => (object)(double)x).ToList(),
            };
            var pieceOut = new List<object>();
            foreach (var ps in pieces)
            {
                var h = Sha256.Create();
                foreach (var p in ps) h.Update(p);
                pieceOut.Add(h.Hex());
            }
            var bytesOut = bytes.Select(b => (object)Sha256.Sha256Hex(b)).ToList();
            var twiceHasher = Sha256.Create().Update("abc");
            var twice = new List<object> { twiceHasher.Hex(), twiceHasher.Hex() };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["utf8"] = utf8, ["hex"] = hex, ["digest"] = digest, ["pieces"] = pieceOut,
                ["bytes"] = bytesOut, ["twice"] = twice,
            };
            CheckStr("sha256", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("sha256 pure: " + n + " 项");
        return n;
    }

    static string UnitsToStr(JsonElement e)
    {
        var u = e.GetProperty("units");
        return new string(u.EnumerateArray().Select(x => (char)x.GetInt32()).ToArray());
    }
}
