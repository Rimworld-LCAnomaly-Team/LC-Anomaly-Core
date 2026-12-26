using HarmonyLib;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Defs;
using LCAnomalyCore.Misc;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static LC17Validation.GameplayValidation;
using static LC17Validation.ValidationComponent;
using Damage = LCAnomalyCore.Defs.DamageDefOf;
using Terminal = LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal;

namespace LC17Validation;

internal static class SignalsValidation
{
    internal static readonly string[] Units={"GalaxyChild","NamelessFetus","Rudolta","Porccubus"};
    internal static readonly string[] Tools={"Theresia","TreeSap","Shelter","Mirror","SkinProphecy",
        "Happiness","Bracelet","Adjuster","HellTrain"};
    private static int Now=>GenTicks.TicksGame;
    private static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException("Signals: "+message);
    }

    private static void Jump(int ticks)=>Find.TickManager.DebugSetTicksGame(Now+ticks);
    private static Hediff Effect(Pawn p,string id)=>
        p.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("LC_Archive"+id));
    private static HediffComp Modifier(Pawn p,string id)=>((HediffWithComps)Effect(p,id)).comps.Single();
    private static void Update(Pawn p,string id)
    {
        float value=0;
        Modifier(p,id).CompPostTick(ref value);
    }

    private static Pawn Staff(Map map,IntVec3 pos,int level=50)
    {
        var p=SpawnValidationColonist(map,pos,healthy:true);
        var stats=p.GetComp<CompPawnStatus>();
        stats.SetPawnStatusEnabled(true);
        foreach (var v in Enum.GetValues<EPawnStatus>()) stats.GetPawnStatusLevel(v).Status=level;
        return p;
    }

    private static void Remove(Pawn p)
    {
        if (p.Corpse is {Destroyed:false} body) body.Destroy();
        if (!p.Dead && !p.Destroyed)
        {
            // Destroyed test pawns can survive in tales. Do not save the weapon verb left in their cooldown.
            p.stances?.CancelBusyStanceHard();
            p.Destroy();
        }
    }

    private static void Finish(Terminal t,Pawn p,LC_StudyResult result=LC_StudyResult.Normal)=>
        Traverse.Create(t.HeldAbnormality).Method("Finish",p,result).GetValue();

    private static void Inside(Terminal t)=>Traverse.Create(t.HeldAbnormality).Method("TickContained").GetValue();

    private static Terminal Capture(Map map,string name)
    {
        string id=Tools.Contains(name)?"LC"+name:name;
        var room=SpawnTestContainmentTerminal(map);
        var egg=ThingDef.Named(id+"Egg");
        Check(room.TryCaptureThing(ThingMaker.MakeThing(egg)),id+" capture");
        var pawn=room.HeldPawn;
        Check(pawn?.def.defName==id && room.IsHoldingTool==Tools.Contains(name) &&
            Patch_RoomContainment.IsContainedInRoom(pawn),id+" binding");
        Check(DefDatabase<AbnormalityCodexEntryDef>.GetNamed(id)!=null,id+" codex");
        Check(pawn.TakeDamage(new DamageInfo(Damage.LC_RedDamage,120)).totalDamageDealt==0,id+" immunity");
        _=room.GetGizmos().ToArray();
        _=room.GetInspectString();
        Remember(pawn,id);
        if (room.IsHoldingTool)
        {
            var comp=room.HeldToolComp;
            Check(comp.StudyUnlocksComp.Props.studyNotes.Count==4,id+" incomplete log");
            _=comp.GetToolStatusInspectString();
            _=comp.GetPlatformGizmos().ToList();
            pawn.DynamicDrawPhaseAt(DrawPhase.Draw,pawn.DrawPos);
            SignalPreview.Export(comp,name);
            if (name=="HellTrain") SignalPreview.Export(comp,"Express");
        }
        else
        {
            var worker=Staff(map,pawn.Position,62);
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LC17_SIGNALS_REVIEW")))
            {
                worker.apparel.DestroyAll();
                worker.apparel.Wear((Apparel)ThingMaker.MakeThing(ThingDef.Named("Apparel_"+id+"Suit")),false);
                worker.Drawer.renderer.SetAllGraphicsDirty();
            }
            ArchiveValidation.Render(pawn,room.HeldAbnormality,id);
            OrchardValidation.VerifyUnlocks(pawn,pawn.GetComp<CompEgoExtractable>(),id);
            OrchardValidation.Weapon(worker,pawn,id);
            Remove(worker);
        }
        Log.Message("[LC17] Signals capture passed "+name);
        return room;
    }

    internal static void Run(Map map,bool loading)
    {
        Rand.PushState(122498);
        try
        {
            if (loading) { Resume(map); return; }
            if (Now<3000) Find.TickManager.DebugSetTicksGame(3200);
            EgoSkillValidation.Targets(map);
            OrchardWardrobe.Verify(map,Units);
            Dictionary<string,Terminal> rooms=new();
            foreach (var id in Units.Concat(Tools)) rooms.Add(id,Capture(map,id));
            Verify(map,rooms);
            Log.Message("[LC17] Signals passed: 4 HE, 9 tools, 4 skills, 3 projectile pairs, 1 melee contact, 20 observation levels.");
        }
        finally { Rand.PopState(); }
    }

    private static void Verify(Map map,Dictionary<string,Terminal> rooms)
    {
        VerifyChild(map,rooms);
        VerifyInfant(map,rooms);
        VerifyThorns(map,rooms["Porccubus"]);
        VerifySleigh(map,rooms["Rudolta"]);
        ToolsTest(map,rooms);
        DailyEffects(map,rooms);
        EquipmentEffects(map,rooms);
        Portrait(map,rooms["Shelter"].HeldToolComp);
        VerifyDepartments(map,rooms);
        Checkpoint(map,rooms);
    }

    private static void VerifyChild(Map map,Dictionary<string,Terminal> rooms)
    {
        var child=rooms["GalaxyChild"];
        var c=child.HeldAbnormality;
        var a=Staff(map,child.HeldPawn.Position);
        var b=Staff(map,a.Position);
        Check(c.QliphothCountCurrent==1 && c.QliphothCountMax==5,"starting counter");
        Finish(child,a);
        Check(c.QliphothCountCurrent==1 && Effect(a,"Pebble")!=null,"first pebble");
        Finish(child,a);
        Check(c.QliphothCountCurrent==2,"repeat work");
        var mind=a.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        mind.Severity=.5f;
        Jump(299);
        Update(a,"Pebble");
        Check(Mathf.Abs(mind.Severity-.5f)<.001f,"early pebble heal");
        Jump(1);
        Update(a,"Pebble");
        Check(Mathf.Abs(mind.Severity-(.5f-1.3f/DamageUtils.GetMaxMentalPoints(a)))<.002f,"pebble heal");
        // An inactive world pawn must not receive the iron maiden exception.
        var remote=Staff(map,child.HeldPawn.Position);
        Finish(child,remote);
        var remoteMind=remote.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        remoteMind.Severity=.5f;
        var returnCell=remote.Position;
        remote.DeSpawn();
        Jump(300);
        while (!child.HeldPawn.IsHashIntervalTick(30)) Jump(1);
        Inside(child);
        Update(remote,"Pebble");
        Check(Mathf.Abs(remoteMind.Severity-.5f)<.001f,"pebble healed an off-map worker");
        GenSpawn.Spawn(remote,returnCell,map);
        Update(remote,"Pebble");
        Check(Mathf.Abs(remoteMind.Severity-.5f)<.001f,"banked off-map healing");
        remote.health.RemoveHediff(Effect(remote,"Pebble"));
        Remove(remote);

        var chamber=SpawnTestContainmentTerminal(map);
        Check(chamber.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named("WeCanChangeAnythingEgg"))),"iron maiden capture");
        var iron=chamber.HeldToolComp;
        var holder=Staff(map,chamber.HeldPawn.Position);
        Finish(child,holder);
        var chamberMind=holder.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        chamberMind.Severity=.5f;
        Check(iron.TryAcceptEnclosedUser(holder) && !holder.Spawned,"iron maiden entry");
        Jump(300);
        Inside(child);
        Check(Math.Abs(chamberMind.Severity-.5f)<.001f,"early iron maiden recovery");
        Jump(300);
        Inside(child);
        Check(Math.Abs(chamberMind.Severity-(.5f-.65f/DamageUtils.GetMaxMentalPoints(holder)))<.001f,
            "iron maiden half recovery "+chamberMind.Severity);
        iron.OnContinuousEnd(holder,600,false);
        iron.EjectEnclosedContents();
        holder.health.RemoveHediff(Effect(holder,"Pebble"));
        Remove(holder);
        Check(c.QliphothCountCurrent==2,"nonlethal pebble cleanup");

        List<DamageDef> cost=new();
        void Catch(Pawn target,ref DamageInfo hit)
        {
            if (hit.Instigator!=child.HeldPawn || target!=a) return;
            Check(hit.Amount==8,"pebble cost "+hit.Amount);
            cost.Add(hit.Def);
            hit.SetAmount(0);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Catch;
        try
        {
            Traverse.Create(rooms["Porccubus"].HeldAbnormality).Method("StudyEvent_Normal",a).GetValue();
            Update(a,"Pebble");
            Check(cost.Count==0,"job cleanup re-entry");
            Jump(1);
            Update(a,"Pebble");
            Update(a,"Pebble");
        }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage-=Catch; }
        Check(c.QliphothCountCurrent==1 && cost.SequenceEqual(new[]{Damage.LC_RedDamage,Damage.LC_WhiteDamage}),
            "outside work damage and counter");
        Finish(child,b);
        for(int i=0;i<6;i++) Finish(child,b);
        Check(c.QliphothCountCurrent==5,"maximum");
        a.Kill(null);
        Check(c.QliphothCountCurrent==1,"a single holder death must cost four, not eight");
        c.QliphothCountCurrent=0;
        Jump(1);
        Inside(child);
        Check(b.Dead && !c.Escaped && c.QliphothCountCurrent==1,"pebble meltdown");
        Remove(a);
        Remove(b);
        Jump(300);
        Log.Message("[LC17] Signals pebbles passed.");
    }

    private static void VerifyInfant(Map map,Dictionary<string,Terminal> rooms)
    {
        var room=rooms["NamelessFetus"];
        var c=room.HeldAbnormality;
        var state=Traverse.Create(c);
        var neighbor=rooms["Rudolta"].HeldAbnormality;
        neighbor.QliphothCountCurrent=2;
        var witness=Staff(map,room.HeldPawn.Position);
        c.QliphothCountCurrent=0;
        Jump(1);
        Inside(room);
        Check(!c.CanBeStudiedNow(out _) && !c.Escaped &&
            c.GetPlatformGizmos().OfType<Command_Action>().Any(g=>g.defaultLabel=="LC_Signal_Roulette".Translate().ToString()),"roulette lock");
        var cry=SoundValidation.Held(state,"voice","LC_Archive_NamelessFetus_Cry");
        int cries=0;
        void Count(Pawn p,ref DamageInfo hit)
        {
            if (hit.Instigator!=room.HeldPawn) return;
            if (p==witness && hit.Def==Damage.LC_WhiteDamage && hit.Amount is >=8 and <=12) cries++;
            hit.SetAmount(0);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Count;
        try
        {
            Jump(599);
            Inside(room);
            Check(cries==0 && neighbor.QliphothCountCurrent==2,"early cry");
            Check(SoundValidation.Held(state,"voice","LC_Archive_NamelessFetus_Cry")==cry,"repeated cry");
            Jump(1);
            Inside(room);
            Check(cries==1 && neighbor.QliphothCountCurrent==1 && cry.Ended,"department cry "+cries);
            SoundValidation.Held(state,"voice","LC_Archive_NamelessFetus_Wail");
        }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage-=Count; }
        neighbor.QliphothCountCurrent=2;
        rooms["Porccubus"].HeldAbnormality.QliphothCountCurrent=2;
        state.Method("Roll").GetValue();
        Check(!string.IsNullOrEmpty(c.GetPlatformInspectString()) && state.Field("offering").GetValue<Pawn>()==null &&
            state.Field("seen").GetValue<List<Pawn>>().Count>0,"roulette candidates");
        Jump(90);
        Inside(room);
        var p=state.Field("offering").GetValue<Pawn>();
        var cell=state.Field("destination").GetValue<IntVec3>();
        Check(p is {Dead:false,InMentalState:false} && cell.IsValid,"selected pawn");
        p.Position=cell;
        p.Notify_Teleported();
        Jump(15);
        Inside(room);
        foreach(var clip in new[]{"Open","Take","Pull"})
        {
            Check(state.Field("clip").GetValue<string>()==clip && !p.Dead,"sacrifice "+clip);
            SoundValidation.Held(state,"voice",null);
            Jump(120);
            Inside(room);
        }
        Check(p.Dead && (p.Corpse==null || p.Corpse.Destroyed) && c.QliphothCountCurrent==1,"bite");
        Jump(121);
        Inside(rooms["GalaxyChild"]);
        Check(rooms["GalaxyChild"].HeldAbnormality.QliphothCountCurrent==1,"linked child should have cried and reset");
        if (witness!=p) Remove(witness);
        Log.Message("[LC17] Signals sacrifice passed.");
    }

    private static void VerifyThorns(Map map,Terminal room)
    {
        var c=room.HeldAbnormality;
        var plant=room.HeldPawn;
        var state=Traverse.Create(c);
        var worker=Staff(map,plant.Position);
        c.QliphothCountCurrent=1;
        Finish(room,worker,LC_StudyResult.Good);
        Check(!worker.Dead && c.QliphothCountCurrent==2,"Porccubus positive work");
        Jump(39);
        Inside(room);
        Check(!worker.Dead,"early execution");
        Jump(1);
        Inside(room);
        Check(worker.Dead,"Temperance III execution");
        Remove(worker);
        var expert=Staff(map,plant.Position,95);
        Finish(room,expert,LC_StudyResult.Good);
        Jump(120);
        Inside(room);
        Check(!expert.Dead,"Temperance V execution");
        Finish(room,expert,LC_StudyResult.Bad);
        Finish(room,expert,LC_StudyResult.Bad);
        Jump(1);
        Inside(room);
        Check(c.Escaped && room.HeldPawn==null && state.Field("clip").GetValue<string>()=="Vanish","thorns breach");
        var tick=state.Method("TickBreached");
        Jump(110);
        tick.GetValue();
        Check(state.Field("clip").GetValue<string>()=="Appear" && plant.GetRoom()!=room.ContainmentRoom,$"thorns teleport {state.Field("clip").GetValue<string>()} {plant.Position} {room.ContainmentRoom} {plant.GetRoom()} {c.Escaped}");
        var start=OrchardValidation.Lane(map);
        plant.Position=start;
        plant.Notify_Teleported();
        expert.Position=start+IntVec3.East*6;
        expert.Notify_Teleported();
        Jump(80);
        tick.GetValue();
        float Before()=>LCEntityHealthUtility.GetTotalInjuryDamage(plant);
        float initial=Before();
        void Strike()=>plant.TakeDamage(new DamageInfo(Damage.LC_RedDamage,12,instigator:expert));
        Strike();
        Check(Before()==initial,"distant source bypassed thorns");
        expert.Position=start+IntVec3.East;
        expert.Notify_Teleported();
        Strike();
        Check(Before()>initial,"near source rejected");
        var novice=Staff(map,start,40);
        novice.Position=start+IntVec3.East*2;
        novice.Notify_Teleported();
        var hits=new List<float>();
        void Collect(Pawn p,ref DamageInfo hit)
        {
            if (hit.Instigator!=plant) return;
            hits.Add(hit.Amount);
            hit.SetAmount(0);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Collect;
        try
        {
            foreach (var (level,min,max) in new[]{(40,9,24),(70,3,8),(95,1,4)})
            {
                novice.GetComp<CompPawnStatus>().GetPawnStatusLevel(EPawnStatus.Temperance).Status=level;
                Jump(120);
                tick.GetValue();
                Check(state.Field("enemy").GetValue<Pawn>()==novice && plant.Position==start,"target priority "+level);
                Jump(39);
                tick.GetValue();
                Check(hits.Count==0,"early thorn attack");
                Jump(1);
                tick.GetValue();
                Check(hits.Count==1 && hits[0]>=min && hits[0]<=max,"thorns damage "+level+" "+string.Join(",",hits));
                hits.Clear();
            }
        }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage-=Collect; }
        novice.GetComp<CompPawnStatus>().GetPawnStatusLevel(EPawnStatus.Temperance).Status=40;
        var mind=novice.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        mind.Severity=.999f;
        Jump(120);
        tick.GetValue();
        Jump(40);
        tick.GetValue();
        Check(novice.Dead,"thorn panic must be fatal");
        Remove(novice);
        Remove(expert);
        state.Field("breachDay").SetValue(GenDate.DaysPassed-1);
        tick.GetValue();
        Check(!c.Escaped && room.HeldPawn==plant && c.QliphothCountCurrent==2,"return on next day");
        Log.Message("[LC17] Signals Porccubus contact and return passed.");
    }

    private static void VerifySleigh(Map map,Terminal room)
    {
        var pawn=room.HeldPawn;
        var c=room.HeldAbnormality;
        var state=Traverse.Create(c);
        c.QliphothCountCurrent=0;
        Jump(1);
        Inside(room);
        Check(c.Escaped && room.HeldPawn==null,"sleigh breach");
        var lane=OrchardValidation.Lane(map);
        pawn.Position=lane;
        pawn.Notify_Teleported();
        var tick=state.Method("TickBreached");
        var near=Staff(map,lane);
        near.Position=lane+IntVec3.East*3;
        var far=Staff(map,lane);
        far.Position=lane+IntVec3.East*10;
        int contacts=0;
        void Spill(Pawn p,ref DamageInfo hit)
        {
            if (hit.Instigator!=pawn) return;
            if (p==near && hit.Def==Damage.LC_WhiteDamage && hit.Amount is >=5 and <=7) contacts++;
            if (p==far && pawn.GetRoom().PsychologicallyOutdoors) throw new InvalidOperationException("outdoor blood range");
            hit.SetAmount(0);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Spill;
        try
        {
            tick.GetValue();
            Check(state.Field("destination").GetValue<IntVec3>().IsValid && state.Field("enemy").GetValue<Pawn>()==null,"wander goal");
            Jump(179);
            tick.GetValue();
            Check(contacts==0,"early spill");
            Jump(1);
            tick.GetValue();
            Check(contacts==1,"sleigh spill");
        }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage-=Spill; }
        Remove(near);
        Remove(far);
        // The think tree must actually execute the job, including the 60-tick override check.
        state.Field("destination").SetValue(lane+IntVec3.East*8);
        for (int i=0;i<240 && pawn.Position==lane;i++) Find.TickManager.DoSingleTick();
        Check(pawn.Position!=lane && pawn.Position.x>lane.x && !state.Field("left").GetValue<bool>(),
            $"sleigh did not move east, job {pawn.CurJobDef} at {pawn.Position}");
        state.Field("breachDay").SetValue(GenDate.DaysPassed-1);
        tick.GetValue();
        Check(!c.Escaped && room.HeldPawn==pawn,"sleigh return");
        Log.Message("[LC17] Signals sleigh passed.");
    }

    private static void ToolsTest(Map map,Dictionary<string,Terminal> rooms)
    {
        var worker=Staff(map,FindSafeBuildingCell(map));
        var stats=worker.GetComp<CompPawnStatus>();
        int Total()=>Enum.GetValues<EPawnStatus>().Sum(t=>stats.GetPawnStatusLevel(t).Status);
        foreach (var name in Tools) Check(rooms[name].HeldToolComp.CanUseTool(worker).Accepted,name+" rejected an employee");
        var mirror=rooms["Mirror"].HeldToolComp;
        mirror.OnToolUsed(worker);
        Check(Total()==200,"mirror initial sum");
        for(int i=1;i<=9;i++)
        {
            mirror.OnToolUsed(worker);
            Check(Total()==Math.Max(60,200-20*i) && Enum.GetValues<EPawnStatus>().All(type=>
                stats.GetPawnStatusLevel(type).Status is >=15 and <=100),"mirror lower bound "+i);
        }
        var book=rooms["SkinProphecy"].HeldToolComp;
        float amount=0;
        void Observe(Pawn target,ref DamageInfo hit)
        {
            if (target!=worker) return;
            amount=hit.Amount;
            hit.SetAmount(0);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Observe;
        try
        {
            float[] factors={1.25f,1.55f,1.9f,2.3f,2.3f,2.3f,2.3f,2.3f};
            for(int i=0;i<factors.Length;i++)
            {
                book.OnToolUsed(worker);
                int expected=15+Math.Min(100,15*(i+1));
                Check(stats.GetStudyStatus(EPawnStatus.Prudence)==expected && DamageUtils.GetMaxMentalPoints(worker)==expected &&
                    Total()==60,"prophecy temporary points "+i);
                worker.TakeDamage(new DamageInfo(Damage.LC_WhiteDamage,10));
                Check(Mathf.Abs(amount-10*factors[i])<.01f,"prophecy white damage "+i+" "+amount);
                worker.TakeDamage(new DamageInfo(Damage.LC_BlackDamage,10));
                Check(amount==10,"prophecy changed black");
            }
        }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage-=Observe; }
        Traverse.Create(Modifier(worker,"Prophecy")).Field("day").SetValue(GenDate.DaysPassed-1);
        Update(worker,"Prophecy");
        Check(stats.GetStudyStatus(EPawnStatus.Prudence)==15,"prophecy day change");
        Remove(worker);
        Log.Message("[LC17] Signals mirror and prophecy passed.");

        worker=Staff(map,FindSafeBuildingCell(map),70);
        stats=worker.GetComp<CompPawnStatus>();
        var sap=rooms["TreeSap"].HeldToolComp;
        var sapState=Traverse.Create(sap);
        void Harm()
        {
            var bruise=HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Bruise"),worker,worker.RaceProps.body.corePart);
            bruise.Severity=5;
            worker.health.AddHediff(bruise,worker.RaceProps.body.corePart);
        }
        Harm();
        Check(Math.Abs(LCEntityHealthUtility.GetTotalInjuryDamage(worker)-5f)<.01f,"sap initial wound");
        sap.OnToolUsed(worker);
        var fatalAt=Traverse.Create(Modifier(worker,"Sap")).Field("fatal").GetValue<int>();
        Check(LCEntityHealthUtility.GetTotalInjuryDamage(worker)<.01f && fatalAt==0,
            $"sap safe dose, injuries={LCEntityHealthUtility.GetTotalInjuryDamage(worker)}, fatal={fatalAt}");
        Harm();
        Jump(60);
        Update(worker,"Sap");
        Check(LCEntityHealthUtility.GetTotalInjuryDamage(worker)<.01f,"sap regeneration");
        var other=Staff(map,worker.Position);
        for (int i=0;i<5;i++) sap.OnToolUsed(other);
        Check(sapState.Field("doses").GetValue<int>()==4,"shared sap cap");
        var effect=Traverse.Create(Modifier(other,"Sap"));
        effect.Field("fatal").SetValue(Now+1200);
        Jump(1199);
        Update(other,"Sap");
        Check(!other.Dead,"early sap burst");
        Jump(1);
        Update(other,"Sap");
        Check(other.Dead && sapState.Field("doses").GetValue<int>()==0,"sap burst reset");
        Remove(other);

        var bracelet=rooms["Bracelet"].HeldToolComp;
        bracelet.OnEquipped(worker);
        Check(stats.GetStudyStatus(EPawnStatus.Fortitude)==85,"bracelet bonus");
        Harm();
        for (int i=0;i<180;i++)
        {
            Jump(1);
            bracelet.TickWhileHeld();
            bracelet.CompTick();
        }
        Check(bracelet.CurrentEquipTicks==180 && Math.Abs(LCEntityHealthUtility.GetTotalInjuryDamage(worker)-2.6f)<.03f,
            "bracelet tick ownership and heal "+bracelet.CurrentEquipTicks+" "+LCEntityHealthUtility.GetTotalInjuryDamage(worker));
        bracelet.OnEquippableTick(worker,30,360);
        Check(Math.Abs(LCEntityHealthUtility.GetTotalInjuryDamage(worker)-2.6f)<.03f,"repeated bracelet heal");
        bracelet.OnUnequipped(worker,180,true);
        Check(stats.GetStudyStatus(EPawnStatus.Fortitude)==70,"bracelet cleanup");
        Jump(1);
        bracelet.CompTick();
        Check(worker.Dead && !bracelet.IsEquipped,"injured return");
        Remove(worker);
        worker=Staff(map,FindSafeBuildingCell(map));
        bracelet.OnEquipped(worker);
        for(int i=0;i<4499;i++)
        {
            Jump(1);
            bracelet.TickWhileHeld();
        }
        Check(!worker.Dead,"early overheal");
        Jump(1);
        bracelet.TickWhileHeld();
        Check(worker.Dead && !bracelet.IsEquipped,"overheal missed");
        Remove(worker);
        worker=Staff(map,FindSafeBuildingCell(map));
        stats=worker.GetComp<CompPawnStatus>();
        var adjuster=rooms["Adjuster"].HeldToolComp;
        adjuster.OnEquipped(worker);
        Check(stats.GetStudyStatus(EPawnStatus.Justice)==65 && DamageUtils.GetMaxMentalPoints(worker)==40,"adjuster bonus");
        adjuster.OnUnequipped(worker,1800,true);
        Jump(1);
        adjuster.CompTick();
        Check(!worker.Dead && stats.GetStudyStatus(EPawnStatus.Justice)==50 && DamageUtils.GetMaxMentalPoints(worker)==50,
            "adjuster safe return");
        adjuster.OnEquipped(worker);
        adjuster.OnUnequipped(worker,1799,true);
        Jump(1);
        adjuster.CompTick();
        Check(worker.Dead,"early return");
        Remove(worker);
        Log.Message("[LC17] Signals sap, bracelet and adjuster passed.");

        worker=Staff(map,FindSafeBuildingCell(map));
        stats=worker.GetComp<CompPawnStatus>();
        var box=rooms["Happiness"].HeldToolComp;
        void EndSession(int ticks)
        {
            box.OnContinuousStart(worker);
            for(int i=1;i<=ticks;i++) box.OnContinuousTick(worker,1,i);
            box.RequestStopContinuous();
            box.OnContinuousEnd(worker,ticks,true);
        }
        EndSession(61);
        Check(Enum.GetValues<EPawnStatus>().All(t=>stats.GetStudyStatus(t)==51) && Total()==200,"YES offset");
        EndSession(121);
        Check(Enum.GetValues<EPawnStatus>().All(t=>stats.GetStudyStatus(t)==49) && Total()==200,"NO offset");
        EndSession(60); EndSession(60);
        Check(!worker.Dead,"four sessions should be safe");
        EndSession(60);
        Jump(36);
        Update(worker,"Answer");
        Check(worker.Dead && box.UseCount==5 && box.TotalUseTicks==362,"fifth session");
        Remove(worker);
        worker=Staff(map,FindSafeBuildingCell(map));
        var music=rooms["Theresia"].HeldToolComp;
        var mind=worker.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        mind.Severity=.6f;
        music.OnContinuousStart(worker);
        for(int i=1;i<=300;i++) music.OnContinuousTick(worker,1,i);
        Check(Math.Abs(mind.Severity-.4f)<.002f,"Theresia group recovery "+mind.Severity);
        for(int i=301;i<=1800;i++) music.OnContinuousTick(worker,1,i);
        Check(!music.StopRequested,"early panic");
        music.OnContinuousTick(worker,1,1801);
        Check(music.StopRequested,"Theresia timeout");
        music.OnContinuousEnd(worker,1801,true);
        Jump(1);
        music.CompTick();
        Check(worker.InMentalState,"Theresia panic");
        Remove(worker);
        Log.Message("[LC17] Signals answer and Theresia passed.");

        var shelter=rooms["Shelter"].HeldToolComp;
        worker=Staff(map,FindSafeBuildingCell(map),95);
        mind=worker.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        mind.Severity=.8f;
        Check(shelter.TryAcceptEnclosedUser(worker) && !worker.Spawned && shelter.EnclosedOccupant==worker,"shelter entry");
        for (int i=1;i<=1800;i++)
        {
            Jump(1);
            shelter.TickWhileHeld();
            shelter.CompTick();
            if (i==300) Check(Math.Abs(mind.Severity-(.8f-8f/95f))<.002f,"shelter heal");
        }
        int Zero()=>Units.Count(k=>rooms[k].HeldAbnormality.QliphothCountCurrent==0);
        Check(shelter.CurrentSessionTicks==1800 && Zero()==0,$"early shelter meltdown {shelter.CurrentSessionTicks}, zero={Zero()}");
        for(int i=0;i<300;i++) { Jump(1); shelter.TickWhileHeld(); }
        Check(Zero()==1,"shelter meltdown count");
        shelter.RequestStopContinuous();
        Check(worker.Spawned && !shelter.HasEnclosedOccupant && shelter.CurrentSessionTicks==0,"shelter exit");
        foreach (string id in Units)
        {
            var c=rooms[id].HeldAbnormality;
            if(c.QliphothCountCurrent==0) c.QliphothCountCurrent=1;
            Jump(1); Inside(rooms[id]);
        }
        Remove(worker);
        Log.Message("[LC17] Signals shelter passed.");
    }

    private static void EquipmentEffects(Map map,Dictionary<string,Terminal> rooms)
    {
        var lane=OrchardValidation.Lane(map);
        var worker=Staff(map,lane,75);
        // Staff spawns within four cells. Put the shooter on the cleared line as well as the target.
        worker.Position=lane;
        worker.Notify_Teleported();
        var pendant=(Apparel)ThingMaker.MakeThing(ThingDef.Named("Accessory_GalaxyChild"));
        worker.apparel.Wear(pendant,false);
        var wound=HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Bruise"),worker,worker.RaceProps.body.corePart);
        wound.Severity=6;
        worker.health.AddHediff(wound,worker.RaceProps.body.corePart);
        var mind=worker.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        mind.Severity=.75f;
        Jump(299);
        worker.health.HealthTick();
        Check(wound.Severity>5.99f && Effect(worker,"Pendant")!=null,"pendant equipped, no early heal");
        Jump(1);
        worker.health.HealthTick();
        Check(Math.Abs(wound.Severity-4.2f)<.01f && Math.Abs(mind.Severity-(.75f-1.8f/75))<.002f,"pendant healing");
        worker.apparel.Remove(pendant);
        Check(Effect(worker,"Pendant")==null,"discarded pendant");
        pendant.Destroy();

        var gear=(ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_Porccubus"));
        worker.equipment.DestroyAllEquipment();
        worker.equipment.AddEquipment(gear);
        var foe=(Pawn)GenSpawn.Spawn(PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Thrumbo")),
            lane+IntVec3.East*6,map);
        foe.Position=lane+IntVec3.East*6;
        foe.Notify_Teleported();
        var received=new List<int>();
        var black=new List<float>();
        void Observe(Pawn target,ref DamageInfo hit)
        {
            if (hit.Instigator!=worker || target!=foe) return;
            if (hit.Def==Damage.LC_BlackDamage) black.Add(hit.Amount);
            else if (hit.Def==Damage.LC_WhiteDamage)
            {
                Check(hit.Amount==2 && hit.Weapon==null,"pollen magnitude or recursion");
                received.Add(Now);
            }
        }
        void Fire()
        {
            var bullet=(Projectile)GenSpawn.Spawn(ThingMaker.MakeThing(ThingDef.Named("Bullet_EgoWeapon_Porccubus")),lane,map);
            bullet.Launch(worker,lane.ToVector3Shifted(),foe,foe,ProjectileHitFlags.IntendedTarget,false,gear);
            var tick=Traverse.Create(bullet).Method("TickInterval",1);
            for(int i=0;i<50 && bullet.Spawned;i++) tick.GetValue();
            Check(bullet.Destroyed && Effect(foe,"Pollen")!=null,"live projectile pollen");
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Observe;
        try
        {
            Fire();
            Jump(42);
            Fire();
            Check(black.Count==2 && black.All(amount=>amount is >=1 and <=4),"pollen direct hits "+string.Join(",",black));
            int from=Now;
            for (int i=1;i<=301;i++)
            {
                Jump(1);
                foe.health.HealthTick();
            }
            Check(received.SequenceEqual(Enumerable.Range(1,5).Select(n=>from+n*60)) && Effect(foe,"Pollen")==null,
                "pollen must refresh one timer, "+string.Join(",",received.Select(n=>n-from)));
            var ability=worker.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("LC_Art_Porccubus"),true);
            // Validate damage with a second attacker without replacing the equipped review frames.
            EgoSkillValidation.Motion(worker,foe,ability,"Porccubus",exportFrames:false);
            Check(black.Count==3 && black[2] is >=17 and <=23 && Effect(foe,"Pollen")!=null,"skill pollen");
            var captive=rooms["Porccubus"].HeldPawn;
            captive.TakeDamage(new DamageInfo(Damage.LC_BlackDamage,3,instigator:worker,weapon:gear.def));
            Check(Effect(captive,"Pollen")==null,"pollen bypassed containment");
        }
        finally
        {
            Patch_Thing_TakeDamage.OnIncomingDamage-=Observe;
            Remove(foe);
            Remove(worker);
        }
        Log.Message("[LC17] Signals pendant, live projectile, pollen refresh and skill passed.");
    }

    private static void DailyEffects(Map map,Dictionary<string,Terminal> rooms)
    {
        var cell=FindSafeBuildingCell(map);
        var box=rooms["Happiness"].HeldToolComp;
        var bracelet=rooms["Bracelet"].HeldToolComp;
        var adjuster=rooms["Adjuster"].HeldToolComp;
        var book=rooms["SkinProphecy"].HeldToolComp;
        void Yesterday(Pawn p,string id)=>Traverse.Create(Modifier(p,id)).Field("day").SetValue(GenDate.DaysPassed-1);
        var holder=Staff(map,cell);
        Finish(rooms["GalaxyChild"],holder);
        Yesterday(holder,"Pebble");
        holder.health.HealthTick();
        Check(Effect(holder,"Pebble")==null,"pebble did not expire");
        Remove(holder);

        foreach(var (level,active) in new[]{(50,false),(40,false),(40,true)})
        {
            var p=Staff(map,cell,level);
            box.OnContinuousStart(p);
            Traverse.Create(box).Field("currentSessionTicks").SetValue(3600);
            box.OnContinuousEnd(p,3600,true);
            Check(p.GetComp<CompPawnStatus>().GetStudyStatus(EPawnStatus.Justice)==100,"answer maximum");
            if (active) box.OnContinuousStart(p);
            Yesterday(p,"Answer");
            p.health.HealthTick();
            if (active) box.OnContinuousEnd(p,0,true);
            Check(p.Dead==(level==40 && !active),"answer next day threshold "+level+"/"+active);
            if (!p.Dead) Check(p.GetComp<CompPawnStatus>().GetStudyStatus(EPawnStatus.Justice)==level,"answer persisted");
            Remove(p);
        }
        var carrier=Staff(map,cell);
        bracelet.OnEquipped(carrier);
        var bruise=HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Bruise"),carrier,carrier.RaceProps.body.corePart);
        bruise.Severity=4;
        carrier.health.AddHediff(bruise,carrier.RaceProps.body.corePart);
        Traverse.Create(bracelet).Field("day").SetValue(GenDate.DaysPassed-1);
        Jump(1);
        bracelet.CompTick();
        Check(carrier.Dead && !bracelet.IsEquipped,"injured bracelet wearer survived rollover");
        Remove(carrier);
        foreach (bool reader in new[]{true,false})
        {
            var p=Staff(map,cell,75);
            if (reader) book.OnToolUsed(p); else adjuster.OnEquipped(p);
            DamageUtils.ApplyMentalDamage(p,200,new DamageInfo(Damage.LC_WhiteDamage,200));
            Check(p.InMentalState,"panic failed "+reader);
            Jump(1);
            if (reader)
            {
                p.health.HealthTick();
                Jump(29);
                p.health.HealthTick();
                Check(!p.Dead,"early prophecy death");
                Jump(1);
                p.health.HealthTick();
            }
            else adjuster.CompTick();
            Check(p.Dead,"panic should be lethal "+reader);
            Remove(p);
        }
        Log.Message("[LC17] Signals day boundary, active session and panic consequences passed.");
    }

    private static void Portrait(Map map,CompAbnormalityTool shelter)
    {
        var room=SpawnTestContainmentTerminal(map);
        Check(room.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named("PortraitOfAnotherWorldEgg"))),"portrait capture");
        var portrait=room.HeldToolComp;
        var ward=Staff(map,room.HeldPawn.Position);
        var sub=Staff(map,FindSafeBuildingCell(map));
        portrait.OnToolUsed(ward);
        var partner=Traverse.Create(portrait).Property("SubstitutePawn").GetValue<Pawn>();
        Check(partner!=null && partner.Spawned,"portrait partner");
        if (partner!=sub) { Remove(sub); sub=partner; }
        var state=Traverse.Create(shelter);
        float oldSub=LCEntityHealthUtility.GetTotalInjuryDamage(sub);
        float oldWard=LCEntityHealthUtility.GetTotalInjuryDamage(ward);
        Check(shelter.TryAcceptEnclosedUser(sub),"shelter partner");
        void Redirect(float amount)=>ward.TakeDamage(new DamageInfo(Damage.LC_RedDamage,amount));
        Redirect(4);
        Check(Traverse.Create(portrait).Property("SubstitutePawn").GetValue<Pawn>()==sub &&
            LCEntityHealthUtility.GetTotalInjuryDamage(sub)>oldSub && LCEntityHealthUtility.GetTotalInjuryDamage(ward)==oldWard,
            $"sheltered redirect parent={sub.ParentHolder?.GetType().Name}, alive={!sub.Dead} assigned={Traverse.Create(portrait).Property("SubstitutePawn").GetValue<Pawn>()==sub} ward={LCEntityHealthUtility.GetTotalInjuryDamage(ward)} sub={LCEntityHealthUtility.GetTotalInjuryDamage(sub)} total={Traverse.Create(portrait).Property("TotalDamageRedirected").GetValue<int>()}");
        Redirect(500);
        Check(!sub.Dead && state.Field("AtZeroHealth").GetValue<bool>() && shelter.GetToolStatusInspectString()!=null,
            "portrait zero inside shelter");
        shelter.OnContinuousTick(sub,60,300);
        Check(!state.Field("AtZeroHealth").GetValue<bool>(),"zero must recover");
        shelter.RequestStopContinuous();
        Check(!sub.Dead && sub.Spawned,"unfair death after recovery");
        // Restore any injuries before the second admission to keep this test independent of pain thresholds.
        foreach (var h in sub.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList()) sub.health.RemoveHediff(h);
        Check(shelter.TryAcceptEnclosedUser(sub),"shelter re-entry");
        Redirect(500);
        shelter.RequestStopContinuous();
        Check(sub.Dead && !shelter.HasEnclosedOccupant,"fatal release");
        Remove(sub);
        Remove(ward);
        Log.Message("[LC17] Signals portrait link inside shelter, rescue and lethal release passed.");
    }

    private static void VerifyDepartments(Map map,Dictionary<string,Terminal> rooms)
    {
        Building_DepartmentCore Core(string name)
        {
            var item=(Building_DepartmentCore)ThingMaker.MakeThing(ThingDef.Named("LC_DepartmentCore_"+name));
            item.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(item,FindSafeBuildingCell(map),map);
            item.CompPower.PowerOn=true;
            return item;
        }
        var box=rooms["Theresia"].HeldToolComp;
        var cores=new[]{Core("ControlTeam"),Core("SafetyTeam")}.OrderBy(c=>
            c.Position.DistanceToSquared(box.ActivePosition)).ToArray();
        var same=Staff(map,cores[1].Position,100);
        var other=Staff(map,cores[0].Position,100);
        var visitor=Staff(map,cores[1].Position,100);
        cores[0].CompDepartmentCore.TryAssignPawn(same);
        cores[1].CompDepartmentCore.TryAssignPawn(other);
        cores[1].CompDepartmentCore.TryAssignPawn(visitor);
        var minds=new[]{same,other,visitor}.Select(p=>p.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage)).ToArray();
        void Hurt() { foreach(var m in minds) m.Severity=.9f; }
        void Restored(bool a,bool b,bool c,string label)
        {
            Check(minds.Select(m=>m.Severity<.85f).SequenceEqual(new[]{a,b,c}),
                label+" department effect "+string.Join(",",minds.Select(m=>m.Severity)));
        }
        Hurt();
        box.OnContinuousStart(visitor);
        box.OnContinuousTick(visitor,1,300);
        box.OnContinuousEnd(visitor,300,true);
        Restored(true,false,false,"Theresia");
        var station=rooms["HellTrain"].HeldToolComp;
        foreach (int lamps in new[]{3,4})
        {
            Hurt();
            Traverse.Create(station).Field("lights").SetValue(lamps);
            station.OnToolUsed(visitor);
            Restored(lamps==4,true,true,"train "+lamps);
        }
        foreach (var p in new[]{same,other,visitor}) Remove(p);
        foreach (var c in cores) c.Destroy();
        Log.Message("[LC17] Signals assigned departments and train restoration passed.");
    }

    private static MapComponent Traffic(Map map)=>map.components.Single(c=>c.GetType().Name=="SignalTraffic");
    private static System.Collections.IList Trains(Map map)=>
        Traverse.Create(Traffic(map)).Field("trains").GetValue<System.Collections.IList>();


    private static void CheckListening(CompAbnormalityTool box,bool playing)
    {
        var sound=DefDatabase<SoundDef>.GetNamedSilentFail("LC_Archive_Theresia_Listen");
        Check(box.Props.soundUsing==sound,"Theresia has incorrect sound binding");
        if (sound==null) return; // A clean checkout has no private recording.
        Check(sound.sustain && sound.subSounds.Count==1 && sound.subSounds[0].sustainLoop,
            "Theresia requires one sustained clip");
        var active=Find.SoundRoot.sustainerManager.AllSustainers.Where(s=>s.def==sound && !s.Ended).ToArray();
        foreach (var loop in active) loop.SustainerUpdate();
        Check(active.Count(s=>!s.Ended)==(playing?1:0),"Theresia loop count before/after stop: "+active.Length);
    }

    private static void StartListening(Map map,Terminal room,Pawn listener)
    {
        var box=room.HeldToolComp;
        listener.Position=EgoSkillValidation.ClearNeighbor(room.HeldPawn);
        listener.Notify_Teleported();
        Check(box.TryOrderUse(listener),"Theresia accepted no use job");
        for(int i=0;i<90 && box.CurrentSessionTicks<3;i++) Find.TickManager.DoSingleTick();
        Check(box.ActiveContinuousUser==listener && box.CurrentSessionTicks>=3,"Theresia job did not reach listening");
        CheckListening(box,true);
    }

    private static void Checkpoint(Map map,Dictionary<string,Terminal> rooms)
    {
        var station=rooms["HellTrain"].HeldToolComp;
        var seller=Traverse.Create(station);
        var user=Staff(map,FindSafeBuildingCell(map),100);
        station.CompTick();
        int Lamps()=>seller.Field("lights").GetValue<int>();
        void NextLamp()
        {
            int due=seller.Field("nextLamp").GetValue<int>();
            Check(due>Now,"station interval");
            Jump(due-Now);
            station.TickWhileHeld();
            station.CompTick();
        }
        int deadline=seller.Field("nextLamp").GetValue<int>();
        int initialUses=station.UseCount;
        Jump(59);
        station.OnToolUsed(user);
        Check(station.UseCount==initialUses+1 && Lamps()==0 && seller.Field("nextLamp").GetValue<int>()==deadline,"dark station");
        for (int n=1;n<=4;n++)
        {
            for(int j=0;j<n;j++) NextLamp();
            Check(Lamps()==n,"ticket lamps "+Lamps());
            var mind=user.health.hediffSet.GetFirstHediffOfDef(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage)
                ??user.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
            mind.Severity=.95f;
            station.OnToolUsed(user);
            Check(Lamps()==0 && Math.Abs(mind.Severity-(.95f-(n<3?.4f*n:.5f)))<.002f,
                "ticket recovery "+n+" "+mind.Severity);
        }
        Remove(user);
        for(int j=0;j<4;j++) NextLamp();
        Check(Lamps()==4 && Trains(map).Count==0,"early train");
        NextLamp();
        Check(Lamps()==0 && Trains(map).Count==1,"train not dispatched");
        var traffic=Traffic(map);
        var train=Traverse.Create(Trains(map)[0]);
        var warning=SoundValidation.Held(train,"engineSound","LC_Archive_HellTrain_Start");
        Verse.Sound.Sustainer engineSound=null;
        var lane=OrchardValidation.Lane(map);
        var passenger=Staff(map,lane);
        passenger.Position=lane+IntVec3.East*4;
        passenger.Notify_Teleported();
        Remember(passenger,"passenger");
        var clear=Staff(map,lane);
        clear.Position=lane+IntVec3.East*4+IntVec3.North*3;
        clear.Notify_Teleported();
        Remember(clear,"platform");
        // Force a known straight corridor for contact assertions. The ordinary slope remains saved in production.
        var from=lane.ToVector3Shifted();
        train.Field("entry").SetValue(from);
        train.Field("exit").SetValue(from+Vector3.right*50);
        int hits=0;
        void Count(Pawn p,ref DamageInfo impact)
        {
            if (impact.Instigator!=station.parent) return;
            Check(impact.Def==Damage.LC_BlackDamage && impact.Amount==100 && p!=clear,"train off track");
            if (p==passenger) hits++;
            impact.SetAmount(0);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Count;
        try
        {
            Jump(60);
            for(int i=0;i<10;i++)
            {
                traffic.MapComponentTick();
                traffic.MapComponentUpdate();
                var rolling=SoundValidation.Held(train,"engineSound","LC_Archive_HellTrain_Move");
                engineSound??=rolling;
                Check(warning.Ended && engineSound==rolling &&
                    rolling.info.Maker.Cell==train.Property("Engine").GetValue<Vector3>().ToIntVec3().ClampInsideMap(map),
                    "train sound must move with the engine and not restart");
                if (i<4) Check(hits==0,"early train collision");
                Jump(1);
            }
        }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage-=Count; }
        Check(hits==1,"train collision count "+hits);

        var shelter=rooms["Shelter"].HeldToolComp;
        var occupant=Staff(map,rooms["Shelter"].HeldPawn.Position);
        Remember(occupant,"occupant");
        Check(shelter.TryAcceptEnclosedUser(occupant),"save shelter");
        // Keep the wearer away from the train. A random cell on this line can trigger
        // the book's panic execution while we are checking the equip timer after loading.
        var reader=Staff(map,map.Center);
        reader.Position=map.AllCells.First(cell=>Math.Abs(cell.z-lane.z)>12 && cell.x>=12 && cell.z>=12 &&
            cell.x<map.Size.x-12 && cell.z<map.Size.z-12 && cell.Standable(map) && !cell.Fogged(map) &&
            cell.GetFirstPawn(map)==null && cell.GetEdifice(map)==null);
        reader.Notify_Teleported();
        reader.drafter.Drafted=true;
        reader.drafter.FireAtWill=false;
        Remember(reader,"reader");
        rooms["SkinProphecy"].HeldToolComp.OnToolUsed(reader);
        rooms["SkinProphecy"].HeldToolComp.OnToolUsed(reader);
        rooms["TreeSap"].HeldToolComp.OnToolUsed(reader);
        rooms["Bracelet"].HeldToolComp.OnEquipped(reader);
        Finish(rooms["GalaxyChild"],reader);
        var listener=Staff(map,rooms["Theresia"].HeldPawn.Position);
        Remember(listener,"listener");
        StartListening(map,rooms["Theresia"],listener);
        var p=Staff(map,rooms["Happiness"].HeldPawn.Position);
        var machine=rooms["Happiness"].HeldToolComp;
        p.Position=EgoSkillValidation.ClearNeighbor(rooms["Happiness"].HeldPawn);
        p.Notify_Teleported();
        Remember(p,"answer");
        Check(machine.TryOrderUse(p),"ordered happiness job");
        for (int i=0;i<90 && !machine.IsActiveContinuous;i++) Find.TickManager.DoSingleTick();
        Check(machine.ActiveContinuousUser==p && p.Position==machine.parent.Position && p.CurJobDef==LCAnomalyCore.Defs.JobDefOf.LC_UseAbnormalityTool,
            "real channel position "+p.Position+" expected "+machine.parent.Position+" job "+p.CurJobDef);
        Check(Trains(map).Count==1,"train ended before checkpoint");
        // A separate reader walks into a passing carriage. Verify the actual 100-point
        // event, then limit the wound to isolate the black hit's mental consequence.
        var probe=Staff(map,lane);
        Remember(probe,"probe");
        var engine=train.Property("Engine").GetValue<Vector3>().ToIntVec3();
        var onRail=GenRadial.RadialCellsAround(engine,10,true).First(cell=>
            cell.InBounds(map) && cell.z==lane.z && cell.x<=engine.x && cell.Standable(map) &&
            !cell.Fogged(map) && cell.GetFirstPawn(map)==null);
        probe.Position=onRail;
        probe.Notify_Teleported();
        rooms["SkinProphecy"].HeldToolComp.OnToolUsed(probe);
        probe.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage).Severity=.999f;
        int collisions=0;
        void ExposeReader(Pawn target,ref DamageInfo impact)
        {
            if (impact.Instigator!=station.parent || target!=probe) return;
            Check(impact.Def==Damage.LC_BlackDamage && impact.Amount==100,"incorrect train strike");
            collisions++;
            impact.SetAmount(4);
            impact.SetHitPart(target.RaceProps.body.corePart);
            impact.SetIgnoreArmor(true);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=ExposeReader;
        try { traffic.MapComponentTick(); }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage-=ExposeReader; }
        Check(collisions==1 && !probe.Dead && probe.InMentalState,"train did not panic the exposed reader");
        Update(probe,"Prophecy");
        Check(Traverse.Create(Modifier(probe,"Prophecy")).Field("fatal").GetValue<int>()==Now+30,
            "missing delayed prophecy execution");
        Log.Message("[LC17] Signals saving: occupied shelter, active answer job, wearer, two readings, sap, pebble, train after first hit.");
    }

    private static void Resume(Map map)
    {
        Dictionary<string,Terminal> rooms=new();
        foreach (var id in Units.Concat(Tools.Select(x=>"LC"+x)))
        {
            var room=map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().SingleOrDefault(t=>IsSaved(t.HeldPawn,id));
            Check(room?.HeldPawn?.def.defName==id && room.HeldAbnormality.HoldingPlaformTargetComp.CurrentlyContainedInRoom,
                id+" terminal did not recover its saved pawn");
            rooms[id]=room;
        }
        Pawn Saved(string id)=>map.mapPawns.AllPawnsSpawned.Single(x=>IsSaved(x,id));
        var traffic=Traffic(map);
        Check(Trains(map).Count==1,"missing moving train");
        var train=Traverse.Create(Trains(map)[0]);
        Check(train.Field("hit").GetValue<List<int>>().Contains(Saved("passenger").thingIDNumber),"train forgot its first hit");
        var shelter=rooms["LCShelter"].HeldToolComp;
        var machine=rooms["LCHappiness"].HeldToolComp;
        var probe=Saved("probe");
        int fatalAt=Traverse.Create(Modifier(probe,"Prophecy")).Field("fatal").GetValue<int>();
        Check(fatalAt>Now && fatalAt<=Now+30,"lost post-collision panic timer");
        var reader=Saved("reader");
        var wearer=rooms["LCBracelet"].HeldToolComp;
        var stats=reader.GetComp<CompPawnStatus>();
        Check(wearer.ActiveEquipper==reader && stats.GetStudyStatus(EPawnStatus.Fortitude)==65 &&
            stats.GetStudyStatus(EPawnStatus.Prudence)==80 && Effect(reader,"Sap")!=null &&
            Traverse.Create(Modifier(reader,"Pebble")).Property("Source").GetValue<Pawn>()==rooms["GalaxyChild"].HeldPawn,
            "wearer, virtue, sap or pebble after loading");
        var occupant=shelter.EnclosedOccupant;
        Check(IsSaved(occupant,"occupant") && shelter.ActiveContinuousUser==occupant && !occupant.Spawned,"lost occupant");
        var listener=Saved("listener");
        var music=rooms["LCTheresia"].HeldToolComp;
        Check(music.ActiveContinuousUser==listener,"lost listening job");
        int listening=music.CurrentSessionTicks;
        var user=Saved("answer");
        Check(machine.ActiveContinuousUser==user && user.CurJobDef==LCAnomalyCore.Defs.JobDefOf.LC_UseAbnormalityTool,
            "lost session");
        int elapsed=machine.CurrentSessionTicks;
        int equipped=wearer.CurrentEquipTicks;
        int inside=shelter.CurrentSessionTicks;
        var passenger=Saved("passenger");
        var platform=Saved("platform");
        int hits=0;
        void Count(Pawn p,ref DamageInfo impact)
        {
            if (impact.Instigator!=rooms["LCHellTrain"].HeldPawn) return;
            if (p==passenger || p==platform) hits++;
            impact.SetAmount(0);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Count;
        try
        {
            for (int i=0;i<8;i++) Find.TickManager.DoSingleTick();
            Check(machine.CurrentSessionTicks==elapsed+8 && wearer.CurrentEquipTicks==equipped+8 &&
                shelter.CurrentSessionTicks==inside+8,
                $"session drift after loading {elapsed}->{machine.CurrentSessionTicks} {equipped}->{wearer.CurrentEquipTicks} {inside}->{shelter.CurrentSessionTicks}");
            Check(music.CurrentSessionTicks==listening+8,"Theresia timer did not resume");
            CheckListening(music,true);
            music.RequestStopContinuous();
            traffic.MapComponentUpdate();
            Check(machine.StopRequested,"pause did not lock result");
            int before=machine.UseCount;
            for (int i=0;i<4;i++) Find.TickManager.DoSingleTick();
            Check(machine.ActiveContinuousUser==null && machine.UseCount==before+1 && Effect(user,"Answer")!=null,
                "continuous stop settled twice or not at all");
            CheckListening(music,false);
            Check(!music.IsActiveContinuous && !listener.InMentalState,"manual listening stop");
            shelter.RequestStopContinuous();
            Check(!shelter.HasEnclosedOccupant && occupant.Spawned,"shelter exit after reload");
            for (int i=0;i<145;i++)
            {
                Find.TickManager.DoSingleTick();
                if (Now<=fatalAt) Check(probe.Dead==(Now==fatalAt),"prophecy death at wrong tick "+Now+"/"+fatalAt);
            }
            Check(probe.Dead && !reader.Dead,"train and prophecy did not distinguish the two readers");
            Check(Trains(map).Count==0 && hits==0,"repeat train collision after reload");
            SoundValidation.Held(train,"engineSound",null);
            StartListening(map,rooms["LCTheresia"],listener);
            Traverse.Create(listener.jobs.curDriver).Field("sessionTicks").SetValue(1799);
            for(int i=0;i<6;i++) Find.TickManager.DoSingleTick();
            Check(!music.IsActiveContinuous && listener.InMentalState,"listening timeout did not panic");
            CheckListening(music,false);
            Log.Message($"[LC17] Theresia job, load, stop and panic passed. Listening loop installed={music.Props.soundUsing!=null}.");
        }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage-=Count; }
        FinishPendingPaths(map);
        Log.Message("[LC17] Signals restored: 13 linked rooms, shelter, wearer, reader, pebble, job progress, pause and train deduplication passed.");
    }
}
