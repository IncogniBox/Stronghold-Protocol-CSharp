// Stronghold.Sim.Parity / ModComponentsParity.cs
//
// public/js/ui/modComponents.js 的纯逻辑对拍：注册表、包裹链求值、失败隔离与报告去重。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareModComponents(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            CheckStr("modcomponents.ids",
                Canon(ModComponents.MOD_COMPONENT_IDS.Cast<object>().ToList()),
                Canon(FromJson(c.GetProperty("ids"))));
            CheckStr("modcomponents.modes",
                Canon(ModComponents.MOD_WRAP_MODES.Cast<object>().ToList()),
                Canon(FromJson(c.GetProperty("modes"))));
            n += 2;

            var results = new List<object>();
            foreach (var cs in c.GetProperty("spec").GetProperty("cases").EnumerateArray())
            {
                string name = cs.GetProperty("component").GetString();
                ModComponents.ClearComponentWraps();
                var reports = new List<object>();
                var table = new Dictionary<string, List<ModComponents.Link>>(StringComparer.Ordinal);
                foreach (var s in cs.GetProperty("sets").EnumerateArray())
                {
                    string id = s.GetProperty("id").GetString();
                    if (s.GetProperty("links").ValueKind == JsonValueKind.String)
                    {
                        table[id] = null; // 非数组项：交换进来也会被忽略
                        continue;
                    }
                    var links = new List<ModComponents.Link>();
                    foreach (var w in s.GetProperty("links").EnumerateArray())
                    {
                        string mode = w.GetProperty("mode").GetString();
                        string kind = w.GetProperty("wrap").GetString();
                        string tag = w.TryGetProperty("tag", out var tg) && tg.ValueKind == JsonValueKind.String
                            ? tg.GetString() : null;
                        var link = new ModComponents.Link
                        {
                            Component = id,
                            Pack = w.GetProperty("pack").GetString(),
                            Panel = w.GetProperty("panel").GetString(),
                            Mode = mode,
                            MakeCtx = props => new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["component"] = id, ["props"] = props, ["tag"] = tag,
                            },
                            Report = (code, msg) => reports.Add(new List<object> { code, msg }),
                        };
                        switch (kind)
                        {
                            case "tag":
                                link.Wrap = ctx =>
                                {
                                    var d = (Dictionary<string, object>)ctx;
                                    return new Func<object, object>(orig =>
                                        ModComponents.WrapVNode(d["tag"], orig, d["props"]));
                                };
                                break;
                            case "throws":
                                link.Wrap = (Func<object, object>)(ctx => { throw new Exception("boom " + tag); });
                                break;
                            case "nonfn":
                                link.Wrap = ctx => 42.0;
                                break;
                            case "renderThrows":
                                link.Wrap = ctx => new Func<object, object>(orig =>
                                {
                                    throw new Exception("render " + tag);
                                });
                                break;
                            case "rendersNull":
                            case "rendersUndefined":
                                link.Wrap = ctx => new Func<object, object>(orig => null);
                                break;
                            default:
                                link.Wrap = ctx => new Func<object, object>(orig =>
                                    new Dictionary<string, object>(StringComparer.Ordinal)
                                    {
                                        ["__wrap"] = "plain", ["orig"] = orig,
                                    });
                                break;
                        }
                        links.Add(link);
                    }
                    table[id] = links;
                }

                bool sig = ModComponents.SetComponentWraps(table);
                bool sigAgain = ModComponents.SetComponentWraps(table);
                bool known = ModComponents.MOD_COMPONENT_IDS.Contains(name);
                object props = FromJson(cs.GetProperty("props"));
                string out1 = "n/a", out2 = "n/a";
                if (known)
                {
                    var comp = ModComponents.ModComponent(name,
                        (Func<object, object>)(p => ModComponents.ImplVNode(p)));
                    out1 = Canon(comp(props));
                    out2 = Canon(comp(props));
                }
                var wrappedAfter = ModComponents.WrappedComponentIds();
                var linksAfter = ModComponents.ComponentWrapLinks(name);
                bool sigEmpty = ModComponents.SetComponentWraps(
                    new Dictionary<string, List<ModComponents.Link>>(StringComparer.Ordinal));
                var wrappedEmpty = ModComponents.WrappedComponentIds();

                results.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["sig"] = sig, ["sigAgain"] = sigAgain, ["sigEmpty"] = sigEmpty,
                    ["out1"] = out1, ["out2"] = out2, ["reported"] = reports,
                    ["wrapped"] = wrappedAfter, ["links"] = linksAfter, ["wrappedEmpty"] = wrappedEmpty,
                });
            }
            CheckStr("modcomponents.cases", Canon(results), c.GetProperty("out").GetString());
            n++;

            var bad = new List<object>();
            foreach (var b in c.GetProperty("spec").GetProperty("bad").EnumerateArray())
            {
                string id = b[0].GetString();
                string kind = b[1].GetString();
                object impl = kind == "fn"
                    ? (object)(Func<object, object>)(p => ModComponents.ImplVNode(p))
                    : kind == "number" ? (object)5.0 : null;
                try
                {
                    ModComponents.ModComponent(id, impl);
                    bad.Add("ok");
                }
                catch (Exception e)
                {
                    bad.Add(e.Message);
                }
            }
            CheckStr("modcomponents.bad", Canon(bad), Canon(FromJson(c.GetProperty("bad"))));
            n++;
        }
        Console.WriteLine("modcomponents 对拍 " + n + " 项");
        return n;
    }
}
