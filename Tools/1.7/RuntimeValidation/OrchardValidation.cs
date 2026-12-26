using HarmonyLib;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Defs;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Misc;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Render.Weapon;
using LCAnomalyCore.Util;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using static LC17Validation.GameplayValidation;
using Damage = LCAnomalyCore.Defs.DamageDefOf;

namespace LC17Validation;

internal static class OrchardValidation
{
    private static readonly string[] Names = {
        "SnowWhiteApple","Alriune","LittlePrince","NakedNest","DimensionalRefraction","Firebird",
        "MoonPiano","ParasiteTree","CloudedMonk","OldLady","LadyFacingWall","Frequency176MHz",
        "BeautyAndBeast","Bloodbath","ForsakenMurderer","CrumblingArmor","ShyLook","CherryBlossoms"
    };

    internal static string ReviewDirectory(string name,string subdirectory)
    {
        string signals=Environment.GetEnvironmentVariable("LC17_SIGNALS_REVIEW");
        if (!string.IsNullOrEmpty(signals) && SignalsValidation.Units.Contains(name))
            return Path.Combine(signals,subdirectory);
        string path=Environment.GetEnvironmentVariable("LC17_ORCHARD_REVIEW");
        return !string.IsNullOrEmpty(path) && (Names.Contains(name) || name is "LC_PrinceFriend" or "LC_Sapling")
            ? Path.Combine(path,subdirectory) : null;
    }

    private static int Now => GenTicks.TicksGame;
    private static void Check(bool condition,string detail)
    {
        if (!condition) throw new InvalidOperationException("Orchard: "+detail);
    }

    private static Hediff State(Pawn p,string id) =>
        p.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("LC_Archive"+id));

    private static void Remove(Pawn p)
    {
        if (p.Corpse is {Destroyed:false} body) body.Destroy();
        if (!p.Dead && !p.Destroyed) p.Destroy();
    }

    private static Building_AbnormalityContainmentTerminal Capture(Map map,string id)
    {
        var room=SpawnTestContainmentTerminal(map);
        Check(room.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named(id+"Egg"))),"cannot capture "+id);
        Check(room.HeldPawn?.def.defName==id && room.HeldAbnormality is {Escaped:false} &&
            room.HeldAbnormality.HoldingPlaformTargetComp.CurrentlyContainedInRoom,"bad binding "+id);
        CheckFreshPawn(room.HeldPawn);
        return room;
    }

    private static void CheckFreshPawn(Pawn pawn)
    {
        Check(!pawn.kindDef.allowOldAgeInjuries && LCEntityHealthUtility.GetTotalInjuryDamage(pawn) == 0,
            pawn.def.defName+" spawned with random injuries");
    }

    internal static void Run(Map map)
    {
        int previousTicks=Now;
        Rand.PushState(122418);
        try
        {
            if (Now<3000) Find.TickManager.DebugSetTicksGame(3200);
            Verify(map);
        }
        finally
        {
            Rand.PopState();
            Find.TickManager.DebugSetTicksGame(previousTicks);
        }
    }

    internal static void VerifyUnlocks(Pawn pawn, CompEgoExtractable extraction, string id)
    {
        // 源表中不存在的可购买项用 0 标记，含仅镇压获得的炎雀武器。
        var (weapon, armor, gift) = id switch
        {
            "GalaxyChild" => (4, 1, 2),
            "NamelessFetus" => (4, 4, 2),
            "Rudolta" => (3, 3, 2),
            "Porccubus" => (4, 3, 2),
            "SnowWhiteApple" => (4, 3, 3),
            "Alriune" => (4, 3, 2),
            "LittlePrince" => (4, 3, 3),
            "NakedNest" => (4, 4, 3),
            "DimensionalRefraction" => (4, 0, 3),
            "Firebird" => (0, 3, 3),
            "MoonPiano" => (4, 4, 3),
            "ParasiteTree" => (4, 4, 3),
            "CloudedMonk" => (4, 3, 3),
            "OldLady" => (3, 2, 2),
            "LadyFacingWall" => (4, 3, 0),
            "Frequency176MHz" => (0, 3, 2),
            "BeautyAndBeast" => (3, 2, 2),
            "Bloodbath" => (3, 3, 4),
            "ForsakenMurderer" => (4, 3, 2),
            "CrumblingArmor" => (4, 4, 0),
            "ShyLook" => (3, 4, 2),
            "CherryBlossoms" => (3, 3, 2),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        // 正值是工作速度，负值是成功率，按等级逐次累计。次元的原始节点不按等级排序。
        (int first,int second,int third,int fourth) = id switch
        {
            "GalaxyChild" or "Rudolta" or "Porccubus" => (4, -4, 4, -4),
            "NamelessFetus" => (-4, 4, -4, 4),
            "SnowWhiteApple" => (4, -4, 4, -4),
            "Alriune" => (3, -3, 3, -3),
            "LittlePrince" => (3, -3, -3, 3),
            "NakedNest" => (3, -3, 3, -3),
            "DimensionalRefraction" => (2, -4, 2, -4),
            "Firebird" => (5, -3, 5, -3),
            "MoonPiano" => (-4, 2, -4, 2),
            "ParasiteTree" => (4, -2, 4, -2),
            "CloudedMonk" => (3, -3, 3, -3),
            "OldLady" => (-4, 6, -4, 6),
            "LadyFacingWall" => (-4, 6, -6, 4),
            "Frequency176MHz" => (5, -5, 5, -5),
            "BeautyAndBeast" => (-4, 6, -6, 4),
            "Bloodbath" => (-4, 6, -4, 6),
            "ForsakenMurderer" => (5, -5, 5, -5),
            "CrumblingArmor" => (5, -5, 5, -5),
            "ShyLook" => (5, -5, 5, -5),
            "CherryBlossoms" => (6, -4, 6, -4),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        int[] deltas = { 0, first, second, third, fourth };
        int speed = 0, success = 0;
        var work = pawn.GetComp<CompAbnormalityStudiable>();
        var study = extraction.EntityComp.StudyUnlocksComp;
        var progress = Traverse.Create(study).Field("studyProgress");
        var accessory = pawn.GetComp<CompAccessoryable>();
        int original = study.Progress;
        try
        {
            Check((accessory?.Props.unlockLevel ?? 0) == gift, id+" gift unlock");
            for (int level = 0; level <= 4; ++level)
            {
                progress.SetValue(level);
                speed += Math.Max(0, deltas[level]);
                success += Math.Max(0, -deltas[level]);
                Check(Mathf.Abs(work.GetWorkSpeedOffset() - speed * .01f) < .0001f &&
                    Mathf.Abs(work.GetWorkSuccessRateOffset() - success * .01f) < .0001f,
                    id+" observation bonuses at "+level);
                var buttons = extraction.CompGetGizmosExtra().OfType<Command_Action>().ToList();
                bool weaponVisible = weapon > 0 && level >= weapon;
                bool armorVisible = armor > 0 && level >= armor;
                Check(buttons.Count == (weaponVisible ? 1 : 0) + (armorVisible ? 1 : 0) &&
                    buttons.Any(b => b.defaultLabel == "ExtractEGOWeaponCommandText".Translate().ToString()) == weaponVisible &&
                    buttons.Any(b => b.defaultLabel == "ExtractEGOArmorCommandText".Translate().ToString()) == armorVisible,
                    id+" extraction commands at "+level);
                if (accessory != null)
                    Check(Traverse.Create(accessory).Method("CheckIfEGOExtractUnlocked").GetValue<bool>() == (level >= gift),
                        id+" gift at "+level);
                if (level == 4 && weapon > 0 && armor > 0 && weapon != armor)
                {
                    // Simulate a retained UI command. The lower tier must not authorize
                    // the higher tier, and a breach must invalidate both commands.
                    var box = pawn.GetComp<CompPeBoxProduce>();
                    int balance = box.CurAmountIndiPebox;
                    int budget = extraction.GetExtractPeBoxCost(EGO_TYPE.Weapon) + extraction.GetExtractPeBoxCost(EGO_TYPE.Armor);
                    var holding = extraction.EntityComp.HoldingPlaformTargetComp;
                    bool wasEscaping = holding.isEscaping;
                    int w = extraction.CurAmountWeapon, a = extraction.CurAmountArmor;
                    try
                    {
                        box.CurAmountIndiPebox = budget;
                        progress.SetValue(Math.Min(weapon,armor));
                        string label = weapon > armor ? "ExtractEGOWeaponCommandText" : "ExtractEGOArmorCommandText";
                        buttons.Single(b => b.defaultLabel == label.Translate().ToString()).action();
                        progress.SetValue(4);
                        holding.isEscaping = true;
                        foreach (var button in buttons) button.action();
                        Check(box.CurAmountIndiPebox == budget && extraction.CurAmountWeapon == w &&
                            extraction.CurAmountArmor == a, id+" stale extraction command spent PE");
                    }
                    finally
                    {
                        holding.isEscaping = wasEscaping;
                        box.CurAmountIndiPebox = balance;
                    }
                }
            }
        }
        finally { progress.SetValue(original); }
    }

    private static void Verify(Map map)
    {
        if (ThingDef.Named("SnowWhiteApple").GetCompProperties<CompProperties_EgoExtractable>()==null)
            throw new InvalidOperationException("Missing Orchard definitions");
        Rand.PushState(122419);
        try { OrchardWardrobe.Verify(map,Names); }
        finally { Rand.PopState(); }
        var lc=Components.LC;
        int points=lc.CurWarningPoints;
        var letters=Find.LetterStack.LettersListForReading.ToHashSet();
        var saved=lc.AnomalyStatusSavedDict.ToArray();
        var effects=map.components.Single(c=>c.GetType().Name=="OrchardEffects");
        var fields=Traverse.Create(effects).Field("fields").GetValue<System.Collections.IList>();
        int previous=fields.Count;
        foreach (string id in Names)
        {
            var entry=DefDatabase<AbnormalityCodexEntryDef>.GetNamed(id);
            bool known=entry.Discovered;
            var intel=lc.GetUnlockedCodexIntel(entry);
            var room=Capture(map,id);
            var pawn=room.HeldPawn;
            var entity=room.HeldAbnormality;
            var worker=SpawnValidationColonist(map,pawn.Position);
            var workerStats=worker.GetComp<CompPawnStatus>();
            workerStats.SetPawnStatusEnabled(true);
            foreach (var v in Enum.GetValues<EPawnStatus>()) workerStats.GetPawnStatusLevel(v).Status=62;
            var state=Traverse.Create(entity);
            ArchiveValidation.Render(pawn,entity,id);
            _=room.GetGizmos().ToList();
            _=entity.GetPlatformInspectString();
            _=entity.GetPlatformGizmos().ToList();
            var extraction=pawn.GetComp<CompEgoExtractable>();
            VerifyUnlocks(pawn,extraction,id);
            bool Available(EGO_TYPE type)=>Traverse.Create(extraction).Method("AvailableForExtraction",type).GetValue<bool>();
            Check(Available(EGO_TYPE.Weapon)==(id is not ("Firebird" or "Frequency176MHz")) &&
                Available(EGO_TYPE.Armor)==(id!="DimensionalRefraction"),"extraction "+id);
            Check((extraction.Props.weaponExtracted!=null)==(id!="Frequency176MHz") &&
                (extraction.Props.armorExtracted!=null)==(id!="DimensionalRefraction"),"gear "+id);
            if (id!="Frequency176MHz") Weapon(worker,pawn,id);
            Contained(room,worker,id);
            if (Traverse.Create(entity.props).Field("allowRoamingOutsideContainment").GetValue<bool>())
                Breach(room,pawn,worker,id);
            else Check(!entity.Escaped && room.HeldPawn==pawn,id+" should be stationary");
            Remove(worker);
            CleanupTestContainmentTerminal(room);
            if (!pawn.Destroyed) Remove(pawn);
            entry.Discovered=false;
            if (known) entry.Discovered=true;
            if (intel!=CodexIntelSection.None) lc.UnlockCodexIntelFree(entry,intel);
            while (fields.Count>previous) fields.RemoveAt(fields.Count-1);
            Log.Message("[LC17] Orchard passed "+id);
        }
        foreach (var l in Find.LetterStack.LettersListForReading.Except(letters).ToArray()) Find.LetterStack.RemoveLetter(l);
        lc.CurWarningPoints=points;
        lc.AnomalyStatusSavedDict.Clear();
        foreach (var item in saved) lc.AnomalyStatusSavedDict[item.Key]=item.Value;
        Log.Message("[LC17] Orchard passed: 18 captures, two minions, 17 arts, 9 melee impacts, 8 ballistic paths, 7 breaches, 90 observation levels (buttons, gifts and bonuses), extraction restrictions, returns and transformations.");
    }

    internal static void Weapon(Pawn worker,Pawn captive,string id)
    {
        var map=worker.Map;
        var center=FindSafeBuildingCell(map);
        worker.Position=center;
        worker.equipment.DestroyAllEquipment();
        var gear=(ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_"+id));
        worker.equipment.AddEquipment(gear);
        if (SignalsValidation.Units.Contains(id) && ReviewDirectory(id,"idle")!=null)
            TwilightPreview.ExportArchive(worker,id,"idle");
        var ability=worker.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("LC_Art_"+id),true);
        Check(ability!=null && !ability.comps.OfType<CompAbilityEffect>().Single().Valid(new LocalTargetInfo(captive)),"skill target "+id);
        var foe=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Megaspider"),Faction.OfInsects);
        GenSpawn.Spawn(foe,center+IntVec3.East,map);
        var ally=SpawnValidationColonist(map,center);
        ally.Position=center+IntVec3.North+IntVec3.East;
        var hits=new List<int>();
        var profile=ability.def.GetModExtension<LCAnomalyCore.ModExtensions.FourColorAbilityDamageExtension>();
        var stage=id=="Porccubus" ? profile?.stages?.FirstOrDefault() : profile?.stages?.SingleOrDefault();
        if (id=="Porccubus")
            Check(profile?.stages.Count==2 && profile.stages[1].hitCount==5 && profile.stages[1].fallbackRange.min==2 &&
                profile.stages[1].fallbackRange.max==2,id+" pollen display");
        var stat=LCAnomalyCore.Defs.StatDefOf.LC_FourColor_SkillDamage;
        Check(stage!=null && stat.Worker.ShouldShowFor(StatRequest.For(gear)) && gear.GetStatValue(stat)>0,id+" skill info");
        var runner=ThingDef.Named("LC_ArchiveTechnique");
        void Observe(Pawn target,ref DamageInfo damage)
        {
            if (damage.Instigator!=worker || damage.Amount<=0) return;
            Check(target!=ally,id+" collateral damage to ally");
            if (target!=foe) return;
            Check(damage.Def.defName=="LC_"+profile.damageType+"Damage" &&
                damage.Amount>=stage.fallbackRange.min && damage.Amount<=stage.fallbackRange.max,
                id+" skill damage outside displayed range");
            hits.Add(Traverse.Create(map.listerThings.ThingsOfDef(runner).Single()).Field("age").GetValue<int>());
            damage.SetAmount(0);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Observe;
        try { EgoSkillValidation.Motion(worker,foe,ability,id); }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage-=Observe; }
        Check(EgoWeaponAnimationManager.TryGetHandler(gear.def.defName,out var handler),id+" handler");
        int beat=Traverse.Create(handler).Field("Beat").GetValue<int>();
        int[] offsets=id switch
        {
            "ShyLook" or "Firebird"=>[0,8,16],
            "Bloodbath"=>[0,11],
            "CloudedMonk" or "NamelessFetus"=>[0,12,24],
            _=>[0]
        };
        Check(hits.Count==stage.hitCount && hits.SequenceEqual(offsets.Select(n=>n+beat)),id+" art hit frames "+string.Join(",",hits));
        if (id=="MoonPiano")
        {
            Check(State(ally,"MoonShield")?.Severity==40 && State(worker,"MoonShield")?.Severity==40,"ally shield");
            ally.TakeDamage(new DamageInfo(Damage.LC_BlackDamage,17,instigator:foe));
            Check(State(ally,"MoonShield")?.Severity==23,"shield absorption");
        }
        Remove(ally);
        if (gear.def.IsRangedWeapon) Fire(worker,gear,id);
        else Swing(worker,gear,id);
        worker.equipment.DestroyAllEquipment();
        worker.stances.CancelBusyStanceHard();
        Remove(foe);
        worker.Position=EgoSkillValidation.ClearNeighbor(captive);
    }

    internal static IntVec3 Lane(Map map)
    {
        return map.AllCells.First(c=>c.x>=10 && c.z>=10 && c.x<map.Size.x-21 && c.z<map.Size.z-10 &&
            Enumerable.Range(0,12).All(i=>
            {
                var x=c+IntVec3.East*i;
                return x.Standable(map) && x.GetFirstPawn(map)==null && !x.Fogged(map) &&
                    x.GetRoom(map)==c.GetRoom(map) && x.GetCover(map)==null && x.GetEdifice(map)==null;
            }));
    }

    private static void Fire(Pawn worker,ThingWithComps gear,string id)
    {
        var map=worker.Map;
        var origin=Lane(map);
        worker.Position=origin;
        worker.Notify_Teleported();
        var targets=new List<Pawn>();
        var impacts=new List<Pawn>();
        Pawn At(int offset,string kind="Megaspider")
        {
            var pos=origin+IntVec3.East*offset;
            var p=kind=="ally" ? SpawnValidationColonist(map,pos) :
                (Pawn)GenSpawn.Spawn(PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(kind),
                    kind=="Hare"?null:Faction.OfInsects),pos,map);
            p.Position=pos;
            targets.Add(p);
            return p;
        }
        var target=At(10);
        void Observe(Pawn pawn,ref DamageInfo damage)
        {
            if (damage.Instigator!=worker || damage.Amount<=0) return;
            impacts.Add(pawn);
            damage.SetAmount(0);
        }
        void Shot(Pawn intended,bool miss=false)
        {
            impacts.Clear();
            var def=ThingDef.Named("Bullet_EgoWeapon_"+id);
            var bullet=(Projectile)GenSpawn.Spawn(ThingMaker.MakeThing(def),origin,map);
            Check(bullet.GetType().Name==(SignalsValidation.Units.Contains(id)?"Projectile_SignalShot":"Projectile_OrchardShot"),
                id+" wrong projectile");
            var flags=ProjectileHitFlags.NonTargetPawns|ProjectileHitFlags.NonTargetWorld;
            if (!miss) flags|=ProjectileHitFlags.IntendedTarget;
            LocalTargetInfo used=miss ? intended.Position+IntVec3.East : new LocalTargetInfo(intended);
            bullet.Launch(worker,origin.ToVector3Shifted(),used,intended,flags,false,gear);
            var advance=Traverse.Create(bullet).Method("TickInterval",1);
            int age=0;
            while (bullet.Spawned && age++<45)
            {
                advance.GetValue();
                if (bullet.Spawned) Traverse.Create(bullet).Method("DrawAt",bullet.DrawPos,false).GetValue();
            }
            Check(bullet.Destroyed && age>=2,id+" did not travel "+age);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Observe;
        try
        {
            Shot(target);
            Check(impacts.SequenceEqual(new[]{target}),id+" direct impacts "+impacts.Count);
            Shot(target,true);
            Check(impacts.Count==0,id+" overrode a miss");
            if (id!="LadyFacingWall") return;
            var first=At(2);
            var ally=At(3,"ally");
            var neutral=At(5,"Hare");
            var last=At(9);
            Shot(target);
            Check(impacts.SequenceEqual(new[]{first,last,target}),"wedge through "+string.Join(",",impacts.Select(x=>x.Position)));
            Shot(neutral);
            Check(impacts.SequenceEqual(new[]{first}),"neutral hit by wedge");
            Shot(ally);
            Check(impacts.SequenceEqual(new[]{first}),"ally hit by wedge");
            Shot(target,true);
            Check(impacts.SequenceEqual(new[]{first,last}),"pierce overriding direct miss");
            var wall=GenSpawn.Spawn(ThingMaker.MakeThing(RimWorld.ThingDefOf.Wall,RimWorld.ThingDefOf.Steel),origin+IntVec3.East*7,map);
            try
            {
                Shot(target);
                Check(impacts.SequenceEqual(new[]{first}),"pierce went through wall");
            }
            finally { wall.Destroy(); }
        }
        finally
        {
            Patch_Thing_TakeDamage.OnIncomingDamage-=Observe;
            foreach (var p in targets) Remove(p);
        }
    }

    // White damage tracks sanity on a human, staff followups require a living opponent.
    internal static void Swing(Pawn p,ThingWithComps gear,string id,bool pauseForSave=false)
    {
        var verb=gear.GetComp<CompEquippable>().AllVerbs.OfType<Verb_MeleeAttack>().First();
        var center=FindSafeBuildingCell(p.Map);
        p.Position=center+IntVec3.East;
        p.Notify_Teleported();
        p.stances.CancelBusyStanceHard();
        Thing target;
        if (FourColorOverrides.TryGetWeaponProfile(gear.def, out var profile) && profile.damageType == FourColorDamageType.White)
        {
            var test=SpawnValidationColonist(p.Map,center);
            test.Position=center;
            target=test;
        }
        else if (id=="CloudedMonk")
        {
            var test=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("LC_Sapling"),LCContainmentUtility.AbnormalityFaction);
            test.GetComp<CompAbnormality>().MarkRoamingWithoutAlert();
            target=GenSpawn.Spawn(test,center,p.Map);
            CheckFreshPawn(test);
        }
        else target=GenSpawn.Spawn(ThingMaker.MakeThing(RimWorld.ThingDefOf.Wall,RimWorld.ThingDefOf.Steel),center,p.Map);
        float baseline = Loss(target);
        if (baseline > 0) Log.Message($"[LC17] {id} target generated with {baseline} prior injury.");
        bool started = verb.TryStartCastOn(target);
        bool animating = EgoWeaponAnimationManager.TryGetActive(p, out var play) && play.RequiredStance == p.stances.curStance;
        Check(started && Loss(target)==baseline && animating,
            $"{id} windup start={started}, loss={baseline}->{Loss(target)}, swing={animating}, " +
            $"stance={p.stances.curStance}, special={EgoWeaponAnimationManager.IsPlaying(p,"ArchiveSkill")}, " +
            $"at={p.Position}->{target.Position}, canHit={verb.CanHitTarget(target)}, stun={p.stances.stunner.Stunned}");
        if (pauseForSave)
        {
            ValidationComponent.Remember(p,"orchardSwing/" + id);
            var s=(Stance_Busy)p.stances.curStance;
            if (!EgoWeaponAnimationManager.TryGetHandler(gear.def.defName, out var animation))
                throw new InvalidOperationException("No swing handler " + id);
            int contact = Traverse.Create(animation).Property("MeleeContact").GetValue<int>();
            s.startedTick = Now - Math.Min(8, contact - 2);
            s.StanceTick();
            Check(Loss(target)==0,id+" early before saving");
            return;
        }
        FinishSwing(p,id,baseline);
    }

    private static float Loss(Thing t) => t is Pawn p ? DamageUtils.CanTakeMentalDamage(p)
        ? p.health.hediffSet.GetFirstHediffOfDef(LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage)?.Severity??0
        : LCEntityHealthUtility.GetTotalInjuryDamage(p) : t.MaxHitPoints-t.HitPoints;

    internal static void FinishSwing(Pawn p,string id,float baseline=0)
    {
        var config=Setting_LCAnomalyCore_Main.Settings;
        var hit=config.HitMode;
        try
        {
            config.HitMode=LCHitMode.Guaranteed;
            CheckImpact(p,id,baseline);
        }
        finally { config.HitMode=hit; }
    }

    private static void CheckImpact(Pawn p,string id,float baseline)
    {
        var s=(Stance_Busy)p.stances.curStance;
        var target=s.focusTarg.Thing;
        Check(s.GetType().Name=="Stance_OrchardSwing" && s.verb?.EquipmentSource==p.equipment.Primary,"stance "+id);
        Check(EgoWeaponAnimationManager.TryGetHandler(p.equipment.Primary.def.defName,out var handler),"animation "+id);
        int beat=Traverse.Create(handler).Property("MeleeContact").GetValue<int>();
        int cooldown=s.verb.verbProps.AdjustedCooldownTicks(s.verb,p);
        for (int t=Math.Max(1,Now-s.startedTick);t<=beat;t++)
        {
            s.startedTick=Now-t;
            if (EgoWeaponAnimationManager.TryGetActive(p,out var play)) play.StartTick=s.startedTick;
            s.StanceTick();
            Check((t==beat ? Loss(target)>baseline : Loss(target)==baseline) &&
                EgoWeaponAnimationManager.TryGetActive(p,out var animation) && animation.StartTick==s.startedTick,
                $"{id} melee at {t}/{beat}, loss {Loss(target)} canHit={s.verb.CanHitTarget(target)}, {p.stances.curStance}");
        }
        float loss=Loss(target);
        s.StanceTick();
        Check(Loss(target)==loss && p.stances.curStance is Stance_Cooldown cd &&
            cd.ticksLeft==Math.Max(1,cooldown-beat),"double damage or wrong cooldown "+id);
        if (id=="CloudedMonk")
        {
            int clock=Now;
            var effects=p.Map.components.Single(c=>c.GetType().Name=="OrchardEffects");
            try
            {
                for (int i=1;i<=18;i++)
                {
                    Find.TickManager.DebugSetTicksGame(clock+i);
                    effects.MapComponentTick();
                    Check((Loss(target)>loss)==(i==8 || i==16),"staff followup at "+i);
                    loss=Loss(target);
                }
            }
            finally { Find.TickManager.DebugSetTicksGame(clock); }
        }
        p.stances.CancelBusyStanceHard();
        Check(s.verb.TryStartCastOn(target),id+" second swing");
        var interrupted=(Stance_Busy)p.stances.curStance;
        p.equipment.DestroyAllEquipment();
        interrupted.startedTick=Now-beat;
        interrupted.StanceTick();
        Check(Loss(target)==loss,"dealt damage while disarmed "+id);
        EgoWeaponAnimationManager.Stop(p);
        p.stances.CancelBusyStanceHard();
        target.Destroy();
    }

    private static void Contained(Building_AbnormalityContainmentTerminal room,Pawn worker,string id)
    {
        var entity=room.HeldAbnormality;
        var pawn=room.HeldPawn;
        var map=room.Map;
        var data=Traverse.Create(entity);
        var stats=worker.GetComp<CompPawnStatus>();
        void Finish(EAnomalyWorkType task,LC_StudyResult result=LC_StudyResult.Good)
        {
            room.CurWorkType=task;
            data.Field("work").SetValue(task);
            data.Method("Finish",worker,result).GetValue();
        }
        void Zero()
        {
            entity.QliphothCountCurrent=0;
            Check(data.Field("changeAt").GetValue<int>()==Now+1,id+" missing deferred change");
            data.Field("changeAt").SetValue(Now);
            data.Method("TickContained").GetValue();
        }
        void Rescue()
        {
            data.Method("Enchant",worker).GetValue();
            var lure=State(worker,"Captive");
            Check(lure!=null,id+" did not lure");
            var gizmo=entity.GetPlatformGizmos().OfType<Command_Action>().Last();
            for (int i=0;i<3;i++) gizmo.action();
            Check(State(worker,"Captive")==null && entity.QliphothCountCurrent==entity.QliphothCountMax,id+" repeated rescue failed");
        }
        void Child(string child)
        {
            var minion=map.mapPawns.AllPawnsSpawned.Single(p=>p.def.defName==child);
            CheckFreshPawn(minion);
            var childComp=minion.GetComp<CompAbnormality>();
            Check(childComp.Escaped && !minion.HostileTo(pawn),child+" escaped team");
            ArchiveValidation.Render(minion,childComp,child);
            OrchardCombatValidation.Verify(minion);
            minion.Kill(null);
            if (minion.Corpse is {Destroyed:false} corpse) corpse.Destroy();
        }
        switch (id)
        {
            case "LittlePrince":
                for (int i=0;i<3;i++) Finish(EAnomalyWorkType.Instinct);
                Check(entity.QliphothCountCurrent==1 && State(worker,"PrinceSpore")?.Severity==3,"spore threshold");
                Finish(EAnomalyWorkType.Insight);
                Finish(EAnomalyWorkType.Insight);
                Check(State(worker,"PrinceSpore")?.Severity==5,"spore cap");
                Rescue();
                entity.QliphothCountCurrent=1;
                entity.Notify_StudyStart(worker);
                Check(entity.QliphothCountCurrent==0,"entry with five spores");
                data.Field("changeAt").SetValue(Now);
                data.Method("TickContained").GetValue();
                Check(!worker.Dead && data.Field("sacrifice").GetValue<Pawn>()==worker,"Prince conversion windup");
                data.Method("ResolveSacrifice").GetValue();
                Check(worker.Dead && entity.QliphothCountCurrent==2,"Prince conversion");
                Child("LC_PrinceFriend");
                break;
            case "NakedNest":
                Finish(EAnomalyWorkType.Attachment);
                Check(State(worker,"NestCarrier")==null,"good work infected");
                CheckInfection(worker,pawn);
                break;
            case "DimensionalRefraction":
                data.Field("session").SetValue(Now-2401);
                Finish(EAnomalyWorkType.Repression,LC_StudyResult.Bad);
                Check(entity.QliphothCountCurrent==0,id+" long failed work");
                break;
            case "Firebird":
                Finish(EAnomalyWorkType.Instinct);
                Check(entity.QliphothCountCurrent==2 && data.Property("WorkDamageMultiplier").GetValue<float>()==1.5f,id+" half flame");
                Finish(EAnomalyWorkType.Instinct);
                Check(data.Property("WorkDamageMultiplier").GetValue<float>()==2,id+" full flame");
                Finish(EAnomalyWorkType.Instinct,LC_StudyResult.Bad);
                Check(entity.QliphothCountCurrent==2 && State(worker,"FireBalm")!=null,id+" recovery");
                break;
            case "MoonPiano":
                Check(!string.IsNullOrEmpty(entity.WorkLabel(EAnomalyWorkType.Insight)) &&
                    entity.WorkLabel(EAnomalyWorkType.Instinct)==null,"performance work label");
                room.CurWorkType=EAnomalyWorkType.Insight;
                var status=worker.health.hediffSet.GetFirstHediffOfDef(LCAnomalyCore.Defs.HediffDefOf.LC_PawnStatus);
                Check(status!=null,"missing status for pianist");
                room.Notify_StudyStart(worker);
                Check(Math.Abs(status.CurStage.statOffsets.Single(mod=>mod.stat==RimWorld.StatDefOf.MoveSpeed).value-.72f)<.001f &&
                    Math.Abs(status.CurStage.statFactors.Single(mod=>mod.stat==RimWorld.StatDefOf.MeleeCooldownFactor).value-.64f)<.001f,
                    "temporary justice did not affect movement/cooldown");
                CheckStudySpeed(worker,room,stats);
                Check(State(worker,"Sonata")!=null && stats.GetStudyStatus(EPawnStatus.Temperance)==72 &&
                    stats.GetStudyStatus(EPawnStatus.Justice)==72 &&
                    stats.GetPawnStatusLevel(EPawnStatus.Temperance).Status==62,"performance buff");
                data.Field("concerts").SetValue(2);
                Finish(EAnomalyWorkType.Insight);
                Check(entity.QliphothCountCurrent==0 && data.Property("Playing").GetValue<bool>(),"third performance");
                break;
            case "ParasiteTree":
                for (int i=0;i<5;i++) data.Method("OtherWork").GetValue();
                Check(entity.QliphothCountCurrent==0,id+" skipped five times");
                Rescue();
                Finish(EAnomalyWorkType.Instinct);
                Finish(EAnomalyWorkType.Instinct);
                Check(State(worker,"Blessing")!=null && data.Field("stage").GetValue<int>()==1,"duplicate blessings");
                var others=Enumerable.Range(0,4).Select(_=>SpawnValidationColonist(map,pawn.Position)).ToArray();
                foreach (var other in others) data.Method("Bless",other).GetValue();
                Check(others.Append(worker).All(p=>State(p,"SaplingSeed")!=null && State(p,"Blessing")==null),"sapling conversion");
                data.Method("Plant",worker).GetValue();
                Child("LC_Sapling");
                FinishPendingPaths(map);
                foreach (var other in others) Remove(other);
                break;
            case "CloudedMonk":
                for (int i=0;i<10;i++) data.Method("NotifyHumanlikeDied",worker,map).GetValue();
                Check(entity.QliphothCountCurrent==2,"ten deaths");
                break;
            case "OldLady":
                entity.StudiableComp.lastStudiedTick=Now-entity.StudiableComp.Props.frequencyTicks;
                entity.QliphothCountCurrent=1;
                room.Notify_StudyStart(worker);
                data.Method("OtherWork").GetValue();
                Check(entity.QliphothCountCurrent==1,"counter changed during work");
                room.Notify_StudySessionEnded();
                data.Method("OtherWork").GetValue();
                Check(entity.QliphothCountCurrent==0,"other work did not trigger solitude");
                entity.Notify_StudyStart(worker);
                Check(State(worker,"Solitude")!=null && entity.QliphothCountCurrent==4,"solitude attachment");
                CheckSolitude(worker,pawn);
                break;
            case "LadyFacingWall":
                Finish(EAnomalyWorkType.Attachment);
                Finish(EAnomalyWorkType.Attachment);
                Check(entity.QliphothCountCurrent==0 && data.Field("effectAt").GetValue<int>()==Now+46,"scream timing");
                data.Field("effectAt").SetValue(Now);
                data.Method("TickContained").GetValue();
                Check(entity.QliphothCountCurrent==2,"scream reset");
                break;
            case "Frequency176MHz":
                var noiseSuit=(Apparel)ThingMaker.MakeThing(ThingDef.Named("Apparel_Frequency176MHzSuit"));
                var noiseGift=(Apparel)ThingMaker.MakeThing(ThingDef.Named("Accessory_Frequency176MHz"));
                worker.apparel.Wear(noiseGift,false);
                Check(State(worker,"NoiseSet")==null,"unpaired gift");
                worker.apparel.Wear(noiseSuit,false);
                Check(State(worker,"NoiseSet")!=null && LCAnomalyCore.ModExtensions.EgoGiftBonus.Total(worker,false)==-10,"noise suit bonus");
                worker.apparel.Remove(noiseGift);
                Check(State(worker,"NoiseSet")==null && LCAnomalyCore.ModExtensions.EgoGiftBonus.Total(worker,false)==0,"removed noise gift bonus");
                worker.apparel.Wear(noiseGift,false);
                Check(State(worker,"NoiseSet")!=null,"re-equipped noise gift");
                worker.apparel.Remove(noiseSuit);
                Check(State(worker,"NoiseSet")==null,"removed noise suit bonus");
                noiseSuit.Destroy();
                Zero();
                var rooms=data.Field("noise").GetValue<List<IntVec3>>();
                Check(rooms.Count==1,"noise missing");
                data.Field("PeBoxProducedTemp").SetValue(12);
                Finish(EAnomalyWorkType.Instinct);
                Check(entity.QliphothCountCurrent==2 && rooms.Count==1,"partial tuning");
                Finish(EAnomalyWorkType.Instinct);
                Check(entity.QliphothCountCurrent==4 && rooms.Count==0,"tuning");
                break;
            case "BeautyAndBeast":
                Finish(EAnomalyWorkType.Repression);
                Finish(EAnomalyWorkType.Insight);
                Check(!data.Field("withered").GetValue<bool>(),"beast did not recover");
                Finish(EAnomalyWorkType.Repression);
                Finish(EAnomalyWorkType.Repression);
                Check(!worker.Dead && data.Field("sacrifice").GetValue<Pawn>()==worker,"second repression");
                data.Method("ResolveSacrifice").GetValue();
                Check(worker.Dead && !data.Field("withered").GetValue<bool>(),"beast succession");
                break;
            case "Bloodbath":
                data.Field("hands").SetValue(3);
                Finish(EAnomalyWorkType.Instinct);
                Check(!worker.Dead && data.Field("clip").GetValue<string>()=="Reach4","fourth hand");
                data.Method("ResolveSacrifice").GetValue();
                Check(worker.Dead && data.Field("hands").GetValue<int>()==0,"fourth hand reset");
                break;
            case "ForsakenMurderer":
                Finish(EAnomalyWorkType.Instinct,LC_StudyResult.Bad);
                Check(entity.QliphothCountCurrent==0,"murderer bad work");
                break;
            case "CrumblingArmor":
                for (int i=1;i<=5;i++)
                {
                    Finish(EAnomalyWorkType.Repression);
                    Check(State(worker,"Daredevil")?.Severity==Math.Min(i,4),"flame stage "+i);
                }
                room.CurWorkType=EAnomalyWorkType.Attachment;
                entity.Notify_StudyStart(worker);
                Check(!worker.Dead && data.Field("hitAt").GetValue<int>()==Now+84,"flame windup");
                data.Method("ResolveSacrifice").GetValue();
                Check(worker.Dead,"helmet execution");
                break;
            case "ShyLook":
                foreach (var (face,multiplier) in new[]{.5f,1f,1f,1.5f,2f}.Index())
                {
                    data.Field("face").SetValue(face);
                    Check(data.Property("WorkDamageMultiplier").GetValue<float>()==multiplier,"facial damage "+face);
                }
                break;
            case "CherryBlossoms":
                Rescue();
                var lost=SpawnValidationColonist(map,pawn.Position);
                data.Method("Enchant",lost).GetValue();
                data.Method("Enchant",worker).GetValue();
                data.Method("Receive",lost).GetValue();
                Remove(lost);
                data.Method("TickContained").GetValue();
                Check(State(worker,"Captive")==null && !worker.stances.stunner.Stunned &&
                    !data.Property("IsLuring").GetValue<bool>() && !data.Field("fullBloom").GetValue<bool>() &&
                    entity.QliphothCountCurrent==3,"interrupted cherry sacrifice");
                data.Method("Enchant",worker).GetValue();
                data.Method("Receive",worker).GetValue();
                Check(!worker.Dead && !entity.CanBeStudiedNow(out _),"cherry reservation");
                data.Method("ResolveSacrifice").GetValue();
                Check(worker.Dead && data.Field("fullBloom").GetValue<bool>(),"cherry consumption");
                var helper=SpawnValidationColonist(map,pawn.Position);
                data.Method("Finish",helper,LC_StudyResult.Good).GetValue();
                Check(data.Field("effectAt").GetValue<int>()==Now+300,"healing windup");
                data.Method("ResolveEffect").GetValue();
                Check(!data.Field("fullBloom").GetValue<bool>(),"cherry reset");
                Remove(helper);
                break;
        }
    }

    private static void CheckStudySpeed(Pawn worker,Building_AbnormalityContainmentTerminal room,CompPawnStatus stats)
    {
        var job=JobMaker.MakeJob(RimWorld.JobDefOf.Wait,room);
        var driver=new LCAnomalyCore.Jobs.JobDriver_AbnormalityStudyInteract {pawn=worker,job=job};
        var state=Traverse.Create(driver);
        state.Field("intervalTicks").SetValue(220);
        state.Field("durationTicks").SetValue(550);
        driver.ticksLeftThisToil=220*11-110-1;
        state.Method("UpdateStudySpeed",stats).GetValue();
        int n=state.Field("intervalTicks").GetValue<int>();
        int elapsed=state.Field("durationTicks").GetValue<int>();
        Check(n>0 && elapsed/n==2 && elapsed%n==n/2 && driver.ticksLeftThisToil+elapsed+1==n*13,
            $"tempo change lost a box, interval {n} progress {elapsed} left {driver.ticksLeftThisToil}");
    }

    private static void StatusTick(Pawn worker,string id)
    {
        int start=Now;
        try
        {
            while (!worker.IsHashIntervalTick(15)) Find.TickManager.DebugSetTicksGame(Now+1);
            var effect=(HediffWithComps)State(worker,id);
            var comp=effect.comps.Single(c=>c.GetType().Name=="OrchardInfluence");
            var data=Traverse.Create(comp);
            data.Field("due").SetValue(Now);
            data.Field("pulse").SetValue(Now);
            worker.health.HealthTick();
            Check(State(worker,id)==null,"expired "+id+" not removed by health tick");
        }
        finally { Find.TickManager.DebugSetTicksGame(start); }
    }

    private static void CheckInfection(Pawn worker,Pawn nest)
    {
        var influence=nest.GetComp<CompAbnormality>().GetType().Assembly.GetType("LCAbnormalities.Archive.OrchardInfluence");
        Traverse.Create(influence).Method("Infect",worker,nest).GetValue();
        Check(State(worker,"NestCarrier")!=null,"no carrier");
        StatusTick(worker,"NestCarrier");
        Check(State(worker,"NestSick")!=null,"no symptomatic phase");
        StatusTick(worker,"NestSick");
        Check(State(worker,"NestHost")!=null && worker.MentalState?.def.defName=="LC_NestHost" &&
            worker.equipment.Primary==null,"no host AI");
        worker.MentalState.RecoverFromState();
    }

    private static void CheckSolitude(Pawn worker,Pawn unit)
    {
        int before=Now;
        var comp=((HediffWithComps)State(worker,"Solitude")).comps.Single();
        var data=Traverse.Create(comp);
        try
        {
            worker.health.HealthTick();
            Check(worker.stances.stunner.Stunned && worker.GetRoom()!=unit.GetRoom(),"solitude exit");
            int count=0;
            while (!comp.CompShouldRemove && count<6)
            {
                Find.TickManager.DebugSetTicksGame(data.Field("pulse").GetValue<int>());
                while (!worker.IsHashIntervalTick(15)) Find.TickManager.DebugSetTicksGame(Now+1);
                worker.health.HealthTick();
                count++;
            }
            Check(count==5 && comp.CompShouldRemove,"solitude pulses "+count);
        }
        finally { Find.TickManager.DebugSetTicksGame(before); }
    }

    private static void Breach(Building_AbnormalityContainmentTerminal room,Pawn pawn,Pawn worker,string id)
    {
        var map=room.Map;
        var entity=room.HeldAbnormality;
        var data=Traverse.Create(entity);
        var egg=ThingDef.Named(id+"Egg");
        var before=map.listerThings.ThingsOfDef(egg).ToHashSet();
        void Leave()
        {
            entity.QliphothCountCurrent=0;
            Check(!entity.Escaped && room.HeldPawn==pawn && data.Field("changeAt").GetValue<int>()>0,
                "deferred breach "+id);
            data.Field("changeAt").SetValue(Now);
            data.Method("TickContained").GetValue();
            Check(entity.Escaped && pawn.Spawned && !room.Occupied,id+" failed breach");
            Check(data.Method("NextJob").GetValue() is Job job && (job.def!=RimWorld.JobDefOf.Wait || job.expiryInterval>0),
                "invalid breach job "+id);
        }
        Leave();
        if (id=="DimensionalRefraction") Check(entity.SuppressAutoTarget && entity.HideBreachOverlay,"refraction auto-target");
        if (id=="SnowWhiteApple" || id=="Alriune")
        {
            data.Field("changeAt").SetValue(Now);
            data.Method("TickBreached").GetValue();
            Check(data.Field("clip").GetValue<string>()==(id=="SnowWhiteApple"?"Appear":"Finish"),id+" failed warp");
            if (id=="SnowWhiteApple")
            {
                var effects=map.components.Single(c=>c.GetType().Name=="OrchardEffects");
                Check(Traverse.Create(effects).Method("VinesAt",pawn.Position).GetValue<bool>(),"missing vines");
            }
        }
        OrchardCombatValidation.Verify(pawn);
        if (id=="MoonPiano")
        {
            Check(data.Field("returnAt").GetValue<int>()>Now && State(worker,"Sonata")!=null,"missing concert on breach");
            data.Field("returnAt").SetValue(Now);
            data.Method("TickBreached").GetValue();
            Check(room.HeldPawn==pawn && !entity.Escaped && State(worker,"Sonata")==null &&
                worker.GetComp<CompPawnStatus>().GetStudyStatus(EPawnStatus.Temperance)==62 &&
                worker.health.summaryHealth.SummaryHealthPercent<1,"concert did not end");
            Leave();
        }
        var bow=ThingDef.Named("EgoWeapon_Firebird");
        var weapons=map.listerThings.ThingsOfDef(bow).ToHashSet();
        if (id=="Firebird")
        {
            data.Field("returnAt").SetValue(Now);
            data.Method("TickBreached").GetValue();
            Check(data.Property("IsReturning").GetValue<bool>() && entity.SuppressAutoTarget,"Firebird still fighting");
            data.Field("until").SetValue(Now);
            data.Field("returnAt").SetValue(Now-601);
            data.Method("TickBreached").GetValue();
            Check(room.HeldPawn==pawn && !entity.Escaped && entity.QliphothCountCurrent==3 &&
                map.listerThings.ThingsOfDef(bow).Count==weapons.Count,"Firebird voluntary return");
            Leave();
        }
        pawn.Kill(new DamageInfo(RimWorld.DamageDefOf.Blunt,1000,instigator:worker));
        var fx=map.listerThings.ThingsOfDef(ThingDef.Named("Dying"+id)).OfType<LC_FX_Standard>().Single();
        fx.Complete();
        if (id is "Firebird" or "MoonPiano")
        {
            Check(room.HeldPawn?.def==pawn.def && room.HeldPawn!=pawn && !room.HeldAbnormality.Escaped &&
                !map.listerThings.ThingsOfDef(egg).Except(before).Any(),"recovery without duplicate egg "+id);
            if (id=="Firebird")
            {
                Check(map.listerThings.ThingsOfDef(bow).Count==weapons.Count+1,"Firebird suppression reward");
                var bird=room.HeldPawn;
                var comp=bird.GetComp<CompEgoExtractable>();
                room.HeldAbnormality.HoldingPlaformTargetComp.Escape();
                int start=Now;
                try
                {
                    for (int i=0;i<4;i++)
                    {
                        Find.TickManager.DebugSetTicksGame(start+i*GenDate.TicksPerDay);
                        Check(comp.TryGrantSuppressionWeapon(map,bird.Position)==(i is 1 or 2),"suppression cap day "+i);
                    }
                }
                finally { Find.TickManager.DebugSetTicksGame(start); }
                Check(comp.CurAmountWeapon==3,"suppression cap");
                Remove(bird);
                foreach (var gift in map.listerThings.ThingsOfDef(bow).Except(weapons).ToArray()) gift.Destroy();
            }
        }
        else map.listerThings.ThingsOfDef(egg).Except(before).Single().Destroy();
    }

    internal static void Checkpoint(Map map,bool load)
    {
        if (!load)
        {
            var actor=SpawnValidationColonist(map,map.Center);
            actor.equipment.DestroyAllEquipment();
            var gear=(ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_ForsakenMurderer"));
            actor.equipment.AddEquipment(gear);
            Swing(actor,gear,"ForsakenMurderer",true);
            var room=Capture(map,"LittlePrince");
            var visitor=SpawnValidationColonist(map,room.Position);
            var state=Traverse.Create(room.HeldAbnormality);
            state.Field("sequence").SetValue(2);
            state.Method("Enchant",visitor).GetValue();
            room.HeldAbnormality.GetPlatformGizmos().OfType<Command_Action>().Last().action();
            var effects=map.components.Single(c=>c.GetType().Name=="OrchardEffects");
            Traverse.Create(effects).Method("GrowVines",room.HeldPawn).GetValue();
            return;
        }
        var swing=map.mapPawns.FreeColonistsSpawned.Single(p=>ValidationComponent.IsSaved(p,"orchardSwing/ForsakenMurderer"));
        FinishSwing(swing,"ForsakenMurderer");
        Remove(swing);
        var unit=map.mapPawns.AllPawnsSpawned.Single(p=>p.def.defName=="LittlePrince");
        var data=Traverse.Create(unit.GetComp<CompAbnormality>());
        Check(data.Field("sequence").GetValue<int>()==2,"lost work sequence");
        var worker=data.Field("seen").GetValue<List<Pawn>>().Single();
        var component=map.components.Single(c=>c.GetType().Name=="OrchardEffects");
        Check(Traverse.Create(component).Method("VinesAt",unit.Position).GetValue<bool>(),"lost vine coverage");
        var lure=unit.GetComp<CompAbnormality>().GetPlatformGizmos().OfType<Command_Action>().Last();
        lure.action();
        Check(State(worker,"Captive")!=null,"early release after load");
        lure.action();
        Check(State(worker,"Captive")==null && !data.Property("IsLuring").GetValue<bool>(),"lost rescue count");
        Log.Message("[LC17] Orchard checkpoint passed: melee windup, contact, cooldown and disarm, room, work sequence, spreading vines, captive reference, partial rescue.");
    }
}
