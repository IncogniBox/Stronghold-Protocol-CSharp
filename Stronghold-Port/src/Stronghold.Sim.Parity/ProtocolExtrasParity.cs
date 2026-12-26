// Stronghold.Sim.Parity / ProtocolExtrasParity.cs
//
// 0.4 shared/protocol.js 剩余纯判据的对拍（第 711 批按 0.4 导出面收窄）：
// b.result、皮肤、潜能可编辑面、单位详情卡。0.4 已删：聊天 / 快捷短语 / 包消息 / 外观头像 / DEV_ACTIONS。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object PeSet(HashSet<string> set)
        => KitShared.M("__set", set.OrderBy(x => x, StringComparer.Ordinal).Select(x => (object)x).ToList());

    static string PeRegexSource(System.Text.RegularExpressions.Regex re)
    {
        var src = re.ToString();
        var sb = new System.Text.StringBuilder();
        bool cls = false;
        for (int i = 0; i < src.Length; i++)
        {
            char ch = src[i];
            if (ch == '\\') { sb.Append(ch); if (i + 1 < src.Length) sb.Append(src[++i]); continue; }
            if (ch == '[') cls = true;
            else if (ch == ']') cls = false;
            if (ch == '/' && !cls) sb.Append("\\/");
            else sb.Append(ch);
        }
        return sb.ToString() + "/";
    }

    static int CompareProtocolExtras(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var check = doc.RootElement.GetProperty("checks")[0];
        var spec = check.GetProperty("spec");
        var outs = check.GetProperty("outs");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["RESULT_LIMITS"] = ProtocolExtras.RESULT_LIMITS,
            ["SKIN_LIMITS"] = ProtocolExtras.SKIN_LIMITS,
            ["CHAR_ID"] = KitShared.M("__re", PeRegexSource(ProtocolExtras.CHAR_ID_RE)),
        };
        CheckStr("protocolextras.constants", Canon(constants), outs.GetProperty("constants").GetString());
        n++;

        var results = new List<object>();
        foreach (var c in spec.GetProperty("results").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            results.Add(KitShared.M("v", v, "out", ProtocolExtras.IsBattleResult(v)));
        }
        CheckStr("protocolextras.results", Canon(results), outs.GetProperty("results").GetString());
        n++;

        var skinIds = new List<object>();
        foreach (var c in spec.GetProperty("skinIds").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            skinIds.Add(KitShared.M("v", v, "out", ProtocolExtras.IsSkinId(v)));
        }
        CheckStr("protocolextras.skinIds", Canon(skinIds), outs.GetProperty("skinIds").GetString());
        n++;

        var charIds = new List<object>();
        foreach (var c in spec.GetProperty("charIds").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            charIds.Add(KitShared.M("v", v, "out", ProtocolExtras.IsCharId(v)));
        }
        CheckStr("protocolextras.charIds", Canon(charIds), outs.GetProperty("charIds").GetString());
        n++;

        var skinSel = new List<object>();
        foreach (var c in spec.GetProperty("skinSel").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            skinSel.Add(KitShared.M("v", v, "out", ProtocolExtras.IsSkinSelection(v)));
        }
        CheckStr("protocolextras.skinSel", Canon(skinSel), outs.GetProperty("skinSel").GetString());
        n++;

        var checkSkin = new List<object>();
        foreach (var c in spec.GetProperty("checkSkin").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            checkSkin.Add(KitShared.M("v", v, "hasOperator", c.GetProperty("hasOperator").GetString(),
                "out", ScenarioRun(() => ProtocolExtras.CheckSkinSelection(v, id => id == "char_1_a"))));
        }
        CheckStr("protocolextras.checkSkin", Canon(checkSkin), outs.GetProperty("checkSkin").GetString());
        n++;

        var operatorIds = new List<object>();
        foreach (var c in spec.GetProperty("operatorIds").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            operatorIds.Add(KitShared.M("v", v, "out", PeSet(ProtocolExtras.OperatorCharIds(v))));
        }
        CheckStr("protocolextras.operatorIds", Canon(operatorIds), outs.GetProperty("operatorIds").GetString());
        n++;

        var cultivation = new List<object>();
        foreach (var c in spec.GetProperty("cultivation").EnumerateArray())
        {
            var v = FromJson(c.GetProperty("v"));
            var chess = v is Dictionary<string, object> vd ? Json.Get(vd, "chess") : null;
            var backups = v is Dictionary<string, object> vd2 ? Json.Get(vd2, "backups") : null;
            cultivation.Add(KitShared.M("v", v, "out", PeSet(ProtocolExtras.CultivationCharIds(chess, backups))));
        }
        CheckStr("protocolextras.cultivation", Canon(cultivation), outs.GetProperty("cultivation").GetString());
        n++;

        var potentialChanges = new List<object>();
        foreach (var c in spec.GetProperty("potentialChanges").EnumerateArray())
        {
            var id = FromJson(c.GetProperty("id"));
            var data = FromJson(c.GetProperty("data"));
            potentialChanges.Add(KitShared.M("id", id, "data", data, "out", ProtocolExtras.CharPotentialChanges(data, id)));
        }
        CheckStr("protocolextras.potentialChanges", Canon(potentialChanges), outs.GetProperty("potentialChanges").GetString());
        n++;

        var unitStats = new List<object>();
        foreach (var c in spec.GetProperty("unitStats").EnumerateArray())
        {
            var u = FromJson(c.GetProperty("u"));
            unitStats.Add(KitShared.M("u", u, "s", FromJson(c.GetProperty("s")),
                "out", ProtocolExtras.UnitStatsEntry(u, FromJson(c.GetProperty("s")))));
        }
        CheckStr("protocolextras.unitStats", Canon(unitStats), outs.GetProperty("unitStats").GetString());
        n++;

        var unitStatsS = new List<object>();
        foreach (var c in spec.GetProperty("unitStatsS").EnumerateArray())
        {
            var u = FromJson(c.GetProperty("u"));
            var s = FromJson(c.GetProperty("s"));
            unitStatsS.Add(KitShared.M("u", u, "s", s, "out", ProtocolExtras.UnitStatsEntry(u, s)));
        }
        CheckStr("protocolextras.unitStatsS", Canon(unitStatsS), outs.GetProperty("unitStatsS").GetString());
        n++;

        Console.WriteLine("protocolExtras 对拍 " + n + " 组");
        return n;
    }
}
