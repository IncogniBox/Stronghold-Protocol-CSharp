// Stronghold.Sim.Parity / GoldenDigestParity.cs
//
// tools/golden.mjs `runBattle(sc)` 的摘要（去掉逐秒快照哈希链 `snaps`）：bonds / standins 两族整场战斗的结果对拍。
// 基线由 tools/dump-golden-digest.mjs 生成；比较走统一的 canon（数字按 IEEE 位、键排序），因此数字格式与键序无关。
// golden 套件是 Forge 期产物（0.4 没有 tools/golden.mjs）：基线与外部 Forge 0.3.0 app 同源，数据冻结在
// `forge-legacy/data-0.3.1/`（0.4 默认数据会让 roster / uniequip 分配整体漂移）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    /// <summary>`golden.mjs HOOKS`（顺序即摘要里 hooks 数组的顺序）。</summary>
    static readonly string[] GoldenHooks =
    {
        "battleStart", "deploy", "tick", "beforeAttack", "attack", "hit", "damaged", "heal", "kill", "death",
        "skillStart", "skillEnd", "ammoUsed", "spGain", "statusApplied", "blocked", "enemySpawn", "enemyLeak", "battleEnd",
        "fatal", "layerGain", "elementBurst", "dodge",
    };

    static void CompareGoldenDigest(string path, string root, string onlyFamily = null, string dumpOut = null)
    {
        var dumped = new List<object>();
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        string dataDir = Path.Combine(root, "forge-legacy", "data-0.3.1");
        foreach (var file in Directory.GetFiles(dataDir, "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name == "local-fx") continue;
            data[name] = Json.Parse(File.ReadAllText(file));
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            string family = spec.GetProperty("family").GetString();
            string id = spec.GetProperty("id").GetString();
            if (onlyFamily != null && family != onlyFamily) continue;
            var sc = GoldenScenarios.ScenariosOf(family, data).FirstOrDefault(x => Equals(KitShared.Get(x, "id"), id));
            if (sc == null)
            {
                Fail("goldendigest." + family + "." + id + " missing scenario");
                continue;
            }
            string want = Canon(Json.Parse(c.GetProperty("out").GetString()));
            var gotObj = RunGoldenBattle(sc, data);
            string got = Canon(gotObj);
            if (dumpOut != null) dumped.Add(KitShared.M("name", family + "/" + id, "out", JsJson.Stringify(gotObj)));
            if (got != want)
            {
                int i = 0;
                int m = Math.Min(got.Length, want.Length);
                while (i < m && got[i] == want[i]) i++;
                int s = Math.Max(0, i - 200);
                Fail("goldendigest." + family + "." + id + "\n  @" + i
                    + "\n  got=" + got.Substring(s, Math.Min(420, got.Length - s))
                    + "\n want=" + want.Substring(s, Math.Min(420, want.Length - s)));
                GoldenDiff(gotObj, Json.Parse(c.GetProperty("out").GetString()) as Dictionary<string, object>, "  ");
            }
            n++;
        }
        if (dumpOut != null)
        {
            File.WriteAllText(dumpOut, JsJson.Stringify(KitShared.M("checks", dumped)));
            Console.WriteLine("golden digest got -> " + dumpOut);
        }
        Console.WriteLine("golden 战斗摘要: " + n + " 项");
    }

    /// <summary>
    /// `--trace family id [outFile]`：逐 tick 导出事件流 `[tick, time, kind, ...]`（对齐 %TEMP%\trace-040.mjs）。
    /// 不显式 Start()：与 JS 一致，由第一步自动开场/部署。
    /// </summary>
    static void TraceGoldenBattle(string root, string family, string id, string outFile)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        string dataDir = Path.Combine(root, "forge-legacy", "data-0.3.1");
        foreach (var file in Directory.GetFiles(dataDir, "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name == "local-fx") continue;
            data[name] = Json.Parse(File.ReadAllText(file));
        }
        var sc = GoldenScenarios.ScenariosOf(family, data).FirstOrDefault(x => Equals(KitShared.Get(x, "id"), id));
        if (sc == null) { Console.WriteLine("scenario not found: " + family + "/" + id); return; }
        var input = new Dictionary<string, object>(sc, StringComparer.Ordinal)
        {
            ["battleId"] = sc["id"], ["fieldId"] = KitShared.Get(sc, "fieldId") as string ?? "g", ["content"] = "full",
        };
        var spec = Spec.BuildBattleSpec(input);
        var b = Spec.CreateBattleFromSpec(spec, data);
        double cap = KitShared.Get(sc, "cap") is double cv && !double.IsNaN(cv) && !double.IsInfinity(cv) ? cv : 1e9;
        int ticks = 0;
        var rows = new List<object>();
        while (!b.finished)
        {
            if (b.time >= cap - 1e-9) { b.ForceEnd("forced"); break; }
            b.Step();
            ticks++;
            double t = Math.Floor(b.time * 100 + 0.5) / 100;
            foreach (var raw in b.DrainEvents())
            {
                var e = raw as List<object>;
                if (e == null) continue;
                var row = new List<object> { (double)ticks, t };
                row.AddRange(e);
                rows.Add(row);
            }
        }
        File.WriteAllText(outFile, JsJson.Stringify(rows));
        Console.WriteLine("trace " + family + "/" + id + ": " + rows.Count + " events -> " + outFile);
    }

    /// <summary>`--tracesp family id [outFile]`：逐 tick 导出友军技能 SP 状态（诊断用）。</summary>
    static void TraceGoldenSp(string root, string family, string id, string outFile)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        string dataDir = Path.Combine(root, "forge-legacy", "data-0.3.1");
        foreach (var file in Directory.GetFiles(dataDir, "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name == "local-fx") continue;
            data[name] = Json.Parse(File.ReadAllText(file));
        }
        var sc = GoldenScenarios.ScenariosOf(family, data).FirstOrDefault(x => Equals(KitShared.Get(x, "id"), id));
        if (sc == null) { Console.WriteLine("scenario not found: " + family + "/" + id); return; }
        var input = new Dictionary<string, object>(sc, StringComparer.Ordinal)
        {
            ["battleId"] = sc["id"], ["fieldId"] = KitShared.Get(sc, "fieldId") as string ?? "g", ["content"] = "full",
        };
        var b = Spec.CreateBattleFromSpec(Spec.BuildBattleSpec(input), data);
        double cap = KitShared.Get(sc, "cap") is double cv && !double.IsNaN(cv) && !double.IsInfinity(cv) ? cv : 1e9;
        int ticks = 0;
        var rows = new List<object>();
        while (!b.finished)
        {
            if (b.time >= cap - 1e-9) { b.ForceEnd("forced"); break; }
            b.Step();
            ticks++;
            foreach (var u in b.allyUnits)
            {
                var sk = u.skill;
                if (sk == null || sk.noSkill) continue;
                rows.Add(new List<object> { (double)ticks, sk.sp, sk.spCost, sk.charges, sk.active ? 1.0 : 0.0, (double)u.id });
            }
            b.DrainEvents();
        }
        File.WriteAllText(outFile, JsJson.Stringify(rows));
        Console.WriteLine("tracesp " + family + "/" + id + ": " + rows.Count + " rows -> " + outFile);
    }

    /// <summary>`--probe family id tick uid`：打印某友军技能的触发诊断（对齐 %TEMP%\probe-040.mjs）。</summary>
    static void ProbeGolden(string root, string family, string id, int targetTick, int uid)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        string dataDir = Path.Combine(root, "forge-legacy", "data-0.3.1");
        foreach (var file in Directory.GetFiles(dataDir, "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name == "local-fx") continue;
            data[name] = Json.Parse(File.ReadAllText(file));
        }
        var sc = GoldenScenarios.ScenariosOf(family, data).FirstOrDefault(x => Equals(KitShared.Get(x, "id"), id));
        if (sc == null) { Console.WriteLine("scenario not found: " + family + "/" + id); return; }
        var input = new Dictionary<string, object>(sc, StringComparer.Ordinal)
        {
            ["battleId"] = sc["id"], ["fieldId"] = KitShared.Get(sc, "fieldId") as string ?? "g", ["content"] = "full",
        };
        var b = Spec.CreateBattleFromSpec(Spec.BuildBattleSpec(input), data);
        int ticks = 0;
        while (ticks < targetTick && !b.finished) { b.Step(); ticks++; b.DrainEvents(); }
        var u = b.allyUnits.FirstOrDefault(x => x.id == uid);
        var sk = u?.skill;
        Console.WriteLine("tick " + ticks + " time " + b.time + " unit " + uid + " at " + u?.x + "," + u?.y
            + " tile " + u?.tileR + "," + u?.tileC + " dir " + u?.dir);
        if (sk == null) { Console.WriteLine("no skill"); return; }
        Console.WriteLine("rule " + sk.rule + " manual " + sk.manual + " sp " + sk.sp + " cost " + sk.spCost
            + " charges " + sk.charges + " active " + sk.active + " opReadyAt " + sk.opReadyAt + " nextCastAt " + sk.nextCastAt);
        Console.WriteLine("profile noAttack=" + (u.profile?.noAttack) + " noAttackUnlessSkill=" + (u.profile?.noAttackUnlessSkill)
            + " dmgType=" + u.profile?.dmgType + " baseRangeExtend=" + u.s.baseRangeExtend);
        Console.WriteLine("baseRangeKeys [" + string.Join(",", u.baseRangeKeys ?? new List<int>()) + "] rangeKeys ["
            + string.Join(",", u.rangeKeys ?? new List<int>()) + "]");
        var tk = sk.triggerGrid != null ? sk.TriggerKeySet() : null;
        Console.WriteLine("triggerGrid? " + (sk.triggerGrid != null) + " triggerKeys ["
            + (tk == null ? "" : string.Join(",", tk)) + "]");
        var set = tk ?? new HashSet<int>(u.baseRangeKeys ?? u.rangeKeys ?? new List<int>());
        Console.WriteLine("enemies on trigger keys:");
        foreach (var e in b.enemies)
        {
            int k = Targeting.TileKeyOf(e);
            if (set.Contains(k))
                Console.WriteLine("  " + e.id + " " + e.defId + " x " + e.x + " y " + e.y + " alive " + e.alive
                    + " deployed " + e.deployed + " hidden " + e.hidden + " fly " + e.isFlying
                    + " blockedBy " + (e.blockedBy?.id.ToString() ?? "null")
                    + " flags " + string.Join(",", e.s.flags.Where(x => x.Value).Select(x => x.Key)));
        }
        Console.WriteLine("CANCAST " + sk.TickRuleSatisfiedPublic());
    }

    /// <summary>`--tracepos family id outFile`：逐 tick 记录所有单位的坐标（诊断用）。</summary>
    static void TraceGoldenPos(string root, string family, string id, string outFile)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        string dataDir = Path.Combine(root, "forge-legacy", "data-0.3.1");
        foreach (var file in Directory.GetFiles(dataDir, "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name == "local-fx") continue;
            data[name] = Json.Parse(File.ReadAllText(file));
        }
        var sc = GoldenScenarios.ScenariosOf(family, data).FirstOrDefault(x => Equals(KitShared.Get(x, "id"), id));
        if (sc == null) { Console.WriteLine("scenario not found: " + family + "/" + id); return; }
        var input = new Dictionary<string, object>(sc, StringComparer.Ordinal)
        {
            ["battleId"] = sc["id"], ["fieldId"] = KitShared.Get(sc, "fieldId") as string ?? "g", ["content"] = "full",
        };
        var b = Spec.CreateBattleFromSpec(Spec.BuildBattleSpec(input), data);
        double cap = KitShared.Get(sc, "cap") is double cv && !double.IsNaN(cv) && !double.IsInfinity(cv) ? cv : 1e9;
        int ticks = 0;
        var rows = new List<object>();
        while (!b.finished)
        {
            if (b.time >= cap - 1e-9) { b.ForceEnd("forced"); break; }
            b.Step();
            ticks++;
            foreach (var e in b.enemies)
                rows.Add(new List<object> { (double)ticks, (double)e.id, e.x, e.y, e.alive ? 1.0 : 0.0 });
            b.DrainEvents();
        }
        File.WriteAllText(outFile, JsJson.Stringify(rows));
        Console.WriteLine("tracepos " + family + "/" + id + ": " + rows.Count + " rows -> " + outFile);
    }

    /// <summary>`--dmgprobe family id tick0 tick1 targetId`：记录指定目标的 damageApplied（对齐 %TEMP%\dmgprobe-040.mjs）。</summary>
    static void DmgProbeGolden(string root, string family, string id, int tick0, int tick1, int targetId)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        string dataDir = Path.Combine(root, "forge-legacy", "data-0.3.1");
        foreach (var file in Directory.GetFiles(dataDir, "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name == "local-fx") continue;
            data[name] = Json.Parse(File.ReadAllText(file));
        }
        var sc = GoldenScenarios.ScenariosOf(family, data).FirstOrDefault(x => Equals(KitShared.Get(x, "id"), id));
        if (sc == null) { Console.WriteLine("scenario not found: " + family + "/" + id); return; }
        var input = new Dictionary<string, object>(sc, StringComparer.Ordinal)
        {
            ["battleId"] = sc["id"], ["fieldId"] = KitShared.Get(sc, "fieldId") as string ?? "g", ["content"] = "full",
        };
        var b = Spec.CreateBattleFromSpec(Spec.BuildBattleSpec(input), data);
        b.On("damageApplied", (ctx, bo) =>
        {
            var c = (DamageAppliedCtx)ctx;
            if (c.target == null || c.target.id != targetId) return;
            double t = ((Battle)bo).time;
            if (t < (tick0 - 1) / 30.0 || t > (tick1 + 1) / 30.0) return;
            var db = c.target.FindBuff("ab:defDecay");
            Console.WriteLine("target def " + c.target.s.def + " decayStacks " + (db?.stacks ?? 0)
                + " defBuff " + (db?.mods != null ? string.Join(",", db.mods.Select(x => x.Key + "=" + x.Value)) : "null"));
            Console.WriteLine("raw " + c.dmg?.amount + " mul " + c.dmg?.mul + " srcAtk " + c.source?.s.atk
                + " srcDef " + c.source?.s.def);
            Console.WriteLine("dmgApplied src " + (c.source?.id.ToString() ?? "null") + " " + (c.source?.defId ?? "")
                + " amt " + c.amount + " type " + (c.dmg?.type ?? "") + " tags [" + string.Join(",", c.dmg?.tags ?? new List<string>())
                + "] defIgnP " + c.dmg?.defIgnorePct + " defIgnF " + c.dmg?.defIgnoreFlat
                + " isSkill " + c.dmg?.isSkill + " isAttack " + c.dmg?.isAttack + " t " + t.ToString("F2"));
        }, 1000, null);
        int ticks = 0;
        while (ticks < tick1 && !b.finished) { b.Step(); ticks++; b.DrainEvents(); }
    }

    /// <summary>`--tracerng family id out`：逐 tick 记录 rng 状态（诊断用）。</summary>
    static void TraceGoldenRng(string root, string family, string id, string outFile)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        string dataDir = Path.Combine(root, "forge-legacy", "data-0.3.1");
        foreach (var file in Directory.GetFiles(dataDir, "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name == "local-fx") continue;
            data[name] = Json.Parse(File.ReadAllText(file));
        }
        var sc = GoldenScenarios.ScenariosOf(family, data).FirstOrDefault(x => Equals(KitShared.Get(x, "id"), id));
        if (sc == null) { Console.WriteLine("scenario not found: " + family + "/" + id); return; }
        var input = new Dictionary<string, object>(sc, StringComparer.Ordinal)
        {
            ["battleId"] = sc["id"], ["fieldId"] = KitShared.Get(sc, "fieldId") as string ?? "g", ["content"] = "full",
        };
        var spec = Spec.BuildBattleSpec(input);
        var b = Spec.CreateBattleFromSpec(spec, data);
        double cap = KitShared.Get(sc, "cap") is double cv && !double.IsNaN(cv) && !double.IsInfinity(cv) ? cv : 1e9;
        double seed = Num(KitShared.Get(spec, "seed"));
        int ticks = 0;
        var rows = new List<object>();
        while (!b.finished)
        {
            if (b.time >= cap - 1e-9) { b.ForceEnd("forced"); break; }
            b.Step();
            ticks++;
            rows.Add(new List<object> { (double)ticks, (double)b.rng.State() });
            b.DrainEvents();
        }
        File.WriteAllText(outFile, JsJson.Stringify(rows));
        Console.WriteLine("tracerng " + family + "/" + id + ": " + rows.Count + " rows -> " + outFile);
    }

    /// <summary>`--hitprobe family id tick0 tick1`：记录指定区间的 hit 事件（对齐 %TEMP%\hitprobe-040.mjs）。</summary>
    static void HitProbeGolden(string root, string family, string id, int tick0, int tick1)
    {
        var data = new Dictionary<string, object>(StringComparer.Ordinal);
        string dataDir = Path.Combine(root, "forge-legacy", "data-0.3.1");
        foreach (var file in Directory.GetFiles(dataDir, "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name == "local-fx") continue;
            data[name] = Json.Parse(File.ReadAllText(file));
        }
        var sc = GoldenScenarios.ScenariosOf(family, data).FirstOrDefault(x => Equals(KitShared.Get(x, "id"), id));
        if (sc == null) { Console.WriteLine("scenario not found: " + family + "/" + id); return; }
        var input = new Dictionary<string, object>(sc, StringComparer.Ordinal)
        {
            ["battleId"] = sc["id"], ["fieldId"] = KitShared.Get(sc, "fieldId") as string ?? "g", ["content"] = "full",
        };
        var b = Spec.CreateBattleFromSpec(Spec.BuildBattleSpec(input), data);
        b.On("hit", (ctx, bo) =>
        {
            var c = (HitCtx)ctx;
            double t = ((Battle)bo).time;
            if (t < (tick0 - 1) / 30.0 || t > (tick1 + 1) / 30.0) return;
            Console.WriteLine("hit t " + t.ToString("F2") + " src " + (c.source?.id.ToString() ?? "null") + " " + (c.source?.defId ?? "")
                + " tgt " + (c.target?.id.ToString() ?? "null") + " amt " + c.dmg?.amount + " type " + c.dmg?.type
                + " isAttack " + c.dmg?.isAttack + " isSplash " + c.dmg?.isSplash
                + " tags [" + string.Join(",", c.dmg?.tags ?? new List<string>()) + "]");
            if (c.target != null)
                Console.WriteLine("  allTargetBuffs " + string.Join(" ;; ", c.target.buffs.Select(bf =>
                    bf.key + "|seq=" + bf.seq + "|pri=" + bf.injuryPriority + "|shield=" + bf.shield + "|hits=" + bf.shieldHits
                    + "|mods=[" + (bf.mods == null ? "" : string.Join(",", bf.mods.Select(x => x.Key + "=" + x.Value)))
                    + "]|dur=" + bf.timeLeft)));
        }, 1000, null);
        int ticks = 0;
        while (ticks < tick1 && !b.finished) { b.Step(); ticks++; }
    }

    /// <summary>`runBattle(sc)` 的摘要（不含 snaps）。</summary>
    static Dictionary<string, object> RunGoldenBattle(Dictionary<string, object> sc, Dictionary<string, object> data)
    {
        var input = new Dictionary<string, object>(sc, StringComparer.Ordinal)
        {
            // golden.mjs：`fieldId: sc.fieldId ?? 'g'`（整份快照会带这个键，必须与 JS 一致）。
            ["battleId"] = sc["id"], ["fieldId"] = KitShared.Get(sc, "fieldId") as string ?? "g", ["content"] = "full",
        };
        var spec = Spec.BuildBattleSpec(input);
        var b = Spec.CreateBattleFromSpec(spec, data);
        var hooks = GoldenHooks.ToDictionary(x => x, x => 0.0, StringComparer.Ordinal);
        foreach (var name in GoldenHooks)
        {
            string key = name;
            b.On(name, (_, __) => { hooks[key] = hooks[key] + 1; }, -1000, null);
        }
        var ev = new Dictionary<string, double>(StringComparer.Ordinal);
        var fx = new Dictionary<string, double>(StringComparer.Ordinal);
        void Drain()
        {
            foreach (var raw in b.DrainEvents())
            {
                var e = raw as List<object>;
                if (e == null || e.Count == 0) continue;
                string kind = e[0] as string ?? "";
                ev[kind] = (ev.TryGetValue(kind, out var c) ? c : 0) + 1;
                if (kind == "fx" && e.Count > 1 && e[1] is string fk)
                    fx[fk] = (fx.TryGetValue(fk, out var fc) ? fc : 0) + 1;
            }
        }
        double cap = KitShared.Get(sc, "cap") is double cv && !double.IsNaN(cv) && !double.IsInfinity(cv) ? cv : 1e9;
        int ticks = 0;
        var snaps = new GoldenSnapChain();
        var fullSnaps = new List<string>();
        b.Start();
        while (!b.finished)
        {
            if (b.time >= cap - 1e-9) { b.ForceEnd("forced"); break; }
            b.Step();
            ticks++;
            if (ticks % 3 == 0) Drain();
            if (ticks % 30 == 0)
            {
                var snap = b.SnapshotAll();
                snaps.Observe(snap);
                fullSnaps.Add(Hex8(Fnv(JsStringify(snap))));
            }
            if (ticks % 300 == 0) snaps.CloseWindow();
        }
        Drain();
        string snapChain = snaps.Finish();

        var res = b.Result();
        var per = KitShared.Get(res, "perPlayer") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
        var players = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var pid in per.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            var pp = per[pid] as Dictionary<string, object>;
            var leaked = KitShared.Get(pp, "leaked") as List<object> ?? new List<object>();
            int leaks = 0, leaksUncounted = 0;
            foreach (var lRaw in leaked)
            {
                bool counted = !(lRaw is Dictionary<string, object> ld && ld.TryGetValue("counted", out var cv2)
                    && cv2 is bool cb && !cb);
                if (counted) leaks++; else leaksUncounted++;
            }
            var lg = KitShared.Get(pp, "layerGains") as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var lgOut = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in lg) lgOut[kv.Key] = Num(kv.Value);
            players[pid] = KitShared.M(
                "killed", Num(KitShared.Get(pp, "killed")), "total", Num(KitShared.Get(pp, "total")),
                "perfect", Json.Truthy(KitShared.Get(pp, "perfect")),
                "leaks", (double)leaks, "leaksUncounted", (double)leaksUncounted,
                "coins", Num(KitShared.Get(pp, "coins")),
                "dmg", GoldenInt(Num(KitShared.Get(pp, "damageDealt"))),
                "bossDmg", GoldenInt(Num(KitShared.Get(pp, "bossDamage"))),
                "heal", GoldenInt(Num(KitShared.Get(pp, "healingDone"))),
                "deaths", Num(KitShared.Get(pp, "deaths")),
                "layerGains", lgOut);
        }

        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var units = new List<object>();
        foreach (var u in b.allyUnits)
        {
            object refv;
            if (u.uid != null) refv = u.uid;
            else
            {
                string k = (u.ownerId == null ? "undefined" : Convert.ToString(u.ownerId, System.Globalization.CultureInfo.InvariantCulture))
                    + "|" + u.defId;
                int c = (seen.TryGetValue(k, out var cur) ? cur : 0) + 1;
                seen[k] = c;
                refv = "~" + c;
            }
            var lo = u.def != null && u.def.TryGetValue("loadout", out var lov) ? lov as Dictionary<string, object> : null;
            object skillIndex = lo != null && lo.TryGetValue("skillIndex", out var si) && si is double ? si : null;
            object moduleId = lo != null && lo.TryGetValue("moduleId", out var mi) && mi is string ? mi : null;
            object casts = u.skill != null && !u.skill.noSkill ? (object)u.skill.activations : null;
            units.Add(KitShared.L(
                u.ownerId ?? "-", refv, u.kind, u.defId, skillIndex, moduleId,
                GoldenR2(u.hp), u.alive ? 1.0 : 0.0, (double)u.deploySeq,
                u.stats.kills, GoldenInt(u.stats.dmg), GoldenInt(u.stats.taken), GoldenInt(u.stats.heal),
                u.stats.attacks, casts));
        }

        var enemies = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        foreach (var u in b.units)
        {
            if (u.side != "enemy") continue;
            string key = u.defId ?? "";
            if (!enemies.TryGetValue(key, out var e)) enemies[key] = e = new List<double> { 0, 0, 0, 0, 0 };
            e[0]++;
            if (u.removeReason == "killed") e[1]++;
            else if (u.removeReason == "leak") e[2]++;
            e[3] += u.stats.dmg;
            e[4] += u.stats.taken;
        }
        var enemiesOut = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in enemies)
            enemiesOut[kv.Key] = KitShared.L(kv.Value[0], kv.Value[1], kv.Value[2],
                GoldenInt(kv.Value[3]), GoldenInt(kv.Value[4]));

        var kinds = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var er in b.errors)
        {
            var ed = er as Dictionary<string, object>;
            string label = KitShared.Get(ed, "label") as string ?? "";
            string who = KitShared.Get(ed, "who") as string ?? "";
            string message = KitShared.Get(ed, "message") as string ?? "";
            string line = label + "|" + who + "|" + message;
            kinds.Add(line.Length > 120 ? line.Substring(0, 120) : line);
        }

        return KitShared.M(
            "kind", KitShared.Get(sc, "kind"), "stageId", KitShared.Get(sc, "stageId"),
            "modeId", KitShared.Get(sc, "modeId"), "round", Num(KitShared.Get(sc, "round")),
            "seed", Num(KitShared.Get(sc, "seed")), "waveId", KitShared.Get(sc, "waveId") ?? null,
            "time", GoldenR2(Num(KitShared.Get(res, "time"))), "ticks", (double)ticks,
            "reason", KitShared.Get(res, "reason"),
            "killed", Num(KitShared.Get(res, "killed")), "total", Num(KitShared.Get(res, "total")),
            "unspawned", (double)((KitShared.Get(res, "unspawned") as List<object>)?.Count ?? 0),
            "bossHpLeft", KitShared.Get(res, "bossHpLeft") is double bh ? (object)GoldenInt(bh) : null,
            "rngDraws", GoldenRngDraws(Num(KitShared.Get(spec, "seed")), b.rng.State()),
            "errors", KitShared.M("count", b.errorCount, "kinds", kinds.Cast<object>().ToList()),
            "players", players, "units", units, "enemies", enemiesOut,
            "hooks", GoldenHooks.Select(x => (object)hooks[x]).ToList(),
            "events", new Dictionary<string, object>(ev.ToDictionary(kv => kv.Key, kv => (object)kv.Value), StringComparer.Ordinal),
            "fx", new Dictionary<string, object>(fx.ToDictionary(kv => kv.Key, kv => (object)kv.Value), StringComparer.Ordinal),
            "snaps", snapChain,
            "snapsFull", string.Join(" ", fullSnaps));
    }

    static double Num(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : 0;

    /// <summary>临时诊断：按顶层键/子键比较两个摘要（打印前 12 处不同）。</summary>
    static void GoldenDiff(Dictionary<string, object> got, Dictionary<string, object> want, string indent)
    {
        if (got == null || want == null) return;
        int shown = 0;
        foreach (var k in want.Keys.Union(got.Keys).OrderBy(x => x, StringComparer.Ordinal))
        {
            if (shown >= 12) break;
            got.TryGetValue(k, out var g);
            want.TryGetValue(k, out var w);
            if (Canon(g) == Canon(w)) continue;
            shown++;
            if (g is Dictionary<string, object> gd && w is Dictionary<string, object> wd)
            {
                var sub = wd.Keys.Union(gd.Keys).OrderBy(x => x, StringComparer.Ordinal)
                    .Where(x => !Equals(gd.TryGetValue(x, out var gv) ? Plain(gv) : null,
                        wd.TryGetValue(x, out var wv) ? Plain(wv) : null))
                    .Take(12).Select(x => x + ":" + Plain(gd.TryGetValue(x, out var gv2) ? gv2 : "<missing>")
                        + "/" + Plain(wd.TryGetValue(x, out var wv2) ? wv2 : "<missing>"));
                Console.WriteLine(indent + k + "{" + string.Join(", ", sub) + "}");
            }
            else if (g is List<object> gl && w is List<object> wl)
            {
                var sub = Enumerable.Range(0, Math.Max(gl.Count, wl.Count))
                    .Where(x => !Equals(x < gl.Count ? Plain(gl[x]) : null, x < wl.Count ? Plain(wl[x]) : null))
                    .Take(12).Select(x => x + ":" + Plain(x < gl.Count ? gl[x] : "<missing>")
                        + "/" + Plain(x < wl.Count ? wl[x] : "<missing>"));
                Console.WriteLine(indent + k + "[" + string.Join(", ", sub) + "]");
            }
            else Console.WriteLine(indent + k + "=" + Plain(g) + " / " + Plain(w));
        }
    }

    static string Plain(object v)
    {
        if (v == null) return "null";
        if (v is double d) return d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        if (v is bool b) return b ? "true" : "false";
        if (v is string s) return "\"" + s + "\"";
        if (v is List<object> l) return "[" + string.Join(",", l.Select(Plain)) + "]";
        if (v is Dictionary<string, object> o)
            return "{" + string.Join(",", o.Keys.OrderBy(x => x, StringComparer.Ordinal).Select(x => x + ":" + Plain(o[x]))) + "}";
        return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>`r2`：两位小数；±Infinity → "inf"；NaN → null（golden.mjs）。</summary>
    static object GoldenR2(double v)
    {
        if (double.IsNaN(v)) return null;
        if (double.IsInfinity(v)) return "inf";
        return Math.Floor(v * 100 + 0.5) / 100;
    }

    /// <summary>`int`（Math.round）。</summary>
    static double GoldenInt(double v)
        => double.IsNaN(v) || double.IsInfinity(v) ? 0 : Math.Floor(v + 0.5);

    /// <summary>`rngDraws(seed, state)`：mulberry32 已抽次数（server/sim/rng.js）。</summary>
    static double GoldenRngDraws(double seed, uint state)
    {
        const int STEP = 0x6d2b79f5;
        int inv = STEP;
        for (int i = 0; i < 5; i++)
        {
            int p = unchecked(STEP * inv);
            inv = unchecked(inv * (2 - p));
        }
        uint s0 = unchecked((uint)(long)Math.Truncate(seed));
        if (s0 == 0) s0 = 0x9e3779b9;
        uint diff = unchecked(state - s0);
        return unchecked((uint)unchecked((int)diff * inv));
    }
}
