// Stronghold.Sim.Parity / ShopBarParity.cs
//
// public/js/ui/shopBar.js 的纯助手对拍：mergeHint / slotFrozen / armKey / armedSlotOf。
// 脚本顺序与 tools/dump-shopbar.mjs 一致（privs 外层、ids 内层）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareShopBar(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            object GetChess(object id) => id != null && chess.TryGetValue(DataUtils.JsString(id), out var v) ? v : null;

            var privs = spec.GetProperty("privs").EnumerateArray()
                .Select(p => p.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(p)).ToList();
            var ids = spec.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).ToList();
            var hint = new List<object>();
            // 0.4.1：dump 调 mergeHint 不带 getChess（默认 () => null），C# 侧同样不注入。
            foreach (var p in privs) foreach (var id in ids) hint.Add(ShopBar.MergeHint(p, id));

            var frozen = spec.GetProperty("frozen").EnumerateArray().Select(pair =>
            {
                var slot = pair[0].ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)FromJson(pair[0]);
                bool toggle = pair.GetArrayLength() > 1 && pair[1].ValueKind == JsonValueKind.True;
                return (object)ShopBar.SlotFrozen(slot, toggle);
            }).ToList();

            var arm = spec.GetProperty("arm").EnumerateArray().Select(pair =>
            {
                var k = (List<object>)FromJson(pair);
                var slot = k[2] as Dictionary<string, object>;
                return (object)ShopBar.ArmKey(k[0], k[1], slot);
            }).ToList();

            var slots = (List<object>)FromJson(spec.GetProperty("slots"));
            var rewards = (List<object>)FromJson(spec.GetProperty("rewards"));
            var armed = spec.GetProperty("keys").EnumerateArray()
                .Select(k => (object)ShopBar.ArmedSlotOf(FromJson(k), slots, rewards)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["hint"] = hint, ["frozen"] = frozen, ["arm"] = arm, ["armed"] = armed,
            };
            CheckStr("shopbar", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("shop bar pure: " + n + " 项");
        return n;
    }
}
