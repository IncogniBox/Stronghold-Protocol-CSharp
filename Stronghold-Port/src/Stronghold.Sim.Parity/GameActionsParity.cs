// Stronghold.Sim.Parity / GameActionsParity.cs
//
// ui/gameActions.js 的纯逻辑对拍：意图 payload / 成功音效 / 失败自愈节流 / 刷新单飞 / 卸下装备开关。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object ArgOrUndefined(JsonElement row, string key)
        => row.TryGetProperty(key, out var v) ? FromJson(v) : JsJson.Undefined;

    static object IntentRow(string kind, string type, Dictionary<string, object> fields)
        => KitShared.M("kind", kind, "type", type, "json", JsJson.Stringify(fields));

    static int CompareGameActions(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var intents = new List<object>();

            foreach (var row in spec.GetProperty("moves").EnumerateArray())
                intents.Add(IntentRow("move", "g.move", GameActions.MoveFields(
                    FromJson(row.GetProperty("uid")), FromJson(row.GetProperty("to")), ArgOrUndefined(row, "dir"))));

            foreach (var row in spec.GetProperty("equips").EnumerateArray())
                intents.Add(IntentRow("equip", "g.equip", GameActions.EquipFields(
                    FromJson(row.GetProperty("itemUid")), FromJson(row.GetProperty("targetUid")),
                    ArgOrUndefined(row, "replaceUid"))));

            foreach (var row in spec.GetProperty("arts").EnumerateArray())
                intents.Add(IntentRow("art", "g.art", GameActions.ArtFields(
                    FromJson(row.GetProperty("itemUid")), FromJson(row.GetProperty("row")),
                    FromJson(row.GetProperty("col")), ArgOrUndefined(row, "dir"))));

            foreach (var row in spec.GetProperty("choices").EnumerateArray())
            {
                var fields = row.TryGetProperty("choiceId", out var cid)
                    ? GameActions.ChoiceFields(FromJson(row.GetProperty("idx")), FromJson(cid))
                    : GameActions.ChoiceFields(FromJson(row.GetProperty("idx")));
                intents.Add(IntentRow("choice", "g.choice", fields));
            }

            foreach (var row in spec.GetProperty("watches").EnumerateArray())
            {
                object fieldId = FromJson(row.GetProperty("fieldId"));
                var fields = row.TryGetProperty("playerId", out var pid)
                    ? GameActions.WatchFields(fieldId, FromJson(pid))
                    : GameActions.WatchFields(fieldId);
                intents.Add(IntentRow("watch", "g.watch", fields));
            }

            var cardIds = new List<(bool has, object id)>();
            foreach (var row in spec.GetProperty("cardIds").EnumerateArray())
                cardIds.Add((row.GetProperty("has").GetBoolean(),
                    row.TryGetProperty("cardId", out var cid) ? FromJson(cid) : JsJson.Undefined));

            foreach (var row in spec.GetProperty("offers").EnumerateArray())
            {
                var offer = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var key in new[] { "id", "pluginId", "seq" })
                    if (row.TryGetProperty(key, out var v)) offer[key] = FromJson(v);
                foreach (bool isRefresh in new[] { false, true })
                {
                    foreach (var (has, id) in cardIds)
                    {
                        var fields = has
                            ? GameActions.OfferFields(offer, "idx", id)
                            : GameActions.OfferFields(offer, "idx");
                        intents.Add(IntentRow("offer", GameActions.OfferType(isRefresh), fields));
                    }
                }
            }

            foreach (var row in spec.GetProperty("pauses").EnumerateArray())
                intents.Add(IntentRow("pause", "g.pause", GameActions.PauseFields(FromJson(row))));

            var sfxOut = new List<object>();
            foreach (var row in spec.GetProperty("sfxCases").EnumerateArray())
            {
                string sfx = GameActions.SuccessSfx(row.GetProperty("t").GetString(), ArgOrUndefined(row, "sfx"));
                var played = new List<object>();
                if (sfx != null) played.Add(sfx);
                sfxOut.Add(KitShared.M("ok", true, "sfx", played));
            }

            var errors = new List<object>();
            foreach (var row in spec.GetProperty("errCases").EnumerateArray())
            {
                string t = row.GetProperty("t").GetString();
                object code = ArgOrUndefined(row, "code");
                bool quiet = row.GetProperty("quiet").GetBoolean();
                double askedAt = 0;
                var asks = new List<object>();
                var toast = new List<object>();
                var sfx = new List<object>();
                var results = new List<object>();
                foreach (var clock in row.GetProperty("clocks").EnumerateArray())
                {
                    double now = clock.GetDouble();
                    if (GameActions.ErrorAsksPublicFull(t, code) && GameActions.CanAskPublicFull(now, askedAt))
                    {
                        askedAt = now;
                        asks.Add(now);
                    }
                    if (GameActions.ErrorToasts(quiet))
                    {
                        toast.Add(ReferenceEquals(code, JsJson.Undefined) ? null : code);
                        sfx.Add(new List<object> { "error", 0.6 });
                    }
                    results.Add(KitShared.M("ok", false, "inflight", 0.0));
                }
                errors.Add(KitShared.M("results", results, "sfx", sfx, "toast", toast, "asks", asks));
            }

            bool pending = false;
            var refresh = new List<object>();
            foreach (var step in spec.GetProperty("refreshSteps").EnumerateArray())
            {
                string op = step.GetString();
                if (op == "begin")
                {
                    bool ok = GameActions.TryBeginRefresh(ref pending);
                    refresh.Add(KitShared.M("op", op, "ok", ok, "pending", pending));
                }
                else
                {
                    GameActions.EndRefresh(ref pending);
                    refresh.Add(KitShared.M("op", op, "ok", null, "pending", pending));
                }
            }

            var unequip = new List<object>();
            foreach (var pair in spec.GetProperty("unequipCases").EnumerateArray())
            {
                bool roomOn = Equals(FromJson(pair[0]), true);
                bool selfOn = Equals(FromJson(pair[1]), true);
                bool roomOnly = GameActions.UnequipAllowed(roomOn, false);
                var row = new List<object> { roomOnly, GameActions.UnequipAllowed(roomOn, selfOn) };
                unequip.Add(row);
            }

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["intents"] = intents, ["sfx"] = sfxOut, ["errors"] = errors,
                ["refresh"] = refresh, ["unequip"] = unequip,
            };
            CheckStr("gameactions", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("gameactions 对拍 " + n + " 项");
        return n;
    }
}
