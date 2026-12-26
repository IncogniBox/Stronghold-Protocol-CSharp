// Stronghold.Sim.Parity / PanelFlushLoopParity.cs
//
// ui/extensions.js `flush()` 主循环本体（预检 → wraps → hostTargets → 逐宿主挂载记账）的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelFlushLoop(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var env = FromJson(spec.GetProperty("env")) as Dictionary<string, object>;
            var store = FromJson(spec.GetProperty("store"));

            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var fake = new FakeFlushLoopHost(cs);
                var panels = new List<object>();
                foreach (var p in cs.GetProperty("panels").EnumerateArray())
                {
                    panels.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["key"] = p.GetProperty("key").GetString(),
                        ["pack"] = p.GetProperty("pack").GetString(),
                        ["requires"] = FromJson(p.GetProperty("requires")),
                        ["gate"] = FromJson(p.GetProperty("gate")),
                        ["wraps"] = FromJson(p.GetProperty("wraps")),
                        ["slot"] = p.GetProperty("slot").GetString(),
                    });
                }

                var res = PanelFlushLoop.Run(panels, env, store,
                    (st, p) => UiPanelDecls.ReadGate(st, p),
                    fake.BlockedPanels, fake.Blocked, fake.Mounted, fake);

                outs.Add(PanelFlushLoop.Snapshot(res, fake.BlockedPanels, fake.Blocked,
                    new List<string>(fake.Mounted.Keys)));
            }

            CheckStr("panelflushloop", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelflushloop 对拍 " + n + " 项");
        return n;
    }

    /// <summary>逐用例的假宿主：节点表 / 脚本化的失败点 / mount 计数驱动的 disposed。</summary>
    sealed class FakeFlushLoopHost : IPanelFlushLoopHost
    {
        readonly Dictionary<string, Dictionary<string, object>> _nodes =
            new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        readonly HashSet<string> _emptyTargets = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _ensureFail = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _registerWrapsFail = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _stylesFail = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _wrapOnly = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _styled = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, List<object>> _targets = new Dictionary<string, List<object>>(StringComparer.Ordinal);
        readonly double _disposeOnMount;
        int _mountCount;
        bool _disposed;

        public readonly HashSet<string> BlockedPanels = new HashSet<string>(StringComparer.Ordinal);
        public readonly HashSet<string> Blocked = new HashSet<string>(StringComparer.Ordinal);
        public readonly Dictionary<string, object> Mounted = new Dictionary<string, object>(StringComparer.Ordinal);

        public FakeFlushLoopHost(JsonElement cs)
        {
            _disposeOnMount = cs.TryGetProperty("disposeOnMount", out var dm) && dm.ValueKind == JsonValueKind.Number
                ? dm.GetDouble() : double.NaN;

            if (cs.TryGetProperty("emptyTargets", out var et))
                foreach (var e in et.EnumerateArray()) _emptyTargets.Add(e.GetString());
            if (cs.TryGetProperty("ensureFail", out var ef))
                foreach (var e in ef.EnumerateArray()) _ensureFail.Add(e.GetString());
            if (cs.TryGetProperty("registerWrapsFail", out var rw))
                foreach (var e in rw.EnumerateArray()) _registerWrapsFail.Add(e.GetString());
            if (cs.TryGetProperty("stylesFail", out var sf))
                foreach (var e in sf.EnumerateArray()) _stylesFail.Add(e.GetString());
            if (cs.TryGetProperty("wrapOnly", out var wo))
                foreach (var e in wo.EnumerateArray()) _wrapOnly.Add(e.GetString());

            if (cs.TryGetProperty("blockedPanels", out var bp))
                foreach (var e in bp.EnumerateArray()) BlockedPanels.Add(e.GetString());
            if (cs.TryGetProperty("blocked", out var bl))
                foreach (var e in bl.EnumerateArray()) Blocked.Add(e.GetString());

            if (cs.TryGetProperty("targets", out var tg))
            {
                foreach (var prop in tg.EnumerateObject())
                {
                    var list = new List<object>();
                    foreach (var t in prop.Value.EnumerateArray())
                    {
                        object key = t.TryGetProperty("key", out var k) && k.ValueKind != JsonValueKind.Null
                            ? (object)k.GetString() : null;
                        string elId = t.GetProperty("el").GetString();
                        bool connected = !(t.TryGetProperty("connected", out var cn) && cn.ValueKind == JsonValueKind.False);
                        string parentId = t.TryGetProperty("parent", out var pn) && pn.ValueKind != JsonValueKind.Null
                            ? pn.GetString() : null;
                        list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["el"] = Link(elId, connected, parentId),
                            ["key"] = key,
                        });
                    }
                    _targets[prop.Name] = list;
                }
            }

            if (cs.TryGetProperty("mounted", out var mt))
            {
                foreach (var m in mt.EnumerateArray())
                {
                    string mk = m.GetProperty("mk").GetString();
                    string recKey = m.TryGetProperty("rec", out var rk) && rk.ValueKind != JsonValueKind.Null
                        ? rk.GetString() : mk;
                    object key = m.TryGetProperty("key", out var k) && k.ValueKind != JsonValueKind.Null
                        ? (object)k.GetString() : null;
                    bool connected = !(m.TryGetProperty("connected", out var cn) && cn.ValueKind == JsonValueKind.False);
                    string parentId = m.TryGetProperty("parent", out var pn) && pn.ValueKind != JsonValueKind.Null
                        ? pn.GetString() : null;
                    Mounted[mk] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["rec"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = recKey },
                        ["host"] = Link(m.GetProperty("host").GetString(), connected, parentId),
                        ["unmount"] = null,
                        ["key"] = key,
                    };
                }
            }
        }

        Dictionary<string, object> Node(string id)
        {
            if (!_nodes.TryGetValue(id, out var n))
            {
                n = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = id, ["isConnected"] = true, ["parentNode"] = null,
                };
                _nodes[id] = n;
            }
            return n;
        }

        Dictionary<string, object> Link(string id, bool connected, string parentId)
        {
            var n = Node(id);
            n["isConnected"] = connected;
            n["parentNode"] = parentId != null ? Node(parentId) : null;
            return n;
        }

        public bool Disposed => _disposed;

        public bool RegisterWraps(Dictionary<string, object> rec)
        {
            string key = rec.TryGetValue("key", out var k) ? k as string : null;
            if (key != null && _registerWrapsFail.Contains(key))
            {
                BlockedPanels.Add(key);
                return false;
            }
            return true;
        }

        public bool InjectStylesOnce(Dictionary<string, object> rec)
        {
            string key = rec.TryGetValue("key", out var k) ? k as string : null;
            if (key != null && _styled.Contains(key)) return true;
            if (key != null && _stylesFail.Contains(key)) return false;
            if (key != null) _styled.Add(key);
            return true;
        }

        public object WrapMountValue(Dictionary<string, object> rec)
        {
            string key = rec.TryGetValue("key", out var k) ? k as string : null;
            return key != null && _wrapOnly.Contains(key) ? (object)false : null;
        }

        public List<object> HostTargets(Dictionary<string, object> rec)
        {
            string key = rec.TryGetValue("key", out var k) ? k as string : null;
            if (key == null || _emptyTargets.Contains(key)) return new List<object>();
            return _targets.TryGetValue(key, out var list) ? list : new List<object>();
        }

        public void UnmountMount(string mountKey, Dictionary<string, object> entry) => Mounted.Remove(mountKey);

        public object EnsureHost(Dictionary<string, object> rec, object container, string mountKey)
            => _ensureFail.Contains(mountKey) ? null : Node("div:" + mountKey);

        public void MountOne(Dictionary<string, object> rec, object host, string mountKey, object key)
        {
            _mountCount++;
            if (!double.IsNaN(_disposeOnMount) && _mountCount == _disposeOnMount) _disposed = true;
        }
    }
}
