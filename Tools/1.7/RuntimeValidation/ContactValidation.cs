using HarmonyLib;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using Verse;

namespace LC17Validation;

internal static class ContactValidation
{
    internal static void Run(Map map, bool loading)
    {
        // The Twilight sweep has its own stance and tests. Include pistol whips and the sickle here.
        string[] names = DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d => d.modContentPack?.PackageId.Equals("DarthCY.LC.Abnormalities", StringComparison.OrdinalIgnoreCase) == true &&
                d.defName.StartsWith("EgoWeapon_", StringComparison.Ordinal) && d.defName != "EgoWeapon_ApocalypseBird")
            .Select(d => d.defName.Substring(10)).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        if (names.Length != 63) throw new InvalidOperationException("Missing melee coverage: " + names.Length);
        using var sounds = new SoundValidation();
        int impacts = 0;
        foreach (string name in names)
        {
            var def = ThingDef.Named("EgoWeapon_" + name);
            var sound = def.meleeHitSound ?? def.tools?.FirstOrDefault()?.soundMeleeHit;
            if (sound != null) impacts++;
            sounds.Clear();
            if (loading)
            {
                var actor = map.mapPawns.FreeColonistsSpawned.Single(p => ValidationComponent.IsSaved(p, "orchardSwing/" + name));
                OrchardValidation.FinishSwing(actor, name);
                sounds.Count(sound, 1);
                continue;
            }
            var pawn = GameplayValidation.SpawnValidationColonist(map, map.Center, healthy:true);
            pawn.drafter.Drafted = true;
            pawn.equipment.DestroyAllEquipment();
            var gear = (ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_" + name));
            pawn.equipment.AddEquipment(gear);

            // An opponent leaves during wind-up. No hit, including after manually ticking the old stance again.
            var target = GameplayValidation.SpawnValidationColonist(map, pawn.Position, healthy:true);
            target.Position = EgoSkillValidation.ClearNeighbor(pawn);
            target.Notify_Teleported();
            var verb = gear.GetComp<CompEquippable>().AllVerbs.OfType<Verb_MeleeAttack>().First();
            if (!verb.TryStartCastOn(target) || !EgoWeaponAnimationManager.TryGetHandler(gear.def.defName, out var track) ||
                pawn.stances.curStance is not Stance_Busy s || s.GetType().Name != "Stance_OrchardSwing")
                throw new InvalidOperationException("Missing windup for " + name);
            target.Position = map.AllCells.First(c => c.Standable(map) && !c.Fogged(map) && !c.InHorDistOf(pawn.Position,12));
            target.Notify_Teleported();
            s.startedTick = GenTicks.TicksGame - Traverse.Create(track).Property("MeleeContact").GetValue<int>();
            s.StanceTick();
            s.StanceTick();
            if (pawn.stances.curStance is not Stance_Cooldown ||
                target.health.hediffSet.hediffs.Any(h => h is Hediff_Injury || h.def == LCAnomalyCore.Defs.HediffDefOf.LC_MentalDamage))
                throw new InvalidOperationException("Out of range hit or no recovery for " + name);
            pawn.stances.CancelBusyStanceHard();
            EgoWeaponAnimationManager.Stop(pawn);
            OrchardValidation.Swing(pawn, gear, name, pauseForSave:true);
            sounds.Count(sound, 0);
        }
        if (impacts != 36) throw new InvalidOperationException("Melee impact definitions " + impacts);
        GameplayValidation.FinishPendingPaths(map);
        Log.Message($"[LC17 Contact] {names.Length} swings, loaded={loading}");
    }
}
