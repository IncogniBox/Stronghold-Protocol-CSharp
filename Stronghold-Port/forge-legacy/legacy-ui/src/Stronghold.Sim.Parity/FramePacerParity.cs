// Stronghold.Sim.Parity / FramePacerParity.cs
//
// public/js/render/framePacer.js 的对拍：给定同一组回调时间戳，比较每一步「是否出画面」与帧间隔（含 null）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareFramePacer(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            double fps = spec.GetProperty("fps").GetDouble();
            var ts = spec.GetProperty("ts").EnumerateArray().Select(x => x.GetDouble()).ToList();
            var fp = new FramePacer(fps);
            var got = new List<object>();
            foreach (double t in ts)
            {
                double? dt = fp.Frame(t);
                got.Add(dt.HasValue ? (object)dt.Value : null);
            }
            CheckStr("framepacer " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("frame pacer: " + n + " 项");
    }
}
