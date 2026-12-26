// Stronghold.Sim.Parity / MatchMetaPackParity.cs
//
// server/match/effectsMeta.js 的注册表核心 + server/match/metaPack.js 的声明门 / 受限注册表 / 装配对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object MetaErr(Exception e)
    {
        string name = e is MetaTypeError ? "TypeError" : e.GetType().Name;
        string code = e is MetaRefused mr ? mr.Code : null;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["name"] = name, ["code"] = code, ["message"] = e.Message,
        };
    }

    static Dictionary<string, object> MetaHandler(params string[] hookNames)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var n in hookNames) d[n] = new Action(() => { });
        return d;
    }

    static void CompareMatchMetaPack(string path, string root)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        static List<object> L(IEnumerable<object> xs) => xs.ToList();
        static List<object> Sorted(IEnumerable<string> xs) => xs.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();

        Put("constants", new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["HOOKS"] = L(MatchMetaRegistry.HOOKS.Cast<object>()),
            ["GARRISON_HOOK"] = MatchMetaRegistry.GARRISON_HOOK.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
            ["MAX_DEPTH"] = (double)MatchMetaRegistry.MAX_DEPTH,
        });

        // ---- MetaRegistry -------------------------------------------------------------------------------------------
        var reg = new MatchMetaRegistry();
        reg.Register("bond:b1", MetaHandler("onRoundStart"));
        reg.Register("item:chess_item_1_03_e_a", MetaHandler("run"));
        reg.Register("garrison:SERVER_GAIN", MetaHandler("onGain", "bogus", "garrisonHooks"));
        reg.Band("band_x", MetaHandler("onBuy"));
        reg.Bond("b2", MetaHandler("onSold"));
        reg.Item("chess_item_2_01_e_b", MetaHandler("onEquip"));
        reg.Choice("choice_x", MetaHandler("onChoicePick"));
        reg.Effect("eff_x", MetaHandler("onLayers"));
        reg.Global("glob_x", MetaHandler("onIncome"));
        var keysInitial = Sorted(reg.Keys());
        var hasList = L(new object[] { reg.Has("bond:b1"), reg.Has("bond:none"), reg.Get("bond:none") });
        var warningList = L(reg.warnings.Cast<object>());
        var globalKeys = L(reg.Globals().Select(x => (object)((List<object>)x)[0]));
        var unregisterResult = reg.Unregister("bond:b1");
        int afterUnregister = reg.Keys().Count;
        var errors = new List<object>();
        try { reg.Register("bogus:key", MetaHandler("run")); } catch (Exception e) { errors.Add(MetaErr(e)); }
        try
        {
            reg.Register("bond:b3", MetaHandler("run"));
            reg.Register("bond:b4", 7);
        }
        catch (Exception e) { errors.Add(MetaErr(e)); }
        try { reg.Register(null, MetaHandler("run")); } catch (Exception e) { errors.Add(MetaErr(e)); }
        Put("registry", new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["keys"] = keysInitial,
            ["has"] = hasList,
            ["warnings"] = warningList,
            ["globals"] = globalKeys,
            ["unregister"] = L(new object[] { unregisterResult, (double)afterUnregister }),
            ["errors"] = errors,
        });

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchmetapack." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchmetapack." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchmetapack 对拍 " + n + " 项");
    }
}
