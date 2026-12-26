using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Jobs;
using RimWorld;
using Verse;
using static LC17Validation.AdventValidation;
using static LC17Validation.ValidationComponent;
using Terminal = LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal;

namespace LC17Validation;

// A single colonist fills every seat. Save during judgment, after the coma
// has already run for a while. The next process must not restart its timer.
internal static class AdventAftercareValidation
{
    private static int Remaining(Pawn p) =>
        Status(p,"ConfessionComa")?.TryGetComp<HediffComp_Disappears>()?.ticksToDisappear ?? 0;

    internal static void Run(Map map,bool loading)
    {
        Rand.PushState(4512467);
        try
        {
            if (loading) { Resume(map); return; }
            var ev=Event(map);
            var room=Capture(map,"PlagueDoctor");
            var doctor=room.HeldPawn;
            var p=Staff(map,doctor.Position);
            Remember(p,"sole");
            Remember(room,"home");
            for (int seat=1;seat<=12;seat++)
            {
                if (seat>1)
                {
                    Jump(GenDate.TicksPerDay-1);
                    Inside(room);
                    Check(!(bool)Call(AdventValidation.Book,"CanEnroll",p) &&
                        WorkGiver_AbnormalityStudyInteract.RestrictionFor(p,doctor)!=null,"early rebaptism "+seat);
                    // Let the pawn tick between days so the engine clears its
                    // per-tick job budget and finishes any pending path requests.
                    Step(1);
                }
                Inside(room);
                Check((bool)Call(AdventValidation.Book,"CanEnroll",p) &&
                    WorkGiver_AbnormalityStudyInteract.RestrictionFor(p,doctor)==null,"blocked on elapsed day "+seat);
                Move(p,GenAdj.CellsAdjacent8Way(doctor).First(c=>c.Standable(map) && c.GetRoom(map)==room.ContainmentRoom));
                Settle(room,p,10);
                Jump(1); Inside(room);
                Check(p.CurJobDef?.defName=="LC_WN_Baptism","repeat invitation "+seat);
                Call(room.HeldAbnormality,"Approach",p);
                Jump(120); Inside(room);
                Jump(120); Inside(room);
                p.jobs.StopAll();
                Check(Count==seat && (int)Call(AdventValidation.Book,"EmployeeAt",seat)==p.thingIDNumber &&
                    p.health.hediffSet.hediffs.Count(h=>h.def.defName=="LC_ArchiveBless")==1 &&
                    p.GetComp<CompPawnStatus>().GetStudyStatusOffset(EPawnStatus.Prudence)==6,"clock or bonus "+seat);
            }
            var altar=Capture(map,"OneSin");
            Jump(181); Inside(room);
            ev.MapComponentTick();
            Check(Get<Pawn>(ev,"Heretic")==p && Status(p,"Bless")==null && !p.stances.stunner.Stunned,"sole colonist blocked");
            for (int i=1;i<=11;i++) { Jump(i==1?60:36); ev.MapComponentTick(); }
            Check(Apostles(map).Length==11 && Apostles(map).All(a=>Field<string>(a.GetComp<CompAbnormality>(),"employee")==p.LabelShort)
                && !p.Dead && !p.Downed,"twelve seats must require only one employee");
            GameplayValidation.FinishPendingPaths(map);
            Move(p,GenAdj.CellsAdjacent8Way(altar).First(c=>c.Standable(map) && c.GetFirstPawn(map)==null));
            var job=GenTypes.GetTypeInAnyAssembly("LCAbnormalities.WhiteNight.JobDriver_Confess");
            Check(Traverse.Create(job).Method("Order",altar,p).GetValue<bool>(),"prayer unavailable");
            for(int i=0;i<320 && Remaining(p)==0;i++) Step(1);
            Check(!p.Dead && p.Downed && Remaining(p) is >=2498 and <=2500,"no coma after completed prayer");
            Step(Remaining(p)-2320);
            Check(Remaining(p)==2320 && Get<bool>(ev,"Confession") && Get<bool>(ev,"Active"),"lost progress before save");
            GameplayValidation.FinishPendingPaths(map);
            Log.Message("[LC17] AFTERCARE checkpoint: one employee, twelve seats, 24h spacing, 11 summons, 2320 ticks of coma left.");
        }
        finally { Rand.PopState(); }
    }

    private static void Resume(Map map)
    {
        var ev=Event(map);
        var p=map.mapPawns.FreeColonistsSpawned.Single(q=>IsSaved(q,"sole"));
        var room=map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().Single(t=>IsSaved(t,"home"));
        Check(Remaining(p)==2320 && p.Downed && Get<Pawn>(ev,"Heretic")==p &&
              Get<bool>(ev,"Confession") && !p.Dead,"lost confession checkpoint");
        Step(1);
        Check(Remaining(p)==2319 && p.Downed && !p.Dead,"timer restarted on load");
        Step(850);
        Check(room.HeldPawn?.def.defName=="WhiteNight" && Apostles(map).Length==0 &&
              Get<Pawn>(ev,"Heretic")==null && Status(p,"Heretic")==null && p.Downed && !p.Dead &&
              Weapons(map)==0,"mask, old execution or reward after judgment");
        Step(Remaining(p)-1);
        Check(p.Downed && Remaining(p)==1,"woke too soon");
        Step(1);
        Check(!p.Dead && !p.Downed && Remaining(p)==0 && Status(p,"ConfessionComa")==null,
            "did not wake on the last tick");
        Log.Message("[LC17] AFTERCARE PASS; resumed judgment and coma, unmasked, no weapon, awake at 2500 ticks.");
    }
}
