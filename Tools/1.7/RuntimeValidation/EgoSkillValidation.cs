using HarmonyLib;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using UnityEngine;
using Verse;

namespace LC17Validation;

internal static class EgoSkillValidation
{
    internal static IntVec3 ClearNeighbor(Pawn pawn) =>
        GenAdj.CellsAdjacent8Way(pawn).First(c=>c.Standable(pawn.Map) && c.GetFirstPawn(pawn.Map)==null &&
            GenSight.LineOfSight(pawn.Position,c,pawn.Map,true) && c.CanBeSeenOverFast(pawn.Map));

    internal static void Targets(Map map)
    {
        var worker=GameplayValidation.SpawnValidationColonist(map,map.Center);
        var ally=GameplayValidation.SpawnValidationColonist(map,worker.Position);
        var neutral=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Hare"),null);
        var hostile=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Megaspider"),Faction.OfInsects);
        // 保证四个测试单位都在已揭开的空地上，避免随机洞穴或墙体干扰目标判定。
        var center=GameplayValidation.FindSafeBuildingCell(map);
        worker.Position=center;
        ally.Position=center+IntVec3.North;
        GenSpawn.Spawn(neutral,center+IntVec3.East,map);
        GenSpawn.Spawn(hostile,center+IntVec3.West,map);
        int count=0;
        foreach(var def in DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.defName.StartsWith("EgoWeapon_")&&
            d.modContentPack.PackageId.Equals("darthcy.lc.abnormalities",StringComparison.OrdinalIgnoreCase)))
        {
            worker.equipment.DestroyAllEquipment();
            var weapon=(ThingWithComps)ThingMaker.MakeThing(def);
            worker.equipment.AddEquipment(weapon);
            TwilightPreview.ExportArchive(worker,def.defName["EgoWeapon_".Length..],"idle");
            var ability=weapon.GetComp<CompEquippableAbility>().AbilityForReading;
            var effect=ability.comps.OfType<CompAbilityEffect>().Single(c=>c.GetType().Assembly.GetName().Name=="LCAbnormalities");
            LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal sanctuary=null;
            if (def.defName=="EgoWeapon_WhiteNight")
            {
                if (effect.Valid(new LocalTargetInfo(ally)) || effect.AICanTargetNow(hostile) || !effect.GizmoDisabled(out _))
                    throw new InvalidOperationException("Paradise Lost available without WhiteNight");
                sanctuary=GameplayValidation.SpawnTestContainmentTerminal(map);
                if (!sanctuary.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named("WhiteNightEgg"))) ||
                    effect.GizmoDisabled(out _)) throw new InvalidOperationException("Paradise Lost inactive with WhiteNight");
            }
            if (effect.Valid(new LocalTargetInfo(worker))) throw new InvalidOperationException("Self targeting "+def);
            foreach(var p in new[]{ally,neutral,hostile})
            {
                if(!ability.verb.verbProps.targetParams.CanTarget(p,ability.verb) ||
                    !ability.CanApplyOn(new LocalTargetInfo(p)) || !ability.verb.ValidateTarget(p,false))
                    throw new InvalidOperationException($"Manual EGO target {def} {p.def} params={ability.verb.verbProps.targetParams.CanTarget(p,ability.verb)} apply={ability.CanApplyOn(new LocalTargetInfo(p))} valid={effect.Valid(new LocalTargetInfo(p))} hit={ability.verb.CanHitTarget(p)}");
                if(p!=hostile && (effect.AICanTargetNow(p) || EgoWeaponAutoCastUtility.IsValidAutoCastTarget(worker,ability,p,false)))
                    throw new InvalidOperationException("Automatic friendly fire "+def);
            }
            if(!effect.AICanTargetNow(hostile)) throw new InvalidOperationException("AI no enemy "+def);
            if (sanctuary!=null)
            {
                var present=sanctuary.HeldPawn;
                sanctuary.EjectContents();
                present.Destroy();
                GameplayValidation.CleanupTestContainmentTerminal(sanctuary);
                if (effect.Valid(new LocalTargetInfo(ally))) throw new InvalidOperationException("Paradise Lost stayed enabled after removal");
            }
            count++;
        }
        foreach(var p in new[]{ally,neutral,hostile,worker}) p.Destroy();
        if(count<32) throw new InvalidOperationException("Missing skills "+count);
        Log.Message($"[LC17] EGO targets: {count} weapons x ally, neutral, hostile; automatic safety and self exclusion passed.");
    }

    // 在掩护射击命中前存档，确认友军在重读后恰好得到一次精神恢复。
    internal static void Checkpoint(Map map,bool load)
    {
        Thing Runner() => map.listerThings.ThingsOfDef(ThingDef.Named("LC_ArchiveTechnique")).Single();
        if(!load)
        {
            var pawn=GameplayValidation.SpawnValidationColonist(map,map.Center);
            var ally=GameplayValidation.SpawnValidationColonist(map,pawn.Position);
            ally.Position=ClearNeighbor(pawn);
            var damage=ally.health.AddHediff(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
            damage.Severity=.55f;
            pawn.equipment.DestroyAllEquipment();
            var weapon=(ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_ArmyInBlack"));
            pawn.equipment.AddEquipment(weapon);
            var ability=weapon.GetComp<CompEquippableAbility>().AbilityForReading;
            if(!ability.Activate(ally,LocalTargetInfo.Invalid)) throw new InvalidOperationException("Friendly cast rejected");
            var tick=Traverse.Create(Runner()).Method("Tick");
            for(int i=0;i<29;i++) tick.GetValue();
            if(damage.Severity<.54f) throw new InvalidOperationException("Early ally restore");
            return;
        }
        var runner=Runner();
        var data=Traverse.Create(runner);
        var actor=data.Field("actor").GetValue<Pawn>();
        var target=data.Field("target").GetValue<Pawn>();
        var status=target.health.hediffSet.GetFirstHediffOfDef(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage);
        var advance=data.Method("Tick");
        for(int i=30;i<=38;i++)
        {
            advance.GetValue();
            if(runner.Destroyed || Mathf.Abs(status.Severity-(i<32?.55f:.35f))>.01f ||
                !EgoWeaponAnimationManager.IsPlaying(actor,"ArchiveSkill"))
                throw new InvalidOperationException($"Covering fire after load, tick {i}, severity {status.Severity}");
        }
        actor.equipment.DestroyAllEquipment();
        advance.GetValue();
        if(!runner.Destroyed || EgoWeaponAnimationManager.IsPlaying(actor,"ArchiveSkill"))
            throw new InvalidOperationException("Disarmed technique continued");
        actor.Destroy();
        target.Destroy();
        Log.Message("[LC17] Friendly cast survived save/load, restored sanity once, stopped on disarm.");
    }

    internal static void Motion(Pawn worker,Pawn foe,Ability ability,string name,bool exportFrames=true)
    {
        var def=worker.equipment.Primary.def;
        if(ability.def.iconPath!="UI/WeaponSkills/Archive/"+name ||
            ContentFinder<Texture2D>.Get(ability.def.iconPath,false) is not {width:128,height:128})
            throw new InvalidOperationException("Skill icon "+name);
        if(!EgoWeaponAnimationManager.TryGetHandler(def.defName,out var handler)) throw new InvalidOperationException(name);
        handler.OnNormalMeleeAttack(worker,worker.equipment.Primary,foe,null);
        Sample(worker,name,"melee",exportFrames);
        if(def.IsRangedWeapon)
        {
            Traverse.Create(handler).Method("Fire",worker,worker.equipment.Primary,new LocalTargetInfo(foe)).GetValue();
            Sample(worker,name,"shot",exportFrames);
        }
        ability.comps.OfType<CompAbilityEffect>().Single().Apply(foe,LocalTargetInfo.Invalid);
        if (!EgoWeaponAnimationManager.IsPlaying(worker,"ArchiveSkill"))
            throw new InvalidOperationException("Could not cast "+name);
        Sample(worker,name,"art",exportFrames);
        var runner=worker.Map.listerThings.ThingsOfDef(ThingDef.Named("LC_ArchiveTechnique")).Single();
        var data=Traverse.Create(runner);
        var tick=data.Method("Tick");
        var draw=data.Method("DrawAt",runner.DrawPos,false);
        int beat=Traverse.Create(handler).Field("Beat").GetValue<int>();
        for(int i=1;i<=100 && !runner.Destroyed;i++)
        {
            tick.GetValue();
            if(i<=beat && (runner.Destroyed || data.Field("landed").GetValue<bool>()!=(i==beat)))
                throw new InvalidOperationException($"Strike timing {name} at {i}/{beat}: {worker.Position} -> {foe.Position}, down={worker.Downed} stun={worker.stances.stunner.Stunned} sight={GenSight.LineOfSight(worker.Position,foe.Position,worker.Map,true)} range={ability.verb.EffectiveRange} dead={foe.Dead} lost={runner.Destroyed}.");
            if(!runner.Destroyed) draw.GetValue();
        }
        if(!runner.Destroyed || EgoWeaponAnimationManager.IsPlaying(worker,"ArchiveSkill"))
            throw new InvalidOperationException("Technique cleanup "+name);
    }

    private static void Sample(Pawn pawn,string name,string mode,bool exportFrames)
    {
        if(!EgoWeaponAnimationManager.TryGetActive(pawn,out var play)) throw new InvalidOperationException(name+" "+mode);
        if(exportFrames) TwilightPreview.ExportArchive(pawn,name,mode);
        int start=play.StartTick;
        foreach(float angle in new[]{90f,270f})
        {
            EgoWeaponAnimationManager.UpdateAimAngle(pawn,angle);
            for(int i=0;i<play.DurationTicks;i+=2)
            {
                play.StartTick=GenTicks.TicksGame-i;
                EgoWeaponAnimationManager.TickAll();
                PawnRenderUtility.DrawEquipmentAndApparelExtras(pawn,pawn.DrawPos,angle==90?Rot4.East:Rot4.West,PawnRenderFlags.None);
            }
        }
        play.StartTick=start;
        EgoWeaponAnimationManager.UpdateAimAngle(pawn,90);
        if(mode!="art") EgoWeaponAnimationManager.Stop(pawn);
    }
}


