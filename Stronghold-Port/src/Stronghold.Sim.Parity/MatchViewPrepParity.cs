// Stronghold.Sim.Parity / MatchViewPrepParity.cs
//
// server/match/match/views.js 的备战侦察落位助手对拍：_diyInfo / prepMapChars / _onNormalHalf / _onBossHalf。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeViewPrepHost : IMatchViewPrepHost
    {
        public string Phase { get; set; }
        public IMatchGameData Gd { get; set; }
        public Dictionary<string, object> Stage { get; set; }
        public int Round { get; set; }
        public bool medic;
        public bool TeamMedicGranted() => medic;
    }

    class FakeViewMateHost : IMatchViewMateHost
    {
        public string Phase { get; set; } = "PREP";
        public IMatchGameData Gd { get; set; }
        public Dictionary<string, object> Stage { get; set; }
        public int Round { get; set; }
        public bool medic;
        public List<MatchBossWaveGroup> BossWaves { get; set; }
        public bool HasFields { get; set; }
        public Dictionary<string, MatchPlayerState> byId = new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public bool TeamMedicGranted() => medic;
        public MatchPlayerState PlayerById(string id) => id != null && byId.TryGetValue(id, out var v) ? v : null;
    }

    sealed class FakeViewFieldMetaHost : FakeViewMateHost, IMatchViewFieldMetaHost
    {
        public string StageId { get; set; }
        public Func<MatchPlayerState, List<object>> nextEnemiesFn;
        public List<object> NextEnemiesFor(MatchPlayerState ps) => nextEnemiesFn(ps);
    }

    static void CompareMatchViewPrep(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var stages = Load("stages.json");
        var gd = new FakeWavesGd
        {
            enemies = Load("enemies.json"),
            stages = stages,
            waves = Load("waves.json"),
            factions = Load("factions.json"),
            config = Load("config.json"),
            bosses = Load("bosses.json"),
            tokens = Load("tokens.json"),
            chessRecs = Load("chess.json"),
        };

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        int di = 0;
        foreach (var c in ((List<object>)P["diy"]).Cast<Dictionary<string, object>>())
        {
            var pick = c.TryGetValue("pick", out var pk) ? pk as Dictionary<string, object> : null;
            got["diy." + di++] = MatchViewPrep.DiyInfo(c["kind"] as string, c["pieceId"] as string,
                pick != null ? (id => id == (c["pieceId"] as string) ? pick : null) : (Func<string, Dictionary<string, object>>)null);
        }

        int mi = 0;
        foreach (var c in ((List<object>)P["mapChars"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeViewPrepHost
            {
                Phase = c["phase"] as string,
                Gd = gd,
                Stage = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["mapChars"] = c.TryGetValue("mapChars", out var mc) ? mc : new List<object>(),
                },
                medic = c.TryGetValue("medic", out var md) && md is bool mdb && mdb,
                Round = c.TryGetValue("round", out var rnd) ? (int)Json.Num(rnd) : 0,
            };
            var ps = new FakeViewPlayer
            {
                PlayerId = "p0",
                Seat = c.TryGetValue("seat", out var sd) ? (int)Json.Num(sd) : 0,
                Alive = !(c.TryGetValue("alive", out var av) && av is bool avb && !avb),
                CommandMarks = c.TryGetValue("marks", out var mk) ? (mk as List<object>)?.Cast<Dictionary<string, object>>().ToList() : null,
            };
            got["mapChars." + mi++] = MatchViewPrep.PrepMapChars(host, ps);
        }

        int pi = 0;
        foreach (var c in ((List<object>)P["place"]).Cast<Dictionary<string, object>>())
        {
            string side = c["side"] as string;
            var u = (Dictionary<string, object>)c["unit"];
            got["place." + pi + ".boss"] = MatchViewPrep.OnBossHalf(side, u);
            pi++;
        }

        int bi = 0;
        foreach (var c in ((List<object>)P["board"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeViewPrepHost
            {
                Phase = "PREP",
                Gd = gd,
                Stage = new Dictionary<string, object>(StringComparer.Ordinal) { ["mapChars"] = new List<object>() },
                medic = false,
            };
            var picks = c.TryGetValue("pick", out var pk) ? pk as Dictionary<string, object> : null;
            var skins = c.TryGetValue("skins", out var sk) ? sk as Dictionary<string, object> : null;
            var ps = new MatchPlayerState
            {
                playerId = "p0",
                seat = 0,
                alive = true,
                gd = gd,
                hand = new List<Dictionary<string, object>>(),
                skins = skins != null ? new Dictionary<string, object>(skins, StringComparer.Ordinal) : new Dictionary<string, object>(StringComparer.Ordinal),
                DiyPickOfHook = id => picks != null && picks.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null,
            };
            if (c.TryGetValue("board", out var bd) && bd is List<object> bdl)
                foreach (var bo in bdl.Cast<Dictionary<string, object>>())
                    if (bo["piece"] is Dictionary<string, object> piece)
                        ps.board.Set(bo["key"] as string, piece);
            got["board." + bi++] = MatchViewPrep.PrepBoardUnits(host, ps);
        }

        int mti = 0;
        foreach (var c in ((List<object>)P["mate"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeViewMateHost
            {
                Gd = gd,
                Stage = new Dictionary<string, object>(StringComparer.Ordinal) { ["mapChars"] = new List<object>() },
                medic = false,
                Round = c.TryGetValue("round", out var rnd2) ? (int)Json.Num(rnd2) : 0,
                HasFields = c.TryGetValue("fields", out var fld) && Json.Num(fld) > 0,
            };
            if (c.TryGetValue("bossWaves", out var bw) && bw is List<object> bwl)
                host.BossWaves = bwl.Cast<Dictionary<string, object>>().Select(g => new MatchBossWaveGroup
                {
                    Wave = new MatchWaves.WaveBuild { spawns = new List<object>() },
                    Players = (g["players"] as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
                }).ToList();
            foreach (var po in ((List<object>)c["players"]).Cast<Dictionary<string, object>>())
            {
                var ps = new MatchPlayerState
                {
                    playerId = po["playerId"] as string,
                    seat = po.TryGetValue("seat", out var sd) ? (int)Json.Num(sd) : 0,
                    alive = !(po.TryGetValue("alive", out var av) && av is bool avb && !avb),
                    gd = gd,
                    hand = new List<Dictionary<string, object>>(),
                };
                if (po.TryGetValue("board", out var bd) && bd is List<object> bdl)
                    foreach (var bo in bdl.Cast<Dictionary<string, object>>())
                        if (bo["piece"] is Dictionary<string, object> piece)
                            ps.board.Set(bo["key"] as string, piece);
                host.byId[ps.playerId] = ps;
            }
            var target = host.byId[c["target"] as string];
            got["mate." + mti++] = MatchViewPrep.BossMateView(host, target);
        }

        int fmi = 0;
        foreach (var c in ((List<object>)P["fieldMeta"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeViewFieldMetaHost
            {
                Gd = gd,
                Stage = new Dictionary<string, object>(StringComparer.Ordinal) { ["mapChars"] = new List<object>() },
                medic = false,
                Round = c.TryGetValue("round", out var rnd3) ? (int)Json.Num(rnd3) : 0,
                StageId = "stage_fixture",
                HasFields = c.TryGetValue("fields", out var fld2) && Json.Num(fld2) > 0,
            };
            if (c.TryGetValue("bossWaves", out var bw2) && bw2 is List<object> bwl2)
                host.BossWaves = bwl2.Cast<Dictionary<string, object>>().Select(g => new MatchBossWaveGroup
                {
                    Wave = new MatchWaves.WaveBuild { spawns = new List<object>() },
                    Players = (g["players"] as List<object>)?.OfType<string>().ToList() ?? new List<string>(),
                }).ToList();
            foreach (var po in ((List<object>)c["players"]).Cast<Dictionary<string, object>>())
            {
                var ps = new MatchPlayerState
                {
                    playerId = po["playerId"] as string,
                    seat = po.TryGetValue("seat", out var sd2) ? (int)Json.Num(sd2) : 0,
                    alive = !(po.TryGetValue("alive", out var av2) && av2 is bool avb2 && !avb2),
                    gd = gd,
                    hand = new List<Dictionary<string, object>>(),
                    temp = new List<Dictionary<string, object>>(),
                    bandId = null,
                };
                if (po.TryGetValue("board", out var bd2) && bd2 is List<object> bdl2)
                    foreach (var bo in bdl2.Cast<Dictionary<string, object>>())
                        if (bo["piece"] is Dictionary<string, object> piece)
                            ps.board.Set(bo["key"] as string, piece);
                if (po.TryGetValue("hand", out var hd) && hd is List<object> hdl)
                    foreach (var ho in hdl)
                        ps.hand.Add(ho as Dictionary<string, object>);
                if (po.TryGetValue("temp", out var tp) && tp is List<object> tpl)
                    foreach (var to in tpl)
                        ps.temp.Add(to as Dictionary<string, object>);
                host.byId[ps.playerId] = ps;
            }
            host.nextEnemiesFn = p => new List<object>();
            var target = host.byId[c["target"] as string];
            got["fieldMeta." + fmi++] = MatchViewPrep.PrepFieldMeta(host, target);
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchviewprep." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want)
            {
                int i = 0;
                while (i < have.Length && i < want.Length && have[i] == want[i]) i++;
                int s0 = Math.Max(0, i - 160);
                Fail("matchviewprep." + name + "\n  @" + i + "\n  got=" + have.Substring(s0, Math.Min(400, have.Length - s0))
                    + "\n want=" + want.Substring(s0, Math.Min(400, want.Length - s0)));
            }
            n++;
        }
        Console.WriteLine("matchviewprep 对拍 " + n + " 项");
    }
}
