// Stronghold.Sim.Parity / UiFacingParity.cs
//
// public/js/ui/facing.js + ui/gameLogic/shared.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static Dictionary<object, Dictionary<string, object>> UFEntries(List<object> entries)
    {
        var d = new Dictionary<object, Dictionary<string, object>>();
        foreach (var e in entries)
        {
            var kv = (List<object>)e;
            d[kv[0]] = (Dictionary<string, object>)kv[1];
        }
        return d;
    }

    static List<KeyValuePair<object, Dictionary<string, object>>> UFHand(List<object> hand)
    {
        var l = new List<KeyValuePair<object, Dictionary<string, object>>>();
        if (hand == null) return l;
        foreach (var e in hand)
        {
            var kv = (List<object>)e;
            l.Add(new KeyValuePair<object, Dictionary<string, object>>(kv[0], (Dictionary<string, object>)kv[1]));
        }
        return l;
    }

    static FacingCtx UFCtx(Dictionary<object, Dictionary<string, object>> pieces, List<object> hand, double? handSize,
        Dictionary<string, object> chess, Dictionary<string, object> item)
        => new FacingCtx
        {
            pieces = pieces, handAt = UFHand(hand), handSize = handSize,
            getChess = id => id is string s && chess.TryGetValue(s, out var v) ? v : null,
            getItem = id => id is string s && item.TryGetValue(s, out var v) ? v : null,
        };

    static List<object> UFPairs(IEnumerable<Cell> cells)
        => cells?.Select(c => (object)new List<object> { (double)c.r, (double)c.c }).ToList();

    static int CompareUiFacing(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var entriesJson = FromJson(spec.GetProperty("entries")) as List<object>;
            var handBase = FromJson(spec.GetProperty("handBase")) as List<object>;
            var full = FromJson(spec.GetProperty("full")) as List<object>;
            var fullNoOwner = FromJson(spec.GetProperty("fullNoOwner")) as List<object>;
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            var item = (Dictionary<string, object>)FromJson(spec.GetProperty("item"));
            var token = (Dictionary<string, object>)FromJson(spec.GetProperty("token"));

            FacingCtx BaseCtx() => UFCtx(UFEntries(entriesJson), handBase, 3, chess, item);

            var norm = new List<object>();
            foreach (var d in spec.GetProperty("norm").EnumerateArray()) norm.Add(Facing.NormDir(FromJson(d)));
            var normFallback = new List<object>();
            foreach (var d in new object[] { "x", -2.0, null })
                normFallback.Add(Facing.NormDir(d, "DOWN"));

            var rot = new List<object>();
            foreach (var rc in spec.GetProperty("rot").EnumerateArray())
                rot.Add(new List<object>
                {
                    Facing.RotateOffset(rc[0].GetDouble(), rc[1].GetDouble(), FromJson(rc[2]))[0],
                    Facing.RotateOffset(rc[0].GetDouble(), rc[1].GetDouble(), FromJson(rc[2]))[1],
                });

            var range = new List<object>();
            foreach (var rc in spec.GetProperty("ranges").EnumerateArray())
            {
                var grid = FromJson(rc.GetProperty("grid"));
                double row = rc.GetProperty("row").GetDouble(), col = rc.GetProperty("col").GetDouble();
                var dir = FromJson(rc.GetProperty("dir"));
                double ext = rc.GetProperty("extend").GetDouble();
                int rows = rc.TryGetProperty("rows", out var rv) ? rv.GetInt32() : Constants.ROWS;
                int cols = rc.TryGetProperty("cols", out var cv) ? cv.GetInt32() : Constants.COLS;
                range.Add(Facing.RangeTiles(grid, row, col, dir, ext, rows, cols));
            }

            var delta = new List<object>();
            foreach (var d in spec.GetProperty("deltas").EnumerateArray())
                delta.Add(Facing.DirFromDelta(d[0].GetDouble(), d[1].GetDouble(), d[2].GetDouble()));

            var boardDir = new List<object>();
            foreach (var d in spec.GetProperty("boardDirs").EnumerateArray())
                boardDir.Add(Facing.BoardDir(FromJson(d[0]), d[1].GetBoolean()));

            var keys = new List<object>();
            foreach (var d in spec.GetProperty("keys").EnumerateArray()) keys.Add(Facing.DirFromKey(FromJson(d)));

            var pieceDirs = new List<object>();
            foreach (var d in spec.GetProperty("pieceDirs").EnumerateArray())
                pieceDirs.Add(Facing.PieceDir(FromJson(d) as Dictionary<string, object>));

            var previewRecs = (Dictionary<string, object>)FromJson(spec.GetProperty("previewRecs"));
            var previews = new List<object>();
            foreach (var pc in spec.GetProperty("previews").EnumerateArray())
            {
                var look = new FacingLookups();
                if (pc.TryGetProperty("getChess", out var gc) && gc.GetBoolean())
                    look.getChess = id => id is string s && previewRecs.TryGetValue(s, out var v) ? v : null;
                if (pc.TryGetProperty("getToken", out var gt) && gt.GetBoolean())
                    look.getToken = id => id is string s && token.TryGetValue(s, out var v) ? v : null;
                if (pc.TryGetProperty("getItem", out var gi) && gi.GetBoolean())
                    look.getItem = id => id is string s && item.TryGetValue(s, out var v) ? v : null;
                if (pc.TryGetProperty("chessRecord", out var cr) && cr.GetBoolean())
                    look.chessRecord = _ => new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["rangeGrid"] = new List<object> { new List<object> { 1.0, 1.0 } },
                    };
                previews.Add(Facing.PreviewGrid(look, FromJson(pc.GetProperty("piece")) as Dictionary<string, object>));
            }

            var arts = new List<object>();
            foreach (var a in spec.GetProperty("arts").EnumerateArray())
                arts.Add(Facing.ArtHasFacing(FromJson(a) as Dictionary<string, object>));

            var needs = new List<object>();
            foreach (var nc in spec.GetProperty("needs").EnumerateArray())
                needs.Add(Facing.NeedsFacing(BaseCtx(), FromJson(nc.GetProperty("uid")),
                    FromJson(nc.GetProperty("target")) as Dictionary<string, object>,
                    FromJson(nc.GetProperty("res")) as Dictionary<string, object>));

            var intents = new List<object>();
            foreach (var ic in spec.GetProperty("intents").EnumerateArray())
                intents.Add(Facing.FacingIntent((Dictionary<string, object>)FromJson(ic.GetProperty("piece")),
                    (Dictionary<string, object>)FromJson(ic.GetProperty("target")), FromJson(ic.GetProperty("dir"))));

            var destroy = new List<object>();
            foreach (var uid in spec.GetProperty("destroyUids").EnumerateArray())
                destroy.Add(Facing.ItemDestroyable(BaseCtx(), FromJson(uid)));

            var under = new List<object>();
            foreach (var uid in spec.GetProperty("underUids").EnumerateArray())
                under.Add(Facing.UnderframeActions(BaseCtx(), FromJson(uid)));

            var retreat = new List<object>();
            var retreatCtxs = new[]
            {
                BaseCtx(),
                UFCtx(UFEntries(entriesJson), full, 3, chess, item),
                UFCtx(UFEntries(entriesJson), fullNoOwner, 3, chess, item),
                UFCtx(UFEntries(entriesJson), new List<object>(), null, chess, item),
            };
            foreach (var ctx in retreatCtxs)
            {
                var row = new List<object>();
                foreach (var uid in spec.GetProperty("retreatUids").EnumerateArray())
                    row.Add(Facing.RetreatSlot(ctx, FromJson(uid)));
                retreat.Add(row);
            }

            var shared = new Dictionary<string, object>(StringComparer.Ordinal);
            shared["isObj"] = spec.GetProperty("sharedIsObj").EnumerateArray()
                .Select(x => (object)GameLogicShared.IsObj(FromJson(x))).ToList();
            var ints = new List<object>();
            foreach (var pair in spec.GetProperty("sharedInt").EnumerateArray())
                ints.Add(GameLogicShared.Int(FromJson(pair[0]), pair[1].GetDouble()));
            shared["int"] = ints;
            var clamps = new List<object>();
            foreach (var pair in spec.GetProperty("sharedClamp").EnumerateArray())
                clamps.Add(GameLogicShared.Clamp(pair[0].GetDouble(), pair[1].GetDouble(), pair[2].GetDouble()));
            shared["clamp"] = clamps;
            shared["keys"] = spec.GetProperty("sharedKeys").EnumerateArray()
                .Select(x => (object)GameLogicShared.TileKey(x[0].GetDouble(), x[1].GetDouble())).ToList();
            var players = new List<object>();
            foreach (var pub in spec.GetProperty("sharedPlayers").EnumerateArray())
                players.Add(GameLogicShared.SortedPlayers(FromJson(pub) as Dictionary<string, object>)
                    .Select(p => (object)p).ToList());
            shared["players"] = players;

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["constants"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["DIRS"] = Facing.DIRS.Cast<object>().ToList(),
                    ["DEFAULT_DIR"] = Facing.DEFAULT_DIR,
                    ["DEAD_ZONE_TILES"] = Facing.DEAD_ZONE_TILES,
                    ["DIR_VEC"] = Facing.DIR_VEC.ToDictionary(kv => kv.Key, kv => (object)
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["dr"] = (double)kv.Value[0], ["dc"] = (double)kv.Value[1],
                        }),
                    ["DIR_LABEL"] = Facing.DIR_LABEL.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                },
                ["norm"] = norm,
                ["normFallback"] = normFallback,
                ["rot"] = rot,
                ["range"] = range,
                ["delta"] = delta,
                ["boardDir"] = boardDir,
                ["keys"] = keys,
                ["pieceDirs"] = pieceDirs,
                ["preview"] = previews,
                ["art"] = arts,
                ["needs"] = needs,
                ["intent"] = intents,
                ["destroy"] = destroy,
                ["under"] = under,
                ["retreat"] = retreat,
                ["shared"] = shared,
            };
            CheckStr("uifacing", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui facing pure: " + n + " 项");
        return n;
    }
}
