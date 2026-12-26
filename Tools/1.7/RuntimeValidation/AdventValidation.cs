using HarmonyLib;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Jobs;
using LCAnomalyCore.Misc;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Render.Weapon;
using LCAnomalyCore.Settings;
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

internal static class AdventValidation
{
    private static int Now=>GenTicks.TicksGame;
    private static Type W(string name)=>GenTypes.GetTypeInAnyAssembly("LCAbnormalities.WhiteNight."+name);
    internal static GameComponent Book=>Current.Game.GetComponent(W("AdventLedger"));
    internal static int Count=>Get<int>(Book,"Count");
    internal static MapComponent Event(Map map)=>map.GetComponent(W("AdventMap"));
    internal static T Get<T>(object obj,string property)=>Traverse.Create(obj).Property(property).GetValue<T>();
    internal static T Field<T>(object obj,string name)=>Traverse.Create(obj).Field(name).GetValue<T>();
    internal static object Call(object obj,string method,params object[] args)=>Traverse.Create(obj).Method(method,args).GetValue();
    internal static void Check(bool ok,string step)
    {
        if (!ok) throw new InvalidOperationException("Advent: "+step);
    }
    internal static void Jump(int ticks)=>Find.TickManager.DebugSetTicksGame(Now+ticks);
    internal static Hediff Status(Pawn p,string id) =>
        p.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("LC_Archive"+id));
    internal static void Step(int ticks)
    {
        for (int i=0;i<ticks;i++) Find.TickManager.DoSingleTick();
    }

    internal static Pawn Staff(Map map,IntVec3 cell,int level=98)
    {
        var p=SpawnValidationColonist(map,cell,true);
        p.apparel.DestroyAll();
        p.equipment.DestroyAllEquipment();
        var stats=p.GetComp<CompPawnStatus>();
        stats.SetPawnStatusEnabled(true);
        foreach (var v in Enum.GetValues<EPawnStatus>()) stats.GetPawnStatusLevel(v).Status=level;
        return p;
    }

    internal static Pawn[] Apostles(Map map)=>map.mapPawns.AllPawnsSpawned.Where(p=>p.def.defName.StartsWith("Apostle")
        && p.GetComp<CompAbnormality>()?.GetType()==W("CompApostle")).OrderBy(p=>Get<int>(p.GetComp<CompAbnormality>(),"Seat")).ToArray();

    internal static Terminal Capture(Map map,string id)
    {
        Terminal t=SpawnTestContainmentTerminal(map);
        Check(t.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named(id+"Egg"))),"capture "+id);
        Check(t.HeldPawn?.def.defName==id && t.HeldAbnormality!=null && Patch_RoomContainment.IsContainedInRoom(t.HeldPawn),"binding "+id);
        _=t.GetGizmos().ToList(); _=t.GetInspectString();
        return t;
    }

    internal static void Move(Pawn p,IntVec3 cell)
    {
        p.Position=cell;
        p.Notify_Teleported(true,true);
    }

    internal static void Settle(Terminal t,Pawn p,int amount)
    {
        Traverse.Create(t.HeldAbnormality).Field("PeBoxProducedTemp").SetValue(amount);
        t.HeldAbnormality.Notify_Studied(p);
    }

    internal static void Inside(Terminal t)=>Call(t.HeldAbnormality,"TickContained");
    internal static void Outside(Pawn p)=>Call(p.GetComp<CompAbnormality>(),"TickBreached");
    internal static int Weapons(Map map)=>map.listerThings.ThingsOfDef(ThingDef.Named("EgoWeapon_WhiteNight")).Count;

    private static void CheckDrawSwitch(bool revealed)
    {
        var type=GenTypes.GetTypeInAnyAssembly("LCAbnormalities.Settings.LCAbnormalitiesMod");
        var settings=type.GetProperty("Settings").GetValue(null);
        var option=settings.GetType().GetField("EnableWhiteNight");
        var prior=option.GetValue(settings);
        bool InPool(string category,string name) =>
            ExtractUtil.Get_AnomlayLvl2DefList_Ritual(category).Any(def=>def.defName==name+"Egg");
        try
        {
            foreach (var enabled in new[]{false,true})
            {
                option.SetValue(settings,enabled);
                Check(InPool("ZAYIN","PlagueDoctor")==(!revealed && enabled) &&
                    InPool("ALEPH","WhiteNight")==(revealed && enabled) &&
                    InPool("ZAYIN","OneSin") && Get<bool>(AdventValidation.Book,"Revealed")==revealed,
                    "extraction toggle affected the clock or the wrong phase");
            }
        }
        finally { option.SetValue(settings,prior); }
    }

    internal static void Run(Map map,bool load)
    {
        Rand.PushState(122501);
        try
        {
            if (load) { Resume(map); return; }
            if (Now<3200) Jump(3200-Now);
            Check(Count==0 && !Get<bool>(Book,"Revealed"),"new game has previous clock");
            CheckDrawSwitch(false);
            Check(ExtractUtil.IsEligibleForExtraction(ThingDef.Named("PlagueDoctorEgg")) &&
                !ExtractUtil.IsEligibleForExtraction(ThingDef.Named("WhiteNightEgg")),"extraction before baptism");
            OrchardWardrobe.Verify(map,["WhiteNight"]);
            ParadiseValidation.Armor(map,false);
            var temple=Capture(map,"OneSin");
            var room=Capture(map,"PlagueDoctor");
            Remember(temple,"altar"); Remember(room,"home");
            Call(room.HeldAbnormality,"Exchange",temple);
            Check(temple.HeldPawn?.def.defName=="PlagueDoctor" && room.HeldPawn?.def.defName=="OneSin","swap rooms");
            Call(temple.HeldAbnormality,"Exchange",room);
            Check(room.HeldPawn?.def.defName=="PlagueDoctor" && temple.HeldPawn?.def.defName=="OneSin","restore rooms");
            var doctor=room.HeldPawn;
            var probe=Staff(map,doctor.Position);
            var speed=LCAnomalyCore.Defs.StatDefOf.LC_AbnormalityStudyRate;
            float unblessedSpeed=probe.GetStatValue(speed);
            Settle(room,probe,7);
            Check(room.QliphothCounter==1 && Count==0,"normal result");
            Settle(room,probe,3);
            Check(room.QliphothCounter==0 && Field<bool>(room.HeldAbnormality,"called"),"bad result");
            Call(room.HeldAbnormality,"CancelCall");
            int warning=Components.LC.CurWarningPoints;
            Components.LC.CurWarningPoints=50;
            Jump((30-Now%30)%30);
            Inside(room);
            Check(room.QliphothCounter==0,"second trumpet");
            Call(room.HeldAbnormality,"CancelCall");
            Components.LC.CurWarningPoints=warning;
            Inside(room);
            AdventPreview.Render(doctor,"Idle","empty");
            for (int i=1;i<=12;i++)
            {
                var p=i==1 ? probe : Staff(map,doctor.Position);
                var neighbor=GenAdj.CellsAdjacent8Way(doctor).First(c=>c.Standable(map) && c.GetRoom(map)==room.ContainmentRoom);
                Move(p,neighbor);
                p.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage).Severity=.13f;
                Settle(room,p,8);
                Check(room.QliphothCounter==0 && Field<Pawn>(room.HeldAbnormality,"chosen")==p,"good work target "+i);
                Jump(1); Inside(room);
                Check(p.CurJobDef?.defName=="LC_WN_Baptism","baptism job "+i+" "+p.CurJob);
                if (i==1)
                {
                    for (int tick=0;tick<300 && Count==0;tick++) Step(1);
                }
                else
                {
                    Call(room.HeldAbnormality,"Approach",p);
                    Jump(120); Inside(room);
                    Jump(119); Inside(room);
                    Check(Count==i-1,"early blessing "+i);
                    Jump(1); Inside(room);
                }
                Check(Count==i && Status(p,"Bless")!=null && p.GetComp<CompPawnStatus>().GetStudyStatusOffset(EPawnStatus.Prudence)==6,
                    "blessing "+i+" count="+Count+" state="+Field<string>(room.HeldAbnormality,"clip"));
                if (i==1)
                    Check(Math.Abs(p.GetStatValue(speed)-unblessedSpeed-.06f)<.001f,"Bless work speed");
                Check(WorkGiver_AbnormalityStudyInteract.RestrictionFor(p,doctor)!=null &&
                    WorkGiver_AbnormalityStudyInteract.RestrictionFor(p,temple.HeldPawn)==null,"repeat-work lock "+i);
                Check(p.health.hediffSet.GetFirstHediffOfDef(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage)==null,"sanity restoration");
                Check((int)Call(Book,"EmployeeAt",i)==p.thingIDNumber,"identity "+i);
                if (i==12) Remember(p,"heretic");
                p.jobs.StopAll();
                AdventPreview.Render(doctor,"Idle","blessed"+i);
                if (i==6) AdventPreview.Render(doctor,"Baptize","kiss");
                Jump(181); Inside(room);
            }
            Event(map).MapComponentTick();
            var boss=Get<Pawn>(Event(map),"Boss");
            Check(boss?.def.defName=="WhiteNight" && boss.Spawned && doctor.Destroyed && room.HeldPawn==null,"transformation");
            Remember(boss,"boss");
            CheckDrawSwitch(true);
            Check(!ExtractUtil.IsEligibleForExtraction(ThingDef.Named("PlagueDoctorEgg")) &&
                ExtractUtil.IsEligibleForExtraction(ThingDef.Named("WhiteNightEgg")),"permanent extraction switch");
            Check(Components.LC.CurWarningPoints>=98 && Mathf.Abs(LCEntityHealthUtility.GetMaxHealth(boss)-12000f)<.01f,"first breach");
            var hero=Get<Pawn>(Event(map),"Heretic");
            Check(IsSaved(hero,"heretic") && Status(hero,"Heretic")!=null && Status(hero,"Bless")==null,"twelfth");
            Check(!hero.stances.stunner.Stunned && probe.stances.stunner.Stunned && !probe.Downed &&
                Status(probe,"Bless")==null,"initial shock targets");
            hero.Kill(null);
            Check(!hero.Dead && hero.TakeDamage(new DamageInfo(Damage.LC_PaleDamage,900)).totalDamageDealt==0,"heretic immunity");
            Log.Message("[LC17] ADVENT CLOCK PASS; chamber swap, 4/7/8 bounds, trumpet, twelve blessings, permanent extraction, twelfth, 12000 HP.");
            for (int i=1;i<=11;i++)
            {
                Jump(i==1?60:36); Event(map).MapComponentTick();
                Check(Apostles(map).Length==i,"appointment "+i);
            }
            VerifyApostles(map,boss);
            Check(temple.HeldAbnormality.ReplacesStandardWork && WorkGiver_AbnormalityStudyInteract.RestrictionFor(hero,temple.HeldPawn)!=null &&
                temple.GetGizmos().OfType<Command_Action>().Any(g=>g.defaultLabel=="LC_WN_Prayer".Translate()) &&
                temple.GetFloatMenuOptions(hero).Any(x=>x.Label.Contains("LC_WN_Prayer".Translate().ToString())),"confession commands");
            Check(Weapons(map)==0,"early weapon");
            var pair=Apostles(map);
            var first=pair[0];
            var later=pair[1];
            Move(first,boss.Position+IntVec3.East*2);
            Move(later,boss.Position+IntVec3.East*7);
            foreach (var p in new[]{first,later})
            {
                p.TakeDamage(new DamageInfo(Damage.LC_RedDamage,6000,instigator:boss));
                Outside(p);
                Check(!p.Dead && Get<bool>(p.GetComp<CompAbnormality>(),"Kneeling"),"kneeling after lethal damage");
                Check(Math.Abs(LCEntityHealthUtility.GetCurrentHealth(p)-1)<.08f,"kneeling HP "+LCEntityHealthUtility.GetCurrentHealth(p));
                Check(p.TakeDamage(new DamageInfo(Damage.LC_RedDamage,100)).totalDamageDealt==0,"kneeling immunity");
            }
            Call(Event(map),"StartWave");
            Jump(10); Event(map).MapComponentTick();
            Check(!Get<bool>(first.GetComp<CompAbnormality>(),"Kneeling") &&
                Get<bool>(later.GetComp<CompAbnormality>(),"Kneeling"),"wave physical contact");
            Check(LCEntityHealthUtility.GetHealthPercent(first)>.9999f,"revival");
            first.Kill(null);
            Check(Get<bool>(first.GetComp<CompAbnormality>(),"Kneeling"),"intercept instant kill");
            Check(Math.Abs(LCEntityHealthUtility.GetCurrentHealth(first)-1)<.08f,"execution must leave one health");
            Remember(first,"already"); Remember(later,"awaiting");
            Event(map).MapComponentUpdate();
            ParadiseValidation.Armor(map,true);
            ParadiseValidation.Checkpoint(map);
            Log.Message("[LC17] ADVENT WAVE checkpoint; two distances, 1 HP kneel, revival, second knockdown, tenth tick.");
        }
        finally { Rand.PopState(); }
    }

    private static void VerifyApostles(Map map,Pawn boss)
    {
        var all=Apostles(map);
        Check(all.Length==11,"eleven disciples");
        for (int i=1;i<=11;i++)
        {
            string name=i switch {1 or 11=>"ApostleGuardian",2 or 3=>"ApostleScythe",4 or 5 or 6=>"ApostleWand",_=>"ApostleSpear"};
            var p=all[i-1];
            Check(p.def.defName==name && !p.HostileTo(boss) && !p.HostileTo(all[i%11]) &&
                Math.Abs(LCEntityHealthUtility.GetMaxHealth(p)-1000)<.01,"rank, HP, team "+i);
            Check((bool)Call(Book,"Spent",i),"transformation not recorded "+i);
            var original=map.mapPawns.FreeColonistsSpawned.Single(a=>a.thingIDNumber==(int)Call(Book,"EmployeeAt",i));
            var ai=p.GetComp<CompAbnormality>();
            Check(!original.Dead && !original.Downed && Status(original,"Bless")==null &&
                Field<string>(ai,"employee")==original.LabelShort && Field<HairDef>(ai,"hair")==original.story.hairDef &&
                Field<Color>(ai,"hairColor")==original.story.HairColor,"employee or identity lost at seat "+i);
            AdventPreview.Render(p,"Idle","seat"+i);
        }
        AdventPreview.Render(boss,"Walk","outside");
        AdventPreview.Render(boss,"Call","calling",age:110,duration:210);
        AdventPreview.Render(boss,"Fall","dying",age:253,duration:420);
        var hp=LCEntityHealthUtility.GetCurrentHealth(boss);
        boss.TakeDamage(new DamageInfo(Damage.LC_RedDamage,100,instigator:boss));
        var injured=LCEntityHealthUtility.GetCurrentHealth(boss);
        Check(injured<hp,"red damage");
        boss.TakeDamage(new DamageInfo(Damage.LC_WhiteDamage,10,instigator:boss));
        Check(Mathf.Abs(LCEntityHealthUtility.GetCurrentHealth(boss)-injured-20)<.05f,"white absorption");
        Log.Message("[LC17] ADVENT APOSTLES PASS; 2 guardians, 2 scythes, 3 staves, 4 spears. White absorption verified.");
    }

    private static void Resume(Map map)
    {
        var room=map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().Single(t=>IsSaved(t,"home"));
        var temple=map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().Single(t=>IsSaved(t,"altar"));
        var ev=Event(map);
        var boss=Get<Pawn>(ev,"Boss");
        var hero=Get<Pawn>(ev,"Heretic");
        Check(Count==12 && IsSaved(boss,"boss") && IsSaved(hero,"heretic") && Get<bool>(ev,"Present"),"save bindings");
        VerifyApostles(map,boss);
        ParadiseValidation.Resume(map);
        var first=Apostles(map).Single(p=>IsSaved(p,"already"));
        var next=Apostles(map).Single(p=>IsSaved(p,"awaiting"));
        Check(Get<bool>(first.GetComp<CompAbnormality>(),"Kneeling") &&
            Get<bool>(next.GetComp<CompAbnormality>(),"Kneeling"),"loaded kneeling states");
        Check(Math.Abs(LCEntityHealthUtility.GetCurrentHealth(first)-1)<.08f,"loaded execution health");
        Jump(1); ev.MapComponentTick();
        Check(Get<bool>(first.GetComp<CompAbnormality>(),"Kneeling"),"same ring hit twice");
        Jump(26); ev.MapComponentTick();
        Check(!Get<bool>(next.GetComp<CompAbnormality>(),"Kneeling"),"downstream wave did not resume");
        Move(hero,GenAdj.CellsAdjacent8Way(temple).First(c=>c.Standable(map)));
        Check(Traverse.Create(W("JobDriver_Confess")).Method("Order",temple,hero).GetValue<bool>(),"order confession");
        for(int i=0;i<290 && !Get<bool>(ev,"Confession");i++) Step(1);
        Check(Get<bool>(ev,"Confession"),"confession job not completed "+hero.CurJob);
        float hp=LCEntityHealthUtility.GetCurrentHealth(boss);
        Jump(24); ev.MapComponentTick();
        float dealt=hp-LCEntityHealthUtility.GetCurrentHealth(boss);
        Check(Mathf.Abs(dealt-666)<.5f,"confession hit "+dealt);
        Check(hero.Downed && !hero.Dead && Status(hero,"ConfessionComa")!=null &&
            hero.TakeDamage(new DamageInfo(Damage.LC_RedDamage,900)).totalDamageDealt==0,
            "confessor should be unconscious and protected during judgment");
        for (int i=0;i<22 && !Get<bool>(ev,"Ending");i++) { Jump(24); ev.MapComponentTick(); }
        Check(Get<bool>(ev,"Ending") && Weapons(map)==0,"confession ending");
        Jump(150); ev.MapComponentTick();
        Check(hero.Downed && !hero.Dead && Status(hero,"Heretic")==null && Get<Pawn>(ev,"Heretic")==null,
            "mask or immortality left behind");
        Jump(24); ev.MapComponentTick();
        Check(!hero.Dead && Status(hero,"ConfessionComa")!=null,"obsolete execution deadline");
        Jump(246); ev.MapComponentTick();
        foreach (var p in Apostles(map)) Outside(p);
        Check(room.HeldPawn==boss && room.QliphothCounter==3 && !temple.HeldAbnormality.ReplacesStandardWork &&
            Apostles(map).Length==0 && Weapons(map)==0,"recontain after confession");
        Log.Message("[LC17] ADVENT CONFESSION PASS; post-load ring, order, 666 PALE, nonlethal coma, no weapon, original room.");
        ParadiseValidation.Extraction(boss);
        var volunteer=Staff(map,temple.Position);
        var other=Staff(map,room.Position);
        AdventPreview.Render(boss,"Idle","inside3");
        Settle(room,volunteer,15);
        AdventPreview.Render(boss,"Idle","inside2");
        Check(room.QliphothCounter==2,"bad result at 15");
        Settle(room,volunteer,26);
        Check(room.QliphothCounter==3,"good result at 26");
        for (int i=0;i<5399;i++) Inside(room);
        Check(room.QliphothCounter==3,"counter fell too early");
        Inside(room);
        Check(room.QliphothCounter==2,"90 seconds");
        Settle(room,volunteer,12);
        AdventPreview.Render(boss,"Idle","inside1");
        AdventCombatValidation.Inversion(map,boss);
        boss.GetComp<CompAbnormalityHoldingPlatformTarget>().Escape();
        for(int i=0;i<11;i++) { Jump(3); ev.MapComponentTick(); }
        Check(!other.Dead && !volunteer.Dead && Apostles(map).Length==11,"repeat breach consumed earlier seats twice");
        var fighter=Get<Pawn>(ev,"Heretic");
        Check(fighter!=null && fighter!=hero && !fighter.stances.stunner.Stunned,"unavailable original Heretic or repeated shock");
        AdventCombatValidation.Run(map,Apostles(map),boss,fighter);
        boss.TakeDamage(new DamageInfo(Damage.LC_RedDamage,50000,instigator:boss));
        Outside(boss);
        Check(Get<bool>(ev,"Ending") && Weapons(map)==1,"direct suppression gave no weapon");
        boss.Kill(null);
        Check(Weapons(map)==1,"duplicate suppression weapon");
        Jump(420); ev.MapComponentTick();
        foreach (var p in Apostles(map)) Outside(p);
        Jump(180); ev.MapComponentTick();
        Check(room.HeldPawn==boss && Weapons(map)==1 && Apostles(map).Length==0,"direct ending cleanup");
        Check(!fighter.Dead && !fighter.Downed && Status(fighter,"Heretic")==null && Status(fighter,"ConfessionComa")==null &&
              Get<Pawn>(ev,"Heretic")==null,"direct suppression must release the Heretic unharmed");
        Log.Message("[LC17] ADVENT DIRECT PASS; neglect, work tiers, repeat seats, one suppression weapon, cleanup.");
    }
}
