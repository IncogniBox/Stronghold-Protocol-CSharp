// Stronghold.Sim.Parity / NumberInputParity.cs
//
// public/js/ui/numberInput.js 的纯状态机对拍：syncNumberInput 之后的输入框文本，以及 inputNumber 的三态。
// 脚本顺序与 tools/dump-numberinput.mjs 一致（盒子 → 值 → force 三层嵌套）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareNumberInput(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var boxes = spec.GetProperty("boxes").EnumerateArray()
                .Select(b => (b[0].GetString(), b[1].GetBoolean(), b[2].GetBoolean())).ToList();
            var values = spec.GetProperty("values").EnumerateArray().Select(FromJson).ToList();
            var forces = spec.GetProperty("forces").EnumerateArray().Select(f => f.GetBoolean()).ToList();

            var sync = new List<object>();
            foreach (var (v, bad, focused) in boxes)
                foreach (var val in values)
                    foreach (var force in forces)
                    {
                        var el = new NumberInputBox { Value = v, BadInput = bad, Focused = focused };
                        sync.Add(NumberInput.Sync(el, val, force, out var next) ? next : el.Value);
                    }

            var input = spec.GetProperty("inputs").EnumerateArray().Select(i =>
            {
                var r = NumberInput.Input(new NumberInputBox { Value = i[0].GetString(), BadInput = i[1].GetBoolean() });
                return (object)(r.Kind == NumberInputKind.Value ? r.Number : (double?)null);
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sync"] = sync, ["input"] = input,
            };
            CheckStr("numberinput", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("number input pure: " + n + " 项");
        return n;
    }
}
