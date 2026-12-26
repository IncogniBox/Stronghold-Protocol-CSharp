// Stronghold.Sim.Parity / PanelHostShellParity.cs
//
// ui/extensions.js 宿主外壳三处（apply 尾部 / subscribe / observeDom）的对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int ComparePanelHostShell(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var outs = new List<object>();
            foreach (var cs in spec.GetProperty("cases").EnumerateArray())
            {
                var shell = new PanelHostShell();
                if (cs.TryGetProperty("disposed", out var dp) && dp.ValueKind == JsonValueKind.True)
                    shell.Scheduler.Disposed = true;

                var ops = new List<object>();
                var host = new FakeShellHost(ops,
                    !(cs.TryGetProperty("domTarget", out var dt) && dt.ValueKind == JsonValueKind.False),
                    !(cs.TryGetProperty("observer", out var ob) && ob.ValueKind == JsonValueKind.False));

                foreach (var step in cs.GetProperty("steps").EnumerateArray())
                {
                    string kind = step[0].GetString();
                    switch (kind)
                    {
                        case "apply":
                            shell.AfterApply(step[1].GetInt32(), host);
                            break;
                        case "subscribe":
                            shell.Subscribe(host);
                            break;
                        case "observe":
                            shell.ObserveDom(host);
                            break;
                        case "dispose":
                            shell.Scheduler.Disposed = true;
                            break;
                        default:
                            Fail("panelhostshell: unknown step " + kind);
                            break;
                    }
                }

                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["subscribed"] = shell.Scheduler.Subscribed,
                    ["dom"] = shell.DomObserverCreated,
                    ["options"] = host.LastOptions,
                    ["ops"] = ops,
                });
            }

            CheckStr("panelhostshell", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("panelhostshell 对拍 " + n + " 项");
        return n;
    }

    sealed class FakeShellHost : IPanelShellHost
    {
        readonly List<object> _ops;
        readonly bool _hasTarget;
        readonly bool _hasObserver;
        public Dictionary<string, object> LastOptions;

        public FakeShellHost(List<object> ops, bool hasTarget, bool hasObserver)
        {
            _ops = ops;
            _hasTarget = hasTarget;
            _hasObserver = hasObserver;
        }

        public void StoreSubscribe() => _ops.Add("store");

        public bool HasDomTarget => _hasTarget;

        public bool HasMutationObserver => _hasObserver;

        public void CreateAndObserveDom(Dictionary<string, object> options)
        {
            _ops.Add("observe");
            LastOptions = options;
        }

        public void Flush() => _ops.Add("flush");
    }
}
