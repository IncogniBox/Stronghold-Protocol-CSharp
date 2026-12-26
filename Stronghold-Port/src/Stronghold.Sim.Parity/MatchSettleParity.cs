// Stronghold.Sim.Parity / MatchSettleParity.cs
//
// server/match/match/settle.js 的回合结算对拍（第 602 批）：
// settle / _charDamageTickers / eliminateBroken / afterSettle。
// 转交面（战果分派 / 播报 / 淘汰 / 表情 / 下一回合）打桩，只有结算本身的数值与视图参与对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class SettleHost : IMatchSettleHost
    {
        public IMatchGameData Gd { get; set; }
        public string Phase { get; set; }
        public object Runner { get; set; } = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<MatchPlayerState> Order { get; set; } = new List<MatchPlayerState>();
        public List<MatchPlayerState> AlivePlayers() => Order.Where(p => p != null && p.alive).ToList();
        public Dictionary<string, Dictionary<string, object>> LastResults { get; set; } =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public object UniteResultView { get; set; }
        public int Round { get; set; } = 4;
        public bool SoloUntimed { get; set; }

        public readonly List<object> log = new List<object>();

        public void StopClientCombat() => log.Add(new List<object> { "stopClientCombat" });
        public void Dispatch(MatchPlayerState ps, string hook, Dictionary<string, object> ev)
        {
            if (hook == "onLayers")
                log.Add(new List<object>
                {
                    "onLayers", ps.playerId, KitShared.Get(ev, "bondId"), KitShared.Get(ev, "from"),
                    KitShared.Get(ev, "to"), KitShared.Get(ev, "reason"),
                });
            else if (hook == "onBattleResult")
                log.Add(new List<object>
                {
                    "onBattleResult", ps.playerId, KitShared.Get(ev, "lpLoss"), KitShared.Get(ev, "perfect"),
                });
            else log.Add(new List<object> { "dispatch", ps.playerId, hook });
        }
        public void TickerFor(string kind, List<object> parameters, Dictionary<string, object> extra)
            => log.Add(new List<object> { "ticker", kind, parameters, extra });
        public void Eliminate(MatchPlayerState ps, int round)
            => log.Add(new List<object> { "eliminate", ps.playerId, (double)round });
        public void Toast(MatchPlayerState ps, string kind, string text)
            => log.Add(new List<object> { "toast", ps.playerId, kind, text });
        public void TickerText(object text, int priority) => log.Add(new List<object> { "tickerText", text, (double)priority });
        public void ResetFields() { }
        public void ClearWatchers() => log.Add(new List<object> { "watchersClear" });
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
        public void OnSettleEmotes() { }
        public void ResetRoundCounters() { }
        public void SetDeadline(double seconds, Action onExpire, bool silent)
            => log.Add(new List<object> { "deadline", seconds, silent });
        public void AfterSettle() => MatchSettle.AfterSettle(this);
        public void StartRound(int round) => log.Add(new List<object> { "startRound", (double)round });
        public void Finish(bool victory, string reason) => log.Add(new List<object> { "finish", victory, reason });
    }

    static void CompareMatchSettle(string path, string root)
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
            ["bands"] = Load("bands.json"),
            ["bonds"] = Load("bonds.json"),
        };
        var gd = new MatchGameData(data, "mode_multi_hard");
        var bondId = ((Dictionary<string, object>)data["bonds"]).Keys.First();

        SettleHost MkHost(List<MatchPlayerState> order, int round = 4)
            => new SettleHost { Gd = gd, Order = order, Round = round };

        MatchPlayerState Ps(SettleHost h, string id, double lp = 10, bool alive = true)
        {
            var ps = new MatchPlayerState
            {
                m = new BossHostPlayer(), playerId = id, name = "博士" + id, alive = alive, lp = lp, seat = 0,
            };
            ps.stats = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["lpLost"] = 0.0, ["leaks"] = 0.0, ["kills"] = 0.0, ["dmgDealt"] = 0.0,
                ["healing"] = 0.0, ["perfectRounds"] = 0.0, ["fundsGained"] = 0.0,
                ["unitStats"] = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            ps.RecomputeHook = () => h.log.Add(new List<object> { "recompute", id });
            return ps;
        }

        static List<object> Leaked(int n, string source = null)
        {
            var list = new List<object>();
            for (int i = 0; i < n; i++)
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal) { ["counted"] = true };
                if (source != null) d["sourcePlayerId"] = source;
                list.Add(d);
            }
            return list;
        }

        static Dictionary<string, object> Result(
            List<object> leaked = null, bool perfect = true, double coins = 0,
            Dictionary<string, object> layerGains = null, double killed = 0, double damageDealt = 0,
            double healingDone = 0, List<object> unitStats = null)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["leaked"] = leaked ?? new List<object>(),
                ["perfect"] = perfect, ["coins"] = coins,
                ["layerGains"] = layerGains ?? new Dictionary<string, object>(StringComparer.Ordinal),
                ["killed"] = killed, ["damageDealt"] = damageDealt, ["healingDone"] = healingDone,
                ["unitStats"] = unitStats ?? new List<object>(),
            };

        Dictionary<string, object> State(SettleHost h)
        {
            var rows = new List<object>();
            foreach (var p in h.Order)
            {
                rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = p.playerId, ["lp"] = p.lp,
                    ["stats"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["lpLost"] = KitShared.Num(KitShared.Get(p.stats, "lpLost")),
                        ["leaks"] = KitShared.Num(KitShared.Get(p.stats, "leaks")),
                        ["kills"] = KitShared.Num(KitShared.Get(p.stats, "kills")),
                        ["dmgDealt"] = KitShared.Num(KitShared.Get(p.stats, "dmgDealt")),
                        ["healing"] = KitShared.Num(KitShared.Get(p.stats, "healing")),
                        ["perfectRounds"] = KitShared.Num(KitShared.Get(p.stats, "perfectRounds")),
                        ["fundsGained"] = KitShared.Num(KitShared.Get(p.stats, "fundsGained")),
                        ["unitStats"] = KitShared.Get(p.stats, "unitStats"),
                    },
                    ["creditedKills"] = p.creditedKills,
                    ["pendingFunds"] = p.pendingFunds,
                    ["layers"] = p.layers.ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
                    ["bounties"] = p.bounties
                        .Select(b => (object)KitShared.Num(KitShared.Get(b, "roundsLeft"))).ToList(),
                    ["pendingLayerGains"] = p.pendingLayerGains,
                });
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["log"] = new List<object>(h.log),
                ["phase"] = h.Phase, ["runner"] = h.Runner,
                ["uniteResultView"] = h.UniteResultView,
                ["ps"] = rows,
            };
        }

        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        // ---- plain ------------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            var p0 = Ps(h, "p0");
            var p1 = Ps(h, "p1");
            h.Order.AddRange(new[] { p0, p1 });
            h.LastResults["p0"] = Result(Leaked(2), coins: 3, killed: 2, damageDealt: 120);
            h.LastResults["p0"]["leaked"] = new List<object>
            {
                new Dictionary<string, object>(StringComparer.Ordinal) { ["counted"] = true },
                new Dictionary<string, object>(StringComparer.Ordinal) { ["counted"] = true },
                new Dictionary<string, object>(StringComparer.Ordinal) { ["counted"] = false },
            };
            h.LastResults["p1"] = Result();
            MatchSettle.Settle(h, null, null);
            got["plain"] = State(h);
        }
        // ---- cap --------------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            var p0 = Ps(h, "p0", lp: 20);
            h.Order.Add(p0);
            h.LastResults["p0"] = Result(Leaked(15, "p0"));
            MatchSettle.Settle(h, null, null);
            got["cap"] = State(h);
        }
        // ---- unite ------------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            var p0 = Ps(h, "p0");
            var p1 = Ps(h, "p1");
            h.Order.AddRange(new[] { p0, p1 });
            h.LastResults["p0"] = Result(Leaked(4, "p0"), coins: 1);
            h.LastResults["p1"] = Result(Leaked(5, "p1"));
            var plan = new MatchUnite.UnitePlan
            {
                helpers = new List<MatchPlayerState> { p1 }, leakers = new List<MatchPlayerState> { p0 },
            };
            var unite = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["synthetic"] = false,
                ["perPlayer"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["p0"] = KitShared.M("leaked", Leaked(3, "p0"), "coins", 2.0, "killed", 1.0,
                        "damageDealt", 40.0, "unitStats", new List<object>()),
                    ["p1"] = KitShared.M("leaked", new List<object>(), "coins", 0.0, "killed", 0.0,
                        "damageDealt", 0.0, "unitStats", new List<object>()),
                },
            };
            MatchSettle.Settle(h, plan, unite);
            got["unite"] = State(h);
        }
        // ---- syntheticUnite ---------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            var p0 = Ps(h, "p0");
            h.Order.Add(p0);
            h.LastResults["p0"] = Result(Leaked(4, "p0"));
            var plan = new MatchUnite.UnitePlan
            {
                leakers = new List<MatchPlayerState> { p0 },
            };
            var unite = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["synthetic"] = true,
                ["perPlayer"] = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            MatchSettle.Settle(h, plan, unite);
            got["syntheticUnite"] = State(h);
        }
        // ---- layersBounty -----------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            var p0 = Ps(h, "p0");
            p0.layers[bondId] = 998;
            p0.bounties.Add(KitShared.M("card", KitShared.M("payout", "perfect", "coin", 3.0), "roundsLeft", 2.0));
            p0.bounties.Add(KitShared.M("card", KitShared.M("payout", "x", "coin", 9.0), "roundsLeft", 1.0));
            h.Order.Add(p0);
            h.LastResults["p0"] = Result(coins: 1, layerGains: new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [bondId] = 2.4, ["bond_missing_zz"] = 5.0,
            });
            MatchSettle.Settle(h, null, null);
            got["layersBounty"] = State(h);
        }
        // ---- eliminate --------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            var p0 = Ps(h, "p0", lp: 1);
            h.Order.Add(p0);
            h.LastResults["p0"] = Result(Leaked(2, "p0"));
            MatchSettle.Settle(h, null, null);
            got["eliminate"] = State(h);
        }
        // ---- afterSettleEnd ---------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            h.Order.Add(Ps(h, "p0", alive: false));
            MatchSettle.AfterSettle(h);
            got["afterSettleEnd"] = State(h);
        }
        // ---- afterSettleNext --------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>(), 4);
            h.Order.Add(Ps(h, "p0"));
            MatchSettle.AfterSettle(h);
            got["afterSettleNext"] = State(h);
        }
        // ---- charDamage -------------------------------------------------------------------------------------------
        {
            var h = MkHost(new List<MatchPlayerState>());
            var p0 = Ps(h, "p0");
            p0.board.Set("0,0", KitShared.M("uid", 1.0));
            p0.board.Set("1,0", KitShared.M("uid", 2.0));
            h.Order.Add(p0);
            h.LastResults["p0"] = Result(unitStats: new List<object>
            {
                KitShared.M("uid", 1.0, "defId", "c1", "name", "甲", "dmg", 600000.0, "kills", 1.0, "heal", 0.0),
                KitShared.M("uid", 1.0, "defId", "c1", "name", "甲", "dmg", 300000.0, "kills", 0.0, "heal", 0.0),
                KitShared.M("uid", 2.0, "defId", "c2", "name", "乙", "dmg", 210000.0, "kills", 0.0, "heal", 0.0),
                KitShared.M("defId", "tok", "dmg", 1100000.0, "kills", 0.0, "heal", 0.0),
                KitShared.M("defId", "tok", "dmg", 900000.0, "kills", 0.0, "heal", 0.0),
            });
            MatchSettle.Settle(h, null, null);
            got["charDamage"] = State(h);
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchsettle." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchsettle." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchsettle 对拍 " + count + " 项");
    }
}
