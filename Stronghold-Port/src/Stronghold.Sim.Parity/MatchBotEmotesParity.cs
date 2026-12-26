// Stronghold.Sim.Parity / MatchBotEmotesParity.cs
//
// server/match/botEmotes.js 的对拍（AI 队友表情反应）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeEmoteMatch : IEmoteMatch
    {
        public List<MatchPlayerState> order = new List<MatchPlayerState>();
        public Dictionary<string, object> results = new Dictionary<string, object>(StringComparer.Ordinal);
        public List<object> broadcasts = new List<object>();
        public double now = 1000;

        public List<MatchPlayerState> Order => order;
        public List<MatchPlayerState> AlivePlayers() => order.Where(p => p.alive).ToList();
        public double Now => now;
        public void Broadcast(Dictionary<string, object> payload) => broadcasts.Add(payload);
        public Dictionary<string, object> LastResultOf(string playerId)
            => playerId != null && results.TryGetValue(playerId, out var r) ? r as Dictionary<string, object> : null;
        public int Round { get; set; } = 3;
        public int? SettledRound { get; set; }
        public Dictionary<string, int> MergeCounts { get; set; }
    }

    static void CompareMatchBotEmotes(string path)
    {
        MatchPlayerState P(int seat, bool bot = false, bool alive = true, double lastEmoteAt = double.NegativeInfinity)
            => new MatchPlayerState
            {
                playerId = "p" + seat, seat = seat, isBot = bot, alive = alive, lastEmoteAt = lastEmoteAt,
            };
        const string HAPPY = "autochess_battle_happy";
        const string CALL = "autochess_battle_call";

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = Copy(value);
        static object Copy(object v)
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
        object State(FakeEmoteMatch m)
            => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["order"] = m.order.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = p.playerId,
                    ["bot"] = p.isBot,
                    ["alive"] = p.alive,
                    ["lastEmoteAt"] = double.IsNegativeInfinity(p.lastEmoteAt) ? null : (object)p.lastEmoteAt,
                }).ToList(),
                ["broadcasts"] = m.broadcasts,
                ["settled"] = m.SettledRound != null ? (object)(double)m.SettledRound.Value : null,
                ["merges"] = m.MergeCounts == null
                    ? null
                    : m.MergeCounts.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                        .Select(kv => (object)new List<object> { kv.Key, (double)kv.Value }).ToList(),
            };

        var on = new List<object>
        {
            MatchBotEmotes.HasHumans(new FakeEmoteMatch { order = new List<MatchPlayerState> { P(0), P(1, bot: true) } }),
            MatchBotEmotes.HasHumans(new FakeEmoteMatch { order = new List<MatchPlayerState> { P(0, bot: true) } }),
            MatchBotEmotes.HasHumans(new FakeEmoteMatch { order = new List<MatchPlayerState> { P(0) } }),
            MatchBotEmotes.HasHumans(null),
        };
        Put("hasHumans", on);

        {
            var m = new FakeEmoteMatch { order = new List<MatchPlayerState> { P(0), P(1, bot: true) } };
            Put("sendEmote", new List<object>
            {
                MatchBotEmotes.SendEmote(m, m.order[1], HAPPY),
                MatchBotEmotes.SendEmote(m, m.order[1], HAPPY),
                MatchBotEmotes.SendEmote(m, m.order[0], HAPPY),
                MatchBotEmotes.SendEmote(m, m.order[1], "nope"),
                State(m),
            });
            var dead = P(2, bot: true, alive: false);
            var m2 = new FakeEmoteMatch { order = new List<MatchPlayerState> { P(0), dead } };
            Put("sendEmote.dead", new List<object> { MatchBotEmotes.SendEmote(m2, dead, HAPPY), State(m2) });
            var m3 = new FakeEmoteMatch
            {
                order = new List<MatchPlayerState> { P(0), P(1, bot: true, lastEmoteAt: 900) }, now = 1500,
            };
            Put("sendEmote.cooldown", new List<object> { MatchBotEmotes.SendEmote(m3, m3.order[1], HAPPY), State(m3) });
        }
        {
            var m = new FakeEmoteMatch
            {
                order = new List<MatchPlayerState> { P(0), P(1, bot: true), P(2, bot: true, lastEmoteAt: 950) },
                now = 1000,
            };
            Put("onHumanEmote", new List<object>
            {
                MatchBotEmotes.OnHumanEmote(m, "p0", "autochess_battle_thanks"),
                MatchBotEmotes.OnHumanEmote(m, "p0", CALL),
                MatchBotEmotes.OnHumanEmote(m, "p0", "autochess_battle_sad"),
                MatchBotEmotes.OnHumanEmote(m, "p0", "nope"),
                MatchBotEmotes.OnHumanEmote(m, "p1", HAPPY),
                State(m),
            });
        }
        {
            var bot = P(1, bot: true);
            var m = new FakeEmoteMatch { order = new List<MatchPlayerState> { P(0), bot } };
            Put("onPickCard", new List<object>
            {
                MatchBotEmotes.OnPickCard(m, bot, KitShared.M("kind", "bounty")),
                MatchBotEmotes.OnPickCard(m, bot, KitShared.M("kind", "shop")),
                State(m),
            });
        }
        {
            var bot = P(1, bot: true);
            var human = P(0);
            var m = new FakeEmoteMatch { order = new List<MatchPlayerState> { human, bot } };
            Put("onStartUnite", new List<object>
            {
                MatchBotEmotes.OnStartUnite(m, new MatchUnite.UnitePlan { helpers = new List<MatchPlayerState> { bot } }),
                MatchBotEmotes.OnStartUnite(m, new MatchUnite.UnitePlan { helpers = new List<MatchPlayerState> { human } }),
                MatchBotEmotes.OnStartUnite(m, null),
                State(m),
            });
        }
        {
            var p0 = P(0, bot: true);
            var p1 = P(1, bot: true);
            var p2 = P(2);
            var p3 = P(3);
            var m = new FakeEmoteMatch
            {
                order = new List<MatchPlayerState> { p0, p1, p2, p3 },
                results = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["p0"] = KitShared.M("killed", 5.0, "damageDealt", 900.0,
                        "leaked", new List<object>(), "perfect", true, "coins", 3.0),
                    ["p1"] = KitShared.M("killed", 5.0, "damageDealt", 400.0,
                        "leaked", new List<object> { KitShared.M("enemyKey", "x") }, "perfect", false, "coins", 0.0),
                    ["p2"] = KitShared.M("killed", 0.0, "damageDealt", 0.0,
                        "leaked", new List<object>(), "perfect", true, "coins", 0.0),
                    ["p3"] = KitShared.M("killed", 0.0, "damageDealt", 0.0,
                        "leaked", new List<object>(), "perfect", false, "coins", 0.0),
                },
            };
            Put("pickSettleEmote", new List<object>
            {
                MatchBotEmotes.PickSettleEmote(m, p0), MatchBotEmotes.PickSettleEmote(m, p1),
                MatchBotEmotes.PickSettleEmote(m, p2), MatchBotEmotes.PickSettleEmote(m, p3),
            });
            Put("pickSettleEmote.none", MatchBotEmotes.PickSettleEmote(m, P(9)));
            bool sent = MatchBotEmotes.OnSettle(m);
            bool again = MatchBotEmotes.OnSettle(m);
            Put("onSettle", new List<object> { sent, again, State(m) });
            m.Round = 4;
            Put("onSettle.nextRound", new List<object> { MatchBotEmotes.OnSettle(m), State(m) });
        }
        {
            var bot = P(1, bot: true);
            var m = new FakeEmoteMatch { order = new List<MatchPlayerState> { P(0), bot } };
            var a = MatchBotEmotes.OnMerge(m, bot, KitShared.M("kind", "chess"));
            var b = MatchBotEmotes.OnMerge(m, bot, KitShared.M("kind", "item"));
            var c = MatchBotEmotes.OnMerge(m, bot, KitShared.M("kind", "chess"));
            var d = MatchBotEmotes.OnMerge(m, bot, KitShared.M("kind", "chess"));
            Put("onMerge", new List<object> { a, b, c, d, State(m) });
            MatchBotEmotes.ResetRoundCounters(m);
            Put("onMerge.reset", State(m));
        }
        {
            var human = P(0);
            var human2 = P(1);
            var bot = P(2, bot: true);
            var m = new FakeEmoteMatch { order = new List<MatchPlayerState> { human, human2, bot } };
            Put("onGiftTicker", new List<object>
            {
                MatchBotEmotes.OnGiftTicker(m, bot, "p0"),
                MatchBotEmotes.OnGiftTicker(m, bot, "p1"),
                MatchBotEmotes.OnGiftTicker(m, bot, "p0"),
                MatchBotEmotes.OnGiftTicker(m, human, "p0"),
                MatchBotEmotes.OnGiftTicker(m, bot, "p2"),
                State(m),
            });
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbotemotes." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbotemotes." + name + "\n  got=" + have + "\n want=" + want);
            n++;
        }
        Console.WriteLine("matchbotemotes 对拍 " + n + " 项");
    }
}
