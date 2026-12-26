using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;
using static LC17Validation.AdventValidation;
using static LC17Validation.ValidationComponent;
using Damage = LCAnomalyCore.Defs.DamageDefOf;
using Terminal = LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal;

namespace LC17Validation;

internal static class AdventRecoveryValidation
{
    private static void Invite(Terminal room,Pawn p)
    {
        var subject=room.HeldPawn;
        Move(p,GenAdj.CellsAdjacent8Way(subject).First(c=>c.Standable(room.Map) && c.GetRoom(room.Map)==room.ContainmentRoom));
        Settle(room,p,10);
        Jump(1);
        Inside(room);
        Check(p.CurJobDef?.defName=="LC_WN_Baptism","no invitation");
        Call(room.HeldAbnormality,"Approach",p);
    }

    internal static void Run(Map map,bool load)
    {
        Rand.PushState(451246);
        try
        {
            if (load) { Resume(map); return; }
            var room=Capture(map,"PlagueDoctor");
            Remember(room,"doctor");
            var p=Staff(map,room.Position);
            Invite(room,p);
            p.jobs.StopAll();
            Jump(60); Inside(room);
            Check(!Field<bool>(room.HeldAbnormality,"ritual") && Count==0,"interrupted ritual registered a name");
            Jump(61000); Inside(room);
            Check(room.QliphothCounter==1 && !Field<bool>(room.HeldAbnormality,"called") && Count==0,
                "unfinished baptism crossed day boundary");
            // Leave the final ritual to the real job driver. Cross the save boundary
            // while the animation and the ordered job both hold references.
            for(int i=1;i<=11;i++)
            {
                if(i>1) p=Staff(map,room.Position);
                Invite(room,p);
                Jump(120); Inside(room);
                Jump(120); Inside(room);
                Check(Count==i,"setup seat "+i);
                p.jobs.StopAll();
                Jump(181); Inside(room);
                if(i==1)
                {
                    Remember(p,"fallen");
                    p.Kill(null);
                    Check(p.Corpse?.Spawned==true,"missing dead employee");
                }
            }
            var last=Staff(map,room.Position);
            Remember(last,"last");
            Move(last,GenAdj.CellsAdjacent8Way(room.HeldPawn).First(c=>c.Standable(map) && c.GetRoom(map)==room.ContainmentRoom));
            Settle(room,last,9);
            for(int i=0;i<220 && Field<string>(room.HeldAbnormality,"clip")!="Baptize";i++) Step(1);
            Check(Count==11 && last.CurJobDef?.defName=="LC_WN_Baptism" &&
                Field<string>(room.HeldAbnormality,"clip")=="Baptize","twelfth ritual setup");
            Log.Message("[LC17] ADVENT RECOVERY checkpoint; interrupted work, new day reset, fallen employee, twelfth mid-kiss.");
        }
        finally { Rand.PopState(); }
    }

    private static void Resume(Map map)
    {
        var ev=Event(map);
        var room=map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().Single(t=>IsSaved(t,"doctor"));
        var last=map.mapPawns.FreeColonistsSpawned.Single(p=>IsSaved(p,"last"));
        var doctor=room.HeldPawn;
        Check(Count==11 && last.CurJobDef?.defName=="LC_WN_Baptism" &&
            Field<Pawn>(room.HeldAbnormality,"chosen")==last,"saved job or target missing");
        for(int i=0;i<160 && Count<12;i++) Step(1);
        Check(Count==12 && Status(last,"Bless")!=null && !Get<bool>(AdventValidation.Book,"Revealed"),"resumed baptism failed");
        var spare=Capture(map,"PlagueDoctor");
        Call(spare.HeldAbnormality,"CheckClock");
        Check(!Field<bool>(spare.HeldAbnormality,"convert"),"second doctor stole the first advent");
        room.EjectContents();
        doctor.Destroy();
        Call(spare.HeldAbnormality,"CheckClock");
        Inside(spare);
        ev.MapComponentTick();
        var boss=Get<Pawn>(ev,"Boss");
        Check(boss?.Spawned==true && Get<Pawn>(ev,"Heretic")==last && Get<bool>(AdventValidation.Book,"Revealed"),"lost pending advent");
        for(int i=0;i<3;i++){ Jump(60); ev.MapComponentTick(); }
        Check(Apostles(map).Length==3 && map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse)
            .OfType<Corpse>().Any(c=>IsSaved(c.InnerPawn,"fallen")),"an Apostle consumed a corpse");
        // Destroying the terminal while it is empty must yield exactly one egg.
        spare.Destroy();
        boss.TakeDamage(new DamageInfo(Damage.LC_RedDamage,50000,instigator:boss));
        Outside(boss);
        Check(Weapons(map)==1 && Get<bool>(ev,"Ending"),"suppression with missing terminal");
        Check(Apostles(map).Length==11 && Enumerable.Range(1,11).All(i=>(bool)Call(AdventValidation.Book,"Spent",i)) &&
              Apostles(map).All(p=>Get<bool>(p.GetComp<CompAbnormality>(),"Departing")),
              "rapid suppression skipped seats or left a live apostle");
        Jump(420); ev.MapComponentTick();
        foreach (var a in Apostles(map)) Outside(a);
        var egg=map.listerThings.ThingsOfDef(ThingDef.Named("WhiteNightEgg")).Single();
        Check(boss.Destroyed && !Get<bool>(ev,"Present") && !last.Dead && Apostles(map).Length==0,"failed egg fallback");
        Jump(180); ev.MapComponentTick();
        Check(!last.Dead && !last.Downed && Status(last,"Heretic")==null && Status(last,"ConfessionComa")==null &&
            Get<Pawn>(ev,"Heretic")==null,"delayed death or coma after direct suppression");
        Check(room.TryCaptureThing(egg) && Get<bool>(ev,"Present") && room.HeldPawn?.def.defName=="WhiteNight","recapture");
        var stale=Capture(map,"PlagueDoctor");
        Inside(stale); ev.MapComponentTick();
        Check(stale.HeldPawn?.def.defName=="WhiteNight" && stale.QliphothCounter==3 && !Get<bool>(ev,"Active"),
            "old egg started a second first advent");
        var copy=stale.HeldPawn;
        stale.EjectContents();
        copy.Destroy();
        room.HeldPawn.GetComp<CompAbnormalityHoldingPlatformTarget>().Escape();
        for(int i=0;i<11;i++){Jump(5);ev.MapComponentTick();}
        var reborn=Get<Pawn>(ev,"Boss");
        Check(reborn!=null && !reborn.Dead && Apostles(map).Length==11,"second advent after egg");
        reborn.TakeDamage(new DamageInfo(Damage.LC_RedDamage,50000,instigator:reborn));
        Outside(reborn);
        Check(Weapons(map)==1 && Get<bool>(ev,"Ending"),"duplicate weapon after second suppression");
        Jump(600);ev.MapComponentTick();
        foreach(var a in Apostles(map)) Outside(a);
        Check(!Get<bool>(ev,"Active") && !Get<bool>(ev,"Ending") && room.HeldPawn==reborn && Apostles(map).Length==0 &&
            !last.Dead && Status(last,"Heretic")==null && Status(last,"ConfessionComa")==null,"second cleanup");
        Log.Message("[LC17] ADVENT RECOVERY PASS; saved baptism, duplicate doctor, preserved corpse, missing terminal, egg, no sacrifice, recapture and reward cap.");
    }
}
