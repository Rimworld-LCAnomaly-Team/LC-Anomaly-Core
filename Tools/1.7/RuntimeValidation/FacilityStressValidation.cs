using System.Diagnostics;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;
using Verse.AI;
using RoomTerminal = LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal;
using EggDef = LCAnomalyCore.Defs.ThingDef_AbnormalityEgg;

namespace LC17Validation;

// Isolated BaseGame + Harmony + Core + Abnormalities scenario, run once before saving and once after loading.
internal static class FacilityStressValidation
{
    private const int EmployeeCount = 12;
    // Plague Doctor and WhiteNight have separate eggs but share a single place
    // in a working facility. Check every Def, then test one phase at a time.
    private const int StandardCount = 64;
    private static readonly bool Revealed = Environment.GetEnvironmentVariable("LC17_STRESS_WHITENIGHT") == "1";
    private const int ToolCount = 17;
    private const int ExpectedCount = StandardCount + ToolCount;
    // The original five are kept as a comparison group. Run each group on its own isolated map.
    private static readonly string[] Breaches = Environment.GetEnvironmentVariable("LC17_STRESS_ORCHARD") == "1"
        ? ["SnowWhiteApple", "Alriune", "Firebird", "CloudedMonk", "ForsakenMurderer"]
        : ["FuneralOfDeadButterflies", "ScarecrowSearchingForWisdom", "AllAroundHelper",
           "FragmentOfTheUniverse", "Schadenfreude"];

    private static int Ticks(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out int ticks) ? Math.Clamp(ticks, 60, 600000) : fallback;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("LC facility stress: " + message);
    }

    public static void Run(Map map, bool loading)
    {
        Require(!ModsConfig.AnomalyActive, "expected no Anomaly DLC");
        int ticks = Ticks("LC17_STRESS_TICKS", 600);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        Log.Message($"[LC17 Stress] mode={(loading ? "load" : "new")} sampleTicks={ticks} map={map.Size} " +
            $"tick={Find.TickManager.TicksGame} runtime={Environment.Version} ui=false");
        var allEggs = DefDatabase<EggDef>.AllDefsListForReading;
        Require(allEggs.Count == ExpectedCount + 1, $"expected {ExpectedCount + 1} egg defs, found {allEggs.Count}");
        string phase = Revealed ? "WhiteNight" : "PlagueDoctor";
        string excluded = Revealed ? "PlagueDoctorEgg" : "WhiteNightEgg";
        var eggs = allEggs.Where(d => d.defName != excluded).OrderBy(d => d.defName, StringComparer.Ordinal).ToArray();
        Require(eggs.Length == ExpectedCount && eggs.Any(d => d.defName == phase + "Egg"), "missing advent phase egg");
        Log.Message($"[LC17 Stress] {allEggs.Count} egg definitions, {eggs.Length} rooms, phase={phase}");
        Log.Message("[LC17 Stress] planned breaches: " + string.Join(", ", Breaches));
        if (!loading)
        {
            Measure(map, "baseline", ticks);
            var cores = MakeDepartments(map);
            var rooms = eggs.Select(_ => GameplayValidation.SpawnTestContainmentTerminal(map)).ToArray();
            var employees = MakeEmployees(map, cores);
            // Normally MapUpdate drains the power grid's pending connection queue between frames.
            // This suite drives DoSingleTick in one frame, so connect first and wait for normal power-up.
            map.powerNetManager.UpdatePowerNetsAndConnections_First();
            // Nearby cores may auto-connect to the same pair of cells before their own pair is registered.
            // Give each one a dedicated 2 kW circuit via the vanilla reconnect API.
            foreach (var core in cores)
            {
                var source = (core.Position + new IntVec3(2, 0, -1)).GetFirstBuilding(map).GetComp<CompPower>();
                if (core.CompPower.PowerNet == source.PowerNet) continue;
                PowerConnectionMaker.DisconnectFromPowerNet(core.CompPower);
                core.CompPower.ConnectToTransmitter(source);
            }
            for (int t = 0; t < 600 && cores.Any(c => !c.CompPower.PowerOn); ++t)
                Find.TickManager.DoSingleTick();
            CheckPower(cores);
            Measure(map, "empty_rooms", ticks);
            for (int i = 0; i < rooms.Length; ++i)
            {
                Require(rooms[i].TryCaptureThing(ThingMaker.MakeThing(eggs[i]))
                    && rooms[i].HeldPawn != null, "capture failed for " + eggs[i].defName);
            }
            Measure(map, "full_idle", ticks);
            CheckFacility(map, rooms, cores);
            CollectionValidation.CheckWork(rooms, employees[0], afterLoad: false);
            StartWork(map, rooms, employees);
            // Keep the save inside the first work orders, independently of the requested soak duration.
            Measure(map, "concurrent_work", Math.Min(600, ticks));
            CheckFacility(map, rooms, cores);
            Require(rooms.Count(t => t.IsStudySessionActive) >= 2, "no concurrent work at save");
            return;
        }

        // ActiveStudier and the work lock are rebuilt by the resumed job, not serialized on the terminal.
        for (int i = 0; i < 10; ++i) Find.TickManager.DoSingleTick();
        var loaded = map.listerBuildings.AllBuildingsColonistOfClass<RoomTerminal>().ToArray();
        var departments = map.listerBuildings.AllBuildingsColonistOfClass<Building_DepartmentCore>().ToArray();
        CheckFacility(map, loaded, departments);
        CollectionValidation.CheckWork(loaded, null, afterLoad: true);
        Require(loaded.Count(t => t.IsStudySessionActive && t.ActiveStudier?.CurJob?.def ==
            LCAnomalyCore.Defs.JobDefOf.LC_AbnormalityStudyInteract) >= 2, "study sessions did not resume");
        Measure(map, "reloaded_work", Math.Min(300, ticks));
        foreach (string name in Breaches)
        {
            var room = loaded.Single(r => r.HeldPawn?.def.defName == name);
            var pawn = room.HeldPawn;
            pawn.GetComp<CompAbnormalityHoldingPlatformTarget>().Escape();
            Require(room.HeldPawn == null && pawn.Spawned && pawn.GetComp<CompAbnormality>().Escaped, "breach failed for " + name);
        }
        Measure(map, "five_breaches", ticks);
        if (int.TryParse(Environment.GetEnvironmentVariable("LC17_STRESS_BREACH_LIVE_TICKS"), out int liveTicks)
            && liveTicks > 0) return;
        int soakTicks = Ticks("LC17_STRESS_SOAK_TICKS", 3600);
        Measure(map, "soak", soakTicks);
    }

    private static Building_DepartmentCore[] MakeDepartments(Map map)
    {
        var types = Enum.GetValues<EDepartmentType>().Where(d => d != EDepartmentType.Null).ToArray();
        var generator = DefDatabase<ThingDef>.GetNamed("VanometricPowerCell");
        var cores = new List<Building_DepartmentCore>();
        foreach (var department in types)
        {
            var def = DefDatabase<ThingDef>.GetNamed("LC_DepartmentCore_" + department);
            var cell = GameplayValidation.FindSafeBuildingCell(map);
            var core = (Building_DepartmentCore)ThingMaker.MakeThing(def);
            core.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(core, cell, map);
            core.CompRefuelable.Refuel(core.CompRefuelable.Props.fuelCapacity);
            // Two connected 1x2 cells cover the core's 1 kW plus any nearby containment doors.
            foreach (int dz in new[] { -1, 1 })
            {
                var power = (Building)ThingMaker.MakeThing(generator);
                power.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(power, cell + new IntVec3(2, 0, dz), map, Rot4.North);
            }
            cores.Add(core);
        }
        return cores.ToArray();
    }

    private static Pawn[] MakeEmployees(Map map, Building_DepartmentCore[] cores)
    {
        var employees = new Pawn[EmployeeCount];
        for (int i = 0; i < employees.Length; i++)
        {
            Pawn pawn = GameplayValidation.SpawnValidationColonist(map, map.Center);
            var stats = pawn.GetComp<CompPawnStatus>();
            foreach (var virtue in new[] { EPawnStatus.Fortitude, EPawnStatus.Prudence, EPawnStatus.Temperance, EPawnStatus.Justice })
                stats.GetPawnStatusLevel(virtue).Status = 100;
            cores[i % cores.Length].CompDepartmentCore.TryAssignPawn(pawn);
            Require(stats.Enabled, "employee assignment failed");
            pawn.drafter.Drafted = true;
            employees[i] = pawn;
        }
        return employees;
    }

    private static void StartWork(Map map, RoomTerminal[] rooms, Pawn[] employees)
    {
        GameplayValidation.FinishPendingPaths(map);
        var targets = rooms.Where(t => !t.IsHoldingTool && !Breaches.Contains(t.HeldPawn.def.defName)
            && t.HeldPawn.def.defName is not ("NothingThere" or "BurrowingHeaven" or "WarmHeartedWoodsman" or "JudgementBird"))
            .Take(employees.Length).ToArray();
        Require(targets.Length == employees.Length, "not enough eligible work targets");
        for (int i = 0; i < employees.Length; i++)
        {
            var room = targets[i];
            Pawn target = room.HeldPawn;
            Pawn worker = employees[i];
            CompPawnStatus status = worker.GetComp<CompPawnStatus>();
            room.CurWorkType = Enum.GetValues<EAnomalyWorkType>().Where(w => w != EAnomalyWorkType.Unknown)
                .OrderByDescending(w => room.HeldAbnormality.CheckStudierSkillRequire(status, w)).First();
            var study = target.GetComp<CompAbnormalityStudiable>();
            study.SetStudyEnabled(true);
            study.lastStudiedTick = Find.TickManager.TicksGame - study.Props.frequencyTicks;
            worker.drafter.Drafted = false;
            worker.Position = GenAdj.CellsAdjacent8Way(target)
                .First(c => room.ContainmentRoom.ContainsCell(c) && c.Standable(map) && c.GetFirstPawn(map) == null && c != room.Position);
            worker.pather.StopDead();
            var job = JobMaker.MakeJob(LCAnomalyCore.Defs.JobDefOf.LC_AbnormalityStudyInteract, room, null, target);
            job.playerForced = true;
            worker.jobs.StartJob(job, JobCondition.InterruptForced);
            Require(worker.CurJob == job, "failed to start work on " + target.def.defName);
        }
    }

    private static void CheckPower(Building_DepartmentCore[] cores)
    {
        foreach (var core in cores)
            Require(core.CompPower.PowerNet != null && core.CompPower.PowerOn,
                $"offline department {core.def.defName} at {core.Position}, net={core.CompPower.PowerNet?.DebugString() ?? "missing"}");
    }

    private static void CheckFacility(Map map, RoomTerminal[] rooms, Building_DepartmentCore[] cores)
    {
        Require(rooms.Length == ExpectedCount, $"expected {ExpectedCount} rooms, found {rooms.Length}");
        foreach (var room in rooms)
        {
            Require(room.IsRoomValidForContainment(out string reason), $"invalid room {room.Position}: {reason}");
            Require(room.HeldPawn?.Spawned == true, $"missing occupant at {room.Position}");
        }
        Require(rooms.Select(t => t.HeldPawn.def).Distinct().Count() == ExpectedCount && rooms.Count(t => t.IsHoldingTool) == ToolCount,
            $"expected {StandardCount} different entities and {ToolCount} tools");
        foreach (string form in new[] { "PlagueDoctor", "WhiteNight" })
        {
            bool expected = (form == "WhiteNight") == Revealed;
            Require(rooms.Any(t => t.HeldPawn.def.defName == form) == expected, "incorrect occupant for " + form);
            Require(ExtractUtil.IsEligibleForExtraction(ThingDef.Named(form + "Egg")) == expected, "incorrect extraction phase for " + form);
        }
        Require(cores.Length == 10, "missing department cores");
        CheckPower(cores);
        var employees = new HashSet<Pawn>();
        foreach (var core in cores)
        {
            foreach (var employee in core.CompDepartmentCore.AssignedPawnsForReading)
            {
                var status = employee.GetComp<CompPawnStatus>();
                Require(employees.Add(employee) && status.Enabled && status.AssignedCore == core && employee.Map == map,
                    "lost or duplicated department assignment");
            }
        }
        Require(employees.Count == EmployeeCount, "employee count " + employees.Count);
    }

    private static void Measure(Map map, string phase, int count)
    {
        var rooms = map.listerBuildings.AllBuildingsColonistOfClass<RoomTerminal>().ToArray();
        var cores = map.listerBuildings.AllBuildingsColonistOfClass<Building_DepartmentCore>().ToArray();
        var clock = Find.TickManager;
        for (int t = 0; t < 30; t++) clock.DoSingleTick();
        GameplayValidation.FinishPendingPaths(map);
        int start = clock.TicksGame;
        int activeStart = rooms.Count(r => r.IsStudySessionActive);
        var elapsed = new long[count];
        int gen0 = GC.CollectionCount(0), gen2 = GC.CollectionCount(2);
        long heap = GC.GetTotalMemory(false);
        long alloc = GC.GetTotalAllocatedBytes(precise: true);
        long begin = Stopwatch.GetTimestamp();
        for (int i = 0; i < count; ++i)
        {
            long timestamp = Stopwatch.GetTimestamp();
            clock.DoSingleTick();
            elapsed[i] = Stopwatch.GetTimestamp() - timestamp;
        }
        GameplayValidation.FinishPendingPaths(map);
        long end = Stopwatch.GetTimestamp();
        double allocated = (GC.GetTotalAllocatedBytes(precise: true) - alloc) / (double)count;
        long heapEnd = GC.GetTotalMemory(false);
        gen0 = GC.CollectionCount(0) - gen0;
        gen2 = GC.CollectionCount(2) - gen2;
        Require(clock.TicksGame - start == count, "tick counter mismatch in " + phase);
        Array.Sort(elapsed);
        double scale = 1000.0 / Stopwatch.Frequency;
        double mean = (end - begin) * scale / count;
        double p95 = elapsed[(int)Math.Ceiling(count * 0.95) - 1] * scale;
        double p99 = elapsed[(int)Math.Ceiling(count * 0.99) - 1] * scale;
        int activeEnd = rooms.Count(r => r.IsStudySessionActive);
        int escaped = map.mapPawns.AllPawnsSpawned.Count(p => p.GetComp<CompAbnormality>()?.Escaped == true);
        int powered = cores.Count(c => c.Spawned && c.CompPower.PowerOn);
        int held = rooms.Count(r => r.HeldPawn != null);
        int assignments = cores.Sum(c => c.CompDepartmentCore.AssignedPawnsForReading.Count);
        Log.Message(FormattableString.Invariant($"[LC17 Stress] phase={phase} ticks={count} meanMs={mean:F4} p95Ms={p95:F4} p99Ms={p99:F4} maxMs={elapsed[^1]*scale:F4} bytesPerTick={allocated:F0} heapMiB={heap / 1048576d:F2}->{heapEnd / 1048576d:F2} gen0={gen0} gen2={gen2} held={held}/{rooms.Length} powered={powered}/{cores.Length} employees={assignments} active={activeStart}->{activeEnd} escaped={escaped} gameTick={clock.TicksGame}"));
    }
}
