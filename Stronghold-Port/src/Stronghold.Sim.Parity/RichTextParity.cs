// Stronghold.Sim.Parity / RichTextParity.cs
//
// public/js/ui/richText.js（富文本解析 / 占位符 / 装备与盟约文本）的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiRichText(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var texts = spec.GetProperty("texts").EnumerateArray().Select(FromJson).ToList();
            var cls = spec.GetProperty("cls").EnumerateArray().ToList();
            var place = spec.GetProperty("place").EnumerateArray().ToList();
            var fill = spec.GetProperty("fill").EnumerateArray().ToList();
            var bonds = spec.GetProperty("bonds").EnumerateArray().Select(FromJson).ToList();

            var className = cls.Select(x => (object)RichText.RtClassName(
                x[0].ValueKind == JsonValueKind.Null ? null : x[0].GetString(), x[1].GetBoolean())).ToList();
            var placeholder = place.Select(x => (object)RichText.FormatPlaceholder(FromJson(x[0]), FromJson(x[1]))).ToList();
            var fillOut = fill.Select(x => (object)RichText.FillPlaceholders(
                FromJson(x[0]),
                FromJson(x[1]) as List<object>,
                x.GetArrayLength() > 2 ? FromJson(x[2]) as List<object> : null)).ToList();

            var b2 = bonds[2]; var b3 = bonds[3]; var b4 = bonds[4];
            var bondEffect = new List<object>
            {
                new List<object> { RichText.FormatBondEffect(b2, 0.0), RichText.FormatBondEffect(b2, 10.0), RichText.FormatBondEffect(b2, 200.0) },
                new List<object> { RichText.FormatBondEffect(b3, 0.0), RichText.FormatBondEffect(b3, 10.0), RichText.FormatBondEffect(b3, 100.0) },
                new List<object> { RichText.FormatBondEffect(b4, 0.0), RichText.FormatBondEffect(b4, 49.0), RichText.FormatBondEffect(b4, 100.0) },
                new List<object> { RichText.FormatBondEffect(b4, -5.0), RichText.FormatBondEffect(b4, "5") },
                RichText.FormatBondEffect(bonds[5], 3.0), RichText.FormatBondEffect(bonds[6], 3.0),
                RichText.FormatBondEffect(bonds[7], 1.0), RichText.FormatBondEffect(bonds[8], 100.0),
                RichText.FormatBondEffect(bonds[9], 4.0), RichText.FormatBondEffect(null, 1.0),
                RichText.FormatBondEffect(new Dictionary<string, object>(StringComparer.Ordinal), 1.0),
            };

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["className"] = className,
                ["parsed"] = texts.Select(t => (object)RichText.ParseRichText(t)).ToList(),
                ["plain"] = texts.Select(t => (object)RichText.RichTextPlain(t)).ToList(),
                ["placeholder"] = placeholder,
                ["fill"] = fillOut,
                ["bondEffect"] = bondEffect,
            };
            CheckStr("uirichtext", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui richtext pure: " + n + " 项");
        return n;
    }
}
