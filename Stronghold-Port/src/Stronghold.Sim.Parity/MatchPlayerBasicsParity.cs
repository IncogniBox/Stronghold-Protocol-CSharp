// Stronghold.Sim.Parity / MatchPlayerBasicsParity.cs
//
// server/match/player/basics.js 的对拍：座位标志 / 计数、临时区到期、loadout、补位、部署地图与撤离。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeBasicsGd : IMatchGameData
    {
        public Dictionary<string, object> chess;
        public Dictionary<string, object> standIns = new Dictionary<string, object>(StringComparer.Ordinal);
        readonly FakePoolGd _base = new FakePoolGd();

        public int Difficulty => _base.Difficulty;
        public void Bans(out int core, out int addon) => _base.Bans(out core, out addon);
        public HashSet<string> ModeInactiveBonds => _base.ModeInactiveBonds;
        public List<string> BondIds => _base.BondIds;
        public Dictionary<string, object> Bond(string id) => _base.Bond(id);
        public List<string> VisibleChess => _base.VisibleChess;
        public Dictionary<string, object> Chess(string id) => id != null && chess.TryGetValue(id, out var c) ? c as Dictionary<string, object> : null;
        public int PoolCopies(string id) => _base.PoolCopies(id);
        public int TierOf(string id) => _base.TierOf(id);
        public List<string> ShopItemsByTier(int tier) => _base.ShopItemsByTier(tier);
        public Dictionary<string, object> Item(string id) => _base.Item(id);
        public int? ItemPoolCopies(string id) => _base.ItemPoolCopies(id);
        public bool IsGolden(string id) => _base.IsGolden(id);
        public string BaseIdOf(string id) => _base.BaseIdOf(id);
        public List<Dictionary<string, object>> PlaceableTokens(string chessId, Dictionary<string, object> loadout)
            => new List<Dictionary<string, object>>();
        public int DeployCap => 8;
        public object Raw => KitShared.M("chess", chess, "backups", new Dictionary<string, object>());
        public Dictionary<string, object> StandIn(string chessId)
            => chessId != null && standIns.TryGetValue(chessId, out var s) ? s as Dictionary<string, object> : null;
    }

    sealed class FakeBasicsHost : IMatchHost
    {
        int _uid;
        public int Round { get; set; } = 3;
        public string Phase { get; set; } = "PREP";
        public string Field = "normal";
        public readonly List<object> toasts = new List<object>();
        public int NextUid() => ++_uid;
        public string DeployFieldOf(MatchPlayerState ps) => Field;
        public Dictionary<string, string> DeployMapFor(MatchPlayerState ps, string field)
            => new Dictionary<string, string>(StringComparer.Ordinal) { ["10,4"] = "melee", ["9,2"] = "ranged" };
        public void Toast(MatchPlayerState ps, string kind, object message) => toasts.Add(KitShared.L(kind, message));
    }

    static void CompareMatchPlayerBasics(string root, string path)
    {
        var chess = (Dictionary<string, object>)Json.Parse(File.ReadAllText(
            Path.Combine(root, "reference", "app", "data", "chess.json")));
        var chessIds = chess.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
        bool IsPlain(string id)
        {
            var c = chess[id] as Dictionary<string, object>;
            bool T(object v) => MatchBoard.Truthy(v);
            return !T(KitShared.Get(c, "isGolden")) && !T(KitShared.Get(c, "isDiy"))
                && Equals(KitShared.Get(c, "chessId"), id);
        }
        var normalIds = chessIds.Where(IsPlain).ToList();
        string PositionOf(string id) => ((KitShared.Get(chess[id], "position") as string) ?? "").ToUpperInvariant();
        string meleeId = normalIds.FirstOrDefault(id => PositionOf(id) == "MELEE") ?? normalIds[0];
        string rangedId = normalIds.FirstOrDefault(id => PositionOf(id) == "RANGED") ?? normalIds[1];
        string standInChessId = normalIds.FirstOrDefault(id =>
            KitShared.Get(KitShared.Get(chess[id], "backup"), "charId") is string s && s.Length > 0);

        var gd = new FakeBasicsGd { chess = chess };
        if (standInChessId != null)
            gd.standIns[standInChessId] = KitShared.M("chessId", standInChessId, "baseId", standInChessId,
                "name", "STANDIN", "position", "ALL",
                "skills", KitShared.L(), "talents", KitShared.L(), "modules", KitShared.L());

        var host = new FakeBasicsHost();
        var st = new MatchPlayerState
        {
            m = host, gd = gd, playerId = "p1", prepsEnded = 2, ready = false,
            handSize = 10, tempSize = 5,
        };
        st.hand = Enumerable.Repeat<Dictionary<string, object>>(null, 10).ToList();
        st.temp = Enumerable.Repeat<Dictionary<string, object>>(null, 5).ToList();
        st.LegalHook = (piece, r, c) => !(r == 10 && c == 4);

        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;

        // 标志与计数
        Put("flags.human", KitShared.L(st.IsHumanActive, st.BotControlled));
        st.left = true;
        Put("flags.left", KitShared.L(st.IsHumanActive, st.BotControlled));
        st.left = false; st.autoplay = true;
        Put("flags.autoplay", KitShared.L(st.IsHumanActive, st.BotControlled));
        st.autoplay = false;
        Put("deployCap", (double)st.DeployCap);
        st.deployCapBonus = 3; st.deployCapMin = 12;
        Put("deployCap2", (double)st.DeployCap);
        st.deployCapBonus = 0; st.deployCapMin = 0;
        Put("tempEmpty", KitShared.L(st.TempEmpty));

        // 临时区到期
        var c1 = st.NewPiece("chess", meleeId);
        st.Stow(c1);
        var t1 = st.NewPiece("chess", rangedId);
        while (st.hand.Any(p => p == null)) st.Stow(st.NewPiece("chess", meleeId));
        st.Stow(t1);
        Put("tempDue.now", KitShared.L((double)st.TempDue(t1), (double)st.TempDueNow(), (double)st.prepsEnded));
        st.ready = true;
        Put("tempDue.ready", KitShared.L((double)st.TempDueNow()));
        host.Phase = "COMBAT";
        Put("tempDue.combat", KitShared.L((double)st.TempDueNow()));
        host.Phase = "PREP"; st.ready = false;
        Put("tempDue.missing", (double)st.TempDue(KitShared.M("uid", 999.0)));

        // loadout
        Put("loadout.empty", KitShared.L(st.SetLoadout(new Dictionary<string, object>(StringComparer.Ordinal)),
            new Dictionary<string, object>(st.loadout, StringComparer.Ordinal)));
        Put("loadout.bad", KitShared.L(st.SetLoadout(KitShared.M("nope", KitShared.M("skill", 0.0)))));
        st.isBot = true;
        bool botRes = st.SetLoadout(new Dictionary<string, object>(StringComparer.Ordinal));
        st.isBot = false;
        Put("loadout.bot", botRes);
        Put("loadoutFor", st.LoadoutFor(chess[meleeId] as Dictionary<string, object>));
        var cv = st.CultivationFor(chess[meleeId] as Dictionary<string, object>);
        Put("cultivationFor", cv == null ? null
            : KitShared.M("potential", cv.Value.potential, "cultivate", cv.Value.cultivate));
        Put("cultivationStandIn", st.CultivationFor(KitShared.M("chessId", "x", "isDiy", false)));

        // 补位
        Put("notOwned.bad", KitShared.L(st.SetNotOwned("x")));
        if (standInChessId != null)
        {
            var list = new List<object> { standInChessId, "nope" };
            Put("notOwned.set", KitShared.L(st.SetNotOwned(list), st.standIns.Cast<object>().ToList()));
            var rec = chess[standInChessId] as Dictionary<string, object>;
            Put("standIn.fields", KitShared.L(st.FieldsStandIn(rec),
                st.FieldsStandIn(chess[meleeId] as Dictionary<string, object>), st.FieldsStandIn(null)));
            Put("standIn.fieldRecord", st.FieldRecord(rec));
            Put("standIn.skinCharId", st.SkinCharIdOf(rec));
        }

        // 部署地图与撤离
        var dm = st.DeployMap();
        Put("deployMap.first", KitShared.L(
            dm.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => (object)KitShared.L(kv.Key, kv.Value)).ToList(),
            st._deployField, null));
        host.Field = "bossL";
        var dm2 = st.DeployMap();
        Put("deployMap.field", KitShared.L(ReferenceEquals(dm2, dm), st._deployField,
            null, st._legalityStale));

        var bp = st.NewPiece("chess", meleeId);
        st.board.Set("10,4", bp);
        st.board.Set("9,2", st.NewPiece("token", "tk", KitShared.M("ownerUid", KitShared.Num(KitShared.Get(bp, "uid")))));
        st._legalityStale = true;
        Put("evict.count", (double)st.EvictIllegal());
        Put("evict.state", KitShared.M(
            "board", st.board.Keys.Cast<object>().ToList(),
            "hand", st.hand.Select(p => (object)(p == null ? (object)null : KitShared.Num(KitShared.Get(p, "uid")))).ToList(),
            "temp", st.temp.Select(p => (object)(p == null ? (object)null : KitShared.Num(KitShared.Get(p, "uid")))).ToList(),
            "stale", st._legalityStale,
            "toasts", new List<object>(host.toasts)));
        st.Dirty();
        Put("dirty", true);

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchplayerbasics." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchplayerbasics." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("matchplayerbasics 对拍 " + n + " 项");
    }
}
