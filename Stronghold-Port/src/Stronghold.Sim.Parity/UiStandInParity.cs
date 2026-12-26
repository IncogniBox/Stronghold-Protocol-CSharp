// Stronghold.Sim.Parity / UiStandInParity.cs
//
// public/js/ui/gameLogic/standIn.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiStandIn(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            var privs = FromJson(spec.GetProperty("privs")) as List<object>;
            var backups = FromJson(spec.GetProperty("backups")) as Dictionary<string, object>;
            Func<object, object> getChess = id => id is string s && chess.TryGetValue(s, out var v) ? v : null;
            Dictionary<string, object> ChessOf(string id) => id == null ? null : chess[id] as Dictionary<string, object>;

            Dictionary<string, object> PrivOf(JsonElement el)
            {
                if (el.ValueKind == JsonValueKind.Null) return null;
                if (el.ValueKind == JsonValueKind.Number) return privs[(int)el.GetDouble()] as Dictionary<string, object>;
                return FromJson(el) as Dictionary<string, object>;
            }

            var idsOut = new List<object>();
            foreach (var p in spec.GetProperty("privs").EnumerateArray())
                idsOut.Add(UiStandIn.StandInIds(FromJson(p) as Dictionary<string, object>)
                    .Select(x => (object)x).ToList());

            var fieldsOut = new List<object>();
            foreach (var f in spec.GetProperty("fields").EnumerateArray())
            {
                var priv = FromJson(f.GetProperty("priv")) as Dictionary<string, object>;
                var id = f.GetProperty("id").ValueKind == JsonValueKind.Null ? null : f.GetProperty("id").GetString();
                fieldsOut.Add(UiStandIn.FieldsStandIn(priv, ChessOf(id)));
            }

            var ofOut = new List<object>();
            foreach (var f in spec.GetProperty("ofCases").EnumerateArray())
            {
                var id = f.GetProperty("id").ValueKind == JsonValueKind.Null ? null : f.GetProperty("id").GetString();
                var bk = FromJson(f.GetProperty("backups")) as Dictionary<string, object>;
                ofOut.Add(UiStandIn.StandInOf(ChessOf(id), bk));
            }

            var ownOut = new List<object>();
            foreach (var p in spec.GetProperty("privs").EnumerateArray())
                ownOut.Add(UiStandIn.OwnStandIn(ChessOf("n1"), FromJson(p) as Dictionary<string, object>, backups));

            var cardOut = new List<object>();
            foreach (var f in spec.GetProperty("cardCases").EnumerateArray())
            {
                cardOut.Add(UiStandIn.CardStandIn(
                    ChessOf(f.GetProperty("id").GetString()),
                    PrivOf(f.GetProperty("priv")),
                    FromJson(f.GetProperty("unit")) as Dictionary<string, object>,
                    backups));
            }

            var memberOut = new List<object>();
            foreach (var f in spec.GetProperty("memberCases").EnumerateArray())
            {
                var id = f.GetProperty("id").ValueKind == JsonValueKind.Null ? null : f.GetProperty("id").GetString();
                memberOut.Add(UiStandIn.MemberStandIn(PrivOf(f.GetProperty("priv")), ChessOf(id), backups, getChess));
            }

            var getterOut = new List<object>();
            var getter = UiStandIn.StandInGetter(getChess, backups);
            foreach (var idEl in spec.GetProperty("getterIds").EnumerateArray())
                getterOut.Add(getter(FromJson(idEl)));

            var loadoutOut = new List<object>();
            foreach (var f in spec.GetProperty("loadoutCases").EnumerateArray())
            {
                var id = f.GetProperty("id").ValueKind == JsonValueKind.Null ? null : f.GetProperty("id").GetString();
                var bk = FromJson(f.GetProperty("backups")) as Dictionary<string, object>;
                loadoutOut.Add(UiStandIn.StandInLoadout(ChessOf(id), getChess, bk));
            }

            var deployedOut = new List<object>();
            foreach (var f in spec.GetProperty("deployedCases").EnumerateArray())
            {
                var id = f.GetProperty("id").ValueKind == JsonValueKind.Null ? null : f.GetProperty("id").GetString();
                var bk = FromJson(f.GetProperty("backups")) as Dictionary<string, object>;
                deployedOut.Add(UiStandIn.DeployedRecord(ChessOf(id), PrivOf(f.GetProperty("priv")), getChess, bk));
            }

            var moduleOut = new List<object>();
            foreach (var f in spec.GetProperty("moduleCases").EnumerateArray())
            {
                var id = f.GetProperty("id").ValueKind == JsonValueKind.Null ? null : f.GetProperty("id").GetString();
                moduleOut.Add(UiStandIn.DeployedModuleId(ChessOf(id), PrivOf(f.GetProperty("priv")), getChess, backups));
            }

            var labelOut = new List<object>();
            foreach (var idEl in spec.GetProperty("labelIds").EnumerateArray())
            {
                var id = idEl.ValueKind == JsonValueKind.Null ? null : idEl.GetString();
                labelOut.Add(UiStandIn.StandInLabel(ChessOf(id)));
            }

            var forNames = new List<object>();
            foreach (var nm in spec.GetProperty("forNames").EnumerateArray())
                forNames.Add(UiStandIn.StandInForText(nm.ValueKind == JsonValueKind.Null ? null : nm.GetString()));

            var tips = new List<object>();
            foreach (var f in spec.GetProperty("tipCases").EnumerateArray())
            {
                var id = f.GetProperty("id").ValueKind == JsonValueKind.Null ? null : f.GetProperty("id").GetString();
                var nm = f.GetProperty("name").ValueKind == JsonValueKind.Null ? null : f.GetProperty("name").GetString();
                tips.Add(UiStandIn.StandInTip(ChessOf(id), nm));
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ids"] = idsOut,
                ["fields"] = fieldsOut,
                ["of"] = ofOut,
                ["own"] = ownOut,
                ["card"] = cardOut,
                ["member"] = memberOut,
                ["getter"] = getterOut,
                ["standInLoadout"] = loadoutOut,
                ["deployed"] = deployedOut,
                ["moduleId"] = moduleOut,
                ["label"] = labelOut,
                ["forText"] = forNames,
                ["tip"] = tips,
            };
            CheckStr("uistandin", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui stand-in pure: " + n + " 项");
        return n;
    }
}
