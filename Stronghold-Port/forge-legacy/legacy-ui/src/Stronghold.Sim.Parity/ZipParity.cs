// Stronghold.Sim.Parity / ZipParity.cs
//
// shared/zip.js 的对拍：写侧整份归档的字节（deflate 由 dump 注入 zlib 的输出）、读侧的接受与拒绝、
// 名字解码的三条路。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static string HexOf(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();

    static byte[] BytesOf(string hex) => hex.Length == 0 ? Array.Empty<byte>() : Convert.FromHexString(hex);

    static int CompareZip(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var deflated = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("deflated").EnumerateObject())
                deflated[p.Name] = BytesOf(p.Value.GetString());
            Func<byte[], byte[]> deflate = raw =>
            {
                if (!deflated.TryGetValue(HexOf(raw), out var d)) throw new InvalidOperationException("no injected deflate for " + HexOf(raw));
                return d;
            };

            var writes = new List<object>();
            foreach (var entriesEl in spec.GetProperty("writeEntries").EnumerateArray())
            {
                var entries = new List<object>();
                foreach (var e in entriesEl.EnumerateArray())
                {
                    entries.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["name"] = e.GetProperty("name").GetString(),
                        ["data"] = BytesOf(e.GetProperty("data").GetString()),
                    });
                }
                writes.Add(HexOf(Zip.ZipWrite(entries, deflate)));
            }

            var reads = new List<object>();
            foreach (var rc in spec.GetProperty("readCases").EnumerateArray())
            {
                byte[] buf = BytesOf(rc.GetProperty("hex").GetString());
                Dictionary<string, object> limits = null;
                if (rc.TryGetProperty("limits", out var lim))
                {
                    limits = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var p in lim.EnumerateObject()) limits[p.Name] = p.Value.GetDouble();
                }
                var r = Zip.ZipRead(buf, limits);
                if (!(r["ok"] is bool ok && ok))
                {
                    reads.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = false, ["error"] = r["error"] });
                    continue;
                }
                var names = new List<object>();
                var data = new List<object>();
                foreach (var e in (List<object>)r["entries"])
                {
                    var ed = (Dictionary<string, object>)e;
                    names.Add(ed["name"]);
                    data.Add(HexOf((byte[])ed["data"]));
                }
                reads.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = true, ["names"] = names, ["data"] = data, ["skippedDirs"] = r["skippedDirs"],
                });
            }

            var namesOut = new List<object>();
            foreach (var nc in spec.GetProperty("nameCases").EnumerateArray())
            {
                var r = Zip.DecodeEntryName(
                    BytesOf(nc.GetProperty("name").GetString()),
                    BytesOf(nc.GetProperty("extra").GetString()),
                    nc.GetProperty("flags").GetInt32());
                namesOut.Add(r["ok"] is bool ok && ok
                    ? new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = true, ["name"] = r["name"] }
                    : new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = false });
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["writes"] = writes, ["reads"] = reads, ["names"] = namesOut,
            };
            CheckStr("zip", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("zip 对拍 " + n + " 项");
        return n;
    }
}
