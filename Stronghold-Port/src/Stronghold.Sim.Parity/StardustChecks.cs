using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stronghold.Sim;
using Map = System.Collections.Generic.Dictionary<string, object>;

static partial class Program
{
    static int CheckStardust(string root)
    {
        Map Read(string name) => (Map)Json.Parse(File.ReadAllText(Path.Combine(root, name + ".json")));
        var config = Read("config");
        var version = (string)((Map)config["version"])["id"];
        var chess = Read("chess");
        var battle = new Battle { data = new SimData.DataSource(new Map { ["config"] = config, ["chess"] = chess }) };
        int count = 0;
        foreach (var rec in chess.Values.Cast<Map>())
        {
            var def = SimData.NormalizeChess(rec);
            var original = Content.KitOf(def, null, true);
            var star = Content.KitOf(def, null, true, version);
            bool dusk = Equals(rec["charId"], "char_2015_dusk");
            if ((star != original) != (dusk || Equals(rec["charId"], "char_x_stardust_beagle2")) || Content.KitOf(def, null, true, "act3autochess@V3_1_1") != original)
                throw new Exception("Unexpected routing " + rec["chessId"]);
            if (!dusk) continue;
            bool golden = (bool)rec["isGolden"];
            var bare = LoadoutRecord.Apply(rec, LoadoutRecord.Resolve(rec, KitShared.M("moduleId", "none")));
            var bareStats = (Map)bare["stats"];
            if ((double)bareStats["atk"] != (golden ? 671 : 583) || (double)bareStats["maxHp"] != (golden ? 1625 : 1331)
                || KitShared.ModuleOn(bare) || KitShared.TraitBb(bare).ContainsKey("atk_scale")
                || (double)KitShared.TalentBb(bare,1)["atk_scale"] != 1.1 || (double)KitShared.TalentBb(bare,1)["res_down"] != 6)
                throw new Exception("Dusk base stats or talent with module removed");
            var injected = new Map { [(string)rec["baseId"]] = original };
            if (Content.KitOf(def, injected, true, version) != original) throw new Exception("Pack priority");
            foreach (Map skill in (List<object>)rec["skills"])
            {
                var selected = SimData.NormalizeChess(new Map(rec) { ["skill"] = skill });
                var kit = Content.SetupUnitKit(battle, new Unit(new UnitInit { kind = "op", def = selected }));
                string id = (string)skill["skillId"];
                if (!(kit["skill"] is SkillSpec spec) || spec.kind != (id == "skchr_dusk_1" ? "charges" : "duration")
                    || !ReferenceEquals(spec, ((Map)kit["skills"])[id]) || !kit.ContainsKey("install") || !kit.ContainsKey("talents"))
                    throw new Exception("Skill mismatch " + id);
                count++;
            }
        }
        var data = new SimData.DataSource(new Map { ["config"] = config, ["chess"] = chess, ["tokens"] = Read("tokens") });
        foreach (var rec in chess.Values.Cast<Map>().Where(c => Equals(c["charId"], "char_2015_dusk")))
            foreach (Map skill in (List<object>)rec["skills"])
                CheckDusk(data, SimData.NormalizeChess(new Map(rec) { ["skill"] = skill }));
        foreach (var rec in chess.Values.Cast<Map>().Where(c => Equals(c["charId"], "char_x_stardust_beagle2")))
            foreach (Map skill in (List<object>)rec["skills"])
                CheckFearlessBeagle(data, SimData.NormalizeChess(new Map(rec) { ["skill"] = skill }));
        Console.WriteLine("PASS 4 Fearless Beagle skill checks");
        if (count != 6) throw new Exception("Expected six Dusk variants");
        Console.WriteLine($"PASS {chess.Count} routing checks, {count} Dusk skills");
        return 0;
    }

    static void CheckDusk(SimData.DataSource data, Map def)
    {
        var b = new Battle(new BattleOpts { data = data, autoFinish = false });
        b.grid = new Grid(Enumerable.Repeat(new string('r', Constants.COLS), Constants.ROWS).ToArray(), null, 9, 12, 0, 10);
        var u = MakeKitUnit(b, def);
        u.tileR = 10; u.y = 10;
        b.SetupUnit(u);
        b.RefreshRange(u);
        Unit[] Live() => b.allyUnits.Where(t => t.ownerUnit == u && t.alive).ToArray();
        void Check(bool ok, string label)
        {
            if (b.errors.Count > 0) throw new Exception(string.Join(" ", b.errors[0]));
            if (!ok) throw new Exception(label + " live=" + Live().Length);
        }
        Unit Enemy(int row, int col)
        {
            var e = b.SpawnEnemy("dummy", KitShared.M("pos", KitShared.L((double)row,(double)col),
                "mods", KitShared.M("hpMul", 1000.0)));
            b.BuildEnemyIndex();
            return e;
        }
        var ofx = new WiringFakeOfx { idx = KitShared.M("version", 3.0, "units", KitShared.M("char_2015_dusk", new Map())) };
        ofx.lib.UnionWith(new[] { "dusk_skill_01_hit", "dusk_skill_01_hit_02" });
        var wiring = new VfxWiringRunner(ofx, new WiringOpts());
        var view = KitShared.M("id", 7.0, "info", KitShared.M("spine", "char_2015_dusk", "skillIndex", 2.0));
        if (!ofx.lib.IsSubsetOf(wiring.KeysFor(new List<Map> {view}).OfType<string>()))
            throw new Exception("Dusk S1 hit layers missing on S3 preload");
        void CheckInk(int expected, Unit at = null)
        {
            var events = b.DrainEvents().OfType<List<object>>().Where(e => e.Count >= 5 &&
                Equals(e[0], "fx") && Equals(e[1], "duskInkBurst")).ToList();
            Check(events.Count == expected, "ink burst event count " + events.Count);
            foreach (var e in events)
            {
                double x = (double)e[2], y = (double)e[3];
                ofx.spawns.Clear();
                Check(at == null || (at.x == x && at.y == y), "ink burst location");
                Check(wiring.SimFx((string)e[1],x,y,(Map)e[4]) && ofx.spawns.Count == 2 &&
                    ofx.lib.SetEquals(ofx.spawns.Select(s => (string)s["k"])) &&
                    ofx.spawns.All(s => !(bool)s["loop"] && ((List<object>)s["pos"]).SequenceEqual(
                        KitShared.L(x-10,y-9,0.0))), "ink burst prefab placement");
            }
        }
        void Kill(int col)
        {
            b.Remove(Enemy(10,col), "killed");
            b.time += .11;
            b.RunScheduled();
            Check(true, "kill");
        }
        bool form = u.skill.id == "skchr_dusk_3";
        int initialCount = form ? 2 : 1;
        void ClearPets() { foreach (var t in Live()) b.Retreat(t, "expired", true); }
        var opening = Enemy(10, u.skill.id == "skchr_dusk_2" ? 9 : u.skill.id == "skchr_dusk_3" ? 8 : 7);
        double initialHp = opening.hp;
        u.skill.SetSpTotal(u.skill.baseSpCost);
        Check(u.skill.id == "skchr_dusk_1" ? u.skill.OnAboutToAttack() : u.skill.Activate("manual",true),
            "empty-field activation");
        Check(Live().Length == initialCount && Live().Any(t => t.tileC == opening.x && t.tileR == 10) &&
            (form ? opening.hp < initialHp : opening.hp == initialHp) && Live().All(t => t.rangeKeys.Count == 9), "empty-field summon on enemy");
        CheckInk(form ? 1 : 0);
        u.skill.End();
        ClearPets();
        b.grid.SetObstacle(10, (int)opening.x, true);
        u.skill.Activate("manual",true);
        Check(Live().Length == initialCount && Live().All(t => Math.Max(Math.Abs(t.tileC - opening.x),
            Math.Abs(t.tileR - 10)) == 1), "nearby summon on blocked tile");
        CheckInk(form ? 1 : 0);
        u.skill.End();
        b.grid.SetObstacle(10, (int)opening.x, false);
        b.Remove(opening, "leak");
        ClearPets();
        u.skill.Activate("manual",true);
        Check(Live().Length == initialCount && Live().All(t => u.rangeKeys.Contains(t.tileR * Constants.COLS + t.tileC)),
            "no enemies fallback");
        CheckInk(form ? 1 : 0);
        u.skill.End();
        ClearPets();
        var road = b.grid;
        b.grid = new Grid(Enumerable.Repeat(new string('X', Constants.COLS), Constants.ROWS).ToArray(), null, 9, 12, 0, 10);
        u.skill.Activate("manual",true);
        Check(!Live().Any(), "no deployable cells");
        u.skill.End();
        b.grid = road;
        if (form)
        {
            Kill(6);
            u.skill.Activate("manual",true);
            Check(Live().Length == 2, "S3 starting with one token");
            CheckInk(2);
            u.skill.End();
            ClearPets();
        }
        u.skill.Reset();
        Kill(6);
        Kill(7);
        Check(Live().Length == 2, "spawn");
        b.time += 60;
        b.RunScheduled();
        Check(Live().Length == 2, "permanent summons");
        CheckInk(0);
        var first = Live()[0];
        var low = Live()[1];
        low.hp = 1;
        var target = Enemy(low.tileR, low.tileC);
        double before = target.hp;
        Kill(6);
        CheckInk(1,low);
        Check(first.alive && !low.alive && Live().Length == 2 && Live().All(t => t.hpRatio == 1), "lowest hp reset");
        Check(target.hp < before && target.buffs.Any(x => x.key == "dusk:slow"), "reset damage and slow");
        b.TickBuffs(4);
        var old = Live();
        Check(u.skill.Activate("manual",true), "activate");
        CheckInk(form ? 4 : 2);
        Check(old.All(t => !t.alive) && Live().Length == 2 && Live().All(t => t.rangeKeys.Count == 9), "skill reset");
        Check(target.buffs.Single(x => x.key == "dusk:slow").timeLeft == 6, "slow refresh");
        var probe = Enemy(10,6);
        void Hit(Unit source) => b.DealDamage(source, probe, b.MakeDamage(KitShared.M("type","true","amount",1.0)));
        Hit(target);
        Check(!probe.buffs.Any(x => x.key == "dusk:res"), "foreign source");
        Hit(Live()[0]);
        Check(probe.buffs.Single(x => x.key == "dusk:res").stacks == 1, "token source and overlapping ranges");
        Hit(u);
        Check(probe.buffs.Single(x => x.key == "dusk:res").stacks == 2, "owner source");
        for (int i = 0; i < 4; ++i)
            b.DealDamage(u, target, b.MakeDamage(KitShared.M("type","true","amount",1.0)));
        Check(target.buffs.Any(x => x.key == "dusk:res" && x.stacks == 3
            && x.mods["resFlat"] == (u.defId.EndsWith("_b") ? -8 : -6)), "module res stacks");
        u.skill.End();
        Check(Live().All(t => t.rangeKeys.Count == 5), "range restore");
        before = target.hp;
        var fallen = Live().Last();
        b.Retreat(fallen, "killed", true);
        CheckInk(1,fallen);
        Check(target.hp < before && target.buffs.Any(x => x.key == "dusk:slow" && x.stacks == 3), "death burst");
        Hit(u);
        Check(probe.buffs.Single(x => x.key == "dusk:res").stacks == 2, "no new stacks after skill");
        b.TickBuffs(5.9);
        Check(target.buffs.Any(x => x.key == "dusk:slow"), "slow before expiration");
        b.TickBuffs(.2);
        Check(!target.buffs.Any(x => x.key == "dusk:slow"), "slow expired");
        before = target.hp;
        b.Retreat(u);
        b.TickBuffs(60);
        Check(target.buffs.Single(x => x.key == "dusk:res").stacks == 3, "persistent resistance reduction");
        Check(!Live().Any() && target.hp == before, "owner cleanup");
        // Exercise real attack acquisition and damage using a fresh battlefield.
        b = new Battle(new BattleOpts { data = data, autoFinish = false });
        b.grid = new Grid(Enumerable.Repeat(new string('r', Constants.COLS), Constants.ROWS).ToArray(), null, 9, 12, 0, 10);
        u = MakeKitUnit(b, def);
        u.tileR = 10; u.y = 10;
        b.SetupUnit(u);
        b.RefreshRange(u);
        bool gold = u.defId.EndsWith("_b");
        bool Near(double a, double expected) => Math.Abs(a - expected) < .0001;
        Kill(6); Kill(7);
        Check(u.maxHp == (gold ? 1805 : 1431) && u.atk == (gold ? 731 : 623) && u.rangeKeys.Count == 9, "Dusk module stats and range");
        var pet = Live()[0];
        Check(pet.s.maxHp == 1598 && pet.atk == 318 && pet.s.def == 241 && pet.s.res == 50
            && pet.s.blockCnt == 1 && Near(pet.s.bat,1.8), "token attributes");
        var hits = new List<HitCtx>();
        b.On("hit", (ctx, _) => hits.Add((HitCtx)ctx), 0, u);
        var sk = u.skill;
        double baseAtk = u.atk;
        var marked = Enemy(10,6);
        double ArtsHit(Unit source) => b.DealDamage(source, marked, b.MakeDamage(KitShared.M("type","arts","amount",100.0)));
        Check(Near(ArtsHit(u),100), "unblocked target");
        marked.blockedBy = pet;
        Check(Near(ArtsHit(u),115) && Near(ArtsHit(pet),100), "own summon blocker");
        marked.blockedBy = u;
        Check(Near(ArtsHit(u),100), "unrelated blocker");
        marked.blockedBy = null;
        b.Remove(marked,"leak");
        hits.Clear();
        void Attack(Unit a, Unit t)
        {
            Ai.PerformAttack(b, a, Ai.EffectiveProfile(a), new List<Unit> {t});
            b.projectiles.Update(2);
            Check(true, "attack");
        }
        if (sk.id == "skchr_dusk_1")
        {
            Check(sk.initSp == (gold ? 4 : 3) && sk.baseSpCost == (gold ? 11 : 12) && !sk.manual, "S1 SP");
            var victim = Enemy(10,6);
            var corner = Enemy(11,8);
            sk.SetSpTotal(sk.baseSpCost);
            Ai.UpdateAlly(b,u,.1);
            var brush = hits.Where(h => h.dmg.tags.Contains("dusk:brush")).ToList();
            Check(brush.Count(h => h.target == victim) == 1 && brush.Count(h => h.target == corner) == 1
                && brush.Count(h => h.target.kind == "token") == 2 && brush.All(h => Near(h.dmg.amount, baseAtk*(gold?4.8:3.6))),
                "S1 overlap and friendly damage " + brush.Count);
            Check(!sk.active && Live().Length == (gold ? 0 : 2) && Live().All(t => t.hp < t.maxHp), "S1 damage applied");
            Console.WriteLine($"S1 ATK {u.atk}, survivors {Live().Length}, HP {Live().FirstOrDefault()?.hp ?? 0}");
            if (Live().Length == 0) Kill(7);
            pet = Live()[0];
            hits.Clear();
            Attack(pet,victim);
            Check(hits.Any(h => h.source == pet && Near(h.dmg.amount, baseAtk*(gold?.36:.24))), "S1 bonus");
            b.time += 5.01;
            hits.Clear();
            Attack(pet,victim);
            Check(!hits.Any(h => h.dmg.tags.Contains("dusk:brush")), "S1 expiry");
        }
        else if (sk.id == "skchr_dusk_2")
        {
            Check(sk.initSp == 12 && sk.baseSpCost == (gold?24:26) && sk.duration == 16 && sk.manual,"S2 SP");
            var victim = Enemy(10,6);
            var near = Enemy(10,7);
            var far = Enemy(11,7);
            sk.Activate("manual",true);
            Check(u.rangeKeys.Count == 13 && Near(u.atk,baseAtk*(gold?2.43:2.1)), "S2 stats " + u.atk + " cells " + u.rangeKeys.Count);
            Check(Near(victim.buffs.Single(x => x.key == "dusk:slow").mods["moveMul"],.56), "S2 slow");
            Check(Near(u.s.interval,.8) && Live().All(t => Near(t.s.interval,.8)), "S2 initial intervals");
            Kill(9);
            int extended = 10 * Constants.COLS + 10;
            Check(u.rangeKeys.Contains(extended), "S2 token range");
            Kill(10);
            Check(Live().Any(t => t.tileC == 10 && t.tileR == 10), "S2 summon from extended range");
            Kill(7);
            Check(Live().All(t => Near(t.s.interval,.8)), "S2 new summon interval");
            Check(Live().Length == 4, "S2 cap");
            foreach (var a in new[] {u,Live()[0]})
            {
                hits.Clear();
                Attack(a,victim);
                Check(hits.Any(h => h.target == near && h.dmg.isSplash && Near(h.dmg.amount,a.atk*(gold?.88:.64)))
                    && !hits.Any(h => h.target == far), "S2 splash " + a.name);
                Check(new[] {victim,near}.All(e => e.buffs.Any(x => x.status == "stun" && x.source == a && Near(x.timeLeft,.3)))
                    && !far.buffs.Any(x => x.status == "stun"), "S2 stun " + a.name);
                b.TickBuffs(.31);
                Check(!victim.buffs.Any(x => x.status == "stun") && !near.buffs.Any(x => x.status == "stun"), "S2 stun expiry");
            }
            sk.End();
            Kill(7);
            Check(Live().Length == 4 && Live().All(t => t.profile.splashRadius == 0 && Near(t.s.interval,1.8))
                && Near(u.s.interval,1.6) && !u.rangeKeys.Contains(extended), "S2 retain and restore");
            Attack(Live()[0],victim);
            Check(!victim.buffs.Any(x => x.status == "stun"), "S2 stun removed");
            b.Retreat(Live()[0],"expired",true);
            Kill(6);
            Check(Live().Length == 3, "S2 no replenishment");
        }
        else
        {
            Check(sk.initSp == 32 && sk.baseSpCost == (gold?44:46) && sk.duration == (gold?36:33) && sk.manual,"S3 SP");
            sk.Activate("manual",true);
            Check(u.rangeKeys.Count == 18 && Near(u.atk,baseAtk*(gold?2.04:1.8)), "S3 stats");
            var victim = Enemy(10,6);
            CheckInk(4);
            var higher = Live()[0];
            pet = Live()[1];
            b.AddBuff(higher, KitShared.M("key","test:hp","mods",KitShared.M("hpPct",1.0)));
            Check(higher.maxHp > pet.maxHp, "test HP modifier applied");
            higher.hp = 1200;
            pet.hp = 1000;
            Check(higher.hpRatio < pet.hpRatio && Ai.AcquireTargets(b,u,Ai.EffectiveProfile(u)).Single() == pet,
                "S3 uses absolute health rather than ratio or spawn order");
            pet.hp = 1;
            Check(Near(KitShared.Num(sk.bb["revive_prob"]),.6), "S3 revival probability");
            hits.Clear();
            Ai.UpdateAlly(b,u,.1);
            CheckInk(2,pet);
            var bursts = hits.Where(h => h.target == victim && h.dmg.tags.Contains("dusk:ink")).ToList();
            Check(bursts.Count == 2 && Near(bursts[0].dmg.amount,u.atk*(gold?2.84:2.34))
                && Near(bursts[1].dmg.amount,u.atk*(gold?1.24:1.1)), "S3 two bursts " + bursts.Count);
            Check(!pet.alive && Live().Length == 2 && u.s.aspd == 104, "S3 respawn and speed");
            for (int i = 0; i < 12; i++) b.Kill(Live()[0],u);
            Check(u.s.aspd == 140, "S3 speed cap");
            b.Remove(victim,"leak");
            var distant = Enemy(10,8);
            b.Kill(Live().First(t => t.tileC == 6),u);
            Check(Live().Any(t => t.tileC == 8), "S3 reposition");
            b.Remove(distant,"leak");
            var previous = Live();
            foreach (var t in previous) b.Kill(t,u);
            Check(Live().Length == 2 && previous.All(oldPet => !oldPet.alive && Live().Any(t =>
                t.tileR == oldPet.tileR && t.tileC == oldPet.tileC && t.hpRatio == 1)), "S3 empty field revives in place");
            Check(Ai.AcquireTargets(b,u,Ai.EffectiveProfile(u)).Single().ownerUnit == u, "S3 empty field targeting");
            var blocked = Enemy(10,5);
            b.grid.SetObstacle(10,5,true);
            b.Kill(Live().First(t => t.tileC == 8),u);
            Check(Live().Any(t => t.tileC == 8 && t.tileR == 10), "S3 unavailable enemy tile");
            b.grid.SetObstacle(10,5,false);
            b.Remove(blocked,"leak");
            foreach (var t in Live()) b.Retreat(t,"expired",true);
            victim = Enemy(10,6);
            Check(Ai.AcquireTargets(b,u,Ai.EffectiveProfile(u)).Contains(victim), "S3 fallback");
            sk.End();
            Check(u.s.aspd == 100, "S3 speed cleanup");
            Kill(6);
            sk.Activate("manual",true);
            int revivals = 0;
            for (int i = 0; i < 40; i++)
            {
                while (Live().Length > 1) b.Retreat(Live()[0],"expired",true);
                if (!Live().Any()) Kill(6);
                b.Kill(Live()[0],victim);
                if (Live().Any()) revivals++;
            }
            Check(revivals > 0 && revivals < 40 && u.s.aspd == 100, "S3 enemy kill revival");
            sk.End();
        }
        Console.WriteLine($"PASS Dusk combat {u.defId} {u.skill.id}");
    }
}
