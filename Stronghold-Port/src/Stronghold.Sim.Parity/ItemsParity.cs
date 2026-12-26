// Stronghold.Sim.Parity / ItemsParity.cs
//
// content/items/battle.js 的对拍：效果清单 / 属性贡献 / 安装 / 借用 / 浓缩嗅盐 / 茧甲复活。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static void CompareItems(string root, string path)
    {
        var tables = PlayersDataTables(root);
        var ds = new SimData.DataSource(tables, null);
        var ids = ds.rawItems.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        string IdOf(string key) => ids.FirstOrDefault(i => ContentSupport.ItemKeyOf(EnemiesBattle(root), i) == key);

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            object got;
            switch (name)
            {
                case "items.effects":
                {
                    var b = EnemiesBattle(root);
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var id in ids)
                    {
                        var rec = b.data.RawItem(id);
                        outp[id] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["effect"] = ContentItems.HasBattleEffect(b, rec),
                            ["key"] = ContentSupport.ItemKeyOf(b, id),
                        };
                    }
                    got = outp;
                    break;
                }
                case "items.install":
                {
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var id in ids)
                    {
                        var b = EnemiesBattle(root);
                        if (!ContentItems.HasBattleEffect(b, b.data.RawItem(id))) continue;
                        var u = EnemyAlly(b, root, 10, 4);
                        var g = ContentItems.InstallItem(b, u, id);
                        var grants = ContentItems.ItemGrants(b, u).Select(x => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["id"] = x["id"], ["key"] = x["key"], ["lent"] = x["lent"],
                        }).ToList();
                        outp[id] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["grant"] = g == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["id"] = g.id, ["key"] = g.key, ["lent"] = g.lent,
                            },
                            ["grants"] = grants,
                            ["buffs"] = u.buffs.Where(x => x.key != null && x.key.StartsWith("item:", StringComparison.Ordinal))
                                .Select(x => (object)x.key).OrderBy(x => (string)x, StringComparer.Ordinal).ToList(),
                        };
                    }
                    got = outp;
                    break;
                }
                case "items.lend":
                {
                    var b = EnemiesBattle(root);
                    var from = EnemyAlly(b, root, 10, 4);
                    var to = EnemyAlly(b, root, 10, 5);
                    from.items = new List<object>
                    {
                        IdOf("chess_item_3_02_e"), IdOf("chess_item_4_12_e"), IdOf("chess_item_6_05_e"),
                    };
                    int nLend = ContentItems.LendItemEffects(b, from, to, 3, 10);
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["n"] = (double)nLend,
                        ["grants"] = ContentItems.ItemGrants(b, to).Select(x => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["id"] = x["id"], ["key"] = x["key"], ["lent"] = x["lent"], ["until"] = x["until"],
                        }).ToList(),
                    };
                    break;
                }
                case "items.salt":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    ContentItems.InstallItem(b, u, IdOf("chess_item_4_10_e"));
                    var outp = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var status in new[] { "stun", "freeze", "cold", "silence" })
                    {
                        var ctx = new Dictionary<string, object>(StringComparer.Ordinal) { ["target"] = u, ["status"] = status };
                        b.Emit("beforeStatus", ctx);
                        outp[status] = Json.Truthy(ctx.TryGetValue("cancel", out var cv) ? cv : null);
                    }
                    got = outp;
                    break;
                }
                case "items.revive":
                {
                    var b = EnemiesBattle(root);
                    var u = EnemyAlly(b, root, 10, 4);
                    ContentItems.InstallItem(b, u, IdOf("chess_item_4_12_e"));
                    int seq0 = u.deploySeq;
                    b.Kill(u, null);
                    got = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["alive"] = u.alive,
                        ["bumped"] = u.deploySeq != seq0,
                        ["seq"] = (double)u.deploySeq,
                    };
                    break;
                }
                default:
                    Fail("items: 未知场景 " + name);
                    continue;
            }
            CheckStr("items " + name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("items: " + n + " 项");
    }
}
