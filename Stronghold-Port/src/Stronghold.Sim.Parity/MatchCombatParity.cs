// Stronghold.Sim.Parity / MatchCombatParity.cs
//
// server/match/match/combat.js 的选项装配对拍（第 569 批）：
//   _sanitizeSpawns / _normalOpts；以及 _collectSimErrors / _finishCombat / _afterCombat。
// 0.4：双人半场 / 大战场布局退场，一位棋手一块普通场地。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeCombatHost : IMatchCombatHost
    {
        public bool Dev => false;
        public IMatchGameData Gd { get; set; }
        public string StageId { get; set; }
        public string ModeId { get; set; } = "mode_multi_hard";
        public int Round { get; set; }
        public double Seed { get; set; }
        public MatchWaves.WaveBuild Wave { get; set; }
        public bool mutate;

        public Dictionary<string, object> BattleInput(MatchPlayerState ps, string side, double colOffset)
            => KitShared.M("units", new List<object>(), "side", side, "colOffset", colOffset, "player", ps.playerId);

        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
        {
            if (!mutate) return;
            // 钩子改 input / 就地追加一只敌人
            var copy = MatchWaves.Copy(ev["input"] as Dictionary<string, object>);
            copy["touched"] = true;
            ev["input"] = copy;
            ((List<object>)ev["spawns"]).Add(KitShared.M("enemyKey", "enemy_1427_lrnazg", "time", 99.0,
                "count", 1.0, "interval", 0.0, "routeIndex", 0.0));
        }

        public MatchPlayerState PreviewPlayer(MatchPlayerState ps, object board) => ps;
        public void PreviewDispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev) { }
    }

    sealed class FakeCombatBattle : IMatchCombatBattleLike
    {
        public List<Dictionary<string, object>> Errors { get; } = new List<Dictionary<string, object>>();
    }

    sealed class FakePlayerMatchHost : IMatchHost
    {
        public List<object> log;
        public int uid;
        public int NextUid() => ++uid;
        public int Round => 5;
        public string Phase => "COMBAT";
        public void MarkPrivate(MatchPlayerState ps) => log.Add(new List<object> { "dirty", ps.playerId });
    }

    sealed class FakeFinishHost : IMatchCombatFinishHost
    {
        public IMatchGameData Gd { get; set; }
        public string Phase { get; set; }
        public List<MatchCombatField> Fields { get; set; } = new List<MatchCombatField>();
        public Dictionary<string, MatchPlayerState> Players { get; set; } =
            new Dictionary<string, MatchPlayerState>(StringComparer.Ordinal);
        public Dictionary<string, Dictionary<string, object>> LastResults { get; set; } =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public MatchSimErrorState SimErrors { get; } = new MatchSimErrorState();
        public double Deadline { get; set; }
        public readonly List<object> log = new List<object>();
        public double timerScale = 1;
        public bool runLater;
        public List<MatchPlayerState> alive = new List<MatchPlayerState>();
        public bool IsSolo { get; set; }
        public bool Variant { get; set; }

        public void StopClientCombat() => log.Add(new List<object> { "stopClient" });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });

        public void Later(double delayMs, Action action)
        {
            log.Add(new List<object> { "later", delayMs });
            if (runLater) action();
        }

        public double Scaled(double ms) => ms * timerScale;
        public List<MatchPlayerState> AlivePlayers() => alive;
        public void StartUnite(object plan) => log.Add(new List<object> { "startUnite", plan != null });
        public void Settle(object boss, object extra) => log.Add(new List<object> { "settle", boss, extra });
    }

    static void CompareMatchCombat(string path, string root)
    {
        Dictionary<string, object> Load(string file)
            => (Dictionary<string, object>)Json.Parse(File.ReadAllText(
                Path.Combine(root, "reference", "app", "data", file)));
        var stages = Load("stages.json");
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["enemies"] = Load("enemies.json"),
            ["stages"] = stages,
            ["waves"] = Load("waves.json"),
            ["factions"] = Load("factions.json"),
            ["config"] = Load("config.json"),
            ["bosses"] = Load("bosses.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");

        const string OFFICIAL_STAGE = "act1autochess_m01";

        var factions = new List<string> { "FLY", "TIMES", "ELEMENT" };
        // 0.4：shared/layout.js 退场后不再有按地图重选的路线，official 与 plain 同一份
        var waveOfficial = MatchWaves.BuildNormalWave(gd, Rng.Create(77), factions, 4);
        var wavePlain = MatchWaves.BuildNormalWave(gd, Rng.Create(77), factions, 4);
        var waveOverrides = MatchWaves.BuildNormalWave(gd, Rng.Create(77), factions, 4, null);
        waveOverrides.overrides = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["hpMul"] = 1.5, ["atkMul"] = 0.8,
        };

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

        // ---- _sanitizeSpawns ----------------------------------------------------------------------------------------
        int si = 0;
        foreach (var rec in ((List<object>)P["sanitize"]).Cast<Dictionary<string, object>>())
        {
            var list = Copy(rec["list"]);
            got["sanitize." + si + ".owner"] = MatchCombat.SanitizeSpawns(gd, list, "p1");
            got["sanitize." + si + ".none"] = MatchCombat.SanitizeSpawns(gd, list);
            si++;
        }

        // ---- 普通场地 -----------------------------------------------------------------------------------------------
        MatchWaves.WaveBuild WaveOf(string key)
        {
            switch (key)
            {
                case "overrides": return waveOverrides;
                case "official": return waveOfficial;
                default: return wavePlain;
            }
        }

        FakeCombatHost HostOf(Dictionary<string, object> c, MatchWaves.WaveBuild wave)
            => new FakeCombatHost
            {
                Gd = gd,
                StageId = c["stageId"] as string,
                Round = (int)Json.Num(c["round"]),
                Seed = Json.Num(c["seed"]),
                Wave = wave,
                mutate = c.TryGetValue("mutate", out var mu) && Json.Truthy(mu),
            };

        static MatchPlayerState PsOf(string id, int seat, object bounties)
        {
            var ps = new MatchPlayerState { playerId = id, seat = seat };
            foreach (var raw in bounties as List<object> ?? new List<object>())
                if (raw is Dictionary<string, object> b) ps.bounties.Add(b);
            return ps;
        }

        int idx = 0;
        foreach (var c in ((List<object>)P["single"]).Cast<Dictionary<string, object>>())
        {
            var wave = WaveOf(c["waveKey"] as string);
            var host = HostOf(c, wave);
            var ps = PsOf("p0", 2, Copy(c.TryGetValue("bounties", out var bo) ? bo : null));
            got["single." + idx] = MatchCombat.NormalOpts(host, ps);
            idx++;
        }

        int fi = 0;
        foreach (var c in ((List<object>)P["finish"]).Cast<Dictionary<string, object>>())
        {
            var host = new FakeFinishHost
            {
                Gd = gd,
                Phase = c["phase"] as string,
                Deadline = c["deadline"] is double dl ? dl : 1234,
                timerScale = Json.Num(c["timerScale"]),
                runLater = c["runLater"] is bool rl && rl,
                IsSolo = c["isSolo"] is bool so && so,
                Variant = c["variant"] is bool va && va,
            };
            var playerHost = new FakePlayerMatchHost { log = host.log };
            foreach (var raw in c["players"] as List<object> ?? new List<object>())
            {
                var p = raw as Dictionary<string, object>;
                var ps = new MatchPlayerState
                {
                    playerId = p["id"] as string,
                    seat = p.TryGetValue("seat", out var st) ? (int)Json.Num(st) : 0,
                    m = playerHost,
                    gd = gd,
                    marks = p.TryGetValue("marks", out var mk) ? mk as Dictionary<string, object> : null,
                };
                host.Players[ps.playerId] = ps;
            }
            foreach (var raw in c["fields"] as List<object> ?? new List<object>())
            {
                var fd = raw as Dictionary<string, object>;
                var battle = new FakeCombatBattle();
                var errList = fd.TryGetValue("errors", out var errs) ? errs as List<object> : null;
                foreach (var eo in errList ?? new List<object>())
                    if (eo is Dictionary<string, object> e) battle.Errors.Add(e);
                var field = new MatchCombatField
                {
                    fieldId = fd["fieldId"] as string,
                    kind = fd.TryGetValue("kind", out var kd) ? kd as string ?? "normal" : "normal",
                    battle = battle,
                    live = true,
                };
                foreach (var pid in fd["players"] as List<object> ?? new List<object>())
                    if (pid is string s) field.players.Add(s);
                host.Fields.Add(field);
            }
            foreach (var o in c["alive"] as List<object> ?? new List<object>())
                if (o is string id && host.Players.TryGetValue(id, out var ps)) host.alive.Add(ps);
            var results = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            if (c["results"] is Dictionary<string, object> rs)
                foreach (var kv in rs)
                    if (kv.Value is Dictionary<string, object> rr) results[kv.Key] = rr;

            Dictionary<string, object> ResultOf(MatchCombatField f)
                => f != null && results.TryGetValue(f.fieldId, out var rr2) ? rr2 : null;

            string method = c["method"] as string ?? "finish";
            if (method == "collect")
                foreach (var f in host.Fields) MatchCombat.CollectSimErrors(host.SimErrors, f, ResultOf(f));
            else if (method == "done")
                MatchCombat.CombatDone(host, ResultOf);
            else
                MatchCombat.FinishCombat(host, ResultOf);

            Dictionary<string, object> PendingOf(MatchPlayerState ps)
            {
                if (ps == null || ps.pendingLayerGains == null) return null;
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in ps.pendingLayerGains) d[kv.Key] = kv.Value;
                return d;
            }

            var playerStates = new List<object>();
            foreach (var raw in c["players"] as List<object> ?? new List<object>())
            {
                var p = raw as Dictionary<string, object>;
                string id = p["id"] as string;
                host.Players.TryGetValue(id, out var ps);
                playerStates.Add(new List<object>
                {
                    id,
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["pendingLayerGains"] = PendingOf(ps),
                        ["marks"] = ps?.marks,
                    },
                });
            }
            got["finish." + fi] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["lastResults"] = host.LastResults.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
                ["players"] = playerStates,
                ["log"] = host.log,
                ["deadline"] = host.Deadline,
                ["simErrors"] = host.SimErrors.total,
                ["simErrorLog"] = host.SimErrors.log.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList(),
            };
            fi++;
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchcombat." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchcombat." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchcombat 对拍 " + n + " 项");
    }
}
