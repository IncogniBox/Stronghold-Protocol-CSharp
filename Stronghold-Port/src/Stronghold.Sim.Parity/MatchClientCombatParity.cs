// Stronghold.Sim.Parity / MatchClientCombatParity.cs
//
// server/match/match/clientCombat.js 的纯记录 / 时钟 / 授权 / 开战消息对拍（第 571 批）：
//   _ccField / _fieldElapsed / _authorityFor / _startMsg / _fieldByBattle。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeClientCombatHost : IMatchClientCombatHost
    {
        public IMatchGameData Gd { get; set; }
        public string BattlePrefix { get; set; } = "M1";
        public int Round { get; set; } = 4;
        public int seq;
        public int NextBattleSeq() => ++seq;
        public string BattleContent { get; set; } = "full";
        public List<object> WorkshopKitModules { get; set; }
        public List<object> WorkshopBattleModules { get; set; }
        public Dictionary<string, object> Mods { get; set; }
        public object Rules { get; set; }
        public string MorphPairing { get; set; } = "official";
        public string Cs { get; set; }
        public string Vs { get; set; }
        public double now = 100000;
        public double Now() => now;
        public double clock = 110000;
        public double ClockNow() => clock;
        public double GameSpeed { get; set; } = 2;
        public Dictionary<string, MatchPlayerState> Players { get; set; } =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public HashSet<string> spectators = new HashSet<string>(StringComparer.Ordinal);
        public bool IsSpectator(string pid) => spectators.Contains(pid ?? "");
        public Dictionary<string, object> SpectatorSpec(Dictionary<string, object> f)
        {
            var copy = MatchWaves.Copy(f["spec"] as Dictionary<string, object>);
            copy["spectator"] = true;
            return copy;
        }
    }

    static void CompareMatchClientCombat(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
            ["tokens"] = Load("tokens.json"),
            ["chess"] = Load("chess.json"),
            ["choices"] = Load("choices.json"),
            ["items"] = Load("items.json"),
            ["bands"] = Load("bands.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        object Copy(object v)
        {
            if (v is Dictionary<string, object> d)
            {
                var o = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in d) o[kv.Key] = Copy(kv.Value);
                return o;
            }
            if (v is List<object> l) return l.Select(Copy).ToList();
            return v;
        }

        List<object> BaseSpawns()
            => new List<object>
            {
                Spawn("enemy_1422_lrsldr", 1, 2.7, null, null, 0),
                Spawn("enemy_1422_lrsldr", 2, 0, null, null, 0),
                Spawn("enemy_1422_lrsldr", 3, 1, "boss", null, 0),
                Spawn("enemy_1422_lrsldr", 4, 1, "part", null, 0),
                Spawn("enemy_1422_lrsldr", 5, 1, null, false, 0),
                Spawn("enemy_1005_yokai", 6, 3, null, null, 1),
            };

        Dictionary<string, object> BaseOpts()
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["seed"] = 123.0, ["kind"] = "normal", ["modeId"] = "mode_multi_hard", ["round"] = 4.0,
                ["stageId"] = "act1autochess_m01",
                ["rect"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["r0"] = 9.0, ["r1"] = 12.0, ["c0"] = 0.0, ["c1"] = 10.0,
                },
                ["timeLimit"] = 60.0,
                ["players"] = new List<object> { new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = "p0", ["units"] = new List<object>(),
                } },
                ["spawns"] = BaseSpawns(),
                ["routes"] = new List<object>(),
                ["flags"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["layerGainsEnabled"] = true },
                ["enemyOverrides"] = new Dictionary<string, object>(StringComparer.Ordinal),
                ["waveId"] = "w1",
            };

        // ---- _ccField / _fieldByBattle ------------------------------------------------------------------------------
        int ci = 0;
        foreach (var c in ((List<object>)P["cc"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeClientCombatHost
            {
                Gd = gd,
                BattlePrefix = c["battlePrefix"] as string ?? "M1",
                Round = (int)Json.Num(c["round"]),
                seq = (int)Json.Num(c["seq0"]),
                BattleContent = c["content"] as string ?? "full",
                WorkshopKitModules = Copy(c.TryGetValue("kits", out var kits) ? kits : null) as List<object>,
                WorkshopBattleModules = Copy(c.TryGetValue("wbattle", out var wb) ? wb : null) as List<object>,
                Mods = Copy(c.TryGetValue("mods", out var mods) ? mods : null) as Dictionary<string, object>,
                Rules = Copy(c.TryGetValue("rules", out var rules) ? rules : null),
                MorphPairing = c["morphPairing"] as string ?? "official",
                Cs = c["cs"] as string,
                Vs = c["vs"] as string,
                now = Json.Num(c["now"]),
            };
            var opts = Copy(c["opts"]) as Dictionary<string, object>;
            var players = ((List<object>)c["players"]).OfType<string>().ToList();
            var boss = Copy(c.TryGetValue("boss", out var bs) ? bs : null) as Dictionary<string, object>;
            var f = MatchClientCombat.CcField(host, c["fieldId"] as string, c["kind"] as string, players, opts, boss);
            var view = new Dictionary<string, object>(f, StringComparer.Ordinal);
            view["demoted"] = ((HashSet<string>)f["demoted"]).OrderBy(x => x, StringComparer.Ordinal)
                .Cast<object>().ToList();
            got["cc." + ci] = view;

            var other = MatchClientCombat.CcField(host, "n:other", "normal", new List<string> { "p9" }, BaseOpts(), null);
            var list = new List<Dictionary<string, object>> { f, other };
            got["byBattle." + ci] = MatchClientCombat.FieldByBattle(list, f["battleId"] as string) != null;
            got["byBattle." + ci + ".miss"] = MatchClientCombat.FieldByBattle(list, "nope");
            ci++;
        }

        // ---- _fieldElapsed ------------------------------------------------------------------------------------------
        int ei = 0;
        foreach (var c in ((List<object>)P["elapsed"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeClientCombatHost { clock = Json.Num(c["clock"]), GameSpeed = Json.Num(c["speed"]) };
            var f = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["startAt"] = Json.Num(c["startAt"]),
                ["spec"] = Copy(c.TryGetValue("spec", out var sp) ? sp : null),
                ["endGt"] = c.TryGetValue("endGt", out var eg) ? eg : null,
                ["done"] = c.TryGetValue("done", out var dn) && Json.Truthy(dn),
                ["result"] = Copy(c.TryGetValue("result", out var res) ? res : null),
            };
            got["elapsed." + ei] = MatchClientCombat.FieldElapsed(host, f);
            ei++;
        }

        // ---- _authorityFor ------------------------------------------------------------------------------------------
        int ai = 0;
        foreach (var c in ((List<object>)P["authority"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeClientCombatHost { Gd = gd };
            foreach (var kv in (Dictionary<string, object>)c["players"])
            {
                var p = kv.Value as Dictionary<string, object>;
                var ps = new MatchPlayerState
                {
                    playerId = kv.Key,
                    seat = (int)Json.Num(p["seat"]),
                    connected = p.TryGetValue("connected", out var cn) && Json.Truthy(cn),
                    isBot = p.TryGetValue("isBot", out var ib) && Json.Truthy(ib),
                    left = p.TryGetValue("left", out var lf) && Json.Truthy(lf),
                };
                host.Players[kv.Key] = ps;
            }
            var demoted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var o in c.TryGetValue("demoted", out var dm) ? dm as List<object> ?? new List<object>()
                : new List<object>())
                if (o is string id) demoted.Add(id);
            var field = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["players"] = ((List<object>)c["players2"]).Cast<object>().ToList(),
                ["spec"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["flags"] = Copy(c.TryGetValue("flags", out var fl) ? fl : null),
                },
                ["demoted"] = demoted,
            };
            got["authority." + ai] = MatchClientCombat.AuthorityFor(host, field, c["exclude"] as string);
            ai++;
        }

        // ---- _startMsg ----------------------------------------------------------------------------------------------
        int si = 0;
        foreach (var c in ((List<object>)P["start"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeClientCombatHost
            {
                now = 100000,
                clock = Json.Num(c["clock"]),
            };
            foreach (var o in c.TryGetValue("spectators", out var sp) ? sp as List<object> ?? new List<object>()
                : new List<object>())
                if (o is string id) host.spectators.Add(id);
            var f = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["battleId"] = "M1.4.1",
                ["fieldId"] = "n:p0",
                ["kind"] = "normal",
                ["spec"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["timeLimit"] = 60.0 },
                ["players"] = new List<object> { "p0" },
                ["startAt"] = 100000.0,
                ["mode"] = c.TryGetValue("mode", out var md) ? md : null,
                ["authority"] = c.TryGetValue("authority", out var au) ? au : null,
                ["done"] = c.TryGetValue("done", out var dn) && Json.Truthy(dn),
                ["endGt"] = null,
            };
            got["start." + si] = MatchClientCombat.StartMsg(host, f, c["pid"] as string,
                c.TryGetValue("watch", out var wt) && Json.Truthy(wt));
            si++;
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchclientcombat." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchclientcombat." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchclientcombat 对拍 " + n + " 项");
    }

    static Dictionary<string, object> Spawn(string key, double time, double count, string tag, bool? countInTotal,
        double routeIndex)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemyKey"] = key, ["time"] = time, ["count"] = count, ["routeIndex"] = routeIndex,
        };
        if (tag != null) d["tag"] = tag;
        if (countInTotal != null) d["countInTotal"] = countInTotal.Value;
        return d;
    }
}
