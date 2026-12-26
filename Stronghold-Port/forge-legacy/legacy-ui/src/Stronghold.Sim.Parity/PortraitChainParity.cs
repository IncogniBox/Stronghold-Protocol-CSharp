// Stronghold.Sim.Parity / PortraitChainParity.cs
//
// public/js/ui/portraitChain.js 的纯逻辑对拍：解析链、外观提供者、换装选择、ownPicksVerdict、
// 时装模型与持久化口。脚本顺序与 tools/dump-portraitchain.mjs 完全一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePortraitChain(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            object m = FromJson(spec.GetProperty("m"));
            var chess = (Dictionary<string, object>)FromJson(spec.GetProperty("chess"));
            Dictionary<string, object> Ch(string k) => (Dictionary<string, object>)chess[k];

            var outs = new List<object>();
            void Emit(object v) => outs.Add(v);
            string Ent(Dictionary<string, object> c2, PortraitOpts o = null) => PortraitChain.PortraitEntry(m, c2, o);

            Emit(PortraitChain.PortraitEntry(null, Ch("base")));
            Emit(Ent(Ch("base")));
            Emit(Ent(Ch("golden")));
            Emit(Ent(Ch("base"), new PortraitOpts { variant = "elite" }));
            Emit(Ent(Ch("suffixB2")));
            Emit(Ent(Ch("suffixB1")));
            Emit(Ent(Ch("exact2")));
            Emit(Ent(Ch("unknown")));
            Emit(Ent(Ch("unknown"), new PortraitOpts { lookup = (k, cid, id) => KitShared.M("portrait", "/hook/P.png") }));
            Emit(Ent(Ch("unknown"), new PortraitOpts { lookup = (k, cid, id) => throw new Exception("x") }));
            Emit(Ent(Ch("noAssets")));
            Emit(Ent(Ch("base"), new PortraitOpts { kind = "avatar" }));
            Emit(Ent(Ch("golden"), new PortraitOpts { kind = "avatar" }));
            Emit(Ent(Ch("charZ")));
            Emit(Ent(Ch("charZ"), new PortraitOpts { kind = "avatar" }));
            Emit(Ent(null));
            Emit(PortraitChain.PortraitUrlOf(m, Ch("golden")));
            Emit(PortraitChain.AvatarUrlOf(m, Ch("base")));

            // ---- 外观提供者 ----
            PortraitChain.AppearanceLookup provider = (kind, charId, id) =>
            {
                if (id == "charX") return KitShared.M(kind == "avatar" ? "avatar" : "portrait", "mod://" + kind + "/" + charId);
                if (id == "charA") return KitShared.M("portrait", "mod://p/A", "avatar", "mod://a/A");
                if (id == "boom") throw new Exception("boom");
                return null;
            };
            Emit(PortraitChain.SetAppearanceLookup(provider));
            Emit(PortraitChain.SetAppearanceLookup(provider));
            Emit(Ent(Ch("prov")));
            Emit(Ent(Ch("prov"), new PortraitOpts { kind = "avatar" }));
            Emit(Ent(Ch("prov"), new PortraitOpts { skins = false }));
            Emit(Ent(Ch("golden")));
            Emit(Ent(Ch("suffixB2")));
            Emit(Ent(Ch("boom")));
            Emit(Ent(Ch("unknown")));
            Emit(PortraitChain.SetAppearanceFirst(false));
            Emit(Ent(Ch("base")));
            Emit(PortraitChain.SetAppearanceFirst(true));
            Emit(PortraitChain.AppearanceFirstEnabled());
            Emit(ReferenceEquals(PortraitChain.CurrentAppearanceLookup(), provider));
            PortraitChain.ClearAppearanceLookup();
            Emit(PortraitChain.CurrentAppearanceLookup() == null);

            // ---- 换装 ----
            PortraitChain.SetMyPlayerId("p1");
            PortraitChain.SetOwnAppearance(KitShared.M(
                "charA", KitShared.M("skinId", "s1"),
                "bad", KitShared.M("nope", 1.0),
                "charB", KitShared.M("avatar", "av")));
            Emit(PortraitChain.GetOwnAppearance());
            Emit(Ent(Ch("base")));
            Emit(Ent(Ch("base"), new PortraitOpts { ownerGiven = true, owner = null }));
            Emit(Ent(Ch("base"), new PortraitOpts { ownerGiven = true, owner = "p1" }));
            Emit(Ent(Ch("base"), new PortraitOpts { ownerGiven = true, owner = "p2" }));
            PortraitChain.SetPeerAppearance("p2", KitShared.M("charA", KitShared.M("skinId", "s2")));
            Emit(Ent(Ch("base"), new PortraitOpts { ownerGiven = true, owner = "p2" }));
            Emit(Ent(Ch("base"), new PortraitOpts { ownerGiven = true, owner = "p2", kind = "avatar" }));
            Emit(PortraitChain.AppearancePickFor("charA"));
            Emit(PortraitChain.AppearancePickFor((string)null, "charA"));
            Emit(PortraitChain.AppearancePickFor("p2", "charA"));
            Emit(PortraitChain.MergeOwnAppearance(KitShared.M("charA", null, "charZ", KitShared.M("skinId", "s1"))));
            Emit(PortraitChain.GetOwnAppearance());
            Emit(PortraitChain.OwnPicksVerdict(null, KitShared.M("charA", KitShared.M("skinId", "s1"))));
            Emit(PortraitChain.OwnPicksVerdict(KitShared.M("charA", KitShared.M("skinId", "s1")),
                KitShared.M("charA", KitShared.M("skinId", "s1"))));
            Emit(PortraitChain.OwnPicksVerdict(KitShared.M("charA", KitShared.M("skinId", "s1")), null));
            Emit(PortraitChain.OwnPicksVerdict(KitShared.M("charA", KitShared.M("skinId", "s1")),
                KitShared.M("charA", KitShared.M("skinId", "s1"), "charB", KitShared.M("avatar", "x"))));
            Emit(PortraitChain.OwnPicksVerdict(KitShared.M("charA", KitShared.M("skinId", "s1")), null, 0));

            // ---- 时装模型 ----
            PortraitChain.SetOwnAppearance(KitShared.M("charA", KitShared.M("skinId", "s1")));
            Emit(PortraitChain.AppearanceSpineFor("charA", false, m));
            Emit(PortraitChain.AppearanceSpineFor("charA", true, m));
            PortraitChain.SetOwnAppearance(KitShared.M("charA", KitShared.M("skinId", "s2")));
            Emit(PortraitChain.AppearanceSpineFor("charA", false, m));
            PortraitChain.SetOwnAppearance(KitShared.M("charB", KitShared.M("avatar", "av")));
            Emit(PortraitChain.AppearanceSpineFor("charB", false, m));

            // ---- 持久化口 ----
            object lastSaved = null;
            Emit(PortraitChain.SetOwnAppearanceStore(
                () => KitShared.M("charB", KitShared.M("skinId", "s1")),
                v => lastSaved = v));
            Emit(PortraitChain.GetOwnAppearance());
            PortraitChain.SetOwnAppearance(KitShared.M("charA", KitShared.M("skinId", "s1")));
            Emit(PortraitChain.GetOwnAppearance());
            Emit(lastSaved);
            PortraitChain.SetOwnAppearance(null);
            Emit(PortraitChain.GetOwnAppearance());
            Emit(lastSaved);
            Emit(PortraitChain.SetOwnAppearanceStore(null, null));

            // ---- 别人的头像 ----
            PortraitChain.SetPeerAvatar("p2", "data:img");
            Emit(PortraitChain.PeerAvatarOf("p2"));
            Emit(PortraitChain.PeerAvatarOf("p1"));
            PortraitChain.ClearPeerAvatars();
            Emit(PortraitChain.PeerAvatarOf("p2"));

            CheckStr("portraitchain", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("portrait chain pure: " + n + " 项");
        return n;
    }
}
