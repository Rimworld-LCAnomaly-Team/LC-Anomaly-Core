using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;
using Damage = LCAnomalyCore.Defs.DamageDefOf;
using Mental = LCAnomalyCore.Defs.HediffDefOf;
using Work = LCAnomalyCore.Defs.StatDefOf;

namespace LC17Validation;

internal static class GiftValidation
{
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException("[LC17 Gifts] " + what);
    }

    private static void Near(float actual, float expected, string what) =>
        Check(Math.Abs(actual - expected) < .001f, $"{what} expected {expected}, got {actual}");

    private static void Wear(Pawn p, string name) =>
        p.apparel.Wear((Apparel)ThingMaker.MakeThing(ThingDef.Named(name)), false);

    private static void Equip(Pawn p, string unit) =>
        p.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("EgoWeapon_" + unit)));

    private static Pawn Agent(Map map)
    {
        var p = GameplayValidation.SpawnValidationColonist(map, map.Center, healthy: true);
        p.drafter.Drafted = true;
        p.apparel.DestroyAll();
        p.equipment.DestroyAllEquipment();
        var stats = p.GetComp<CompPawnStatus>();
        stats.SetPawnStatusEnabled(true);
        foreach (var v in Enum.GetValues<EPawnStatus>()) stats.GetPawnStatusLevel(v).Status = 70;
        return p;
    }

    private static void CheckInventory(Pawn p)
    {
        var gifts = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => Startup.IsSeries(d) &&
            d.defName.StartsWith("Accessory_", StringComparison.Ordinal)).OrderBy(d => d.defName).ToArray();
        Check(gifts.Length == 63, "gift count " + gifts.Length);
        float sanity = DamageUtils.GetMaxMentalPoints(p);
        foreach (var def in gifts)
        {
            Check(def.apparel.renderSkipFlags is { Count: 1 } && def.apparel.renderSkipFlags[0] == RenderSkipFlagDefOf.None,
                "gift hides hair, beard or eyes: " + def);
            Wear(p, def.defName);
            Check(p.apparel.WornApparel.Single().def == def, "wear " + def);
            var bonus = def.GetModExtension<EgoGiftBonus>();
            Near(DamageUtils.GetMaxMentalPoints(p), sanity + (bonus?.sanity ?? 0), def + " sanity");
            Near(EgoGiftBonus.Total(p, true), bonus?.success ?? 0, def + " success");
            p.apparel.DestroyAll();
            Near(DamageUtils.GetMaxMentalPoints(p), sanity, def + " leaked sanity");
            Near(EgoGiftBonus.Total(p, true), 0, def + " leaked success");
        }

        Wear(p, "Accessory_OneSin");
        Near(EgoGiftBonus.Total(p, true, ThingDef.Named("OneSin")), 10, "crown");
        Near(EgoGiftBonus.Total(p, true, ThingDef.Named("BigBird")), 0, "unrelated work");
        p.apparel.DestroyAll();
        Wear(p, "Accessory_SilentOrchestra");
        var mind = p.health.AddHediff(Mental.LC_MentalDamage);
        mind.Severity = .5f;
        void Hit() => p.TakeDamage(new DamageInfo(Damage.LC_WhiteDamage, 6));
        Hit();
        Check(mind.Severity > .5f, "unpaired Da Capo");
        Wear(p, "Apparel_SilentOrchestraSuit");
        mind.Severity = .5f;
        Hit();
        Check(mind.Severity < .5f, "Da Capo did not absorb");
        p.apparel.DestroyAll();

        Wear(p, "Accessory_NothingThere");
        var wound = (Hediff_Injury)HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Bruise"), p, p.RaceProps.body.corePart);
        wound.Severity = 6;
        p.health.AddHediff(wound, wound.Part);
        wound.Heal(2);
        Near(wound.Severity, 3.9f, "gift heal");
        p.apparel.DestroyAll();
        wound.Heal(2);
        Near(wound.Severity, 1.9f, "unwear heal");
        p.health.RemoveHediff(wound);
        p.health.RemoveHediff(mind);
        Log.Message("[LC17 Gifts] 63 gifts worn and removed. Crown, Da Capo, Mimicry passed.");
    }

    private static void Discord(Pawn p)
    {
        Wear(p, "Accessory_Yin");
        var other = Agent(p.Map);
        var mind = p.health.AddHediff(Mental.LC_MentalDamage);
        int procs = 0;
        Rand.PushState(0x59494e);
        try
        {
            for (int i = 0; i < 96; i++)
            {
                mind.Severity = .3f;
                var hit = new DamageInfo(Damage.LC_WhiteDamage, 3f, instigator: other);
                float amount = p.TakeDamage(hit).totalDamageDealt;
                Check(amount > 0, "Discord requires a real hit");
                if (Math.Abs(mind.Severity - .3f) < .0001f) procs++;
                else Near(mind.Severity, .3f + amount / DamageUtils.GetMaxMentalPoints(p), "Discord amount");
            }
        }
        finally { Rand.PopState(); }
        Check(procs > 0 && procs < 96, $"Discord triggered on {procs}/96 hits");
        p.health.RemoveHediff(mind);
        p.apparel.DestroyAll();
        Log.Message($"[LC17 Gifts] Discord refunded {procs}/96 seeded hits.");
    }

    private static void Harmony(Pawn p)
    {
        Wear(p, "Accessory_SingingMachine");
        var mind = p.health.AddHediff(Mental.LC_MentalDamage);
        mind.Severity = .3f;
        float loss = p.TakeDamage(new DamageInfo(Damage.LC_WhiteDamage, 8)).totalDamageDealt;
        Check(loss > 0, "no white hit");
        Near(mind.Severity, .3f + .8f * loss / DamageUtils.GetMaxMentalPoints(p), "Harmony refund");
        var timer = p.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("LC_ArchiveHarmony"))
            ?.TryGetComp<HediffComp_Disappears>();
        Check(timer?.ticksToDisappear == 300, "missing Harmony");
        timer.ticksToDisappear = 10;
        p.TakeDamage(new DamageInfo(Damage.LC_WhiteDamage, 3));
        Check(timer.ticksToDisappear == 300, "Harmony refresh");
    }

    internal static void Run(Map map, bool loading)
    {
        Pawn Fetch(string key) => map.mapPawns.FreeColonistsSpawned.Single(p => ValidationComponent.IsSaved(p, key));
        if (!loading)
        {
            var p = Agent(map);
            CheckInventory(p);
            Discord(p);
            Harmony(p);
            ValidationComponent.Remember(p, "harmony");
            var shoes = Agent(map);
            Wear(shoes, "Accessory_RedShoes");
            Equip(shoes, "RedShoes");
            ValidationComponent.Remember(shoes, "shoes");
        }
        var a = Fetch("shoes");
        var b = Fetch("harmony");
        var harmony = DefDatabase<HediffDef>.GetNamed("LC_ArchiveHarmony");
        Check(b.health.hediffSet.HasHediff(harmony), "Harmony checkpoint");
        Near(EgoGiftBonus.Total(a, true), -10, "paired Sanguine Desire");
        var speed = a.GetStatValue(Work.LC_AbnormalityStudyRate);
        var melee = a.GetStatValue(StatDefOf.MeleeCooldownFactor);
        var ranged = a.GetStatValue(StatDefOf.RangedCooldownFactor);
        if (loading)
        {
            a.equipment.DestroyAllEquipment();
            Near(EgoGiftBonus.Total(a, true), 0, "switched weapons");
            Near(speed, a.GetStatValue(Work.LC_AbnormalityStudyRate) * .9f, "work speed");
            Near(melee, a.GetStatValue(StatDefOf.MeleeCooldownFactor) / 1.1f, "melee speed");
            Near(ranged, a.GetStatValue(StatDefOf.RangedCooldownFactor) / 1.1f, "ranged speed");
            b.apparel.DestroyAll();
            Check(!b.health.hediffSet.HasHediff(harmony), "Harmony lingered");
            Wear(a, "Accessory_DerFreischutz");
            Equip(a, "DerFreischutz");
            float hit = 0;
            void Note(Pawn target, ref DamageInfo info) { if (target == b) hit = info.Amount; }
            Patch_Thing_TakeDamage.OnIncomingDamage += Note;
            try
            {
                b.TakeDamage(new DamageInfo(Damage.LC_BlackDamage, 2, instigator:a, weapon:a.equipment.Primary.def));
                Near(hit, 5, "Magic Bullet");
            }
            finally { Patch_Thing_TakeDamage.OnIncomingDamage -= Note; }
        }
        GameplayValidation.FinishPendingPaths(map);
        Log.Message($"[LC17 Gifts] PASS loaded={loading}, speeds={speed},{melee},{ranged}.");
    }
}
