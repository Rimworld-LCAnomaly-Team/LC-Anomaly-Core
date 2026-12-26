using HarmonyLib;
using LCAnomalyCore.Buildings;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.DamageWorker;
using LCAnomalyCore.Util;
using Verse;

namespace LC17Validation;

// Check resolved Def inheritance and the real work path. No reference to Abnormalities.dll is needed.
internal static class CollectionValidation
{
    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException("[LC17 Collection] " + reason);
    }

    public static void CheckWork(Building_AbnormalityContainmentTerminal[] rooms, Pawn worker, bool afterLoad)
    {
        var kinds = DefDatabase<PawnKindDef>.AllDefsListForReading
            .Where(k => string.Equals(k.modContentPack?.PackageId, "darthcy.lc.abnormalities", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Require(kinds.Length == 103, $"Expected 103 pawn kinds, got {kinds.Length}");
        foreach (var kind in kinds)
            Require(!kind.allowOldAgeInjuries, kind.defName + " can spawn with old wounds");
        int count = 0;
        foreach (var terminal in rooms)
        {
            if (terminal.IsHoldingTool) continue;
            var entity = terminal.HeldAbnormality;
            string key = terminal.HeldPawn.def.defName;
            Require(entity != null && entity.PeBoxComp != null, key + " missing work data");
            var settings = entity.PeBoxComp.Props;
            var normal = settings.amountProdueRangeNormal;
            // These three have no Good result even at the maximum number of positive boxes.
            bool noGood = key is "Censored" or "SpiderBud" or "GalaxyChild";
            Require(normal.min > 0 && normal.min <= normal.max && (noGood
                ? normal.max == settings.amountProdueMax : normal.max < settings.amountProdueMax),
                key + " invalid box thresholds");
            Require(entity.Props.TryGetWorkDamageInfo(out var damage, out var range) &&
                damage != null && range.min > 0 && range.max >= range.min, key + " missing failure damage");
            foreach (var type in new[] { EAnomalyWorkType.Instinct, EAnomalyWorkType.Insight,
                                         EAnomalyWorkType.Attachment, EAnomalyWorkType.Repression })
                Require(entity.Props.TryGetWorkPreferenceRates(type, out var rates) &&
                    rates is { Length: 5 } && rates.All(r => r is >= 0f and <= 1f), key + " invalid " + type);
            if (!afterLoad) ProbeLevels(worker.GetComp<CompPawnStatus>(), entity, key);
            count++;
            if (afterLoad) continue;
            if (key is "OneSin" or "Laetitia" or "MeatLanternContained" or "BurrowingHeaven" or "NothingThere")
                ProbeFailure(worker, entity, damage, range);
        }
        Log.Message($"[LC17 Collection] {count} sets of work data, load={afterLoad}");
    }

    // Exercise the actual rate used for the next box, including the per-entity overrides.
    // This probe neither rolls a result nor changes observation, phase, equipment or RNG.
    private static void ProbeLevels(CompPawnStatus employee, CompAbnormality entity, string key)
    {
        var virtues = new[] { EPawnStatus.Fortitude, EPawnStatus.Prudence, EPawnStatus.Temperance, EPawnStatus.Justice };
        var saved = virtues.Select(v => employee.GetPawnStatusLevel(v).Status).ToArray();
        try
        {
            foreach (int level in new[] { 20, 35, 55, 75, 95 })
            {
                foreach (var v in virtues) employee.GetPawnStatusLevel(v).Status = level;
                foreach (var mode in new[] { EAnomalyWorkType.Instinct, EAnomalyWorkType.Insight,
                                             EAnomalyWorkType.Attachment, EAnomalyWorkType.Repression })
                {
                    float value = entity.CheckStudierSkillRequire(employee, mode);
                    Require(value is >= 0f and <= 1f, $"{key}/{level}/{mode} invalid probability {value}");
                    if (key == "TrainingRabbit" && mode == EAnomalyWorkType.Attachment)
                        Require(value == 1f, "attachment training can fail");
                    if (key == "NothingThere" && (mode is EAnomalyWorkType.Insight or EAnomalyWorkType.Repression ||
                        mode == EAnomalyWorkType.Instinct && level < 45))
                        Require(value == 0f, "a bonus overcame a forbidden work choice");
                }
            }
        }
        finally
        {
            for (int i = 0; i < virtues.Length; i++) employee.GetPawnStatusLevel(virtues[i]).Status = saved[i];
        }
    }

    private static void ProbeFailure(Pawn worker, CompAbnormality entity, DamageDef expected, FloatRange range)
    {
        var pe = AccessTools.Field(typeof(CompAbnormality), "PeBoxProducedTemp");
        var ne = AccessTools.Field(typeof(CompAbnormality), "NeBoxProducedTemp");
        var peBefore = pe.GetValue(entity);
        var neBefore = ne.GetValue(entity);
        int hits = 0;
        string key = entity.parent.def.defName;
        bool Record(Pawn target, DamageInfo hit, float adjusted)
        {
            if (target != worker || hit.Instigator != entity.parent) return false;
            Require(hit.Def == expected && hit.Amount >= range.min && hit.Amount <= range.max &&
                adjusted > 0f, $"{key} failure caused {hit.Def}/{hit.Amount}, expected {expected}/{range}");
            hits++;
            // Avoid injuring employees used by the subsequent concurrent work test.
            return true;
        }

        Rand.PushState(37211);
        DamageWorker_FourColor.AbsorbAdjustedHit += Record;
        try
        {
            var status = worker.GetComp<CompPawnStatus>();
            for (int i = 0; i < 100; i++)
            {
                bool ok = entity.Notify_StudyInterval(status, EAnomalyWorkType.Repression);
                Require(hits == (ok ? 0 : 1), $"{key} success={ok}, damage events={hits}");
                if (!ok)
                {
                    Log.Message($"[LC17 Collection] {key} single {expected} hit after {i} successes");
                    return;
                }
            }
            throw new InvalidOperationException("Could not trigger failure on " + key);
        }
        finally
        {
            DamageWorker_FourColor.AbsorbAdjustedHit -= Record;
            Rand.PopState();
            pe.SetValue(entity, peBefore);
            ne.SetValue(entity, neBefore);
        }
    }
}
