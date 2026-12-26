// Stronghold.Sim.Parity / BattleMusicParity.cs
//
// ui/battleMusic.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareBattleMusic(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var normalize = new List<object>();
            foreach (var v in spec.GetProperty("normalizeCases").EnumerateArray())
                normalize.Add(BattleMusic.Normalize(FromJson(v)));

            var axes = new List<bool>();
            foreach (var a in spec.GetProperty("axes").EnumerateArray()) axes.Add(a.GetBoolean());

            var snapshots = new List<object>();
            foreach (var saved in spec.GetProperty("saved").EnumerateArray())
                foreach (bool playing in axes)
                    foreach (bool failed in axes)
                        snapshots.Add(BattleMusic.Snapshot(FromJson(saved) as Dictionary<string, object>, playing, failed));

            var picks = new List<object>();
            foreach (var p in spec.GetProperty("picks").EnumerateArray())
                picks.Add(BattleMusic.Pick(FromJson(p)));

            var keys = new List<object>();
            foreach (var k in spec.GetProperty("keys").EnumerateArray())
                keys.Add(BattleMusic.IsBattleKey(FromJson(k)));

            var wants = new List<object>();
            foreach (bool battleNow in axes)
                foreach (bool hasSaved in axes)
                    foreach (bool failed in axes)
                        foreach (bool bgmSilent in axes)
                            foreach (bool hidden in axes)
                                foreach (bool bossMusicOn in axes)
                                    wants.Add(BattleMusic.Want(battleNow, hasSaved, failed, bgmSilent, hidden, bossMusicOn));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["normalize"] = normalize, ["snapshots"] = snapshots, ["picks"] = picks,
                ["keys"] = keys, ["wants"] = wants,
            };
            CheckStr("battlemusic", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("battlemusic 对拍 " + n + " 项");
        return n;
    }
}
