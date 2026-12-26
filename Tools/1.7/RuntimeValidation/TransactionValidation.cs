using System.Reflection;
using HarmonyLib;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Util;
using RimWorld;
using RimWorld.Planet;
using Verse;
using EGO_TYPE = LCAnomalyCore.Defs.EGO_TYPE;
using LCDefs = LCAnomalyCore.Defs.ThingDefOf;

namespace LC17Validation;

internal static class TransactionValidation
{
    private static ThingDef blockedDef;
    private static int rejected;

    private static bool RejectPlacement(Thing __0, ref bool __result)
    {
        if (blockedDef == null || __0?.def != blockedDef) return true;
        rejected++;
        __result = false;
        return false;
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("LC transactions: " + message);
    }

    public static void Run(Map map)
    {
        var spawned = new List<Thing>();
        var lc = GameComponent_LC.Instance;
        var data = Traverse.Create(lc);
        var progress = new Dictionary<ThingDef, AnomalyStatusSaved>(lc.AnomalyStatusSavedDict);
        var discovered = new HashSet<string>(data.Field("discoveredAbnormalities").GetValue<HashSet<string>>());
        var intel = new Dictionary<string, int>(data.Field("unlockedCodexIntel").GetValue<Dictionary<string, int>>());
        bool god = DebugSettings.godMode;
        Rand.PushState(121515);
        try
        {
            DebugSettings.godMode = false;
            CheckDepartments(map, spawned);
            CheckSharedCharges(map, spawned);
            CheckPlacement(map, spawned);
        }
        finally
        {
            try
            {
                foreach (Thing t in spawned.AsEnumerable().Reverse())
                    if (!t.Destroyed) t.Destroy(DestroyMode.Vanish);
                data.Field("anomalyStatusSavedDict").SetValue(progress);
                data.Field("discoveredAbnormalities").SetValue(discovered);
                data.Field("unlockedCodexIntel").SetValue(intel);
                data.Field("CachedCodexCompletion").SetValue(null);
            }
            finally
            {
                DebugSettings.godMode = god;
                Rand.PopState();
            }
        }
        Log.Message("[LC17 Validation] TRANSACTIONS PASS; department_capacity_transfer_repair; shared_charges; paid_draw_and_EGO_rollback_retry");
    }

    private static Building SpawnBuilding(Map map, List<Thing> spawned, ThingDef def)
    {
        var building = (Building)ThingMaker.MakeThing(def);
        building.SetFaction(Faction.OfPlayer);
        IntVec3 cell = map.AllCells.First(c => !c.CloseToEdge(map, 10)
            && GenAdj.OccupiedRect(c, Rot4.North, def.size).All(p =>
                !p.Fogged(map) && p.Standable(map) && p.GetEdifice(map) == null && p.GetFirstPawn(map) == null
                && p.GetFirstItem(map) == null && p.GetFirstBuilding(map) == null));
        spawned.Add(building);
        GenSpawn.Spawn(building, cell, map, Rot4.North);
        if (building.GetComp<CompPowerTrader>() is { } power) power.PowerOn = true;
        return building;
    }

    private static Building_DepartmentCore Core(Map map, List<Thing> spawned, string department) =>
        (Building_DepartmentCore)SpawnBuilding(map, spawned, DefDatabase<ThingDef>.GetNamed("LC_DepartmentCore_" + department));

    private static Pawn SpawnPawn(Map map, List<Thing> spawned, PawnKindDef kind, Faction faction, IntVec3? cell = null)
    {
        var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction,
            forceGenerateNewPawn: true, canGeneratePawnRelations: false));
        spawned.Add(pawn);
        GenSpawn.Spawn(pawn, cell ?? CellFinder.RandomClosewalkCellNear(map.Center, map, 10), map);
        return pawn;
    }

    private static void CheckDepartments(Map map, List<Thing> spawned)
    {
        var a = Core(map, spawned, "ControlTeam").CompDepartmentCore;
        var b = Core(map, spawned, "InformationTeam").CompDepartmentCore;
        var employees = Enumerable.Range(0, 6)
            .Select(_ => SpawnPawn(map, spawned, PawnKindDefOf.Colonist, Faction.OfPlayer)).ToArray();
        foreach (var pawn in employees.Take(5)) a.TryAssignPawn(pawn);
        var sixth = employees[5];
        b.TryAssignPawn(sixth);
        Check(!a.CanAssignTo(sixth).Accepted, "sixth employee allowed by UI");
        a.TryAssignPawn(sixth);
        Check(a.AssignedPawnsForReading.Count == 5 && !a.AssignedAnything(sixth)
            && sixth.GetComp<CompPawnStatus>().AssignedCore == b.parent, "transfer to full department");

        Pawn first = employees[0];
        CompPawnStatus status = first.GetComp<CompPawnStatus>();
        b.TryAssignPawn(first);
        a.TryUnassignPawn(first);
        Check(!a.AssignedAnything(first) && b.AssignedAnything(first) && status.Enabled
            && status.AssignedCore == b.parent, "former department disabled transferred employee");

        // Recreate a legacy save with conflicting rosters, a repeated entry and a missing pawn link.
        a.AssignedPawnsForReading.Add(first);
        a.AssignedPawnsForReading.Add(employees[1]);
        employees[2].GetComp<CompPawnStatus>().SetPawnStatusEnabled(false);
        AccessTools.Method(typeof(CompAssignableDepartmentCore), "ReconcileAfterLoad").Invoke(null, null);
        Check(a.AssignedPawnsForReading.Count == 4 && a.AssignedPawnsForReading.Distinct().Count() == 4
            && !a.AssignedAnything(first) && b.AssignedPawnsForReading.Count == 2 && b.AssignedAnything(first)
            && employees[2].GetComp<CompPawnStatus>().AssignedCore == a.parent, "legacy roster repair");
        a.parent.Destroy();
        Check(status.Enabled && status.AssignedCore == b.parent && !employees[1].GetComp<CompPawnStatus>().Enabled,
            "demolition cleared the wrong department");
        b.parent.Destroy();
        Check(!status.Enabled && status.AssignedCore == null, "demolition left active employee");
    }

    private static void CheckSharedCharges(Map map, List<Thing> spawned)
    {
        var welfare = Core(map, spawned, "WelfareTeam");
        var central = Core(map, spawned, "CentralCommandTeam");
        var disciplinary = Core(map, spawned, "DisciplinaryTeam");
        // Flip capacity while paused, without a recharge tick, to simulate both HUD views of one pool.
        var pool = new GameComponent_LC(Current.Game);
        pool.RefillManagerBullets(map);
        int high = ManagerBulletUtility.GetMaxBulletCharges(map);
        Check(high >= 10 && pool.GetManagerBulletCharges(map) == high, "initial charge capacity");
        central.CompPower.PowerOn = disciplinary.CompPower.PowerOn = false;
        int low = ManagerBulletUtility.GetMaxBulletCharges(map);
        Check(low == high - 7 && pool.GetManagerBulletCharges(map) == low, "local charge cap");
        AccessTools.Method(typeof(GameComponent_LC), "TickManagerBulletRecharge").Invoke(pool, null);
        _ = pool.GetManagerBulletRechargeProgress(map);
        _ = pool.GetManagerBulletRechargeSecondsRemaining(map);
        Check(pool.TryConsumeManagerBullet(map), "local shot rejected");
        central.CompPower.PowerOn = disciplinary.CompPower.PowerOn = true;
        Check(pool.GetManagerBulletCharges(map) == high - 1, "reading local HUD or firing lost shared charges");
        var fields = Traverse.Create(pool);
        fields.Field("managerBulletRechargeCounter").SetValue(pool.GetEffectiveBulletRechargeIntervalTicks() - 1);
        AccessTools.Method(typeof(GameComponent_LC), "TickManagerBulletRecharge").Invoke(pool, null);
        Check(pool.GetManagerBulletCharges(map) == high, "shared pool recharge");
        central.Destroy();
        disciplinary.Destroy();
        welfare.Destroy();
        Check(ManagerBulletUtility.GetMaxBulletCharges(map) == 0, "active core cache after demolition");
    }

    public static void CheckColonySwitch(Map home)
    {
        if (!TileFinder.TryFindNewSiteTile(out PlanetTile tile, home.Tile, 3, 30))
            throw new InvalidOperationException("No satellite tile found.");
        var settlement = (Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
        settlement.SetFaction(Faction.OfPlayer);
        settlement.Tile = tile;
        settlement.Name = "LC Test Satellite";
        Find.WorldObjects.Add(settlement);
        Map satellite = MapGenerator.GenerateMap(new IntVec3(110, 1, 110), settlement, settlement.MapGeneratorDef);
        var buildings = new List<Thing>();
        Core(home, buildings, "CentralCommandTeam");
        Core(home, buildings, "WelfareTeam");
        Core(home, buildings, "DisciplinaryTeam");
        Core(satellite, buildings, "WelfareTeam");
        var pool = GameComponent_LC.Instance;
        pool.RefillManagerBullets(home);
        int full = pool.GetManagerBulletCharges(home);
        try
        {
            Current.Game.CurrentMap = satellite;
            Check(full >= 10 && pool.GetManagerBulletCharges(satellite) == full - 7, "switch to satellite");
            _ = pool.GetManagerBulletRechargeProgress(satellite);
            _ = pool.GetManagerBulletRechargeSecondsRemaining(satellite);
            Check(pool.GetManagerBulletCharges(home) == full, "HUD drained the home pool");
            Pawn target = SpawnPawn(satellite, buildings, PawnKindDefOf.Muffalo, null);
            Check(ManagerBulletUtility.FireBulletAt(satellite, target.Position, EManagerBulletType.Slow)
                && target.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("LC_BulletSlow")), "satellite shot");
        }
        finally { Current.Game.CurrentMap = home; }
        Check(pool.GetManagerBulletCharges(home) == full - 1, "satellite shot cost");
        Log.Message($"[LC17 Validation] MULTIMAP PASS; home={full}; satellite={full - 7}; afterShot={full - 1}");
    }

    private static void CheckPlacement(Map map, List<Thing> spawned)
    {
        var well = SpawnBuilding(map, spawned, LCDefs.LC_ExtractionWell);
        foreach (var tier in new[] { LCExtractionTier.Standard, LCExtractionTier.Shallow })
        {
            var charter = new MapComponent_LCExtraction(map);
            Check(charter.TryBeginExtraction(tier, out _) && charter.PendingCandidates.Distinct().Count() == 3,
                "free charter choice count");
            var starter = AbnormalityUtility.ResolveCodexEntry(charter.PendingCandidates[0]);
            Check(starter?.ResolvedEntryKind == LCAnomalyCore.Defs.CodexEntryKind.Abnormality
                && starter.category.defName == "ZAYIN", "no introductory work option");
        }
        // Use a detached component to preserve the actual map's free charter, paid choices and cooldown.
        var draw = new MapComponent_LCExtraction(map);
        MapComponent_LCExtraction.GetTierCost(LCExtractionTier.Abyss, out int price, out _);
        Check(draw.CountAvailableResource(LCDefs.Cogito) == 0, "test requires a fresh map with no Cogito");
        Thing payment = ThingMaker.MakeThing(LCDefs.Cogito);
        payment.stackCount = price;
        spawned.Add(payment);
        Check(GenPlace.TryPlaceThing(payment, well.Position, map, ThingPlaceMode.Near), "placing Cogito");
        Check(draw.TryBeginExtraction(LCExtractionTier.Abyss, out string reason), "starting paid draw " + reason);
        draw.SelectedIndex = 0;
        ThingDef[] offers = draw.PendingCandidates.ToArray();
        Check(draw.CountAvailableResource(LCDefs.Cogito) == 0 && offers.Length == 3, "initial charge or candidate count");

        // Only the injected rejection should block delivery. A walkable tile near the
        // map centre can be fogged or surrounded by terrain that cannot hold an item.
        IntVec3 open = map.AllCells.First(c => !c.CloseToEdge(map, 10) &&
            CellRect.CenteredOn(c, 1).Cells.All(t => t.Standable(map) && !t.Fogged(map)
                && t.GetEdifice(map) == null && t.GetFirstItem(map) == null
                && t.GetFirstBuilding(map) == null && t.GetFirstPawn(map) == null));
        Pawn entity = SpawnPawn(map, spawned, DefDatabase<PawnKindDef>.GetNamed("DerFreischutz"),
            LCContainmentUtility.AbnormalityFaction, open);
        var ego = entity.GetComp<CompEgoExtractable>();
        var boxes = entity.GetComp<CompPeBoxProduce>();
        var extract = AccessTools.Method(typeof(CompEgoExtractable), "ExtractEGO");
        int cost = ego.GetExtractPeBoxCost(EGO_TYPE.Weapon);
        boxes.CurAmountIndiPebox = cost;
        ego.CurAmountWeapon = 0;
        int eggEvents = 0, egoEvents = 0;
        void OnEgg(Map m, LCExtractionTier tier, ThingDef d, Thing t) => eggEvents++;
        void OnGear(CompEgoExtractable c, EGO_TYPE kind, ThingDef d) => egoEvents++;

        var harmony = new Harmony("LC17Validation.TransactionPlacement");
        MapComponent_LCExtraction.OnAnyAbnormalityExtracted += OnEgg;
        CompEgoExtractable.OnAnyEgoExtracted += OnGear;
        try
        {
            foreach (var method in typeof(GenPlace).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == nameof(GenPlace.TryPlaceThing)))
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(TransactionValidation), nameof(RejectPlacement)));

            blockedDef = offers[0];
            rejected = 0;
            Check(!draw.TryConfirmExtraction(well, out Thing failed, out reason) && failed == null
                && !reason.NullOrEmpty() && rejected == 2 && eggEvents == 0 && draw.HasPendingDraw
                && draw.PendingCandidates.SequenceEqual(offers) && draw.SelectedIndex == 0
                && draw.TotalExtractions == 0 && draw.CooldownTicksRemaining == 0, "paid draw lost on blocked delivery");

            blockedDef = ego.Props.weaponExtracted;
            rejected = 0;
            extract.Invoke(ego, new object[] { EGO_TYPE.Weapon });
            Check(rejected == 1 && boxes.CurAmountIndiPebox == cost && ego.CurAmountWeapon == 0
                && egoEvents == 0, "failed E.G.O placement consumed price, cap or event");

            blockedDef = null;
            Check(draw.TryConfirmExtraction(well, out Thing delivered, out reason), "paid retry " + reason);
            spawned.Add(delivered);
            Check(delivered.Spawned && delivered.def == offers[0] && eggEvents == 1 && !draw.HasPendingDraw
                && draw.TotalExtractions == 1 && draw.CooldownTicksRemaining > 0, "paid retry did not settle once");
            Check(!draw.TryConfirmExtraction(well, out _, out _) && eggEvents == 1, "duplicate delivery");

            var previous = map.listerThings.ThingsOfDef(ego.Props.weaponExtracted).ToHashSet();
            extract.Invoke(ego, new object[] { EGO_TYPE.Weapon });
            var created = map.listerThings.ThingsOfDef(ego.Props.weaponExtracted).Where(t => !previous.Contains(t)).ToArray();
            spawned.AddRange(created);
            Check(created.Length == 1, $"E.G.O retry at {entity.PositionHeld} placed {created.Length} weapons, " +
                $"events={egoEvents}, count={ego.CurAmountWeapon}, PE={boxes.CurAmountIndiPebox}/{cost}");
            var weapon = created[0];
            Check(weapon.Spawned && boxes.CurAmountIndiPebox == 0 && ego.CurAmountWeapon == 1
                && egoEvents == 1, "E.G.O retry did not settle once");
        }
        finally
        {
            blockedDef = null;
            MapComponent_LCExtraction.OnAnyAbnormalityExtracted -= OnEgg;
            CompEgoExtractable.OnAnyEgoExtracted -= OnGear;
            harmony.UnpatchAll(harmony.Id);
        }
    }

    internal static void SavePaidDraw(Map map)
    {
        var mgr = MapComponent_LCExtraction.GetFor(map);
        var well = SpawnBuilding(map, new List<Thing>(), LCDefs.LC_ExtractionWell);
        MapComponent_LCExtraction.GetTierCost(LCExtractionTier.Abyss, out int price, out _);
        var stack = ThingMaker.MakeThing(LCDefs.Cogito);
        stack.stackCount = price + MapComponent_LCExtraction.RerollCogitoCost;
        Check(GenPlace.TryPlaceThing(stack, well.Position, map, ThingPlaceMode.Near), "funding reload test");
        Check(mgr.TryBeginExtraction(LCExtractionTier.Abyss, out string reason), "paid round " + reason);
        Check(mgr.TryRerollCandidates(out reason), "paid reroll " + reason);
        mgr.SelectedIndex = 1;
        Check(mgr.CountAvailableResource(LCDefs.Cogito) == 0, "incorrect reroll cost");
        var harmony = new Harmony("LC17Validation.SavePaidDraw");
        try
        {
            foreach (var method in typeof(GenPlace).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == nameof(GenPlace.TryPlaceThing)))
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(TransactionValidation), nameof(RejectPlacement)));
            blockedDef = mgr.PendingCandidates[1];
            rejected = 0;
            Check(!mgr.TryConfirmExtraction(well, out _, out reason) && rejected == 2 && mgr.UsedReroll,
                "failed to block rerolled offer");
            ValidationComponent.Remember(well, string.Join("/", mgr.PendingCandidates.Select(d => d.defName)));
        }
        finally
        {
            blockedDef = null;
            harmony.UnpatchAll(harmony.Id);
        }
    }

    internal static void VerifyPaidDraw(Map map)
    {
        var mgr = MapComponent_LCExtraction.GetFor(map);
        var well = mgr.FindAnyBuiltTerminal();
        Check(mgr.ActiveTier == LCExtractionTier.Abyss && mgr.SelectedIndex == 1 && mgr.UsedReroll
            && mgr.TotalExtractions == 0 && mgr.PendingCandidates.Count == 3
            && ValidationComponent.IsSaved(well, string.Join("/", mgr.PendingCandidates.Select(d => d.defName))),
            "paid offers changed on reload");
        well.GetComp<CompPowerTrader>().PowerOn = true;
        var chosen = mgr.PendingCandidates[1];
        Check(!mgr.CanRerollCandidates(out _) && mgr.CountAvailableResource(LCDefs.Cogito) == 0, "reroll reset");
        Check(mgr.TryConfirmExtraction(well, out Thing egg, out string reason) && egg.Spawned && egg.def == chosen,
            "retry after reload " + reason);
        Check(!mgr.TryConfirmExtraction(well, out _, out _) && mgr.TotalExtractions == 1 && mgr.CooldownTicksRemaining > 0,
            "duplicate after reload");
    }
}
