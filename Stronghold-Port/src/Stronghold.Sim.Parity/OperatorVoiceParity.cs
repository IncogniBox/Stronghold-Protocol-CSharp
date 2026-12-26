// Stronghold.Sim.Parity / OperatorVoiceParity.cs
//
// public/js/ui/operatorVoice.js 的 operatorVoiceOptions 对拍：manifests × chars × saved 三层。
// 语言表 / picks / trees 由 spec 注入（voicePrefs.js 不在快照里）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareOperatorVoice(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var langs = spec.GetProperty("voiceLangs").EnumerateArray().Select(x => x.GetString()).ToList();
            // 0.4 的语言名是模块常量（VOICE_LANG_NAMES），不再由 spec 注入。
            var nameMap = OperatorVoice.VOICE_LANG_NAMES;
            var picks = (List<object>)FromJson(spec.GetProperty("picks"));
            var treesJ = (Dictionary<string, object>)FromJson(spec.GetProperty("trees"));
            var trees = treesJ.ToDictionary(kv => kv.Key, kv => kv.Value as string);
            var chars = spec.GetProperty("chars").EnumerateArray().Select(x => x.GetString()).ToList();
            var saved = spec.GetProperty("saved").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? null : x.GetString()).ToList();

            var outs = new List<object>();
            foreach (var m in spec.GetProperty("manifests").EnumerateArray())
            {
                object manifest = m.ValueKind == JsonValueKind.Null ? null : FromJson(m);
                foreach (var ch in chars) foreach (var s in saved)
                    outs.Add(OperatorVoice.Options(manifest, ch, s, langs, nameMap, picks, trees).Cast<object>().ToList());
            }

            var res = new Dictionary<string, object>(StringComparer.Ordinal) { ["outs"] = outs };
            CheckStr("operatorvoice", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("operator voice pure: " + n + " 项");
        return n;
    }
}
