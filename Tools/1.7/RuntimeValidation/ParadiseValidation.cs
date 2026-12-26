using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Render.Weapon;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;
using static LC17Validation.AdventValidation;
using Damage = LCAnomalyCore.Defs.DamageDefOf;

namespace LC17Validation;

internal static class ParadiseValidation
{
    private static ThingWithComps Gear(string id)=>(ThingWithComps)ThingMaker.MakeThing(ThingDef.Named(id));
    private static Thing Runner(Map map)=>map.listerThings.ThingsOfDef(ThingDef.Named("LC_ArchiveTechnique")).Single();

    internal static void Extraction(Pawn boss)
    {
        var unit=boss.GetComp<CompAbnormality>();
        var progress=unit.StudyUnlocksComp;
        var boxes=unit.PeBoxComp;
        var map=boss.Map;
        var equip=ThingDef.Named("Apparel_WhiteNightSuit");
        var armor="ExtractEGOArmorCommandText".Translate().ToString();
        var weapon="ExtractEGOWeaponCommandText".Translate().ToString();
        int CountArmor()=>map.listerThings.ThingsOfDef(equip).Count;
        Command_Action[] Options()=>boss.GetGizmos().OfType<Command_Action>()
            .Where(g=>g.defaultLabel==armor || g.defaultLabel==weapon).ToArray();
        progress.TransferStudyProgress(3);
        boxes.CurAmountIndiPebox=332;
        Check(progress.Progress==3 && Options().Length==0,"extraction before observation IV");
        progress.TransferStudyProgress(4);
        var buttons=Options();
        Check(buttons.Length==1 && buttons[0].defaultLabel==armor && !buttons[0].Disabled,"Paradise extraction options");
        buttons[0].action();
        Check(CountArmor()==0 && boxes.CurAmountIndiPebox==332,"insufficient PE purchase");
        boxes.CurAmountIndiPebox=333;
        buttons[0].action();
        Check(CountArmor()==1 && boxes.CurAmountIndiPebox==0,"333 PE purchase");
        boxes.CurAmountIndiPebox=333;
        buttons[0].action();
        Check(CountArmor()==1 && boxes.CurAmountIndiPebox==333 && Options().Single().Disabled &&
            Weapons(map)==0,"extraction cap or suppression-only weapon");
        Log.Message("[LC17] PARADISE EXTRACTION PASS; observation III/IV, 332/333 PE, one suit, no weapon command.");
    }

    private static void CheckRays(Map map)
    {
        var trace=AccessTools.Method(GenTypes.GetTypeInAnyAssembly("LCAbnormalities.WhiteNight.ParadiseWeapon"),"Trace");
        var start=GenRadial.RadialCellsAround(map.Center,58,true).First(c=>
            c.InBounds(map) && (c+IntVec3.East*32).InBounds(map) &&
            GenSight.PointsOnLineOfSight(c,c+IntVec3.East*32).All(x=>x.CanBeSeenOverFast(map)) &&
            (c+IntVec3.East*13).GetEdifice(map)==null && (c+IntVec3.East*13).GetFirstPawn(map)==null);
        List<Vector3> Trace(bool basic)=>(List<Vector3>)trace.Invoke(null,new object[]{map,start,Vector3.right,32f,basic});
        Vector3 origin=start.ToVector3Shifted();
        var fan=Trace(false);
        Check(fan.Count==9 && (fan[4]-origin-Vector3.right*32).sqrMagnitude<.001f &&
            (Trace(true).Single()-fan[4]).sqrMagnitude<.001f,"32-cell ray length");
        Check(Mathf.Abs(Vector3.Angle(fan[0]-origin,fan[8]-origin)-120)<.01f,"120-degree fan");
        GameplayValidation.FinishPendingPaths(map);
        var wall=GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel),start+IntVec3.East*13,map);
        try
        {
            Check(Mathf.Abs((Trace(false)[4]-origin).magnitude-12.5f)<.01f &&
                Mathf.Abs((Trace(true).Single()-origin).magnitude-12.5f)<.01f,"ray wall clipping");
        }
        finally { wall.Destroy(); }
        Log.Message("[LC17] PARADISE RAYS PASS; 32 cells, 120 degrees, wall clipping.");
    }

    internal static void Armor(Map map,bool present)
    {
        var p=Staff(map,map.Center);
        var weapon=Gear("EgoWeapon_WhiteNight");
        var armor=(Apparel)Gear("Apparel_WhiteNightSuit");
        var gift=(Apparel)Gear("Accessory_WhiteNight");
        var settings=Setting_LCAnomalyCore_Main.Settings;
        bool old=settings.If_EnforceEgoStatRequirements;
        try
        {
            settings.If_EnforceEgoStatRequirements=true;
            ref var virtue=ref p.GetComp<CompPawnStatus>().GetPawnStatusLevel(EPawnStatus.Prudence);
            virtue.Status=40;
            Check(!EgoRequirementUtility.CanPawnUseEgo(p,weapon,out _) && !EgoRequirementUtility.CanPawnUseEgo(p,armor,out _),"one low virtue");
            virtue.Status=98;
            Check(EgoRequirementUtility.CanPawnUseEgo(p,weapon,out _) && EgoRequirementUtility.CanPawnUseEgo(p,armor,out _),"four virtues V");
            p.apparel.Wear(armor);
            Check(p.apparel.WornApparel.Contains(armor),"suit not worn");
            float unit=0;
            foreach (var (type,def) in new[]{(FourColorDamageType.Red,Damage.LC_RedDamage),
                (FourColorDamageType.White,Damage.LC_WhiteDamage),(FourColorDamageType.Black,Damage.LC_BlackDamage),
                (FourColorDamageType.Pale,Damage.LC_PaleDamage)})
            {
                var amount=DamageUtils.ComputeAdjustedDamage(new DamageInfo(def,1),p,type,def.GetModExtension<LCAnomalyCore.ModExtensions.FourColorDamageExtension>().riskLevel,out var factor);
                float expected=present ? .2f : type==FourColorDamageType.Pale ? .3f : .5f;
                Check(Mathf.Abs(factor-expected)<.001f,$"suit resistance {type} {factor} expected {expected}");
                if (type==FourColorDamageType.White) unit=amount;
            }
            var mental=p.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
            mental.Severity=.35f;
            void White(float points)=>Damage.LC_WhiteDamage.Worker.Apply(new DamageInfo(Damage.LC_WhiteDamage,points/unit),p);
            float initial=mental.Severity;
            White(4.9f);
            Check(Mathf.Abs(initial-mental.Severity)<.0001f,"small hit not negated");
            White(7.5f);
            Check(mental.Severity>initial,"large hit incorrectly negated "+mental.Severity);
            p.apparel.Wear(gift);
            Check(p.apparel.WornApparel.Count==2,"wing cannot coexist with suit");
            float injured=mental.Severity;
            White(7.5f);
            Check(mental.Severity<injured,"wing did not absorb damage");
            p.equipment.AddEquipment(weapon);
            var department=Gear("LC_DepartmentCore_ControlTeam").GetComp<CompAssignableDepartmentCore>();
            float baseline=mental.Severity;
            Check(department.DoHeal(p,10000)==0 && baseline==mental.Severity,"weapon allowed department regeneration");
            var ability=weapon.GetComp<CompEquippableAbility>().AbilityForReading;
            Check(ability.comps.OfType<CompAbilityEffect>().Single().GizmoDisabled(out _)!=present,"active requirement");
            if(present) TwilightPreview.ExportArchive(p,"WhiteNight","idle");
            Log.Message($"[LC17] PARADISE ARMOR PASS; WhiteNight={present}, 4 virtues, 4 colors, small hits, wing, department exclusion.");
        }
        finally
        {
            settings.If_EnforceEgoStatRequirements=old;
            p.Destroy();
        }
    }

    private static float Injuries(Pawn p)=>p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(i=>i.Severity);
    private static void Advance(Thing runner,int count)
    {
        var step=Traverse.Create(runner).Method("Tick");
        for(int i=0;i<count;i++) { Check(!runner.Destroyed,"early animation cancellation at "+Field<int>(runner,"age")); step.GetValue(); }
    }
    private static void Position(Pawn p,IntVec3 cell)
    {
        p.Position=cell;
        p.Notify_Teleported();
    }
    internal static void Checkpoint(Map map)
    {
        CheckRays(map);
        var cell=AdventCombatValidation.FieldCentre(map);
        var p=Staff(map,cell);
        var target=Staff(map,cell);
        Position(p,cell);
        Position(target,cell+IntVec3.East*5);
        var weapon=Gear("EgoWeapon_WhiteNight");
        p.equipment.AddEquipment(weapon);
        p.apparel.Wear((Apparel)Gear("Apparel_WhiteNightSuit"));
        target.apparel.Wear((Apparel)Gear("Apparel_WhiteNightSuit"));
        var ability=weapon.GetComp<CompEquippableAbility>().AbilityForReading;
        Check(ability.Activate(target,LocalTargetInfo.Invalid),"active ability activation");
        var runner=Runner(map);
        Advance(runner,99);
        Check(!runner.Destroyed && !Field<bool>(runner,"landed") && Status(p,"ParadiseShield")==null &&
            Injuries(target)==0 && EgoWeaponAnimationManager.IsPlaying(p,"ArchiveSkill"),"active ability before impact");
        TwilightPreview.ExportArchive(p,"WhiteNight","art");
        Log.Message("[LC17] PARADISE checkpoint; skill at 99 ticks, no early damage or shield.");
    }

    internal static void Resume(Map map)
    {
        var runner=Runner(map);
        var p=Field<Pawn>(runner,"actor");
        var target=Field<Pawn>(runner,"target");
        Check(Field<int>(runner,"age")==99 && !Field<bool>(runner,"landed"),"technique checkpoint moved");
        Advance(runner,1);
        float first=Injuries(target);
        Check(Field<List<Vector3>>(runner,"paradiseRays")?.Count==9 &&
              Field<List<Vector3>>(runner,"paradiseHits")?.Count>0,"missing prayer flash after load");
        Check(!runner.Destroyed && Field<bool>(runner,"landed") && first>0 && Status(p,"ParadiseShield")!=null &&
            EgoWeaponAnimationManager.IsPlaying(p,"ArchiveSkill"),"skill impact after load, injuries="+first);
        var bar=(HediffWithComps)Status(p,"ParadiseShield");
        var shield=bar.comps.First(c=>c.GetType().Name=="ParadiseShield");
        Check(Field<float>(shield,"energy")==80f,"wrong shield amount");
        var mental=p.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        mental.Severity=.4f;
        float sanity=mental.Severity;
        foreach(var color in new[]{Damage.LC_WhiteDamage,Damage.LC_RedDamage,Damage.LC_BlackDamage,Damage.LC_PaleDamage})
            p.TakeDamage(new DamageInfo(color,10));
        p.TakeDamage(new DamageInfo(DamageDefOf.Bullet,10));
        Check(Mathf.Abs(Field<float>(shield,"energy")-30)<.01f && Mathf.Abs(mental.Severity-sanity)<.001f && Injuries(p)==0,
            "all-color and ballistic protection, energy="+Field<float>(shield,"energy"));
        p.TakeDamage(new DamageInfo(Damage.LC_WhiteDamage,200));
        Check(Status(p,"ParadiseShield")==null && mental.Severity>sanity,"partial shield overflow");
        Advance(runner,80);
        Check(runner.Destroyed && Mathf.Abs(Injuries(target)-first)<.001f,"skill repeated damage");
        Check(!target.Dead && !target.Downed,"armored target lost for basic attack");
        p.stances.CancelBusyStanceHard();
        target.apparel.DestroyAll();
        var verb=p.equipment.Primary.GetComp<CompEquippable>().PrimaryVerb;
        bool confirmed=false;
        for(int i=0;i<12 && !confirmed;i++)
        {
            float before=Injuries(target);
            float beforeSp=mental.Severity;
            Check(verb.TryStartCastOn(target),"Paradise basic verb");
            var shot=Runner(map);
            Advance(shot,51);
            Check(!shot.Destroyed && !Field<bool>(shot,"landed") && Mathf.Abs(before-Injuries(target))<.001f &&
                EgoWeaponAnimationManager.IsPlaying(p,"ParadiseShot"),"early basic damage");
            if(i==0) TwilightPreview.ExportArchive(p,"WhiteNight","shot");
            Advance(shot,1);
            confirmed=Injuries(target)>before;
            Check(Field<List<Vector3>>(shot,"paradiseRays")?.Count==1 &&
                (Field<List<Vector3>>(shot,"paradiseHits")?.Count>0)==confirmed,"basic hit/miss flash");
            if (confirmed)
            {
                Check(Status(target,"ParadiseSlow")!=null && mental.Severity<beforeSp,"basic slow or heal");
                float value=Injuries(target);
                Advance(shot,68);
                Check(shot.Destroyed && Mathf.Abs(value-Injuries(target))<.001f,"basic repeated hit");
            }
            else
            {
                Advance(shot,68);
                p.stances.CancelBusyStanceHard();
            }
        }
        Check(confirmed,"no normal attack landed");
        p.Destroy();
        target.Destroy();
        Log.Message("[LC17] PARADISE IMPACT PASS; tick 100 after reload, shield and overflow, normal verb at 52, restoration, slow, no repeated hit.");
    }
}
