// Stronghold.Sim.Parity / PanelFlushSchedParity.cs
//
// ui/extensions.js 「什么时候再跑一轮」：flush 再入闸 / subscribe 守卫 / DOM 排队门 / 槽位信号 / syncWrapChains。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelFlushSched(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            switch (name)
            {
                case "panelflushsched": got = RunSchedCases(spec); break;
                case "paneldomsignals": got = RunSignalCases(spec); break;
                case "panelwrapsync": got = RunWrapSyncCases(spec); break;
                default: Fail("panelflushsched: unknown check " + name); got = null; break;
            }
            CheckStr(name, Canon(got), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelflushsched 对拍 " + n + " 项");
        return n;
    }

    static List<object> RunSchedCases(JsonElement spec)
    {
        var outs = new List<object>();
        foreach (var cs in spec.GetProperty("cases").EnumerateArray())
        {
            var sched = new PanelFlushScheduler();
            var o = new List<object>();
            foreach (var op in cs.GetProperty("ops").EnumerateArray())
            {
                string kind = op[0].GetString();
                switch (kind)
                {
                    case "begin":
                        o.Add(sched.Begin() switch
                        {
                            PanelFlushScheduler.BeginAction.Run => "run",
                            PanelFlushScheduler.BeginAction.MarkDirty => "markDirty",
                            _ => "skip",
                        });
                        break;
                    case "end":
                        o.Add(sched.End() ? "again" : "idle");
                        break;
                    case "dispose":
                        sched.Disposed = true;
                        break;
                    case "subscribe":
                        o.Add(sched.Subscribe());
                        break;
                    case "dom":
                        o.Add(sched.OnDomChanged(op[1].GetBoolean(), op[2].GetBoolean())
                            == PanelFlushScheduler.DomAction.Queue ? "queue" : "ignore");
                        break;
                    case "domRan":
                        sched.DomFlushRan();
                        o.Add("ran");
                        break;
                    case "state":
                        o.Add(State(sched));
                        break;
                    default:
                        Fail("panelflushsched: unknown op " + kind);
                        break;
                }
            }
            outs.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["out"] = o, ["state"] = State(sched) });
        }
        return outs;
    }

    static Dictionary<string, object> State(PanelFlushScheduler s)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["disposed"] = s.Disposed,
            ["flushing"] = s.Flushing,
            ["dirty"] = s.Dirty,
            ["subscribed"] = s.Subscribed,
            ["domFlushQueued"] = s.DomFlushQueued,
        };

    static Dictionary<string, object> RunSignalCases(JsonElement spec)
    {
        var nodes = new List<FakeSlotNode>();
        foreach (var nd in spec.GetProperty("nodes").EnumerateArray())
        {
            nodes.Add(new FakeSlotNode
            {
                NodeType = nd.GetProperty("nodeType").GetInt32(),
                MatchesSlot = nd.GetProperty("matches").GetBoolean(),
                QueryFindsSlot = nd.GetProperty("query").GetBoolean(),
            });
        }

        var subtree = new List<object>();
        foreach (var nd in nodes) subtree.Add(PanelDomSignals.SubtreeHasSlot(nd));

        var records = new List<object>();
        foreach (var rc in spec.GetProperty("cases").EnumerateArray())
        {
            var list = new List<ISlotMutation>();
            foreach (var r in rc.EnumerateArray())
            {
                string type = r.GetProperty("type").GetString();
                if (type == "attributes")
                {
                    list.Add(new FakeSlotMutation
                    {
                        Type = "attributes",
                        Target = nodes[r.GetProperty("target").GetInt32()],
                    });
                }
                else
                {
                    var added = new List<ISlotNode>();
                    var removed = new List<ISlotNode>();
                    if (r.TryGetProperty("added", out var ad))
                        foreach (var i in ad.EnumerateArray()) added.Add(nodes[i.GetInt32()]);
                    if (r.TryGetProperty("removed", out var rm))
                        foreach (var i in rm.EnumerateArray()) removed.Add(nodes[i.GetInt32()]);
                    list.Add(new FakeSlotMutation { Type = "childList", AddedNodes = added, RemovedNodes = removed });
                }
            }
            records.Add(PanelDomSignals.HasSlotSignal(list));
        }

        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["subtree"] = subtree,
            ["records"] = records,
        };
    }

    static List<object> RunWrapSyncCases(JsonElement spec)
    {
        var outs = new List<object>();
        foreach (var cs in spec.GetProperty("cases").EnumerateArray())
        {
            var panels = new List<object>();
            foreach (var p in cs.GetProperty("panels").EnumerateArray())
                panels.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = p.GetString() });

            var links = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            if (cs.TryGetProperty("links", out var lk))
            {
                foreach (var prop in lk.EnumerateObject())
                {
                    var list = new List<object>();
                    foreach (var l in prop.Value.EnumerateArray())
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["id"] = l.GetProperty("id").GetString(),
                            ["component"] = l.GetProperty("component").GetString(),
                        });
                    links[prop.Name] = list;
                }
            }
            bool changed = cs.GetProperty("changed").GetBoolean();

            var res = PanelWraps.Sync(panels,
                rec => links.TryGetValue(rec.TryGetValue("key", out var k) ? k as string : null, out var l) ? l : null,
                _ => changed);

            var shaped = new List<object>();
            if (res.Chains.TryGetValue("byComponent", out var bc) && bc is Dictionary<string, object> byComp)
            {
                var keys = new List<string>(byComp.Keys);
                keys.Sort(StringComparer.Ordinal);
                foreach (var key in keys)
                {
                    var ids = new List<object>();
                    if (byComp[key] is List<object> linkList)
                        foreach (var linkObj in linkList)
                            if (linkObj is Dictionary<string, object> ld && ld.TryGetValue("id", out var id)) ids.Add(id);
                    shaped.Add(new List<object> { key, ids });
                }
            }

            outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["byComponent"] = shaped,
                ["links"] = res.Links,
                ["notify"] = res.Notify,
            });
        }
        return outs;
    }

    sealed class FakeSlotNode : ISlotNode
    {
        public int NodeType { get; set; }
        public bool MatchesSlot { get; set; }
        public bool QueryFindsSlot { get; set; }
        public bool HasMatches => true;
        public bool HasQuerySelector => true;
        public bool Matches(string selector) => selector == PanelDomSignals.SLOT_SELECTOR && MatchesSlot;
        public bool QuerySelector(string selector) => selector == PanelDomSignals.SLOT_SELECTOR && QueryFindsSlot;
    }

    sealed class FakeSlotMutation : ISlotMutation
    {
        public string Type { get; set; }
        public ISlotNode Target { get; set; }
        public List<ISlotNode> AddedNodes { get; set; }
        public List<ISlotNode> RemovedNodes { get; set; }
    }
}
