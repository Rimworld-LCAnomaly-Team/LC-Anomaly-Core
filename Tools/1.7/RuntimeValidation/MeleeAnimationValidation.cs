using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Interface;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LC17Validation;

internal static class MeleeAnimationValidation
{
    private enum Result { Miss, Dodge, Absorb, Hit }

    private static Pawn attacker;
    private static Pawn target;
    private static Result expected;
    private static int damageEvents;
    private static bool absorbed;
    private static bool checkedDodge;

    // 仅临时测试 DLL 中控制这对单位的判定，执行原版 TryCastShot 的全部分支。
    private static void HitChance(Verb_MeleeAttack __instance, ref float __result)
    {
        if (__instance.CasterPawn == attacker) __result = expected == Result.Miss ? 0f : 1f;
    }

    private static void DodgeChance(Verb_MeleeAttack __instance, ref float __result)
    {
        if (__instance.CasterPawn != attacker) return;
        checkedDodge = true;
        __result = expected == Result.Dodge ? 1f : 0f;
    }

    private static bool Absorb(Pawn __instance, ref bool __1)
    {
        if (__instance != target || expected != Result.Absorb) return true;
        absorbed = __1 = true;
        return false;
    }

    private static void RecordDamage(Pawn __instance, float totalDamageDealt)
    {
        if (__instance == target && totalDamageDealt > 0f) damageEvents++;
    }

    internal static void Run(Map map)
    {
        var harmony = new Harmony("LC17Validation.MeleeAnimation");
        try
        {
            harmony.Patch(AccessTools.Method(typeof(Verb_MeleeAttack), "GetNonMissChance"),
                postfix: new HarmonyMethod(typeof(MeleeAnimationValidation), nameof(HitChance)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Verb_MeleeAttack), "GetDodgeChance"),
                postfix: new HarmonyMethod(typeof(MeleeAnimationValidation), nameof(DodgeChance)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Pawn), nameof(Pawn.PreApplyDamage)),
                prefix: new HarmonyMethod(typeof(MeleeAnimationValidation), nameof(Absorb)));
            harmony.Patch(AccessTools.Method(typeof(Pawn), nameof(Pawn.PostApplyDamage)),
                postfix: new HarmonyMethod(typeof(MeleeAnimationValidation), nameof(RecordDamage)));

            IntVec3 cell = map.AllCells.First(c => !c.CloseToEdge(map, 10) && c.Standable(map)
                && (c + IntVec3.East).Standable(map) && c.GetFirstPawn(map) == null
                && (c + IntVec3.East).GetFirstPawn(map) == null
                && !map.mapPawns.FreeColonistsSpawned.Any(p => p.Position.InHorDistOf(c, 12)));
            CheckPawn(map, cell, "ScarecrowSearchingForWisdom", "Scarecrow_Attack2", "Scarecrow_Attack1");
            CheckPawn(map, cell, "WarmHeartedWoodsman", "Woodsman_Attack_Frenzy", "Woodsman_Attack_Chop");
            CheckPawn(map, cell, "Ppodae", "Ppodae_Frenzy_Attack");
            CheckPawn(map, cell, "FragmentOfTheUniverse", "Cosmos_Attack");
            CheckPawn(map, cell, "NothingThere", "NothingThere_DogAttack2", "NothingThere_DogAttack");
            CheckPawn(map, cell, "NothingThere", "NothingThere_TrueMelee");
            CheckPawn(map, cell, "LaetitiaMonster", "LaetitiaMonster_AttackR");
            CheckPawn(map, cell, "LittleRedRidingHoodedMercenary", "LittleRed_AttackAxe");
            CheckPawn(map, cell, "AllAroundHelper", "AllAroundHelper_Spin");
            CheckPawn(map, cell, "PunishingBird", "PunishingBird_Peck");
            CheckPawn(map, cell, "PunishingBird", "PunishingBird_EnragedAttack");
            CheckPawn(map, cell, "Schadenfreude", "Schadenfreude_DrillAttack");
            foreach (string kind in new[] { "AmberDawn", "CrimsonDawn", "GreenDawn", "VioletDawn",
                "CrimsonNoon", "GreenNoon", "IndigoNoon", "CrimsonDusk", "AmberDusk", "AmberMidnight",
                "WhiteFixerRed", "WhiteFixerWhite", "WhiteFixerBlack", "WhiteFixerPale", "WhiteClaw" })
            {
                string clip = kind switch
                {
                    "AmberMidnight" => "AmberMidnight_Roar",
                    "CrimsonNoon" or "CrimsonDusk" or "GreenDawn" => kind + "_Attack1",
                    _ => kind.Replace("WhiteFixer", "Fixer") + "_Attack"
                };
                CheckPawn(map, cell, "LCOrdeal_" + kind, "LCOrdeal_" + clip,
                    kind == "GreenDawn" ? "LCOrdeal_GreenDawn_Attack2" : null);
            }
            CheckPawn(map, cell, "Muffalo", null);
            Log.Message("[LC17 Validation] GAMEPLAY PASS; MeleeAnimation; 12 abnormality forms, 15 ordeals, vanilla control; miss/dodge/absorb/hit");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    private static void CheckPawn(Map map, IntVec3 cell, string kind, string first, string second = null)
    {
        try
        {
            bool ordeal = kind.StartsWith("LCOrdeal_");
            Faction faction = ordeal ? Faction.OfMechanoids : first == null ? null : LCContainmentUtility.AbnormalityFaction;
            // 必须是新个体。前面的收容测试可能将带伪装或战斗状态的旧个体留在世界池中。
            attacker = PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed(kind),
                faction, forceGenerateNewPawn: true));
            GenSpawn.Spawn(attacker, cell, map);
            var comp = attacker.GetComp<CompAbnormality>();
            comp?.Notify_Escaped();
            if (kind == "FragmentOfTheUniverse") Traverse.Create(comp).Field("transformTicksLeft").SetValue(0);
            if (kind == "Schadenfreude") Traverse.Create(comp).Field("isWatchedActive").SetValue(true);
            if (kind == "LaetitiaMonster") Traverse.Create(attacker).Field("isSpawning").SetValue(false);
            if (first == "PunishingBird_EnragedAttack") Traverse.Create(comp).Field("isEnraged").SetValue(true);
            if (first == "NothingThere_DogAttack2")
            {
                Traverse.Create(comp).Method("TransitionToForm1").GetValue();
                if (Traverse.Create(comp).Property<bool>("HasDisguise").Value)
                    throw new InvalidOperationException("NothingThere dog fixture unexpectedly disguised.");
            }
            if (first == "NothingThere_TrueMelee") Traverse.Create(comp).Method("TransitionToForm3").GetValue();
            if (kind.StartsWith("LCOrdeal_Amber") || kind == "LCOrdeal_CrimsonDawn")
            {
                ThingComp entry = attacker.AllComps.Single(c => c is ILCMeleeAnimation);
                for (int i = 0; i < 58; i++) entry.CompTick();
            }
            target = PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Elephant"));
            GenSpawn.Spawn(target, cell + IntVec3.East, map);
            var verb = attacker.meleeVerbs.GetUpdatedAvailableVerbsList(false)
                .Select(e => e.verb).OfType<Verb_MeleeAttack>()
                .First(v => v.EquipmentSource == null || v.EquipmentSource == attacker);
            Traverse.Create(verb).Field("currentTarget").SetValue(new LocalTargetInfo(target));
            var jitter = Traverse.Create(attacker.Drawer).Field<JitterHandler>("jitterer").Value;
            var cast = AccessTools.Method(typeof(Verb_MeleeAttack), "TryCastShot");
            foreach (Result result in Enum.GetValues<Result>())
            {
                expected = result;
                checkedDodge = absorbed = false;
                damageEvents = 0;
                jitter.ProcessPostTickVisuals(60);
                attacker.Drawer.renderer.SetAnimation(null);
                if (kind == "NothingThere") Traverse.Create(comp).Field("attackAnimTicks").SetValue(0);
                bool landed = (bool)cast.Invoke(verb, null);
                string clip = attacker.Drawer.renderer.CurAnimation?.defName;
                string wanted = second != null && (result is Result.Dodge or Result.Hit) ? second : first;
                bool shifted = jitter.CurrentOffset.sqrMagnitude > 0.0001f;
                if (clip != wanted || shifted != (wanted == null) || checkedDodge != (result != Result.Miss)
                    || landed != (result is Result.Absorb or Result.Hit) || absorbed != (result == Result.Absorb)
                    || (damageEvents > 0) != (result == Result.Hit))
                    throw new InvalidOperationException($"{kind} {result}: expected {wanted}, got {clip}, jitter={shifted}, dodge={checkedDodge}, landed={landed}, absorbed={absorbed}, damageEvents={damageEvents}, busy={attacker.stances.FullBodyBusy}, escaped={comp?.Escaped}, held={(attacker as LC_EntityBasePawn)?.IsHeldInContainment}.");
                if (kind is "LCOrdeal_CrimsonNoon" or "LCOrdeal_CrimsonDusk")
                {
                    ThingComp crimson = attacker.AllComps.Single(c => c is ILCMeleeAnimation);
                    int index = Traverse.Create(crimson).Field<int>("attackComboIndex").Value;
                    if (index != (result == Result.Hit ? 1 : 0))
                        throw new InvalidOperationException($"{kind} {result} advanced combo to {index}.");
                }
                if (result == Result.Miss && first != null) CheckClipEnd(comp, first);
            }
            jitter.ProcessPostTickVisuals(60);
            attacker.Drawer.Notify_MeleeAttackOn(target);
            if (jitter.CurrentOffset.sqrMagnitude < 0.0001f)
                throw new InvalidOperationException($"Melee animation scope leaked after {kind}.");
        }
        finally
        {
            foreach (var pawn in new[] { attacker, target })
            {
                if (pawn == null || pawn.Destroyed) continue;
                if (pawn.Spawned) pawn.DeSpawn();
                pawn.Destroy();
            }
            attacker = target = null;
        }
    }

    private static void CheckClipEnd(CompAbnormality comp, string clip)
    {
        if (clip is not ("Scarecrow_Attack2" or "Woodsman_Attack_Frenzy" or "Cosmos_Attack" or "Ppodae_Frenzy_Attack")) return;
        var tick = AccessTools.Method(comp.GetType(), "TickBreached");
        var remaining = Traverse.Create(comp).Field<int>(clip == "Woodsman_Attack_Frenzy" ? "chopTicksLeft" : "attackTicksLeft");
        int ticks = remaining.Value;
        for (int i = 1; i < ticks; i++) tick.Invoke(comp, null);
        var tree = attacker.Drawer.renderer.renderTree;
        if (remaining.Value != 1 || tree.AnimationTick != tree.currentAnimation.durationTicks - 1)
            throw new InvalidOperationException($"{clip} stopped before its final frame ({tree.AnimationTick}).");
    }
}
