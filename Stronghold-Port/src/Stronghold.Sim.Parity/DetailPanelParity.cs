// Stronghold.Sim.Parity / DetailPanelParity.cs
//
// public/js/ui/detailPanel.js 的纯逻辑对拍（攻击范围小地图 / 实时数值对照 / 特性文本 / 天赋列表），
// 外加 ui/loadoutStats.js 的 statsPreview。脚本顺序与 tools/dump-ui-detailpanel.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareDetailPanel(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            Func<object, object> getChess = id => id is string s && chess.TryGetValue(s, out var v) ? v : null;
            Dictionary<string, object> ChessOf(string id) => id == null ? null : chess[id] as Dictionary<string, object>;

            var rangeFit = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cols"] = DetailPanel.RANGE_FIT_COLS, ["rows"] = DetailPanel.RANGE_FIT_ROWS,
            };
            var styles = spec.GetProperty("boxes").EnumerateArray()
                .Select(b => (object)DetailPanel.RangeGridStyle((Dictionary<string, object>)FromJson(b))).ToList();

            var grid = spec.GetProperty("gridCases").EnumerateArray().Select(g =>
            {
                object L(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : FromJson(e);
                return (object)DetailPanel.CardRangeGrid(L(g[0]), L(g[1]) as Dictionary<string, object>,
                    L(g[2]) as Dictionary<string, object>);
            }).ToList();

            var tone = spec.GetProperty("toneCases").EnumerateArray().Select(t =>
                (object)DetailPanel.StatTone(t[0].ValueKind == JsonValueKind.Null ? null : t[0].GetString(),
                    FromJson(t[1]), FromJson(t[2]))).ToList();

            var live = spec.GetProperty("liveCases").EnumerateArray().Select(l =>
            {
                var liveEntry = l[0].ValueKind == JsonValueKind.Null ? null : FromJson(l[0]);
                string key = l[1].ValueKind == JsonValueKind.Null ? null : l[1].GetString();
                object fallback = FromJson(l[2]);
                Func<object, string> fmt = null;
                if (l[3].ValueKind == JsonValueKind.String && l[3].GetString() == "hash")
                    fmt = v => "#" + GameLogicShared.JsNum(v is double d ? d : 0);
                return (object)DetailPanel.LiveStat(liveEntry, key, fallback, fmt);
            }).ToList();

            var trait = spec.GetProperty("traitCases").EnumerateArray().Select(t =>
                (object)DetailPanel.TraitText(
                    t[0].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(t[0]),
                    t[1].ValueKind == JsonValueKind.True,
                    t[2].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(t[2]))).ToList();

            var talents = spec.GetProperty("talentCases").EnumerateArray().Select(t =>
                (object)DetailPanel.ChessTalents(t.ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(t))).ToList();

            var preview = spec.GetProperty("previewCases").EnumerateArray().Select(p =>
            {
                string b = p.GetProperty("base").ValueKind == JsonValueKind.Null ? null : p.GetProperty("base").GetString();
                string g = p.GetProperty("golden").ValueKind == JsonValueKind.Null ? null : p.GetProperty("golden").GetString();
                var entries = p.GetProperty("entries").ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(p.GetProperty("entries"));
                object ops = p.GetProperty("ops").ValueKind == JsonValueKind.Null ? null : FromJson(p.GetProperty("ops"));
                return (object)LoadoutStats.StatsPreview(ChessOf(b), ChessOf(g), entries,
                    p.GetProperty("level").GetString(), getChess, ops);
            }).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["rangeFit"] = rangeFit, ["styles"] = styles, ["grid"] = grid, ["tone"] = tone,
                ["live"] = live, ["trait"] = trait, ["talents"] = talents, ["preview"] = preview,
            };
            CheckStr("uidetailpanel", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui detail panel pure: " + n + " 项");
        return n;
    }
}
