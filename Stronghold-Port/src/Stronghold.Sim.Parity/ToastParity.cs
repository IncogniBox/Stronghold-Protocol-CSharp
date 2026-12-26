// Stronghold.Sim.Parity / ToastParity.cs
//
// public/js/ui/toasts.js 的对拍：按 dump 里的操作脚本驱动 ToastStore（合并 / 上限 / 离开动画 / 监听器异常），
// 时钟与 setTimeout 用可控桩。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class FakeToastTimers
    {
        public double Clock = 1000;
        public int Next = 1;
        public int Order;
        readonly Dictionary<int, (double at, int order, Action cb)> pending = new Dictionary<int, (double, int, Action)>();

        public object Set(double ms, Action cb)
        {
            int tok = Next++;
            pending[tok] = (Clock + ms, Order++, cb);
            return tok;
        }

        public void Clear(object token)
        {
            if (token is int i) pending.Remove(i);
        }

        public void Advance(double ms)
        {
            Clock += ms;
            var due = pending.Where(kv => kv.Value.at <= Clock)
                .OrderBy(kv => kv.Value.at).ThenBy(kv => kv.Value.order).ToList();
            foreach (var kv in due)
            {
                if (!pending.ContainsKey(kv.Key)) continue;
                pending.Remove(kv.Key);
                kv.Value.cb();
            }
        }
    }

    static int CompareToasts(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var fake = new FakeToastTimers();
            var store = new ToastStore { Now = () => fake.Clock, SetTimer = fake.Set, ClearTimer = fake.Clear };
            store.AddListener(_ => throw new Exception("listener boom"));
            int emits = 0;
            store.AddListener(_ => emits++);

            var returns = new List<object>();
            var snaps = new List<object>();
            foreach (var op in c.GetProperty("spec").GetProperty("ops").EnumerateArray())
            {
                switch (op.GetProperty("op").GetString())
                {
                    case "toast":
                        string kind = op.TryGetProperty("kind", out var k) ? k.GetString() : "info";
                        double ttl = op.TryGetProperty("ttl", out var tt) ? tt.GetDouble() : double.NaN;
                        returns.Add(store.Show(op.GetProperty("text").GetString(), kind, ttl));
                        break;
                    case "clock":
                        fake.Clock = op.GetProperty("ms").GetDouble();
                        break;
                    case "advance":
                        fake.Advance(op.GetProperty("ms").GetDouble());
                        break;
                    case "dismiss":
                        store.Dismiss(op.GetProperty("id").GetDouble());
                        break;
                    case "snap":
                        snaps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["toasts"] = store.Snapshot().Cast<object>().ToList(), ["emits"] = (double)emits,
                        });
                        break;
                }
            }
            var obs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["returns"] = returns, ["snaps"] = snaps,
            };
            CheckStr("toasts", Canon(obs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("toasts 对拍 " + n + " 项");
        return n;
    }
}
