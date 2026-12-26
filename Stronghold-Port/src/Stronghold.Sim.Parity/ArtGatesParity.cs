// Stronghold.Sim.Parity / ArtGatesParity.cs
//
// 三处美术就绪门的对拍：bossPlates（主美术 / 全尺寸纹章）、downedPlate（地图）、protocolBoot（开战前）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareArtGates(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["bossArt"] = BossPlates.PLATE_ART.Cast<object>().ToList(),
                ["bootArt"] = ProtocolBoot.BOOT_ART.Cast<object>().ToList(),
                ["mapKey"] = DownedPlate.MAP_ART,
                ["hdCrests"] = BossPlates.HD_CRESTS,
                ["boss"] = RunPasses(spec.GetProperty("bossPasses"), spec.GetProperty("bossAssets"), BossPlates.PLATE_ART),
                ["bossMissing"] = Flatten(RunPasses(spec.GetProperty("bossPasses"), spec.GetProperty("bossMissingAssets"), BossPlates.PLATE_ART)),
                ["downed"] = RunPasses(spec.GetProperty("downedPasses"), spec.GetProperty("downedAssets"),
                    new List<string> { DownedPlate.MAP_ART }),
                ["downedMissing"] = RunSingle(spec.GetProperty("downedNoneAssets"), DownedPlate.MAP_ART, true, new List<string>()),
                ["boot"] = RunPasses(spec.GetProperty("bootPasses"), spec.GetProperty("bootAssets"), ProtocolBoot.BOOT_ART),
                ["bootMissing"] = RunSingle(spec.GetProperty("bootMissingAssets"), null, true, new List<string>(), ProtocolBoot.BOOT_ART),
                ["hd"] = RunHd(spec.GetProperty("hdFull"), spec.GetProperty("hdMissing")),
            };
            CheckStr("artgates", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("artgates 对拍 " + n + " 项");
        return n;
    }

    static List<object> Flatten(List<object> nested)
    {
        var outp = new List<object>();
        foreach (var seq in nested)
            if (seq is List<object> list) outp.AddRange(list);
        return outp;
    }

    static List<object> RunPasses(JsonElement passes, JsonElement assetsEl, List<string> keys)
    {
        object assets = FromJson(assetsEl);
        var urls = keys.Select(k => AssetUrls.UiUrl(assets, k)).ToList();
        var outp = new List<object>();
        foreach (var p in passes.EnumerateArray())
        {
            var gate = new ArtPreloadGate();
            bool started = gate.Preload(urls, p.GetProperty("hasImage").GetBoolean());
            var seq = new List<object> { gate.Ready };
            int fired = 0;
            foreach (var ev in p.GetProperty("events").EnumerateArray())
            {
                if (!started || fired >= urls.Count) break; // 没有图片可发这个事件：JS 的循环直接结束
                if (ev.GetString() == "load") gate.Loaded();
                else gate.Failed();
                seq.Add(gate.Ready);
                fired++;
            }
            outp.Add(seq);
        }
        return outp;
    }

    static List<object> RunSingle(JsonElement assetsEl, string key, bool hasImage, List<string> events,
        List<string> keys = null)
    {
        object assets = FromJson(assetsEl);
        var list = keys ?? new List<string> { key };
        var urls = list.Select(k => AssetUrls.UiUrl(assets, k)).ToList();
        var gate = new ArtPreloadGate();
        gate.Preload(urls, hasImage);
        var seq = new List<object> { gate.Ready };
        foreach (var ev in events)
        {
            if (ev == "load") gate.Loaded();
            else gate.Failed();
            seq.Add(gate.Ready);
        }
        return seq;
    }

    static List<object> RunHd(JsonElement fullMap, JsonElement missingMap)
    {
        List<object> seqOf(JsonElement map, bool loadBoth)
        {
            var names = BossPlates.HD_CRESTS.Values.Cast<string>().ToList();
            var urls = names.Select(n => map.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() : null).ToList();
            var gate = new ArtPreloadGate();
            gate.Preload(urls, true, true);
            var seq = new List<object> { gate.Ready };
            if (loadBoth)
            {
                gate.Loaded();
                seq.Add(gate.Ready);
                gate.Loaded();
                seq.Add(gate.Ready);
            }
            else seq.Add(gate.Ready);
            return seq;
        }
        return new List<object> { seqOf(fullMap, true), seqOf(missingMap, false) };
    }
}
