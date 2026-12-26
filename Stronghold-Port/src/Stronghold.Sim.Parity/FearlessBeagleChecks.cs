using System;
using System.Collections.Generic;
using System.Linq;
using Stronghold.Sim;
using Map = System.Collections.Generic.Dictionary<string, object>;
static partial class Program
{
    static int CheckFearlessBeagleSuite(string root)
    {
        Map Read(string name) => (Map)Json.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(root, name + ".json")));
        var config = Read("config"); var chess = Read("chess");
        var data = new SimData.DataSource(new Map { ["config"] = config, ["chess"] = chess, ["tokens"] = Read("tokens") });
        var selected = chess.Values.Cast<Map>().Where(c => Equals(c["charId"], "char_x_stardust_beagle2")).ToList();
        if (selected.Count != 2) throw new Exception("Expected normal and golden Fearless Beagle");
        foreach (var rec in selected)
        {
            bool gold = (bool)rec["isGolden"];
            var low = Potential.AtPotential(rec, 1);
            var st=(Map)low["stats"];
            if ((double)st["cost"]!=23 || (double)st["respawnTime"]!=70 ||
                (double)st["def"]!=(gold?724:532) || (double)KitShared.TalentBb(low,0)["guard_cut"]!=.24)
                throw new Exception("Potential 1 stats or talent");
            var bare=LoadoutRecord.Apply(low,LoadoutRecord.Resolve(low,KitShared.M("moduleId","none")));
            var bstats=(Map)bare["stats"];
            if ((double)bstats["def"]!=(gold?574:432) || (double)bstats["maxHp"]!=(gold?3328:2854) ||
                KitShared.TalentBb(bare,0).ContainsKey("module_def_stack")) throw new Exception("Module removal");
            foreach (Map skill in (List<object>)rec["skills"])
                CheckFearlessBeagle(data, SimData.NormalizeChess(new Map(rec) { ["skill"] = skill }));
        }
        Console.WriteLine("PASS 4 Fearless Beagle skill checks");
        return 0;
    }

    static void CheckFearlessBeagle(SimData.DataSource data, Map def)
    {
        var b = new Battle(new BattleOpts { data = data, autoFinish = false });
        b.grid = new Grid(Enumerable.Repeat(new string('r', Constants.COLS), Constants.ROWS).ToArray(), null, 9, 12, 0, 10);
        var u = MakeKitUnit(b, def);
        b.SetupUnit(u); b.RefreshRange(u);
        var mate = MakeKitUnit(b, def);
        mate.tileR = 6; mate.y = 6;
        b.SetupUnit(mate); b.RefreshRange(mate);
        // Avoid a second copy's talents in the same team; a separate ordinary ally exercises coverage.
        b.Retreat(mate, "expired", true);
        var other = new Map(def) { ["id"] = "test_guard_mate", ["charId"] = "char_122_beagle", ["subProf"] = "protector" };
        var a = MakeKitUnit(b, other);
        a.tileR = 6; a.y = 6; b.SetupUnit(a); b.RefreshRange(a);
        void Check(bool ok, string msg)
        {
            if (b.errors.Count > 0) throw new Exception("Fearless Beagle hook: " + string.Join(" ", b.errors[0]));
            if (!ok) throw new Exception("Fearless Beagle: " + msg + " " + u.skill.id);
        }
        Unit Enemy(int r,int c) { var x=b.SpawnEnemy("dummy", KitShared.M("pos", KitShared.L((double)r,(double)c),"mods",KitShared.M("hpMul",1000.0))); b.BuildEnemyIndex(); return x; }
        var own=Enemy(5,5); own.blockedBy=u; u.blocking.Add(own);
        var guarded=Enemy(6,6); guarded.blockedBy=a; a.blocking.Add(guarded);
        Check(Ai.AcquireTargets(b,u,Ai.EffectiveProfile(u)).FirstOrDefault()==guarded, "ally-blocked targeting priority");
        bool gold=u.defId.EndsWith("_b");
        Check(u.rangeKeys.Count==3 && Math.Abs(u.s.bat-2.4)<.00001 && u.s.blockCnt==3, "range, attack interval and block");
        double before=u.s.def;
        var testDamage=b.MakeDamage(KitShared.M("amount",1800.0,"type","phys","isAttack",true,"canDodge",false));
        double lostBlocked=b.DealDamage(own,a,testDamage); a.hp=a.maxHp;
        a.blocking.Clear(); guarded.blockedBy=null;
        double lostUnblocked=b.DealDamage(own,a,b.MakeDamage(KitShared.M("amount",1800.0,"type","phys","isAttack",true,"canDodge",false)));
        Check(lostBlocked>0 && lostUnblocked>lostBlocked && Math.Abs(lostBlocked/lostUnblocked-.73)<.001, "damage mitigation conditional on blocking: "+lostBlocked+"/"+lostUnblocked);
        a.hp=a.maxHp;
        var hits=new List<HitCtx>();
        b.On("hit",(ctx,_)=>hits.Add((HitCtx)ctx),0,u);
        if(u.skill.id=="skchr_stardust_beagle2_1")
        {
            Check(u.skill.manual && u.skill.initSp==(gold?16:15) && u.skill.baseSpCost==(gold?28:32) && u.skill.duration==(gold?18:16),"S1 SP/duration");
            Check(u.skill.Activate("manual",true),"S1 activation");
            Check(u.s.def>before,"module defense stack");
            a.skill.SetSpTotal(0);
            b.DealDamage(own,a,b.MakeDamage(KitShared.M("amount",900.0,"type","phys","isAttack",true,"canDodge",false)));
            Check(hits.Any(h=>h.target==own && h.dmg.tags.Contains("fearlessBeagle")) && a.skill.sp>0,"S1 counter and SP");
            u.skill.End(); hits.Clear(); a.hp=a.maxHp;
            b.DealDamage(own,a,b.MakeDamage(KitShared.M("amount",900.0,"type","phys","isAttack",true,"canDodge",false)));
            Check(!hits.Any(h=>h.dmg.tags.Contains("fearlessBeagle")),"S1 end");
        }
        else
        {
            Check(!u.skill.manual && u.skill.spType=="attack" && u.skill.initSp==(gold?5:4) && u.skill.baseSpCost==(gold?12:13),"S2 SP");
            u.skill.SetSpTotal(0);
            b.Emit("attack",KitShared.M("attacker",a,"targets",new List<Unit>{own},"isSkill",false));
            Check(u.skill.sp==1,"S2 allied attack SP");
            u.skill.SetSpTotal(u.skill.baseSpCost);u.skill.Tick(.01);
            Check(u.skill.activations>0 && u.s.def>before,"S2 automatic activation and module");
            hits.Clear();
            void Strike(Unit attack)=>b.DealDamage(attack,own,b.MakeDamage(KitShared.M("amount",100.0,"type","phys","isAttack",true,"canDodge",false)));
            Strike(a); Strike(a); Strike(u); Strike(u);
            Check(hits.Count(h=>h.dmg.tags.Contains("fearlessBeagle"))==2,"one extra hit per recipient");
            Check(own.buffs.Any(x=>x.status=="sluggish"),"S2 sluggish");
        }
        for (int i=0;i<12;i++)
        {
            if (u.skill.active) u.skill.End();
            u.skill.Activate("manual",true);
        }
        var stack=u.FindBuff("fearlessBeagle:module");
        Check(stack != null && stack.stacks==(gold?8:6) &&
            Math.Abs(stack.mods["defPct"]-(gold?.08:.06))<.00001,"module stack cap");
    }
}
