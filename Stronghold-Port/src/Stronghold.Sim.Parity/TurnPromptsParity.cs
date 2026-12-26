// Stronghold.Sim.Parity / TurnPromptsParity.cs
//
// ui/turnBanner.js + ui/turnPopup.js 的纯逻辑对拍：两条提示的时长、弹窗美术清单、美术就绪门的三态与各步结果。
// 0.4 的 ui/transitions.js 只剩 useRise 的默认参数（LEAVE_MS / usePresence 已删），不再对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareTurnPrompts(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var s = c.GetProperty("spec");
            Check("turnprompts.TURN_BANNER_MS", TurnPrompts.TURN_BANNER_MS, s.GetProperty("turnBannerMs").GetDouble());
            Check("turnprompts.TURN_POPUP_MS", TurnPrompts.TURN_POPUP_MS, s.GetProperty("turnPopupMs").GetDouble());
            CheckStr("turnprompts.art", Canon(TurnPrompts.TURN_POPUP_ART.Cast<object>().ToList()),
                Canon(FromJson(s.GetProperty("art"))));
            n += 3;

            var results = new List<object>();
            foreach (var cs in s.GetProperty("cases").EnumerateArray())
            {
                var gate = new TurnPopupArtGate();
                object assets = cs.GetProperty("assets").ValueKind == JsonValueKind.Null
                    ? null : FromJson(cs.GetProperty("assets"));
                var outs = new List<object>();
                foreach (var p in cs.GetProperty("passes").EnumerateArray())
                {
                    bool hasImage = p.GetProperty("hasImage").GetBoolean();
                    var urls = TurnPrompts.TURN_POPUP_ART
                        .Select(k => AssetUrls.UiUrl(assets, k)).ToList();
                    gate.Preload(urls, hasImage);
                    outs.Add(gate.Ready);
                    foreach (var ev in p.GetProperty("events").EnumerateArray())
                    {
                        if (ev.GetString() == "load") gate.Loaded();
                        else gate.Failed();
                        outs.Add(gate.Ready);
                    }
                }
                results.Add(outs);
            }
            CheckStr("turnprompts.cases", Canon(results), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("turnprompts 对拍 " + n + " 项");
        return n;
    }
}
