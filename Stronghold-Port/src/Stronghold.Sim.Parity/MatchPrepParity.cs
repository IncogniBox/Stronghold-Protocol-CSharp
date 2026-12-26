// Stronghold.Sim.Parity / MatchPrepParity.cs
//
// server/match/match/prep.js 的决定 / 收尾对拍（第 572 批）：
// prepDeadlineSeconds / onReadyChanged / maybeEndPrep / prepDeadline / endPrep。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class PrepPhaseGd : IMatchGameData
    {
        public double? declared;
        public bool hasDeclared;
        public double timer = 25;
        public int bossRound = 14;
        public int? hiddenRound;

        public int Difficulty => 2;
        public void Bans(out int core, out int addon) { core = 0; addon = 0; }
        public HashSet<string> ModeInactiveBonds => new HashSet<string>(StringComparer.Ordinal);
        public List<string> BondIds => new List<string>();
        public Dictionary<string, object> Bond(string id) => null;
        public List<string> VisibleChess => new List<string>();
        public Dictionary<string, object> Chess(string id) => null;
        public int PoolCopies(string id) => 1;
        public int TierOf(string id) => 1;
        public List<string> ShopItemsByTier(int tier) => new List<string>();
        public Dictionary<string, object> Item(string id) => null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => false;
        public string BaseIdOf(string id) => id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => new Dictionary<string, object>(StringComparer.Ordinal);
        public Dictionary<string, object> StandIn(string chessId) => null;

        public double? PrepTime(int round) => hasDeclared ? declared : null;
        public double Timer(string key) => timer;
        public int BossRound => bossRound;
        public int? HiddenRound => hiddenRound;
    }

    sealed class PrepPhaseHost : IMatchPrepHost
    {
        public IMatchGameData Gd { get; set; }
        public string Phase { get; set; }
        public object Sp { get; set; }
        public int Round { get; set; } = 4;
        public bool IsSolo { get; set; }
        public bool SoloUntimed { get; set; }
        public bool PrepFallbackGuard { get; set; }
        public int? DevBossRound { get; set; }
        public bool PrepEndQueued { get; set; }
        public double HiddenLayerSum { get; set; }
        public readonly List<object> log = new List<object>();
        public List<MatchPlayerState> alive = new List<MatchPlayerState>();
        public Dictionary<string, double> activated = new Dictionary<string, double>(StringComparer.Ordinal);
        public string run = "now";

        public List<MatchPlayerState> AlivePlayers() => alive;

        public void SetDeadline(double? seconds, Action onExpire)
            => log.Add(new List<object> { "setDeadline", seconds.HasValue ? (object)seconds.Value : null });

        public void LaterZero(Action action)
        {
            log.Add(new List<object> { "later", 0.0 });
            if (run == "now") action();
            else if (run == "afterUnready")
            {
                foreach (var p in alive) if (p.playerId == "p1") p.ready = false;
                action();
            }
        }

        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void AutoPickPersonalChoice(MatchPlayerState ps, string mode)
            => log.Add(new List<object> { "autoPick", ps.playerId, mode });
        public void AutoPickCommands(MatchPlayerState ps)
            => log.Add(new List<object> { "autoPickCommands", ps.playerId });
        public void ResolveTemp(MatchPlayerState ps) => log.Add(new List<object> { "resolveTemp", ps.playerId });

        public void SetReadyRaw(MatchPlayerState ps, bool ready)
        {
            ps.ready = ready;
            log.Add(new List<object> { "dirty", ps.playerId });
        }

        public void EndPrepPlayer(MatchPlayerState ps)
        {
            log.Add(new List<object> { "endPrep", ps.playerId });
            ps.ready = true;
        }

        public double ActivatedLayers(MatchPlayerState ps)
            => activated.TryGetValue(ps.playerId, out var v) ? v : 0;

        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
            => log.Add(new List<object> { hook, ps.playerId, ev["round"] });

        public void CancelRehearsal() => log.Add(new List<object> { "cancelRehearsal" });
        public void CheckItemMerges(MatchPlayerState ps) => log.Add(new List<object> { "itemMerges", ps.playerId });
        public void Recompute(MatchPlayerState ps) => log.Add(new List<object> { "recompute", ps.playerId });
        public void ScheduleBotPrep(MatchPlayerState ps, int index)
            => log.Add(new List<object> { "scheduleBotPrep", ps.playerId, (double)index });
        public void StartFinalAssault(bool hidden) => log.Add(new List<object> { "startFinalAssault", hidden });
        public void StartCombat() => log.Add(new List<object> { "startCombat" });
    }

    static void CompareMatchPrepPhase(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        PrepPhaseGd GdOf(Dictionary<string, object> c)
        {
            var gd = new PrepPhaseGd();
            if (c.TryGetValue("declared", out var d))
            {
                gd.hasDeclared = true;
                gd.declared = d is double dv ? dv : (double?)null;
            }
            if (c.TryGetValue("timer", out var t) && t is double tv) gd.timer = tv;
            if (c.TryGetValue("bossRound", out var br) && br is double brv) gd.bossRound = (int)brv;
            if (c.TryGetValue("hiddenRound", out var hr) && hr is double hrv) gd.hiddenRound = (int)hrv;
            return gd;
        }

        PrepPhaseHost HostOf(Dictionary<string, object> c)
        {
            var host = new PrepPhaseHost
            {
                Gd = GdOf(c),
                Phase = c.TryGetValue("phase", out var ph) ? ph as string ?? "PREP" : "PREP",
                Round = c.TryGetValue("round", out var rd) ? (int)Json.Num(rd) : 4,
                IsSolo = c.TryGetValue("isSolo", out var so) && Json.Truthy(so),
                SoloUntimed = c.TryGetValue("isSolo", out var sso) && Json.Truthy(sso),
                PrepFallbackGuard = c.TryGetValue("fallback", out var fb) && Json.Truthy(fb),
                DevBossRound = c.TryGetValue("devBossRound", out var dv) && dv is double dvd ? (int)dvd : (int?)null,
                PrepEndQueued = c.TryGetValue("queued", out var q) && Json.Truthy(q),
                run = c.TryGetValue("run", out var rn) ? rn as string ?? "now" : "now",
                Sp = c.TryGetValue("sp", out var sp) ? sp : null,
            };
            int seat = 0;
            foreach (var raw in c.TryGetValue("alive", out var av) ? av as List<object> ?? new List<object>()
                : new List<object>())
            {
                var p = raw as Dictionary<string, object>;
                var ps = new MatchPlayerState
                {
                    playerId = p["id"] as string,
                    ready = p.TryGetValue("ready", out var rdy) && Json.Truthy(rdy),
                    isBot = p.TryGetValue("bot", out var bot) && Json.Truthy(bot),
                    seat = seat++,
                };
                if (p.TryGetValue("activated", out var act)) host.activated[ps.playerId] = Json.Num(act);
                host.alive.Add(ps);
            }
            return host;
        }

        // ---- onReadyChanged / maybeEndPrep --------------------------------------------------------------------------
        int ri = 0;
        foreach (var c in ((List<object>)P["ready"]).Cast<Dictionary<string, object>>())
        {
            var host = HostOf(c);
            var ps = host.alive.Count > 0 ? host.alive[0] : new MatchPlayerState { playerId = "p0", ready = true };
            MatchPrep.OnReadyChanged(host, ps);
            got["ready." + ri] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = host.log,
                ["queued"] = host.PrepEndQueued,
                ["ready"] = host.alive.Select(p => (object)new List<object> { p.playerId, p.ready }).ToList(),
            };
            ri++;
        }

        // ---- prepDeadline -------------------------------------------------------------------------------------------
        int di = 0;
        foreach (var c in ((List<object>)P["deadline"]).Cast<Dictionary<string, object>>())
        {
            var host = HostOf(c);
            MatchPrep.PrepDeadline(host);
            got["deadline." + di] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = host.log,
                ["ready"] = host.alive.Select(p => (object)new List<object> { p.playerId, p.ready }).ToList(),
            };
            di++;
        }

        // ---- endPrep ------------------------------------------------------------------------------------------------
        int ei = 0;
        foreach (var c in ((List<object>)P["end"]).Cast<Dictionary<string, object>>())
        {
            var host = HostOf(c);
            MatchPrep.EndPrep(host);
            got["end." + ei] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = host.log,
                ["hiddenLayerSum"] = host.HiddenLayerSum,
            };
            ei++;
        }

        // ---- enterPrep ----------------------------------------------------------------------------------------------
        int ni = 0;
        foreach (var c in ((List<object>)P["enter"]).Cast<Dictionary<string, object>>())
        {
            var host = HostOf(c);
            MatchPrep.EnterPrep(host);
            got["enter." + ni] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = host.log,
                ["phase"] = host.Phase,
                ["sp"] = host.Sp,
                ["ready"] = host.alive.Select(p => (object)new List<object> { p.playerId, p.ready }).ToList(),
            };
            ni++;
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchprep." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchprep." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchprep 对拍 " + n + " 项");
    }
}
