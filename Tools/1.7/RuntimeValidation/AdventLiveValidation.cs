using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;
using Verse.AI;
using static LC17Validation.AdventValidation;
using static LC17Validation.ValidationComponent;
using Terminal = LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal;

namespace LC17Validation;

// Run a real work order first. Seed the remaining results, but never skip the
// summons, arrival, clock, transformation, attacks, revival or confession.
internal static class AdventLiveValidation
{
    private static void Until(Func<bool> complete,int limit,string label)
    {
        for(int i=0;i<limit && !complete();i++) Step(1);
        Check(complete(),"live timeout: "+label+" at tick "+GenTicks.TicksGame);
    }

    private static void StartWork(Terminal room,Pawn p,EAnomalyWorkType type)
    {
        var target=room.HeldPawn;
        room.CurWorkType=type;
        var study=target.GetComp<CompAbnormalityStudiable>();
        study.SetStudyEnabled(true);
        study.lastStudiedTick=GenTicks.TicksGame-study.Props.frequencyTicks;
        var job=JobMaker.MakeJob(LCAnomalyCore.Defs.JobDefOf.LC_AbnormalityStudyInteract,room,null,target);
        job.playerForced=true;
        p.jobs.StartJob(job,JobCondition.InterruptForced);
        Until(()=>room.IsStudySessionActive || p.InMentalState,90,"enter "+target.def);
    }

    private static void StudyDoctor(Terminal room,Pawn worker)
    {
        int before=room.HeldAbnormality.PeBoxComp.CurAmountIndiPebox;
        int start=GenTicks.TicksGame;
        var study=room.HeldPawn.GetComp<CompAbnormalityStudiable>();
        StartWork(room,worker,EAnomalyWorkType.Insight);
        // Jobs are pooled. A new job can be the very same object.
        for(int i=0;i<4800 && study.lastStudiedTick<start && room.IsStudySessionActive;i++) Step(1);
        int produced=room.HeldAbnormality.PeBoxComp.CurAmountIndiPebox-before;
        Check(study.lastStudiedTick>=start && produced is >=0 and <=10,
              $"incomplete doctor work {produced} last={study.lastStudiedTick} start={start} job={worker.CurJob} remaining={worker.jobs.curDriver?.ticksLeftThisToil} PE={room.ActiveSessionPeCount} NE={room.ActiveSessionNeCount}");
        bool summons=Field<bool>(room.HeldAbnormality,"called");
        Check(summons==(produced<4 || produced>7),"work result not reflected on the clock "+produced);
        if (produced>=8) Check(Field<Pawn>(room.HeldAbnormality,"chosen")==worker,"wrong employee after real work");
        Log.Message($"[LC17] ADVENT STUDY PASS; real Insight work produced {produced} PE in {GenTicks.TicksGame-start} ticks.");
        if (!summons) Settle(room,worker,10);
    }

    internal static void Run(Map map,bool loading)
    {
        Rand.PushState(45120346);
        try
        {
            if (loading) { Resume(map); return; }
            var room=Capture(map,"PlagueDoctor");
            var altar=Capture(map,"OneSin");
            Remember(room,"chamber");
            Remember(altar,"chapel");
            var doctor=room.HeldPawn;
            var ev=Event(map);
            for(int i=1;i<=12;i++)
            {
                var p=Staff(map,doctor.Position);
                // Settle next to the doctor as an employee at the end of work.
                GameplayValidation.FinishPendingPaths(map);
                Move(p,GenAdj.CellsAdjacent8Way(doctor).First(c=>c.Standable(map) &&
                    c.GetRoom(map)==room.ContainmentRoom && c.GetFirstPawn(map)==null));
                if (i==1) StudyDoctor(room,p);
                else Settle(room,p,10);
                Until(()=>p.CurJobDef?.defName=="LC_WN_Baptism",60,"summon "+i);
                Until(()=>Count==i,360,"blessing "+i);
                Check(Status(p,"Bless")!=null && (int)Call(AdventValidation.Book,"EmployeeAt",i)==p.thingIDNumber,
                    "live blessing identity "+i);
                if (i==12) Remember(p,"twelfth");
                Step(185);
            }
            Until(()=>Get<int>(ev,"Seat")==5,320,"four seats");
            Check(Apostles(map).Length==4 && Get<bool>(ev,"Active") && IsSaved(Get<Pawn>(ev,"Heretic"),"twelfth"),
                "live opening");
            GameplayValidation.FinishPendingPaths(map);
            Log.Message("[LC17] ADVENT LIVE checkpoint; 12 baptism jobs, 4 seats, tick="+GenTicks.TicksGame);
        }
        finally { Rand.PopState(); }
    }

    private static void Resume(Map map)
    {
        var ev=Event(map);
        var room=map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().Single(t=>IsSaved(t,"chamber"));
        var altar=map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().Single(t=>IsSaved(t,"chapel"));
        var boss=Get<Pawn>(ev,"Boss");
        var hero=Get<Pawn>(ev,"Heretic");
        Check(boss?.Spawned==true && Get<int>(ev,"Seat")==5 && Apostles(map).Length==4 &&
            IsSaved(hero,"twelfth"),"live opening checkpoint lost");
        Until(()=>Get<bool>(ev,"CanConfess"),300,"eleven seats");
        var all=Apostles(map);
        Check(all.Length==11 && all.Select(p=>Get<int>(p.GetComp<CompAbnormality>(),"Seat"))
            .SequenceEqual(Enumerable.Range(1,11)),"live duplicate or missing seats");
        var guard=all[0];
        var state=guard.GetComp<CompAbnormality>();
        guard.Kill(null);
        Check(Get<bool>(state,"Kneeling"),"live guardian never knelt");
        int countdown=Get<int>(ev,"Countdown");
        Check(countdown>3100 && countdown<3250,"live countdown "+countdown);
        Step(countdown-1);
        Check(Get<bool>(state,"Kneeling") && !hero.Dead && !boss.Dead,"guardian rose before the first call");
        Until(()=>!Get<bool>(state,"Kneeling"),120,"guardian revival");
        Check(!guard.Dead && LCEntityHealthUtility.GetHealthPercent(guard)>.999f,"live guardian HP");
        GameplayValidation.FinishPendingPaths(map);
        Move(hero,GenAdj.CellsAdjacent8Way(altar).First(c=>c.Standable(map) && c.GetFirstPawn(map)==null));
        var confession=GenTypes.GetTypeInAnyAssembly("LCAbnormalities.WhiteNight.JobDriver_Confess");
        Check(Traverse.Create(confession).Method("Order",altar,hero).GetValue<bool>(),"live confession order");
        Until(()=>Get<bool>(ev,"Confession"),300,"live confession job");
        Until(()=>Get<bool>(ev,"Ending"),500,"judgment");
        Until(()=>room.HeldPawn==boss && Apostles(map).Length==0,450,"live return");
        Check(!hero.Dead && hero.Downed && Status(hero,"ConfessionComa")!=null && Status(hero,"Heretic")==null && Weapons(map)==0 && room.QliphothCounter==3 && !Get<bool>(ev,"Active") &&
            !altar.HeldAbnormality.ReplacesStandardWork,"live cleanup or cost");
        Log.Message("[LC17] ADVENT LIVE PASS; continued opening, 11 seats, minute call, revival, confession, living unconscious Heretic, recontainment, tick="+GenTicks.TicksGame);
        var agent=Staff(map,boss.Position);
        GameplayValidation.FinishPendingPaths(map);
        Move(agent,GenAdj.CellsAdjacent8Way(boss).First(c=>c.Standable(map) &&
            c.GetRoom(map)==room.ContainmentRoom && c.GetFirstPawn(map)==null));
        StartWork(room,agent,EAnomalyWorkType.Attachment);
        var fear=agent.health.hediffSet.GetFirstHediffOfDef(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        Check(fear!=null && Math.Abs(fear.Severity-.1f)<.003f && !agent.InMentalState,
            "level V entry fear "+fear?.Severity);
        Step(90);
        Check(room.IsStudySessionActive && Get<int>(room.HeldAbnormality,"Unattended")==0,"neglect during work");
        Log.Message("[LC17] ADVENT WORK PASS; WhiteNight entry fear and suspended counter.");
    }
}
