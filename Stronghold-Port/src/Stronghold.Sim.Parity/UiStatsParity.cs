// Stronghold.Sim.Parity / UiStatsParity.cs
//
// public/js/ui/stats.js 的记录侧对拍：内容集、去重 id、归一化、迁移、压缩、预算、最高盟约记录，
// 以及聚合用的取行 / 计入判定 / 房间形态。脚本顺序与 tools/dump-ui-stats.mjs 一致。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    /// <summary>与 dump 脚本的 STATS_GEN 完全一致（35 条固定记录）。</summary>
    static List<object> StatsGen(int n)
    {
        var outp = new List<object>();
        for (int i = 0; i < n; i++)
        {
            var p1 = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = "p1", ["seat"] = 0.0, ["name"] = "甲", ["roundsPassed"] = (double)(i % 5),
                ["victory"] = i % 2 == 0,
                ["stats"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["gold"] = (double)i, ["kills"] = (double)(i % 3),
                },
                ["bonds"] = new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["bondId"] = "b" + (i % 3), ["layers"] = (double)(i % 7), ["active"] = true,
                    },
                },
            };
            var p2 = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["playerId"] = "p2", ["seat"] = 1.0, ["name"] = "乙", ["roundsPassed"] = 3.0, ["victory"] = true,
                ["bonds"] = new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["bondId"] = "bz", ["layers"] = 99.0, ["active"] = true,
                    },
                },
            };
            var raw = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = "g" + i, ["t"] = 100.0 + i, ["end"] = "settled", ["victory"] = i % 2 == 0,
                ["roundsPassed"] = (double)(i % 5), ["selfId"] = "p1",
                ["roomMode"] = i % 2 == 1 ? "coop" : "solo", ["durationMs"] = 1000.0 + i,
                ["players"] = new List<object> { p1, p2 },
            };
            outp.Add(Stats.NormalizeRecord(raw));
        }
        return outp;
    }

    static Dictionary<string, object> StatsMigOut(StatsMigration m)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["stats"] = m.stats.ToDict(), ["changed"] = m.changed, ["newer"] = m.newer, ["dropped"] = m.dropped,
        };

    static int CompareUiStats(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var content = spec.GetProperty("contents").EnumerateArray()
                .Select(x => (object)Stats.ContentOf(FromJson(x))).ToList();
            var modded = spec.GetProperty("modded").EnumerateArray()
                .Select(x => (object)Stats.IsModdedRecord(FromJson(x))).ToList();

            var ids = spec.GetProperty("idCases").EnumerateArray().Select(pair =>
            {
                string myId = pair[1].ValueKind == JsonValueKind.Null || pair[1].ValueKind == JsonValueKind.Undefined
                    ? null : pair[1].GetString();
                return (object)Stats.RecordId(FromJson(pair[0]), myId);
            }).ToList();

            var norm = spec.GetProperty("rawCases").EnumerateArray()
                .Select(x => (object)Stats.NormalizeRecord(FromJson(x))).ToList();

            var mig = spec.GetProperty("migInputs").EnumerateArray()
                .Select(x => (object)StatsMigOut(Stats.MigrateStats(FromJson(x)))).ToList();

            var compact = spec.GetProperty("rawCases").EnumerateArray()
                .Select(x => Stats.NormalizeRecord(FromJson(x)))
                .Where(r => r != null)
                .Select(r => (object)Stats.CompactRecord(r)).ToList();

            int genCount = spec.GetProperty("genCount").GetInt32();
            var gen = StatsGen(genCount);
            var fit = new List<object>
            {
                Stats.FitToBudget(gen),
                Stats.FitToBudget(gen, 2000),
                Stats.FitToBudget(new List<object>()),
            };

            var peak = spec.GetProperty("bondCases").EnumerateArray().Select(bc =>
            {
                var list = new List<object>();
                string kind = bc.TryGetProperty("kind", out var k) ? k.GetString() : null;
                if (kind == "quit")
                    list.Add(Stats.NormalizeRecord(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = "q", ["end"] = "quit", ["t"] = 1.0,
                        ["players"] = new List<object>
                        {
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["playerId"] = "p1" },
                        },
                    }));
                if (kind == "compact")
                    list.Add(Stats.NormalizeRecord(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = "c", ["compact"] = true, ["t"] = 1.0,
                        ["players"] = new List<object>
                        {
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["playerId"] = "p1" },
                        },
                    }));
                if (bc.TryGetProperty("gen", out var g))
                    foreach (var idx in g.EnumerateArray()) list.Add(gen[idx.GetInt32()]);
                var best = Stats.HighestBondRecord(list);
                return best == null ? (object)null : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = best.record["id"],
                    ["layers"] = best.bond["layers"],
                };
            }).ToList();

            var self = spec.GetProperty("rowCases").EnumerateArray()
                .Select(x => (object)Stats.SelfRowOf(x.ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(x))).ToList();
            var rounds = spec.GetProperty("roundCases").EnumerateArray()
                .Select(x => (object)Stats.RoundsOf(x.ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(x))).ToList();
            var counts = spec.GetProperty("countCases").EnumerateArray()
                .Select(x => (object)Stats.CountsTowardStats(FromJson(x))).ToList();
            var roomMode = spec.GetProperty("modeCases").EnumerateArray()
                .Select(pair => (object)Stats.RoomModeOf(FromJson(pair[0]), FromJson(pair[1]))).ToList();

            // ---- 存储 / 记录流程 / 聚合 ----
            var load = spec.GetProperty("lsSpecs").EnumerateArray().Select(ls =>
            {
                var st = StatsStorageOf(ls);
                var res = Stats.LoadStats(st.storage);
                return (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["res"] = res.ToDict(),
                    ["stored"] = st.storage == null ? null : new Dictionary<string, object>(st.map, StringComparer.Ordinal),
                };
            }).ToList();

            var save = spec.GetProperty("saveSpecs").EnumerateArray().Select(cs =>
            {
                int genN = cs.GetProperty("gen").GetInt32();
                var stats = new StatsEnvelope { v = Stats.STATS_VERSION, records = StatsSaveGen(genN) };
                if (cs.TryGetProperty("newer", out var nw) && nw.ValueKind == JsonValueKind.True) stats.newer = true;
                var st = StatsStorageOf(cs.GetProperty("storage"));
                bool ok = Stats.SaveStats(stats, st.storage);
                return (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["ok"] = ok,
                    ["stored"] = st.storage == null ? null : new Dictionary<string, object>(st.map, StringComparer.Ordinal),
                };
            }).ToList();

            var build = spec.GetProperty("buildCases").EnumerateArray().Select(bc =>
                (object)Stats.BuildRecord(FromJson(bc.GetProperty("res")), StatsCtxOf(bc.GetProperty("ctx")))).ToList();

            var observe = spec.GetProperty("observeCases").EnumerateArray().Select(oc =>
            {
                var live = LiveOf(oc.GetProperty("live"));
                var state = (Dictionary<string, object>)FromJson(oc.GetProperty("state"));
                double? now = oc.TryGetProperty("now", out var nEl) && nEl.ValueKind == JsonValueKind.Number
                    ? nEl.GetDouble() : (double?)null;
                return (object)Stats.ObserveMatch(live, state, now).ToDict();
            }).ToList();

            var installStates = spec.GetProperty("installStates").EnumerateArray()
                .Select(x => (Dictionary<string, object>)FromJson(x)).ToList();
            Stats.Live.active = false;
            Stats.Live.test = false;
            Stats.Live.sawStart = false;
            Stats.Live.startedAt = 0;
            Stats.Live.aliveRound = null;
            var subs = new List<Action<Dictionary<string, object>>>();
            var stateBox = installStates[0];
            var install = new List<object>();
            Dictionary<string, object> Snap() => new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["active"] = Stats.Live.active, ["test"] = Stats.Live.test, ["sawStart"] = Stats.Live.sawStart,
                ["hasStart"] = Stats.Live.startedAt > 0, ["aliveRound"] = Stats.Live.aliveRound,
            };
            var unsub = Stats.InstallStatsRecorder(() => stateBox, fn =>
            {
                subs.Add(fn);
                return () => subs.Remove(fn);
            });
            install.Add(Snap());
            void FeedInstall(Dictionary<string, object> st)
            {
                stateBox = st;
                foreach (var fn in subs.ToList()) fn(st);
                install.Add(Snap());
            }
            FeedInstall(installStates[1]);
            FeedInstall(installStates[2]);
            unsub();
            FeedInstall(installStates[3]);

            var cleared = spec.GetProperty("clearedCases").EnumerateArray()                .Select(pair => (object)Stats.ClearedRounds(pair[0].ValueKind == JsonValueKind.Null ? null : pair[0].GetString(),
                    FromJson(pair[1]))).ToList();

            var quit = spec.GetProperty("quitCases").EnumerateArray().Select(qc =>
            {
                var ctx = new Stats.StatsCtx
                {
                    live = LiveOf(qc.GetProperty("live")),
                    now = qc.TryGetProperty("now", out var nEl) && nEl.ValueKind == JsonValueKind.Number
                        ? nEl.GetDouble() : (double?)null,
                };
                return (object)Stats.BuildQuitRecord((Dictionary<string, object>)FromJson(qc.GetProperty("state")), ctx);
            }).ToList();

            var result = spec.GetProperty("resultInputs").EnumerateArray()
                .Select(x => (object)Stats.RecordToResult(x.ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(x))).ToList();

            var append = spec.GetProperty("appendCases").EnumerateArray().Select(ac =>
            {
                var stats = EnvelopeOf(ac.GetProperty("stats"));
                var record = ac.GetProperty("record").ValueKind == JsonValueKind.Null
                    ? null : (Dictionary<string, object>)FromJson(ac.GetProperty("record"));
                var r = Stats.AppendRecord(stats, record);
                return (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["stats"] = r.stats.ToDict(), ["added"] = r.added,
                };
            }).ToList();

            var merge = spec.GetProperty("mergeCases").EnumerateArray()
                .Select(mc => (object)Stats.MergeStats(FromJson(mc.GetProperty("a")), FromJson(mc.GetProperty("b"))).ToDict()).ToList();

            var importRes = spec.GetProperty("importCases").EnumerateArray().Select(ic =>
            {
                try
                {
                    var r = Stats.ImportStats(FromJson(ic.GetProperty("raw")), FromJson(ic.GetProperty("current")));
                    return (object)new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["stats"] = r.stats.ToDict(), ["added"] = r.added, ["skipped"] = r.skipped,
                        ["dropped"] = r.dropped, ["name"] = r.name,
                    };
                }
                catch (Stats.StatsException e)
                {
                    return new Dictionary<string, object>(StringComparer.Ordinal) { ["error"] = e.Code };
                }
            }).ToList();

            var exportCase = spec.GetProperty("exportCase");
            var exportRes = Stats.ExportStats(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["records"] = StatsSaveGen(exportCase.GetProperty("gen").GetInt32()),
            }, exportCase.GetProperty("iso").GetString());

            var bands = (Dictionary<string, object>)FromJson(spec.GetProperty("bands"));
            var badgeRecords = (List<object>)FromJson(spec.GetProperty("badgeRecords"));
            var badges = Stats.StrategyBadgeIds(badgeRecords, bands).Cast<object>().ToList();

            var aggRecords = (List<object>)FromJson(spec.GetProperty("aggRecords"));
            var agg = new List<object> { Stats.AggregateStats(aggRecords), Stats.AggregateStats(aggRecords, true) };

            var trophy = spec.GetProperty("trophyCases").EnumerateArray()
                .Select(pair => (object)Stats.TrophyMedalOf(FromJson(pair[0]), FromJson(pair[1]))).ToList();

            var bondMember = spec.GetProperty("bondMemberCases").EnumerateArray()
                .Select(pair => (object)Stats.BondMemberChess(FromJson(pair[0]),
                    pair[1].ValueKind == JsonValueKind.Null ? null : pair[1].GetString())).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["content"] = content, ["modded"] = modded, ["ids"] = ids, ["norm"] = norm,
                ["mig"] = mig, ["compact"] = compact, ["fit"] = fit, ["peak"] = peak,
                ["self"] = self, ["rounds"] = rounds, ["counts"] = counts, ["roomMode"] = roomMode,
                ["load"] = load, ["save"] = save, ["build"] = build, ["observe"] = observe, ["install"] = install,
                ["cleared"] = cleared, ["quit"] = quit, ["result"] = result, ["appendRes"] = append,
                ["merge"] = merge, ["importRes"] = importRes, ["exportRes"] = exportRes,
                ["badges"] = badges, ["agg"] = agg, ["trophy"] = trophy, ["bondMember"] = bondMember,
            };
            CheckStr("uistats", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui stats core: " + n + " 项");
        return n;
    }

    /// <summary>与 dump 的 saveGen 一致。</summary>
    static List<object> StatsSaveGen(int n)
    {
        var outp = new List<object>();
        for (int i = 0; i < n; i++)
        {
            var raw = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = "s" + i, ["t"] = (double)i,
                ["players"] = new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["playerId"] = "p1", ["roundsPassed"] = (double)i,
                    },
                },
            };
            outp.Add(Stats.NormalizeRecord(raw));
        }
        return outp;
    }

    /// <summary>重建 dump 里的存储口：`{data, throwGet, throwSet, throwTimes}`。</summary>
    static (Stats.StatsStorage storage, Dictionary<string, object> map) StatsStorageOf(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Null || e.ValueKind == JsonValueKind.Undefined) return (null, null);
        var map = e.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object
            ? (Dictionary<string, object>)FromJson(d)
            : new Dictionary<string, object>(StringComparer.Ordinal);
        bool throwGet = e.TryGetProperty("throwGet", out var tg) && tg.ValueKind == JsonValueKind.True;
        bool throwSet = e.TryGetProperty("throwSet", out var ts) && ts.ValueKind == JsonValueKind.True;
        int left = e.TryGetProperty("throwTimes", out var tt) && tt.ValueKind == JsonValueKind.Number ? tt.GetInt32() : 0;
        var storage = new Stats.StatsStorage
        {
            getItem = k =>
            {
                if (throwGet) throw new Exception("get");
                return map.TryGetValue(k, out var v) ? v as string : null;
            },
            setItem = (k, v) =>
            {
                if (throwSet) throw new Exception("set");
                if (left > 0) { left--; throw new Exception("set"); }
                map[k] = v;
            },
            removeItem = k => map.Remove(k),
        };
        return (storage, map);
    }

    static Stats.StatsCtx StatsCtxOf(JsonElement e)
    {
        var ctx = new Stats.StatsCtx();
        if (e.ValueKind != JsonValueKind.Object) return ctx;
        if (e.TryGetProperty("myId", out var my) && my.ValueKind == JsonValueKind.String) ctx.myId = my.GetString();
        if (e.TryGetProperty("roomMode", out var rm) && rm.ValueKind == JsonValueKind.String) ctx.roomMode = rm.GetString();
        if (e.TryGetProperty("vs", out var vs) && vs.ValueKind == JsonValueKind.String) ctx.vs = vs.GetString();
        if (e.TryGetProperty("content", out var ct)) ctx.content = FromJson(ct);
        if (e.TryGetProperty("version", out var vn) && vn.ValueKind == JsonValueKind.String) ctx.version = vn.GetString();
        if (e.TryGetProperty("now", out var nw) && nw.ValueKind == JsonValueKind.Number) ctx.now = nw.GetDouble();
        return ctx;
    }

    static Stats.LiveMatch LiveOf(JsonElement e)
    {
        var live = new Stats.LiveMatch();
        if (e.ValueKind != JsonValueKind.Object) return live;
        live.active = e.TryGetProperty("active", out var a) && a.ValueKind == JsonValueKind.True;
        live.test = e.TryGetProperty("test", out var t) && t.ValueKind == JsonValueKind.True;
        live.sawStart = e.TryGetProperty("sawStart", out var s) && s.ValueKind == JsonValueKind.True;
        if (e.TryGetProperty("startedAt", out var st) && st.ValueKind == JsonValueKind.Number) live.startedAt = st.GetDouble();
        if (e.TryGetProperty("aliveRound", out var ar) && ar.ValueKind == JsonValueKind.Number) live.aliveRound = ar.GetDouble();
        return live;
    }

    static StatsEnvelope EnvelopeOf(JsonElement e)
    {
        var env = new StatsEnvelope { v = Stats.STATS_VERSION };
        if (e.ValueKind == JsonValueKind.Object)
        {
            if (e.TryGetProperty("v", out var v)) env.v = FromJson(v);
            if (e.TryGetProperty("records", out var r) && r.ValueKind == JsonValueKind.Array)
                env.records = (List<object>)FromJson(r);
        }
        return env;
    }
}
