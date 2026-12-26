// Stronghold.Sim.Parity / MatchPlayerDiyParity.cs
//
// server/match/player/diy.js 的对拍（setDiy / 数据视图 / 自选库存 / 抽签条目 / diyPickOf）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeDiyGd : IMatchGameData
    {
        public Dictionary<string, object> raw;
        readonly Dictionary<string, int> slotTier = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly IDiyData data;
        public FakeDiyGd(Dictionary<string, object> raw, IDiyData data)
        {
            this.raw = raw;
            this.data = data;
            foreach (var id in Diy.DiySlotIds(data))
            {
                var slot = Diy.DiySlot(id, data);
                if (slot != null) slotTier[id] = (int)slot.tier;
            }
        }
        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => _base.ModeInactiveBonds;
        public List<string> BondIds => _base.BondIds;
        public Dictionary<string, object> Bond(string id) => _base.Bond(id);
        public List<string> VisibleChess => _base.VisibleChess;
        public Dictionary<string, object> Chess(string id)
            => id != null && KitShared.Get(raw, "chess") is Dictionary<string, object> c
                && c.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;
        public Dictionary<string, object> Token(string id) => null;
        public int PoolCopies(string id) => id != null && slotTier.TryGetValue(id, out var t) ? (t >= 6 ? 5 : 8) : 1;
        public int TierOf(string id) => id != null && slotTier.TryGetValue(id, out var t) ? t : 1;
        public List<string> ShopItemsByTier(int tier) => _base.ShopItemsByTier(tier);
        public Dictionary<string, object> Item(string id) => null;
        public int? ItemPoolCopies(string id) => null;
        public bool IsGolden(string id) => false;
        public string BaseIdOf(string id) => id;
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => raw;
        public Dictionary<string, object> StandIn(string chessId) => null;
        public string MorphPairing => "official";
        /// <summary>`gd.bondsExclude`（非规程：每条盟约都被禁才算被禁）。</summary>
        public bool BondsExclude(Dictionary<string, object> rec, HashSet<string> off)
        {
            var bonds = KitShared.Get(rec, "bonds") as List<object> ?? new List<object>();
            return bonds.Count > 0 && bonds.All(b => b is string s && off != null && off.Contains(s));
        }
    }

    sealed class FakeDiyHost : IMatchHost
    {
        int _uid;
        public readonly List<object> log = new List<object>();
        public IMatchGameData gd;
        public int Round { get; set; } = 1;
        public string Phase { get; set; } = "PREP";
        public string RoomCode => "R1";
        public int NextUid() => ++_uid;
        public void Warn(string message) => log.Add(KitShared.L("warn", message));
        public bool IsKittedChar(string charId) => true;
    }

    static void CompareMatchPlayerDiy(string path, string root)
    {
        var rawChess = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", "chess.json")))
            as Dictionary<string, object> ?? new Dictionary<string, object>();
        var rawBackups = Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", "backups.json")))
            as Dictionary<string, object> ?? new Dictionary<string, object>();
        var raw = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["chess"] = rawChess,
            ["backups"] = rawBackups,
        };
        var data = new DiyData { chess = rawChess, backups = rawBackups };
        var slotIds = Diy.DiySlotIds(data);
        string slotA = slotIds.Count > 0 ? slotIds[0] : null;
        string slotB = slotIds.Count > 1 ? slotIds[1] : slotA;

        Dictionary<string, object> PickOf(string slotId)
        {
            var slot = Diy.DiySlot(slotId, data);
            var prototypes = KitShared.Get(KitShared.Get(rawBackups, "diy") as Dictionary<string, object>, "prototypes")
                as Dictionary<string, object>;
            var list = KitShared.Get(prototypes, ((int)slot.tier).ToString()) as List<object>;
            var proto = list != null && list.Count > 0 ? list[0] as string : null;
            if (proto == null) return null;
            var lk = Diy.LockedSelection(data, slot.tier, proto);
            if (lk == null) return null;
            return KitShared.M("charId", proto, "skillIndex", lk.Value.skillIndex, "uniEquipId", lk.Value.uniEquipId);
        }
        var pickA = PickOf(slotA);
        var pickB = PickOf(slotB);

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

        (MatchPlayerState st, FakeDiyHost host) Make(bool isBot = false)
        {
            var gd = new FakeDiyGd(raw, data);
            var host = new FakeDiyHost { gd = gd };
            var st = new MatchPlayerState
            {
                m = host,
                gd = gd,
                isBot = isBot,
                playerId = "p1",
                seat = 0,
            };
            st.diy = new Dictionary<string, object>(StringComparer.Ordinal);
            st.diyBanned = new List<string>();
            st.diyStock = null;
            st.shop = KitShared.M("level", 6.0, "upgradePrice", 3.0, "slots", new List<object>(),
                "frozen", false, "freeRefreshes", 0.0);
            st._diyRecords = new JsMap<Dictionary<string, object>>();
            return (st, host);
        }

        object Brief(Dictionary<string, object> rec)
            => rec == null ? null : KitShared.M(
                "id", KitShared.Get(rec, "chessId") ?? KitShared.Get(rec, "id"),
                "charId", KitShared.Get(rec, "charId"),
                "diyFor", KitShared.Get(rec, "diyFor"),
                "isDiy", MatchBoard.Truthy(KitShared.Get(rec, "isDiy")),
                "tier", KitShared.Get(rec, "tier"),
                "position", KitShared.Get(rec, "position"),
                "name", KitShared.Get(rec, "name"));

        // ---- setDiy：拒绝分支 ----------------------------------------------------------------------------------------
        {
            var (bot, _) = Make(isBot: true);
            Put("set.bot", bot.SetDiy(new Dictionary<string, object> { [slotA] = pickA },
                _ => true));
            var (bad, badHost) = Make();
            Put("set.bad", bad.SetDiy("nope", _ => true));
            Put("set.badLog", new List<object>(badHost.log)); badHost.log.Clear();
            Put("set.empty", bad.SetDiy(new Dictionary<string, object>(), _ => true));
            Put("set.emptyDiy", bad.diy);
        }

        // ---- setDiy：有效选择 + 数据视图 -----------------------------------------------------------------------------
        {
            var (st, _) = Make();
            Put("set.ok", st.SetDiy(new Dictionary<string, object> { [slotA] = pickA, [slotB] = pickB }, _ => true));
            Put("set.diy", st.diy);
            Put("set.records", st._diyRecords.Keys.Cast<object>().ToList());
            var sl = Diy.DiySlot(slotA, data);
            Put("view.base", Brief(st.gd.Chess(sl.baseId)));
            Put("view.golden", Brief(st.gd.Chess(sl.goldenId)));
            Put("view.other", Brief(st.gd.Chess("char_002_amiya")));
            var tokens = KitShared.Get(rawBackups, "tokens") as Dictionary<string, object> ?? new Dictionary<string, object>();
            var firstToken = tokens.Keys.FirstOrDefault() ?? "nope";
            var tokRec = st.gd.Token(firstToken);
            Put("view.token", tokRec == null ? null : KitShared.M(
                "name", KitShared.Get(tokRec, "name"), "deployLimit", KitShared.Get(tokRec, "deployLimit")));
            Put("pick.base", st.DiyPickOf(sl.baseId));
            Put("pick.golden", st.DiyPickOf(sl.goldenId));
            Put("pick.other", st.DiyPickOf("nope"));
            Put("placeable", st.gd.PlaceableTokens(sl.baseId, KitShared.M("potential", 6.0)).Cast<object>().ToList());
        }

        // ---- 自选库存 ------------------------------------------------------------------------------------------------
        {
            var (st, _) = Make();
            st.SetDiy(new Dictionary<string, object> { [slotA] = pickA, [slotB] = pickB }, _ => true);
            var recA = st._diyRecords.Get(Diy.DiySlot(slotA, data).baseId);
            var allOff = new HashSet<string>((KitShared.Get(recA, "bonds") as List<object> ?? new List<object>())
                .OfType<string>(), StringComparer.Ordinal);
            st.InitDiyStock(allOff);
            Put("stock.banned", KitShared.M("banned", st.diyBanned.Cast<object>().ToList(),
                "snap", st.diyStock.Snapshot().ToDictionary(kv => kv.Key, kv => (object)(double)kv.Value, StringComparer.Ordinal)));

            var (s2, _) = Make();
            s2.SetDiy(new Dictionary<string, object> { [slotA] = pickA, [slotB] = pickB }, _ => true);
            s2.InitDiyStock(new HashSet<string>(StringComparer.Ordinal));
            Put("stock.all", KitShared.M("banned", s2.diyBanned.Cast<object>().ToList(),
                "snap", s2.diyStock.Snapshot().ToDictionary(kv => kv.Key, kv => (object)(double)kv.Value, StringComparer.Ordinal)));
            string baseA = Diy.DiySlot(slotA, data).baseId;
            Put("stock.caps", new List<object> { (double)s2.diyStock.Cap(baseA), (double)s2.diyStock.Left(baseA) });
            Put("stock.has", new List<object> { s2.diyStock.Has(baseA), s2.diyStock.Has("nope") });
            Put("stock.take", new List<object>
            {
                (double)s2.diyStock.Take(baseA, 2), (double)s2.diyStock.Left(baseA),
                (double)s2.diyStock.Give(baseA, 99), (double)s2.diyStock.Left(baseA),
            });
            Put("stock.poolOf", ReferenceEquals(s2.PoolOf(baseA), s2.diyStock));
        }

        // ---- 抽签条目 ------------------------------------------------------------------------------------------------
        {
            var (st, _) = Make();
            st.SetDiy(new Dictionary<string, object> { [slotA] = pickA, [slotB] = pickB }, _ => true);
            st.InitDiyStock(new HashSet<string>(StringComparer.Ordinal));
            st.shop["level"] = 4.0;
            var low = st.DiyRollEntries();
            Put("entries.low", low == null ? null : low.Select(kv => (object)kv.Key).ToList());
            st.shop["level"] = 6.0;
            var high = st.DiyRollEntries();
            Put("entries.high", high == null ? null : high.Select(kv => (object)kv.Key).ToList());
            var stock = st.DiyStockEntries();
            Put("entries.stock", stock == null ? null : stock.Select(kv => (object)kv.Key).ToList());
            st.diyStock.Take(Diy.DiySlot(slotA, data).baseId, 999, true);
            var drained = st.DiyRollEntries();
            Put("entries.drained", drained == null ? null : drained.Select(kv => (object)kv.Key).ToList());
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayerdiy." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayerdiy." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayerdiy 对拍 " + n + " 项");
    }
}
