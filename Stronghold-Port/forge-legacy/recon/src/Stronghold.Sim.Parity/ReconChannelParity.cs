// Stronghold.Sim.Parity / ReconChannelParity.cs
//
// server/match/match/reconChannel.js 的对拍：共享池、事件广播 / 分区收件箱、去重回血、共享血池适配器。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareReconChannel(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);
        void Put(string name, object value) => got[name] = value;

        var ch = new ReconChannel(
            KitShared.M("p1", 0.0, "p2", 1.0, "p3", 1.0, "bad", 1.5, "neg", -2.0),
            KitShared.M(
                "ama", KitShared.M("maxHp", 100.0),
                "core", KitShared.M("maxHp", 50.0, "hp", 20.0),
                "zero", KitShared.M("maxHp", 0.0),
                "nan", KitShared.M("maxHp", "x")));

        object PoolSnap() => ch.pools.OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .ToDictionary(kv => kv.Key, kv => (object)KitShared.M("hp", kv.Value.hp, "maxHp", kv.Value.maxHp),
                StringComparer.Ordinal);
        object EntrySnap(Dictionary<string, object> e) => KitShared.M(
            "kind", KitShared.Get(e, "kind"), "data", KitShared.Get(e, "data"),
            "area", KitShared.Get(e, "area"), "seq", KitShared.Get(e, "seq"));
        object Snap() => KitShared.M(
            "pools", PoolSnap(),
            "log", ch.log.Select(EntrySnap).Cast<object>().ToList(),
            "queues", ch.queues.OrderBy(kv => kv.Key)
                .ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value.Select(EntrySnap).Cast<object>().ToList(),
                    StringComparer.Ordinal));

        Put("ch.init", Snap());
        Put("ch.areas", KitShared.M("p1", (double)ch.AreaOf("p1"), "p3", (double)ch.AreaOf("p3"),
            "zz", (double)ch.AreaOf("zz"), "nil", (double)ch.AreaOf(null)));
        Put("ch.pool", KitShared.M(
            "ama", PoolOf(ch, "ama"), "core", PoolOf(ch, "core"), "none", null,
            "zero", PoolOf(ch, "zero"), "nan", PoolOf(ch, "nan")));

        Put("ch.damage", new object[]
        {
            ch.Damage("ama", 30), ch.Damage("ama", 0), ch.Damage("nope", 5),
            ch.Damage("ama", 80), ch.Damage("ama", 1),
        }.ToList());
        Put("ch.afterDamage", Snap());
        Put("ch.setHp", new object[]
        {
            ch.SetHp("core", 999), ch.SetHp("core", -5), ch.SetHp("core", double.NaN), ch.SetHp("nope", 5),
        }.ToList());
        Put("ch.heal", new object[]
        {
            ch.Heal("core", 10), ch.Heal("core", 999), ch.Heal("ama", 5), ch.Heal("nope", 5),
        }.ToList());
        Put("ch.afterHeal", Snap());

        ch.Emit("ping");
        ch.Emit("only1", KitShared.M("a", 1.0), 1);
        ch.Emit("only9", null, 9);
        Put("ch.emit", Snap());
        Put("ch.drain1", ch.Drain(1).Select(EntrySnap).Cast<object>().ToList());
        Put("ch.drain1b", (double)ch.Drain(1).Count);
        Put("ch.drainBad", (double)ch.Drain("x").Count);
        Put("ch.drain0", ch.Drain(0).Select(e => (object)KitShared.Get(e, "kind")).ToList());
        Put("ch.afterDrain", Snap());

        Put("ch.healOnce", new object[]
        {
            ch.HealOnce("core", 5, 10), ch.HealOnce("core", 5, 10.2), ch.HealOnce("core", 5, 11),
            ch.HealOnce("core", 5, double.NaN), ch.HealOnce("nope", 5, 1),
        }.ToList());
        Put("ch.afterHealOnce", Snap());

        // 共享血池适配器
        var ch2 = new ReconChannel(null, KitShared.M(
            "ama", KitShared.M("maxHp", 100.0, "hp", 40.0),
            "core", KitShared.M("maxHp", 10.0)));
        var hits = new List<object>();
        var bp = new ChannelBossPool(ch2, "ama", (pid, d) => hits.Add(KitShared.L(pid, d)));
        Put("bp.init", KitShared.M("maxHp", bp.MaxHp, "hp", bp.Hp));
        Put("bp.damage", new object[]
        {
            bp.Damage("p1", 15), bp.Damage("p2", 0), bp.Damage(null, 10), bp.Damage("p1", 999), bp.Damage("p2", 1),
        }.ToList());
        Put("bp.after", KitShared.M(
            "maxHp", bp.MaxHp, "hp", bp.Hp,
            "byPlayer", bp.byPlayer.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => (object)kv.Value, StringComparer.Ordinal),
            "hits", hits,
            "pools", ch2.pools.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => (object)KitShared.M("hp", kv.Value.hp, "maxHp", kv.Value.maxHp),
                    StringComparer.Ordinal)));
        var missing = new ChannelBossPool(ch2, "nope");
        Put("bp.missing", KitShared.M("maxHp", missing.MaxHp, "hp", missing.Hp, "damage", missing.Damage("p1", 5)));

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("reconchannel." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("reconchannel." + name + " got=" + have + " want=" + want);
            n++;
        }
        Console.WriteLine("reconchannel 对拍 " + n + " 项");
    }

    static object PoolOf(ReconChannel ch, string key)
    {
        var p = ch.PoolOf(key);
        return p == null ? null : KitShared.M("hp", p.hp, "maxHp", p.maxHp);
    }
}
