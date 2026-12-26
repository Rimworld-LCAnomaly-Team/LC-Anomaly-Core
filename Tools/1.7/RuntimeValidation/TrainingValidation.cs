using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;
using Verse.AI;
using Terminal = LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal;

namespace LC17Validation;

internal static class TrainingValidation
{
    private const string Job = "LC_AbnormalityStudyInteract";
    private static ThingDef Egg => ThingDef.Named("TrainingRabbitEgg");

    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException("[LC17 Training] " + message);
    }

    private static Command_Action Claim(Building well) => well.GetGizmos().OfType<Command_Action>()
        .SingleOrDefault(c => c.defaultLabel == "LC_Training_Label".Translate().ToString());

    internal static void Start(Map map, Terminal room, Building well, Pawn worker)
    {
        var draw = MapComponent_LCExtraction.GetFor(map);
        Check(!ExtractUtil.IsEligibleForExtraction(Egg) &&
              !ExtractUtil.Get_AnomlayLvl2DefList_Ritual("TETH").Contains(Egg), "training in ordinary draw");
        Check(draw.TryBeginExtraction(LCExtractionTier.Standard, out var error), error);
        var pending = draw.PendingCandidates.ToArray();
        var claim = Claim(well);
        Check(claim is { Disabled: false }, "missing issue command");
        claim.action();
        claim.action();
        Check(Claim(well) == null && draw.PendingCandidates.SequenceEqual(pending) &&
              draw.IsFreeCharterAvailable && draw.CooldownTicksRemaining == 0, "claim changed the normal draw");
        var egg = map.listerThings.ThingsOfDef(Egg).Single();
        Check(room.CanAcceptCapture(egg, out error), error);
        egg.TryGetComp<CompAbnormalityHoldingPlatformTarget>().targetHolder = room;
        StarterValidation.RunJob(worker, egg, "TakeAbnormalityToHoldingPlatform");
        Pawn rabbit = room.HeldPawn;
        var abn = room.HeldAbnormality;
        Check(rabbit?.def.defName == "TrainingRabbit" && abn.QliphothCountCurrent == 1, "training capture");
        var study = abn.StudiableComp;
        Check(study.TicksTilNextStudy <= 0 && study.Props.ticksPerBox == 86, "first work or interval");
        study.SetStudyEnabled(true);
        room.CurWorkType = EAnomalyWorkType.Repression;
        var giver = (WorkGiver_Scanner)DefDatabase<WorkGiverDef>.GetNamed(Job).Worker;
        var stop = giver.JobOnThing(worker, room, true);
        stop.playerForced = true;
        worker.jobs.StartJob(stop, JobCondition.InterruptForced);
        for (int t = 0; t < 1800 && !room.IsStudySessionActive; t++) Find.TickManager.DoSingleTick();
        Check(room.IsStudySessionActive && worker.CurJob == stop, "interruption fixture");
        worker.jobs.EndCurrentJob(JobCondition.InterruptForced);
        Find.TickManager.DoSingleTick();
        Check(room.HeldPawn == rabbit && abn.QliphothCountCurrent == 1, "interrupted work released rabbit");
        room.CurWorkType = EAnomalyWorkType.Attachment;
        for (int j = 0; j < 12 && (abn.StudyUnlocksComp.Progress < 4 ||
             !map.listerThings.ThingsOfDef(ThingDef.Named("Accessory_TrainingRabbit")).Any()); j++)
        {
            study.lastStudiedTick -= Math.Max(0, study.TicksTilNextStudy);
            int pe = abn.PeBoxComp.CurAmountIndiPebox;
            StarterValidation.RunJob(worker, room, Job);
            Check(room.HeldPawn == rabbit && abn.QliphothCountCurrent == 1 &&
                abn.PeBoxComp.CurAmountIndiPebox >= pe + 10, "attachment failed to award ten boxes");
        }
        Check(abn.StudyUnlocksComp.Progress == 4 &&
            map.listerThings.ThingsOfDef(ThingDef.Named("Accessory_TrainingRabbit")).Any(), "observation / gift");
        var extract = rabbit.GetComp<CompEgoExtractable>();
        int before = abn.PeBoxComp.CurAmountIndiPebox;
        foreach (var part in new[] {"Weapon", "Armor"})
        {
            var command = extract.CompGetGizmosExtra().OfType<Command_Action>()
                .Single(c => c.defaultLabel == ("ExtractEGO" + part + "CommandText").Translate().ToString());
            Check(!command.Disabled, "locked " + part);
            command.action();
        }
        Check(abn.PeBoxComp.CurAmountIndiPebox == before - 2 && extract.CurAmountWeapon == 1 &&
            extract.CurAmountArmor == 1, "wrong training equipment charge");
        room.CurWorkType = EAnomalyWorkType.Repression;
        study.lastStudiedTick -= Math.Max(0, study.TicksTilNextStudy);
        StarterValidation.RunJob(worker, room, Job);
        for (int i = 0; i < 12 && !abn.Escaped; i++) Find.TickManager.DoSingleTick();
        Check(abn.Escaped && !room.Occupied && rabbit.Spawned, "repression did not release dummy");
        GameplayValidation.FinishPendingPaths(map);
        ValidationComponent.Remember(rabbit,"trainingExit");
        Log.Message("[LC17 Training] PASS supply, hauling, cancelled repression, attachment, gift, gear, breach.");
    }

    internal static void Reload(Map map)
    {
        var well = map.listerBuildings.AllBuildingsColonistOfClass<Building_ExtractionWell>().Single();
        var room = map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().Single();
        var door = map.listerBuildings.AllBuildingsColonistOfClass<Building_LCContainmentDoor>().Single();
        Check(Claim(well) == null && MapComponent_LCExtraction.GetFor(map).IsFreeCharterAvailable, "lost claim receipt");
        var rabbit = map.listerThings.ThingsOfDef(ThingDef.Named("TrainingRabbit")).OfType<Pawn>().Single();
        Check(ValidationComponent.IsSaved(rabbit,"trainingExit"), "dummy changed during load");
        var exit = door.Position + IntVec3.South;
        for (int t = 0; t < 1500 && rabbit.Position != exit; t++) Find.TickManager.DoSingleTick();
        Check(rabbit.Position == exit, $"expected {exit}, at {rabbit.Position}, job={rabbit.CurJob}");
        for (int t = 0; t < 300; t++)
        {
            Find.TickManager.DoSingleTick();
            Check(rabbit.Position == exit && rabbit.CurJobDef != JobDefOf.AttackMelee, "dummy moved or attacked");
        }
        rabbit.TakeDamage(new DamageInfo(DamageDefOf.Cut, 10000f, 10f, hitPart: rabbit.RaceProps.body.corePart));
        var effects = map.listerThings.ThingsOfDef(ThingDef.Named("DyingTrainingRabbit"));
        Check(rabbit.Dead && effects.Count == 1, "missing flip");
        for (int t = 0; t < 61; t++) Find.TickManager.DoSingleTick();
        Check(effects.Count == 0 && room.TryCaptureThing(map.listerThings.ThingsOfDef(Egg).Single()) &&
            room.HeldAbnormality.QliphothCountCurrent == 1, "suppression or recontainment");
        GameplayValidation.FinishPendingPaths(map);
        Log.Message("[LC17 Training] PASS persisted exit, stationary 300 ticks, no retaliation, flip, egg and recapture.");
    }
}
