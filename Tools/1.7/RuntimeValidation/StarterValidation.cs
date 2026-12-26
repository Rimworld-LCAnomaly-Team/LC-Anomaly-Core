using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;
using Verse.AI;
using EGO_TYPE = LCAnomalyCore.Defs.EGO_TYPE;
using Terminal = LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal;

namespace LC17Validation;

// 建筑、电源和两项前置科技属于测试场景。实跑搬运与每份工作，仅压缩两次工作间的等待。
internal static class StarterValidation
{
    private static readonly string[] Projects = { "LC_EntityContainment", "ExtractAbnormalityRiturals" };

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("[LC17 Starter] " + reason);
    }

    internal static void Run(Map map, bool loading, bool training = false)
    {
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Prefs.DevMode = false;
        DebugSettings.godMode = false;
        Check(!ModsConfig.AnomalyActive && !Prefs.DevMode && !DebugSettings.godMode, "expected BaseGame without cheats");
        if (!loading) Start(map, training);
        if (training)
        {
            if (loading) TrainingValidation.Reload(map);
            return;
        }
        Verify(map, loading);
        if (loading)
        {
            EmergencyWork(map);
            ReturnEgg(map);
        }
    }

    private static void Start(Map map, bool training)
    {
        foreach (string name in Projects)
            Find.ResearchManager.FinishProject(DefDatabase<ResearchProjectDef>.GetNamed(name), false, null, false);
        var room = GameplayValidation.SpawnTestContainmentTerminal(map);
        var door = map.listerBuildings.AllBuildingsColonistOfClass<Building_LCContainmentDoor>().Single();
        var entrance = door.Position + IntVec3.South;
        var well = Build(map, "LC_ExtractionWell", entrance);
        var core = (Building_DepartmentCore)Build(map, "LC_DepartmentCore_ControlTeam", entrance);
        core.CompRefuelable.Refuel(core.CompRefuelable.Props.fuelCapacity);
        map.powerNetManager.UpdatePowerNetsAndConnections_First();
        var draw = MapComponent_LCExtraction.GetFor(map);
        for (int i = 0; i < 600 && (!core.CompPower.PowerOn || draw.FindOperationalTerminal() != well); i++)
            Find.TickManager.DoSingleTick();
        Check(core.CompPower.PowerOn && draw.FindOperationalTerminal() == well, "power-up failed");
        GameplayValidation.FinishPendingPaths(map);
        Check(room.IsRoomValidForContainment(out string reason), "room: " + reason);
        Pawn worker;
        Rand.PushState(0x4c4317);
        try
        {
            // 选择能承担研究工作的普通殖民者，保留原版生成的背景、智识和初始四德。
            worker = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, allowAddictions: false,
                validatorPreGear: p => p.skills?.GetSkill(SkillDefOf.Intellectual) is { TotallyDisabled: false, Level: >= 8 and <= 12 }
                    && !p.WorkTypeIsDisabled(WorkTypeDefOf.Hauling) && !p.WorkTypeIsDisabled(DefDatabase<WorkTypeDef>.GetNamed("AbnormalityStudy"))));
            GenSpawn.Spawn(worker, entrance, map);
        }
        finally { Rand.PopState(); }
        var status = worker.GetComp<CompPawnStatus>();
        core.CompDepartmentCore.TryAssignPawn(worker);
        Check(status.Enabled && status.AssignedCore == core, "assignment failed");
        worker.workSettings.EnableAndInitialize();
        worker.workSettings.SetPriority(DefDatabase<WorkTypeDef>.GetNamed("AbnormalityStudy"), 1);
        int start = Find.TickManager.TicksGame;
        Check(draw.IsFreeForTier(LCExtractionTier.Standard) && draw.TotalExtractions == 0, "missing charter");
        if (training)
        {
            TrainingValidation.Start(map, room, well, worker);
            return;
        }
        int seed = OneSinSeed(map);
        Rand.PushState(seed);
        try { Check(draw.TryBeginExtraction(LCExtractionTier.Standard, out reason), "first draw: " + reason); }
        finally { Rand.PopState(); }
        Check(draw.PendingCandidates.Count == 3, "expected three candidates");
        var choice = draw.PendingCandidates[0];
        var entry = AbnormalityUtility.ResolveCodexEntry(choice);
        Check(choice.defName == "OneSinEgg" && entry?.ResolvedEntryKind == LCAnomalyCore.Defs.CodexEntryKind.Abnormality
            && entry.category.defName == "ZAYIN", "first slot was not a ZAYIN work target");
        draw.SelectedIndex = 0;
        Check(draw.TryConfirmExtraction(well, out Thing egg, out reason) && egg.Spawned && egg.def == choice,
            "delivery: " + reason);
        Log.Message($"[LC17 Starter] dev={Prefs.DevMode} god={DebugSettings.godMode} fixture=research+facility+power seed={seed} free={choice.defName} defaultStats={Stats(status)} intellectual={worker.skills.GetSkill(SkillDefOf.Intellectual).Level} researchSpeed={worker.GetStatValue(StatDefOf.ResearchSpeed):F2} worker={worker.Position} egg={egg.Position} terminal={room.Position} entrance={entrance}");
        Check(room.CanAcceptCapture(egg, out reason), "capture: " + reason);
        egg.TryGetComp<CompAbnormalityHoldingPlatformTarget>().targetHolder = room;
        RunJob(worker, egg, "TakeAbnormalityToHoldingPlatform");
        Check(egg.Destroyed && room.HeldPawn?.Spawned == true && !room.IsHoldingTool, "carry did not fill the room");
        int captureTicks = Find.TickManager.TicksGame - start;
        var abn = room.HeldAbnormality;
        var study = abn.StudiableComp;
        int firstWait = Math.Max(0, study.TicksTilNextStudy);
        Log.Message($"[LC17 Starter] firstWait={firstWait} frequency={study.Props.frequencyTicks}");
        Check(firstWait == 0, "new colony starter should not wait before its first job");
        var ego = room.HeldPawn.GetComp<CompEgoExtractable>();
        Check(ego != null && abn.PeBoxComp.CurAmountIndiPebox == 0 && abn.StudyUnlocksComp.Progress == 0,
            "expected an unstudied target with no PE and an E.G.O reward");
        int cost = ego.GetExtractPeBoxCost(EGO_TYPE.Armor);
        int jobs = 0, skipped = 0;
        study.SetStudyEnabled(true);
        while (abn.StudyUnlocksComp.Progress < ego.Props.ArmorUnlockLevel || abn.PeBoxComp.CurAmountIndiPebox < cost)
        {
            Check(++jobs <= 30, "no affordable E.G.O after 30 jobs");
            int wait = Math.Max(0, study.TicksTilNextStudy);
            // 熔毁期间终端允许立即开展工作，不能把这段时间计为跳过的冷却。
            bool meltdown = room.IsInMeltdown;
            if (meltdown)
            {
                Check(study.CurrentlyStudiable(), "meltdown blocked emergency work");
                wait = 0;
            }
            else if (wait > 0)
            {
                Check(!study.CurrentlyStudiable(), "cooldown did not block work");
                study.lastStudiedTick -= wait;
                skipped += wait;
            }
            room.CurWorkType = EAnomalyWorkType.Attachment;
            int before = Find.TickManager.TicksGame;
            RunJob(worker, room, "LC_AbnormalityStudyInteract");
            Check(room.HeldAbnormality == abn && room.LastStudyResult.HasValue && study.lastStudiedTick > before,
                "work failed to settle");
            Log.Message($"[LC17 Starter] job={jobs} type={room.CurWorkType} result={room.LastStudyResult} ticks={Find.TickManager.TicksGame-before} meltdown={meltdown} skippedCooldown={wait} study={study.studyPoints:F2} level={abn.StudyUnlocksComp.Progress} pe={abn.PeBoxComp.CurAmountIndiPebox}");
        }
        int earned = abn.PeBoxComp.CurAmountIndiPebox;
        var command = ego.CompGetGizmosExtra().OfType<Command_Action>()
            .Single(c => c.defaultLabel == "ExtractEGOArmorCommandText".Translate().ToString());
        Check(!command.Disabled && cost > 0, "E.G.O command unavailable");
        command.action();
        int balance = abn.PeBoxComp.CurAmountIndiPebox;
        Check(balance == earned - cost, "wrong PE balance after extraction");
        int elapsed = Find.TickManager.TicksGame - start;
        GameplayValidation.FinishPendingPaths(map);
        // 压缩等待不会推进日期，因此同日集中工作可能触发额外熔毁。另列无熔毁时的常规间隔。
        Log.Message($"[LC17 Starter] firstEgo={ego.Props.armorExtracted.defName} captureTicks={captureTicks} jobs={jobs} simulatedTicks={elapsed} skippedCooldownTicks={skipped} cooldownTicksWithoutMeltdowns={(jobs-1)*study.Props.frequencyTicks} earned={earned} cost={cost} balance={balance} finalStats={Stats(status)}");
    }

    // 只对独立组件预演免费的标准提取。实际地图的唯一一轮完全按游戏原有逻辑抽取和结算。
    private static int OneSinSeed(Map map)
    {
        for (int seed = 1; seed <= 100; seed++)
        {
            Rand.PushState(seed);
            try
            {
                var preview = new MapComponent_LCExtraction(map);
                Check(preview.TryBeginExtraction(LCExtractionTier.Standard, out string reason), reason);
                if (preview.PendingCandidates[0].defName == "OneSinEgg") return seed;
            }
            finally { Rand.PopState(); }
        }
        throw new InvalidOperationException("One Sin never appeared as a free starter");
    }

    private static void EmergencyWork(Map map)
    {
        var room = map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().Single();
        var worker = map.listerBuildings.AllBuildingsColonistOfClass<Building_DepartmentCore>()
            .Single().CompDepartmentCore.AssignedPawnsForReading.Single();
        var study = room.HeldAbnormality.StudiableComp;
        var giver = (WorkGiver_Scanner)DefDatabase<WorkGiverDef>.GetNamed("LC_AbnormalityStudyInteract").Worker;
        void Resolve()
        {
            int start = Find.TickManager.TicksGame;
            float points = study.studyPoints;
            int cooldown = study.TicksTilNextStudy;
            Check(cooldown > 0 && room.IsInMeltdown && study.CurrentlyStudiable(), "emergency work not available");
            RunJob(worker, room, "LC_AbnormalityStudyInteract");
            Check(study.lastStudiedTick > start && study.studyPoints > points && room.LastStudyResult.HasValue,
                "meltdown cleared without a completed emergency work session");
            Log.Message($"[LC17 Starter] emergency work oldCooldown={cooldown} ticks={Find.TickManager.TicksGame-start} newCooldown={study.TicksTilNextStudy}");
        }
        // 第六次工作也可能刚好是解锁装备的那次，先处理随存档恢复的熔毁。
        if (room.IsInMeltdown) Resolve();
        Check(study.TicksTilNextStudy > 0 && !study.CurrentlyStudiable() && !giver.HasJobOnThing(worker, room, true),
            "expected the original cooldown to block assignments");
        Check(room.TriggerMeltdown(3600), "could not trigger the drill");
        Resolve();
        if (room.IsInMeltdown) Resolve();
        Check(!room.IsInMeltdown && study.TicksTilNextStudy > 0 && !study.CurrentlyStudiable()
            && !giver.HasJobOnThing(worker, room, true), "work allowed immediately after emergency");
        Log.Message("[LC17 Starter] MELTDOWN PASS; cooldown restored");
    }

    // 额外房间与致命伤害为测试输入。出逃、死亡特效、延时返匣和重新收容走正式逻辑。
    private static void ReturnEgg(Map map)
    {
        var room = GameplayValidation.SpawnTestContainmentTerminal(map);
        var eggDef = DefDatabase<ThingDef>.GetNamed("FragmentOfTheUniverseEgg");
        var fxDef = DefDatabase<ThingDef>.GetNamed("DyingFragmentOfTheUniverse");
        var previous = map.listerThings.ThingsOfDef(eggDef).ToHashSet();
        Check(room.TryCaptureThing(ThingMaker.MakeThing(eggDef)), "could not set up TETH room");
        var pawn = room.HeldPawn;
        room.HeldAbnormality.HoldingPlaformTargetComp.Escape();
        Check(room.HeldPawn == null && pawn.Spawned && pawn.GetComp<CompAbnormality>().Escaped, "TETH breach failed");
        pawn.TakeDamage(new DamageInfo(DamageDefOf.Cut, 10000f, 10f, hitPart: pawn.RaceProps.body.corePart));
        Check(pawn.Dead && map.listerThings.ThingsOfDef(fxDef).Count == 1, "missing suppression effect");
        int start = Find.TickManager.TicksGame;
        for (int t = 0; t < 120 && map.listerThings.ThingsOfDef(fxDef).Count > 0; t++)
            Find.TickManager.DoSingleTick();
        var egg = map.listerThings.ThingsOfDef(eggDef).Except(previous).Single();
        Check(!map.listerThings.ThingsOfDef(fxDef).Any() && egg.Spawned && room.TryCaptureThing(egg)
            && room.HeldPawn?.def == pawn.def && room.HeldPawn != pawn, "could not recontain returned TETH egg");
        Check(room.HeldAbnormality.StudiableComp.TicksTilNextStudy > 0, "returned TETH egg bypassed its cooldown");
        GameplayValidation.FinishPendingPaths(map);
        Log.Message($"[LC17 Starter] EGG RETURN PASS; target={pawn.def.defName} lethalDamage=fixture ticks={Find.TickManager.TicksGame-start}");
    }

    private static string Stats(CompPawnStatus status) => string.Join("/", new[] { EPawnStatus.Fortitude,
        EPawnStatus.Prudence, EPawnStatus.Temperance, EPawnStatus.Justice }.Select(v => status.GetPawnStatusLevel(v).Status));

    private static Building Build(Map map, string name, IntVec3 entrance)
    {
        // 保留门外通道，避免按全图格序把井放到地图另一端。
        var pos = GenRadial.RadialCellsAround(entrance, 45f, false).First(c =>
            c.DistanceToSquared(entrance) >= 25 && CellRect.CenteredOn(c, 2).Cells.All(p =>
                p.InBounds(map) && !p.Fogged(map) && p.Standable(map) && p.GetRegion(map) != null
                && p.GetFirstBuilding(map) == null && p.GetFirstPawn(map) == null));
        Building Spawn(string def, IntVec3 cell)
        {
            var building = (Building)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(def));
            building.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(building, cell, map, Rot4.North);
            return building;
        }
        var result = Spawn(name, pos);
        foreach (int dz in new[] { -1, 1 }) Spawn("VanometricPowerCell", pos + new IntVec3(2, 0, dz));
        return result;
    }

    internal static void RunJob(Pawn worker, Thing target, string giverName)
    {
        var giver = (WorkGiver_Scanner)DefDatabase<WorkGiverDef>.GetNamed(giverName).Worker;
        Check(!giver.ShouldSkip(worker, true) && giver.HasJobOnThing(worker, target, true),
            $"{giverName} rejected; worker={worker.Position} target={target.Position} current={worker.CurJob}");
        var job = giver.JobOnThing(worker, target, true);
        job.playerForced = true;
        int id = job.loadID;
        bool Active() => worker.CurJob == job && worker.CurJob.loadID == id;
        string Diagnostic() => $"job={worker.CurJob?.def.defName}/{worker.CurJob?.loadID} expected={id} toil={worker.jobs.curDriver?.CurToilIndex} worker={worker.Position} destination={worker.pather.Destination} moving={worker.pather.Moving} lastMove={worker.pather.LastMovedTick} carried={worker.carryTracker.CarriedThing?.def.defName} down={worker.Downed} dead={worker.Dead}";
        worker.jobs.StartJob(job, JobCondition.InterruptForced);
        Check(Active(), giverName + " did not start: " + Diagnostic());
        for (int t = 1; t <= 20000 && Active(); t++)
        {
            Find.TickManager.DoSingleTick();
            if ((t == 500 && worker.pather.Moving) || t % 5000 == 0) Log.Message($"[LC17 Starter] t={t} " + Diagnostic());
        }
        Check(!Active() && !worker.Dead && !worker.Downed, giverName + " timed out or worker incapacitated: " + Diagnostic());
    }

    private static void Verify(Map map, bool loading)
    {
        var room = map.listerBuildings.AllBuildingsColonistOfClass<Terminal>().Single();
        var core = map.listerBuildings.AllBuildingsColonistOfClass<Building_DepartmentCore>().Single();
        var worker = core.CompDepartmentCore.AssignedPawnsForReading.Single();
        var status = worker.GetComp<CompPawnStatus>();
        var draw = MapComponent_LCExtraction.GetFor(map);
        Check(status.Enabled && status.AssignedCore == core && worker.Spawned, "employee record mismatch");
        Check(Projects.All(n => DefDatabase<ResearchProjectDef>.GetNamed(n).IsFinished), "research missing");
        Check(draw.TotalExtractions == 1 && !draw.HasPendingDraw && !draw.IsFreeCharterAvailable, "charter mismatch");
        Check(room.IsRoomValidForContainment(out _) && room.HeldPawn?.Spawned == true
            && room.HeldAbnormality.HoldingPlaformTargetComp.BoundTerminal == room, "occupant mismatch");
        var abn = room.HeldAbnormality;
        var ego = room.HeldPawn.GetComp<CompEgoExtractable>();
        var armor = map.listerThings.ThingsOfDef(ego.Props.armorExtracted).Single();
        int progress = abn.StudyUnlocksComp.Progress;
        int pe = abn.PeBoxComp.CurAmountIndiPebox;
        Check(armor.Spawned && ego.CurAmountArmor == 1 && ego.CurAmountWeapon == 0
            && progress >= ego.Props.ArmorUnlockLevel, "E.G.O or observation mismatch");
        void Track(Thing obj, string key)
        {
            if (loading) Check(ValidationComponent.IsSaved(obj, key), "reload mismatch: " + key);
            else ValidationComponent.Remember(obj, key);
        }
        Track(core, "core");
        Track(worker, "worker/" + Stats(status));
        Track(room, "room");
        Track(room.HeldPawn, $"held/{progress}/{pe}/{abn.StudiableComp.lastStudiedTick}");
        Track(armor, "gear/" + armor.def.defName);
        Log.Message($"[LC17 Starter] PASS mode={(loading ? "load" : "new")} held={room.HeldPawn.def.defName} level={progress} pe={pe} gear={armor.def.defName} department={core.def.defName} stats={Stats(status)}");
    }
}
