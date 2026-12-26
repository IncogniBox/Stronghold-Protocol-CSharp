// Stronghold.Sim.Parity / LobbyInfoParity.cs
//
// screens/lobby.js 的关卡与难度文案对拍：MODE_TEXT / STAGE_POOL / stageLabel / stageNote / difficultyInfo。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareLobbyInfo(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var stages = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("stages").EnumerateObject())
                stages[p.Name] = FromJson(p.Value) as Dictionary<string, object>;
            var modes = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var p in spec.GetProperty("modes").EnumerateObject())
                modes[p.Name] = FromJson(p.Value) as Dictionary<string, object>;
            Func<string, Dictionary<string, object>> GetStage =
                id => id != null && stages.TryGetValue(id, out var s) ? s : null;
            Func<string, Dictionary<string, object>> GetMode =
                id => id != null && modes.TryGetValue(id, out var m) ? m : null;

            var labels = spec.GetProperty("ids").EnumerateArray()
                .Select(id => (object)LobbyInfo.StageLabel(FromJson(id), GetStage)).ToList();

            var notes = spec.GetProperty("notes").EnumerateArray()
                .Select(v => (object)LobbyInfo.StageNote(FromJson(v), id => LobbyInfo.StageLabel(id, GetStage))).ToList();

            var diffs = spec.GetProperty("diffs").EnumerateArray().Select(d =>
            {
                string mode = d[0].ValueKind == JsonValueKind.Null ? null : d[0].GetString();
                string diff = d[1].ValueKind == JsonValueKind.Null ? null : d[1].GetString();
                return (object)LobbyInfo.DifficultyInfo(mode, diff, GetMode, GetStage);
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["modeText"] = LobbyInfo.MODE_TEXT,
                ["stagePool"] = LobbyInfo.STAGE_POOL,
                ["labels"] = labels, ["notes"] = notes, ["diffs"] = diffs,
            };
            CheckStr("lobbyinfo", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("lobbyinfo 对拍 " + n + " 项");
        return n;
    }
}
