// Stronghold.Sim.Parity / MatchUniteTickParity.cs
//
// server/match/match/unitePhase.js 的 `_uniteTick` / `_uniteTickMany` 对拍（第 593 批）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class UniteTickBattle : IMatchSimBattle
    {
        public Dictionary<string, object> left;
        public bool Finished => true;
        public double Time => 0;
        public double TickCount => 0;
        public double Total => 0;
        public double Killed => 0;
        public double? Resolved => null;
        public string Kind => "unite";
        public string FieldId => null;
        public void Step() { }
        public void ForceEnd(string reason) { }
        public Dictionary<string, object> Result() => KitShared.M();
        public Dictionary<string, object> Snapshot() => KitShared.M();
        public List<object> DrainEvents() => new List<object>();
        public Dictionary<string, object> UniteLeft() => left;
    }

    sealed class UniteTickRunner : IMatchUniteTickRunner
    {
        public List<RunnerField> fields = new List<RunnerField>();
        public int ticks;
        public IReadOnlyList<RunnerField> Fields => fields;
        public int Ticks => ticks;
    }

    sealed class UniteTickHost : IMatchUniteTickHost
    {
        public List<MatchUnite.UnitePlan> UnitePlans { get; set; }
        public string UniteLeftKey { get; set; }
        public readonly List<object> log = new List<object>();
        public void MarkPublic() => log.Add(new List<object> { "markPublic" });
    }

    static void CompareMatchUniteTick(string path)
    {
        var got = new Dictionary<string, object>(StringComparer.Ordinal);

        RunnerField F(UniteTickBattle b) => new RunnerField { battle = b };

        Dictionary<string, object> D(params (string k, double n)[] xs)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (k, n) in xs) d[k] = n;
            return d;
        }

        // ---- 单场地 -----------------------------------------------------------------------------------------------
        {
            var battle = new UniteTickBattle { left = D(("p0", 2)) };
            var h = new UniteTickHost();
            var runner = new UniteTickRunner { ticks = 30 };
            runner.fields.Add(F(battle));
            MatchUnitePhase.UniteTick(h, runner);
            var first = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["key"] = h.UniteLeftKey };
            MatchUnitePhase.UniteTick(h, runner);
            got["tick.single"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["first"] = first,
                ["second"] = new Dictionary<string, object>(StringComparer.Ordinal)
                { ["log"] = h.log.ToList(), ["key"] = h.UniteLeftKey },
            };
        }
        {
            var h = new UniteTickHost();
            var runner = new UniteTickRunner { ticks = 29 };
            runner.fields.Add(F(new UniteTickBattle { left = D(("p0", 1)) }));
            MatchUnitePhase.UniteTick(h, runner);
            var r2 = new UniteTickRunner { ticks = 30 };
            r2.fields.Add(new RunnerField { battle = null });
            MatchUnitePhase.UniteTick(h, r2);
            got["tick.guards"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["key"] = h.UniteLeftKey };
        }

        // ---- 变体 -------------------------------------------------------------------------------------------------
        {
            var plans = new List<MatchUnite.UnitePlan> { new MatchUnite.UnitePlan(), new MatchUnite.UnitePlan() };
            var h = new UniteTickHost { UnitePlans = plans };
            var runner = new UniteTickRunner { ticks = 30 };
            runner.fields.Add(F(new UniteTickBattle { left = D(("p0", 1)) }));
            runner.fields.Add(F(new UniteTickBattle { left = D(("p1", 2), ("p0", 1)) }));
            runner.fields.Add(new RunnerField { battle = null });
            MatchUnitePhase.UniteTick(h, runner);
            var first = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["key"] = h.UniteLeftKey };
            MatchUnitePhase.UniteTick(h, runner);
            got["tick.many"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["first"] = first,
                ["second"] = new Dictionary<string, object>(StringComparer.Ordinal)
                { ["log"] = h.log.ToList(), ["key"] = h.UniteLeftKey },
            };
        }
        {
            var plans = new List<MatchUnite.UnitePlan> { new MatchUnite.UnitePlan(), new MatchUnite.UnitePlan() };
            var h = new UniteTickHost { UnitePlans = plans };
            var runner = new UniteTickRunner { ticks = 5 };
            runner.fields.Add(F(new UniteTickBattle { left = D(("p0", 1)) }));
            MatchUnitePhase.UniteTick(h, runner);
            got["tick.manyGuard"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["key"] = h.UniteLeftKey };
        }
        {
            var plans = new List<MatchUnite.UnitePlan> { new MatchUnite.UnitePlan(), new MatchUnite.UnitePlan() };
            var h = new UniteTickHost { UnitePlans = plans, UniteLeftKey = "{\"p0\":9}" };
            var runner = new UniteTickRunner { ticks = 30 };
            runner.fields.Add(F(new UniteTickBattle { left = D(("p0", 1)) }));
            MatchUnitePhase.UniteTick(h, runner);
            got["tick.changed"] = new Dictionary<string, object>(StringComparer.Ordinal)
            { ["log"] = h.log.ToList(), ["key"] = h.UniteLeftKey };
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int count = 0;
        foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
        {
            string name = item.GetProperty("name").GetString();
            string want = item.GetProperty("want").GetString();
            if (!got.TryGetValue(name, out var value))
            {
                Fail("matchunittick." + name + " (missing in C#)");
                continue;
            }
            string have = Canon(value);
            if (have != want) Fail("matchunittick." + name + "\n  got=" + Cut(have) + "\n want=" + Cut(want));
            count++;
        }
        Console.WriteLine("matchunittick 对拍 " + count + " 项");
    }
}
