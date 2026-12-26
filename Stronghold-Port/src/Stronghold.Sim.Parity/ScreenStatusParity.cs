// Stronghold.Sim.Parity / ScreenStatusParity.cs
//
// ui/assetDownload.js 与 ui/resumeMatch.js 的显示 / 流程判定对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareScreenStatus(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var states = new List<object>();
            foreach (var s in spec.GetProperty("states").EnumerateArray()) states.Add(FromJson(s));

            var busy = new List<object>();
            var status = new List<object>();
            var label = new List<object>();
            var action = new List<object>();
            var counts = new List<object>();
            foreach (var state in states)
            {
                busy.Add(AssetDownloadView.Busy(state));
                status.Add(AssetDownloadView.Status(state));
                label.Add(AssetDownloadView.Label(state));
                action.Add(AssetDownloadView.ActionLabel(state));
                counts.Add(AssetDownloadView.Counts(state));
            }

            var visible = new List<object>();
            foreach (var items in spec.GetProperty("items").EnumerateArray()) visible.Add(ResumeMatch.Visible(FromJson(items)));

            var canClose = new List<object>();
            foreach (var flag in spec.GetProperty("closeFlags").EnumerateArray()) canClose.Add(ResumeMatch.CanClose(flag.GetBoolean()));

            var steps = new List<object>();
            foreach (var item in spec.GetProperty("steps").EnumerateArray()) steps.Add(ResumeMatch.ResumeSteps(FromJson(item)));

            var labels = new List<object>();
            foreach (var item in spec.GetProperty("labels").EnumerateArray()) labels.Add(ResumeMatch.RowLabel(FromJson(item)));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["busy"] = busy, ["status"] = status, ["label"] = label, ["action"] = action,
                ["counts"] = counts, ["visible"] = visible, ["canClose"] = canClose,
                ["steps"] = steps, ["labels"] = labels, ["failText"] = ResumeMatch.FAIL_TEXT,
            };
            CheckStr("screenstatus", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("screenstatus 对拍 " + n + " 项");
        return n;
    }
}
