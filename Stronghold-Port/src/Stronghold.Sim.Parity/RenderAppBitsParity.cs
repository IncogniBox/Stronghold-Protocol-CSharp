// Stronghold.Sim.Parity / RenderAppBitsParity.cs
//
// render/app/playback.js `advanceEffectClock` 与 render/app/pick.js `pieceDirOf` 的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareRenderAppBits(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var clock = new List<object>();
            foreach (var cs in spec.GetProperty("seconds").EnumerateArray())
            {
                var tag = cs.GetProperty("in");
                string which = tag.GetProperty("which").GetString();
                object seconds = which == "num" ? (object)tag.GetProperty("v").GetDouble()
                    : which == "nan" ? double.NaN
                    : which == "inf" ? double.PositiveInfinity
                    : tag.GetProperty("v").GetString();

                var calls = new List<object>();
                RenderPlayback.AdvanceEffectClock(dt => calls.Add(dt), seconds);
                clock.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(), ["calls"] = calls,
                });
            }

            var pick = new List<object>();
            foreach (var cs in spec.GetProperty("pieces").EnumerateArray())
            {
                var piece = cs.GetProperty("piece").ValueKind == JsonValueKind.Null
                    ? null : FromJson(cs.GetProperty("piece")) as Dictionary<string, object>;
                pick.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["name"] = cs.GetProperty("name").GetString(),
                    ["got"] = PieceDirs.Of(piece),
                });
            }

            var outp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["clock"] = clock, ["pick"] = pick,
            };
            CheckStr("renderappbits", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("renderappbits 对拍 " + n + " 项");
        return n;
    }
}
