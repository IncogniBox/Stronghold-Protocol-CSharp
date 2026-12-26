// Stronghold.Sim.Parity / UiPlacementParity.cs
//
// public/js/ui/gameLogic/placement.js 的纯逻辑对拍（deployMap / deploySets / effectiveStage / stageOverrides /
// placementContext / piecePosition / tileAllows / summonRange / canPlace / equipReplaces / equipMerges /
// boardTargets / dropIntent / dropFailureReason）。0.4：GEO.FIELD 固定、无 tempAt、装备区由 config 开启。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static List<object> UPCanonSet(HashSet<string> set) => set.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();

    static List<object> UPPairs(IEnumerable<KeyValuePair<string, string>> entries)
        => entries.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();

    static int CompareUiPlacement(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var stage = (Dictionary<string, object>)FromJson(spec.GetProperty("stage"));
            var stageDt = (Dictionary<string, object>)FromJson(spec.GetProperty("stageDt"));
            var ov = FromJson(spec.GetProperty("ov")) as Dictionary<string, object>;
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            var token = (Dictionary<string, object>)FromJson(spec.GetProperty("token"));
            var item = (Dictionary<string, object>)FromJson(spec.GetProperty("item"));
            var priv = (Dictionary<string, object>)FromJson(spec.GetProperty("priv"));
            var privFull = (Dictionary<string, object>)FromJson(spec.GetProperty("privFull"));
            var privOv = (Dictionary<string, object>)FromJson(spec.GetProperty("privOv"));
            var privChest = (Dictionary<string, object>)FromJson(spec.GetProperty("privChest"));
            var effects = (Dictionary<string, object>)FromJson(spec.GetProperty("effects"));
            Func<object, object> getChess = id => id is string s && chess.TryGetValue(s, out var v) ? v : null;
            Func<object, object> getToken = id => id is string s && token.TryGetValue(s, out var v) ? v : null;
            Func<object, object> getItem = id => id is string s && item.TryGetValue(s, out var v) ? v : null;
            Func<object, object> getEffect = id => id is string s && effects.TryGetValue(s, out var v) ? v : null;
            Dictionary<string, object> PrivOf(string name)
                => name == "full" ? privFull : name == "ov" ? privOv : name == "chest" ? privChest : priv;
            Dictionary<string, object> StageOf(string name) => name == "dt" ? stageDt : name == "stage" ? stage : null;

            PlacementCtx MakeCtx(int idx)
            {
                var cc = spec.GetProperty("ctxs")[idx];
                var cfg = cc.TryGetProperty("config", out var cfgEl) && cfgEl.ValueKind != JsonValueKind.Null
                    ? FromJson(cfgEl) as Dictionary<string, object> : null;
                string morph = cc.TryGetProperty("morphMode", out var mm) && mm.ValueKind == JsonValueKind.String
                    ? mm.GetString() : "official";
                return Placement.PlacementContext(PrivOf(cc.GetProperty("priv").GetString()), stage,
                    cc.GetProperty("editable").GetBoolean(), cc.GetProperty("field").GetString(),
                    getChess, getToken, getItem, getEffect, null, morph, cfg);
            }

            var dmap = new List<object>();
            foreach (var dc in spec.GetProperty("dmapCases").EnumerateArray())
            {
                var stName = dc.GetProperty("stage").ValueKind == JsonValueKind.Null ? null : dc.GetProperty("stage").GetString();
                var o = FromJson(dc.GetProperty("o")) as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
                dmap.Add(UPPairs(Placement.DeployMapFor(StageOf(stName), o).Entries()));
            }

            var dsets = new List<object>();
            foreach (var dc in spec.GetProperty("dsetsCases").EnumerateArray())
            {
                var st = (Dictionary<string, object>)FromJson(dc.GetProperty("stage"));
                var o = FromJson(dc.GetProperty("o")) as Dictionary<string, object>;
                var d = Placement.DeploySetsOf(st, dc.GetProperty("field").GetString(), o);
                dsets.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["melee"] = UPCanonSet(d.melee), ["ranged"] = UPCanonSet(d.ranged),
                });
            }

            var eff = new List<object>();
            foreach (var ec in spec.GetProperty("effCases").EnumerateArray())
            {
                var o = FromJson(ec.GetProperty("o")) as Dictionary<string, object>;
                var s = Placement.EffectiveStage(stage, o);
                eff.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["same"] = ReferenceEquals(s, stage),
                    ["devices"] = s != null && s.TryGetValue("devices", out var dv) ? dv : null,
                    ["deployTiles"] = s != null && s.TryGetValue("deployTiles", out var dt) ? dt : null,
                });
            }

            var overrides = new List<object>();
            foreach (var sc in spec.GetProperty("soCases").EnumerateArray())
            {
                var p = (Dictionary<string, object>)FromJson(sc.GetProperty("priv"));
                var o = Placement.StageOverrides(p, getEffect);
                overrides.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["deviceOverrides"] = o.deviceOverrides, ["tileOverrides"] = o.tileOverrides,
                });
            }

            var contexts = new List<object>();
            foreach (var cc in spec.GetProperty("ctxs").EnumerateArray())
            {
                var cfg = cc.TryGetProperty("config", out var cfgEl) && cfgEl.ValueKind != JsonValueKind.Null
                    ? FromJson(cfgEl) as Dictionary<string, object> : null;
                string morph = cc.TryGetProperty("morphMode", out var mm) && mm.ValueKind == JsonValueKind.String
                    ? mm.GetString() : "official";
                var ctx = Placement.PlacementContext(PrivOf(cc.GetProperty("priv").GetString()), stage,
                    cc.GetProperty("editable").GetBoolean(), cc.GetProperty("field").GetString(),
                    getChess, getToken, getItem, getEffect, null, morph, cfg);
                var pieces = ctx.pieces
                    .OrderBy(kv => (double)kv.Key)
                    .Select(kv => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["uid"] = kv.Key, ["area"] = kv.Value.area,
                        ["row"] = kv.Value.row.HasValue ? (object)kv.Value.row.Value : null,
                        ["col"] = kv.Value.col.HasValue ? (object)kv.Value.col.Value : null,
                        ["idx"] = kv.Value.idx.HasValue ? (object)kv.Value.idx.Value : null,
                    }).ToList();
                contexts.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pieces"] = pieces,
                    ["boardAt"] = ctx.boardAt.Keys.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList(),
                    ["handAt"] = ctx.handAt.Keys.OrderBy(k => (double)k).Select(k => (object)k).ToList(),
                    ["melee"] = UPCanonSet(ctx.deploy.melee), ["ranged"] = UPCanonSet(ctx.deploy.ranged),
                    ["cap"] = ctx.cap, ["count"] = ctx.count, ["field"] = ctx.field, ["editable"] = ctx.editable,
                    ["equipHand"] = ctx.equipHand,
                    ["equipPerChess"] = ctx.equipPerChess.HasValue ? (object)ctx.equipPerChess.Value : null,
                    ["morphMode"] = ctx.morphMode,
                    ["chest"] = UPCanonSet(ctx.chestTiles),
                });
            }

            var positions = new List<object>();
            foreach (var pc in spec.GetProperty("pieceCases").EnumerateArray())
            {
                var ctx = MakeCtx(0);
                Dictionary<string, object> piece;
                if (pc.TryGetProperty("piece", out var pe)) piece = FromJson(pe) as Dictionary<string, object>;
                else
                {
                    object uid = FromJson(pc.GetProperty("uid"));
                    piece = ctx.pieces.TryGetValue(uid, out var ent) ? ent.piece : null;
                }
                positions.Add(Placement.PiecePosition(ctx, piece));
            }

            var tilesOut = new List<object>();
            foreach (var tc in spec.GetProperty("tileCases").EnumerateArray())
            {
                var ctx = MakeCtx(0);
                object uid = FromJson(tc.GetProperty("uid"));
                var piece = ctx.pieces.TryGetValue(uid, out var ent) ? ent.piece : null;
                tilesOut.Add(Placement.TileAllows(ctx, piece, tc.GetProperty("r").GetDouble(), tc.GetProperty("c").GetDouble()));
            }

            var summons = new List<object>();
            foreach (var sc in spec.GetProperty("summonCases").EnumerateArray())
            {
                var ctx = MakeCtx(0);
                Dictionary<string, object> piece;
                if (sc.TryGetProperty("piece", out var pe)) piece = FromJson(pe) as Dictionary<string, object>;
                else piece = ctx.pieces.TryGetValue(FromJson(sc.GetProperty("uid")), out var ent) ? ent.piece : null;
                var range = Placement.SummonRange(ctx, piece);
                var excl = Placement.SummonExcluded(ctx, piece);
                summons.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["range"] = range == null ? null : UPCanonSet(range),
                    ["excluded"] = excl == null ? null : UPCanonSet(excl),
                });
            }

            var can = new List<object>();
            foreach (var cc in spec.GetProperty("canCases").EnumerateArray())
            {
                var ctx = MakeCtx(cc.GetProperty("ctx").GetInt32());
                var res = Placement.CanPlace(ctx, cc.GetProperty("uid").GetDouble(),
                    FromJson(cc.GetProperty("target")) as Dictionary<string, object>);
                var ro = new Dictionary<string, object>(StringComparer.Ordinal) { ["ok"] = res.ok };
                if (res.action != null) ro["action"] = res.action;
                if (res.code != null) ro["code"] = res.code;
                if (res.reason != null) ro["reason"] = res.reason;
                can.Add(ro);
            }

            var eq = new List<object>();
            foreach (var ec in spec.GetProperty("eqCases").EnumerateArray())
            {
                var ctx = MakeCtx(ec.GetProperty("ctx").GetInt32());
                eq.Add(Placement.EquipReplaces(ctx, ec.GetProperty("uid").GetDouble(),
                    FromJson(ec.GetProperty("target")) as Dictionary<string, object>));
            }

            var merges = new List<object>();
            foreach (var mc in spec.GetProperty("mCases").EnumerateArray())
                merges.Add(Placement.EquipMerges(MakeCtx(0), mc.GetProperty("uid").GetDouble()));

            var bt = new List<object>();
            foreach (var uidEl in spec.GetProperty("btUids").EnumerateArray())
            {
                var r = Placement.BoardTargets(MakeCtx(0), uidEl.GetDouble());
                bt.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["legal"] = r.legal, ["illegal"] = r.illegal,
                });
            }

            var drops = new List<object>();
            foreach (var dc in spec.GetProperty("dropCases").EnumerateArray())
                drops.Add(Placement.DropIntent(MakeCtx(dc.GetProperty("ctx").GetInt32()), dc.GetProperty("uid").GetDouble(),
                    FromJson(dc.GetProperty("target")) as Dictionary<string, object>));

            var fails = new List<object>();
            foreach (var fc in spec.GetProperty("failCases").EnumerateArray())
                fails.Add(Placement.DropFailureReason(MakeCtx(fc.GetProperty("ctx").GetInt32()), fc.GetProperty("uid").GetDouble(),
                    FromJson(fc.GetProperty("tile")) as Dictionary<string, object>));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["deployMap"] = dmap,
                ["deploySets"] = dsets,
                ["effective"] = eff,
                ["overrides"] = overrides,
                ["contexts"] = contexts,
                ["positions"] = positions,
                ["tiles"] = tilesOut,
                ["summons"] = summons,
                ["canPlace"] = can,
                ["equipReplaces"] = eq,
                ["equipMerges"] = merges,
                ["boardTargets"] = bt,
                ["dropIntent"] = drops,
                ["dropFailure"] = fails,
            };
            CheckStr("uiplacement", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui placement pure: " + n + " 项");
        return n;
    }
}
