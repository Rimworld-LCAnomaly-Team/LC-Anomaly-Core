using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;

namespace LC17Validation;

internal static class DuelValidation
{
    private const int Cut = 103;

    private static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException("[LC17 Duel] " + why);
    }

    internal static void Run(Map map, bool loading)
    {
        var terminal = loading
            ? map.listerBuildings.AllBuildingsColonistOfClass<LCAnomalyCore.Buildings.Building_AbnormalityContainmentTerminal>().Single()
            : GameplayValidation.SpawnTestContainmentTerminal(map);
        if (!loading) Check(terminal.TryCaptureThing(ThingMaker.MakeThing(ThingDef.Named("SnowQueenEgg"))), "capture");
        var queen = terminal.HeldPawn;
        var comp = terminal.HeldAbnormality;
        var state = Traverse.Create(comp);
        Pawn rescuer = loading ? map.mapPawns.FreeColonistsSpawned.Single(p => ValidationComponent.IsSaved(p, "duelist"))
            : GameplayValidation.SpawnValidationColonist(map, queen.Position, healthy: true);
        Pawn captive = loading ? state.Property("FrozenCaptive").GetValue<Pawn>()
            : GameplayValidation.SpawnValidationColonist(map, map.Center, healthy: true);
        if (!loading)
        {
            rescuer.GetComp<CompPawnStatus>().GetPawnStatusLevel(EPawnStatus.Fortitude).Status = 100;
            state.Method("FreezeCaptive", captive).GetValue();
            ValidationComponent.Remember(captive, "duelPrisoner");
            ValidationComponent.Remember(rescuer, "duelist");
            comp.GetPlatformFloatMenuOptions(rescuer).First(x => !x.Disabled && x.action != null).action();
        }
        Check(ValidationComponent.IsSaved(captive, "duelPrisoner") && !captive.Spawned, "lost prisoner");
        Check(DefDatabase<SoundDef>.GetNamed("LC_SnowQueen_Fight").sustain, "duel sound must stop with the job");
        bool Active() => rescuer.CurJobDef?.defName == "LC_DuelSnowQueen";
        int Elapsed() => Active() ? Traverse.Create(rescuer.jobs.curDriver).Field("duelElapsedTicks").GetValue<int>() : -1;
        float Damage() => Traverse.Create(rescuer.jobs.curDriver).Field("clashWhiteDamage").GetValue<float>();
        var hits = new List<int>();
        void Observe(Pawn p, ref DamageInfo hit)
        {
            if (p != rescuer || hit.Instigator != queen) return;
            Check(hit.Def == LCAnomalyCore.Defs.DamageDefOf.LC_WhiteDamage && Math.Abs(hit.Amount - Damage()) < .001f,
                "wrong clash damage " + hit);
            hits.Add(Elapsed());
        }

        string path = Path.Combine(GenFilePaths.SaveDataFolderPath, "duel-damage.txt");
        Patch_Thing_TakeDamage.OnIncomingDamage += Observe;
        try
        {
            if (!loading)
            {
                for (int t = 0; t < 1600 && Elapsed() < Cut; t++) Find.TickManager.DoSingleTick();
                Check(Elapsed() == Cut && hits.SequenceEqual(new[] { 60 }), "expected clash at 60, got " + string.Join(",", hits) + " job=" + rescuer.CurJob);
                Check(Damage() is > 3f and < 5f, "damage outside range");
                File.WriteAllText(path, Damage().ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                GameplayValidation.FinishPendingPaths(map);
                Log.Message("[LC17 Duel] PASS first clash, saving at tick " + Cut);
                return;
            }
            Check(Elapsed() == Cut && state.Property("IsDuelInProgress").GetValue<bool>(), "lost duel at " + Elapsed());
            float oldDamage = float.Parse(File.ReadAllText(path), System.Globalization.CultureInfo.InvariantCulture);
            Check(Math.Abs(oldDamage - Damage()) < .00001f, "clash damage rerolled");
            for (int t = 0; t < 300 && Active(); t++) Find.TickManager.DoSingleTick();
            Check(hits.SequenceEqual(new[] { 120, 180 }), "remaining clashes " + string.Join(",", hits));
            Check(!Active() && captive.Spawned && !captive.Dead && !rescuer.Dead, "rescue failed");
            foreach (var pawn in new[] { rescuer, captive })
                Check(pawn.apparel.WornApparel.Any(a => a.def.defName == "Accessory_SnowQueen"), "reward for " + pawn);
            Log.Message("[LC17 Duel] PASS resumed at 103, hits at 120/180, both rescued and wearing gifts.");
        }
        finally { Patch_Thing_TakeDamage.OnIncomingDamage -= Observe; }
    }
}
