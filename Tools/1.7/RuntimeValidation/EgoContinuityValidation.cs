using HarmonyLib;
using LCAnomalyCore.DamageWorker;
using LCAnomalyCore.Render.Weapon;
using RimWorld;
using Verse;

namespace LC17Validation;

// Compare one uninterrupted simulation with a fresh process loading its exact checkpoint.
// Absorb final damage, but record the actual primary victim, colour and tick of every impact.
internal static class EgoContinuityValidation
{
    private const int Cut = 12;
    private static string TracePath => Path.Combine(GenFilePaths.SaveDataFolderPath, "skill-impact.tsv");

    private static void Require(bool result, string reason)
    {
        if (!result) throw new InvalidOperationException("[LC17 Continuity] " + reason);
    }

    private static ThingDef[] Weapons => DefDatabase<ThingDef>.AllDefsListForReading
        .Where(d => Startup.IsSeries(d) && d.defName.StartsWith("EgoWeapon_", StringComparison.Ordinal))
        .OrderBy(d => d.defName, StringComparer.Ordinal).ToArray();

    private static bool Classic(Thing t) => t.def.thingClass.BaseType?.Name == "Thing_EgoSkillSequence";
    private static bool Sequence(Thing t) => Classic(t) || t.def.defName == "LC_ArchiveTechnique";
    private static Pawn Owner(Thing t) => Traverse.Create(t).Field(Classic(t) ? "caster" : "actor").GetValue<Pawn>();
    private static Pawn Victim(Thing t) => Traverse.Create(t).Field(Classic(t) ? "primaryTarget" : "target").GetValue<Pawn>();
    private static int Age(Thing t) => Traverse.Create(t).Field(Classic(t) ? "ageTicks" : "age").GetValue<int>();
    private static string Weapon(Thing t) => Owner(t)?.equipment?.Primary?.def.defName ?? "missing";

    private static Pawn Actor(Map map, IntVec3 cell)
    {
        var pawn = GameplayValidation.SpawnValidationColonist(map, cell, healthy: true);
        pawn.Position = cell;
        pawn.Notify_Teleported();
        pawn.apparel.DestroyAll();
        pawn.drafter.Drafted = true;
        pawn.equipment.DestroyAllEquipment();
        return pawn;
    }

    internal static void Prepare(Map map)
    {
        static bool Absorb(Pawn p, DamageInfo hit, float adjusted) => true;
        DamageWorker_FourColor.AbsorbAdjustedHit += Absorb;
        try
        {
            var sanctuary = GameplayValidation.SpawnTestContainmentTerminal(map);
            Require(sanctuary.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named("WhiteNightEgg"))), "WhiteNight");
            using var sounds = new SoundValidation();
            var weapons = Weapons;
            Require(weapons.Length == 64, "weapon count " + weapons.Length);
            int count = 0;
            foreach (var def in weapons)
            {
                // These three do not use multi-tick runners.
                if (def.defName is "EgoWeapon_ApocalypseBird" or "EgoWeapon_MeatLantern" or "EgoWeapon_NothingThere") continue;
                // Separate pairs so the Moonlight shield cannot absorb neighbouring black attacks.
                var cell = map.AllCells.First(c => c.x >= 6 && c.z >= 6 &&
                    c.x < map.Size.x - 6 && c.z < map.Size.z - 6 &&
                    !c.Fogged(map) && c.Standable(map) && c.GetRegion(map) != null && c.GetEdifice(map) == null &&
                    (c + IntVec3.East).Standable(map) && !(c + IntVec3.East).Fogged(map) && (c + IntVec3.East).GetEdifice(map) == null &&
                    map.mapPawns.FreeColonistsSpawned.All(p => p.Position.DistanceToSquared(c) > 81));
                var actor = Actor(map, cell);
                var victim = Actor(map, cell + IntVec3.East);
                var gear = (ThingWithComps)ThingMaker.MakeThing(def);
                actor.equipment.AddEquipment(gear);
                var ability = gear.GetComp<CompEquippableAbility>().AbilityForReading;
                var effect = ability.comps.OfType<CompAbilityEffect>().Single(c => c.GetType().Assembly.GetName().Name == "LCAbnormalities");
                Require(effect.Valid(new LocalTargetInfo(victim)), "direct target " + def);
                effect.Apply(victim, LocalTargetInfo.Invalid);
                var runner = map.listerThings.AllThings.SingleOrDefault(t => Sequence(t) && Owner(t) == actor);
                Require(runner != null && Victim(runner) == victim, "missing runner " + def);
                Require(EgoWeaponAnimationManager.IsPlaying(actor), "missing animation " + def);
                ValidationComponent.Remember(runner, def.defName);
                ValidationComponent.Remember(actor, def.defName + "/actor");
                ValidationComponent.Remember(victim, def.defName + "/target");
                count++;
            }
            Require(count == 61, "sequence count " + count);
            for (int i = 0; i < Cut; i++) Find.TickManager.DoSingleTick();
            sounds.Openings();
            GameplayValidation.FinishPendingPaths(map);
            Log.Message("[LC17 Continuity] Casting 61 skills, checkpoint at tick " + Cut);
        }
        finally { DamageWorker_FourColor.AbsorbAdjustedHit -= Absorb; }
    }

    internal static void Compare(Map map, bool reloaded)
    {
        var runners = map.listerThings.AllThings.Where(Sequence).OrderBy(Weapon, StringComparer.Ordinal).ToArray();
        Require(runners.Length == 61 && runners.Count(Classic) == 20,
            $"expected 20 + 41 sequences, found {runners.Count(Classic)} + {runners.Count(t => !Classic(t))} " +
            string.Join(",", Weapons.Select(d => d.defName).Except(runners.Select(Weapon))));
        foreach (var seq in runners)
        {
            string name = Weapon(seq);
            Require(ValidationComponent.IsSaved(seq, name) && ValidationComponent.IsSaved(Owner(seq), name + "/actor")
                && ValidationComponent.IsSaved(Victim(seq), name + "/target") && Age(seq) == Cut, $"lost state {name} at {Age(seq)}");
        }
        var hits = new List<string>();
        var attempts = new List<string>();
        var byOwner = runners.ToDictionary(Owner);
        using var sounds = new SoundValidation(Cut);
        int frame = 0;
        void Observe(Pawn target, ref DamageInfo hit)
        {
            if (hit.Instigator is Pawn actor && byOwner.TryGetValue(actor, out var seq) && target == Victim(seq))
                attempts.Add($"{Weapon(seq)}\t{frame}\t{hit.Def.defName}");
        }
        bool Record(Pawn target, DamageInfo hit, float adjusted)
        {
            if (hit.Instigator is Pawn actor && byOwner.TryGetValue(actor, out var seq) && target == Victim(seq))
                hits.Add($"{Weapon(seq)}\t{frame}\t{hit.Def.defName}");
            return true;
        }
        LCAnomalyCore.Patch.Patch_Thing_TakeDamage.OnIncomingDamage += Observe;
        DamageWorker_FourColor.AbsorbAdjustedHit += Record;
        try
        {
            for (frame = Cut + 1; frame <= 210; frame++)
            {
                Find.TickManager.DoSingleTick();
                if (frame == Cut + 1)
                    foreach (var seq in runners)
                    {
                        var actor = Owner(seq);
                        Require(!seq.Destroyed && Age(seq) == frame && EgoWeaponAnimationManager.TryGetActive(actor, out var pose)
                            && GenTicks.TicksGame - pose.StartTick == frame, "lost pose " + Weapon(seq) + " tick " + Age(seq));
                    }
                foreach (var seq in runners)
                    if (seq.Destroyed && byOwner.Remove(Owner(seq)))
                        hits.Add($"{Weapon(seq)}\t{frame}\tend");
                if (byOwner.Count == 0) break;
            }
        }
        finally
        {
            DamageWorker_FourColor.AbsorbAdjustedHit -= Record;
            LCAnomalyCore.Patch.Patch_Thing_TakeDamage.OnIncomingDamage -= Observe;
        }
        var cues = sounds.Techniques();
        if (reloaded) Require(File.ReadAllLines(TracePath + ".sounds").SequenceEqual(cues), "skill sounds changed after loading");
        else File.WriteAllLines(TracePath + ".sounds", cues);
        attempts.Sort(StringComparer.Ordinal);
        File.WriteAllLines(TracePath + (reloaded ? ".attempt-reload" : ".attempt"), attempts);
        Require(byOwner.Count == 0, "sequence never finished");
        hits.Sort(StringComparer.Ordinal);
        int impacts = hits.Count - runners.Length;
        Require(impacts > 0 && hits.Contains("EgoWeapon_TrainingRabbit\t30\tLC_WhiteDamage"), "missing training impact");
        if (!reloaded) File.WriteAllLines(TracePath, hits);
        else
        {
            Require(File.ReadAllLines(TracePath + ".attempt").SequenceEqual(attempts), "incoming damage trace changed");
            string[] expected = File.ReadAllLines(TracePath);
            File.WriteAllLines(TracePath + ".loaded", hits);
            Require(expected.SequenceEqual(hits), "different hits or end ticks. Lost " +
                string.Join(", ", expected.Except(hits).Take(6)) + " gained " + string.Join(", ", hits.Except(expected).Take(6)));
            CheckDisarm(map, runners.Where(Classic));
        }
        Log.Message($"[LC17 Continuity] 61 timelines, {impacts} primary hits, loaded={reloaded}");
    }

    private static void CheckDisarm(Map map, IEnumerable<Thing> finished)
    {
        foreach (var seq in finished)
        {
            var actor = Owner(seq);
            var victim = Victim(seq);
            var weapon = actor.equipment.Primary;
            var ability = weapon.GetComp<CompEquippableAbility>().AbilityForReading;
            ability.comps.OfType<CompAbilityEffect>().Single(c => c.GetType().Assembly.GetName().Name == "LCAbnormalities")
                .Apply(victim, LocalTargetInfo.Invalid);
            var runner = map.listerThings.ThingsOfDef(seq.def).Single(t => Owner(t) == actor);
            actor.equipment.DestroyAllEquipment();
            // An identical replacement must not continue the old weapon's skill.
            actor.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(weapon.def));
            Traverse.Create(runner).Method("Tick").GetValue();
            Require(runner.Destroyed && !EgoWeaponAnimationManager.IsPlaying(actor), "replacement continued " + weapon.def);
        }
        Log.Message("[LC17 Continuity] All 20 original sequences stopped on weapon replacement.");
    }
}
