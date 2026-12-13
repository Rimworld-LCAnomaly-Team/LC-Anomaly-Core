using HarmonyLib;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Damage;
using LCAnomalyCore.Settings;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LC17Validation;

internal static class HitChanceValidation
{
    private static Setting_LCAnomalyCore Settings => Setting_LCAnomalyCore_Main.Settings;
    private static ThingDef Def(string name) => DefDatabase<ThingDef>.GetNamed(name);
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("LC accuracy: " + message);
    }

    private static void Near(float actual, float expected, string name)
        => Check(Math.Abs(actual - expected) < 0.0001f, $"{name} expected {expected}, got {actual}");

    public static void Run(Map map)
    {
        CheckTable();
        var original = Setting_LCAnomalyCore_Main.Settings;
        Pawn employee = null;
        Pawn entity = null;
        Thing cover = null;
        Rand.PushState(121304);
        try
        {
            Setting_LCAnomalyCore_Main.Settings = new Setting_LCAnomalyCore();
            Check(Settings.HitMode == LCHitMode.Lobotomy, "new default");
            Settings.If_GuaranteedFourColorHit = true;
            Check(Settings.HitMode == LCHitMode.Guaranteed, "legacy guaranteed flag");
            Settings.ResetCombatDefaults();
            Check(Settings.HitMode == LCHitMode.Lobotomy, "reset default");
            FourColorOverrides.RebuildCache();

            // 这一重载使用完整宽高。覆盖射手、8 格射线、靶子以及两端所有相邻掩体格。
            var origin = map.AllCells.First(c => !c.CloseToEdge(map, 15)
                && CellRect.CenteredOn(c + IntVec3.East * 4, 11, 3).All(x =>
                    x.Standable(map) && x.GetFirstPawn(map) == null && x.GetCover(map) == null && x.GetEdifice(map) == null)
                && GenSight.LineOfSight(c, c + IntVec3.East * 8, map));
            employee = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedBiologicalAge: 25f));
            GenSpawn.Spawn(employee, origin, map);
            entity = PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed("NothingThere"),
                LCContainmentUtility.AbnormalityFaction, forceGenerateNewPawn: true));
            GenSpawn.Spawn(entity, origin + IntVec3.East * 8, map);
            employee.equipment.DestroyAllEquipment();
            employee.apparel.DestroyAll();
            var status = employee.GetComp<CompPawnStatus>();
            status.SetPawnStatusEnabled(true, null);
            status.GetPawnStatusLevel(EPawnStatus.Justice).Status = 90;
            employee.apparel.Wear((Apparel)ThingMaker.MakeThing(Def("Apparel_BurrowingHeavenSuit")));
            employee.drafter.Drafted = true;

            Check(LCCombatAccuracy.TryGetReport(entity, null, employee, out var reverse), "natural attack missing");
            Near(reverse.AimChance, 0.87f, "ALEPH vs WAW Justice V");
            var natural = entity.meleeVerbs.GetUpdatedAvailableVerbsList(false)
                .Select(x => x.verb).OfType<Verb_MeleeAttack>().First(v => v.EquipmentSource == null || v.EquipmentSource == entity);
            CheckMelee(natural, employee, 0.87f);
            var melee = (ThingWithComps)ThingMaker.MakeThing(Def("EgoWeapon_BigBird"));
            employee.equipment.AddEquipment(melee);
            var swing = melee.GetComp<CompEquippable>().AllVerbs.OfType<Verb_MeleeAttack>().First();
            CheckMelee(swing, entity, 0.90f);
            Find.Selector.ClearSelection();
            Find.Selector.Select(employee, false, false);
            CheckTooltip(entity, "LC_Hit_Melee", 0.90f);
            employee.equipment.DestroyAllEquipment();

            var weapon = (ThingWithComps)ThingMaker.MakeThing(Def("EgoWeapon_FuneralOfDeadButterflies"));
            employee.equipment.AddEquipment(weapon);
            var shot = weapon.GetComp<CompEquippable>().PrimaryVerb;
            var clear = ShotReport.HitReportFor(employee, shot, entity);
            Near(clear.PassCoverChance, 1f, "open firing lane");
            Near(clear.AimOnTargetChance, 0.90f, "WAW Justice V vs ALEPH");
            Near(clear.TotalEstimatedHitChance, 0.90f, "open firing lane total");
            CheckTooltip(entity, "LC_Hit_Ranged", 0.90f);
            entity.jobs.posture = PawnPosture.LayingOnGroundNormal;
            Near(ShotReport.HitReportFor(employee, shot, entity).TotalEstimatedHitChance, 0.90f, "prone at distance");
            CheckProneImpact(employee, entity, weapon);
            entity.Position = origin + IntVec3.East * 2;
            Near(ShotReport.HitReportFor(employee, shot, entity).AimOnTargetChance, 0.90f, "no execution multiplier");
            entity.Position = origin + IntVec3.East * 8;
            entity.jobs.posture = PawnPosture.Standing;

            DirectAttackValidation.Run(employee);
            cover = GenSpawn.Spawn(ThingMaker.MakeThing(Def("Barricade"), ThingDefOf.Steel), entity.Position + IntVec3.West, map);
            float pass = 1f - CoverUtility.CalculateOverallBlockChance(entity, origin, map);
            Check(pass > 0 && pass < 1, "test lane has no partial cover");
            var covered = ShotReport.HitReportFor(employee, shot, entity);
            Near(covered.PassCoverChance, pass, "cover pass");
            Near(covered.TotalEstimatedHitChance, 0.90f * pass, "cover total");
            CheckTooltip(entity, "LC_Hit_Ranged", 0.90f * pass);
            Settings.HitMode = LCHitMode.Guaranteed;
            Near(ShotReport.HitReportFor(employee, shot, entity).TotalEstimatedHitChance, 1f, "guaranteed bypasses cover");
            Settings.HitMode = LCHitMode.Vanilla;
            Check(!LCCombatAccuracy.TryGetReport(employee, weapon.def, entity, out _), "vanilla E.G.O override");
            Check(!LCCombatAccuracy.TryGetReport(entity, null, employee, out _), "vanilla entity override");
            Check(ShotReport.HitReportFor(employee, shot, entity).PassCoverChance < 1f, "vanilla cover lost");
            CheckOverrides(employee, entity);
            cover.Destroy();
            cover = GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel), origin + IntVec3.East * 4, map);
            Check(!LCCombatAccuracy.ResolveDirectShot(entity, employee).IsValid, "direct shot went through a wall");
            Check(TooltipUtility.ShotCalculationTipString(entity).Contains("CannotHit".Translate().ToString()), "wall preview");
            Settings.HitMode = LCHitMode.Guaranteed;
            Check(!LCCombatAccuracy.ResolveDirectShot(entity, employee).IsValid, "guaranteed shot went through a wall");
            Log.Message("[LC17 Validation] HIT CHANCE PASS; 1225 combinations, WAW V 90% / ALEPH 87%, cover, prone impacts, controls, overrides, tooltips");
        }
        finally
        {
            Find.Selector.ClearSelection();
            if (cover?.Spawned == true) cover.Destroy();
            if (employee?.Spawned == true) employee.Destroy();
            if (entity?.Spawned == true) entity.Destroy();
            Setting_LCAnomalyCore_Main.Settings = original;
            FourColorOverrides.RebuildCache();
            Rand.PopState();
        }
    }

    private static void CheckTable()
    {
        int[] baseChance = { 60, 70, 78, 85, 90, 95, 98, 100, 100 };
        int[] accuracy = { 0, 0, 1, 2, 3, 5, 8 };
        int[] dodge = { 0, 0, 2, 4, 6, 8, 12 };
        for (int attack = 1; attack <= 5; attack++)
        for (int defense = 1; defense <= 5; defense++)
        for (int a = 0; a <= 6; a++)
        for (int d = 0; d <= 6; d++)
        {
            var report = new LCHitReport((LCRiskLevel)attack, (LCRiskLevel)defense, (EPawnLevel)a, (EPawnLevel)d);
            float expected = Math.Clamp(baseChance[attack - defense + 4] + accuracy[a] - dodge[d], 0, 100) / 100f;
            Near(report.AimChance, expected, "table");
            Near(report.TotalChance(0.42f), expected * 0.42f, "cover table");
        }
    }

    private static void CheckMelee(Verb verb, Pawn target, float chance)
    {
        float Value(string name) => (float)AccessTools.Method(typeof(Verb_MeleeAttack), name)
            .Invoke(verb, new object[] { new LocalTargetInfo(target) });
        Near(Value("GetNonMissChance"), chance, "melee");
        Near(Value("GetDodgeChance"), 0f, "no second dodge");
    }

    private static void CheckTooltip(Pawn target, string key, float chance)
    {
        string text = TooltipUtility.ShotCalculationTipString(target);
        Check(text.Contains(key.Translate(chance.ToStringPercent("0.#")).ToString())
            && text.Contains("WAW") && text.Contains("ALEPH") && text.Contains("+5%") && !text.Contains("LC_Hit_"),
            "tooltip mismatch: " + text);
    }

    private static void CheckOverrides(Pawn employee, Pawn entity)
    {
        var gun = Def("Gun_Autopistol");
        foreach (var mode in Enum.GetValues<LCHitMode>())
        {
            Settings.HitMode = mode;
            Check(!LCCombatAccuracy.TryGetReport(employee, gun, entity, out _), "ordinary weapon changed in " + mode);
        }
        Settings.HitMode = LCHitMode.Lobotomy;
        FourColorOverrides.SetWeaponOverride(gun, FourColorDamageType.Red, LCRiskLevel.WAW, 1f);
        Check(LCCombatAccuracy.TryGetReport(employee, gun, entity, out var configured), "explicit override missing");
        Near(configured.AimChance, 0.90f, "explicit override");
        employee.apparel.DestroyAll();
        Near((int)LCCombatAccuracy.DefenseLevel(employee), 1, "unarmored");
        var race = FourColorOverrides.GetRaceProfile(employee.def);
        FourColorOverrides.SetRaceOverride(employee.def, race.targetKind, race.red, race.white, race.black, race.pale, 3);
        FourColorOverrides.SetRaceOverride(employee.def, race.targetKind, race.red, race.white, race.black, race.pale);
        Near((int)LCCombatAccuracy.DefenseLevel(employee), 3, "race override retained");
        FourColorOverrides.RevertRace(employee.def.defName);
        Near((int)LCCombatAccuracy.DefenseLevel(employee), 1, "race override reverted");
    }

    private static Projectile observed;
    private static Thing landed;
    private static bool CaptureImpact(Bullet __instance, Thing __0)
    {
        if (__instance != observed) return true;
        landed = __0;
        return false;
    }

    private static void CheckProneImpact(Pawn shooter, Pawn target, Thing weapon)
    {
        var patch = new Harmony("LC17Validation.ProneImpact");
        var impact = AccessTools.Method(typeof(Projectile), "ImpactSomething");
        try
        {
            patch.Patch(AccessTools.Method(typeof(Bullet), "Impact"), prefix:
                new HarmonyMethod(typeof(HitChanceValidation), nameof(CaptureImpact)));
            var bullet = Def("Gun_Autopistol").Verbs.First().defaultProjectile;
            int vanillaHits = 0;
            foreach (var mode in Enum.GetValues<LCHitMode>())
            {
                Settings.HitMode = mode;
                for (int i = 0; i < 32; i++)
                {
                    landed = null;
                    observed = (Projectile)GenSpawn.Spawn(bullet, shooter.Position, shooter.Map);
                    observed.Launch(shooter, shooter.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, false, weapon);
                    observed.Position = target.Position;
                    impact.Invoke(observed, null);
                    if (mode == LCHitMode.Vanilla) vanillaHits += landed == target ? 1 : 0;
                    else Check(landed == target, "double roll on prone pawn, mode " + mode);
                    if (observed.Spawned) observed.Destroy();
                }
            }
            Check(vanillaHits > 0 && vanillaHits < 32, "vanilla prone check affected");
        }
        finally
        {
            if (observed?.Spawned == true) observed.Destroy();
            observed = null;
            landed = null;
            patch.UnpatchAll(patch.Id);
            Settings.HitMode = LCHitMode.Lobotomy;
        }
    }
}
