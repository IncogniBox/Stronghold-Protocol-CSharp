// Stronghold.Sim.Parity / UiParity.cs
//
// shared/plugins/ui.js 第一面的对拍：常量 / 意图 / 消息校验 / 限流 / 存储 / 槽位 / 高度 / 通知 / 宿主消息。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUi(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["UI_SLOTS"] = Ui.UI_SLOTS,
            ["UI_API"] = Ui.UI_API,
            ["UI_FRAME_CSP"] = Ui.UI_FRAME_CSP,
            ["UI_LIMITS"] = Ui.UI_LIMITS,
            ["UI_ERRORS"] = Ui.UI_ERRORS,
            ["UI_PLUGIN_MESSAGES"] = Ui.UI_PLUGIN_MESSAGES,
            ["UI_HOST_MESSAGES"] = Ui.UI_HOST_MESSAGES,
        };
        CheckStr("ui.constants", Canon(constants), spec.GetProperty("constants").GetString());
        n++;

        foreach (var c in spec.GetProperty("intentTypes").EnumerateArray())
        {
            CheckStr("ui.isIntentType", Canon(Ui.IsIntentType(FromJson(c.GetProperty("value")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("intents").EnumerateArray())
        {
            CheckStr("ui.isMatchIntent", Canon(Ui.IsMatchIntent(FromJson(c.GetProperty("value")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("pluginMsgs").EnumerateArray())
        {
            CheckStr("ui.validatePluginMessage", Canon(Ui.ValidatePluginMessage(FromJson(c.GetProperty("raw")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("rates").EnumerateArray())
        {
            double clock = 0;
            var limiter = Ui.CreateRateLimiter(c.GetProperty("rate").GetDouble(), c.GetProperty("burst").GetDouble(),
                () => clock);
            var outp = new List<object>();
            foreach (var o in c.GetProperty("ops").EnumerateArray())
            {
                var id = o.GetProperty("id").GetString();
                if (o.GetProperty("op").GetString() == "reset")
                {
                    limiter.Reset(id);
                    outp.Add(null);
                }
                else
                {
                    clock = o.GetProperty("now").GetDouble();
                    outp.Add(limiter.Allow(id));
                }
            }
            CheckStr("ui.rate", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("noticeRates").EnumerateArray())
        {
            double clock = 0;
            var limiter = Ui.CreateNoticeLimiter(c.GetProperty("intervalMs").GetDouble(), () => clock);
            var outp = new List<object>();
            foreach (var o in c.GetProperty("ops").EnumerateArray())
            {
                var id = o.GetProperty("id").GetString();
                if (o.GetProperty("op").GetString() == "reset")
                {
                    limiter.Reset(id);
                    outp.Add(null);
                }
                else
                {
                    clock = o.GetProperty("now").GetDouble();
                    outp.Add(limiter.Allow(id, o.GetProperty("text").GetString()));
                }
            }
            CheckStr("ui.noticeRate", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("keys").EnumerateArray())
        {
            CheckStr("ui.storageKeyOk", Canon(Ui.StorageKeyOk(FromJson(c.GetProperty("key")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("nsKeys").EnumerateArray())
        {
            CheckStr("ui.namespacedStorageKey",
                Canon(Ui.NamespacedStorageKey(FromJson(c.GetProperty("id")), FromJson(c.GetProperty("key")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("storages").EnumerateArray())
        {
            var entries = (Dictionary<string, object>)FromJson(c.GetProperty("entries"));
            var got = Ui.CheckStorageWrite(entries, c.GetProperty("key").GetString(), FromJson(c.GetProperty("value")));
            CheckStr("ui.checkStorageWrite", Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("slots").EnumerateArray())
        {
            var table = Ui.CreateSlotTable();
            var outp = new List<object>();
            foreach (var o in c.GetProperty("script").EnumerateArray())
            {
                var op = o.GetProperty("op").GetString();
                if (op == "request")
                {
                    var allowed = FromJson(o.GetProperty("allowed")) as List<object>;
                    outp.Add(table.Request(o.GetProperty("id").GetString(), FromJson(o.GetProperty("slot")), allowed));
                }
                else if (op == "release")
                {
                    table.Release(o.GetProperty("id").GetString());
                    outp.Add(null);
                }
                else if (op == "slotOf") outp.Add(table.SlotOf(o.GetProperty("id").GetString()));
                else outp.Add(table.Holder(o.GetProperty("slot").GetString()));
            }
            CheckStr("ui.slotTable", Canon(outp), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("heights").EnumerateArray())
        {
            CheckStr("ui.clampHeight", Canon(Ui.ClampHeight(FromJson(c.GetProperty("n")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("notices").EnumerateArray())
        {
            CheckStr("ui.clampNotice", Canon(Ui.ClampNotice(FromJson(c.GetProperty("v")))),
                c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in spec.GetProperty("hostMsgs").EnumerateArray())
        {
            CheckStr("ui.validateHostMessage", Canon(Ui.ValidateHostMessage(FromJson(c.GetProperty("raw")))),
                c.GetProperty("out").GetString());
            n++;
        }

        Console.WriteLine("ui pure: " + n + " 项");
        return n;
    }
}
