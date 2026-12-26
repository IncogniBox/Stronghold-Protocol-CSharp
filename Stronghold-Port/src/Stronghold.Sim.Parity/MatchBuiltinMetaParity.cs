// Stronghold.Sim.Parity / MatchBuiltinMetaParity.cs
//
// server/match/builtinMeta.js 的对拍：内置处理器（桩 ctx 记录调用序列）、registerBuiltins 的注册键、合并派发。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeBuiltinMate : IBuiltinMate
    {
        public string PlayerId { get; set; }
        public Dictionary<string, double> bondCounts = new Dictionary<string, double>(StringComparer.Ordinal);
        public bool grant = true;
        public string label = "mate";
        public List<object> log;
        public double BondCount(string bond) => bondCounts.TryGetValue(bond ?? "", out var v) ? v : 0;
        public bool GrantChess(string chessId) { log.Add(new List<object> { label + "Grant", PlayerId, chessId }); return grant; }
        public void GiftTicker(string name, string chessId, string fromPlayerId)
            => log.Add(new List<object> { "giftTicker", PlayerId, name, chessId, fromPlayerId });
    }

    sealed class FakeBuiltinCtx : IBuiltinMetaCtx
    {
        public IMatchGameData gd { get; set; }
        public Rng rng { get; set; }
        public Dictionary<string, object> data { get; set; }
        public Dictionary<string, object> source { get; set; } = new Dictionary<string, object>(StringComparer.Ordinal);
        public string name { get; set; } = "测试";
        public string playerId { get; set; } = "p1";
        public List<object> log = new List<object>();
        int uid = 100;
        public HashSet<string> grantFail = new HashSet<string>(StringComparer.Ordinal);
        public Queue<string> rolls = new Queue<string>();
        public Dictionary<string, double> counters = new Dictionary<string, double>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> board = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> hand = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> temp = new List<Dictionary<string, object>>();
        public Dictionary<string, Dictionary<string, object>> pieces = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        public List<Dictionary<string, object>> shopSlots = new List<Dictionary<string, object>>();
        public List<string> pieceBondList = new List<string>();
        public List<FakeBuiltinMate> mates = new List<FakeBuiltinMate>();
        public Dictionary<string, FakeBuiltinMate> playerMap = new Dictionary<string, FakeBuiltinMate>(StringComparer.Ordinal);
        public double shopLevel = 3;
        public bool failPromote, failUpgrade;

        void L(params object[] xs) => log.Add(xs.ToList());
        public void toast(object message, string kind) => L("toast", message, kind);
        public void addFunds(double n, string reason) => L("funds", n, reason);
        public void addPendingFunds(double n) => L("pending", n);
        public void addLayers(string bond, double n, Dictionary<string, object> opts)
            => L("layers", bond, n, opts != null && opts.TryGetValue("reason", out var r) ? r : null,
                Json.Truthy(opts != null && opts.TryGetValue("requireActive", out var ra) ? ra : null));
        public List<string> pieceBonds(double u) { L("pieceBonds", u); return pieceBondList; }
        public List<Dictionary<string, object>> shopSlots_() => shopSlots;
        List<Dictionary<string, object>> IBuiltinMetaCtx.shopSlots() => shopSlots;
        public void setShopSlot(int idx, Dictionary<string, object> slot) => L("setSlot", (double)idx, slot);
        public Dictionary<string, object> grantChess(string id, BuiltinGrantOpts opts = null)
        {
            L("grantChess", id, opts == null ? null : (object)opts.requirePool);
            if (grantFail.Contains(id)) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["uid"] = (double)uid++, ["id"] = id, ["kind"] = "chess",
            };
        }
        public Dictionary<string, object> grantItem(string id)
        {
            L("grantItem", id);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["uid"] = (double)uid++, ["id"] = id, ["kind"] = "item",
            };
        }
        public void addEffect(Dictionary<string, object> eff) => L("effect", eff);
        public void addDeployCap(double n) => L("deployCap", n);
        public bool promote(double u) { L("promote", u); return !failPromote; }
        public void destroyPiece(double u) => L("destroy", u);
        public void equipDirect(double a, double b) => L("equipDirect", a, b);
        public string rollChess(BuiltinRollOpts opts)
        {
            L("roll", opts?.tier is int t ? (double)t : null, opts?.maxTier is int m ? (double)m : null, opts?.ignoreCounts ?? false);
            return rolls.Count > 0 ? rolls.Dequeue() : null;
        }
        public void offerChess(List<string> ids, Dictionary<string, object> opts) => L("offer", ids.Cast<object>().ToList(), opts);
        public List<Dictionary<string, object>> board_() => board;
        List<Dictionary<string, object>> IBuiltinMetaCtx.board() => board;
        List<Dictionary<string, object>> IBuiltinMetaCtx.hand() => hand;
        List<Dictionary<string, object>> IBuiltinMetaCtx.temp() => temp;
        public Dictionary<string, object> piece(double u)
            => pieces.TryGetValue(GameLogicShared.JsNum(u), out var p) ? p : null;
        public Dictionary<string, object> chessRecord(string id) => gd.Chess(id);
        public double shopLevel_() => shopLevel;
        double IBuiltinMetaCtx.shopLevel() => shopLevel;
        public double incCounter(string k, double n = 1)
        {
            counters[k] = (counters.TryGetValue(k, out var v) ? v : 0) + n;
            L("inc", k, counters[k]);
            return counters[k];
        }
        public double setCounter(string k, double v) { counters[k] = v; L("set", k, v); return v; }
        public double counter(string k) => counters.TryGetValue(k, out var v) ? v : 0;
        public void setDeployCapAtLeast(double n) => L("deployCapAtLeast", n);
        public void openSkillChangeDraft(string choiceId) => L("openSkillChangeDraft", choiceId);
        public List<IBuiltinMate> teammates() => mates.Cast<IBuiltinMate>().ToList();
        public IBuiltinMate player(string pid) => playerMap.TryGetValue(pid ?? "", out var m) ? m : null;
        public void removeEffect(string id) => L("removeEffect", id);
        public bool upgradeItem(double u) { L("upgradeItem", u); return !failUpgrade; }
        public void transform(double u, string baseId) => L("transform", u, baseId);
        public void addBounty(Dictionary<string, object> card) => L("bounty", KitShared.Get(card, "effectId") ?? KitShared.Get(card, "id"));
    }

    static void CompareMatchBuiltinMeta(string path, string root)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var f in GAMEDATA_FILES)
            data[f] = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", f + ".json")));
        var gd = new MatchGameData(data, "mode_multi_hard");

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var P = (Dictionary<string, object>)Json.Parse(r.GetProperty("probes").GetRawText());
        var cases = ((List<object>)P["cases"]).Cast<Dictionary<string, object>>().ToList();

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;
        static List<object> L(IEnumerable<object> xs) => xs.ToList();
        static List<object> Sorted(IEnumerable<string> xs) => xs.OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList();

        Put("BUILTIN_ITEM_BUFF_KEYS", L(MatchBuiltinMeta.BUILTIN_ITEM_BUFF_KEYS.Cast<object>()));
        Put("BUILTIN_EFFECT_KEYS", L(MatchBuiltinMeta.BUILTIN_EFFECT_KEYS.Cast<object>()));

        var reg = MatchBuiltinMeta.RegisterBuiltins(new MatchMetaRegistry(), data);
        var keys = Sorted(reg.Keys());
        Put("register.keys", keys);
        Put("register.hooks", L(reg.Keys().OrderBy(x => x, StringComparer.Ordinal).Select(k =>
            (object)new List<object> { k, Sorted(reg.Get(k).Keys) })));
        Put("register.warnings", L(reg.warnings.Cast<object>()));

        for (int i = 0; i < cases.Count; i++)
        {
            var c = cases[i];
            var key = c["key"] as string;
            bool effect = Json.Truthy(c["effect"]);
            var desc = (Dictionary<string, object>)c["desc"];
            var evDesc = desc.TryGetValue("ev", out var evv) ? evv as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal);
            var regKey = effect ? "effect:" + key
                : "item:" + MatchBuiltinMeta.ItemKey(KitShared.Get(KitShared.Get(evDesc, "item"), "id") as string);
            var handler = reg.Get(regKey);
            var hooks = handler != null ? Sorted(handler.Keys) : new List<object>();
            var ctx = BuildBuiltinCtx(desc, gd, data);
            var ev = (Dictionary<string, object>)Json.Parse(JsonSerializer.Serialize(evDesc));
            var hook = c["hook"] as string;
            try
            {
                if (handler != null && handler.TryGetValue(hook, out var fnObj)
                    && fnObj is Action<IBuiltinMetaCtx, Dictionary<string, object>> fn)
                    fn(ctx, ev);
                Put("case." + i, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = regKey, ["hooks"] = hooks, ["hook"] = hook, ["log"] = ctx.log, ["ev"] = ev,
                });
            }
            catch (Exception e)
            {
                Put("case." + i, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = regKey, ["error"] = e.Message,
                });
            }
        }

        int n = 0;
        foreach (var item in r.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchbuiltinmeta." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchbuiltinmeta." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            n++;
        }
        Console.WriteLine("matchbuiltinmeta 对拍 " + n + " 项");
    }

    static FakeBuiltinCtx BuildBuiltinCtx(Dictionary<string, object> desc, IMatchGameData gd, Dictionary<string, object> data)
    {
        var ctx = new FakeBuiltinCtx
        {
            gd = gd,
            data = data,
            rng = Rng.Create(Json.Num(desc.TryGetValue("seed", out var s) ? s : 5)),
            source = desc.TryGetValue("source", out var src) ? src as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal)
                : new Dictionary<string, object>(StringComparer.Ordinal),
            shopLevel = Json.Num(desc.TryGetValue("shopLevel", out var sl) ? sl : 3),
            failPromote = Json.Truthy(desc.TryGetValue("failPromote", out var fp) ? fp : null),
            failUpgrade = Json.Truthy(desc.TryGetValue("failUpgrade", out var fu) ? fu : null),
        };
        foreach (var x in ((List<object>)(desc.TryGetValue("rolls", out var rl) ? rl : new List<object>())).OfType<string>())
            ctx.rolls.Enqueue(x);
        foreach (var x in ((List<object>)(desc.TryGetValue("grantFail", out var gf) ? gf : new List<object>())).OfType<string>())
            ctx.grantFail.Add(x);
        foreach (var x in ((List<object>)(desc.TryGetValue("pieceBonds", out var pb) ? pb : new List<object>())).OfType<string>())
            ctx.pieceBondList.Add(x);
        foreach (var kv in (Dictionary<string, object>)(desc.TryGetValue("counters", out var ct) ? ct : new Dictionary<string, object>(StringComparer.Ordinal)))
            ctx.counters[kv.Key] = Json.Num(kv.Value);
        foreach (var x in ((List<object>)(desc.TryGetValue("board", out var bd) ? bd : new List<object>())).OfType<Dictionary<string, object>>())
            ctx.board.Add(x);
        foreach (var x in ((List<object>)(desc.TryGetValue("hand", out var hd) ? hd : new List<object>())).OfType<Dictionary<string, object>>())
            ctx.hand.Add(x);
        foreach (var x in ((List<object>)(desc.TryGetValue("temp", out var tp) ? tp : new List<object>())).OfType<Dictionary<string, object>>())
            ctx.temp.Add(x);
        foreach (var kv in (Dictionary<string, object>)(desc.TryGetValue("pieces", out var pc) ? pc : new Dictionary<string, object>(StringComparer.Ordinal)))
            ctx.pieces[kv.Key] = kv.Value as Dictionary<string, object>;
        foreach (var x in ((List<object>)(desc.TryGetValue("shopSlots", out var ss) ? ss : new List<object>())))
            ctx.shopSlots.Add(x as Dictionary<string, object>);
        foreach (var t in ((List<object>)(desc.TryGetValue("teammates", out var tm) ? tm : new List<object>())).OfType<Dictionary<string, object>>())
        {
            var mate = new FakeBuiltinMate { PlayerId = t["playerId"] as string, log = ctx.log };
            mate.grant = !(t.TryGetValue("grant", out var gv) && gv is bool gb && !gb);
            if (t.TryGetValue("bondCounts", out var bc) && bc is Dictionary<string, object> bcd)
                foreach (var kv in bcd) mate.bondCounts[kv.Key] = Json.Num(kv.Value);
            ctx.mates.Add(mate);
        }
        foreach (var x in ((List<object>)(desc.TryGetValue("players", out var pl) ? pl : new List<object>())).OfType<string>())
        {
            var m = new FakeBuiltinMate { PlayerId = x, log = ctx.log, label = "player" };
            ctx.playerMap[x] = m;
        }
        return ctx;
    }
}
